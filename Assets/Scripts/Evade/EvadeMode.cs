using System.Collections;
using System.Collections.Generic;
using CodingDaniel.MapEditor.MEEditor.MESave;
using Manager;
using MapEditor;
using Menu;
using Multiplayer;
using Multiplayer.Entity.Client;
using Multiplayer.Entity.Server;
using PlayerCameraController;
using Riptide;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Evade
{
    /// <summary>
    /// Authoritative and client-side coordinator for Evade mode.
    /// Manages nextbot chasers, proximity red filter, round lifecycle, downed/carry/revive,
    /// special rounds, and the Banana Shooter grapple/knockback twist.
    /// </summary>
    public class EvadeMode : GameModes
    {
        public const float DefaultRoundDurationSeconds = 180f;
        private const float ChaserBroadcastIntervalSeconds = 0.06f;

        public static EvadeMode Instance { get; private set; }

        private readonly List<EvadeChaserServer> _serverChasers = new List<EvadeChaserServer>();
        private readonly Dictionary<ushort, EvadeChaserVisual> _clientChasers = new Dictionary<ushort, EvadeChaserVisual>();

        private EvadeOverlayUI _overlayUI;
        private ushort _nextChaserId = 1;
        private float _chaserBroadcastTimer;
        private float _chaserSpeedMultiplier = 1f;
        private float _chaserVisibilityAlpha = 1f;
        private bool _chasersSpawnedForRound;

        private bool IsAuthoritativeServer =>
            NetworkServerManager.Instance != null
            && NetworkServerManager.Instance.Server != null
            && NetworkServerManager.Instance.Server.IsRunning
            && NetworkServerManager.ServerGameMode == GameMode.Evade;

        private void Awake()
        {
            bool isEvadeClient = NetworkManager.ClientGameMode == GameMode.Evade;
            if (!isEvadeClient && !IsAuthoritativeServer)
            {
                enabled = false;
                return;
            }

            Instance = this;
            leftTime = DefaultRoundDurationSeconds;

            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName == "CustomMap" && MapSaver.CurrentMap != null)
            {
                sceneName = MapSaver.CurrentMap.name;
            }

#if !UNITY_SERVER
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.SetRichPreference(EvadeVoteDisplay.ModeDisplayName, sceneName);
            }

            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.SetLobbyGameMode();
            }

            _overlayUI = EvadeOverlayUI.Create(transform);
            StartCoroutine(ApplyHudLabelsRoutine(sceneName));
#endif
        }

        protected override void Init()
        {
            base.Init();
            if (IsAuthoritativeServer && !_chasersSpawnedForRound)
            {
                SpawnRoundChasers();
            }
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();

            if (IsAuthoritativeServer)
            {
                TickServerChasers(Time.fixedDeltaTime);
            }
        }

        private void Update()
        {
#if !UNITY_SERVER
            UpdateClientRedProximityFilter();
#endif
        }

        private void OnDestroy()
        {
            ClearServerChasers(broadcastDespawn: false);
            ClearClientChasers();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void SendLateJoinSnapshot(ushort toClient)
        {
            if (!IsAuthoritativeServer)
            {
                return;
            }

            for (int i = 0; i < _serverChasers.Count; i++)
            {
                EvadeChaserServer chaser = _serverChasers[i];
                if (chaser == null)
                {
                    continue;
                }

                EvadeNetworking.SendChaserSpawnToClient(toClient, chaser.ChaserId, chaser.VariantIndex, chaser.transform.position);
            }
        }

        public void HandleClientSyncMessage(EvadeSyncOpcode opcode, Message message)
        {
            switch (opcode)
            {
                case EvadeSyncOpcode.ChaserSpawn:
                    {
                        ushort chaserId = message.GetUShort();
                        byte variantIndex = message.GetByte();
                        Vector3 pos = message.GetVector3();
                        SpawnOrUpdateClientChaser(chaserId, variantIndex, pos);
                    }
                    break;
                case EvadeSyncOpcode.ChaserPositions:
                    {
                        byte count = message.GetByte();
                        for (int i = 0; i < count; i++)
                        {
                            ushort chaserId = message.GetUShort();
                            Vector3 pos = message.GetVector3();
                            EvadeChaserState state = (EvadeChaserState)message.GetByte();
                            if (_clientChasers.TryGetValue(chaserId, out EvadeChaserVisual visual) && visual != null)
                            {
                                visual.ApplyNetworkState(pos, state);
                            }
                        }
                    }
                    break;
                case EvadeSyncOpcode.ChaserDespawn:
                    {
                        ushort chaserId = message.GetUShort();
                        if (chaserId == ushort.MaxValue)
                        {
                            ClearClientChasers();
                        }
                        else if (_clientChasers.TryGetValue(chaserId, out EvadeChaserVisual visual))
                        {
                            if (visual != null)
                            {
                                Destroy(visual.gameObject);
                            }

                            _clientChasers.Remove(chaserId);
                        }
                    }
                    break;
            }
        }

        public void HandleServerActionMessage(ushort fromClient, EvadeActionOpcode opcode, Message message)
        {
            if (!IsAuthoritativeServer)
            {
                return;
            }
        }

        private void SpawnRoundChasers()
        {
            ClearServerChasers(broadcastDespawn: true);

            int playerCount = ServerPlayer.list != null ? ServerPlayer.list.Count : 1;
            int desiredCount = EvadeChaserBrain.ChooseNormalChaserCount(playerCount, Random.Range(0, 1024));
            Texture2D[] availableTextures = EvadeAssetLibrary.GetChaserTextures();
            int variantPool = availableTextures != null && availableTextures.Length > 0 ? availableTextures.Length : 4;

            List<Vector3> spawnPositions = SelectChaserSpawnPositions(desiredCount);
            int startVariant = Random.Range(0, variantPool);

            for (int i = 0; i < desiredCount; i++)
            {
                ushort chaserId = _nextChaserId++;
                if (_nextChaserId == ushort.MaxValue || _nextChaserId == 0)
                {
                    _nextChaserId = 1;
                }

                byte variantIndex = (byte)((startVariant + i) % variantPool);
                Vector3 pos = i < spawnPositions.Count ? spawnPositions[i] : Vector3.zero;

                GameObject chaserGo = new GameObject($"EvadeChaserServer_{chaserId}");
                chaserGo.transform.SetParent(transform, true);
                EvadeChaserServer chaser = chaserGo.AddComponent<EvadeChaserServer>();
                chaser.Initialize(chaserId, variantIndex, pos, _chaserSpeedMultiplier);
                _serverChasers.Add(chaser);

                EvadeNetworking.SendChaserSpawnToAll(chaserId, variantIndex, chaser.transform.position);
            }

            _chasersSpawnedForRound = true;
            _chaserBroadcastTimer = 0f;
        }

        private void TickServerChasers(float deltaTime)
        {
            if (stopped)
            {
                if (_serverChasers.Count > 0)
                {
                    ClearServerChasers(broadcastDespawn: true);
                }

                return;
            }

            if (_serverChasers.Count == 0)
            {
                return;
            }

            bool chasingAllowed = started && !stopped;
            for (int i = _serverChasers.Count - 1; i >= 0; i--)
            {
                EvadeChaserServer chaser = _serverChasers[i];
                if (chaser == null)
                {
                    _serverChasers.RemoveAt(i);
                    continue;
                }

                chaser.TickServer(deltaTime, chasingAllowed, CanChaserTargetPlayer);
            }

            _chaserBroadcastTimer += deltaTime;
            if (_chaserBroadcastTimer >= ChaserBroadcastIntervalSeconds)
            {
                _chaserBroadcastTimer = 0f;
                EvadeNetworking.SendChaserPositionsToAll(_serverChasers);
            }
        }

        private bool CanChaserTargetPlayer(ushort playerId)
        {
            if (!ServerPlayer.list.TryGetValue(playerId, out ServerPlayer player) || player == null)
            {
                return false;
            }

            return !player.IsSpecter && !player.isDead && player.health > 0;
        }

        private void ClearServerChasers(bool broadcastDespawn)
        {
            for (int i = 0; i < _serverChasers.Count; i++)
            {
                if (_serverChasers[i] != null)
                {
                    Destroy(_serverChasers[i].gameObject);
                }
            }

            _serverChasers.Clear();
            _chasersSpawnedForRound = false;

            if (broadcastDespawn)
            {
                EvadeNetworking.SendChaserDespawnToAll(ushort.MaxValue);
            }
        }

        private void SpawnOrUpdateClientChaser(ushort chaserId, byte variantIndex, Vector3 position)
        {
#if UNITY_SERVER
            return;
#else
            if (_clientChasers.TryGetValue(chaserId, out EvadeChaserVisual existing) && existing != null)
            {
                existing.ApplyNetworkState(position, existing.CurrentState);
                return;
            }

            GameObject go = new GameObject($"EvadeChaserVisual_{chaserId}");
            go.transform.SetParent(transform, true);
            EvadeChaserVisual visual = go.AddComponent<EvadeChaserVisual>();
            visual.Initialize(chaserId, variantIndex, position, _chaserVisibilityAlpha);
            _clientChasers[chaserId] = visual;
#endif
        }

        private void ClearClientChasers()
        {
            foreach (KeyValuePair<ushort, EvadeChaserVisual> kv in _clientChasers)
            {
                if (kv.Value != null)
                {
                    Destroy(kv.Value.gameObject);
                }
            }

            _clientChasers.Clear();

            if (_overlayUI != null)
            {
                _overlayUI.SetRedProximityDistance(float.PositiveInfinity);
            }
        }

        private void UpdateClientRedProximityFilter()
        {
            if (_overlayUI == null)
            {
                return;
            }

            if (stopped || _clientChasers.Count == 0)
            {
                _overlayUI.SetRedProximityDistance(float.PositiveInfinity);
                return;
            }

            Vector3 viewerPos;
            if (ClientPlayer.LocalPlayer != null && ClientPlayer.LocalPlayer.playerState != null && !ClientPlayer.LocalPlayer.IsSpecter)
            {
                viewerPos = ClientPlayer.LocalPlayer.transform.position;
            }
            else if (ListenerManager.Instance != null && ListenerManager.Instance.cameraTransform != null)
            {
                viewerPos = ListenerManager.Instance.cameraTransform.position;
            }
            else if (MoveCamera.Instance != null && MoveCamera.Instance.camTransform != null)
            {
                viewerPos = MoveCamera.Instance.camTransform.position;
            }
            else
            {
                _overlayUI.SetRedProximityDistance(float.PositiveInfinity);
                return;
            }

            float nearestDistance = float.PositiveInfinity;
            foreach (KeyValuePair<ushort, EvadeChaserVisual> kv in _clientChasers)
            {
                EvadeChaserVisual visual = kv.Value;
                if (visual == null)
                {
                    continue;
                }

                float dist = Vector3.Distance(viewerPos, visual.transform.position);
                if (dist < nearestDistance)
                {
                    nearestDistance = dist;
                }
            }

            _overlayUI.SetRedProximityDistance(nearestDistance);
        }

        private List<Vector3> SelectChaserSpawnPositions(int count)
        {
            List<Vector3> candidates = new List<Vector3>();
            if (MapBound.Instance != null && MapBound.Instance.spawnPos != null)
            {
                for (int i = 0; i < MapBound.Instance.spawnPos.Count; i++)
                {
                    Transform t = MapBound.Instance.spawnPos[i];
                    if (t != null && NavMesh.SamplePosition(t.position, out NavMeshHit hit, 8f, NavMesh.AllAreas))
                    {
                        candidates.Add(hit.position);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                Vector3 center = MapBound.Instance != null ? MapBound.Instance.center : Vector3.zero;
                if (NavMesh.SamplePosition(center, out NavMeshHit centerHit, 25f, NavMesh.AllAreas))
                {
                    candidates.Add(centerHit.position);
                }
                else
                {
                    candidates.Add(center);
                }
            }

            // Sort candidates farthest from standing players first so chasers never pop in on top of a player.
            candidates.Sort((a, b) => MinDistanceToAnyPlayer(b).CompareTo(MinDistanceToAnyPlayer(a)));

            List<Vector3> result = new List<Vector3>(count);
            for (int i = 0; i < count; i++)
            {
                Vector3 chosen = candidates[i % candidates.Count];
                if (i >= candidates.Count)
                {
                    Vector3 jitter = new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
                    if (NavMesh.SamplePosition(chosen + jitter, out NavMeshHit hit, 6f, NavMesh.AllAreas))
                    {
                        chosen = hit.position;
                    }
                }

                result.Add(chosen);
            }

            return result;
        }

        private static float MinDistanceToAnyPlayer(Vector3 point)
        {
            if (ServerPlayer.list == null || ServerPlayer.list.Count == 0)
            {
                return 0f;
            }

            float minDist = float.MaxValue;
            foreach (ServerPlayer player in ServerPlayer.list.Values)
            {
                if (player == null)
                {
                    continue;
                }

                float d = Vector3.Distance(point, player.transform.position);
                if (d < minDist)
                {
                    minDist = d;
                }
            }

            return minDist == float.MaxValue ? 0f : minDist;
        }

        private IEnumerator ApplyHudLabelsRoutine(string mapName)
        {
            while (LoadingManager.Instance != null && LoadingManager.Instance.isLoading)
            {
                yield return null;
            }

            // LoadingManager waits 0.5s after isLoading clears before setting gameModeMap.
            yield return new WaitForSeconds(0.65f);

            if (GameUIManager.Instance != null && GameUIManager.Instance.gameModeMap != null)
            {
                EvadeVoteDisplay.ApplyTextFallback(
                    GameUIManager.Instance.gameModeMap,
                    $"{EvadeVoteDisplay.ModeDisplayName} | {mapName}");
            }
        }
    }
}

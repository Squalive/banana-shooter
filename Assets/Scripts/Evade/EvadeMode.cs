using System.Collections;
using System.Collections.Generic;
using Audio;
using CodingDaniel.MapEditor.MEEditor.MESave;
using EZCameraShake;
using Manager;
using MapEditor;
using Menu;
using Movement;
using Multiplayer;
using Multiplayer.Entity.Client;
using Multiplayer.Entity.Interface;
using Multiplayer.Entity.Server;
using PlayerCameraController;
using Riptide;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Scripting;

namespace Evade
{
    public enum EvadeRoundEndReason : byte
    {
        None = 0,
        Survived = 1,
        AllOut = 2,
    }

    public sealed class EvadeClientPlayerStatus
    {
        public ushort PlayerId;
        public EvadeSurvivalStatus Status = EvadeSurvivalStatus.Standing;
        public byte DownCount;
        public ushort CarriedByPlayerId;
        public ushort CarryingPlayerId;
        public float ReviveProgress;
        public ushort RevivingTargetId;
    }

    /// <summary>
    /// Authoritative and client-side coordinator for Evade mode.
    /// Manages nextbot chasers, proximity red filter, round lifecycle, downed/carry/revive,
    /// special rounds, and the Banana Shooter grapple/knockback twist.
    /// </summary>
    [Preserve]
    public class EvadeMode : GameModes
    {
        public const float DefaultRoundDurationSeconds = EvadeRoundLogic.DefaultSurvivalDurationSeconds;
        private const float ChaserBroadcastIntervalSeconds = 0.06f;
        private const float ReviveProgressBroadcastInterval = 0.1f;

        private static int _sessionRoundCounter;
        private static EvadeSpecialRoundType _lastSpecialRound = EvadeSpecialRoundType.None;

        public static EvadeMode Instance { get; private set; }

        private readonly List<EvadeChaserServer> _serverChasers = new List<EvadeChaserServer>();
        private readonly Dictionary<ushort, EvadeChaserVisual> _clientChasers = new Dictionary<ushort, EvadeChaserVisual>();
        private readonly EvadeRoundLogic _roundLogic = new EvadeRoundLogic();
        private readonly EvadeDownedSystem _downedSystem = new EvadeDownedSystem();
        private readonly EvadeKnockbackSystem _knockbackSystem = new EvadeKnockbackSystem();
        private readonly EvadeSpecialEffects _specialEffects = new EvadeSpecialEffects();
        private readonly Dictionary<ushort, EvadeClientPlayerStatus> _clientPlayerStatuses = new Dictionary<ushort, EvadeClientPlayerStatus>();
        private readonly List<EvadePlayerPosition> _positionScratch = new List<EvadePlayerPosition>(32);
        private readonly List<EvadePlayerPosition> _hudTargetScratch = new List<EvadePlayerPosition>(16);
        private readonly List<EvadeShoveTarget> _shoveTargetScratch = new List<EvadeShoveTarget>(16);
        private readonly List<ushort> _revivedScratch = new List<ushort>(8);
        private readonly List<ushort> _changedScratch = new List<ushort>(16);
        private readonly List<ushort> _affectedScratch = new List<ushort>(8);
        private readonly HashSet<ushort> _broadcastDedupScratch = new HashSet<ushort>();

        private EvadeOverlayUI _overlayUI;
        private EvadePlayerPoseController _poseController;
        private ushort _nextChaserId = 1;
        private float _chaserBroadcastTimer;
        private float _reviveSyncTimer;
        private float _chaserSpeedMultiplier = 1f;
        private float _chaserVisibilityAlpha = 1f;
        private float _specialJumpMultiplier = 1f;
        private bool _chasersSpawnedForRound;
        private bool _serverRoundEndCleanedUp;
        private bool _clientRoundEndCleanedUp;
        private bool _localGravityDisabledForCarry;
        private bool _spectateTransitionPending;
        private byte _lastBroadcastStanding = 255;
        private byte _lastBroadcastDowned = 255;
        private byte _lastBroadcastTotal = 255;
        private byte _activeSpecialModifierId;
        private EvadeRoundEndReason _roundEndReason = EvadeRoundEndReason.None;

        private int _clientRoundNumber = 1;
        private byte _clientSpecialModifierId;
        private byte _clientStandingCount;
        private byte _clientDownedCount;
        private byte _clientTotalParticipants;
        private EvadeRoundEndReason _clientEndReason = EvadeRoundEndReason.None;
        private bool _localHoldingRevive;
        private float _reviveRetryTimer;
        private float _localShoveCooldownRemaining;
        private static int _worldObstacleMask = -1;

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
            else
            {
                sceneName = EvadeMapCatalog.GetDisplayName(sceneName);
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
            _poseController = gameObject.AddComponent<EvadePlayerPoseController>();
            _poseController.BindStatuses(_clientPlayerStatuses);
            StartCoroutine(ApplyHudLabelsRoutine(sceneName));
#endif
        }

        protected override void Init()
        {
            base.Init();
            if (!IsAuthoritativeServer)
            {
                return;
            }

            _sessionRoundCounter++;
            _roundEndReason = EvadeRoundEndReason.None;
            _serverRoundEndCleanedUp = false;
            _downedSystem.Reset();
            _knockbackSystem.Reset();

            EvadeSpecialRoundType specialType = EvadeSpecialRounds.PickSpecialRound(
                _sessionRoundCounter,
                Random.Range(0, 1024),
                _lastSpecialRound);
            if (specialType != EvadeSpecialRoundType.None)
            {
                _lastSpecialRound = specialType;
            }

            _activeSpecialModifierId = (byte)specialType;
            EvadeSpecialRoundConfig specialConfig = EvadeSpecialRounds.GetConfig(specialType);
            _chaserSpeedMultiplier = specialConfig.ChaserSpeedMultiplier;
            _chaserVisibilityAlpha = specialConfig.ChaserVisibilityAlpha;
            _specialJumpMultiplier = specialConfig.JumpMultiplier;
            _specialEffects.Apply(specialType);

            List<ushort> standingIds = new List<ushort>();
            foreach (KeyValuePair<ushort, IPlayerServer> kv in ServerPlayer.list)
            {
                IPlayerServer player = kv.Value;
                if (player == null || IsPlayerSpectating(player) || player.Dead)
                {
                    continue;
                }

                standingIds.Add(kv.Key);
                EvadePlayerDownState state = _downedSystem.EnsurePlayer(kv.Key);
                EvadeNetworking.SendPlayerStateToAll(state);
            }

            _roundLogic.BeginRound(_sessionRoundCounter, leftTime, standingIds);
            BroadcastRoundMeta(force: true);

            if (!_chasersSpawnedForRound)
            {
                SpawnRoundChasers(specialConfig.ExtraChaserCount);
            }
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();

            if (IsAuthoritativeServer)
            {
                TickServerRound(Time.fixedDeltaTime);
                TickServerDownedAndCarry(Time.fixedDeltaTime);
                TickServerChasers(Time.fixedDeltaTime);
            }

#if !UNITY_SERVER
            FixedUpdateClientCarryPhysics();
#endif
        }

        private void Update()
        {
#if !UNITY_SERVER
            UpdateClientRedProximityFilter();
            UpdateClientLocalMovementAndActions();
            _specialEffects.UpdateFlashlightAttachment();
            _specialEffects.UpdateDarknessFlicker(Time.time);
            UpdateClientRoundHud();
#endif
        }

        private void OnDestroy()
        {
            _specialEffects.RestoreAll();
            _specialJumpMultiplier = 1f;
            if (_poseController != null)
            {
                _poseController.ResetAllImmediate();
            }

            RestoreLocalMovementOverrides();
#if !UNITY_SERVER
            if (GameUIManager.Instance != null && GameUIManager.Instance.gameModeMap != null)
            {
                EvadeVoteDisplay.RestoreLocalization(GameUIManager.Instance.gameModeMap);
            }
#endif
            ClearServerChasers(broadcastDespawn: false);
            ClearClientChasers();
            _clientPlayerStatuses.Clear();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static void ResetSessionState()
        {
            _sessionRoundCounter = 0;
            _lastSpecialRound = EvadeSpecialRoundType.None;
        }

        public static bool IsPlayerBeingCarriedServer(ushort playerId)
        {
            if (Instance == null || !Instance.IsAuthoritativeServer)
            {
                return false;
            }

            return Instance._downedSystem.IsBeingCarried(playerId);
        }

        public static bool IsPlayerEliminatedForRound(ushort playerId)
        {
            if (Instance == null)
            {
                return false;
            }

            return Instance._downedSystem.IsEliminated(playerId);
        }

        public static bool IsLocalPlayerDownedOrCarried()
        {
            if (Instance == null || NetworkManager.Instance == null || NetworkManager.Instance.Client == null)
            {
                return false;
            }

            ushort localId = NetworkManager.Instance.Client.Id;
            return Instance._clientPlayerStatuses.TryGetValue(localId, out EvadeClientPlayerStatus status)
                && status.Status != EvadeSurvivalStatus.Standing;
        }

        internal static bool IsPlayerSpectating(IPlayerServer player)
        {
            if (player == null)
            {
                return true;
            }

            return player.Specting || (player is ServerPlayer sp && sp.specting);
        }

        public static bool IsAllOutLoss()
        {
            return Instance != null && (Instance._roundLogic.EndedEarlyAllOut || Instance._clientEndReason == EvadeRoundEndReason.AllOut);
        }

        public static IPlayerServer[] SelectRoundWinners(IEnumerable<IPlayerServer> serverPlayers)
        {
            List<IPlayerServer> candidates = new List<IPlayerServer>();
            Dictionary<ushort, IPlayerServer> byId = new Dictionary<ushort, IPlayerServer>();
            if (serverPlayers != null)
            {
                foreach (IPlayerServer player in serverPlayers)
                {
                    if (player == null || player.Eliminated)
                    {
                        continue;
                    }

                    candidates.Add(player);
                    byId[player.Id] = player;
                }
            }

            if (Instance == null)
            {
                candidates.Sort((a, b) => b.StayTime.CompareTo(a.StayTime));
                return candidates.ToArray();
            }

            List<ushort> winnerIds = Instance._roundLogic.DetermineWinners(byId.Keys);
            List<IPlayerServer> winners = new List<IPlayerServer>(winnerIds.Count);
            for (int i = 0; i < winnerIds.Count; i++)
            {
                if (byId.TryGetValue(winnerIds[i], out IPlayerServer sp))
                {
                    winners.Add(sp);
                }
            }

            return winners.ToArray();
        }

        public static bool IsLocalPlayerSurvivorWin(IReadOnlyList<System.Tuple<ushort, string, string>> winners)
        {
            if (winners == null || winners.Count == 0 || IsAllOutLoss())
            {
                return false;
            }

            if (NetworkManager.Instance == null || NetworkManager.Instance.Client == null)
            {
                return false;
            }

            ushort localId = NetworkManager.Instance.Client.Id;
            for (int i = 0; i < winners.Count; i++)
            {
                if (winners[i] != null && winners[i].Item1 == localId)
                {
                    return true;
                }
            }

            if (Instance != null
                && Instance._clientPlayerStatuses.TryGetValue(localId, out EvadeClientPlayerStatus localStatus))
            {
                return localStatus.Status == EvadeSurvivalStatus.Standing
                    || localStatus.Status == EvadeSurvivalStatus.Downed;
            }

            return false;
        }

        public static IPlayerServer[] RankPlayersForRoundEnd(IEnumerable<IPlayerServer> serverPlayers)
        {
            List<IPlayerServer> candidates = new List<IPlayerServer>();
            Dictionary<ushort, IPlayerServer> byId = new Dictionary<ushort, IPlayerServer>();
            if (serverPlayers != null)
            {
                foreach (IPlayerServer player in serverPlayers)
                {
                    if (player == null || player.Eliminated)
                    {
                        continue;
                    }

                    candidates.Add(player);
                    byId[player.Id] = player;
                }
            }

            if (Instance == null)
            {
                candidates.Sort((a, b) => b.StayTime.CompareTo(a.StayTime));
                return candidates.ToArray();
            }

            List<ushort> orderedIds = Instance._roundLogic.RankPlayerIds(byId.Keys);
            List<IPlayerServer> ranked = new List<IPlayerServer>(orderedIds.Count);
            for (int i = 0; i < orderedIds.Count; i++)
            {
                if (byId.TryGetValue(orderedIds[i], out IPlayerServer sp))
                {
                    ranked.Add(sp);
                }
            }

            return ranked.ToArray();
        }

        public void SendLateJoinSnapshot(ushort toClient)
        {
            if (!IsAuthoritativeServer)
            {
                return;
            }

            byte standing = (byte)Mathf.Clamp(_roundLogic.CountByStatus(EvadeSurvivalStatus.Standing), 0, 255);
            byte downed = (byte)Mathf.Clamp(_roundLogic.CountByStatus(EvadeSurvivalStatus.Downed), 0, 255);
            byte total = (byte)Mathf.Clamp(_roundLogic.ActiveParticipantCount(), 0, 255);
            EvadeNetworking.SendRoundMetaToClient(
                toClient,
                _roundLogic.RoundNumber > 0 ? _roundLogic.RoundNumber : _sessionRoundCounter + 1,
                _activeSpecialModifierId,
                standing,
                downed,
                total,
                (byte)_roundEndReason);

            foreach (EvadePlayerDownState state in _downedSystem.States.Values)
            {
                EvadeNetworking.SendPlayerStateToClient(toClient, state);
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

        [Preserve]
        [MessageHandler((ushort)ServerToClientId.EvadeSync, NetworkManager.PlayerHostedDemoMessageHandlerGroupId)]
        private static void HandleEvadeSync(Message message)
        {
            if (Instance == null)
            {
                return;
            }

            EvadeSyncOpcode opcode = (EvadeSyncOpcode)message.GetByte();
            Instance.HandleClientSyncMessage(opcode, message);
        }

        [Preserve]
        [MessageHandler((ushort)ClientToServerId.EvadeAction, NetworkServerManager.PlayerHostedDemoMessageHandlerGroupId)]
        private static void HandleEvadeAction(ushort fromClient, Message message)
        {
            if (Instance == null)
            {
                return;
            }

            EvadeActionOpcode opcode = (EvadeActionOpcode)message.GetByte();
            Instance.HandleServerActionMessage(fromClient, opcode, message);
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
                case EvadeSyncOpcode.RoundMeta:
                    {
                        _clientRoundNumber = message.GetInt();
                        _clientSpecialModifierId = message.GetByte();
                        _clientStandingCount = message.GetByte();
                        _clientDownedCount = message.GetByte();
                        _clientTotalParticipants = message.GetByte();
                        _clientEndReason = (EvadeRoundEndReason)message.GetByte();
                        ApplyClientSpecialModifier((EvadeSpecialRoundType)_clientSpecialModifierId);
                    }
                    break;
                case EvadeSyncOpcode.PlayerState:
                    {
                        ushort playerId = message.GetUShort();
                        if (!_clientPlayerStatuses.TryGetValue(playerId, out EvadeClientPlayerStatus status))
                        {
                            status = new EvadeClientPlayerStatus { PlayerId = playerId };
                            _clientPlayerStatuses[playerId] = status;
                        }

                        status.Status = (EvadeSurvivalStatus)message.GetByte();
                        status.DownCount = message.GetByte();
                        status.CarriedByPlayerId = message.GetUShort();
                        status.CarryingPlayerId = message.GetUShort();
                        status.ReviveProgress = message.GetFloat();
                        status.RevivingTargetId = message.UnreadLength >= sizeof(ushort)
                            ? message.GetUShort()
                            : (ushort)0;
                        ApplyClientPlayerVisualMarker(status);
                        MaybeScheduleSpectateForLocalElimination(status);
                    }
                    break;
                case EvadeSyncOpcode.PlayerRemoved:
                    {
                        ushort removedPlayerId = message.GetUShort();
                        _clientPlayerStatuses.Remove(removedPlayerId);
                        if (_poseController != null)
                        {
                            _poseController.ClearPlayer(removedPlayerId);
                        }
#if !UNITY_SERVER
                        if (ClientPlayer.list.TryGetValue(removedPlayerId, out ClientPlayer removedCp)
                            && removedCp != null
                            && !removedCp.IsLocal
                            && removedCp.playerState != null)
                        {
                            removedCp.playerState.ClearOutline();
                        }
#endif
                    }
                    break;
                case EvadeSyncOpcode.KnockbackEffect:
                    {
                        ushort actorId = message.GetUShort();
                        byte hitCount = message.GetByte();
                        for (int i = 0; i < hitCount; i++)
                        {
                            ushort chaserId = message.GetUShort();
                            if (_clientChasers.TryGetValue(chaserId, out EvadeChaserVisual visual) && visual != null)
                            {
                                visual.TriggerKnockbackFlash(0.6f);
                            }
                        }

                        if (NetworkManager.Instance != null
                            && NetworkManager.Instance.Client != null
                            && actorId == NetworkManager.Instance.Client.Id)
                        {
                            _localShoveCooldownRemaining = EvadeKnockbackSystem.ShoveCooldownSeconds;
                            if (AudioManager.Instance != null)
                            {
                                AudioManager.Instance.Play("Swing");
                            }

                            if (GameManager.Instance != null
                                && GameManager.Instance.setting != null
                                && GameManager.Instance.setting.cameraShake
                                && CameraShaker.Instance != null)
                            {
                                float shakeMag = hitCount > 0 ? 4.0f : 1.5f;
                                CameraShaker.Instance.ShakeOnce(shakeMag, 3f, 0.08f, 0.28f);
                            }
                        }
                    }
                    break;
            }
        }

        public void HandleServerActionMessage(ushort fromClient, EvadeActionOpcode opcode, Message message)
        {
            if (!IsAuthoritativeServer || !started || stopped)
            {
                return;
            }

            GatherServerPlayerPositions(_positionScratch);

            switch (opcode)
            {
                case EvadeActionOpcode.ToggleCarry:
                    {
                        _affectedScratch.Clear();
                        if (_downedSystem.TryToggleCarry(fromClient, _positionScratch, out ushort targetId, out _, _affectedScratch))
                        {
                            _affectedScratch.Add(fromClient);
                            if (targetId != 0)
                            {
                                _affectedScratch.Add(targetId);
                            }

                            BroadcastAffectedPlayerStates(_affectedScratch);
                        }
                    }
                    break;
                case EvadeActionOpcode.SetReviveHold:
                    {
                        bool holding = message.GetBool();
                        if (_downedSystem.SetReviveHold(fromClient, holding, _positionScratch, out ushort affectedTargetId))
                        {
                            BroadcastPlayerDownState(fromClient);
                            if (affectedTargetId != 0)
                            {
                                BroadcastPlayerDownState(affectedTargetId);
                            }
                        }
                    }
                    break;
                case EvadeActionOpcode.ShoveChaser:
                    {
                        Vector3 aimForward = message.GetVector3();
                        HandleServerShove(fromClient, aimForward);
                    }
                    break;
            }
        }

        private void HandleServerShove(ushort actorId, Vector3 aimForward)
        {
            if (!_downedSystem.IsStanding(actorId))
            {
                return;
            }

            if (!ServerPlayer.list.TryGetValue(actorId, out IPlayerServer actor)
                || actor == null
                || actor.PlayerTransform == null
                || IsPlayerSpectating(actor)
                || actor.Dead)
            {
                return;
            }

            double now = Time.timeAsDouble;
            if (!_knockbackSystem.TryConsumeCooldown(actorId, now, out _))
            {
                return;
            }

            _shoveTargetScratch.Clear();
            for (int i = 0; i < _serverChasers.Count; i++)
            {
                EvadeChaserServer chaser = _serverChasers[i];
                if (chaser == null)
                {
                    continue;
                }

                Vector3 cp = chaser.transform.position;
                _shoveTargetScratch.Add(new EvadeShoveTarget(chaser.ChaserId, cp.x, cp.y, cp.z));
            }

            Vector3 origin = actor.PlayerTransform.position;
            List<EvadeShoveHit> hits = EvadeKnockbackSystem.EvaluateShoveHits(
                origin.x,
                origin.y,
                origin.z,
                aimForward.x,
                aimForward.z,
                _shoveTargetScratch);

            for (int i = 0; i < hits.Count; i++)
            {
                EvadeShoveHit hit = hits[i];
                for (int j = 0; j < _serverChasers.Count; j++)
                {
                    EvadeChaserServer chaser = _serverChasers[j];
                    if (chaser != null && chaser.ChaserId == hit.ChaserId)
                    {
                        chaser.ApplyKnockback(
                            new Vector3(hit.DirX, 0f, hit.DirZ),
                            EvadeKnockbackSystem.ShoveImpulseSpeed,
                            EvadeKnockbackSystem.ShoveStaggerSeconds);
                        break;
                    }
                }
            }

            EvadeNetworking.SendKnockbackEffectToAll(actorId, hits);
        }

        private void TickServerRound(float deltaTime)
        {
            if (stopped)
            {
                if (!_serverRoundEndCleanedUp)
                {
                    _serverRoundEndCleanedUp = true;
                    _specialEffects.RestoreAll();
                    _specialJumpMultiplier = 1f;
                    if (_roundEndReason == EvadeRoundEndReason.None && _roundLogic.RoundNumber > 0)
                    {
                        _roundEndReason = EvadeRoundEndReason.Survived;
                        BroadcastRoundMeta(force: true);
                    }
                }

                return;
            }

            if (!started || !_roundLogic.IsActive)
            {
                return;
            }

            List<ushort> disconnected = null;
            foreach (KeyValuePair<ushort, EvadeParticipantRecord> kv in _roundLogic.Participants)
            {
                if (!ServerPlayer.list.TryGetValue(kv.Key, out IPlayerServer player) || player == null)
                {
                    if (disconnected == null)
                    {
                        disconnected = new List<ushort>();
                    }

                    disconnected.Add(kv.Key);
                    continue;
                }

                if (IsPlayerSpectating(player))
                {
                    if (kv.Value.Status != EvadeSurvivalStatus.Spectating)
                    {
                        _affectedScratch.Clear();
                        EvadePlayerDownState ds = _downedSystem.SetSpectating(kv.Key, _affectedScratch);
                        _roundLogic.SetPlayerStatus(kv.Key, EvadeSurvivalStatus.Spectating, ds.DownCount);
                        EvadeNetworking.SendPlayerStateToAll(ds);
                        BroadcastAffectedPlayerStates(_affectedScratch);
                    }
                }
                else if (player.Dead || player.Health <= 0)
                {
                    if (kv.Value.Status != EvadeSurvivalStatus.Eliminated)
                    {
                        _affectedScratch.Clear();
                        EvadePlayerDownState ds = _downedSystem.ForceEliminate(kv.Key, _affectedScratch);
                        _roundLogic.SetPlayerStatus(kv.Key, EvadeSurvivalStatus.Eliminated, ds.DownCount);
                        EvadeNetworking.SendPlayerStateToAll(ds);
                        BroadcastAffectedPlayerStates(_affectedScratch);
                    }
                }
                else
                {
                    player.StayTime = Mathf.RoundToInt(kv.Value.SurvivedSeconds);
                }
            }

            if (disconnected != null)
            {
                for (int i = 0; i < disconnected.Count; i++)
                {
                    ushort dcId = disconnected[i];
                    _roundLogic.RemoveParticipant(dcId);
                    _affectedScratch.Clear();
                    _downedSystem.HandleDisconnect(dcId, _affectedScratch);
                    _knockbackSystem.RemovePlayer(dcId);
                    BroadcastAffectedPlayerStates(_affectedScratch);
                    EvadeNetworking.SendPlayerRemovedToAll(dcId);
                }
            }

            foreach (KeyValuePair<ushort, IPlayerServer> kv in ServerPlayer.list)
            {
                IPlayerServer player = kv.Value;
                if (player == null || IsPlayerSpectating(player) || player.Dead || player.Health <= 0)
                {
                    continue;
                }

                if (!_roundLogic.Participants.ContainsKey(kv.Key))
                {
                    _roundLogic.RegisterParticipant(kv.Key, EvadeSurvivalStatus.Standing);
                    EvadePlayerDownState ds = _downedSystem.EnsurePlayer(kv.Key);
                    EvadeNetworking.SendPlayerStateToAll(ds);
                }
            }

            bool shouldEndRound = _roundLogic.Tick(deltaTime);
            if (shouldEndRound)
            {
                _roundEndReason = _roundLogic.EndedEarlyAllOut
                    ? EvadeRoundEndReason.AllOut
                    : EvadeRoundEndReason.Survived;
                BroadcastRoundMeta(force: true);

                if (NetworkServerManager.Instance != null)
                {
                    NetworkServerManager.Instance.StopGame();
                }

                return;
            }

            BroadcastRoundMeta(force: false);
        }

        private void TickServerDownedAndCarry(float deltaTime)
        {
            if (!started || stopped)
            {
                return;
            }

            // Mirror carried players onto their carrier's server transform (wall-safe).
            foreach (EvadePlayerDownState state in _downedSystem.States.Values)
            {
                if (state.IsDowned && state.CarriedByPlayerId != 0)
                {
                    if (ServerPlayer.list.TryGetValue(state.CarriedByPlayerId, out IPlayerServer carrier)
                        && carrier != null && carrier.PlayerTransform != null
                        && ServerPlayer.list.TryGetValue(state.PlayerId, out IPlayerServer carried)
                        && carried != null && carried.PlayerTransform != null)
                    {
                        carried.PlayerTransform.position = ComputeSafeCarryPosition(
                            carrier.PlayerTransform.position,
                            carrier.PlayerTransform.forward,
                            0.45f);
                    }
                }
            }

            GatherServerPlayerPositions(_positionScratch);
            _revivedScratch.Clear();
            _changedScratch.Clear();
            _downedSystem.Tick(deltaTime, _positionScratch, _revivedScratch, _changedScratch);

            for (int i = 0; i < _revivedScratch.Count; i++)
            {
                ushort revivedId = _revivedScratch[i];
                if (_downedSystem.TryGetState(revivedId, out EvadePlayerDownState revivedState))
                {
                    _roundLogic.SetPlayerStatus(revivedId, EvadeSurvivalStatus.Standing, revivedState.DownCount);
                }
            }

            if (_changedScratch.Count > 0)
            {
                HashSet<ushort> sent = new HashSet<ushort>();
                for (int i = 0; i < _changedScratch.Count; i++)
                {
                    ushort id = _changedScratch[i];
                    if (sent.Add(id))
                    {
                        BroadcastPlayerDownState(id);
                    }
                }
            }

            // Periodically sync active revive progress bars to clients.
            _reviveSyncTimer += deltaTime;
            if (_reviveSyncTimer >= ReviveProgressBroadcastInterval)
            {
                _reviveSyncTimer = 0f;
                foreach (EvadePlayerDownState state in _downedSystem.States.Values)
                {
                    if (state.IsDowned && state.ReviveProgress > 0f)
                    {
                        EvadeNetworking.SendPlayerStateToAll(state);
                    }
                }
            }
        }

        private void BroadcastPlayerDownState(ushort playerId)
        {
            if (_downedSystem.TryGetState(playerId, out EvadePlayerDownState state))
            {
                EvadeNetworking.SendPlayerStateToAll(state);
            }
        }

        private void BroadcastAffectedPlayerStates(List<ushort> affectedIds)
        {
            if (affectedIds == null || affectedIds.Count == 0)
            {
                return;
            }

            _broadcastDedupScratch.Clear();
            for (int i = 0; i < affectedIds.Count; i++)
            {
                ushort id = affectedIds[i];
                if (id != 0 && _broadcastDedupScratch.Add(id))
                {
                    BroadcastPlayerDownState(id);
                }
            }
        }

        private void GatherServerPlayerPositions(List<EvadePlayerPosition> output)
        {
            output.Clear();
            foreach (KeyValuePair<ushort, IPlayerServer> kv in ServerPlayer.list)
            {
                IPlayerServer player = kv.Value;
                if (player == null || player.PlayerTransform == null || IsPlayerSpectating(player) || player.Dead)
                {
                    continue;
                }

                Vector3 p = player.PlayerTransform.position;
                Vector3 fwd = player.PlayerTransform.forward;
                output.Add(new EvadePlayerPosition(kv.Key, p.x, p.y, p.z, fwd.x, fwd.z));
            }
        }

        private void BroadcastRoundMeta(bool force)
        {
            byte standing = (byte)Mathf.Clamp(_roundLogic.CountByStatus(EvadeSurvivalStatus.Standing), 0, 255);
            byte downed = (byte)Mathf.Clamp(_roundLogic.CountByStatus(EvadeSurvivalStatus.Downed), 0, 255);
            byte total = (byte)Mathf.Clamp(_roundLogic.ActiveParticipantCount(), 0, 255);

            if (!force
                && standing == _lastBroadcastStanding
                && downed == _lastBroadcastDowned
                && total == _lastBroadcastTotal)
            {
                return;
            }

            _lastBroadcastStanding = standing;
            _lastBroadcastDowned = downed;
            _lastBroadcastTotal = total;

            EvadeNetworking.SendRoundMetaToAll(
                _roundLogic.RoundNumber,
                _activeSpecialModifierId,
                standing,
                downed,
                total,
                (byte)_roundEndReason);
        }

        private void SpawnRoundChasers(int extraChaserCount = 0)
        {
            ClearServerChasers(broadcastDespawn: true);

            int playerCount = ServerPlayer.list != null ? ServerPlayer.list.Count : 1;
            int desiredCount = EvadeChaserBrain.ChooseNormalChaserCount(playerCount, Random.Range(0, 1024))
                + Mathf.Max(0, extraChaserCount);
            List<byte> selectedVariants = EvadeAssetLibrary.SelectRoundVariantIndices(desiredCount);
            List<Vector3> spawnPositions = SelectChaserSpawnPositions(desiredCount);

            for (int i = 0; i < desiredCount; i++)
            {
                ushort chaserId = _nextChaserId++;
                if (_nextChaserId == ushort.MaxValue || _nextChaserId == 0)
                {
                    _nextChaserId = 1;
                }

                byte variantIndex = i < selectedVariants.Count ? selectedVariants[i] : (byte)(i % 4);
                Vector3 pos = i < spawnPositions.Count ? spawnPositions[i] : Vector3.zero;

                GameObject chaserGo = new GameObject($"EvadeChaserServer_{chaserId}");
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

                if (chasingAllowed && chaser.Brain.State != EvadeChaserState.Staggered)
                {
                    CheckChaserPlayerContacts(chaser);
                }
            }

            _chaserBroadcastTimer += deltaTime;
            if (_chaserBroadcastTimer >= ChaserBroadcastIntervalSeconds)
            {
                _chaserBroadcastTimer = 0f;
                EvadeNetworking.SendChaserPositionsToAll(_serverChasers);
            }
        }

        private void CheckChaserPlayerContacts(EvadeChaserServer chaser)
        {
            foreach (KeyValuePair<ushort, IPlayerServer> kv in ServerPlayer.list)
            {
                IPlayerServer player = kv.Value;
                if (player == null || player.PlayerTransform == null || IsPlayerSpectating(player) || player.Dead || player.Health <= 0)
                {
                    continue;
                }

                if (!_downedSystem.IsStanding(kv.Key))
                {
                    continue;
                }

                if (!chaser.IsTouchingPosition(player.PlayerTransform.position))
                {
                    continue;
                }

                _affectedScratch.Clear();
                EvadeDownOutcome outcome = _downedSystem.TryDownPlayer(kv.Key, out EvadePlayerDownState afterState, _affectedScratch);
                if (outcome == EvadeDownOutcome.Ignored)
                {
                    continue;
                }

                BroadcastAffectedPlayerStates(_affectedScratch);

                if (outcome == EvadeDownOutcome.Downed)
                {
                    _roundLogic.SetPlayerStatus(kv.Key, EvadeSurvivalStatus.Downed, afterState.DownCount);
                    EvadeNetworking.SendPlayerStateToAll(afterState);
                }
                else if (outcome == EvadeDownOutcome.Eliminated)
                {
                    _roundLogic.SetPlayerStatus(kv.Key, EvadeSurvivalStatus.Eliminated, afterState.DownCount);
                    EvadeNetworking.SendPlayerStateToAll(afterState);
                    player.Kill(3000, false, false, false, 1000, ServerPlayer.DamageType.Enemy);
                    if (player is ServerPlayer serverPlayer)
                    {
                        serverPlayer.CancelInvoke(nameof(ServerPlayer.Respawn));
                    }
                }

                BroadcastRoundMeta(force: true);
            }
        }

        private bool CanChaserTargetPlayer(ushort playerId)
        {
            if (!ServerPlayer.list.TryGetValue(playerId, out IPlayerServer player) || player == null)
            {
                return false;
            }

            if (IsPlayerSpectating(player) || player.Dead || player.Health <= 0)
            {
                return false;
            }

            return _downedSystem.IsStanding(playerId);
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

        private void ApplyClientPlayerVisualMarker(EvadeClientPlayerStatus status)
        {
#if UNITY_SERVER
            return;
#else
            if (!ClientPlayer.list.TryGetValue(status.PlayerId, out ClientPlayer cp) || cp == null || cp.playerState == null)
            {
                return;
            }

            if (status.Status == EvadeSurvivalStatus.Downed)
            {
                if (!cp.IsLocal)
                {
                    ushort localId = NetworkManager.Instance != null && NetworkManager.Instance.Client != null
                        ? NetworkManager.Instance.Client.Id
                        : (ushort)0;
                    if (localId != 0 && status.CarriedByPlayerId == localId)
                    {
                        cp.playerState.ClearOutline();
                    }
                    else
                    {
                        cp.playerState.OutlineDisplay(new Color(1f, 0.45f, 0.1f, 1f), Outline.Mode.OutlineAll);
                    }
                }
                else if (cp.playerState.grappling != null && cp.playerState.grappling.IsGrappling())
                {
                    cp.playerState.grappling.StopGrapple(new InputAction.CallbackContext());
                }
            }
            else if (!cp.IsLocal)
            {
                cp.playerState.ClearOutline();
            }
#endif
        }

        private void MaybeScheduleSpectateForLocalElimination(EvadeClientPlayerStatus status)
        {
#if UNITY_SERVER
            return;
#else
            if (_spectateTransitionPending
                || stopped
                || status == null
                || status.Status != EvadeSurvivalStatus.Eliminated
                || NetworkManager.Instance == null
                || NetworkManager.Instance.Client == null
                || status.PlayerId != NetworkManager.Instance.Client.Id)
            {
                return;
            }

            _spectateTransitionPending = true;
            StartCoroutine(StartSpectateAfterEliminationRoutine());
#endif
        }

        private IEnumerator StartSpectateAfterEliminationRoutine()
        {
#if !UNITY_SERVER
            yield return new WaitForSeconds(1.25f);
            _spectateTransitionPending = false;

            if (stopped || ClientPlayer.LocalPlayer == null || !ClientPlayer.LocalPlayer.Dead || ClientPlayer.LocalPlayer.specting)
            {
                yield break;
            }

            if (SpectateMovement.Instance != null)
            {
                SpectateMovement.Instance.StartSpect();
            }
#else
            yield break;
#endif
        }

        private void FixedUpdateClientCarryPhysics()
        {
#if UNITY_SERVER
            return;
#else
            PlayerMovement pm = PlayerMovement.Instance;
            if (pm == null)
            {
                return;
            }

            Rigidbody rb = pm.GetComponent<Rigidbody>();
            if (rb == null)
            {
                return;
            }

            bool carriedNow = false;
            if (!stopped
                && NetworkManager.Instance != null
                && NetworkManager.Instance.Client != null
                && ClientPlayer.LocalPlayer != null
                && !ClientPlayer.LocalPlayer.Dead
                && !ClientPlayer.LocalPlayer.specting
                && _clientPlayerStatuses.TryGetValue(NetworkManager.Instance.Client.Id, out EvadeClientPlayerStatus localStatus)
                && localStatus.Status == EvadeSurvivalStatus.Downed
                && localStatus.CarriedByPlayerId != 0
                && ClientPlayer.list.TryGetValue(localStatus.CarriedByPlayerId, out ClientPlayer carrier)
                && carrier != null
                && carrier.player != null)
            {
                carriedNow = true;
                Vector3 carryPos = ComputeSafeCarryPosition(
                    carrier.player.transform.position,
                    carrier.player.transform.forward,
                    0.55f);

                if (rb.useGravity)
                {
                    rb.useGravity = false;
                    _localGravityDisabledForCarry = true;
                }

                rb.velocity = Vector3.zero;
                rb.MovePosition(Vector3.Lerp(rb.position, carryPos, Mathf.Clamp01(Time.fixedDeltaTime * 22f)));
            }

            if (!carriedNow && _localGravityDisabledForCarry)
            {
                rb.useGravity = true;
                _localGravityDisabledForCarry = false;
            }
#endif
        }

        private void UpdateClientLocalMovementAndActions()
        {
#if UNITY_SERVER
            return;
#else
            if (NetworkManager.Instance == null || NetworkManager.Instance.Client == null || ClientPlayer.LocalPlayer == null)
            {
                return;
            }

            if (stopped)
            {
                if (!_clientRoundEndCleanedUp)
                {
                    _clientRoundEndCleanedUp = true;
                    _specialEffects.RestoreAll();
                    _specialJumpMultiplier = 1f;
                    if (_poseController != null)
                    {
                        _poseController.SetRoundStopped(true);
                    }

                    RestoreLocalMovementOverrides();
                    if (_localHoldingRevive)
                    {
                        _localHoldingRevive = false;
                        EvadeNetworking.SendReviveHoldToServer(false);
                    }
                }

                return;
            }

            ushort localId = NetworkManager.Instance.Client.Id;
            _clientPlayerStatuses.TryGetValue(localId, out EvadeClientPlayerStatus localStatus);
            EvadeSurvivalStatus survival = localStatus != null ? localStatus.Status : EvadeSurvivalStatus.Standing;

            PlayerMovement pm = PlayerMovement.Instance;
            float baseJump = (PerkManager.Instance != null && PerkManager.Instance.HasPerk(Perk.Forg) ? 1.35f : 1f) * _specialJumpMultiplier;

            if (pm != null && !ClientPlayer.LocalPlayer.Dead && !ClientPlayer.LocalPlayer.specting)
            {
                if (survival == EvadeSurvivalStatus.Downed)
                {
                    bool isCarried = localStatus != null && localStatus.CarriedByPlayerId != 0;
                    pm.moveSpeedFactor = isCarried ? 0f : EvadeDownedSystem.CrawlSpeedFactor;
                    pm.jumpFactor = 0f;
                }
                else
                {
                    bool carrying = localStatus != null && localStatus.CarryingPlayerId != 0;
                    pm.moveSpeedFactor = carrying ? EvadeDownedSystem.CarrySpeedFactor : 1f;
                    pm.jumpFactor = baseJump;
                }
            }

            if (_localShoveCooldownRemaining > 0f)
            {
                _localShoveCooldownRemaining = Mathf.Max(0f, _localShoveCooldownRemaining - Time.deltaTime);
            }

            bool scoreboardOpen = GameUIManager.Instance != null
                && GameUIManager.Instance.scoreBoard != null
                && GameUIManager.Instance.scoreBoard.activeSelf;

            // Standing player inputs: Q to carry / set down, hold E to revive, LMB/F to shove chasers.
            bool canAct = started
                && !stopped
                && survival == EvadeSurvivalStatus.Standing
                && !ClientPlayer.LocalPlayer.Dead
                && !ClientPlayer.LocalPlayer.specting
                && !scoreboardOpen
                && !NetworkManager.Instance.CantPlay();

            if (!canAct)
            {
                if (_localHoldingRevive)
                {
                    _localHoldingRevive = false;
                    EvadeNetworking.SendReviveHoldToServer(false);
                }

                return;
            }

            if (Input.GetKeyDown(KeyCode.Q))
            {
                EvadeNetworking.SendToggleCarryToServer();
            }

            if (_localShoveCooldownRemaining <= 0f
                && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.F)))
            {
                Vector3 aimDir = Vector3.forward;
                if (MoveCamera.Instance != null && MoveCamera.Instance.camTransform != null)
                {
                    aimDir = MoveCamera.Instance.camTransform.forward;
                }
                else if (ClientPlayer.LocalPlayer.player != null)
                {
                    aimDir = ClientPlayer.LocalPlayer.player.transform.forward;
                }

                _localShoveCooldownRemaining = EvadeKnockbackSystem.ShoveCooldownSeconds;
                EvadeNetworking.SendShoveToServer(aimDir);
            }

            bool holdingE = Input.GetKey(KeyCode.E);
            if (holdingE != _localHoldingRevive)
            {
                _localHoldingRevive = holdingE;
                _reviveRetryTimer = 0f;
                EvadeNetworking.SendReviveHoldToServer(holdingE);
            }
            else if (holdingE)
            {
                _reviveRetryTimer += Time.deltaTime;
                if (_reviveRetryTimer >= 0.25f)
                {
                    _reviveRetryTimer = 0f;
                    EvadeNetworking.SendReviveHoldToServer(true);
                }
            }
#endif
        }

        private void RestoreLocalMovementOverrides()
        {
#if !UNITY_SERVER
            if (PlayerMovement.Instance != null)
            {
                PlayerMovement.Instance.moveSpeedFactor = 1f;
                PlayerMovement.Instance.jumpFactor = PerkManager.Instance != null && PerkManager.Instance.HasPerk(Perk.Forg) ? 1.35f : 1f;
                if (_localGravityDisabledForCarry)
                {
                    Rigidbody rb = PlayerMovement.Instance.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        rb.useGravity = true;
                    }

                    _localGravityDisabledForCarry = false;
                }
            }

            if (MoveCamera.Instance != null)
            {
                MoveCamera.Instance.vaultOffset = Vector3.zero;
                MoveCamera.Instance.ResetEvadeCameraOverrides();
            }
#endif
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
            if (ClientPlayer.LocalPlayer != null && ClientPlayer.LocalPlayer.player != null && !ClientPlayer.LocalPlayer.specting && !ClientPlayer.LocalPlayer.Dead)
            {
                viewerPos = ClientPlayer.LocalPlayer.player.transform.position;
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

        private void UpdateClientRoundHud()
        {
            if (_overlayUI == null)
            {
                return;
            }

            bool hideOverlay = (LoadingManager.Instance != null && LoadingManager.Instance.isLoading)
                || (GameUIManager.Instance != null && GameUIManager.Instance.scoreBoard != null && GameUIManager.Instance.scoreBoard.activeSelf)
                || (NetworkManager.Instance != null && NetworkManager.Instance.CantPlay());
            _overlayUI.SetHudVisible(!hideOverlay);

            if (stopped)
            {
                if (_clientEndReason == EvadeRoundEndReason.AllOut)
                {
                    _overlayUI.SetBanner("EVERYONE IS OUT — NEXTBOTS WIN!", new Color(1f, 0.25f, 0.22f, 1f));
                }
                else
                {
                    _overlayUI.SetBanner("SURVIVORS WIN!", new Color(0.28f, 1f, 0.45f, 1f));
                }

                _overlayUI.SetPrompt(string.Empty);
                _overlayUI.SetStatus(string.Empty);
                _overlayUI.SetReviveProgress(false, 0f, string.Empty);
                return;
            }

            if (!started)
            {
                uint currentTick = NetworkManager.Instance != null ? NetworkManager.Instance.ServerTick : 0;
                if (StartTick > currentTick)
                {
                    int countdown = Mathf.CeilToInt((StartTick - currentTick) * 0.02f);
                    _overlayUI.SetBanner($"EVADE — GET READY ({countdown})", new Color(1f, 0.88f, 0.25f, 1f));
                }
                else
                {
                    _overlayUI.SetBanner("EVADE — WAITING FOR ROUND", new Color(1f, 0.88f, 0.25f, 1f));
                }

                _overlayUI.SetPrompt(string.Empty);
                _overlayUI.SetStatus(string.Empty);
                _overlayUI.SetReviveProgress(false, 0f, string.Empty);
                return;
            }

            EvadeSpecialRoundType activeSpecial = (EvadeSpecialRoundType)_clientSpecialModifierId;
            if (activeSpecial != EvadeSpecialRoundType.None)
            {
                EvadeSpecialRoundConfig cfg = EvadeSpecialRounds.GetConfig(activeSpecial);
                _overlayUI.SetBanner(cfg.BannerText, new Color(1f, 0.55f, 0.15f, 1f));
            }
            else
            {
                _overlayUI.SetBanner(string.Empty, Color.white);
            }

            string aliveText = EvadeRoundLogic.FormatAliveStatus(
                _clientStandingCount,
                _clientDownedCount,
                _clientTotalParticipants);
            string shoveText = _localShoveCooldownRemaining > 0.05f
                ? $"SHOVE [LMB/F]: {_localShoveCooldownRemaining:0.0}s  |  GRAPPLE [RMB]: READY"
                : "SHOVE [LMB/F]: READY  |  GRAPPLE [RMB]: READY";
            _overlayUI.SetStatus(string.IsNullOrEmpty(aliveText) ? shoveText : $"{aliveText}   |   {shoveText}");
            _overlayUI.SetPrompt(BuildLocalInteractionPrompt());
            UpdateReviveProgressHud();
        }

        private void UpdateReviveProgressHud()
        {
            if (_overlayUI == null
                || NetworkManager.Instance == null
                || NetworkManager.Instance.Client == null
                || ClientPlayer.LocalPlayer == null
                || ClientPlayer.LocalPlayer.Dead
                || ClientPlayer.LocalPlayer.specting)
            {
                if (_overlayUI != null)
                {
                    _overlayUI.SetReviveProgress(false, 0f, string.Empty);
                }

                return;
            }

            ushort localId = NetworkManager.Instance.Client.Id;
            if (!_clientPlayerStatuses.TryGetValue(localId, out EvadeClientPlayerStatus localStatus) || localStatus == null)
            {
                _overlayUI.SetReviveProgress(false, 0f, string.Empty);
                return;
            }

            // Downed player sees the progress ring/bar when a teammate is reviving them.
            if (localStatus.Status == EvadeSurvivalStatus.Downed)
            {
                bool beingRevivedNow = localStatus.ReviveProgress > 0.001f;
                if (!beingRevivedNow)
                {
                    foreach (EvadeClientPlayerStatus other in _clientPlayerStatuses.Values)
                    {
                        if (other != null && other.RevivingTargetId == localId)
                        {
                            beingRevivedNow = true;
                            break;
                        }
                    }
                }

                if (beingRevivedNow)
                {
                    int pct = Mathf.Clamp(Mathf.RoundToInt(localStatus.ReviveProgress * 100f), 0, 100);
                    _overlayUI.SetReviveProgress(true, localStatus.ReviveProgress, $"BEING REVIVED  {pct}%");
                    return;
                }
            }

            // Reviver sees the progress ring/bar immediately while holding E on a downed teammate.
            if (localStatus.Status == EvadeSurvivalStatus.Standing
                && localStatus.RevivingTargetId != 0
                && _clientPlayerStatuses.TryGetValue(localStatus.RevivingTargetId, out EvadeClientPlayerStatus targetStatus)
                && targetStatus != null
                && targetStatus.Status == EvadeSurvivalStatus.Downed)
            {
                int pct = Mathf.Clamp(Mathf.RoundToInt(targetStatus.ReviveProgress * 100f), 0, 100);
                _overlayUI.SetReviveProgress(true, targetStatus.ReviveProgress, $"REVIVING TEAMMATE  {pct}%");
                return;
            }

            _overlayUI.SetReviveProgress(false, 0f, string.Empty);
        }

        private void ApplyClientSpecialModifier(EvadeSpecialRoundType type)
        {
            EvadeSpecialRoundConfig config = EvadeSpecialRounds.GetConfig(type);
            _chaserVisibilityAlpha = config.ChaserVisibilityAlpha;
            _specialJumpMultiplier = config.JumpMultiplier;
            _specialEffects.Apply(type);

            foreach (KeyValuePair<ushort, EvadeChaserVisual> kv in _clientChasers)
            {
                if (kv.Value != null)
                {
                    kv.Value.SetVisibilityAlpha(_chaserVisibilityAlpha);
                }
            }
        }

        private string BuildLocalInteractionPrompt()
        {
            if (NetworkManager.Instance == null || NetworkManager.Instance.Client == null || ClientPlayer.LocalPlayer == null)
            {
                return string.Empty;
            }

            ushort localId = NetworkManager.Instance.Client.Id;
            _clientPlayerStatuses.TryGetValue(localId, out EvadeClientPlayerStatus localStatus);

            if (localStatus != null)
            {
                if (localStatus.Status == EvadeSurvivalStatus.Eliminated)
                {
                    return "ELIMINATED (3RD DOWN) — SPECTATING UNTIL NEXT ROUND";
                }

                if (localStatus.Status == EvadeSurvivalStatus.Downed)
                {
                    int downsLeft = Mathf.Max(0, EvadeDownedSystem.MaxDownsBeforeElimination - localStatus.DownCount);
                    if (localStatus.ReviveProgress > 0.01f)
                    {
                        int pct = Mathf.Clamp(Mathf.RoundToInt(localStatus.ReviveProgress * 100f), 0, 100);
                        return $"BEING REVIVED... {pct}%";
                    }

                    if (localStatus.CarriedByPlayerId != 0)
                    {
                        return $"BEING CARRIED TO SAFETY  ({downsLeft} DOWN{(downsLeft == 1 ? string.Empty : "S")} LEFT)";
                    }

                    if (_clientTotalParticipants <= 1)
                    {
                        return "CAUGHT BY NEXTBOT — ROUND ENDING...";
                    }

                    return $"DOWNED — CRAWL TO TEAMMATES  (DOWN {localStatus.DownCount}/{EvadeDownedSystem.MaxDownsBeforeElimination})";
                }

                if (localStatus.CarryingPlayerId != 0)
                {
                    return "[Q] SET DOWN TEAMMATE";
                }
            }

            if (ClientPlayer.LocalPlayer.player == null)
            {
                return string.Empty;
            }

            if (localStatus != null
                && localStatus.RevivingTargetId != 0
                && _clientPlayerStatuses.TryGetValue(localStatus.RevivingTargetId, out EvadeClientPlayerStatus activeReviveTarget)
                && activeReviveTarget != null
                && activeReviveTarget.Status == EvadeSurvivalStatus.Downed)
            {
                int pct = Mathf.Clamp(Mathf.RoundToInt(activeReviveTarget.ReviveProgress * 100f), 0, 100);
                return $"REVIVING TEAMMATE... {pct}%  (HOLD [E])";
            }

            Vector3 localPos = ClientPlayer.LocalPlayer.player.transform.position;
            Vector3 localFwd = ClientPlayer.LocalPlayer.player.transform.forward;
            if (MoveCamera.Instance != null && MoveCamera.Instance.camTransform != null)
            {
                Vector3 camFwd = MoveCamera.Instance.camTransform.forward;
                if (camFwd.x * camFwd.x + camFwd.z * camFwd.z > 0.0004f)
                {
                    localFwd = camFwd;
                }
            }

            var actorPos = new EvadePlayerPosition(localId, localPos.x, localPos.y, localPos.z, localFwd.x, localFwd.z);

            _hudTargetScratch.Clear();
            foreach (KeyValuePair<ushort, EvadeClientPlayerStatus> kv in _clientPlayerStatuses)
            {
                EvadeClientPlayerStatus other = kv.Value;
                if (other == null || other.PlayerId == localId || other.Status != EvadeSurvivalStatus.Downed || other.CarriedByPlayerId != 0)
                {
                    continue;
                }

                if (!ClientPlayer.list.TryGetValue(other.PlayerId, out ClientPlayer cp) || cp == null || cp.player == null)
                {
                    continue;
                }

                Vector3 otherPos = cp.player.transform.position;
                _hudTargetScratch.Add(new EvadePlayerPosition(other.PlayerId, otherPos.x, otherPos.y, otherPos.z));
            }

            ushort bestTargetId = EvadeDownedSystem.SelectBestInteractTarget(actorPos, _hudTargetScratch);
            if (bestTargetId == 0 || !_clientPlayerStatuses.TryGetValue(bestTargetId, out EvadeClientPlayerStatus nearestDowned) || nearestDowned == null)
            {
                return string.Empty;
            }

            if (nearestDowned.ReviveProgress > 0.01f)
            {
                int pct = Mathf.Clamp(Mathf.RoundToInt(nearestDowned.ReviveProgress * 100f), 0, 100);
                return $"REVIVING TEAMMATE... {pct}%  (HOLD [E])";
            }

            return "[HOLD E] REVIVE   |   [Q] CARRY";
        }

        private List<Vector3> SelectChaserSpawnPositions(int count)
        {
            List<Vector3> candidates = new List<Vector3>();
            List<Vector3> rawSpawns = new List<Vector3>();

            // Prefer dedicated Evade chaser spawn anchors when the map defines them (e.g. EvadeMall).
            List<Transform> spawnSource = EvadeChaserSpawnPoints.Instance != null
                && EvadeChaserSpawnPoints.Instance.chaserSpawns != null
                && EvadeChaserSpawnPoints.Instance.chaserSpawns.Count > 0
                ? EvadeChaserSpawnPoints.Instance.chaserSpawns
                : (MapBound.Instance != null ? MapBound.Instance.spawnPos : null);

            if (spawnSource != null)
            {
                for (int i = 0; i < spawnSource.Count; i++)
                {
                    Transform t = spawnSource[i];
                    if (t == null)
                    {
                        continue;
                    }

                    rawSpawns.Add(t.position);
                    if (NavMesh.SamplePosition(t.position, out NavMeshHit hit, 8f, NavMesh.AllAreas))
                    {
                        candidates.Add(hit.position);
                    }
                }
            }

            // On NavMesh-less maps (e.g. IMALL, KARLSON), keep using the map's spawn points so chasers stay spread out.
            if (candidates.Count == 0 && rawSpawns.Count > 0)
            {
                candidates.AddRange(rawSpawns);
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

        private static Vector3 ComputeSafeCarryPosition(Vector3 carrierPosition, Vector3 carrierForward, float verticalOffset)
        {
            if (_worldObstacleMask < 0)
            {
                _worldObstacleMask = LayerMask.GetMask("Default", "Ground", "Grapple");
            }

            Vector3 flatForward = new Vector3(carrierForward.x, 0f, carrierForward.z);
            if (flatForward.sqrMagnitude < 0.0001f)
            {
                flatForward = Vector3.forward;
            }
            else
            {
                flatForward.Normalize();
            }

            const float desiredForward = 0.9f;
            float clampedForward = desiredForward;
            Vector3 origin = carrierPosition + Vector3.up * 0.8f;
            if (Physics.Raycast(origin, flatForward, out RaycastHit hit, desiredForward + 0.35f, _worldObstacleMask, QueryTriggerInteraction.Ignore))
            {
                clampedForward = Mathf.Max(0f, hit.distance - 0.35f);
            }

            return carrierPosition + flatForward * clampedForward + Vector3.up * verticalOffset;
        }

        private static float MinDistanceToAnyPlayer(Vector3 point)
        {
            if (ServerPlayer.list == null || ServerPlayer.list.Count == 0)
            {
                return 0f;
            }

            float minDist = float.MaxValue;
            foreach (IPlayerServer player in ServerPlayer.list.Values)
            {
                if (player == null || player.PlayerTransform == null)
                {
                    continue;
                }

                float d = Vector3.Distance(point, player.PlayerTransform.position);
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

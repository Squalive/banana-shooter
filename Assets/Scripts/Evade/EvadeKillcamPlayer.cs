using System;
using System.Collections.Generic;
using Menu;
using Multiplayer;
using Multiplayer.Entity.Client;
using PlayerCameraController;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Evade
{
    /// <summary>
    /// Client-side Nextbot Kill Cam recorder and player.
    /// Runs at execution order 120 (after MoveCamera and DeadCamera) so the chase-cam replay
    /// cleanly owns the camera during the ~2.8 s replay and restores everything on finish or
    /// instant teammate pickup cancel.
    /// </summary>
    [DefaultExecutionOrder(120)]
    public sealed class EvadeKillcamPlayer : MonoBehaviour
    {
        private const float ReplayBillboardSize = 4.5f;
        private const float ReplayBillboardHeightOffset = 2.45f;
        private const float SpritePixelsPerUnit = 100f;

        private static bool _enabledLoaded;
        private static bool _killcamEnabled = true;

        public static bool KillcamEnabled
        {
            get
            {
                EnsurePreferenceLoaded();
                return _killcamEnabled;
            }
            set
            {
                _enabledLoaded = true;
                _killcamEnabled = value;
#if !UNITY_SERVER
                PlayerPrefs.SetInt(EvadeKillcamController.PlayerPrefsKey, value ? 1 : 0);
                PlayerPrefs.Save();
#endif
            }
        }

        public EvadeKillcamRingBuffer RingBuffer { get; } = new EvadeKillcamRingBuffer();
        public EvadeKillcamController Controller { get; } = new EvadeKillcamController();
        public bool IsReplaying => Controller.IsPlaying;
        public bool CrawlInputLocked => Controller.CrawlInputLocked;
        public float DownedElapsedSeconds => Controller.DownedElapsedSeconds;

        private readonly EvadeKillcamClip _clip = new EvadeKillcamClip();
        private readonly List<EvadeChaserVisual> _hiddenLiveChasers = new List<EvadeChaserVisual>(32);

        private GameObject _replayActorRoot;
        private SpriteRenderer _replaySpriteRenderer;
        private Sprite _replaySprite;
        private Texture2D _killerTexture;
        private string _killerDisplayName = string.Empty;
        private AudioSource _replayAudioSource;
        private bool _impactStingPlayed;
        private Camera _activeCamera;
        private Transform _savedCamTransform;
        private Vector3 _savedCamLocalPos;
        private Quaternion _savedCamLocalRot;
        private bool _hasSavedCamLocalPose;
        private Vector3 _lastReplayVictimPos;
        private Vector3 _lastReplayBotPos;
        private bool _lastIsImpactPhase;
        private float _lastImpactProgress;
        private float _lastNormalizedApproach;
        private bool _setDeathCardShown;
        private float _toggleNoticeUntil;
        private string _toggleNoticeText = string.Empty;

        private GUIStyle _headerStyle;
        private GUIStyle _killerNameStyle;
        private GUIStyle _subLabelStyle;
        private GUIStyle _tagStyle;

        public event Action OnSpectateRequestedAfterReplay;

        private static void EnsurePreferenceLoaded()
        {
            if (_enabledLoaded)
            {
                return;
            }

            _enabledLoaded = true;
#if !UNITY_SERVER
            _killcamEnabled = PlayerPrefs.GetInt(EvadeKillcamController.PlayerPrefsKey, 1) != 0;
#else
            _killcamEnabled = true;
#endif
        }

        private void Awake()
        {
            EnsurePreferenceLoaded();
            Controller.Enabled = _killcamEnabled;
        }

        public void ResetForRound()
        {
            EndReplayVisuals();
            RingBuffer.Clear();
            Controller.Enabled = KillcamEnabled;
            Controller.ResetForRound();
        }

        /// <summary>
        /// Zero-allocation per-frame recording of local player + all live client chasers into the ~4 s ring buffer.
        /// </summary>
        public void RecordLiveFrame(
            double timestamp,
            Vector3 localPlayerPos,
            Vector3 localLookDir,
            Dictionary<ushort, EvadeChaserVisual> liveChasers,
            bool forceRecord = false)
        {
            if (Controller.IsPlaying || liveChasers == null)
            {
                return;
            }

            int slot = RingBuffer.BeginFrame(
                timestamp,
                localPlayerPos.x,
                localPlayerPos.y,
                localPlayerPos.z,
                localLookDir.x,
                localLookDir.z,
                forceRecord);
            if (slot < 0)
            {
                return;
            }

            Dictionary<ushort, EvadeChaserVisual>.Enumerator enumerator = liveChasers.GetEnumerator();
            while (enumerator.MoveNext())
            {
                EvadeChaserVisual visual = enumerator.Current.Value;
                if (visual == null)
                {
                    continue;
                }

                Transform t = visual.transform;
                Vector3 pos = t.position;
                Vector3 fwd = t.forward;
                RingBuffer.AddChaserToFrame(
                    slot,
                    visual.ChaserId,
                    visual.VariantIndex,
                    pos.x,
                    pos.y,
                    pos.z,
                    fwd.x,
                    fwd.y,
                    fwd.z);
            }
        }

        /// <summary>
        /// Attempts to start a Nextbot Kill Cam replay when the local player transitions from
        /// Standing to Downed (1st/2nd down) or Eliminated (3rd down). Returns true if replay started.
        /// </summary>
        public bool TryTriggerOnLocalDown(
            bool isEliminationDown,
            Vector3 localPlayerPos,
            Vector3 localLookDir,
            Dictionary<ushort, EvadeChaserVisual> liveChasers)
        {
#if UNITY_SERVER
            return false;
#else
            Controller.Enabled = KillcamEnabled;
            if (!Controller.Enabled)
            {
                Controller.TryBeginReplay(isEliminationDown, 0f);
                return false;
            }

            // Capture the exact impact sample right before selecting the killer.
            RecordLiveFrame(Time.unscaledTimeAsDouble, localPlayerPos, localLookDir, liveChasers, forceRecord: true);

            if (!RingBuffer.TrySelectKillerChaser(out ushort killerId, out byte variantIndex))
            {
                Controller.TryBeginReplay(isEliminationDown, 0f);
                return false;
            }

            if (!RingBuffer.ExtractClip(
                killerId,
                variantIndex,
                EvadeKillcamController.DefaultApproachDurationSeconds,
                EvadeKillcamController.DefaultImpactHoldSeconds,
                _clip))
            {
                Controller.TryBeginReplay(isEliminationDown, 0f);
                return false;
            }

            if (!Controller.TryBeginReplay(isEliminationDown, _clip.TotalDuration))
            {
                return false;
            }

            BeginReplayVisuals(variantIndex, isEliminationDown, liveChasers);
            return true;
#endif
        }

        public void TickState(
            float deltaTime,
            bool isStillDowned,
            bool isCarriedByTeammate,
            bool isStandingOrRevived,
            bool roundStopped)
        {
            Controller.Enabled = KillcamEnabled;

#if !UNITY_SERVER
            HandleToggleHotkey();
#endif

            if (!Controller.Enabled && Controller.IsPlaying)
            {
                bool wasFinal = Controller.IsFinalDownReplay;
                Controller.CancelImmediately();
                EndReplayVisuals();
                if (wasFinal)
                {
                    OnSpectateRequestedAfterReplay?.Invoke();
                }

                return;
            }

            Controller.Tick(
                deltaTime,
                isStillDowned,
                isCarriedByTeammate,
                isStandingOrRevived,
                roundStopped,
                out bool endedThisTick,
                out bool enterSpectateNow);

            if (endedThisTick)
            {
                EndReplayVisuals();
            }

            if (enterSpectateNow)
            {
                OnSpectateRequestedAfterReplay?.Invoke();
            }
        }

#if !UNITY_SERVER
        private void HandleToggleHotkey()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null || (Chat.Instance != null && Chat.Instance.IsChat()))
            {
                return;
            }

            if (keys.f9Key.wasPressedThisFrame)
            {
                KillcamEnabled = !KillcamEnabled;
                Controller.Enabled = KillcamEnabled;
                _toggleNoticeText = KillcamEnabled ? "Nextbot Killcam: ON" : "Nextbot Killcam: OFF";
                _toggleNoticeUntil = Time.unscaledTime + 2.5f;
                if (!KillcamEnabled && Controller.IsPlaying)
                {
                    bool wasFinal = Controller.IsFinalDownReplay;
                    Controller.CancelImmediately();
                    EndReplayVisuals();
                    if (wasFinal)
                    {
                        OnSpectateRequestedAfterReplay?.Invoke();
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (!Controller.IsPlaying || !_clip.IsValid)
            {
                return;
            }

            Camera cam = ResolveActiveCamera();
            if (cam == null)
            {
                return;
            }

            _activeCamera = cam;
            _clip.Evaluate(
                Controller.PlaybackElapsed,
                out EvadeKillcamClipSample sample,
                out float normalizedApproach,
                out bool isImpactPhase,
                out float impactProgress);

            _lastNormalizedApproach = normalizedApproach;
            _lastIsImpactPhase = isImpactPhase;
            _lastImpactProgress = impactProgress;
            _lastReplayBotPos = new Vector3(sample.BotX, sample.BotY, sample.BotZ);
            _lastReplayVictimPos = new Vector3(sample.VictimX, sample.VictimY, sample.VictimZ);

            EvadeKillcamMath.ComputeChaseCameraPose(
                sample,
                normalizedApproach,
                isImpactPhase,
                impactProgress,
                out float camX,
                out float camY,
                out float camZ,
                out float lookX,
                out float lookY,
                out float lookZ);

            Vector3 botCenter = _lastReplayBotPos + Vector3.up * ReplayBillboardHeightOffset;
            Vector3 desiredCamPos = new Vector3(camX, camY, camZ);
            Vector3 lookTarget = new Vector3(lookX, lookY, lookZ);

            // Prevent the chase camera from clipping behind map walls (same pattern as DeadCamera.PlaceCamera).
            Vector3 fromBot = desiredCamPos - botCenter;
            float camDist = fromBot.magnitude;
            if (camDist > 0.1f)
            {
                int wallMask = LayerMask.GetMask("Default", "Ground", "Grapple");
                if (Physics.SphereCast(botCenter, 0.22f, fromBot / camDist, out RaycastHit wallHit, camDist, wallMask, QueryTriggerInteraction.Ignore))
                {
                    desiredCamPos = botCenter + (fromBot / camDist) * Mathf.Max(0.45f, wallHit.distance - 0.08f);
                }
            }

            Vector3 viewDir = lookTarget - desiredCamPos;
            Quaternion desiredRot = viewDir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(viewDir.normalized, Vector3.up)
                : cam.transform.rotation;

            Transform camTransform = cam.transform;
            if (!_hasSavedCamLocalPose)
            {
                _savedCamTransform = camTransform;
                _savedCamLocalPos = camTransform.localPosition;
                _savedCamLocalRot = camTransform.localRotation;
                _hasSavedCamLocalPose = true;
            }

            camTransform.SetPositionAndRotation(desiredCamPos, desiredRot);
            if (camTransform.parent != null && MoveCamera.Instance != null && camTransform.parent == MoveCamera.Instance.transform)
            {
                MoveCamera.Instance.transform.SetPositionAndRotation(desiredCamPos, desiredRot);
                camTransform.localPosition = Vector3.zero;
                camTransform.localRotation = Quaternion.identity;
            }

            // Position the replay billboard actor facing the replay camera so the nextbot stays crisp and upright.
            if (_replayActorRoot != null)
            {
                _replayActorRoot.transform.position = _lastReplayBotPos + Vector3.up * ReplayBillboardHeightOffset;
                Vector3 toCam = desiredCamPos - _replayActorRoot.transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.0001f)
                {
                    _replayActorRoot.transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
                }
            }

            // Boost replay sound right at contact for dramatic impact.
            if (isImpactPhase && !_impactStingPlayed)
            {
                _impactStingPlayed = true;
                if (_replayAudioSource != null)
                {
                    _replayAudioSource.volume = 1f;
                    _replayAudioSource.pitch = 1.18f;
                }
            }
        }

        private void BeginReplayVisuals(byte variantIndex, bool isEliminationDown, Dictionary<ushort, EvadeChaserVisual> liveChasers)
        {
            EndReplayVisuals();
            _impactStingPlayed = false;

            _killerTexture = EvadeAssetLibrary.GetChaserTexture(variantIndex, out string rawAssetName);
            _killerDisplayName = EvadeKillcamMath.FormatNextbotDisplayName(rawAssetName, variantIndex);

            // Suppress live chaser visuals & mute their AudioSources without deactivating their GameObjects
            // (deactivating would stop native-looping AudioSources permanently after revive).
            _hiddenLiveChasers.Clear();
            if (liveChasers != null)
            {
                Dictionary<ushort, EvadeChaserVisual>.Enumerator enumerator = liveChasers.GetEnumerator();
                while (enumerator.MoveNext())
                {
                    EvadeChaserVisual visual = enumerator.Current.Value;
                    if (visual != null)
                    {
                        visual.SetReplaySuppressed(true);
                        _hiddenLiveChasers.Add(visual);
                    }
                }
            }

            BuildReplayActor(_killerTexture);
            StartReplayAudio(variantIndex, rawAssetName);

            if (isEliminationDown && GameUIManager.Instance != null && _killerTexture != null)
            {
                try
                {
                    GameUIManager.Instance.SetDeath(0, _killerDisplayName, _killerTexture, _killerTexture);
                    _setDeathCardShown = true;
                }
                catch (Exception)
                {
                    _setDeathCardShown = false;
                }
            }
        }

        private void BuildReplayActor(Texture2D texture)
        {
            if (_replayActorRoot == null)
            {
                _replayActorRoot = new GameObject("EvadeKillcamBotActor");
                _replayActorRoot.transform.SetParent(transform, false);
                _replaySpriteRenderer = _replayActorRoot.AddComponent<SpriteRenderer>();
                _replaySpriteRenderer.sortingOrder = 10;
            }

            if (_replaySprite != null)
            {
                Destroy(_replaySprite);
                _replaySprite = null;
            }

            if (texture != null && _replaySpriteRenderer != null)
            {
                _replaySprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    SpritePixelsPerUnit,
                    0u,
                    SpriteMeshType.FullRect);
                _replaySpriteRenderer.sprite = _replaySprite;
                _replaySpriteRenderer.color = Color.white;

                float spriteHeightUnits = texture.height / SpritePixelsPerUnit;
                float spriteWidthUnits = texture.width / SpritePixelsPerUnit;
                float maxDim = Mathf.Max(0.01f, Mathf.Max(spriteWidthUnits, spriteHeightUnits));
                float scale = ReplayBillboardSize / maxDim;
                _replayActorRoot.transform.localScale = new Vector3(scale, scale, 1f);
            }

            _replayActorRoot.SetActive(true);
        }

        private void StartReplayAudio(byte variantIndex, string rawAssetName)
        {
            if (_replayAudioSource == null)
            {
                _replayAudioSource = gameObject.AddComponent<AudioSource>();
                if (Audio.AudioManager.Instance != null && Audio.AudioManager.Instance.soundEffect != null)
                {
                    _replayAudioSource.outputAudioMixerGroup = Audio.AudioManager.Instance.soundEffect;
                }

                _replayAudioSource.playOnAwake = false;
                _replayAudioSource.loop = true;
                _replayAudioSource.spatialBlend = 0f;
                _replayAudioSource.priority = 0;
            }

            AudioClip[] clips = EvadeAssetLibrary.GetChaserAudioClips(variantIndex, rawAssetName);
            AudioClip chosen = clips != null && clips.Length > 0 ? clips[0] : null;
            if (chosen != null)
            {
                _replayAudioSource.clip = chosen;
                _replayAudioSource.volume = 0.92f;
                _replayAudioSource.pitch = 1.12f;
                _replayAudioSource.time = 0f;
                _replayAudioSource.Play();
            }
        }

        private void EndReplayVisuals()
        {
            if (_replayAudioSource != null && _replayAudioSource.isPlaying)
            {
                _replayAudioSource.Stop();
            }

            if (_replayActorRoot != null)
            {
                _replayActorRoot.SetActive(false);
            }

            for (int i = 0; i < _hiddenLiveChasers.Count; i++)
            {
                EvadeChaserVisual visual = _hiddenLiveChasers[i];
                if (visual != null)
                {
                    visual.SetReplaySuppressed(false);
                }
            }

            _hiddenLiveChasers.Clear();

            if (_setDeathCardShown && GameUIManager.Instance != null)
            {
                GameUIManager.Instance.DeleteDeath();
                _setDeathCardShown = false;
            }

            if (_hasSavedCamLocalPose && _savedCamTransform != null)
            {
                _savedCamTransform.localPosition = _savedCamLocalPos;
                _savedCamTransform.localRotation = _savedCamLocalRot;
            }

            _hasSavedCamLocalPose = false;
            _savedCamTransform = null;
            _activeCamera = null;
        }

        private static Camera ResolveActiveCamera()
        {
            if (MoveCamera.Instance != null && MoveCamera.Instance.cam != null && MoveCamera.Instance.cam.isActiveAndEnabled)
            {
                return MoveCamera.Instance.cam;
            }

            return Camera.main;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            EnsureGuiStyles();

            if (Time.unscaledTime < _toggleNoticeUntil && !string.IsNullOrEmpty(_toggleNoticeText))
            {
                Color prev = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.75f);
                DrawBar(Screen.width * 0.5f - 150f, 96f, 300f, 30f);
                GUI.color = Color.white;
                GUI.Label(new Rect(Screen.width * 0.5f - 150f, 96f, 300f, 30f), _toggleNoticeText, _subLabelStyle);
                GUI.color = prev;
            }

            if (!Controller.IsPlaying)
            {
                return;
            }

            Color oldColor = GUI.color;
            float cx = Screen.width * 0.5f;
            bool impact = _lastIsImpactPhase;

            // At contact, the bot's giant picture fills the frame with a dramatic zoom and red impact flash.
            if (impact && _killerTexture != null)
            {
                float zoom = 0.80f + 0.30f * Mathf.SmoothStep(0f, 1f, _lastImpactProgress);
                float maxH = Screen.height * zoom;
                float aspect = _killerTexture.height > 0 ? (float)_killerTexture.width / _killerTexture.height : 1f;
                float drawH = maxH;
                float drawW = drawH * aspect;
                Rect portraitRect = new Rect(cx - drawW * 0.5f, (Screen.height - drawH) * 0.5f, drawW, drawH);
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.88f + 0.12f * _lastImpactProgress));
                GUI.DrawTexture(portraitRect, _killerTexture, ScaleMode.ScaleToFit, true);

                // Brief red impact flash around the edges.
                float flashAlpha = Mathf.Clamp01(1f - _lastImpactProgress * 1.6f) * 0.38f;
                if (flashAlpha > 0.005f)
                {
                    GUI.color = new Color(0.95f, 0.08f, 0.08f, flashAlpha);
                    DrawBar(0f, 0f, Screen.width, Screen.height);
                }
            }

            // Base-game DeadCamera killcam header bar + accent progress bar.
            Color accent = impact ? new Color(1f, 0.27f, 0.19f) : new Color(1f, 0.84f, 0.15f);
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            DrawBar(cx - 120f, 22f, 240f, 32f);
            GUI.color = Color.white;
            GUI.Label(new Rect(cx - 120f, 22f, 240f, 32f), impact ? "KILLCAM   /   IMPACT" : "KILLCAM   /   REPLAY", _headerStyle);
            GUI.color = accent;
            DrawBar(cx - 120f, 54f, 240f * Mathf.Clamp01(_lastNormalizedApproach), 3f);

            // Killer name banner styled like the normal killer label, with portrait icon.
            string verb = Controller.IsFinalDownReplay ? "ELIMINATED BY" : "DOWNED BY";
            float cardW = 300f;
            float cardH = 54f;
            float cardX = cx - cardW * 0.5f;
            float cardY = Screen.height - 118f;
            GUI.color = new Color(0.05f, 0.05f, 0.07f, 0.84f);
            DrawBar(cardX, cardY, cardW, cardH);
            GUI.color = accent;
            DrawBar(cardX, cardY, 4f, cardH);
            if (_killerTexture != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(cardX + 10f, cardY + 6f, 42f, 42f), _killerTexture, ScaleMode.ScaleToFit, true);
            }

            GUI.color = new Color(0.86f, 0.86f, 0.90f, 1f);
            GUI.Label(new Rect(cardX + 60f, cardY + 5f, cardW - 68f, 18f), verb, _subLabelStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(cardX + 60f, cardY + 22f, cardW - 68f, 28f), _killerDisplayName, _killerNameStyle);

            // Controls hint matching KillcamRecorder look & feel.
            GUI.color = new Color(0f, 0f, 0f, 0.62f);
            DrawBar(cx - 155f, 62f, 310f, 22f);
            GUI.color = new Color(0.92f, 0.92f, 0.92f, 0.95f);
            GUI.Label(new Rect(cx - 155f, 62f, 310f, 22f), "F9  Nextbot Killcam: ON   (evade_killcam)", _tagStyle);

            // World-space "YOU" tag during approach & impact crosshair at contact (matching DeadCamera.OnGUI).
            if (_activeCamera != null)
            {
                Vector3 victimPoint = _activeCamera.WorldToScreenPoint(_lastReplayVictimPos + Vector3.up * 1.45f);
                if (!impact && victimPoint.z > 0f)
                {
                    float top = Screen.height - victimPoint.y;
                    GUI.color = new Color(0f, 0f, 0f, 0.72f);
                    DrawBar(victimPoint.x - 24f, top - 36f, 48f, 22f);
                    GUI.color = Color.white;
                    GUI.Label(new Rect(victimPoint.x - 24f, top - 36f, 48f, 22f), "YOU", _tagStyle);
                    GUI.color = accent;
                    DrawBar(victimPoint.x - 4f, top - 12f, 8f, 3f);
                    DrawBar(victimPoint.x - 2f, top - 9f, 4f, 4f);
                }

                if (impact && _lastImpactProgress < 0.45f)
                {
                    Vector3 hitPoint = _activeCamera.WorldToScreenPoint(_lastReplayBotPos + Vector3.up * 2.1f);
                    if (hitPoint.z > 0f)
                    {
                        float y = Screen.height - hitPoint.y;
                        float spread = 8f + 42f * _lastImpactProgress;
                        GUI.color = accent;
                        DrawBar(hitPoint.x - spread - 10f, y - 1.5f, 10f, 3f);
                        DrawBar(hitPoint.x + spread, y - 1.5f, 10f, 3f);
                        DrawBar(hitPoint.x - 1.5f, y - spread - 10f, 3f, 10f);
                        DrawBar(hitPoint.x - 1.5f, y + spread, 3f, 10f);
                    }
                }
            }

            GUI.color = oldColor;
        }

        private void EnsureGuiStyles()
        {
            if (_headerStyle != null)
            {
                return;
            }

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 14,
                fontStyle = FontStyle.Bold,
            };
            _killerNameStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 20,
                fontStyle = FontStyle.Bold,
            };
            _subLabelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 11,
                fontStyle = FontStyle.Bold,
            };
            _tagStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
            };
        }

        private static void DrawBar(float x, float y, float width, float height)
        {
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
        }
#else
        private void EndReplayVisuals()
        {
        }
#endif

        private void OnDisable()
        {
            EndReplayVisuals();
            Controller.CancelImmediately();
        }

        private void OnDestroy()
        {
            EndReplayVisuals();
            if (_replaySprite != null)
            {
                Destroy(_replaySprite);
                _replaySprite = null;
            }

            if (_replayActorRoot != null)
            {
                Destroy(_replayActorRoot);
                _replayActorRoot = null;
            }
        }
    }
}

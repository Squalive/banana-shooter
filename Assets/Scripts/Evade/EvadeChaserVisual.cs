using System;
using Manager;
using PlayerCameraController;
using UnityEngine;

namespace Evade
{
    /// <summary>
    /// Client-side flat meme-picture billboard chaser with loud looping 3D audio.
    /// Uses SpriteRenderer (built-in Sprites-Default, proven in URP 12.1 standalone builds)
    /// so chasers render reliably with crisp alpha transparency and world-space 3D audio rolloff.
    /// </summary>
    public sealed class EvadeChaserVisual : MonoBehaviour
    {
        private const float BillboardSize = 4.5f;
        private const float BillboardHeightOffset = 2.45f;
        private const float SpritePixelsPerUnit = 100f;

        /// <summary>
        /// Console toggle (evade_hitbox) that draws the true server contact pill on clients.
        /// </summary>
        public static bool DrawServerHitboxPill;

        public ushort ChaserId { get; private set; }
        public byte VariantIndex { get; private set; }
        public EvadeChaserState CurrentState { get; private set; } = EvadeChaserState.Wander;

        private readonly EvadeChaserClientPredictor _predictor = new EvadeChaserClientPredictor();
        private Transform _billboardTransform;
        private SpriteRenderer _spriteRenderer;
        private Sprite _runtimeSprite;
        private AudioSource _audioSource;
        private AudioSource _boostAudioSource;
        private AudioClip[] _audioClips;
        private int _lastAudioClipIndex = -1;
        private bool _useNativeAudioLoop = true;
        private float _shortClipReplayTimer;
        private Light _flickerLight;
        private float _flickerSeed;
        private Vector3 _lastServerPosition;
        private GameObject _debugPillRoot;
        private float _visibilityAlpha = 1f;
        private float _knockbackFlashTimer;
        private bool _isReplaySuppressed;
        private bool _audioIntentionallyStopped;

        public bool IsReplaySuppressed => _isReplaySuppressed;

        public void Initialize(ushort chaserId, byte variantIndex, Vector3 initialPosition, float visibilityAlpha)
        {
            ChaserId = chaserId;
            VariantIndex = variantIndex;
            _lastServerPosition = initialPosition;
            _predictor.Reset(initialPosition.x, initialPosition.y, initialPosition.z);
            _visibilityAlpha = Mathf.Clamp01(visibilityAlpha);
            _flickerSeed = (chaserId * 1.73f) + (variantIndex * 3.11f);
            transform.position = initialPosition;
            transform.localScale = Vector3.one;

            try
            {
                BuildBillboardVisual();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }

            try
            {
                BuildFlickerLight();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }

            try
            {
                BuildAudioSource();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }

            SetVisibilityAlpha(_visibilityAlpha);
        }

        public void ApplyNetworkState(Vector3 serverPosition, EvadeChaserState state)
        {
            ApplyNetworkState(serverPosition, Vector3.zero, state, isClimbing: false, isDropping: false, oneWayLatencySeconds: 0f);
        }

        public void ApplyNetworkState(
            Vector3 serverPosition,
            Vector3 serverVelocity,
            EvadeChaserState state,
            bool isClimbing,
            bool isDropping,
            float oneWayLatencySeconds)
        {
            CurrentState = state;
            _lastServerPosition = serverPosition;
            _predictor.ApplySnapshot(
                serverPosition.x,
                serverPosition.y,
                serverPosition.z,
                serverVelocity.x,
                serverVelocity.y,
                serverVelocity.z,
                state,
                isClimbing,
                isDropping,
                oneWayLatencySeconds);

            if (_audioSource != null)
            {
                float targetPitch;
                switch (state)
                {
                    case EvadeChaserState.Chase:
                        targetPitch = 1.12f;
                        break;
                    case EvadeChaserState.Staggered:
                        targetPitch = 0.78f;
                        break;
                    default:
                        targetPitch = 1.0f;
                        break;
                }

                _audioSource.pitch = targetPitch;
                if (_boostAudioSource != null)
                {
                    _boostAudioSource.pitch = targetPitch;
                }
            }
        }

        public void TriggerKnockbackFlash(float durationSeconds)
        {
            if (durationSeconds > _knockbackFlashTimer)
            {
                _knockbackFlashTimer = durationSeconds;
            }

            ApplyEffectiveVisibility();
        }

        public void SetVisibilityAlpha(float alpha)
        {
            _visibilityAlpha = Mathf.Clamp01(alpha);
            ApplyEffectiveVisibility();
        }

        /// <summary>
        /// Suppresses visuals and mutes chaser AudioSources during killcam replay without
        /// deactivating the GameObject (which would stop native-looping AudioSources permanently).
        /// </summary>
        public void SetReplaySuppressed(bool suppressed)
        {
            if (_isReplaySuppressed == suppressed)
            {
                return;
            }

            _isReplaySuppressed = suppressed;
            ApplyEffectiveVisibility();
            ApplyAudioSuppression();
            UpdateDebugServerPill();
        }

        private void ApplyAudioSuppression()
        {
            if (_audioSource != null)
            {
                _audioSource.mute = _isReplaySuppressed;
            }

            if (_boostAudioSource != null)
            {
                _boostAudioSource.mute = _isReplaySuppressed;
            }
        }

        private void ApplyEffectiveVisibility()
        {
            float effectiveAlpha = _knockbackFlashTimer > 0f ? Mathf.Max(_visibilityAlpha, 0.85f) : _visibilityAlpha;
            bool visible = !_isReplaySuppressed && effectiveAlpha > 0.01f;
            Color tint = _knockbackFlashTimer > 0f
                ? new Color(1f, 0.55f, 0.45f, effectiveAlpha)
                : new Color(1f, 1f, 1f, effectiveAlpha);

            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = tint;
                _spriteRenderer.enabled = visible;
            }

            if (_flickerLight != null)
            {
                _flickerLight.enabled = visible;
            }
        }

        private void Update()
        {
            _predictor.Step(Time.deltaTime, out float renderX, out float renderY, out float renderZ);
            transform.position = new Vector3(renderX, renderY, renderZ);
            UpdateDebugServerPill();

            if (_knockbackFlashTimer > 0f)
            {
                _knockbackFlashTimer -= Time.deltaTime;
                if (_knockbackFlashTimer <= 0f)
                {
                    _knockbackFlashTimer = 0f;
                    ApplyEffectiveVisibility();
                }
            }

            if (_flickerLight != null && _flickerLight.enabled)
            {
                float t = Time.time;
                float pulse = 0.55f
                    + 0.25f * Mathf.Sin((t * 11.5f) + _flickerSeed)
                    + 0.20f * Mathf.Sin((t * 27.3f) + _flickerSeed * 2.1f);
                float baseIntensity = CurrentState == EvadeChaserState.Chase ? 2.8f : 1.65f;
                _flickerLight.intensity = Mathf.Max(0.25f, baseIntensity * pulse);
            }

            if (!_audioIntentionallyStopped && _audioSource != null)
            {
                if (_useNativeAudioLoop)
                {
                    // Safety net: if a native-loop chaser's sources ever stopped while active with a clip,
                    // restart both in phase sync.
                    bool mainStopped = _audioSource.clip != null && !_audioSource.isPlaying;
                    bool boostStopped = _boostAudioSource != null && _boostAudioSource.clip != null && !_boostAudioSource.isPlaying;
                    if (mainStopped || boostStopped)
                    {
                        PlaySyncedAudioClip(_audioSource.clip);
                    }
                }
                else if (!_audioSource.isPlaying)
                {
                    if (_audioClips != null && _audioClips.Length > 1)
                    {
                        // Multi-variant audio (e.g. 08_hunter__01..07): immediately chain another random clip
                        // (never repeating the same clip twice in a row) so the nextbot keeps making constant noise.
                        AudioClip nextClip = PickNextAudioClip();
                        if (nextClip != null)
                        {
                            PlaySyncedAudioClip(nextClip);
                        }
                    }
                    else if (_audioSource.clip != null)
                    {
                        _shortClipReplayTimer -= Time.deltaTime;
                        if (_shortClipReplayTimer <= 0f)
                        {
                            PlaySyncedAudioClip(_audioSource.clip);
                            _shortClipReplayTimer = EvadeAssetPairing.GetShortClipRepeatGap(CurrentState == EvadeChaserState.Chase);
                        }
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (_billboardTransform == null)
            {
                return;
            }

            Transform cam = ResolveActiveCamera();
            if (cam == null)
            {
                return;
            }

            // Cylindrical billboard: face the camera horizontally so the flat picture stays upright and stares at the player.
            Vector3 toCamera = cam.position - _billboardTransform.position;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude > 0.0001f)
            {
                // SpriteRenderer front faces -Z (left edge = -X, right edge = +X when viewed from -Z),
                // so LookRotation(-toCamera) keeps the meme upright and un-mirrored toward the camera.
                _billboardTransform.rotation = Quaternion.LookRotation(-toCamera.normalized, Vector3.up);
            }
        }

        private void OnDestroy()
        {
            _audioIntentionallyStopped = true;
            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.clip = null;
            }

            if (_boostAudioSource != null)
            {
                _boostAudioSource.Stop();
                _boostAudioSource.clip = null;
            }

            if (_runtimeSprite != null)
            {
                Destroy(_runtimeSprite);
                _runtimeSprite = null;
            }

            if (_debugPillRoot != null)
            {
                Destroy(_debugPillRoot);
                _debugPillRoot = null;
            }
        }

        private void UpdateDebugServerPill()
        {
            if (!DrawServerHitboxPill || _isReplaySuppressed)
            {
                if (_debugPillRoot != null && _debugPillRoot.activeSelf)
                {
                    _debugPillRoot.SetActive(false);
                }

                return;
            }

            if (_debugPillRoot == null)
            {
                BuildDebugServerPill();
            }

            if (_debugPillRoot != null)
            {
                if (!_debugPillRoot.activeSelf)
                {
                    _debugPillRoot.SetActive(true);
                }

                _debugPillRoot.transform.position = _lastServerPosition;
            }
        }

        private void BuildDebugServerPill()
        {
            _debugPillRoot = new GameObject($"EvadeServerPill_{ChaserId}");
            _debugPillRoot.transform.position = _lastServerPosition;

            Material lineMat = _spriteRenderer != null ? _spriteRenderer.sharedMaterial : null;
            float radius = EvadeChaserBrain.ContactDownRadius;
            float minY = -EvadeChaserBrain.ContactDownMaxBelowY;
            float maxY = EvadeChaserBrain.ContactDownMaxAboveY;

            AddDebugPillRing(_debugPillRoot.transform, "RingBottom", minY, radius, lineMat, new Color(0.15f, 1f, 0.35f, 0.9f));
            AddDebugPillRing(_debugPillRoot.transform, "RingFloor", 0f, radius, lineMat, new Color(1f, 0.92f, 0.15f, 0.95f));
            AddDebugPillRing(_debugPillRoot.transform, "RingTop", maxY, radius, lineMat, new Color(0.15f, 1f, 0.35f, 0.9f));

            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * 0.5f;
                float cx = Mathf.Cos(angle) * radius;
                float cz = Mathf.Sin(angle) * radius;
                GameObject strutGo = new GameObject($"Strut_{i}");
                strutGo.transform.SetParent(_debugPillRoot.transform, false);
                LineRenderer lr = strutGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = false;
                lr.positionCount = 2;
                lr.startWidth = 0.045f;
                lr.endWidth = 0.045f;
                if (lineMat != null)
                {
                    lr.sharedMaterial = lineMat;
                }

                lr.startColor = new Color(0.15f, 1f, 0.35f, 0.85f);
                lr.endColor = new Color(0.15f, 1f, 0.35f, 0.85f);
                lr.SetPosition(0, new Vector3(cx, minY, cz));
                lr.SetPosition(1, new Vector3(cx, maxY, cz));
            }
        }

        private static void AddDebugPillRing(Transform parent, string name, float localY, float radius, Material mat, Color color)
        {
            const int segments = 24;
            GameObject ringGo = new GameObject(name);
            ringGo.transform.SetParent(parent, false);
            LineRenderer lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = segments;
            lr.startWidth = 0.05f;
            lr.endWidth = 0.05f;
            if (mat != null)
            {
                lr.sharedMaterial = mat;
            }

            lr.startColor = color;
            lr.endColor = color;
            for (int i = 0; i < segments; i++)
            {
                float a = (Mathf.PI * 2f * i) / segments;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, localY, Mathf.Sin(a) * radius));
            }
        }

        private void BuildBillboardVisual()
        {
            GameObject billboardGo = new GameObject("ChaserBillboard");
            billboardGo.transform.SetParent(transform, false);
            billboardGo.transform.localPosition = new Vector3(0f, BillboardHeightOffset, 0f);
            billboardGo.transform.localRotation = Quaternion.identity;

            _billboardTransform = billboardGo.transform;
            _spriteRenderer = billboardGo.AddComponent<SpriteRenderer>();
            _spriteRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _spriteRenderer.receiveShadows = false;
            _spriteRenderer.color = Color.white;

            Texture2D texture = EvadeAssetLibrary.GetChaserTexture(VariantIndex, out _);
            if (texture != null && texture.width > 0 && texture.height > 0)
            {
                // FullRect avoids CPU pixel reads so non-readable compressed GPU textures work in standalone builds.
                _runtimeSprite = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    SpritePixelsPerUnit,
                    0,
                    SpriteMeshType.FullRect);
                _spriteRenderer.sprite = _runtimeSprite;

                EvadeAssetPairing.ComputeBillboardScale(
                    texture.width,
                    texture.height,
                    BillboardSize,
                    out float worldWidth,
                    out float worldHeight);

                float nativeWidth = texture.width / SpritePixelsPerUnit;
                float nativeHeight = texture.height / SpritePixelsPerUnit;
                billboardGo.transform.localScale = new Vector3(
                    nativeWidth > 0.0001f ? worldWidth / nativeWidth : 1f,
                    nativeHeight > 0.0001f ? worldHeight / nativeHeight : 1f,
                    1f);
                billboardGo.transform.localPosition = new Vector3(0f, (worldHeight * 0.5f) + 0.22f, 0f);
            }
        }

        private void BuildFlickerLight()
        {
            GameObject lightGo = new GameObject("ChaserFlickerLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, BillboardHeightOffset, 0f);

            _flickerLight = lightGo.AddComponent<Light>();
            _flickerLight.type = LightType.Point;
            _flickerLight.color = new Color(1f, 0.24f, 0.16f, 1f);
            _flickerLight.range = 11.5f;
            _flickerLight.intensity = 1.65f;
            _flickerLight.shadows = LightShadows.None;
        }

        private void BuildAudioSource()
        {
            EvadeAssetLibrary.GetChaserTexture(VariantIndex, out string texName);
            _audioClips = EvadeAssetLibrary.GetChaserAudioClips(VariantIndex, texName);
            _lastAudioClipIndex = -1;

            bool hasMultipleAudioClips = _audioClips != null && _audioClips.Length > 1;
            AudioClip initialClip = PickNextAudioClip();

            _useNativeAudioLoop = !hasMultipleAudioClips
                && (initialClip == null || EvadeAssetPairing.ShouldUseNativeLoop(initialClip.length));
            _shortClipReplayTimer = EvadeAssetPairing.GetShortClipRepeatGap(false);

            // Unity's CustomRolloff curve X-axis is world distance in meters [0, maxDistance], NOT normalized [0, 1].
            EvadeProximityMath.AudioRolloffPoint[] points = EvadeProximityMath.BuildChaserAudioRolloffPoints(
                EvadeProximityMath.DefaultChaserAudioMinDistance,
                EvadeProximityMath.DefaultChaserAudioMaxDistance);
            Keyframe[] keys = new Keyframe[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                keys[i] = new Keyframe(points[i].DistanceMeters, points[i].Volume);
            }

            AnimationCurve rolloffCurve = new AnimationCurve(keys);

            _audioSource = CreateConfiguredChaserAudioSource(initialClip, rolloffCurve, volume: 1.0f, spread: 90f);
            // Stacked phase-aligned 3D boost source punches cleanly above Unity's 1.0 single-source cap while still obeying SFX volume.
            _boostAudioSource = CreateConfiguredChaserAudioSource(initialClip, rolloffCurve, volume: 0.85f, spread: 110f);
            ApplyAudioSuppression();

            if (initialClip != null)
            {
                PlaySyncedAudioClip(initialClip);
            }
        }

        private AudioClip PickNextAudioClip()
        {
            if (_audioClips == null || _audioClips.Length == 0)
            {
                return null;
            }

            int nextIdx = EvadeAssetPairing.PickNextAudioVariantIndex(
                _audioClips.Length,
                _lastAudioClipIndex,
                max => UnityEngine.Random.Range(0, max));
            if (nextIdx < 0 || nextIdx >= _audioClips.Length)
            {
                return null;
            }

            _lastAudioClipIndex = nextIdx;
            return _audioClips[nextIdx];
        }

        private void PlaySyncedAudioClip(AudioClip clip)
        {
            if (clip == null || _audioSource == null)
            {
                return;
            }

            _audioSource.Stop();
            _audioSource.clip = clip;
            _audioSource.Play();

            if (_boostAudioSource != null)
            {
                _boostAudioSource.Stop();
                _boostAudioSource.clip = clip;
                _boostAudioSource.Play();
            }
        }

        private AudioSource CreateConfiguredChaserAudioSource(AudioClip clip, AnimationCurve rolloffCurve, float volume, float spread)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            if (Audio.AudioManager.Instance != null && Audio.AudioManager.Instance.soundEffect != null)
            {
                source.outputAudioMixerGroup = Audio.AudioManager.Instance.soundEffect;
            }

            source.clip = clip;
            source.loop = _useNativeAudioLoop;
            source.spatialBlend = 1f;
            source.minDistance = EvadeProximityMath.DefaultChaserAudioMinDistance;
            source.maxDistance = EvadeProximityMath.DefaultChaserAudioMaxDistance;
            source.rolloffMode = AudioRolloffMode.Custom;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, rolloffCurve);
            source.volume = volume;
            source.dopplerLevel = 0f;
            source.spread = spread;
            source.priority = 0;
            source.bypassEffects = true;
            source.bypassListenerEffects = true;
            source.bypassReverbZones = true;
            source.playOnAwake = false;
            return source;
        }

        private static Transform ResolveActiveCamera()
        {
            if (ListenerManager.Instance != null && ListenerManager.Instance.cameraTransform != null)
            {
                return ListenerManager.Instance.cameraTransform;
            }

            if (MoveCamera.Instance != null && MoveCamera.Instance.camTransform != null)
            {
                return MoveCamera.Instance.camTransform;
            }

            return Camera.main != null ? Camera.main.transform : null;
        }
    }
}

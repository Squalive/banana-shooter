using Manager;
using PlayerCameraController;
using UnityEngine;

namespace Evade
{
    /// <summary>
    /// Client-side flat meme-picture billboard chaser with loud looping 3D audio.
    /// Always faces the active viewer camera and interpolates smoothly from server snapshots.
    /// </summary>
    public sealed class EvadeChaserVisual : MonoBehaviour
    {
        private const float BillboardSize = 2.65f;
        private const float BillboardHeightOffset = 1.55f;
        private const float PositionLerpSpeed = 16f;
        private const float TeleportSnapDistance = 10f;

        public ushort ChaserId { get; private set; }
        public byte VariantIndex { get; private set; }
        public EvadeChaserState CurrentState { get; private set; } = EvadeChaserState.Wander;

        private Transform _quadTransform;
        private Renderer _quadRenderer;
        private Material _material;
        private AudioSource _audioSource;
        private bool _useNativeAudioLoop = true;
        private float _shortClipReplayTimer;
        private Light _flickerLight;
        private float _flickerSeed;
        private Vector3 _targetPosition;
        private float _visibilityAlpha = 1f;
        private float _knockbackFlashTimer;

        public void Initialize(ushort chaserId, byte variantIndex, Vector3 initialPosition, float visibilityAlpha)
        {
            ChaserId = chaserId;
            VariantIndex = variantIndex;
            _targetPosition = initialPosition;
            _visibilityAlpha = Mathf.Clamp01(visibilityAlpha);
            _flickerSeed = (chaserId * 1.73f) + (variantIndex * 3.11f);
            transform.position = initialPosition;

            BuildBillboardQuad();
            BuildFlickerLight();
            BuildAudioSource();
            SetVisibilityAlpha(_visibilityAlpha);
        }

        public void ApplyNetworkState(Vector3 serverPosition, EvadeChaserState state)
        {
            CurrentState = state;
            if ((serverPosition - transform.position).sqrMagnitude > TeleportSnapDistance * TeleportSnapDistance)
            {
                transform.position = serverPosition;
            }

            _targetPosition = serverPosition;

            if (_audioSource != null)
            {
                switch (state)
                {
                    case EvadeChaserState.Chase:
                        _audioSource.pitch = 1.12f;
                        break;
                    case EvadeChaserState.Staggered:
                        _audioSource.pitch = 0.78f;
                        break;
                    default:
                        _audioSource.pitch = 1.0f;
                        break;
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

        private void ApplyEffectiveVisibility()
        {
            float effectiveAlpha = _knockbackFlashTimer > 0f ? Mathf.Max(_visibilityAlpha, 0.85f) : _visibilityAlpha;
            if (_material != null)
            {
                Color c = _knockbackFlashTimer > 0f ? new Color(1f, 0.55f, 0.45f, effectiveAlpha) : new Color(1f, 1f, 1f, effectiveAlpha);
                if (_material.HasProperty("_BaseColor"))
                {
                    _material.SetColor("_BaseColor", c);
                }

                if (_material.HasProperty("_Color"))
                {
                    _material.SetColor("_Color", c);
                }
            }

            if (_quadRenderer != null)
            {
                _quadRenderer.enabled = effectiveAlpha > 0.01f;
            }

            if (_flickerLight != null)
            {
                _flickerLight.enabled = effectiveAlpha > 0.01f;
            }
        }

        private void Update()
        {
            transform.position = Vector3.Lerp(transform.position, _targetPosition, Mathf.Clamp01(Time.deltaTime * PositionLerpSpeed));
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

            if (!_useNativeAudioLoop && _audioSource != null && _audioSource.clip != null && !_audioSource.isPlaying)
            {
                _shortClipReplayTimer -= Time.deltaTime;
                if (_shortClipReplayTimer <= 0f)
                {
                    _audioSource.Play();
                    _shortClipReplayTimer = EvadeAssetPairing.GetShortClipRepeatGap(CurrentState == EvadeChaserState.Chase);
                }
            }
        }

        private void LateUpdate()
        {
            if (_quadTransform == null)
            {
                return;
            }

            Transform cam = ResolveActiveCamera();
            if (cam == null)
            {
                return;
            }

            // Cylindrical billboard: face the camera horizontally so the flat picture stays upright and stares at the player.
            Vector3 toCamera = cam.position - _quadTransform.position;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude > 0.0001f)
            {
                // Unity's Quad faces -Z by default, so LookRotation(-toCamera) points its textured front toward the camera.
                _quadTransform.rotation = Quaternion.LookRotation(-toCamera.normalized, Vector3.up);
            }
        }

        private void OnDestroy()
        {
            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.clip = null;
            }

            if (_material != null)
            {
                Destroy(_material);
                _material = null;
            }
        }

        private void BuildBillboardQuad()
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "ChaserBillboard";
            quad.transform.SetParent(transform, false);
            quad.transform.localPosition = new Vector3(0f, BillboardHeightOffset, 0f);
            quad.transform.localScale = new Vector3(BillboardSize, BillboardSize, 1f);

            Collider col = quad.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            _quadTransform = quad.transform;
            _quadRenderer = quad.GetComponent<Renderer>();

            Texture2D texture = EvadeAssetLibrary.GetChaserTexture(VariantIndex, out _);
            if (texture != null)
            {
                EvadeAssetPairing.ComputeBillboardScale(texture.width, texture.height, BillboardSize, out float quadWidth, out float quadHeight);
                quad.transform.localScale = new Vector3(quadWidth, quadHeight, 1f);
                quad.transform.localPosition = new Vector3(0f, (quadHeight * 0.5f) + 0.22f, 0f);
            }

            Shader shader = Shader.Find("Sprites/Default");
            bool isUrpUnlit = false;
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
                isUrpUnlit = shader != null;
            }

            if (shader == null)
            {
                shader = Shader.Find("UI/Default");
            }

            if (shader != null)
            {
                _material = new Material(shader);
                _material.mainTexture = texture;
                if (_material.HasProperty("_BaseMap"))
                {
                    _material.SetTexture("_BaseMap", texture);
                }

                if (isUrpUnlit)
                {
                    // Configure URP 12.1 Unlit for proper alpha transparency without opaque black cutouts.
                    if (_material.HasProperty("_Surface"))
                    {
                        _material.SetFloat("_Surface", 1f);
                    }

                    if (_material.HasProperty("_Blend"))
                    {
                        _material.SetFloat("_Blend", 0f);
                    }

                    if (_material.HasProperty("_SrcBlend"))
                    {
                        _material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    }

                    if (_material.HasProperty("_DstBlend"))
                    {
                        _material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    }

                    if (_material.HasProperty("_ZWrite"))
                    {
                        _material.SetFloat("_ZWrite", 0f);
                    }

                    if (_material.HasProperty("_Cull"))
                    {
                        _material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                    }

                    _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _material.SetOverrideTag("RenderType", "Transparent");
                    _material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }

                _quadRenderer.sharedMaterial = _material;
            }

            _quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _quadRenderer.receiveShadows = false;
        }

        private void BuildFlickerLight()
        {
            GameObject lightGo = new GameObject("ChaserFlickerLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, BillboardHeightOffset, 0f);

            _flickerLight = lightGo.AddComponent<Light>();
            _flickerLight.type = LightType.Point;
            _flickerLight.color = new Color(1f, 0.24f, 0.16f, 1f);
            _flickerLight.range = 8.5f;
            _flickerLight.intensity = 1.65f;
            _flickerLight.shadows = LightShadows.None;
        }

        private void BuildAudioSource()
        {
            EvadeAssetLibrary.GetChaserTexture(VariantIndex, out string texName);
            AudioClip clip = EvadeAssetLibrary.GetChaserAudioClip(VariantIndex, texName);

            _audioSource = gameObject.AddComponent<AudioSource>();
            if (Audio.AudioManager.Instance != null && Audio.AudioManager.Instance.soundEffect != null)
            {
                _audioSource.outputAudioMixerGroup = Audio.AudioManager.Instance.soundEffect;
            }

            _audioSource.clip = clip;
            _useNativeAudioLoop = clip == null || EvadeAssetPairing.ShouldUseNativeLoop(clip.length);
            _audioSource.loop = _useNativeAudioLoop;
            _shortClipReplayTimer = EvadeAssetPairing.GetShortClipRepeatGap(false);
            _audioSource.spatialBlend = 1f;
            _audioSource.minDistance = 4f;
            _audioSource.maxDistance = 42f;
            // Custom curve decays smoothly to true 0.0 at maxDistance so distant chasers don't drone across the map.
            _audioSource.rolloffMode = AudioRolloffMode.Custom;
            _audioSource.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.12f, 0.85f),
                new Keyframe(0.35f, 0.38f),
                new Keyframe(0.68f, 0.12f),
                new Keyframe(1f, 0f)));
            _audioSource.volume = 0.95f;
            _audioSource.dopplerLevel = 0.35f;
            _audioSource.playOnAwake = false;
            if (clip != null)
            {
                _audioSource.Play();
            }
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

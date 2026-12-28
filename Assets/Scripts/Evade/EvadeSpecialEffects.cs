using System.Collections.Generic;
using Manager;
using PlayerCameraController;
using UnityEngine;
using UnityEngine.Rendering;

namespace Evade
{
    /// <summary>
    /// Applies and cleanly restores Unity runtime environment effects for Evade special rounds
    /// (Darkness lighting/fog/flashlight, Moon Jump low gravity) with guaranteed teardown.
    /// </summary>
    public sealed class EvadeSpecialEffects
    {
        private bool _capturedBaseline;
        private bool _origFog;
        private FogMode _origFogMode;
        private Color _origFogColor;
        private float _origFogDensity;
        private AmbientMode _origAmbientMode;
        private Color _origAmbientLight;
        private float _origAmbientIntensity;
        private Vector3 _origGravity;

        private readonly List<(Light light, float originalIntensity)> _dimmedLights = new List<(Light, float)>();
        private GameObject _flashlightObject;
        private EvadeSpecialRoundType _appliedType = EvadeSpecialRoundType.None;

        public EvadeSpecialRoundType AppliedType => _appliedType;

        public void Apply(EvadeSpecialRoundType type)
        {
            if (type == _appliedType)
            {
                return;
            }

            RestoreAll();

            if (type == EvadeSpecialRoundType.None)
            {
                return;
            }

            CaptureBaselineIfNeeded();
            EvadeSpecialRoundConfig config = EvadeSpecialRounds.GetConfig(type);
            _appliedType = type;

            if (Mathf.Abs(config.GravityScale - 1f) > 0.001f)
            {
                Physics.gravity = _origGravity * config.GravityScale;
            }

#if !UNITY_SERVER
            if (config.EnableDarkness)
            {
                ApplyDarkness();
            }
#endif
        }

        public void UpdateFlashlightAttachment()
        {
#if !UNITY_SERVER
            if (_appliedType != EvadeSpecialRoundType.Darkness)
            {
                return;
            }

            Transform cam = null;
            if (MoveCamera.Instance != null && MoveCamera.Instance.camTransform != null)
            {
                cam = MoveCamera.Instance.camTransform;
            }
            else if (ListenerManager.Instance != null && ListenerManager.Instance.cameraTransform != null)
            {
                cam = ListenerManager.Instance.cameraTransform;
            }

            if (cam == null)
            {
                return;
            }

            if (_flashlightObject == null)
            {
                _flashlightObject = new GameObject("EvadeDarknessFlashlight");
                Light spot = _flashlightObject.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.color = new Color(1f, 0.96f, 0.86f, 1f);
                spot.range = 24f;
                spot.spotAngle = 60f;
                spot.intensity = 2.6f;
                spot.shadows = LightShadows.None;
            }

            _flashlightObject.transform.position = cam.position;
            _flashlightObject.transform.rotation = cam.rotation;
#endif
        }

        public void UpdateDarknessFlicker(float timeSeconds)
        {
#if !UNITY_SERVER
            if (_appliedType != EvadeSpecialRoundType.Darkness || _dimmedLights.Count == 0)
            {
                return;
            }

            for (int i = 0; i < _dimmedLights.Count; i++)
            {
                Light l = _dimmedLights[i].light;
                if (l == null)
                {
                    continue;
                }

                float wave = 0.72f + 0.28f * Mathf.Sin(timeSeconds * (6.5f + (i % 5) * 2.1f) + i * 1.7f);
                l.intensity = _dimmedLights[i].originalIntensity * 0.12f * wave;
            }
#endif
        }

        public void RestoreAll()
        {
            if (!_capturedBaseline && _dimmedLights.Count == 0 && _flashlightObject == null && _appliedType == EvadeSpecialRoundType.None)
            {
                return;
            }

            if (_capturedBaseline)
            {
                Physics.gravity = _origGravity;
#if !UNITY_SERVER
                RenderSettings.fog = _origFog;
                RenderSettings.fogMode = _origFogMode;
                RenderSettings.fogColor = _origFogColor;
                RenderSettings.fogDensity = _origFogDensity;
                RenderSettings.ambientMode = _origAmbientMode;
                RenderSettings.ambientLight = _origAmbientLight;
                RenderSettings.ambientIntensity = _origAmbientIntensity;
#endif
                _capturedBaseline = false;
            }

            for (int i = 0; i < _dimmedLights.Count; i++)
            {
                Light light = _dimmedLights[i].light;
                if (light != null)
                {
                    light.intensity = _dimmedLights[i].originalIntensity;
                }
            }

            _dimmedLights.Clear();

            if (_flashlightObject != null)
            {
                Object.Destroy(_flashlightObject);
                _flashlightObject = null;
            }

            _appliedType = EvadeSpecialRoundType.None;
        }

        private void CaptureBaselineIfNeeded()
        {
            if (_capturedBaseline)
            {
                return;
            }

            _capturedBaseline = true;
            _origGravity = Physics.gravity;
#if !UNITY_SERVER
            _origFog = RenderSettings.fog;
            _origFogMode = RenderSettings.fogMode;
            _origFogColor = RenderSettings.fogColor;
            _origFogDensity = RenderSettings.fogDensity;
            _origAmbientMode = RenderSettings.ambientMode;
            _origAmbientLight = RenderSettings.ambientLight;
            _origAmbientIntensity = RenderSettings.ambientIntensity;
#endif
        }

        private void ApplyDarkness()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.01f, 0.01f, 0.02f, 1f);
            RenderSettings.fogDensity = 0.095f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.03f, 0.03f, 0.05f, 1f);
            RenderSettings.ambientIntensity = 0.12f;

            Light[] sceneLights = Object.FindObjectsOfType<Light>();
            for (int i = 0; i < sceneLights.Length; i++)
            {
                Light l = sceneLights[i];
                if (l == null || l.gameObject == _flashlightObject || l.GetComponentInParent<EvadeChaserVisual>() != null)
                {
                    continue;
                }

                if (l.type == LightType.Directional || l.type == LightType.Point || l.type == LightType.Spot)
                {
                    _dimmedLights.Add((l, l.intensity));
                    l.intensity *= 0.12f;
                }
            }

            UpdateFlashlightAttachment();
        }
    }
}

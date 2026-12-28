using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Evade
{
    /// <summary>
    /// Client-side runtime HUD overlay for Evade mode:
    /// - Red danger screen filter that strengthens as the nearest chaser gets closer.
    /// - Status banner, interaction prompts, and utility meter without editing any scene/prefab.
    /// </summary>
    public sealed class EvadeOverlayUI : MonoBehaviour
    {
        private Canvas _canvas;
        private RawImage _redOverlay;
        private TextMeshProUGUI _bannerText;
        private TextMeshProUGUI _promptText;
        private TextMeshProUGUI _statusText;

        public float CurrentRedAlpha { get; private set; }

        public static EvadeOverlayUI Create(Transform parent)
        {
#if UNITY_SERVER
            return null;
#else
            GameObject go = new GameObject("EvadeOverlayCanvas");
            go.transform.SetParent(parent, false);
            EvadeOverlayUI ui = go.AddComponent<EvadeOverlayUI>();
            ui.BuildUI();
            return ui;
#endif
        }

        public void SetRedProximityDistance(float nearestChaserDistance)
        {
            if (_redOverlay == null)
            {
                return;
            }

            float alpha = EvadeProximityMath.ComputeRedOverlayAlpha(nearestChaserDistance, Time.unscaledTime);
            CurrentRedAlpha = alpha;
            Color c = _redOverlay.color;
            c.a = alpha;
            _redOverlay.color = c;
            _redOverlay.enabled = alpha > 0.004f;
        }

        public void SetBanner(string text, Color color)
        {
            if (_bannerText == null)
            {
                return;
            }

            bool show = !string.IsNullOrEmpty(text);
            _bannerText.gameObject.SetActive(show);
            if (show)
            {
                _bannerText.text = text;
                _bannerText.color = color;
            }
        }

        public void SetPrompt(string text)
        {
            if (_promptText == null)
            {
                return;
            }

            bool show = !string.IsNullOrEmpty(text);
            _promptText.gameObject.SetActive(show);
            if (show)
            {
                _promptText.text = text;
            }
        }

        public void SetStatus(string text)
        {
            if (_statusText == null)
            {
                return;
            }

            bool show = !string.IsNullOrEmpty(text);
            _statusText.gameObject.SetActive(show);
            if (show)
            {
                _statusText.text = text;
            }
        }

        public void SetHudVisible(bool visible)
        {
            if (_canvas != null && _canvas.enabled != visible)
            {
                _canvas.enabled = visible;
            }
        }

        private void BuildUI()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Keep below pause, scoreboard, and loading screen overlays.
            _canvas.sortingOrder = 5;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Full-screen red proximity filter (non-blocking).
            GameObject redGo = new GameObject("RedProximityFilter");
            redGo.transform.SetParent(transform, false);
            RectTransform redRect = redGo.AddComponent<RectTransform>();
            redRect.anchorMin = Vector2.zero;
            redRect.anchorMax = Vector2.one;
            redRect.offsetMin = Vector2.zero;
            redRect.offsetMax = Vector2.zero;

            _redOverlay = redGo.AddComponent<RawImage>();
            _redOverlay.texture = EvadeAssetLibrary.GetRedVignetteTexture();
            _redOverlay.color = new Color(1f, 1f, 1f, 0f);
            _redOverlay.raycastTarget = false;
            _redOverlay.enabled = false;

            _bannerText = CreateLabel("RoundBanner", new Vector2(0.5f, 0.87f), new Vector2(960f, 64f), 34f, TextAlignmentOptions.Center);
            _promptText = CreateLabel("InteractionPrompt", new Vector2(0.5f, 0.24f), new Vector2(920f, 96f), 28f, TextAlignmentOptions.Center);
            _statusText = CreateLabel("EvadeStatus", new Vector2(0.5f, 0.08f), new Vector2(920f, 48f), 24f, TextAlignmentOptions.Center);

            _bannerText.gameObject.SetActive(false);
            _promptText.gameObject.SetActive(false);
            _statusText.gameObject.SetActive(false);
        }

        private TextMeshProUGUI CreateLabel(
            string objectName,
            Vector2 anchor,
            Vector2 size,
            float fontSize,
            TextAlignmentOptions alignment)
        {
            GameObject labelGo = new GameObject(objectName);
            labelGo.transform.SetParent(transform, false);
            RectTransform rt = labelGo.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;

            TextMeshProUGUI tmp = labelGo.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            tmp.alignment = alignment;
            tmp.color = Color.white;
            tmp.outlineWidth = 0.18f;
            tmp.outlineColor = new Color32(0, 0, 0, 210);
            tmp.raycastTarget = false;
            tmp.enableWordWrapping = true;
            tmp.fontStyle = FontStyles.Bold;
            return tmp;
        }
    }
}

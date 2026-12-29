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
        private GameObject _reviveRoot;
        private Image _reviveRingFill;
        private Image _reviveBarFill;
        private TextMeshProUGUI _reviveLabel;
        private GameObject _spawnWaypointRoot;
        private RectTransform _spawnWaypointRect;
        private Image _spawnWaypointDiamond;
        private Image _spawnWaypointBg;
        private TextMeshProUGUI _spawnWaypointLabel;
        private Texture2D _ringTexture;
        private Sprite _ringSprite;
        private Texture2D _solidTexture;
        private Sprite _solidSprite;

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

        public void SetReviveProgress(bool visible, float normalizedProgress, string label)
        {
            if (_reviveRoot == null)
            {
                return;
            }

            if (_reviveRoot.activeSelf != visible)
            {
                _reviveRoot.SetActive(visible);
            }

            if (!visible)
            {
                return;
            }

            float clamped = Mathf.Clamp01(normalizedProgress);
            if (_reviveRingFill != null)
            {
                _reviveRingFill.fillAmount = clamped;
            }

            if (_reviveBarFill != null)
            {
                _reviveBarFill.fillAmount = clamped;
            }

            if (_reviveLabel != null)
            {
                _reviveLabel.text = string.IsNullOrEmpty(label)
                    ? $"{Mathf.RoundToInt(clamped * 100f)}%"
                    : label;
            }
        }

        public void SetHudVisible(bool visible)
        {
            if (_canvas != null && _canvas.enabled != visible)
            {
                _canvas.enabled = visible;
            }
        }

        public void SetChaserSpawnWaypoint(bool visible, Vector2 viewportPos, int distanceMeters, float alpha, bool clampedToEdge)
        {
            if (_spawnWaypointRoot == null)
            {
                return;
            }

            float clampedAlpha = Mathf.Clamp01(alpha);
            bool show = visible && clampedAlpha > 0.005f;
            if (_spawnWaypointRoot.activeSelf != show)
            {
                _spawnWaypointRoot.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            if (_spawnWaypointRect != null)
            {
                _spawnWaypointRect.anchorMin = viewportPos;
                _spawnWaypointRect.anchorMax = viewportPos;
                _spawnWaypointRect.anchoredPosition = Vector2.zero;
            }

            if (_spawnWaypointDiamond != null)
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 7.5f);
                Color c = clampedToEdge
                    ? new Color(1f, 0.35f, 0.16f, clampedAlpha * pulse)
                    : new Color(1f, 0.22f, 0.14f, clampedAlpha * pulse);
                _spawnWaypointDiamond.color = c;
            }

            if (_spawnWaypointBg != null)
            {
                _spawnWaypointBg.color = new Color(0.08f, 0.04f, 0.05f, 0.78f * clampedAlpha);
            }

            if (_spawnWaypointLabel != null)
            {
                _spawnWaypointLabel.text = $"NEXTBOTS \u2022 {Mathf.Max(0, distanceMeters)}m";
                _spawnWaypointLabel.color = new Color(1f, 0.90f, 0.84f, clampedAlpha);
            }
        }

        private void OnDestroy()
        {
            if (_ringSprite != null)
            {
                Destroy(_ringSprite);
                _ringSprite = null;
            }

            if (_ringTexture != null)
            {
                Destroy(_ringTexture);
                _ringTexture = null;
            }

            if (_solidSprite != null)
            {
                Destroy(_solidSprite);
                _solidSprite = null;
            }

            if (_solidTexture != null)
            {
                Destroy(_solidTexture);
                _solidTexture = null;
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
            _promptText = CreateLabel("InteractionPrompt", new Vector2(0.5f, 0.22f), new Vector2(920f, 96f), 28f, TextAlignmentOptions.Center);
            _statusText = CreateLabel("EvadeStatus", new Vector2(0.5f, 0.08f), new Vector2(920f, 48f), 24f, TextAlignmentOptions.Center);
            BuildReviveProgressWidget();
            BuildSpawnWaypointWidget();

            _bannerText.gameObject.SetActive(false);
            _promptText.gameObject.SetActive(false);
            _statusText.gameObject.SetActive(false);
        }

        private void BuildSpawnWaypointWidget()
        {
            _spawnWaypointRoot = new GameObject("ChaserSpawnWaypoint");
            _spawnWaypointRoot.transform.SetParent(transform, false);
            _spawnWaypointRect = _spawnWaypointRoot.AddComponent<RectTransform>();
            _spawnWaypointRect.anchorMin = new Vector2(0.5f, 0.5f);
            _spawnWaypointRect.anchorMax = new Vector2(0.5f, 0.5f);
            _spawnWaypointRect.pivot = new Vector2(0.5f, 0.5f);
            _spawnWaypointRect.sizeDelta = new Vector2(210f, 66f);
            _spawnWaypointRect.anchoredPosition = Vector2.zero;

            GameObject diamondGo = new GameObject("WaypointDiamond");
            diamondGo.transform.SetParent(_spawnWaypointRoot.transform, false);
            RectTransform dRect = diamondGo.AddComponent<RectTransform>();
            dRect.anchorMin = new Vector2(0.5f, 0.78f);
            dRect.anchorMax = new Vector2(0.5f, 0.78f);
            dRect.pivot = new Vector2(0.5f, 0.5f);
            dRect.sizeDelta = new Vector2(18f, 18f);
            dRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _spawnWaypointDiamond = diamondGo.AddComponent<Image>();
            _spawnWaypointDiamond.sprite = _solidSprite;
            _spawnWaypointDiamond.color = new Color(1f, 0.22f, 0.14f, 0.95f);
            _spawnWaypointDiamond.raycastTarget = false;

            GameObject pillGo = new GameObject("WaypointPillBg");
            pillGo.transform.SetParent(_spawnWaypointRoot.transform, false);
            RectTransform pRect = pillGo.AddComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0.5f, 0.25f);
            pRect.anchorMax = new Vector2(0.5f, 0.25f);
            pRect.pivot = new Vector2(0.5f, 0.5f);
            pRect.sizeDelta = new Vector2(204f, 30f);
            _spawnWaypointBg = pillGo.AddComponent<Image>();
            _spawnWaypointBg.sprite = _solidSprite;
            _spawnWaypointBg.color = new Color(0.08f, 0.04f, 0.05f, 0.78f);
            _spawnWaypointBg.raycastTarget = false;

            GameObject labelGo = new GameObject("WaypointLabel");
            labelGo.transform.SetParent(pillGo.transform, false);
            RectTransform lRect = labelGo.AddComponent<RectTransform>();
            lRect.anchorMin = Vector2.zero;
            lRect.anchorMax = Vector2.one;
            lRect.offsetMin = Vector2.zero;
            lRect.offsetMax = Vector2.zero;
            _spawnWaypointLabel = labelGo.AddComponent<TextMeshProUGUI>();
            _spawnWaypointLabel.fontSize = 18f;
            _spawnWaypointLabel.alignment = TextAlignmentOptions.Center;
            _spawnWaypointLabel.color = new Color(1f, 0.90f, 0.84f, 1f);
            _spawnWaypointLabel.outlineWidth = 0.18f;
            _spawnWaypointLabel.outlineColor = new Color32(0, 0, 0, 220);
            _spawnWaypointLabel.fontStyle = FontStyles.Bold;
            _spawnWaypointLabel.raycastTarget = false;

            _spawnWaypointRoot.SetActive(false);
        }

        private void BuildReviveProgressWidget()
        {
            _ringTexture = CreateRingTexture(128, 0.34f, 0.48f);
            _ringSprite = Sprite.Create(
                _ringTexture,
                new Rect(0f, 0f, _ringTexture.width, _ringTexture.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect);

            _solidTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            _solidTexture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            _solidTexture.Apply(false, true);
            _solidSprite = Sprite.Create(
                _solidTexture,
                new Rect(0f, 0f, 2f, 2f),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect);

            _reviveRoot = new GameObject("ReviveProgressWidget");
            _reviveRoot.transform.SetParent(transform, false);
            RectTransform rootRect = _reviveRoot.AddComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0.5f, 0.34f);
            rootRect.anchorMax = new Vector2(0.5f, 0.34f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);
            rootRect.sizeDelta = new Vector2(360f, 128f);
            rootRect.anchoredPosition = Vector2.zero;

            // Radial progress ring background
            GameObject ringBgGo = new GameObject("ReviveRingBg");
            ringBgGo.transform.SetParent(_reviveRoot.transform, false);
            RectTransform ringBgRect = ringBgGo.AddComponent<RectTransform>();
            ringBgRect.anchorMin = new Vector2(0.5f, 0.72f);
            ringBgRect.anchorMax = new Vector2(0.5f, 0.72f);
            ringBgRect.pivot = new Vector2(0.5f, 0.5f);
            ringBgRect.sizeDelta = new Vector2(76f, 76f);
            Image ringBgImg = ringBgGo.AddComponent<Image>();
            ringBgImg.sprite = _ringSprite;
            ringBgImg.color = new Color(0.08f, 0.10f, 0.14f, 0.75f);
            ringBgImg.raycastTarget = false;

            // Radial progress ring fill
            GameObject ringFillGo = new GameObject("ReviveRingFill");
            ringFillGo.transform.SetParent(_reviveRoot.transform, false);
            RectTransform ringFillRect = ringFillGo.AddComponent<RectTransform>();
            ringFillRect.anchorMin = new Vector2(0.5f, 0.72f);
            ringFillRect.anchorMax = new Vector2(0.5f, 0.72f);
            ringFillRect.pivot = new Vector2(0.5f, 0.5f);
            ringFillRect.sizeDelta = new Vector2(76f, 76f);
            _reviveRingFill = ringFillGo.AddComponent<Image>();
            _reviveRingFill.sprite = _ringSprite;
            _reviveRingFill.type = Image.Type.Filled;
            _reviveRingFill.fillMethod = Image.FillMethod.Radial360;
            _reviveRingFill.fillOrigin = (int)Image.Origin360.Top;
            _reviveRingFill.fillClockwise = true;
            _reviveRingFill.fillAmount = 0f;
            _reviveRingFill.color = new Color(0.28f, 0.94f, 0.52f, 0.98f);
            _reviveRingFill.raycastTarget = false;

            // Horizontal progress bar track
            GameObject barBgGo = new GameObject("ReviveBarBg");
            barBgGo.transform.SetParent(_reviveRoot.transform, false);
            RectTransform barBgRect = barBgGo.AddComponent<RectTransform>();
            barBgRect.anchorMin = new Vector2(0.5f, 0.24f);
            barBgRect.anchorMax = new Vector2(0.5f, 0.24f);
            barBgRect.pivot = new Vector2(0.5f, 0.5f);
            barBgRect.sizeDelta = new Vector2(320f, 16f);
            Image barBgImg = barBgGo.AddComponent<Image>();
            barBgImg.sprite = _solidSprite;
            barBgImg.color = new Color(0.08f, 0.10f, 0.14f, 0.82f);
            barBgImg.raycastTarget = false;

            // Horizontal progress bar fill
            GameObject barFillGo = new GameObject("ReviveBarFill");
            barFillGo.transform.SetParent(barBgGo.transform, false);
            RectTransform barFillRect = barFillGo.AddComponent<RectTransform>();
            barFillRect.anchorMin = new Vector2(0f, 0f);
            barFillRect.anchorMax = new Vector2(1f, 1f);
            barFillRect.offsetMin = new Vector2(2f, 2f);
            barFillRect.offsetMax = new Vector2(-2f, -2f);
            _reviveBarFill = barFillGo.AddComponent<Image>();
            _reviveBarFill.sprite = _solidSprite;
            _reviveBarFill.type = Image.Type.Filled;
            _reviveBarFill.fillMethod = Image.FillMethod.Horizontal;
            _reviveBarFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _reviveBarFill.fillAmount = 0f;
            _reviveBarFill.color = new Color(0.28f, 0.94f, 0.52f, 0.98f);
            _reviveBarFill.raycastTarget = false;

            // Label beneath bar
            GameObject labelGo = new GameObject("ReviveLabel");
            labelGo.transform.SetParent(_reviveRoot.transform, false);
            RectTransform labelRect = labelGo.AddComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0.5f, 0.02f);
            labelRect.anchorMax = new Vector2(0.5f, 0.02f);
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.sizeDelta = new Vector2(360f, 34f);
            _reviveLabel = labelGo.AddComponent<TextMeshProUGUI>();
            _reviveLabel.fontSize = 22f;
            _reviveLabel.alignment = TextAlignmentOptions.Center;
            _reviveLabel.color = new Color(0.88f, 1f, 0.92f, 1f);
            _reviveLabel.outlineWidth = 0.18f;
            _reviveLabel.outlineColor = new Color32(0, 0, 0, 220);
            _reviveLabel.fontStyle = FontStyles.Bold;
            _reviveLabel.raycastTarget = false;

            _reviveRoot.SetActive(false);
        }

        private static Texture2D CreateRingTexture(int size, float innerRadiusNorm, float outerRadiusNorm)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float feather = 1.5f / size;

            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / size;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / size;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float outerAlpha = 1f - Mathf.Clamp01((r - (outerRadiusNorm - feather)) / (feather * 2f));
                    float innerAlpha = Mathf.Clamp01((r - (innerRadiusNorm - feather)) / (feather * 2f));
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(outerAlpha * innerAlpha) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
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

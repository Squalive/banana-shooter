using System;
using System.Collections.Generic;
#if !EVADE_VERIFICATION_BUILD
using UnityEngine;
#endif

namespace Evade
{
    /// <summary>
    /// Selects and orders built-in multiplayer maps that have a baked NavMesh for Evade mode.
    /// Abandoned Mall (EvadeMall), Mega Mall (EvadeMegaMall), Backroom, and WeirdCore are prioritized first.
    /// </summary>
    public static class EvadeMapCatalog
    {
        public const string AbandonedMallMapName = EvadeClassicMallLayout.SceneName;
        public const string AbandonedMallDisplayName = EvadeClassicMallLayout.DisplayName;
        public const string MegaMallMapName = EvadeMallLayout.SceneName;
        public const string MegaMallDisplayName = EvadeMallLayout.DisplayName;
        public const string DefaultMapName = AbandonedMallMapName;

        // Built-in multiplayer scenes with a baked Assets/Scenes/<Map>/NavMesh.asset.
        // EvadeMall is built and baked by EvadeClassicMallSceneBuilder; EvadeMegaMall by EvadeMallSceneBuilder.
        // IMALL and KARLSON lack a baked NavMesh and are intentionally excluded.
        private static readonly string[] NavMeshMapPriority =
        {
            AbandonedMallMapName,
            MegaMallMapName,
            "Backroom",
            "WeirdCore",
            "InDoor",
            "Water",
            "BananaTown",
            "Dast2",
            "Grass",
            "Pool Banana",
            "Special Banana",
        };

        public static IReadOnlyList<string> PriorityOrder => NavMeshMapPriority;

        public static bool HasCustomDisplayName(string mapName)
        {
            return string.Equals(mapName, AbandonedMallMapName, StringComparison.Ordinal)
                || string.Equals(mapName, MegaMallMapName, StringComparison.Ordinal);
        }

        public static string GetDisplayName(string mapName)
        {
            if (string.Equals(mapName, AbandonedMallMapName, StringComparison.Ordinal))
            {
                return AbandonedMallDisplayName;
            }

            if (string.Equals(mapName, MegaMallMapName, StringComparison.Ordinal))
            {
                return MegaMallDisplayName;
            }

            return mapName ?? string.Empty;
        }

        public static bool IsNavMeshMap(string mapName)
        {
            if (string.IsNullOrEmpty(mapName))
            {
                return false;
            }

            for (int i = 0; i < NavMeshMapPriority.Length; i++)
            {
                if (string.Equals(NavMeshMapPriority[i], mapName, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public static List<string> OrderNavMeshMapNames(IEnumerable<string> availableMapNames)
        {
            var result = new List<string>();
            if (availableMapNames == null)
            {
                return result;
            }

            var available = new HashSet<string>(StringComparer.Ordinal);
            foreach (var name in availableMapNames)
            {
                if (!string.IsNullOrEmpty(name))
                {
                    available.Add(name);
                }
            }

            for (int i = 0; i < NavMeshMapPriority.Length; i++)
            {
                string preferred = NavMeshMapPriority[i];
                if (available.Contains(preferred))
                {
                    result.Add(preferred);
                }
            }

            return result;
        }

#if !EVADE_VERIFICATION_BUILD
        private static Texture2D _cachedMallPreview;
        private static Texture2D _cachedMegaMallPreview;

        public static void EnsureEvadeMallRegistered(List<Map.Map> maps, Dictionary<string, Map.Map> nameToMap)
        {
            if (maps == null || nameToMap == null)
            {
                return;
            }

            RegisterRuntimeMapIfLoadable(maps, nameToMap, AbandonedMallMapName, GetOrCreateMallPreviewTexture);
            RegisterRuntimeMapIfLoadable(maps, nameToMap, MegaMallMapName, GetOrCreateMegaMallPreviewTexture);
        }

        private static void RegisterRuntimeMapIfLoadable(
            List<Map.Map> maps,
            Dictionary<string, Map.Map> nameToMap,
            string sceneName,
            Func<Texture2D> textureFactory)
        {
            if (nameToMap.TryGetValue(sceneName, out Map.Map existing) && existing != null)
            {
                if (existing.texture == null)
                {
                    existing.texture = textureFactory();
                }

                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                return;
            }

            Map.Map mallMap = ScriptableObject.CreateInstance<Map.Map>();
            mallMap.name = sceneName;
            mallMap.external = Map.MapExternal.None;
            mallMap.texture = textureFactory();
            mallMap.hideFlags = HideFlags.HideAndDontSave;

            maps.Add(mallMap);
            nameToMap[sceneName] = mallMap;
        }

        public static Texture2D GetOrCreateMegaMallPreviewTexture()
        {
            if (_cachedMegaMallPreview != null)
            {
                return _cachedMegaMallPreview;
            }

            const int width = 256;
            const int height = 144;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.name = "EvadeMegaMallPreview";
            tex.wrapMode = TextureWrapMode.Clamp;

            Color bgTop = new Color(0.14f, 0.17f, 0.24f, 1f);
            Color bgFloor = new Color(0.28f, 0.26f, 0.24f, 1f);
            Color skylight = new Color(0.46f, 0.62f, 0.80f, 1f);
            Color accentGold = new Color(0.98f, 0.78f, 0.26f, 1f);
            Color accentCyan = new Color(0.22f, 0.86f, 0.96f, 1f);
            Color accentCoral = new Color(0.94f, 0.34f, 0.30f, 1f);
            Color steel = new Color(0.36f, 0.39f, 0.44f, 1f);

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float ny = y / (float)(height - 1);
                for (int x = 0; x < width; x++)
                {
                    float nx = x / (float)(width - 1);
                    Color c = Color.Lerp(bgFloor, bgTop, ny);

                    // Grand 3-story vaulted skylight dome across center
                    if (ny > 0.76f && nx > 0.12f && nx < 0.88f)
                    {
                        c = Color.Lerp(skylight, bgTop, (ny - 0.76f) * 2.2f);
                        if (Mathf.Abs(nx - 0.25f) < 0.009f || Mathf.Abs(nx - 0.50f) < 0.009f || Mathf.Abs(nx - 0.75f) < 0.009f)
                        {
                            c = steel;
                        }
                    }

                    // Three stacked gallery tiers (L1 / L2 / L3)
                    bool onTier2 = ny > 0.42f && ny < 0.46f && (nx < 0.36f || nx > 0.64f);
                    bool onTier3 = ny > 0.62f && ny < 0.66f && (nx < 0.36f || nx > 0.64f);
                    if (onTier2 || onTier3)
                    {
                        c = steel;
                    }
                    else if (ny > 0.68f && ny < 0.71f && (nx < 0.32f || nx > 0.68f))
                    {
                        c = nx < 0.5f ? accentCyan : accentGold;
                    }
                    else if (ny > 0.48f && ny < 0.51f && (nx < 0.32f || nx > 0.68f))
                    {
                        c = nx < 0.5f ? accentGold : accentCoral;
                    }
                    else if (ny > 0.26f && ny < 0.29f && (nx < 0.32f || nx > 0.68f))
                    {
                        c = nx < 0.5f ? accentCoral : accentCyan;
                    }

                    // Central fountain ellipse at ground floor center
                    float fx = (nx - 0.50f) * 2.4f;
                    float fy = (ny - 0.16f) * 4.2f;
                    if (fx * fx + fy * fy < 0.06f)
                    {
                        c = accentCyan * 0.9f;
                    }

                    pixels[y * width + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.HideAndDontSave;
            _cachedMegaMallPreview = tex;
            return _cachedMegaMallPreview;
        }

        public static Texture2D GetOrCreateMallPreviewTexture()
        {
            if (_cachedMallPreview != null)
            {
                return _cachedMallPreview;
            }

            const int width = 256;
            const int height = 144;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.name = "EvadeMallPreview";
            tex.wrapMode = TextureWrapMode.Clamp;

            Color bgTop = new Color(0.09f, 0.12f, 0.19f, 1f);
            Color bgFloor = new Color(0.18f, 0.17f, 0.18f, 1f);
            Color skylight = new Color(0.24f, 0.35f, 0.52f, 1f);
            Color neonCyan = new Color(0.18f, 0.90f, 0.98f, 1f);
            Color neonGold = new Color(0.96f, 0.78f, 0.20f, 1f);
            Color neonRed = new Color(0.92f, 0.26f, 0.30f, 1f);
            Color steel = new Color(0.32f, 0.35f, 0.40f, 1f);

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float ny = y / (float)(height - 1);
                for (int x = 0; x < width; x++)
                {
                    float nx = x / (float)(width - 1);
                    Color c = Color.Lerp(bgFloor, bgTop, ny);

                    // Vaulted skylight window at top center
                    if (ny > 0.74f && nx > 0.20f && nx < 0.80f)
                    {
                        c = Color.Lerp(skylight, bgTop, (ny - 0.74f) * 2.0f);
                        if (Mathf.Abs(nx - 0.35f) < 0.01f || Mathf.Abs(nx - 0.50f) < 0.01f || Mathf.Abs(nx - 0.65f) < 0.01f)
                        {
                            c = steel;
                        }
                    }

                    // Upper mezzanine deck & glowing storefront neon bars
                    if (ny > 0.48f && ny < 0.54f && (nx < 0.32f || nx > 0.68f))
                    {
                        c = steel;
                    }
                    else if (ny > 0.60f && ny < 0.64f)
                    {
                        if (nx > 0.06f && nx < 0.28f)
                        {
                            c = neonCyan;
                        }
                        else if (nx > 0.72f && nx < 0.94f)
                        {
                            c = neonGold;
                        }
                    }
                    else if (ny > 0.34f && ny < 0.38f)
                    {
                        if (nx > 0.06f && nx < 0.28f)
                        {
                            c = neonGold;
                        }
                        else if (nx > 0.72f && nx < 0.94f)
                        {
                            c = neonRed;
                        }
                    }

                    // Overhead grapple pods glowing cyan in the atrium
                    float[] podXs = { 0.36f, 0.50f, 0.64f };
                    for (int p = 0; p < podXs.Length; p++)
                    {
                        float dx = (nx - podXs[p]) * 1.77f;
                        float dy = ny - 0.67f;
                        if (dx * dx + dy * dy < 0.0012f)
                        {
                            c = neonCyan;
                        }
                    }

                    // Escalator diagonal silhouettes connecting ground floor to mezzanine
                    float leftEsc = Mathf.Abs((ny - 0.16f) - (0.34f - nx) * 1.4f);
                    float rightEsc = Mathf.Abs((ny - 0.16f) - (nx - 0.66f) * 1.4f);
                    if (ny > 0.16f && ny < 0.50f && ((nx > 0.18f && nx < 0.44f && leftEsc < 0.025f) || (nx > 0.56f && nx < 0.82f && rightEsc < 0.025f)))
                    {
                        c = neonGold * 0.85f;
                    }

                    pixels[y * width + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.HideAndDontSave;
            _cachedMallPreview = tex;
            return _cachedMallPreview;
        }

        public static List<Map.Map> SelectNavMeshMaps(IList<Map.Map> availableMaps)
        {
            var result = new List<Map.Map>();
            if (availableMaps == null || availableMaps.Count == 0)
            {
                return result;
            }

            var byName = new Dictionary<string, Map.Map>(StringComparer.Ordinal);
            for (int i = 0; i < availableMaps.Count; i++)
            {
                Map.Map map = availableMaps[i];
                if (map != null && !string.IsNullOrEmpty(map.name) && !byName.ContainsKey(map.name))
                {
                    byName[map.name] = map;
                }
            }

            for (int i = 0; i < NavMeshMapPriority.Length; i++)
            {
                if (byName.TryGetValue(NavMeshMapPriority[i], out Map.Map found))
                {
                    result.Add(found);
                }
            }

            return result;
        }

        public static string ResolveDefaultMapName(IList<Map.Map> evadeMaps)
        {
            if (evadeMaps != null && evadeMaps.Count > 0 && evadeMaps[0] != null && !string.IsNullOrEmpty(evadeMaps[0].name))
            {
                return evadeMaps[0].name;
            }

            return DefaultMapName;
        }
#endif
    }
}

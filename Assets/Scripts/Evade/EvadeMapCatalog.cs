using System;
using System.Collections.Generic;

namespace Evade
{
    /// <summary>
    /// Selects and orders built-in multiplayer maps that have a baked NavMesh for Evade mode.
    /// Backroom and WeirdCore are always prioritized first.
    /// </summary>
    public static class EvadeMapCatalog
    {
        public const string DefaultMapName = "Backroom";

        // Built-in multiplayer scenes with a baked Assets/Scenes/<Map>/NavMesh.asset.
        // IMALL and KARLSON lack a baked NavMesh and are intentionally excluded.
        private static readonly string[] NavMeshMapPriority =
        {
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

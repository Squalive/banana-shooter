using System.Collections.Generic;
using UnityEngine;

namespace Evade
{
    /// <summary>
    /// Optional scene component holding dedicated nextbot spawn anchors for custom Evade maps
    /// such as Abandoned Mega-Mall (EvadeMall). Falls back to MapBound.spawnPos when absent.
    /// </summary>
    public sealed class EvadeChaserSpawnPoints : MonoBehaviour
    {
        public static EvadeChaserSpawnPoints Instance { get; private set; }

        public List<Transform> chaserSpawns = new List<Transform>();

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}

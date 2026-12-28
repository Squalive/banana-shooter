using System.Collections;
using CodingDaniel.MapEditor.MEEditor.MESave;
using Menu;
using Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Evade
{
    /// <summary>
    /// Authoritative and client-side coordinator for Evade mode.
    /// Checkpoint 1 establishes the selectable mode shell and 3-minute round length.
    /// </summary>
    public class EvadeMode : GameModes
    {
        public const float DefaultRoundDurationSeconds = 180f;

        public static EvadeMode Instance { get; private set; }

        private void Awake()
        {
            if (NetworkManager.ClientGameMode != GameMode.Evade)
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

            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.SetRichPreference(EvadeVoteDisplay.ModeDisplayName, sceneName);
            }

            if (LobbyManager.Instance != null)
            {
                LobbyManager.Instance.SetLobbyGameMode();
            }

            StartCoroutine(ApplyHudLabelsRoutine(sceneName));
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private IEnumerator ApplyHudLabelsRoutine(string mapName)
        {
            while (Manager.LoadingManager.Instance != null && Manager.LoadingManager.Instance.isLoading)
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

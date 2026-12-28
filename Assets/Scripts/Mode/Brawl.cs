using CodingDaniel.MapEditor.MEEditor.MESave;
using Menu;
using Multiplayer;
using Steamworks;
using UnityEngine.SceneManagement;

namespace Mode
{
    public class Brawl : GameModes
    {
        private void Awake()
        {
            var mode = NetworkManager.ClientGameMode;
            if (mode != GameMode.Brawl && mode != GameMode.Juggernaut && mode != GameMode.KnifeFlight)
            {
                enabled = false;
                return;
            }

            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName == "CustomMap" && MapSaver.CurrentMap != null) sceneName = MapSaver.CurrentMap.name;
            NetworkManager.Instance.SetRichPreference(mode.ToString(), sceneName);
            LobbyManager.Instance.SetLobbyGameMode();
            if (mode == GameMode.Brawl) Invoke(nameof(Voice), 1.5f);
        }

        void Voice()
        {
            VoiceLine.Instance.PlayVoice(VoiceKey.brawl);
            VoiceLine.Instance.PlayVoice(VoiceKey.brawl_description);
        }

    }
}

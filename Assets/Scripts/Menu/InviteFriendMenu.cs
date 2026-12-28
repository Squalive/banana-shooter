
using System.Collections.Generic;
using Audio;

using Manager;
using Multiplayer;
using Riptide.Transports.Steam;
using Steamworks;
using UnityEngine;
using SteamClient = Riptide.Transports.Steam.SteamClient;

namespace Menu
{
    public class InviteFriendMenu : MonoBehaviour
    {
        [SerializeField] private FriendDetailUI prefab;
        [SerializeField] private Transform content;

        [SerializeField] private GameObject window;
        private readonly List<FriendDetailUI> _rows = new();
        private string _status;
        private void RefreshFriends()
        {
            foreach (var row in _rows) if (row) Destroy(row.gameObject);
            _rows.Clear();
            var list = new List<Friend>();
            const EFriendFlags flags = EFriendFlags.k_EFriendFlagImmediate;
            int count = SteamFriends.GetFriendCount(flags);
            for (int i = 0; i < count; i++)
            {
                var id = SteamFriends.GetFriendByIndex(i, flags);
                if (!FriendManager.Friends.TryGetValue(id, out var friend))
                    friend = new Friend(id, SteamFriends.GetFriendPersonaName(id), SteamFriends.GetFriendPersonaState(id));
                else friend.RefreshState();
                list.Add(friend);
            }
            list.Sort((friend, friend1) => friend.PersonalState.CompareTo(friend1.PersonalState));
            list.Reverse();
            foreach (var friend in list)
            {
                FriendDetailUI ui = Instantiate(prefab, content);
                _rows.Add(ui);
                ui.Initialize(friend, true);

                ui.inviteBtn.onClick.AddListener(delegate { Invite(friend.SteamID); });
            }
            _status = list.Count == 0 ? "No Steam friends available. Share your lobby ID instead." : "";
        }

        void Invite(CSteamID id)
        {
            var lobby = LobbyManager.Instance.lobbyId;
            bool sent = lobby.IsLobby()
                ? SteamMatchmaking.InviteUserToLobby(lobby, id)
                : !string.IsNullOrEmpty(NetworkManager.Instance.ConnectionString) &&
                  SteamFriends.InviteUserToGame(id, NetworkManager.Instance.ConnectionString);
            _status = sent ? "Invite sent" : "Steam couldn't send the invite. Try sharing the lobby ID.";
            if (sent && NotificationMenu.Instance)
            {
                NotificationMenu.Instance.NewItem("nc_message", "nc_invite_sent");
            }
        }

        private void OnGUI()
        {
            if (window && window.activeInHierarchy && !string.IsNullOrEmpty(_status))
                GUI.Box(new Rect(Screen.width * 0.5f - 200, Screen.height - 65, 400, 32), _status);
        }


        public void DisplayInviteWindow()
        {
            AudioManager.Instance.PlayButton();
            RefreshFriends();
            window.SetActive(true);
        }
    }
}

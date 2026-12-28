using Manager;
using Multiplayer;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace Menu
{
    public class GameModeVoteItem : MonoBehaviour
    {
        [SerializeField] public Toggle toggle;

        [SerializeField] private LocalizeStringEvent text;

        [SerializeField] private TextMeshProUGUI amountText;

        [SerializeField] private RawImage icon;

        [SerializeField] private CanvasGroup voteAnimation;

        public void Initialize(GameMode gameMode, ToggleGroup group)
        {
            if (gameMode == GameMode.Evade)
            {
                Evade.EvadeVoteDisplay.ApplyVoteItem(text, amountText, icon, toggle, group);
                return;
            }

            text.SetEntry(gameMode.ToString());

            amountText.SetText("0");

            var iconMode = gameMode == GameMode.Juggernaut ? GameMode.Brawl :
                gameMode == GameMode.KnifeFlight ? GameMode.RocketMode : gameMode;
            icon.texture = PrefabManager.Instance.GetTexture2D($"gm_{iconMode.ToString().ToLowerInvariant()}");
            if (gameMode == GameMode.Juggernaut) icon.color = new Color(1f, 0.54f, 0.32f);
            if (gameMode == GameMode.KnifeFlight) icon.color = new Color(0.36f, 0.92f, 1f);

            toggle.group = group;
        }

        public void SetCount(ushort count)
        {
            amountText.SetText(count.ToString());
        }

        public void Animate()
        {
            voteAnimation.alpha = 1f;
        }

        private void Update()
        {
            voteAnimation.alpha = Mathf.Lerp(voteAnimation.alpha, 0f, Time.deltaTime * 10f);
        }
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace Evade
{
    /// <summary>
    /// Applies runtime text and icon display for Evade without requiring edits to
    /// localization tables or UI prefabs.
    /// </summary>
    public static class EvadeVoteDisplay
    {
        public const string ModeDisplayName = "Evade";
        public const string ModeTipDescription = "Survive the chasers for 3 minutes. Grapple away, shove bots back, carry (Q) and revive (hold E) downed teammates.";

        public static void ApplyVoteItem(
            LocalizeStringEvent labelEvent,
            TextMeshProUGUI amountText,
            RawImage icon,
            Toggle toggle,
            ToggleGroup group)
        {
            ApplyTextFallback(labelEvent, ModeDisplayName);

            if (amountText != null)
            {
                amountText.SetText("0");
            }

            if (icon != null)
            {
                icon.texture = EvadeAssetLibrary.GetVoteIcon();
                icon.color = Color.white;
            }

            if (toggle != null)
            {
                toggle.group = group;
            }
        }

        public static void ApplyTextFallback(LocalizeStringEvent localizeEvent, string fallbackText)
        {
            if (localizeEvent == null)
            {
                return;
            }

            localizeEvent.enabled = false;
            localizeEvent.OnUpdateString?.Invoke(fallbackText);

            TextMeshProUGUI tmp = localizeEvent.GetComponent<TextMeshProUGUI>();
            if (tmp == null)
            {
                tmp = localizeEvent.GetComponentInChildren<TextMeshProUGUI>();
            }

            if (tmp != null)
            {
                tmp.SetText(fallbackText);
            }
        }

        public static void RestoreLocalization(LocalizeStringEvent localizeEvent)
        {
            if (localizeEvent != null && !localizeEvent.enabled)
            {
                localizeEvent.enabled = true;
            }
        }
    }
}

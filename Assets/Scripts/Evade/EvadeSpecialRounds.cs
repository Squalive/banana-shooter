using System;

namespace Evade
{
    public enum EvadeSpecialRoundType : byte
    {
        None = 0,
        ExtraBots = 1,
        FasterBots = 2,
        Darkness = 3,
        MoonJump = 4,
        InvisibleBots = 5,
    }

    public readonly struct EvadeSpecialRoundConfig
    {
        public readonly EvadeSpecialRoundType Type;
        public readonly string DisplayName;
        public readonly string BannerText;
        public readonly int ExtraChaserCount;
        public readonly float ChaserSpeedMultiplier;
        public readonly float ChaserVisibilityAlpha;
        public readonly float JumpMultiplier;
        public readonly float GravityScale;
        public readonly bool EnableDarkness;

        public EvadeSpecialRoundConfig(
            EvadeSpecialRoundType type,
            string displayName,
            string bannerText,
            int extraChaserCount,
            float chaserSpeedMultiplier,
            float chaserVisibilityAlpha,
            float jumpMultiplier,
            float gravityScale,
            bool enableDarkness)
        {
            Type = type;
            DisplayName = displayName;
            BannerText = bannerText;
            ExtraChaserCount = extraChaserCount;
            ChaserSpeedMultiplier = chaserSpeedMultiplier;
            ChaserVisibilityAlpha = chaserVisibilityAlpha;
            JumpMultiplier = jumpMultiplier;
            GravityScale = gravityScale;
            EnableDarkness = enableDarkness;
        }
    }

    /// <summary>
    /// Pure C# catalog and scheduler for Evade special rounds (every 3rd round):
    /// Extra Bots, Faster Bots, Darkness, Moon Jump, and Invisible Bots.
    /// </summary>
    public static class EvadeSpecialRounds
    {
        public const int SpecialRoundInterval = 3;

        public static readonly EvadeSpecialRoundType[] AllModifiers =
        {
            EvadeSpecialRoundType.ExtraBots,
            EvadeSpecialRoundType.FasterBots,
            EvadeSpecialRoundType.Darkness,
            EvadeSpecialRoundType.MoonJump,
            EvadeSpecialRoundType.InvisibleBots,
        };

        public static bool IsSpecialRound(int roundNumber)
        {
            return roundNumber > 0 && (roundNumber % SpecialRoundInterval) == 0;
        }

        public static EvadeSpecialRoundType PickSpecialRound(
            int roundNumber,
            int randomRoll,
            EvadeSpecialRoundType previousSpecial)
        {
            if (!IsSpecialRound(roundNumber))
            {
                return EvadeSpecialRoundType.None;
            }

            int count = AllModifiers.Length;
            int index = ((randomRoll % count) + count) % count;
            EvadeSpecialRoundType chosen = AllModifiers[index];
            if (chosen == previousSpecial && count > 1)
            {
                chosen = AllModifiers[(index + 1) % count];
            }

            return chosen;
        }

        public static EvadeSpecialRoundConfig GetConfig(EvadeSpecialRoundType type)
        {
            switch (type)
            {
                case EvadeSpecialRoundType.ExtraBots:
                    return new EvadeSpecialRoundConfig(
                        type,
                        "Extra Bots",
                        "SPECIAL ROUND: EXTRA BOTS — SWARM INCOMING!",
                        extraChaserCount: 3,
                        chaserSpeedMultiplier: 1.0f,
                        chaserVisibilityAlpha: 1.0f,
                        jumpMultiplier: 1.0f,
                        gravityScale: 1.0f,
                        enableDarkness: false);

                case EvadeSpecialRoundType.FasterBots:
                    return new EvadeSpecialRoundConfig(
                        type,
                        "Faster Bots",
                        "SPECIAL ROUND: FASTER BOTS — USE GRAPPLE & SHOVE!",
                        extraChaserCount: 0,
                        chaserSpeedMultiplier: 1.22f,
                        chaserVisibilityAlpha: 1.0f,
                        jumpMultiplier: 1.0f,
                        gravityScale: 1.0f,
                        enableDarkness: false);

                case EvadeSpecialRoundType.Darkness:
                    return new EvadeSpecialRoundConfig(
                        type,
                        "Darkness",
                        "SPECIAL ROUND: DARKNESS — LIGHTS OUT!",
                        extraChaserCount: 0,
                        chaserSpeedMultiplier: 1.0f,
                        chaserVisibilityAlpha: 1.0f,
                        jumpMultiplier: 1.0f,
                        gravityScale: 1.0f,
                        enableDarkness: true);

                case EvadeSpecialRoundType.MoonJump:
                    return new EvadeSpecialRoundConfig(
                        type,
                        "Moon Jump",
                        "SPECIAL ROUND: MOON JUMP — LOW GRAVITY!",
                        extraChaserCount: 0,
                        chaserSpeedMultiplier: 1.0f,
                        chaserVisibilityAlpha: 1.0f,
                        jumpMultiplier: 1.45f,
                        gravityScale: 0.52f,
                        enableDarkness: false);

                case EvadeSpecialRoundType.InvisibleBots:
                    return new EvadeSpecialRoundConfig(
                        type,
                        "Invisible Bots",
                        "SPECIAL ROUND: INVISIBLE BOTS — LISTEN CLOSELY!",
                        extraChaserCount: 0,
                        chaserSpeedMultiplier: 1.0f,
                        chaserVisibilityAlpha: 0.0f,
                        jumpMultiplier: 1.0f,
                        gravityScale: 1.0f,
                        enableDarkness: false);

                default:
                    return new EvadeSpecialRoundConfig(
                        EvadeSpecialRoundType.None,
                        "Normal",
                        string.Empty,
                        extraChaserCount: 0,
                        chaserSpeedMultiplier: 1.0f,
                        chaserVisibilityAlpha: 1.0f,
                        jumpMultiplier: 1.0f,
                        gravityScale: 1.0f,
                        enableDarkness: false);
            }
        }
    }
}

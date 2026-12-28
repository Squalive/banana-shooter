using System;
using System.Collections.Generic;
using System.IO;

namespace Evade
{
    public sealed class EvadeNextbotGroup
    {
        public string BaseStem { get; }
        public List<int> TextureIndices { get; }

        public EvadeNextbotGroup(string baseStem)
        {
            BaseStem = baseStem;
            TextureIndices = new List<int>();
        }
    }

    /// <summary>
    /// Pure-C# asset pairing, multi-variant nextbot grouping (<stem>__NN.png),
    /// billboard aspect-ratio sizing, and short-clip looping policy for Evade nextbots.
    /// Ensures every chaser image pairs 1-to-1 with its matching audio stem.
    /// </summary>
    public static class EvadeAssetPairing
    {
        public const string VariantSeparator = "__";
        public const float NativeLoopMinDurationSeconds = 1.6f;
        public const float ShortClipWanderGapSeconds = 0.30f;
        public const float ShortClipChaseGapSeconds = 0.18f;
        public const float MinBillboardAspect = 0.65f;
        public const float MaxBillboardAspect = 1.45f;
        public const float MaxBillboardHeight = 2.95f;

        public static string NormalizeStem(string assetName)
        {
            if (string.IsNullOrWhiteSpace(assetName))
            {
                return string.Empty;
            }

            string trimmed = assetName.Trim();
            string withoutExt = Path.GetFileNameWithoutExtension(trimmed);
            return string.IsNullOrEmpty(withoutExt) ? trimmed : withoutExt.Trim();
        }

        /// <summary>
        /// Strips any multi-variant suffix ("__NN") from a nextbot stem so variants like
        /// "06_amogus__01", "06_amogus__02", and "06_amogus__03" group under "06_amogus"
        /// and all pair with "06_amogus.mp3".
        /// </summary>
        public static string GetBaseStem(string assetName)
        {
            string stem = NormalizeStem(assetName);
            if (string.IsNullOrEmpty(stem))
            {
                return string.Empty;
            }

            int sepIdx = stem.LastIndexOf(VariantSeparator, StringComparison.Ordinal);
            if (sepIdx > 0 && sepIdx + VariantSeparator.Length < stem.Length)
            {
                return stem.Substring(0, sepIdx).Trim();
            }

            return stem;
        }

        /// <summary>
        /// Groups sorted chaser textures by base stem so multi-variant nextbots (e.g. 06_amogus__01..03)
        /// count as a single distinct nextbot with equal spawn probability.
        /// </summary>
        public static List<EvadeNextbotGroup> GroupNextbots(IReadOnlyList<string> textureNames)
        {
            var groups = new List<EvadeNextbotGroup>();
            if (textureNames == null || textureNames.Count == 0)
            {
                return groups;
            }

            var byStem = new Dictionary<string, EvadeNextbotGroup>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < textureNames.Count; i++)
            {
                string baseStem = GetBaseStem(textureNames[i]);
                if (string.IsNullOrEmpty(baseStem))
                {
                    baseStem = $"variant_{i}";
                }

                if (!byStem.TryGetValue(baseStem, out EvadeNextbotGroup group))
                {
                    group = new EvadeNextbotGroup(baseStem);
                    byStem[baseStem] = group;
                    groups.Add(group);
                }

                group.TextureIndices.Add(i);
            }

            return groups;
        }

        /// <summary>
        /// Server-side round selection:
        /// 1. Groups textures by base stem so every distinct nextbot has equal spawn weight.
        /// 2. Picks ONE random variant texture per multi-variant nextbot for the entire round.
        /// 3. Shuffles distinct nextbots and returns desiredCount texture indices so every player
        ///    receives the exact same texture index via ChaserSpawn and late-join snapshots.
        /// </summary>
        public static List<byte> SelectRoundTextureIndices(
            IReadOnlyList<string> textureNames,
            int desiredCount,
            Func<int, int> nextRandomInt)
        {
            var result = new List<byte>();
            if (desiredCount <= 0)
            {
                return result;
            }

            List<EvadeNextbotGroup> groups = GroupNextbots(textureNames);
            if (groups.Count == 0)
            {
                for (int i = 0; i < desiredCount; i++)
                {
                    result.Add((byte)(i % 4));
                }

                return result;
            }

            Func<int, int> rng = nextRandomInt ?? (max => 0);
            int[] chosenVariantPerGroup = new int[groups.Count];
            for (int g = 0; g < groups.Count; g++)
            {
                List<int> variants = groups[g].TextureIndices;
                int pick = variants.Count > 1 ? SafeRandomIndex(rng, variants.Count) : 0;
                chosenVariantPerGroup[g] = variants[pick];
            }

            // Fisher-Yates shuffle over distinct nextbot groups so normal rounds avoid duplicates.
            int[] groupOrder = new int[groups.Count];
            for (int i = 0; i < groupOrder.Length; i++)
            {
                groupOrder[i] = i;
            }

            for (int i = groupOrder.Length - 1; i > 0; i--)
            {
                int swapIdx = SafeRandomIndex(rng, i + 1);
                int tmp = groupOrder[i];
                groupOrder[i] = groupOrder[swapIdx];
                groupOrder[swapIdx] = tmp;
            }

            for (int i = 0; i < desiredCount; i++)
            {
                int groupIdx = groupOrder[i % groupOrder.Length];
                int texIdx = chosenVariantPerGroup[groupIdx];
                result.Add((byte)(texIdx & 0xFF));
            }

            return result;
        }

        private static int SafeRandomIndex(Func<int, int> rng, int exclusiveMax)
        {
            if (exclusiveMax <= 1)
            {
                return 0;
            }

            int raw = rng(exclusiveMax);
            return ((raw % exclusiveMax) + exclusiveMax) % exclusiveMax;
        }

        /// <summary>
        /// Resolves the audio clip index for a given chaser texture:
        /// 1. Exact stem match (case-insensitive, e.g. "01_whistle" -> "01_whistle").
        /// 2. Base stem match for multi-variant textures (e.g. "06_amogus__02" -> "06_amogus").
        /// 3. Unclaimed audio clip if the texture has no matching audio yet.
        /// 4. Deterministic fallback by variantIndex modulo clip count.
        /// Returns -1 when no clips exist.
        /// </summary>
        public static int ResolveClipIndex(
            string textureName,
            IReadOnlyList<string> clipNames,
            IReadOnlyList<string> allTextureNames,
            int variantIndex)
        {
            if (clipNames == null || clipNames.Count == 0)
            {
                return -1;
            }

            string exactStem = NormalizeStem(textureName);
            if (!string.IsNullOrEmpty(exactStem))
            {
                for (int i = 0; i < clipNames.Count; i++)
                {
                    if (string.Equals(NormalizeStem(clipNames[i]), exactStem, StringComparison.OrdinalIgnoreCase))
                    {
                        return i;
                    }
                }
            }

            string baseStem = GetBaseStem(textureName);
            if (!string.IsNullOrEmpty(baseStem) && !string.Equals(baseStem, exactStem, StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < clipNames.Count; i++)
                {
                    if (string.Equals(NormalizeStem(clipNames[i]), baseStem, StringComparison.OrdinalIgnoreCase))
                    {
                        return i;
                    }
                }
            }

            // Collect clips not already claimed by another image's exact or base stem.
            if (allTextureNames != null && allTextureNames.Count > 0)
            {
                var claimedStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < allTextureNames.Count; i++)
                {
                    string stem = NormalizeStem(allTextureNames[i]);
                    if (!string.IsNullOrEmpty(stem))
                    {
                        claimedStems.Add(stem);
                    }

                    string grouped = GetBaseStem(allTextureNames[i]);
                    if (!string.IsNullOrEmpty(grouped))
                    {
                        claimedStems.Add(grouped);
                    }
                }

                var unclaimedIndices = new List<int>(clipNames.Count);
                for (int i = 0; i < clipNames.Count; i++)
                {
                    string clipStem = NormalizeStem(clipNames[i]);
                    if (string.IsNullOrEmpty(clipStem) || !claimedStems.Contains(clipStem))
                    {
                        unclaimedIndices.Add(i);
                    }
                }

                if (unclaimedIndices.Count > 0)
                {
                    int unclaimedSlot = ((variantIndex % unclaimedIndices.Count) + unclaimedIndices.Count) % unclaimedIndices.Count;
                    return unclaimedIndices[unclaimedSlot];
                }
            }

            return ((variantIndex % clipNames.Count) + clipNames.Count) % clipNames.Count;
        }

        public static bool ShouldUseNativeLoop(float clipLengthSeconds)
        {
            if (float.IsNaN(clipLengthSeconds) || float.IsInfinity(clipLengthSeconds) || clipLengthSeconds <= 0f)
            {
                return true;
            }

            return clipLengthSeconds >= NativeLoopMinDurationSeconds;
        }

        public static float GetShortClipRepeatGap(bool isChasing)
        {
            return isChasing ? ShortClipChaseGapSeconds : ShortClipWanderGapSeconds;
        }

        public static void ComputeBillboardScale(
            int textureWidth,
            int textureHeight,
            float baseSize,
            out float width,
            out float height)
        {
            float safeBase = (!float.IsNaN(baseSize) && !float.IsInfinity(baseSize) && baseSize > 0.1f)
                ? baseSize
                : 2.65f;

            if (textureWidth <= 0 || textureHeight <= 0)
            {
                width = safeBase;
                height = safeBase;
                return;
            }

            float aspect = (float)textureWidth / textureHeight;
            if (aspect < MinBillboardAspect)
            {
                aspect = MinBillboardAspect;
            }
            else if (aspect > MaxBillboardAspect)
            {
                aspect = MaxBillboardAspect;
            }

            float sqrtAspect = (float)Math.Sqrt(aspect);
            width = safeBase * sqrtAspect;
            height = safeBase / sqrtAspect;

            if (height > MaxBillboardHeight)
            {
                float scaleDown = MaxBillboardHeight / height;
                height = MaxBillboardHeight;
                width *= scaleDown;
            }
        }
    }
}

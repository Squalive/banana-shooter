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
        public const float MaxBillboardHeight = 5.1f;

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
        /// Resolves ALL matching audio clip indices for a given chaser texture:
        /// 1. All clips sharing the same base stem (handles 1-to-1 exact matches like "01_whistle" -> "01_whistle",
        ///    multi-variant images like "06_amogus__02" -> "06_amogus", and multi-variant audio like
        ///    "08_hunter" -> ["08_hunter__01", ..., "08_hunter__07"]).
        /// 2. Unclaimed audio clip if the texture has no matching audio yet (skipping clips claimed by any
        ///    other texture's exact or base stem, including other stems' __NN audio variants).
        /// 3. Deterministic single fallback by variantIndex modulo clip count.
        /// Returns an empty list when no clips exist.
        /// </summary>
        public static List<int> ResolveClipIndices(
            string textureName,
            IReadOnlyList<string> clipNames,
            IReadOnlyList<string> allTextureNames,
            int variantIndex)
        {
            var matched = new List<int>();
            if (clipNames == null || clipNames.Count == 0)
            {
                return matched;
            }

            string exactStem = NormalizeStem(textureName);
            string baseStem = GetBaseStem(textureName);

            // First check exact stem + all __NN audio variants sharing this texture's base stem.
            if (!string.IsNullOrEmpty(baseStem))
            {
                for (int i = 0; i < clipNames.Count; i++)
                {
                    string clipExact = NormalizeStem(clipNames[i]);
                    string clipBase = GetBaseStem(clipNames[i]);
                    if (string.Equals(clipExact, exactStem, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(clipExact, baseStem, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(clipBase, baseStem, StringComparison.OrdinalIgnoreCase))
                    {
                        matched.Add(i);
                    }
                }

                if (matched.Count > 0)
                {
                    return matched;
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
                    string clipExact = NormalizeStem(clipNames[i]);
                    string clipBase = GetBaseStem(clipNames[i]);
                    bool claimed = (!string.IsNullOrEmpty(clipExact) && claimedStems.Contains(clipExact))
                        || (!string.IsNullOrEmpty(clipBase) && claimedStems.Contains(clipBase));
                    if (!claimed)
                    {
                        unclaimedIndices.Add(i);
                    }
                }

                if (unclaimedIndices.Count > 0)
                {
                    int unclaimedSlot = ((variantIndex % unclaimedIndices.Count) + unclaimedIndices.Count) % unclaimedIndices.Count;
                    matched.Add(unclaimedIndices[unclaimedSlot]);
                    return matched;
                }
            }

            matched.Add(((variantIndex % clipNames.Count) + clipNames.Count) % clipNames.Count);
            return matched;
        }

        /// <summary>
        /// Resolves the primary audio clip index for a given chaser texture.
        /// Returns -1 when no clips exist.
        /// </summary>
        public static int ResolveClipIndex(
            string textureName,
            IReadOnlyList<string> clipNames,
            IReadOnlyList<string> allTextureNames,
            int variantIndex)
        {
            List<int> indices = ResolveClipIndices(textureName, clipNames, allTextureNames, variantIndex);
            return indices.Count > 0 ? indices[0] : -1;
        }

        /// <summary>
        /// Picks a random audio variant index from [0, variantCount), guaranteeing it never repeats
        /// lastPlayedIndex twice in a row whenever variantCount >= 2.
        /// </summary>
        public static int PickNextAudioVariantIndex(
            int variantCount,
            int lastPlayedIndex,
            Func<int, int> nextRandomInt)
        {
            if (variantCount <= 0)
            {
                return -1;
            }

            if (variantCount == 1)
            {
                return 0;
            }

            Func<int, int> rng = nextRandomInt ?? (max => 0);
            if (lastPlayedIndex < 0 || lastPlayedIndex >= variantCount)
            {
                return SafeRandomIndex(rng, variantCount);
            }

            int roll = SafeRandomIndex(rng, variantCount - 1);
            return roll >= lastPlayedIndex ? roll + 1 : roll;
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
                : 4.5f;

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

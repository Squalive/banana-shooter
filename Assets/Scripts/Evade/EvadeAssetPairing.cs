using System;
using System.Collections.Generic;
using System.IO;

namespace Evade
{
    /// <summary>
    /// Pure-C# asset pairing, billboard aspect-ratio sizing, and short-clip looping policy
    /// for Evade nextbots. Ensures every chaser image pairs 1-to-1 with its matching audio stem.
    /// </summary>
    public static class EvadeAssetPairing
    {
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
        /// Resolves the audio clip index for a given chaser texture:
        /// 1. Strict 1-to-1 filename stem match (case-insensitive).
        /// 2. If the texture has no exact-stem audio clip, picks from unclaimed audio clips first.
        /// 3. Falls back deterministically by variantIndex modulo clip count.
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

            string targetStem = NormalizeStem(textureName);
            if (!string.IsNullOrEmpty(targetStem))
            {
                for (int i = 0; i < clipNames.Count; i++)
                {
                    if (string.Equals(NormalizeStem(clipNames[i]), targetStem, StringComparison.OrdinalIgnoreCase))
                    {
                        return i;
                    }
                }
            }

            // Collect clips not already claimed by another image's exact stem.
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

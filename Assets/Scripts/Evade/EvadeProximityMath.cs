using System;

namespace Evade
{
    /// <summary>
    /// Pure C# proximity math for the red danger screen filter so intensity ramps smoothly
    /// as the nearest Evade chaser closes in.
    /// </summary>
    public static class EvadeProximityMath
    {
        public const float RedFilterMaxDistance = 26f;
        public const float RedFilterMinDistance = 2.5f;
        public const float MaxOverlayAlpha = 0.68f;
        public const float PulseAmplitude = 0.05f;
        public const float MaxTotalAlpha = 0.78f;

        public static float ComputeRedFilterIntensity(float nearestChaserDistance)
        {
            if (float.IsNaN(nearestChaserDistance) || float.IsPositiveInfinity(nearestChaserDistance))
            {
                return 0f;
            }

            if (nearestChaserDistance >= RedFilterMaxDistance)
            {
                return 0f;
            }

            if (nearestChaserDistance <= RedFilterMinDistance)
            {
                return 1f;
            }

            float t = (RedFilterMaxDistance - nearestChaserDistance) / (RedFilterMaxDistance - RedFilterMinDistance);
            if (t < 0f)
            {
                t = 0f;
            }
            else if (t > 1f)
            {
                t = 1f;
            }

            // Smooth ease-in curve: subtle warning at mid-range, intense crimson up close.
            return t * t;
        }

        public static float ComputeRedOverlayAlpha(float nearestChaserDistance, float timeSeconds)
        {
            float intensity = ComputeRedFilterIntensity(nearestChaserDistance);
            if (intensity <= 0.0001f)
            {
                return 0f;
            }

            float alpha = intensity * MaxOverlayAlpha;
            if (intensity > 0.35f)
            {
                float pulse = (float)Math.Sin(timeSeconds * (6f + intensity * 8f)) * PulseAmplitude * intensity;
                alpha += pulse;
            }

            if (alpha < 0f)
            {
                return 0f;
            }

            if (alpha > MaxTotalAlpha)
            {
                return MaxTotalAlpha;
            }

            return alpha;
        }
    }
}

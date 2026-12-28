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

        public const float DefaultChaserAudioMinDistance = 14f;
        public const float DefaultChaserAudioMaxDistance = 75f;

        public readonly struct AudioRolloffPoint
        {
            public readonly float DistanceMeters;
            public readonly float Volume;

            public AudioRolloffPoint(float distanceMeters, float volume)
            {
                DistanceMeters = distanceMeters;
                Volume = volume;
            }
        }

        /// <summary>
        /// Builds world-space distance/volume control points for Unity's AudioSource CustomRolloff curve.
        /// Unity's SetCustomCurve expects X values in world meters [0, maxDistance] (NOT normalized [0, 1]).
        /// Keeps full 1.0 volume out to minDistance (14m) and carries loud across the arena to maxDistance (75m).
        /// </summary>
        public static AudioRolloffPoint[] BuildChaserAudioRolloffPoints(float minDistance, float maxDistance)
        {
            float safeMin = (!float.IsNaN(minDistance) && !float.IsInfinity(minDistance) && minDistance > 0.5f)
                ? minDistance
                : DefaultChaserAudioMinDistance;
            float safeMax = (!float.IsNaN(maxDistance) && !float.IsInfinity(maxDistance) && maxDistance > safeMin + 1f)
                ? maxDistance
                : Math.Max(DefaultChaserAudioMaxDistance, safeMin + 20f);

            float span = safeMax - safeMin;
            return new[]
            {
                new AudioRolloffPoint(0f, 1.0f),
                new AudioRolloffPoint(safeMin, 1.0f),
                new AudioRolloffPoint(safeMin + span * 0.164f, 0.75f),
                new AudioRolloffPoint(safeMin + span * 0.426f, 0.40f),
                new AudioRolloffPoint(safeMin + span * 0.721f, 0.15f),
                new AudioRolloffPoint(safeMax, 0.0f),
            };
        }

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

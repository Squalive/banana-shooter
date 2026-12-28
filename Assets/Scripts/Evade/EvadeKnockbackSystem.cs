using System;
using System.Collections.Generic;

namespace Evade
{
    public readonly struct EvadeShoveTarget
    {
        public readonly ushort ChaserId;
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public EvadeShoveTarget(ushort chaserId, float x, float y, float z)
        {
            ChaserId = chaserId;
            X = x;
            Y = y;
            Z = z;
        }
    }

    public readonly struct EvadeShoveHit
    {
        public readonly ushort ChaserId;
        public readonly float DirX;
        public readonly float DirZ;

        public EvadeShoveHit(ushort chaserId, float dirX, float dirZ)
        {
            ChaserId = chaserId;
            DirX = dirX;
            DirZ = dirZ;
        }
    }

    /// <summary>
    /// Pure C# knockback shove evaluator for the Banana Shooter twist:
    /// lets standing players shove nearby chasers away on a cooldown while guns are off.
    /// </summary>
    public sealed class EvadeKnockbackSystem
    {
        public const float ShoveCooldownSeconds = 4.5f;
        public const float ShoveRange = 6.5f;
        public const float ShoveMinAimDot = 0.25f;
        public const float ShoveImpulseSpeed = 20f;
        public const float ShoveStaggerSeconds = 1.35f;
        public const float CloseOmnidirectionalRange = 2.0f;
        public const float MaxShoveVerticalDelta = 3.0f;

        private readonly Dictionary<ushort, double> _lastShoveTimeByPlayer = new Dictionary<ushort, double>();

        public void Reset()
        {
            _lastShoveTimeByPlayer.Clear();
        }

        public void RemovePlayer(ushort playerId)
        {
            _lastShoveTimeByPlayer.Remove(playerId);
        }

        public float GetCooldownRemaining(ushort playerId, double nowSeconds)
        {
            if (!_lastShoveTimeByPlayer.TryGetValue(playerId, out double lastTime))
            {
                return 0f;
            }

            double elapsed = nowSeconds - lastTime;
            if (elapsed >= ShoveCooldownSeconds)
            {
                return 0f;
            }

            return (float)(ShoveCooldownSeconds - elapsed);
        }

        public bool TryConsumeCooldown(ushort playerId, double nowSeconds, out float remainingCooldown)
        {
            remainingCooldown = GetCooldownRemaining(playerId, nowSeconds);
            if (remainingCooldown > 0.0001f)
            {
                return false;
            }

            _lastShoveTimeByPlayer[playerId] = nowSeconds;
            remainingCooldown = ShoveCooldownSeconds;
            return true;
        }

        public static List<EvadeShoveHit> EvaluateShoveHits(
            float originX,
            float originY,
            float originZ,
            float aimForwardX,
            float aimForwardZ,
            IReadOnlyList<EvadeShoveTarget> chasers)
        {
            List<EvadeShoveHit> hits = new List<EvadeShoveHit>();
            if (chasers == null || chasers.Count == 0)
            {
                return hits;
            }

            if (!IsFinite(originX) || !IsFinite(originY) || !IsFinite(originZ))
            {
                return hits;
            }

            float safeAimX = IsFinite(aimForwardX) ? aimForwardX : 0f;
            float safeAimZ = IsFinite(aimForwardZ) ? aimForwardZ : 1f;
            float aimLen = (float)Math.Sqrt(safeAimX * safeAimX + safeAimZ * safeAimZ);
            float normAimX = IsFinite(aimLen) && aimLen > 0.0001f ? safeAimX / aimLen : 0f;
            float normAimZ = IsFinite(aimLen) && aimLen > 0.0001f ? safeAimZ / aimLen : 1f;

            for (int i = 0; i < chasers.Count; i++)
            {
                EvadeShoveTarget target = chasers[i];
                if (!IsFinite(target.X) || !IsFinite(target.Y) || !IsFinite(target.Z))
                {
                    continue;
                }

                float dx = target.X - originX;
                float dy = target.Y - originY;
                float dz = target.Z - originZ;

                if (Math.Abs(dy) > MaxShoveVerticalDelta)
                {
                    continue;
                }

                float horizDist = (float)Math.Sqrt(dx * dx + dz * dz);
                if (horizDist > ShoveRange)
                {
                    continue;
                }

                float dirX;
                float dirZ;
                if (horizDist < 0.001f)
                {
                    dirX = normAimX;
                    dirZ = normAimZ;
                }
                else
                {
                    dirX = dx / horizDist;
                    dirZ = dz / horizDist;
                }

                float dot = dirX * normAimX + dirZ * normAimZ;
                if (horizDist > CloseOmnidirectionalRange && dot < ShoveMinAimDot)
                {
                    continue;
                }

                // Blend radial away direction with player's forward shove direction so shoves feel crisp.
                float pushX = dirX * 0.7f + normAimX * 0.3f;
                float pushZ = dirZ * 0.7f + normAimZ * 0.3f;
                float pushLen = (float)Math.Sqrt(pushX * pushX + pushZ * pushZ);
                if (pushLen > 0.0001f)
                {
                    pushX /= pushLen;
                    pushZ /= pushLen;
                }
                else
                {
                    pushX = normAimX;
                    pushZ = normAimZ;
                }

                hits.Add(new EvadeShoveHit(target.ChaserId, pushX, pushZ));
            }

            return hits;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}

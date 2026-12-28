using System;
using System.Collections.Generic;

namespace Evade
{
    public enum EvadeChaserState : byte
    {
        Wander = 0,
        Chase = 1,
        Staggered = 2,
    }

    public readonly struct EvadeChaserCandidate
    {
        public readonly ushort PlayerId;
        public readonly float Distance;
        public readonly bool HasLineOfSight;
        public readonly bool CanBeTargeted;

        public EvadeChaserCandidate(ushort playerId, float distance, bool hasLineOfSight, bool canBeTargeted)
        {
            PlayerId = playerId;
            Distance = distance;
            HasLineOfSight = hasLineOfSight;
            CanBeTargeted = canBeTargeted;
        }
    }

    /// <summary>
    /// Pure C# state machine for Evade nextbot chasers: wanders until spotting a standing player,
    /// chases slightly slower than a player sprint (14.6 vs 16.0), and handles stagger recovery.
    /// </summary>
    public sealed class EvadeChaserBrain
    {
        public const int MinNormalChaserCount = 4;
        public const int MaxNormalChaserCount = 6;

        /// <summary>
        /// Banana Shooter player sprint top speed (Movement.maxSpeed) is 16.0.
        /// Base chase speed stays slightly below sprint so sprinting players must move cleanly or grapple to stay ahead.
        /// </summary>
        public const float PlayerSprintReferenceSpeed = 16f;
        public const float BaseChaseSpeed = 14.6f;
        public const float BaseWanderSpeed = 8.1f;

        public const float SightRange = 34f;
        public const float CloseSenseRange = 6f;
        public const float LoseTargetRange = 46f;
        public const float TargetMemorySeconds = 4f;
        public const float WanderRepathSeconds = 6f;
        public const float ContactDownRadius = 2.25f;
        public const float ContactDownMaxAboveY = 3.6f;
        public const float ContactDownMaxBelowY = 1.6f;

        public const float ClimbMinHeightDelta = 1.2f;
        public const float ClimbMaxHorizontalTriggerRange = 28f;
        public const float ClimbCloseHorizontalTriggerRange = 7.5f;
        public const float ClimbBaseVerticalSpeed = 10.5f;
        public const float ClimbInitialJumpBoost = 3.5f;
        public const float ClimbInitialBoostDuration = 0.25f;
        public const float ClimbMaxDurationSeconds = 3.2f;
        public const float ClimbMinDurationSeconds = 0.25f;
        public const float ClimbCooldownSeconds = 0.45f;
        public const float ClimbNavMeshReattachMaxVerticalDelta = 1.5f;

        public static bool IsWithinContactBounds(
            float chaserX,
            float chaserY,
            float chaserZ,
            float playerX,
            float playerY,
            float playerZ)
        {
            if (float.IsNaN(chaserX) || float.IsNaN(chaserY) || float.IsNaN(chaserZ)
                || float.IsNaN(playerX) || float.IsNaN(playerY) || float.IsNaN(playerZ))
            {
                return false;
            }

            float dx = playerX - chaserX;
            float dy = playerY - chaserY;
            float dz = playerZ - chaserZ;
            float horizontalSq = dx * dx + dz * dz;
            if (horizontalSq > ContactDownRadius * ContactDownRadius)
            {
                return false;
            }

            return dy >= -ContactDownMaxBelowY && dy <= ContactDownMaxAboveY;
        }

        /// <summary>
        /// Determines whether a chasing nextbot should begin jumping/climbing toward a higher target or over a ledge.
        /// </summary>
        public static bool ShouldStartClimbOrJump(
            bool isChasing,
            bool isAlreadyClimbing,
            float climbCooldownRemaining,
            float heightDeltaY,
            float horizontalDistance,
            bool navPathBlockedOrPartial,
            bool isStuckWhileChasing,
            bool obstacleAhead)
        {
            if (!isChasing || isAlreadyClimbing || climbCooldownRemaining > 0f)
            {
                return false;
            }

            if (float.IsNaN(heightDeltaY) || float.IsInfinity(heightDeltaY)
                || float.IsNaN(horizontalDistance) || float.IsInfinity(horizontalDistance)
                || horizontalDistance < 0f)
            {
                return false;
            }

            // Target is significantly higher (crate, ledge, grapple spot, roof).
            if (heightDeltaY > ClimbMinHeightDelta && horizontalDistance <= ClimbMaxHorizontalTriggerRange)
            {
                if (navPathBlockedOrPartial
                    || isStuckWhileChasing
                    || obstacleAhead
                    || horizontalDistance <= ClimbCloseHorizontalTriggerRange)
                {
                    return true;
                }
            }

            // Low crate / barrier directly blocking a chase at similar elevation.
            if (obstacleAhead
                && heightDeltaY > -1.0f
                && horizontalDistance <= ClimbMaxHorizontalTriggerRange
                && (navPathBlockedOrPartial || isStuckWhileChasing))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Computes a smooth per-tick jump/climb displacement (dx, dy, dz) in world meters.
        /// Climbs vertically when pressing against a wall/crate, then surges over the top lip toward the target.
        /// </summary>
        public static void ComputeClimbDisplacement(
            float chaserX,
            float chaserY,
            float chaserZ,
            float targetX,
            float targetY,
            float targetZ,
            float chaseMoveSpeed,
            float speedMultiplier,
            bool obstacleAhead,
            float elapsedClimbSeconds,
            float deltaTime,
            out float moveX,
            out float moveY,
            out float moveZ)
        {
            moveX = 0f;
            moveY = 0f;
            moveZ = 0f;
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f)
            {
                return;
            }

            float safeMult = (!float.IsNaN(speedMultiplier) && !float.IsInfinity(speedMultiplier) && speedMultiplier > 0.25f)
                ? speedMultiplier
                : 1f;
            float safeChaseSpeed = (!float.IsNaN(chaseMoveSpeed) && !float.IsInfinity(chaseMoveSpeed) && chaseMoveSpeed > 0f)
                ? chaseMoveSpeed
                : BaseChaseSpeed * safeMult;

            float dx = targetX - chaserX;
            float dz = targetZ - chaserZ;
            float horizDist = (float)Math.Sqrt(dx * dx + dz * dz);
            float dirX = horizDist > 0.001f ? dx / horizDist : 0f;
            float dirZ = horizDist > 0.001f ? dz / horizDist : 0f;

            // Horizontal speed: moderate push into walls while climbing, full surge once clearing the ledge.
            float horizScale = obstacleAhead ? 0.38f : 0.92f;
            float horizStep = Math.Min(horizDist, safeChaseSpeed * horizScale * deltaTime);
            moveX = dirX * horizStep;
            moveZ = dirZ * horizStep;

            float desiredY = targetY + 0.35f;
            float dyToDesired = desiredY - chaserY;
            float climbRate = ClimbBaseVerticalSpeed * safeMult;
            if (climbRate < 8f)
            {
                climbRate = 8f;
            }
            else if (climbRate > 18f)
            {
                climbRate = 18f;
            }

            float jumpBoost = elapsedClimbSeconds < ClimbInitialBoostDuration ? ClimbInitialJumpBoost : 0f;

            if (obstacleAhead)
            {
                // Actively scaling a crate/wall/ledge face.
                moveY = (climbRate + jumpBoost) * deltaTime;
            }
            else if (dyToDesired > 0.1f)
            {
                float maxRise = (climbRate + jumpBoost) * deltaTime;
                moveY = Math.Min(dyToDesired, maxRise);
            }
            else if (dyToDesired < -0.25f)
            {
                // Gently descend onto the platform or down toward target height.
                float maxDrop = 14f * deltaTime;
                moveY = -Math.Min(-dyToDesired, maxDrop);
            }
        }

        /// <summary>
        /// Determines whether an active climb/jump should end and transition back to ground / NavMesh movement.
        /// </summary>
        public static bool ShouldFinishClimb(
            float elapsedClimbSeconds,
            float chaserY,
            float targetY,
            bool obstacleAhead,
            bool ceilingBlocked,
            bool hasWalkableSurfaceBelow)
        {
            if (ceilingBlocked || elapsedClimbSeconds >= ClimbMaxDurationSeconds)
            {
                return true;
            }

            if (elapsedClimbSeconds < ClimbMinDurationSeconds)
            {
                return false;
            }

            bool reachedTargetHeight = chaserY >= targetY - 0.55f;
            return reachedTargetHeight && !obstacleAhead && hasWalkableSurfaceBelow;
        }

        public EvadeChaserState State { get; private set; } = EvadeChaserState.Wander;
        public bool HasTarget { get; private set; }
        public ushort TargetPlayerId { get; private set; }
        public float TimeSinceTargetSeen { get; private set; }
        public float WanderTimer { get; private set; }
        public float StaggerRemaining { get; private set; }

        public static int ChooseNormalChaserCount(int playerCount, int randomRoll)
        {
            int span = MaxNormalChaserCount - MinNormalChaserCount + 1;
            int roll = ((randomRoll % span) + span) % span;
            int baseCount = MinNormalChaserCount + roll;
            if (playerCount >= 6 && baseCount < 5)
            {
                baseCount = 5;
            }

            if (baseCount < MinNormalChaserCount)
            {
                return MinNormalChaserCount;
            }

            if (baseCount > MaxNormalChaserCount)
            {
                return MaxNormalChaserCount;
            }

            return baseCount;
        }

        public static bool CanSpot(in EvadeChaserCandidate candidate)
        {
            if (!candidate.CanBeTargeted || float.IsNaN(candidate.Distance) || float.IsInfinity(candidate.Distance) || candidate.Distance < 0f)
            {
                return false;
            }

            if (candidate.Distance <= CloseSenseRange)
            {
                return true;
            }

            return candidate.Distance <= SightRange && candidate.HasLineOfSight;
        }

        public void ResetToWander()
        {
            State = EvadeChaserState.Wander;
            HasTarget = false;
            TargetPlayerId = 0;
            TimeSinceTargetSeen = 0f;
            WanderTimer = 0f;
            StaggerRemaining = 0f;
        }

        public void TriggerStagger(float durationSeconds)
        {
            if (float.IsNaN(durationSeconds) || float.IsInfinity(durationSeconds) || durationSeconds <= 0f)
            {
                return;
            }

            if (durationSeconds > StaggerRemaining)
            {
                StaggerRemaining = durationSeconds;
            }

            State = EvadeChaserState.Staggered;
        }

        public float GetMoveSpeed(float speedMultiplier)
        {
            float clampedMultiplier = !float.IsNaN(speedMultiplier) && !float.IsInfinity(speedMultiplier) && speedMultiplier > 0.1f
                ? speedMultiplier
                : 0.1f;
            switch (State)
            {
                case EvadeChaserState.Chase:
                    return BaseChaseSpeed * clampedMultiplier;
                case EvadeChaserState.Wander:
                    return BaseWanderSpeed * clampedMultiplier;
                default:
                    return 0f;
            }
        }

        public void Update(
            float deltaTime,
            IReadOnlyList<EvadeChaserCandidate> candidates,
            bool reachedWanderGoal,
            out bool requestNewWanderPoint)
        {
            requestNewWanderPoint = false;
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            if (StaggerRemaining > 0f)
            {
                StaggerRemaining -= deltaTime;
                if (StaggerRemaining > 0f)
                {
                    State = EvadeChaserState.Staggered;
                    return;
                }

                StaggerRemaining = 0f;
                State = HasTarget ? EvadeChaserState.Chase : EvadeChaserState.Wander;
            }

            // Look for nearest currently spotted standing player.
            bool foundSpotted = false;
            ushort nearestSpottedId = 0;
            float nearestSpottedDist = float.MaxValue;

            bool currentTargetExists = false;
            EvadeChaserCandidate currentTargetCandidate = default;

            if (candidates != null)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    EvadeChaserCandidate candidate = candidates[i];
                    if (HasTarget && candidate.PlayerId == TargetPlayerId)
                    {
                        currentTargetExists = true;
                        currentTargetCandidate = candidate;
                    }

                    if (CanSpot(candidate) && candidate.Distance < nearestSpottedDist)
                    {
                        foundSpotted = true;
                        nearestSpottedDist = candidate.Distance;
                        nearestSpottedId = candidate.PlayerId;
                    }
                }
            }

            // If we currently have a target, verify it is still valid and within memory / range.
            if (HasTarget)
            {
                bool targetValid = currentTargetExists && currentTargetCandidate.CanBeTargeted;
                if (targetValid)
                {
                    bool spottedNow = CanSpot(currentTargetCandidate);
                    if (spottedNow)
                    {
                        TimeSinceTargetSeen = 0f;
                    }
                    else
                    {
                        TimeSinceTargetSeen += deltaTime;
                    }

                    // Switch to a noticeably closer newly spotted player if one steps right in front of us.
                    if (foundSpotted
                        && nearestSpottedId != TargetPlayerId
                        && nearestSpottedDist + 3.5f < currentTargetCandidate.Distance)
                    {
                        TargetPlayerId = nearestSpottedId;
                        TimeSinceTargetSeen = 0f;
                        State = EvadeChaserState.Chase;
                        return;
                    }

                    if (currentTargetCandidate.Distance <= LoseTargetRange
                        && TimeSinceTargetSeen < TargetMemorySeconds)
                    {
                        State = EvadeChaserState.Chase;
                        return;
                    }
                }

                // Target became invalid, escaped range, or memory expired.
                HasTarget = false;
                TargetPlayerId = 0;
                TimeSinceTargetSeen = 0f;
            }

            if (foundSpotted)
            {
                HasTarget = true;
                TargetPlayerId = nearestSpottedId;
                TimeSinceTargetSeen = 0f;
                State = EvadeChaserState.Chase;
                return;
            }

            bool wasChasing = State == EvadeChaserState.Chase;
            State = EvadeChaserState.Wander;
            WanderTimer += deltaTime;
            if (wasChasing || reachedWanderGoal || WanderTimer >= WanderRepathSeconds)
            {
                WanderTimer = 0f;
                requestNewWanderPoint = true;
            }
        }
    }
}

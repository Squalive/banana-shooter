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
    /// Pure C# state machine for Evade nextbot chasers: hunts standing players at 15.8 m/s
    /// (just below plain 16.0 sprint) while 4-6 bots with ledge drops and airborne tracking
    /// punish mistakes, corner players, and reward bhop/slide/grapple/shove mastery.
    /// </summary>
    public sealed class EvadeChaserBrain
    {
        public const int MinNormalChaserCount = 4;
        public const int MaxNormalChaserCount = 6;

        /// <summary>
        /// Banana Shooter plain sprint top speed (Movement.maxSpeed) is 16.0.
        /// Base chase speed sits just below plain sprint (15.8) so skilled running, bhopping,
        /// and grappling can survive while multi-bot pursuit and ledge drops punish mistakes.
        /// </summary>
        public const float PlayerSprintReferenceSpeed = 16f;
        public const float BaseChaseSpeed = 15.8f;
        public const float BaseWanderSpeed = 9.5f;

        public const float SightRange = 55f;
        public const float CloseSenseRange = 12f;
        public const float LoseTargetRange = 75f;
        public const float TargetMemorySeconds = 7f;
        public const float WanderRepathSeconds = 6f;
        public const float ContactDownRadius = 2.25f;
        public const float ContactDownMaxAboveY = 3.6f;
        public const float ContactDownMaxBelowY = 1.6f;

        public const float ClimbMinHeightDelta = 1.2f;
        public const float MaxClimbHeight = 3.5f;
        public const float ClimbMaxHorizontalTriggerRange = 28f;
        public const float ClimbCloseHorizontalTriggerRange = 7.5f;
        public const float ClimbBaseVerticalSpeed = 13.5f;
        public const float ClimbInitialJumpBoost = 4.5f;
        public const float ClimbInitialBoostDuration = 0.25f;
        public const float ClimbMaxDurationSeconds = 3.2f;
        public const float ClimbMinDurationSeconds = 0.25f;
        public const float ClimbCooldownSeconds = 0.45f;
        public const float ClimbAbortCooldownSeconds = 1.25f;
        public const float ClimbNavMeshReattachMaxVerticalDelta = 1.5f;

        public const float DropMinHeightDelta = -1.0f;
        public const float DropMaxHorizontalTriggerRange = 36f;
        public const float DropDetourRatioThreshold = 1.4f;
        public const float DropDetourExtraMetersThreshold = 6.0f;
        public const float DropGravity = 28.0f;
        public const float DropTerminalVelocityY = -34.0f;
        public const float DropInitialJumpVelocityY = 2.8f;
        public const float DropMaxDurationSeconds = 3.5f;
        public const float DropMinDurationSeconds = 0.20f;
        public const float DropCooldownSeconds = 0.45f;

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
        /// Resolves the best NavMesh or direct-steering chase destination for a target that may be airborne.
        /// Never stalls when the player jumps, bhops, or grapples in midair.
        /// </summary>
        public static void ResolveChaseDestination(
            float chaserY,
            float targetX,
            float targetY,
            float targetZ,
            bool hasGroundHitBelowTarget,
            float groundHitY,
            bool hasNavSample,
            float navSampleX,
            float navSampleY,
            float navSampleZ,
            out float destX,
            out float destY,
            out float destZ,
            out bool useDirectFallback)
        {
            if (hasNavSample
                && !float.IsNaN(navSampleX) && !float.IsNaN(navSampleY) && !float.IsNaN(navSampleZ))
            {
                destX = navSampleX;
                destY = navSampleY;
                destZ = navSampleZ;
                useDirectFallback = false;
                return;
            }

            destX = float.IsNaN(targetX) ? 0f : targetX;
            destZ = float.IsNaN(targetZ) ? 0f : targetZ;
            if (hasGroundHitBelowTarget && !float.IsNaN(groundHitY) && !float.IsInfinity(groundHitY))
            {
                destY = groundHitY;
            }
            else if (!float.IsNaN(chaserY) && !float.IsInfinity(chaserY))
            {
                destY = chaserY;
            }
            else
            {
                destY = float.IsNaN(targetY) ? 0f : targetY;
            }

            useDirectFallback = true;
        }

        /// <summary>
        /// Determines whether a chasing nextbot should begin jumping/climbing toward a higher target or over a ledge.
        /// Avoids climbing empty air when a distant target simply jumped or grappled midair.
        /// </summary>
        public static bool ShouldStartClimbOrJump(
            bool isChasing,
            bool isAlreadyClimbing,
            float climbCooldownRemaining,
            float heightDeltaY,
            float horizontalDistance,
            bool navPathBlockedOrPartial,
            bool isStuckWhileChasing,
            bool obstacleAhead,
            bool targetIsAirborne = false)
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

            // Cap climb height so bots hop crates, counters, and low walls (<= 3.5m)
            // instead of scaling full-sized buildings or skipping straight up to a second floor.
            if (heightDeltaY > MaxClimbHeight)
            {
                return false;
            }

            // Target is moderately higher (crate, counter, low ledge, railing, or leaping up to tag a close airborne player).
            if (heightDeltaY > ClimbMinHeightDelta && horizontalDistance <= ClimbMaxHorizontalTriggerRange)
            {
                if (targetIsAirborne)
                {
                    // Don't float up into empty air from afar; only climb walls in front of us or leap up when close underneath!
                    if (obstacleAhead || horizontalDistance <= ClimbCloseHorizontalTriggerRange)
                    {
                        return true;
                    }
                }
                else if (navPathBlockedOrPartial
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
            if (climbRate < 9f)
            {
                climbRate = 9f;
            }
            else if (climbRate > 24f)
            {
                climbRate = 24f;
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
        /// Aborts immediately if the chaser has already risen MaxClimbHeight (3.5m) above its climb start Y.
        /// </summary>
        public static bool ShouldFinishClimb(
            float elapsedClimbSeconds,
            float chaserY,
            float targetY,
            bool obstacleAhead,
            bool ceilingBlocked,
            bool hasWalkableSurfaceBelow,
            float climbStartY = float.NaN)
        {
            if (ceilingBlocked || elapsedClimbSeconds >= ClimbMaxDurationSeconds)
            {
                return true;
            }

            if (!float.IsNaN(climbStartY) && !float.IsInfinity(climbStartY)
                && (chaserY - climbStartY) >= MaxClimbHeight)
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

        /// <summary>
        /// Determines whether a chasing nextbot should leap straight off a ledge toward a lower player
        /// instead of detouring all the way around stairs/ramps via NavMesh.
        /// </summary>
        public static bool ShouldStartLedgeDrop(
            bool isChasing,
            bool isAlreadyInVerticalAction,
            float verticalCooldownRemaining,
            float heightDeltaY,
            float horizontalDistance,
            bool navPathBlockedOrPartial,
            float navPathLength,
            bool wallBlockingLedgeEdge)
        {
            if (!isChasing || isAlreadyInVerticalAction || verticalCooldownRemaining > 0f || wallBlockingLedgeEdge)
            {
                return false;
            }

            if (float.IsNaN(heightDeltaY) || float.IsInfinity(heightDeltaY)
                || float.IsNaN(horizontalDistance) || float.IsInfinity(horizontalDistance)
                || horizontalDistance < 0.5f || horizontalDistance > DropMaxHorizontalTriggerRange)
            {
                return false;
            }

            if (heightDeltaY >= DropMinHeightDelta)
            {
                return false;
            }

            if (navPathBlockedOrPartial)
            {
                return true;
            }

            if (!float.IsNaN(navPathLength) && !float.IsInfinity(navPathLength) && navPathLength > 0f)
            {
                if (navPathLength > horizontalDistance * DropDetourRatioThreshold
                    || navPathLength > horizontalDistance + DropDetourExtraMetersThreshold)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Integrates one tick of a direct ledge drop / leap arc with gravity toward a lower target.
        /// </summary>
        public static void ComputeLedgeDropStep(
            float chaserX,
            float chaserY,
            float chaserZ,
            float targetX,
            float targetY,
            float targetZ,
            float chaseMoveSpeed,
            ref float verticalVelocityY,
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

            float safeChaseSpeed = (!float.IsNaN(chaseMoveSpeed) && !float.IsInfinity(chaseMoveSpeed) && chaseMoveSpeed > 0f)
                ? chaseMoveSpeed
                : BaseChaseSpeed;

            float dx = targetX - chaserX;
            float dz = targetZ - chaserZ;
            float horizDist = (float)Math.Sqrt(dx * dx + dz * dz);
            if (horizDist > 0.001f)
            {
                float horizStep = Math.Min(horizDist, safeChaseSpeed * deltaTime);
                moveX = (dx / horizDist) * horizStep;
                moveZ = (dz / horizDist) * horizStep;
            }

            if (float.IsNaN(verticalVelocityY) || float.IsInfinity(verticalVelocityY))
            {
                verticalVelocityY = 0f;
            }

            verticalVelocityY -= DropGravity * deltaTime;
            if (verticalVelocityY < DropTerminalVelocityY)
            {
                verticalVelocityY = DropTerminalVelocityY;
            }

            moveY = verticalVelocityY * deltaTime;
        }

        /// <summary>
        /// Determines when an active ledge drop / leap has landed or timed out and should re-snap to NavMesh.
        /// </summary>
        public static bool ShouldFinishLedgeDrop(
            float elapsedDropSeconds,
            float verticalVelocityY,
            bool hitGroundBelow)
        {
            if (elapsedDropSeconds >= DropMaxDurationSeconds)
            {
                return true;
            }

            if (elapsedDropSeconds < DropMinDurationSeconds)
            {
                return false;
            }

            return verticalVelocityY <= 0f && hitGroundBelow;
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

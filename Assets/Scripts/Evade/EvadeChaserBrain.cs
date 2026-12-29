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
        public const int MinLargeMapChaserCount = 12;
        public const int MaxLargeMapChaserCount = 16;

        /// <summary>
        /// Banana Shooter plain sprint top speed (Movement.maxSpeed) is 16.0.
        /// Base chase speed sits just below plain sprint (15.8) so skilled running, bhopping,
        /// and grappling can survive while multi-bot pursuit and ledge drops punish mistakes.
        /// </summary>
        public const float PlayerSprintReferenceSpeed = 16f;
        public const float BaseChaseSpeed = 15.8f;
        public const float BaseWanderSpeed = 9.5f;

        public const float SightRange = 40f;
        public const float CloseSenseRange = 12f;
        public const float LoseTargetRange = 55f;
        public const float TargetMemorySeconds = 5f;
        public const float WanderRepathSeconds = 6f;

        /// <summary>
        /// Small player-sized catch pill in the center of the 4.5 m billboard:
        /// player capsule radius (0.50 m) + chaser core radius (0.55 m) = 1.05 m horizontal radius.
        /// Vertical window [-1.2, +2.6] is measured from the chaser's floor pivot to the player's
        /// capsule center (standing on the same floor puts player center at +1.50 m, crouching at
        /// +1.05 m, while jumping cleanly over the chaser rises above +2.6 m).
        /// </summary>
        public const float ContactDownRadius = 1.05f;
        public const float RemoteContactDownRadius = 0.85f;
        public const float ContactDownMaxAboveY = 2.6f;
        public const float ContactDownMaxBelowY = 1.2f;

        public const float ClimbMinHeightDelta = 1.2f;
        public const float ClimbMaxHorizontalTriggerRange = LoseTargetRange;
        public const float ClimbCloseHorizontalTriggerRange = 7.5f;
        public const float ClimbSpeedRatio = 0.75f;
        public const float ClimbMaxDurationSeconds = 20.0f;
        public const float ClimbMinDurationSeconds = 0.25f;
        public const float ClimbCooldownSeconds = 0.45f;
        public const float ClimbAbortCooldownSeconds = 1.25f;
        public const float ClimbNavMeshReattachMaxVerticalDelta = 1.5f;
        public const float CeilingHeadClearance = 2.6f;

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

        public const float DefaultStandingPlayerCenterOffset = 1.50f;
        public const float DropAboveTargetFloorEpsilon = 0.25f;
        public const float DropStallWindowSeconds = 1.0f;
        public const float DropStallMinTargetProgressMeters = 1.0f;
        public const float PostDropSurfaceCooldownSeconds = 4.5f;
        public const float PostDropSurfaceRadius = 4.0f;
        public const float PostDropSurfaceReclimbMarginY = 0.5f;

        /// <summary>
        /// Resolves the floor Y under the player's feet from a downward ground hit, falling back
        /// to capsule center minus standing center offset when the player is over a void/missing collider.
        /// </summary>
        public static float ResolveTargetFloorY(float targetCenterY, bool hasGroundHitBelowTarget, float groundHitY)
        {
            float safeCenterY = (!float.IsNaN(targetCenterY) && !float.IsInfinity(targetCenterY)) ? targetCenterY : 0f;
            if (hasGroundHitBelowTarget
                && !float.IsNaN(groundHitY)
                && !float.IsInfinity(groundHitY)
                && groundHitY <= safeCenterY + 0.25f)
            {
                return groundHitY;
            }

            return safeCenterY - DefaultStandingPlayerCenterOffset;
        }

        public static float GetEffectiveContactRadius(bool isRemoteClient)
        {
            return isRemoteClient ? RemoteContactDownRadius : ContactDownRadius;
        }

        public static bool IsWithinContactBounds(
            float chaserX,
            float chaserY,
            float chaserZ,
            float playerX,
            float playerY,
            float playerZ)
        {
            return IsWithinContactBounds(
                chaserX, chaserY, chaserZ,
                playerX, playerY, playerZ,
                ContactDownRadius);
        }

        public static bool IsWithinContactBounds(
            float chaserX,
            float chaserY,
            float chaserZ,
            float playerX,
            float playerY,
            float playerZ,
            float contactRadius)
        {
            if (float.IsNaN(chaserX) || float.IsNaN(chaserY) || float.IsNaN(chaserZ)
                || float.IsNaN(playerX) || float.IsNaN(playerY) || float.IsNaN(playerZ)
                || float.IsNaN(contactRadius) || float.IsInfinity(contactRadius) || contactRadius <= 0f)
            {
                return false;
            }

            float dx = playerX - chaserX;
            float dy = playerY - chaserY;
            float dz = playerZ - chaserZ;
            float horizontalSq = dx * dx + dz * dz;
            if (horizontalSq > contactRadius * contactRadius)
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
        /// Determines whether a chasing nextbot should begin climbing toward a higher target or over a ledge.
        /// Nextbots can scale any wall or height to reach a target, while avoiding floating up into empty
        /// air when a distant target simply jumped or grappled midair, and refusing ceiling/roof targets.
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
            bool targetIsAirborne = false,
            bool ceilingBlocked = false,
            bool postDropSameSurfaceBlocked = false)
        {
            if (!isChasing || isAlreadyClimbing || climbCooldownRemaining > 0f || ceilingBlocked || postDropSameSurfaceBlocked)
            {
                return false;
            }

            if (float.IsNaN(heightDeltaY) || float.IsInfinity(heightDeltaY)
                || float.IsNaN(horizontalDistance) || float.IsInfinity(horizontalDistance)
                || horizontalDistance < 0f)
            {
                return false;
            }

            // Target is higher (any height: crates, balconies, upper floors, towers).
            if (heightDeltaY > ClimbMinHeightDelta && horizontalDistance <= ClimbMaxHorizontalTriggerRange)
            {
                if (targetIsAirborne)
                {
                    // Don't float up into empty air from afar; climb walls in front of us or rise when close underneath.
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
        /// Returns the vertical climb speed for a given current chase speed:
        /// 0.75x chase speed (11.85 m/s at base 15.8 m/s, scaling automatically on FasterBots).
        /// </summary>
        public static float GetClimbVerticalSpeed(float chaseMoveSpeed)
        {
            float safeChaseSpeed = (!float.IsNaN(chaseMoveSpeed) && !float.IsInfinity(chaseMoveSpeed) && chaseMoveSpeed > 0f)
                ? chaseMoveSpeed
                : BaseChaseSpeed;
            return safeChaseSpeed * ClimbSpeedRatio;
        }

        /// <summary>
        /// Clamps a proposed climb Y coordinate against an interior ceiling limit (e.g. sealed mall).
        /// </summary>
        public static float ClampToInteriorCeiling(float proposedY, float maxInteriorPivotY, out bool hitInteriorCeiling)
        {
            if (!float.IsNaN(maxInteriorPivotY) && !float.IsInfinity(maxInteriorPivotY) && proposedY >= maxInteriorPivotY)
            {
                hitInteriorCeiling = true;
                return maxInteriorPivotY;
            }

            hitInteriorCeiling = false;
            return proposedY;
        }

        /// <summary>
        /// Computes a smooth per-tick climb displacement (dx, dy, dz) in world meters.
        /// Scales vertically at 0.75x current chase speed when pressing against a wall/crate,
        /// then surges horizontally over the top lip toward the target.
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
            float climbRate = GetClimbVerticalSpeed(safeChaseSpeed);

            if (obstacleAhead)
            {
                // Actively scaling a crate/wall/ledge face at 0.75x chase speed.
                moveY = climbRate * deltaTime;
            }
            else if (dyToDesired > 0.1f)
            {
                float maxRise = climbRate * deltaTime;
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
        /// Determines whether an active climb should end and transition back to ground / NavMesh movement.
        /// Ends immediately if a ceiling blocks upward movement, after the safety timeout, or once the
        /// bot clears the ledge onto a walkable surface at/above the target's height.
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

            // PlayerTransform.position.y is capsule center (~floorY + 1.50m) while chaser pivot is feet (floorY),
            // so reaching within 1.65m below targetY means the chaser's feet have cleared onto the target's floor.
            bool reachedTargetHeight = chaserY >= targetY - 1.65f;
            return reachedTargetHeight && !obstacleAhead && hasWalkableSurfaceBelow;
        }

        /// <summary>
        /// Determines whether a chasing nextbot should leap straight off a ledge toward a lower player
        /// instead of detouring all the way around stairs/ramps via NavMesh or stalling on a raised island.
        /// heightDeltaY is measured from the ground under the player's feet (targetFloorY - chaserY).
        /// </summary>
        public static bool ShouldStartLedgeDrop(
            bool isChasing,
            bool isAlreadyInVerticalAction,
            float verticalCooldownRemaining,
            float heightDeltaY,
            float horizontalDistance,
            bool navPathBlockedOrPartial,
            float navPathLength,
            bool wallBlockingLedgeEdge,
            bool stalledTowardTarget = false)
        {
            if (!isChasing || isAlreadyInVerticalAction || verticalCooldownRemaining > 0f || wallBlockingLedgeEdge)
            {
                return false;
            }

            if (float.IsNaN(heightDeltaY) || float.IsInfinity(heightDeltaY)
                || float.IsNaN(horizontalDistance) || float.IsInfinity(horizontalDistance)
                || horizontalDistance < 0f)
            {
                return false;
            }

            // Forced island escape: when the NavMesh path is partial/invalid OR the bot has made
            // < ~1m progress toward the target for ~1s while standing above the target's floor,
            // drop toward the nearest edge in the target's direction regardless of height delta or range.
            if ((navPathBlockedOrPartial || stalledTowardTarget) && heightDeltaY < -DropAboveTargetFloorEpsilon)
            {
                return true;
            }

            if (horizontalDistance < 0.5f || horizontalDistance > DropMaxHorizontalTriggerRange || heightDeltaY >= DropMinHeightDelta)
            {
                return false;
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
        /// Determines whether a wandering nextbot stranded on an isolated raised NavMesh island
        /// should drop off an edge toward a reachable lower point.
        /// </summary>
        public static bool ShouldStartWanderIslandDrop(
            bool isWandering,
            bool isAlreadyInVerticalAction,
            float verticalCooldownRemaining,
            bool wanderPathPartialOrInvalid,
            bool wanderStuckOnIsland,
            bool hasLowerDropPoint,
            float currentY,
            float lowerPointY)
        {
            if (!isWandering || isAlreadyInVerticalAction || verticalCooldownRemaining > 0f || !hasLowerDropPoint)
            {
                return false;
            }

            if (float.IsNaN(currentY) || float.IsInfinity(currentY)
                || float.IsNaN(lowerPointY) || float.IsInfinity(lowerPointY))
            {
                return false;
            }

            if (lowerPointY >= currentY - DropAboveTargetFloorEpsilon)
            {
                return false;
            }

            return wanderPathPartialOrInvalid || wanderStuckOnIsland;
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

        public static int ChooseNormalChaserCount(int playerCount, int randomRoll, bool isLargeMap = false)
        {
            if (isLargeMap)
            {
                // Scale 12..16 smoothly with player count on the 400x300m massive mall
                // (1-2 players -> 12..13, 3-4 -> 13..14, 5-6 -> 14..15, 7+ -> 15..16).
                int tier = playerCount <= 2 ? 0 : (playerCount <= 4 ? 1 : (playerCount <= 6 ? 2 : 3));
                int bandMin = MinLargeMapChaserCount + tier;
                int bandMax = bandMin + 1;
                if (bandMax > MaxLargeMapChaserCount)
                {
                    bandMax = MaxLargeMapChaserCount;
                }

                int bandSpan = bandMax - bandMin + 1;
                int bandRoll = ((randomRoll % bandSpan) + bandSpan) % bandSpan;
                int count = bandMin + bandRoll;
                if (count < MinLargeMapChaserCount)
                {
                    return MinLargeMapChaserCount;
                }

                if (count > MaxLargeMapChaserCount)
                {
                    return MaxLargeMapChaserCount;
                }

                return count;
            }

            int minCount = MinNormalChaserCount;
            int maxCount = MaxNormalChaserCount;
            int span = maxCount - minCount + 1;
            int roll = ((randomRoll % span) + span) % span;
            int baseCount = minCount + roll;
            if (playerCount >= 6 && baseCount < minCount + 1)
            {
                baseCount = minCount + 1;
            }

            if (baseCount < minCount)
            {
                return minCount;
            }

            if (baseCount > maxCount)
            {
                return maxCount;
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

    /// <summary>
    /// Tracks whether a chasing nextbot is closing horizontal distance toward its target
    /// by at least DropStallMinTargetProgressMeters (~1 m) over DropStallWindowSeconds (~1 s).
    /// Catches bots pacing along balcony/island ledges even when total movement > 0.
    /// </summary>
    public sealed class EvadeChaseProgressTracker
    {
        private bool _hasTarget;
        private ushort _targetId;
        private float _windowElapsed;
        private float _windowStartHorizDist;

        public bool IsStalledTowardTarget { get; private set; }

        public void Reset()
        {
            _hasTarget = false;
            _targetId = 0;
            _windowElapsed = 0f;
            _windowStartHorizDist = 0f;
            IsStalledTowardTarget = false;
        }

        public void Update(ushort targetId, float currentHorizontalDist, float deltaTime)
        {
            if (float.IsNaN(currentHorizontalDist) || float.IsInfinity(currentHorizontalDist) || currentHorizontalDist < 0f)
            {
                return;
            }

            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f)
            {
                return;
            }

            if (!_hasTarget || _targetId != targetId)
            {
                _hasTarget = true;
                _targetId = targetId;
                _windowElapsed = 0f;
                _windowStartHorizDist = currentHorizontalDist;
                IsStalledTowardTarget = false;
                return;
            }

            // If already closing cleanly on this tick, reset the stall flag immediately.
            if (_windowStartHorizDist - currentHorizontalDist >= EvadeChaserBrain.DropStallMinTargetProgressMeters)
            {
                _windowElapsed = 0f;
                _windowStartHorizDist = currentHorizontalDist;
                IsStalledTowardTarget = false;
                return;
            }

            _windowElapsed += deltaTime;
            if (_windowElapsed >= EvadeChaserBrain.DropStallWindowSeconds)
            {
                float progress = _windowStartHorizDist - currentHorizontalDist;
                // Only flag stall if we haven't already reached the target horizontally (e.g. directly overhead).
                IsStalledTowardTarget = progress < EvadeChaserBrain.DropStallMinTargetProgressMeters;
                _windowElapsed = 0f;
                _windowStartHorizDist = currentHorizontalDist;
            }
        }
    }

    /// <summary>
    /// Per-surface cooldown / hysteresis after dropping off a raised crate or platform so the
    /// low-crate climb rule cannot loop climb -> drop -> climb while the target stays on the lower floor.
    /// Still allows climbing immediately if the target actually moves up onto/above that surface.
    /// </summary>
    public sealed class EvadeSurfaceClimbHysteresis
    {
        private bool _hasDroppedSurface;
        private float _surfaceX;
        private float _surfaceY;
        private float _surfaceZ;
        private float _cooldownRemaining;

        public float CooldownRemaining => _cooldownRemaining;

        public void Reset()
        {
            _hasDroppedSurface = false;
            _surfaceX = 0f;
            _surfaceY = 0f;
            _surfaceZ = 0f;
            _cooldownRemaining = 0f;
        }

        public void Tick(float deltaTime)
        {
            if (_cooldownRemaining <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f)
            {
                return;
            }

            _cooldownRemaining -= deltaTime;
            if (_cooldownRemaining <= 0f)
            {
                Reset();
            }
        }

        public void RecordDropFromSurface(float surfaceX, float surfaceY, float surfaceZ)
        {
            if (float.IsNaN(surfaceX) || float.IsNaN(surfaceY) || float.IsNaN(surfaceZ)
                || float.IsInfinity(surfaceX) || float.IsInfinity(surfaceY) || float.IsInfinity(surfaceZ))
            {
                return;
            }

            _hasDroppedSurface = true;
            _surfaceX = surfaceX;
            _surfaceY = surfaceY;
            _surfaceZ = surfaceZ;
            _cooldownRemaining = EvadeChaserBrain.PostDropSurfaceCooldownSeconds;
        }

        public bool IsReclimbSuppressed(float chaserX, float chaserY, float chaserZ, float targetFloorY)
        {
            if (!_hasDroppedSurface || _cooldownRemaining <= 0f)
            {
                return false;
            }

            if (float.IsNaN(chaserX) || float.IsNaN(chaserZ) || float.IsNaN(targetFloorY))
            {
                return false;
            }

            // If the target genuinely moved up onto or above the dropped surface, allow climbing immediately.
            if (targetFloorY > _surfaceY - EvadeChaserBrain.PostDropSurfaceReclimbMarginY)
            {
                return false;
            }

            float dx = chaserX - _surfaceX;
            float dz = chaserZ - _surfaceZ;
            float horizDistSq = dx * dx + dz * dz;
            return horizDistSq <= EvadeChaserBrain.PostDropSurfaceRadius * EvadeChaserBrain.PostDropSurfaceRadius;
        }
    }
}

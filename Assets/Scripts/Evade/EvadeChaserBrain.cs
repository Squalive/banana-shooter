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
    /// chases slightly slower than a player sprint (13.5 vs 16.0), and handles stagger recovery.
    /// </summary>
    public sealed class EvadeChaserBrain
    {
        public const int MinNormalChaserCount = 2;
        public const int MaxNormalChaserCount = 4;

        /// <summary>
        /// Banana Shooter player sprint top speed (Movement.maxSpeed) is 16.0.
        /// Base chase speed stays slightly below sprint so sprinting players can barely outrun chasers.
        /// </summary>
        public const float PlayerSprintReferenceSpeed = 16f;
        public const float BaseChaseSpeed = 13.5f;
        public const float BaseWanderSpeed = 7.5f;

        public const float SightRange = 34f;
        public const float CloseSenseRange = 6f;
        public const float LoseTargetRange = 46f;
        public const float TargetMemorySeconds = 4f;
        public const float WanderRepathSeconds = 6f;
        public const float ContactDownRadius = 1.95f;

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
            if (playerCount >= 6 && baseCount < 3)
            {
                baseCount = 3;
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

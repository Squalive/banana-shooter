using System;
using System.Collections.Generic;

namespace Evade
{
    public enum EvadeDownOutcome : byte
    {
        Ignored = 0,
        Downed = 1,
        Eliminated = 2,
    }

    public readonly struct EvadePlayerPosition
    {
        public readonly ushort PlayerId;
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public EvadePlayerPosition(ushort playerId, float x, float y, float z)
        {
            PlayerId = playerId;
            X = x;
            Y = y;
            Z = z;
        }

        public float DistanceTo(in EvadePlayerPosition other)
        {
            float dx = X - other.X;
            float dy = Y - other.Y;
            float dz = Z - other.Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    public sealed class EvadePlayerDownState
    {
        public ushort PlayerId { get; }
        public EvadeSurvivalStatus Status { get; set; } = EvadeSurvivalStatus.Standing;
        public int DownCount { get; set; }
        public ushort CarriedByPlayerId { get; set; }
        public ushort CarryingPlayerId { get; set; }
        public ushort RevivingTargetId { get; set; }
        public float ReviveProgress { get; set; }
        public float PostReviveGraceRemaining { get; set; }

        public bool IsDowned => Status == EvadeSurvivalStatus.Downed;
        public bool IsEliminated => Status == EvadeSurvivalStatus.Eliminated;
        public bool IsStanding => Status == EvadeSurvivalStatus.Standing;

        public EvadePlayerDownState(ushort playerId)
        {
            PlayerId = playerId;
        }
    }

    /// <summary>
    /// Pure C# server-authoritative state machine for Evade's Downed, Crawl, Carry (Q),
    /// Set Down (Q again), Hold-E Revive, and 3rd-Down Elimination rules.
    /// </summary>
    public sealed class EvadeDownedSystem
    {
        public const int MaxDownsBeforeElimination = 3;
        public const float ReviveHoldDurationSeconds = 3.0f;
        public const float InteractRange = 3.5f;
        public const float ReviveHoldBreakRange = 4.25f;
        public const float PostReviveGraceSeconds = 2.0f;
        public const float CrawlSpeedFactor = 0.24f;
        public const float CarrySpeedFactor = 0.85f;

        private readonly Dictionary<ushort, EvadePlayerDownState> _states = new Dictionary<ushort, EvadePlayerDownState>();

        public IReadOnlyDictionary<ushort, EvadePlayerDownState> States => _states;

        public void Reset()
        {
            _states.Clear();
        }

        public EvadePlayerDownState EnsurePlayer(ushort playerId)
        {
            if (!_states.TryGetValue(playerId, out EvadePlayerDownState state))
            {
                state = new EvadePlayerDownState(playerId);
                _states[playerId] = state;
            }

            return state;
        }

        public bool TryGetState(ushort playerId, out EvadePlayerDownState state)
        {
            return _states.TryGetValue(playerId, out state);
        }

        public bool IsEliminated(ushort playerId)
        {
            return _states.TryGetValue(playerId, out EvadePlayerDownState state) && state.IsEliminated;
        }

        public bool IsStanding(ushort playerId)
        {
            return _states.TryGetValue(playerId, out EvadePlayerDownState state) && state.IsStanding;
        }

        public EvadeDownOutcome TryDownPlayer(ushort victimId, out EvadePlayerDownState victimState)
        {
            victimState = EnsurePlayer(victimId);
            if (!victimState.IsStanding || victimState.PostReviveGraceRemaining > 0f)
            {
                return EvadeDownOutcome.Ignored;
            }

            // If victim was carrying a downed teammate, set them down automatically.
            if (victimState.CarryingPlayerId != 0)
            {
                ReleaseCarry(victimId);
            }

            // If victim was reviving someone, cancel that revive.
            if (victimState.RevivingTargetId != 0)
            {
                CancelReviveByActor(victimId);
            }

            victimState.DownCount++;
            victimState.ReviveProgress = 0f;

            if (victimState.DownCount >= MaxDownsBeforeElimination)
            {
                victimState.Status = EvadeSurvivalStatus.Eliminated;
                victimState.CarriedByPlayerId = 0;
                return EvadeDownOutcome.Eliminated;
            }

            victimState.Status = EvadeSurvivalStatus.Downed;
            return EvadeDownOutcome.Downed;
        }

        /// <summary>
        /// Q toggles carry: if already carrying a downed teammate, sets them down;
        /// otherwise picks up the nearest uncarried downed teammate within InteractRange.
        /// </summary>
        public bool TryToggleCarry(
            ushort actorId,
            IReadOnlyList<EvadePlayerPosition> positions,
            out ushort affectedTargetId,
            out bool nowCarrying)
        {
            affectedTargetId = 0;
            nowCarrying = false;

            if (!_states.TryGetValue(actorId, out EvadePlayerDownState actor) || !actor.IsStanding)
            {
                return false;
            }

            if (actor.CarryingPlayerId != 0)
            {
                affectedTargetId = actor.CarryingPlayerId;
                ReleaseCarry(actorId);
                nowCarrying = false;
                return true;
            }

            if (!TryFindPosition(positions, actorId, out EvadePlayerPosition actorPos))
            {
                return false;
            }

            ushort bestTargetId = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < positions.Count; i++)
            {
                EvadePlayerPosition candidatePos = positions[i];
                if (candidatePos.PlayerId == actorId)
                {
                    continue;
                }

                if (!_states.TryGetValue(candidatePos.PlayerId, out EvadePlayerDownState targetState))
                {
                    continue;
                }

                if (!targetState.IsDowned || targetState.CarriedByPlayerId != 0)
                {
                    continue;
                }

                float dist = actorPos.DistanceTo(candidatePos);
                if (dist <= InteractRange && dist < bestDist)
                {
                    bestDist = dist;
                    bestTargetId = candidatePos.PlayerId;
                }
            }

            if (bestTargetId == 0)
            {
                return false;
            }

            if (actor.RevivingTargetId != 0)
            {
                CancelReviveByActor(actorId);
            }

            // Moving a downed player interrupts any active revive on them.
            CancelRevivesOnTarget(bestTargetId);

            EvadePlayerDownState target = _states[bestTargetId];
            actor.CarryingPlayerId = bestTargetId;
            target.CarriedByPlayerId = actorId;
            affectedTargetId = bestTargetId;
            nowCarrying = true;
            return true;
        }

        /// <summary>
        /// Hold E to revive a nearby uncarried downed teammate. Releasing E cancels revive.
        /// </summary>
        public bool SetReviveHold(ushort actorId, bool holding, IReadOnlyList<EvadePlayerPosition> positions)
        {
            if (!_states.TryGetValue(actorId, out EvadePlayerDownState actor))
            {
                return false;
            }

            if (!holding)
            {
                if (actor.RevivingTargetId != 0)
                {
                    CancelReviveByActor(actorId);
                    return true;
                }

                return false;
            }

            if (!actor.IsStanding || actor.CarryingPlayerId != 0)
            {
                return false;
            }

            if (actor.RevivingTargetId != 0)
            {
                return true;
            }

            if (!TryFindPosition(positions, actorId, out EvadePlayerPosition actorPos))
            {
                return false;
            }

            ushort bestTargetId = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < positions.Count; i++)
            {
                EvadePlayerPosition candidatePos = positions[i];
                if (candidatePos.PlayerId == actorId)
                {
                    continue;
                }

                if (!_states.TryGetValue(candidatePos.PlayerId, out EvadePlayerDownState targetState))
                {
                    continue;
                }

                if (!targetState.IsDowned || targetState.CarriedByPlayerId != 0)
                {
                    continue;
                }

                float dist = actorPos.DistanceTo(candidatePos);
                if (dist <= InteractRange && dist < bestDist)
                {
                    bestDist = dist;
                    bestTargetId = candidatePos.PlayerId;
                }
            }

            if (bestTargetId == 0)
            {
                return false;
            }

            actor.RevivingTargetId = bestTargetId;
            return true;
        }

        public void Tick(
            float deltaTime,
            IReadOnlyList<EvadePlayerPosition> positions,
            List<ushort> revivedPlayersOut,
            List<ushort> changedPlayersOut)
        {
            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            foreach (EvadePlayerDownState state in _states.Values)
            {
                if (state.PostReviveGraceRemaining > 0f)
                {
                    state.PostReviveGraceRemaining -= deltaTime;
                    if (state.PostReviveGraceRemaining < 0f)
                    {
                        state.PostReviveGraceRemaining = 0f;
                    }
                }
            }

            // Track which downed players are actively being revived this tick.
            HashSet<ushort> activelyRevivedTargets = new HashSet<ushort>();
            List<ushort> revivers = new List<ushort>();
            foreach (EvadePlayerDownState state in _states.Values)
            {
                if (state.RevivingTargetId != 0)
                {
                    revivers.Add(state.PlayerId);
                }
            }

            for (int i = 0; i < revivers.Count; i++)
            {
                ushort actorId = revivers[i];
                EvadePlayerDownState actor = _states[actorId];
                ushort targetId = actor.RevivingTargetId;

                if (!actor.IsStanding
                    || actor.CarryingPlayerId != 0
                    || !_states.TryGetValue(targetId, out EvadePlayerDownState target)
                    || !target.IsDowned
                    || target.CarriedByPlayerId != 0
                    || !TryFindPosition(positions, actorId, out EvadePlayerPosition actorPos)
                    || !TryFindPosition(positions, targetId, out EvadePlayerPosition targetPos)
                    || actorPos.DistanceTo(targetPos) > ReviveHoldBreakRange)
                {
                    CancelReviveByActor(actorId);
                    changedPlayersOut?.Add(actorId);
                    if (_states.ContainsKey(targetId))
                    {
                        changedPlayersOut?.Add(targetId);
                    }

                    continue;
                }

                activelyRevivedTargets.Add(targetId);
                target.ReviveProgress += deltaTime / ReviveHoldDurationSeconds;
                if (target.ReviveProgress >= 1f)
                {
                    target.ReviveProgress = 0f;
                    target.Status = EvadeSurvivalStatus.Standing;
                    target.CarriedByPlayerId = 0;
                    target.PostReviveGraceRemaining = PostReviveGraceSeconds;
                    CancelRevivesOnTarget(targetId);
                    revivedPlayersOut?.Add(targetId);
                    changedPlayersOut?.Add(targetId);
                    changedPlayersOut?.Add(actorId);
                }
            }

            // Decay progress cleanly when nobody is holding E on a downed player.
            foreach (EvadePlayerDownState state in _states.Values)
            {
                if (state.IsDowned && state.ReviveProgress > 0f && !activelyRevivedTargets.Contains(state.PlayerId))
                {
                    state.ReviveProgress = 0f;
                    changedPlayersOut?.Add(state.PlayerId);
                }
            }
        }

        public void HandleDisconnect(ushort playerId)
        {
            if (!_states.TryGetValue(playerId, out EvadePlayerDownState state))
            {
                return;
            }

            if (state.CarryingPlayerId != 0)
            {
                ReleaseCarry(playerId);
            }

            if (state.CarriedByPlayerId != 0 && _states.TryGetValue(state.CarriedByPlayerId, out EvadePlayerDownState carrier))
            {
                carrier.CarryingPlayerId = 0;
            }

            if (state.RevivingTargetId != 0)
            {
                CancelReviveByActor(playerId);
            }

            CancelRevivesOnTarget(playerId);
            _states.Remove(playerId);
        }

        private void ReleaseCarry(ushort carrierId)
        {
            if (!_states.TryGetValue(carrierId, out EvadePlayerDownState carrier))
            {
                return;
            }

            ushort carriedId = carrier.CarryingPlayerId;
            carrier.CarryingPlayerId = 0;
            if (carriedId != 0 && _states.TryGetValue(carriedId, out EvadePlayerDownState carried))
            {
                if (carried.CarriedByPlayerId == carrierId)
                {
                    carried.CarriedByPlayerId = 0;
                }
            }
        }

        private void CancelReviveByActor(ushort actorId)
        {
            if (!_states.TryGetValue(actorId, out EvadePlayerDownState actor))
            {
                return;
            }

            ushort targetId = actor.RevivingTargetId;
            actor.RevivingTargetId = 0;
            if (targetId != 0 && _states.TryGetValue(targetId, out EvadePlayerDownState target))
            {
                bool anotherReviverExists = false;
                foreach (EvadePlayerDownState other in _states.Values)
                {
                    if (other.RevivingTargetId == targetId)
                    {
                        anotherReviverExists = true;
                        break;
                    }
                }

                if (!anotherReviverExists)
                {
                    target.ReviveProgress = 0f;
                }
            }
        }

        private void CancelRevivesOnTarget(ushort targetId)
        {
            foreach (EvadePlayerDownState state in _states.Values)
            {
                if (state.RevivingTargetId == targetId)
                {
                    state.RevivingTargetId = 0;
                }
            }

            if (_states.TryGetValue(targetId, out EvadePlayerDownState target))
            {
                target.ReviveProgress = 0f;
            }
        }

        private static bool TryFindPosition(
            IReadOnlyList<EvadePlayerPosition> positions,
            ushort playerId,
            out EvadePlayerPosition found)
        {
            if (positions != null)
            {
                for (int i = 0; i < positions.Count; i++)
                {
                    if (positions[i].PlayerId == playerId)
                    {
                        found = positions[i];
                        return true;
                    }
                }
            }

            found = default;
            return false;
        }
    }
}

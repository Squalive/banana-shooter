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
        public readonly float LookX;
        public readonly float LookZ;

        public EvadePlayerPosition(ushort playerId, float x, float y, float z)
            : this(playerId, x, y, z, 0f, 0f)
        {
        }

        public EvadePlayerPosition(ushort playerId, float x, float y, float z, float lookX, float lookZ)
        {
            PlayerId = playerId;
            X = x;
            Y = y;
            Z = z;
            LookX = lookX;
            LookZ = lookZ;
        }

        public float DistanceTo(in EvadePlayerPosition other)
        {
            float dx = X - other.X;
            float dy = Y - other.Y;
            float dz = Z - other.Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        public float HorizontalDistanceTo(in EvadePlayerPosition other)
        {
            float dx = X - other.X;
            float dz = Z - other.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public float VerticalDeltaTo(in EvadePlayerPosition other)
        {
            return Math.Abs(Y - other.Y);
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
        public const float InteractRange = 5.5f;
        public const float ReviveHoldBreakRange = 7.0f;
        public const float InteractVerticalTolerance = 2.5f;
        public const float PostReviveGraceSeconds = 2.0f;
        public const float CrawlSpeedFactor = 0.24f;
        public const float CarrySpeedFactor = 0.85f;
        private const float LookAlignmentTieEpsilon = 0.0001f;

        private readonly Dictionary<ushort, EvadePlayerDownState> _states = new Dictionary<ushort, EvadePlayerDownState>();

        public static bool IsWithinHorizontalAndVerticalRange(
            in EvadePlayerPosition a,
            in EvadePlayerPosition b,
            float maxHorizontalRange,
            float maxVerticalDelta = InteractVerticalTolerance)
        {
            if (float.IsNaN(a.X) || float.IsInfinity(a.X) || float.IsNaN(a.Y) || float.IsInfinity(a.Y) || float.IsNaN(a.Z) || float.IsInfinity(a.Z)
                || float.IsNaN(b.X) || float.IsInfinity(b.X) || float.IsNaN(b.Y) || float.IsInfinity(b.Y) || float.IsNaN(b.Z) || float.IsInfinity(b.Z))
            {
                return false;
            }

            return a.HorizontalDistanceTo(b) <= maxHorizontalRange
                && a.VerticalDeltaTo(b) <= maxVerticalDelta;
        }

        public static bool IsWithinInteractRange(in EvadePlayerPosition actor, in EvadePlayerPosition target)
        {
            return IsWithinHorizontalAndVerticalRange(actor, target, InteractRange, InteractVerticalTolerance);
        }

        public static bool IsWithinReviveBreakRange(in EvadePlayerPosition actor, in EvadePlayerPosition target)
        {
            return IsWithinHorizontalAndVerticalRange(actor, target, ReviveHoldBreakRange, InteractVerticalTolerance);
        }

        /// <summary>
        /// Selects the best eligible target within horizontal InteractRange and vertical InteractVerticalTolerance.
        /// When actorPos carries a horizontal look direction, prefers the target closest to the look direction
        /// with horizontal distance as tiebreak; otherwise prefers the closest horizontal distance.
        /// </summary>
        public static ushort SelectBestInteractTarget(
            in EvadePlayerPosition actorPos,
            IReadOnlyList<EvadePlayerPosition> candidates,
            Func<ushort, bool> isEligibleTarget = null)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return 0;
            }

            bool hasLook = false;
            float lookX = 0f;
            float lookZ = 0f;
            if (!float.IsNaN(actorPos.LookX) && !float.IsInfinity(actorPos.LookX)
                && !float.IsNaN(actorPos.LookZ) && !float.IsInfinity(actorPos.LookZ))
            {
                float lookLenSq = actorPos.LookX * actorPos.LookX + actorPos.LookZ * actorPos.LookZ;
                if (lookLenSq > 0.000001f)
                {
                    float invLen = 1f / (float)Math.Sqrt(lookLenSq);
                    lookX = actorPos.LookX * invLen;
                    lookZ = actorPos.LookZ * invLen;
                    hasLook = true;
                }
            }

            ushort bestTargetId = 0;
            float bestDot = float.NegativeInfinity;
            float bestHorizDist = float.MaxValue;

            for (int i = 0; i < candidates.Count; i++)
            {
                EvadePlayerPosition candidatePos = candidates[i];
                if (candidatePos.PlayerId == actorPos.PlayerId)
                {
                    continue;
                }

                if (isEligibleTarget != null && !isEligibleTarget(candidatePos.PlayerId))
                {
                    continue;
                }

                if (!IsWithinInteractRange(actorPos, candidatePos))
                {
                    continue;
                }

                float horizDist = actorPos.HorizontalDistanceTo(candidatePos);
                if (hasLook)
                {
                    float dot;
                    if (horizDist <= 0.0001f)
                    {
                        dot = 1f;
                    }
                    else
                    {
                        float dx = (candidatePos.X - actorPos.X) / horizDist;
                        float dz = (candidatePos.Z - actorPos.Z) / horizDist;
                        dot = dx * lookX + dz * lookZ;
                    }

                    bool betterAlignment = dot > bestDot + LookAlignmentTieEpsilon;
                    bool tiedAlignmentCloser = Math.Abs(dot - bestDot) <= LookAlignmentTieEpsilon && horizDist < bestHorizDist;
                    if (bestTargetId == 0 || betterAlignment || tiedAlignmentCloser)
                    {
                        bestTargetId = candidatePos.PlayerId;
                        bestDot = dot;
                        bestHorizDist = horizDist;
                    }
                }
                else if (bestTargetId == 0 || horizDist < bestHorizDist)
                {
                    bestTargetId = candidatePos.PlayerId;
                    bestHorizDist = horizDist;
                }
            }

            return bestTargetId;
        }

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

        public bool IsBeingCarried(ushort playerId)
        {
            return _states.TryGetValue(playerId, out EvadePlayerDownState state)
                && state.IsDowned
                && state.CarriedByPlayerId != 0;
        }

        public EvadeDownOutcome TryDownPlayer(
            ushort victimId,
            out EvadePlayerDownState victimState,
            List<ushort> affectedPartnersOut = null)
        {
            victimState = EnsurePlayer(victimId);
            if (!victimState.IsStanding || victimState.PostReviveGraceRemaining > 0f)
            {
                return EvadeDownOutcome.Ignored;
            }

            // If victim was carrying a downed teammate, set them down automatically.
            if (victimState.CarryingPlayerId != 0)
            {
                ReleaseCarry(victimId, affectedPartnersOut);
            }

            // If victim was reviving someone, cancel that revive.
            if (victimState.RevivingTargetId != 0)
            {
                CancelReviveByActor(victimId, affectedPartnersOut);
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
        /// Forces a player into Eliminated status (e.g. void fall) while cleanly releasing
        /// any carry or revive links and reporting affected partner IDs for network sync.
        /// </summary>
        public EvadePlayerDownState ForceEliminate(ushort playerId, List<ushort> affectedPlayersOut = null)
        {
            EvadePlayerDownState state = EnsurePlayer(playerId);
            ReleaseAllLinks(playerId, state, affectedPlayersOut);
            state.Status = EvadeSurvivalStatus.Eliminated;
            state.ReviveProgress = 0f;
            state.PostReviveGraceRemaining = 0f;
            return state;
        }

        /// <summary>
        /// Transitions a player into Spectating status while cleanly releasing any carry or
        /// revive links and reporting affected partner IDs for network sync.
        /// </summary>
        public EvadePlayerDownState SetSpectating(ushort playerId, List<ushort> affectedPlayersOut = null)
        {
            EvadePlayerDownState state = EnsurePlayer(playerId);
            ReleaseAllLinks(playerId, state, affectedPlayersOut);
            state.Status = EvadeSurvivalStatus.Spectating;
            state.ReviveProgress = 0f;
            state.PostReviveGraceRemaining = 0f;
            return state;
        }

        /// <summary>
        /// Q toggles carry: if already carrying a downed teammate, sets them down;
        /// otherwise picks up the nearest uncarried downed teammate within InteractRange.
        /// </summary>
        public bool TryToggleCarry(
            ushort actorId,
            IReadOnlyList<EvadePlayerPosition> positions,
            out ushort affectedTargetId,
            out bool nowCarrying,
            List<ushort> affectedOtherPlayersOut = null)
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
                ReleaseCarry(actorId, affectedOtherPlayersOut);
                nowCarrying = false;
                return true;
            }

            if (!TryFindPosition(positions, actorId, out EvadePlayerPosition actorPos))
            {
                return false;
            }

            ushort bestTargetId = SelectBestInteractTarget(actorPos, positions, IsEligibleDownedTarget);
            if (bestTargetId == 0)
            {
                return false;
            }

            if (actor.RevivingTargetId != 0)
            {
                CancelReviveByActor(actorId, affectedOtherPlayersOut);
            }

            // Moving a downed player interrupts any active revive on them.
            CancelRevivesOnTarget(bestTargetId, affectedOtherPlayersOut);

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
            return SetReviveHold(actorId, holding, positions, out _);
        }

        public bool SetReviveHold(
            ushort actorId,
            bool holding,
            IReadOnlyList<EvadePlayerPosition> positions,
            out ushort affectedTargetId)
        {
            affectedTargetId = 0;
            if (!_states.TryGetValue(actorId, out EvadePlayerDownState actor))
            {
                return false;
            }

            if (!holding)
            {
                if (actor.RevivingTargetId != 0)
                {
                    affectedTargetId = actor.RevivingTargetId;
                    CancelReviveByActor(actorId, null);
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
                affectedTargetId = actor.RevivingTargetId;
                return true;
            }

            if (!TryFindPosition(positions, actorId, out EvadePlayerPosition actorPos))
            {
                return false;
            }

            ushort bestTargetId = SelectBestInteractTarget(actorPos, positions, IsEligibleDownedTarget);
            if (bestTargetId == 0)
            {
                return false;
            }

            actor.RevivingTargetId = bestTargetId;
            affectedTargetId = bestTargetId;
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
                    || !IsWithinReviveBreakRange(actorPos, targetPos))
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

        public void HandleDisconnect(ushort playerId, List<ushort> affectedPlayersOut = null)
        {
            if (!_states.TryGetValue(playerId, out EvadePlayerDownState state))
            {
                return;
            }

            ReleaseAllLinks(playerId, state, affectedPlayersOut);
            _states.Remove(playerId);
        }

        private void ReleaseAllLinks(ushort playerId, EvadePlayerDownState state, List<ushort> affectedPlayersOut)
        {
            if (state.CarryingPlayerId != 0)
            {
                ReleaseCarry(playerId, affectedPlayersOut);
            }

            if (state.CarriedByPlayerId != 0)
            {
                ushort carrierId = state.CarriedByPlayerId;
                state.CarriedByPlayerId = 0;
                if (_states.TryGetValue(carrierId, out EvadePlayerDownState carrier) && carrier.CarryingPlayerId == playerId)
                {
                    carrier.CarryingPlayerId = 0;
                    AddUnique(affectedPlayersOut, carrierId);
                }
            }

            if (state.RevivingTargetId != 0)
            {
                CancelReviveByActor(playerId, affectedPlayersOut);
            }

            CancelRevivesOnTarget(playerId, affectedPlayersOut);
        }

        private void ReleaseCarry(ushort carrierId, List<ushort> affectedPlayersOut = null)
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
                    AddUnique(affectedPlayersOut, carriedId);
                }
            }
        }

        private void CancelReviveByActor(ushort actorId, List<ushort> affectedPlayersOut = null)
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
                    AddUnique(affectedPlayersOut, targetId);
                }
            }
        }

        private void CancelRevivesOnTarget(ushort targetId, List<ushort> affectedPlayersOut = null)
        {
            foreach (EvadePlayerDownState state in _states.Values)
            {
                if (state.RevivingTargetId == targetId)
                {
                    state.RevivingTargetId = 0;
                    AddUnique(affectedPlayersOut, state.PlayerId);
                }
            }

            if (_states.TryGetValue(targetId, out EvadePlayerDownState target))
            {
                target.ReviveProgress = 0f;
            }
        }

        private static void AddUnique(List<ushort> list, ushort playerId)
        {
            if (list == null || playerId == 0)
            {
                return;
            }

            if (!list.Contains(playerId))
            {
                list.Add(playerId);
            }
        }

        private bool IsEligibleDownedTarget(ushort targetId)
        {
            return _states.TryGetValue(targetId, out EvadePlayerDownState targetState)
                && targetState.IsDowned
                && targetState.CarriedByPlayerId == 0;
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

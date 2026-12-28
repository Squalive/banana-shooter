using System;
using System.Collections.Generic;

namespace Evade
{
    public enum EvadeSurvivalStatus : byte
    {
        Standing = 0,
        Downed = 1,
        Eliminated = 2,
        Spectating = 3,
    }

    public sealed class EvadeParticipantRecord
    {
        public ushort PlayerId { get; }
        public EvadeSurvivalStatus Status { get; set; }
        public float SurvivedSeconds { get; set; }
        public int DownCount { get; set; }

        public EvadeParticipantRecord(ushort playerId, EvadeSurvivalStatus initialStatus)
        {
            PlayerId = playerId;
            Status = initialStatus;
        }
    }

    /// <summary>
    /// Pure C# round-loop tracker for Evade:
    /// - 5-second countdown, 180-second (3-minute) survival duration.
    /// - Ends early once every participating player is out (downed or eliminated) after a brief settle delay.
    /// - Ranks survivors by standing status, survival duration, and fewest downs.
    /// </summary>
    public sealed class EvadeRoundLogic
    {
        public const float DefaultCountdownSeconds = 5f;
        public const float DefaultSurvivalDurationSeconds = 180f;
        public const float StartGraceSeconds = 1.0f;
        public const float AllOutEndDelaySeconds = 1.5f;

        private readonly Dictionary<ushort, EvadeParticipantRecord> _participants = new Dictionary<ushort, EvadeParticipantRecord>();

        public int RoundNumber { get; private set; }
        public float DurationSeconds { get; private set; } = DefaultSurvivalDurationSeconds;
        public float ElapsedSeconds { get; private set; }
        public float AllOutSeconds { get; private set; }
        public bool IsActive { get; private set; }
        public bool Ended { get; private set; }
        public bool EndedEarlyAllOut { get; private set; }
        public bool EndedBySurvivalTimer { get; private set; }
        public bool HadParticipants { get; private set; }

        public float RemainingSeconds => Math.Max(0f, DurationSeconds - ElapsedSeconds);

        public IReadOnlyDictionary<ushort, EvadeParticipantRecord> Participants => _participants;

        public void BeginRound(int roundNumber, float durationSeconds, IEnumerable<ushort> standingPlayerIds)
        {
            _participants.Clear();
            RoundNumber = roundNumber > 0 ? roundNumber : 1;
            DurationSeconds = durationSeconds > 1f ? durationSeconds : DefaultSurvivalDurationSeconds;
            ElapsedSeconds = 0f;
            AllOutSeconds = 0f;
            IsActive = true;
            Ended = false;
            EndedEarlyAllOut = false;
            EndedBySurvivalTimer = false;
            HadParticipants = false;

            if (standingPlayerIds != null)
            {
                foreach (ushort id in standingPlayerIds)
                {
                    RegisterParticipant(id, EvadeSurvivalStatus.Standing);
                }
            }
        }

        public EvadeParticipantRecord RegisterParticipant(ushort playerId, EvadeSurvivalStatus initialStatus)
        {
            if (_participants.TryGetValue(playerId, out EvadeParticipantRecord existing))
            {
                existing.Status = initialStatus;
                if (initialStatus == EvadeSurvivalStatus.Standing)
                {
                    HadParticipants = true;
                }

                return existing;
            }

            EvadeParticipantRecord record = new EvadeParticipantRecord(playerId, initialStatus);
            _participants[playerId] = record;
            if (initialStatus == EvadeSurvivalStatus.Standing)
            {
                HadParticipants = true;
            }

            return record;
        }

        public void RemoveParticipant(ushort playerId)
        {
            _participants.Remove(playerId);
        }

        public void SetPlayerStatus(ushort playerId, EvadeSurvivalStatus status, int downCount = -1)
        {
            if (!_participants.TryGetValue(playerId, out EvadeParticipantRecord record))
            {
                record = RegisterParticipant(playerId, status);
            }
            else
            {
                record.Status = status;
            }

            if (downCount >= 0)
            {
                record.DownCount = downCount;
            }

            if (status == EvadeSurvivalStatus.Standing)
            {
                HadParticipants = true;
            }
        }

        public int CountByStatus(EvadeSurvivalStatus status)
        {
            int count = 0;
            foreach (EvadeParticipantRecord rec in _participants.Values)
            {
                if (rec.Status == status)
                {
                    count++;
                }
            }

            return count;
        }

        public int ActiveParticipantCount()
        {
            int count = 0;
            foreach (EvadeParticipantRecord rec in _participants.Values)
            {
                if (rec.Status != EvadeSurvivalStatus.Spectating)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Advances the round timer and evaluates survival completion or early all-out wipe.
        /// Returns true on the exact tick when the round should stop.
        /// </summary>
        public bool Tick(float deltaTime)
        {
            if (!IsActive || Ended)
            {
                return false;
            }

            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            ElapsedSeconds += deltaTime;

            int standingCount = 0;
            int activeCount = 0;
            foreach (EvadeParticipantRecord rec in _participants.Values)
            {
                if (rec.Status != EvadeSurvivalStatus.Spectating)
                {
                    activeCount++;
                }

                if (rec.Status == EvadeSurvivalStatus.Standing)
                {
                    rec.SurvivedSeconds += deltaTime;
                    standingCount++;
                }
                else if (rec.Status == EvadeSurvivalStatus.Downed)
                {
                    // Crawling players still cling to life until eliminated or revived,
                    // but receive slightly less survival credit than upright runners.
                    rec.SurvivedSeconds += deltaTime * 0.5f;
                }
            }

            if (ElapsedSeconds >= DurationSeconds)
            {
                Ended = true;
                IsActive = false;
                EndedBySurvivalTimer = true;
                return true;
            }

            if (HadParticipants && activeCount > 0 && ElapsedSeconds >= StartGraceSeconds)
            {
                if (standingCount == 0)
                {
                    AllOutSeconds += deltaTime;
                    if (AllOutSeconds >= AllOutEndDelaySeconds)
                    {
                        Ended = true;
                        IsActive = false;
                        EndedEarlyAllOut = true;
                        return true;
                    }
                }
                else
                {
                    AllOutSeconds = 0f;
                }
            }
            else if (activeCount == 0)
            {
                AllOutSeconds = 0f;
            }

            return false;
        }

        public List<ushort> RankPlayerIds(IEnumerable<ushort> candidateIds)
        {
            List<ushort> result = new List<ushort>();
            if (candidateIds != null)
            {
                foreach (ushort id in candidateIds)
                {
                    result.Add(id);
                }
            }

            result.Sort((a, b) =>
            {
                _participants.TryGetValue(a, out EvadeParticipantRecord ra);
                _participants.TryGetValue(b, out EvadeParticipantRecord rb);

                int rankA = GetStatusRank(ra != null ? ra.Status : EvadeSurvivalStatus.Spectating);
                int rankB = GetStatusRank(rb != null ? rb.Status : EvadeSurvivalStatus.Spectating);
                if (rankA != rankB)
                {
                    return rankB.CompareTo(rankA);
                }

                float survA = ra != null ? ra.SurvivedSeconds : 0f;
                float survB = rb != null ? rb.SurvivedSeconds : 0f;
                int survCmp = survB.CompareTo(survA);
                if (survCmp != 0)
                {
                    return survCmp;
                }

                int downsA = ra != null ? ra.DownCount : 0;
                int downsB = rb != null ? rb.DownCount : 0;
                int downCmp = downsA.CompareTo(downsB);
                if (downCmp != 0)
                {
                    return downCmp;
                }

                return a.CompareTo(b);
            });

            return result;
        }

        /// <summary>
        /// Returns winning player IDs for end-of-round awards.
        /// When every participant went down/eliminated (EndedEarlyAllOut), nextbots win and no players win.
        /// When survivors outlasted the timer, surviving players are returned in ranked order.
        /// </summary>
        public List<ushort> DetermineWinners(IEnumerable<ushort> candidateIds)
        {
            if (EndedEarlyAllOut)
            {
                return new List<ushort>();
            }

            List<ushort> ranked = RankPlayerIds(candidateIds);
            List<ushort> survivors = new List<ushort>(ranked.Count);
            for (int i = 0; i < ranked.Count; i++)
            {
                ushort id = ranked[i];
                if (_participants.TryGetValue(id, out EvadeParticipantRecord rec)
                    && (rec.Status == EvadeSurvivalStatus.Standing || rec.Status == EvadeSurvivalStatus.Downed))
                {
                    survivors.Add(id);
                }
            }

            return survivors.Count > 0 ? survivors : ranked;
        }

        public static string FormatAliveStatus(int standingCount, int downedCount, int totalParticipants)
        {
            if (totalParticipants <= 0)
            {
                return string.Empty;
            }

            if (downedCount > 0)
            {
                return $"ALIVE: {standingCount}/{totalParticipants}  |  DOWNED: {downedCount}";
            }

            return $"ALIVE: {standingCount}/{totalParticipants}";
        }

        private static int GetStatusRank(EvadeSurvivalStatus status)
        {
            switch (status)
            {
                case EvadeSurvivalStatus.Standing:
                    return 3;
                case EvadeSurvivalStatus.Downed:
                    return 2;
                case EvadeSurvivalStatus.Eliminated:
                    return 1;
                default:
                    return 0;
            }
        }
    }
}

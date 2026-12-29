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
    /// Candidate chaser spawn spot annotated with its minimum distance (preferring NavMesh path
    /// distance when available) to all active players.
    /// </summary>
    public readonly struct EvadeSpawnCandidate
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public readonly float MinPlayerDistance;

        public EvadeSpawnCandidate(float x, float y, float z, float minPlayerDistance)
        {
            X = x;
            Y = y;
            Z = z;
            MinPlayerDistance = minPlayerDistance;
        }
    }

    /// <summary>
    /// Staggers spawning all chasers for a round out of the single chosen spawn spot
    /// (first chaser spawns immediately at release, subsequent chasers every ~0.3s).
    /// </summary>
    public sealed class EvadeChaserReleaseScheduler
    {
        public int TotalScheduled { get; private set; }
        public int SpawnedCount { get; private set; }
        public float StaggerSeconds { get; private set; } = EvadeRoundLogic.ChaserSpawnStaggerSeconds;
        private float _accumulator;

        public bool HasPending => SpawnedCount < TotalScheduled;

        public void Reset()
        {
            TotalScheduled = 0;
            SpawnedCount = 0;
            _accumulator = 0f;
        }

        public void Configure(int totalChasersToSpawn, float staggerSeconds = EvadeRoundLogic.ChaserSpawnStaggerSeconds)
        {
            TotalScheduled = Math.Max(0, totalChasersToSpawn);
            SpawnedCount = 0;
            StaggerSeconds = (!float.IsNaN(staggerSeconds) && !float.IsInfinity(staggerSeconds) && staggerSeconds > 0f)
                ? staggerSeconds
                : EvadeRoundLogic.ChaserSpawnStaggerSeconds;
            _accumulator = 0f;
        }

        /// <summary>
        /// Advances the stagger timer once chasers are released and returns how many chasers
        /// should spawn on this tick.
        /// </summary>
        public int Advance(float deltaTime, bool chasersReleased)
        {
            if (!chasersReleased || !HasPending)
            {
                return 0;
            }

            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            int toSpawn = 0;
            if (SpawnedCount == 0)
            {
                // Release chaser #0 immediately on release tick.
                SpawnedCount = 1;
                toSpawn = 1;
                _accumulator = 0f;
                if (!HasPending)
                {
                    return toSpawn;
                }
            }

            _accumulator += deltaTime;
            while (HasPending && _accumulator + 0.0001f >= StaggerSeconds)
            {
                _accumulator -= StaggerSeconds;
                if (_accumulator < 0f)
                {
                    _accumulator = 0f;
                }

                SpawnedCount++;
                toSpawn++;
            }

            return toSpawn;
        }
    }

    /// <summary>
    /// Pure C# round-loop tracker for Evade:
    /// - 5-second countdown, 30-second head start with no chasers, then 180-second (3-minute) survival duration.
    /// - Ends early once every participating player is out (downed or eliminated) after a brief settle delay.
    /// - Ranks survivors by standing status, survival duration, and fewest downs.
    /// </summary>
    public sealed class EvadeRoundLogic
    {
        public const float DefaultCountdownSeconds = 5f;
        public const float ChaserReleaseDelaySeconds = 30f;
        public const float DefaultSurvivalDurationSeconds = 180f;
        public const float StartGraceSeconds = 1.0f;
        public const float AllOutEndDelaySeconds = 1.5f;

        public const float PreferredChaserSpawnMinDistance = 35f;
        public const float HardChaserSpawnMinDistance = 20f;
        public const float ChaserSpawnStaggerSeconds = 0.3f;
        public const float SpawnMarkerFadeAfterReleaseSeconds = 2.0f;

        private readonly Dictionary<ushort, EvadeParticipantRecord> _participants = new Dictionary<ushort, EvadeParticipantRecord>();

        public int RoundNumber { get; private set; }
        public float DurationSeconds { get; private set; } = DefaultSurvivalDurationSeconds;
        public float ReleaseDelaySeconds { get; private set; } = ChaserReleaseDelaySeconds;
        public float ReleaseElapsedSeconds { get; private set; }
        public float ReleaseRemainingSeconds => Math.Max(0f, ReleaseDelaySeconds - ReleaseElapsedSeconds);
        public bool ChasersReleased { get; private set; }
        public float TimeSinceChasersReleased { get; private set; }
        public bool JustReleasedThisTick { get; private set; }
        public float ElapsedSeconds { get; private set; }
        public float AllOutSeconds { get; private set; }
        public bool IsActive { get; private set; }
        public bool Ended { get; private set; }
        public bool EndedEarlyAllOut { get; private set; }
        public bool EndedBySurvivalTimer { get; private set; }
        public bool HadParticipants { get; private set; }

        public float RemainingSeconds => Math.Max(0f, DurationSeconds - ElapsedSeconds);

        public IReadOnlyDictionary<ushort, EvadeParticipantRecord> Participants => _participants;

        public void BeginRound(
            int roundNumber,
            float durationSeconds,
            IEnumerable<ushort> standingPlayerIds,
            float chaserReleaseDelaySeconds = ChaserReleaseDelaySeconds)
        {
            _participants.Clear();
            RoundNumber = roundNumber > 0 ? roundNumber : 1;
            DurationSeconds = durationSeconds > 1f ? durationSeconds : DefaultSurvivalDurationSeconds;
            ReleaseDelaySeconds = (!float.IsNaN(chaserReleaseDelaySeconds) && !float.IsInfinity(chaserReleaseDelaySeconds) && chaserReleaseDelaySeconds > 0f)
                ? chaserReleaseDelaySeconds
                : 0f;
            ReleaseElapsedSeconds = 0f;
            ChasersReleased = ReleaseDelaySeconds <= 0f;
            TimeSinceChasersReleased = 0f;
            JustReleasedThisTick = false;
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
        /// Advances the round head-start/survival timer and evaluates survival completion or early all-out wipe.
        /// The 3-minute survival timer begins strictly AT chaser release.
        /// Returns true on the exact tick when the round should stop.
        /// </summary>
        public bool Tick(float deltaTime)
        {
            JustReleasedThisTick = false;
            if (!IsActive || Ended)
            {
                return false;
            }

            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            float survivalDelta = deltaTime;
            if (!ChasersReleased)
            {
                ReleaseElapsedSeconds += deltaTime;
                if (ReleaseElapsedSeconds + 0.0001f >= ReleaseDelaySeconds)
                {
                    survivalDelta = Math.Max(0f, ReleaseElapsedSeconds - ReleaseDelaySeconds);
                    ReleaseElapsedSeconds = ReleaseDelaySeconds;
                    ChasersReleased = true;
                    JustReleasedThisTick = true;
                    TimeSinceChasersReleased = survivalDelta;
                }
                else
                {
                    survivalDelta = 0f;
                }
            }
            else
            {
                TimeSinceChasersReleased += deltaTime;
            }

            if (survivalDelta > 0f)
            {
                ElapsedSeconds += survivalDelta;
            }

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
                    if (survivalDelta > 0f)
                    {
                        rec.SurvivedSeconds += survivalDelta;
                    }

                    standingCount++;
                }
                else if (rec.Status == EvadeSurvivalStatus.Downed)
                {
                    if (survivalDelta > 0f)
                    {
                        // Crawling players still cling to life until eliminated or revived,
                        // but receive slightly less survival credit than upright runners.
                        rec.SurvivedSeconds += survivalDelta * 0.5f;
                    }
                }
            }

            if (ChasersReleased && ElapsedSeconds >= DurationSeconds)
            {
                Ended = true;
                IsActive = false;
                EndedBySurvivalTimer = true;
                return true;
            }

            float totalRoundElapsed = ReleaseElapsedSeconds + ElapsedSeconds;
            if (HadParticipants && activeCount > 0 && totalRoundElapsed >= StartGraceSeconds)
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

        /// <summary>
        /// Picks ONE chaser spawn spot for the round: farthest from all players, preferring >= 35m
        /// from everyone, relaxing to the farthest available >= 20m, and flagging when no candidate
        /// meets the hard 20m floor so the caller can push/probe outward.
        /// </summary>
        public static int SelectSingleChaserSpawnIndex(
            IReadOnlyList<EvadeSpawnCandidate> candidates,
            out bool metPreferredMinDistance,
            out bool metHardMinDistance,
            float preferredMinDistance = PreferredChaserSpawnMinDistance,
            float hardMinDistance = HardChaserSpawnMinDistance)
        {
            metPreferredMinDistance = false;
            metHardMinDistance = false;
            if (candidates == null || candidates.Count == 0)
            {
                return -1;
            }

            int bestPreferredIdx = -1;
            float bestPreferredDist = float.NegativeInfinity;

            int bestHardIdx = -1;
            float bestHardDist = float.NegativeInfinity;

            int bestFallbackIdx = -1;
            float bestFallbackDist = float.NegativeInfinity;

            for (int i = 0; i < candidates.Count; i++)
            {
                float d = candidates[i].MinPlayerDistance;
                if (float.IsNaN(d) || float.IsInfinity(d))
                {
                    continue;
                }

                if (d >= preferredMinDistance && d > bestPreferredDist)
                {
                    bestPreferredDist = d;
                    bestPreferredIdx = i;
                }

                if (d >= hardMinDistance && d > bestHardDist)
                {
                    bestHardDist = d;
                    bestHardIdx = i;
                }

                if (d > bestFallbackDist)
                {
                    bestFallbackDist = d;
                    bestFallbackIdx = i;
                }
            }

            if (bestPreferredIdx >= 0)
            {
                metPreferredMinDistance = true;
                metHardMinDistance = true;
                return bestPreferredIdx;
            }

            if (bestHardIdx >= 0)
            {
                metHardMinDistance = true;
                return bestHardIdx;
            }

            return bestFallbackIdx >= 0 ? bestFallbackIdx : 0;
        }

        /// <summary>
        /// Large-map (400m x 300m) single-spot picker: selects randomly among candidates in the
        /// fair [preferredMinDistance .. maxIdealDistance] band so bots spawn safely out of immediate
        /// sight while still reaching players within seconds instead of always picking one far corner.
        /// </summary>
        public static int SelectLargeMapChaserSpawnIndex(
            IReadOnlyList<EvadeSpawnCandidate> candidates,
            int randomRoll,
            out bool metPreferredMinDistance,
            out bool metHardMinDistance,
            float preferredMinDistance = PreferredChaserSpawnMinDistance,
            float maxIdealDistance = 140f,
            float hardMinDistance = HardChaserSpawnMinDistance)
        {
            metPreferredMinDistance = false;
            metHardMinDistance = false;
            if (candidates == null || candidates.Count == 0)
            {
                return -1;
            }

            List<int> idealIndices = new List<int>();
            List<int> preferredIndices = new List<int>();

            for (int i = 0; i < candidates.Count; i++)
            {
                float d = candidates[i].MinPlayerDistance;
                if (float.IsNaN(d) || float.IsInfinity(d))
                {
                    continue;
                }

                if (d >= preferredMinDistance)
                {
                    preferredIndices.Add(i);
                    if (d <= maxIdealDistance)
                    {
                        idealIndices.Add(i);
                    }
                }
            }

            if (idealIndices.Count > 0)
            {
                metPreferredMinDistance = true;
                metHardMinDistance = true;
                int pick = ((randomRoll % idealIndices.Count) + idealIndices.Count) % idealIndices.Count;
                return idealIndices[pick];
            }

            if (preferredIndices.Count > 0)
            {
                metPreferredMinDistance = true;
                metHardMinDistance = true;
                int pick = ((randomRoll % preferredIndices.Count) + preferredIndices.Count) % preferredIndices.Count;
                return preferredIndices[pick];
            }

            return SelectSingleChaserSpawnIndex(
                candidates,
                out metPreferredMinDistance,
                out metHardMinDistance,
                preferredMinDistance,
                hardMinDistance);
        }

        /// <summary>
        /// Ensures a selected chaser spawn spot is NEVER within hardMinDistance (20m) of any active player.
        /// If the spot already clears hardMinDistance, returns it unchanged; otherwise searches radial
        /// directions outward from the player centroid to guarantee >= hardMinDistance from every player.
        /// </summary>
        public static void EnforceHardMinDistanceFromPlayers(
            float spotX,
            float spotY,
            float spotZ,
            IReadOnlyList<EvadePlayerPosition> players,
            float hardMinDistance,
            out float outX,
            out float outY,
            out float outZ)
        {
            outX = spotX;
            outY = spotY;
            outZ = spotZ;
            if (players == null || players.Count == 0 || hardMinDistance <= 0f)
            {
                return;
            }

            float currentMin = ComputeMinHorizontalDistance(spotX, spotZ, players);
            if (currentMin >= hardMinDistance)
            {
                return;
            }

            float cx = 0f;
            float cz = 0f;
            for (int i = 0; i < players.Count; i++)
            {
                cx += players[i].X;
                cz += players[i].Z;
            }

            cx /= players.Count;
            cz /= players.Count;

            float bestX = spotX;
            float bestZ = spotZ;
            float bestMinDist = currentMin;

            float baseRadius = hardMinDistance + 1.0f;
            for (int ring = 0; ring < 4; ring++)
            {
                float radius = baseRadius + ring * 10.0f;
                for (int dirIdx = 0; dirIdx < 16; dirIdx++)
                {
                    double angle = (Math.PI * 2.0 * dirIdx) / 16.0;
                    float candX = cx + (float)Math.Cos(angle) * radius;
                    float candZ = cz + (float)Math.Sin(angle) * radius;
                    float minDist = ComputeMinHorizontalDistance(candX, candZ, players);
                    if (minDist > bestMinDist)
                    {
                        bestMinDist = minDist;
                        bestX = candX;
                        bestZ = candZ;
                    }
                }

                if (bestMinDist >= hardMinDistance)
                {
                    break;
                }
            }

            outX = bestX;
            outY = spotY;
            outZ = bestZ;
        }

        private static float ComputeMinHorizontalDistance(float x, float z, IReadOnlyList<EvadePlayerPosition> players)
        {
            float minDist = float.MaxValue;
            for (int i = 0; i < players.Count; i++)
            {
                float dx = x - players[i].X;
                float dz = z - players[i].Z;
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                if (d < minDist)
                {
                    minDist = d;
                }
            }

            return minDist == float.MaxValue ? 0f : minDist;
        }

        /// <summary>
        /// Small deterministic horizontal spawn offsets around the single round spawn spot so
        /// staggered chasers emerge cleanly without stacking on the exact same coordinate.
        /// </summary>
        public static void ComputeStaggerSpawnOffset(int spawnIndex, out float offsetX, out float offsetZ)
        {
            if (spawnIndex <= 0)
            {
                offsetX = 0f;
                offsetZ = 0f;
                return;
            }

            int ring = spawnIndex <= 6 ? 1 : 2;
            float radius = ring == 1 ? 1.35f : 2.25f;
            double angle = (spawnIndex - 1) * 2.399963229728653; // golden angle in radians
            offsetX = (float)Math.Cos(angle) * radius;
            offsetZ = (float)Math.Sin(angle) * radius;
        }

        /// <summary>
        /// Returns alpha [0..1] for both the world light pillar and on-screen spawn waypoint:
        /// 1.0 during the entire head start, fading linearly to 0.0 over 2.0s after release.
        /// </summary>
        public static float ComputeSpawnMarkerAlpha(
            bool hasSpawnSpot,
            bool chasersReleased,
            float timeSinceReleaseSeconds)
        {
            if (!hasSpawnSpot)
            {
                return 0f;
            }

            if (!chasersReleased || timeSinceReleaseSeconds <= 0f)
            {
                return 1f;
            }

            if (float.IsNaN(timeSinceReleaseSeconds) || float.IsInfinity(timeSinceReleaseSeconds)
                || timeSinceReleaseSeconds >= SpawnMarkerFadeAfterReleaseSeconds)
            {
                return 0f;
            }

            return 1f - (timeSinceReleaseSeconds / SpawnMarkerFadeAfterReleaseSeconds);
        }

        /// <summary>
        /// Clamps a WorldToViewportPoint result to the screen edge with margin, properly reflecting
        /// points behind the camera (vz &lt; 0) onto the outer viewport border.
        /// </summary>
        public static void ClampWaypointViewport(
            float vx,
            float vy,
            float vz,
            float marginX,
            float marginY,
            out float outX,
            out float outY,
            out bool clampedToEdge)
        {
            float minX = Math.Max(0.01f, Math.Min(0.45f, marginX));
            float maxX = 1f - minX;
            float minY = Math.Max(0.01f, Math.Min(0.45f, marginY));
            float maxY = 1f - minY;

            if (float.IsNaN(vx) || float.IsInfinity(vx)
                || float.IsNaN(vy) || float.IsInfinity(vy)
                || float.IsNaN(vz) || float.IsInfinity(vz))
            {
                outX = 0.5f;
                outY = minY;
                clampedToEdge = true;
                return;
            }

            bool behind = vz < 0f;
            bool inBounds = !behind && vx >= minX && vx <= maxX && vy >= minY && vy <= maxY;
            if (inBounds)
            {
                outX = vx;
                outY = vy;
                clampedToEdge = false;
                return;
            }

            clampedToEdge = true;
            float dx = vx - 0.5f;
            float dy = vy - 0.5f;
            if (behind)
            {
                dx = -dx;
                dy = -dy;
            }

            if (Math.Abs(dx) < 0.0001f && Math.Abs(dy) < 0.0001f)
            {
                outX = 0.5f;
                outY = minY;
                return;
            }

            float halfW = 0.5f - minX;
            float halfH = 0.5f - minY;
            float scaleX = Math.Abs(dx) > 0.0001f ? halfW / Math.Abs(dx) : float.MaxValue;
            float scaleY = Math.Abs(dy) > 0.0001f ? halfH / Math.Abs(dy) : float.MaxValue;
            float scale = Math.Min(scaleX, scaleY);

            outX = Math.Max(minX, Math.Min(maxX, 0.5f + dx * scale));
            outY = Math.Max(minY, Math.Min(maxY, 0.5f + dy * scale));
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

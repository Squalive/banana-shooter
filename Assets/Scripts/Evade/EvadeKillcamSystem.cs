using System;

namespace Evade
{
    public struct EvadeKillcamChaserSample
    {
        public ushort ChaserId;
        public byte VariantIndex;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float FwdX;
        public float FwdY;
        public float FwdZ;
    }

    public struct EvadeKillcamFrameMeta
    {
        public double Timestamp;
        public float LocalPlayerX;
        public float LocalPlayerY;
        public float LocalPlayerZ;
        public float LocalLookX;
        public float LocalLookZ;
        public int ChaserCount;
    }

    public struct EvadeKillcamClipSample
    {
        public double Timestamp;
        public float BotX;
        public float BotY;
        public float BotZ;
        public float BotFwdX;
        public float BotFwdY;
        public float BotFwdZ;
        public float VictimX;
        public float VictimY;
        public float VictimZ;
    }

    /// <summary>
    /// Reusable, pre-allocated killcam clip buffer populated by EvadeKillcamRingBuffer.ExtractClip.
    /// Produces zero heap allocations during recording or playback.
    /// </summary>
    public sealed class EvadeKillcamClip
    {
        private readonly EvadeKillcamClipSample[] _samples;

        public ushort KillerChaserId { get; private set; }
        public byte KillerVariantIndex { get; private set; }
        public int SampleCount { get; private set; }
        public float ApproachDuration { get; private set; }
        public float ImpactHoldDuration { get; private set; }
        public float TotalDuration => ApproachDuration + ImpactHoldDuration;
        public bool IsValid => SampleCount > 0;

        public EvadeKillcamClip(int capacity = EvadeKillcamRingBuffer.FrameCapacity)
        {
            _samples = new EvadeKillcamClipSample[Math.Max(8, capacity)];
        }

        public void Clear()
        {
            KillerChaserId = 0;
            KillerVariantIndex = 0;
            SampleCount = 0;
            ApproachDuration = 0f;
            ImpactHoldDuration = 0f;
        }

        internal void BeginPopulate(ushort killerChaserId, byte killerVariantIndex)
        {
            KillerChaserId = killerChaserId;
            KillerVariantIndex = killerVariantIndex;
            SampleCount = 0;
            ApproachDuration = 0f;
            ImpactHoldDuration = EvadeKillcamController.DefaultImpactHoldSeconds;
        }

        internal void AppendSample(in EvadeKillcamClipSample sample)
        {
            if (SampleCount < _samples.Length)
            {
                _samples[SampleCount++] = sample;
            }
        }

        internal void FinalizeClip(float maxApproachSeconds, float impactHoldSeconds)
        {
            if (SampleCount <= 0)
            {
                ApproachDuration = 0f;
                ImpactHoldDuration = 0f;
                return;
            }

            double rawSpan = SampleCount > 1
                ? _samples[SampleCount - 1].Timestamp - _samples[0].Timestamp
                : 0.35;
            float span = (float)Math.Max(0.35, Math.Min(maxApproachSeconds, rawSpan));
            ApproachDuration = span;
            ImpactHoldDuration = Math.Max(0.25f, impactHoldSeconds);
        }

        public void Evaluate(
            float playbackElapsed,
            out EvadeKillcamClipSample sample,
            out float normalizedApproach,
            out bool isImpactPhase,
            out float impactProgress)
        {
            if (SampleCount <= 0)
            {
                sample = default;
                normalizedApproach = 0f;
                isImpactPhase = false;
                impactProgress = 0f;
                return;
            }

            float safeElapsed = (!float.IsNaN(playbackElapsed) && !float.IsInfinity(playbackElapsed) && playbackElapsed > 0f)
                ? playbackElapsed
                : 0f;

            if (SampleCount == 1 || safeElapsed >= ApproachDuration)
            {
                sample = _samples[SampleCount - 1];
                normalizedApproach = 1f;
                isImpactPhase = safeElapsed >= ApproachDuration;
                impactProgress = isImpactPhase && ImpactHoldDuration > 0.0001f
                    ? Clamp01((safeElapsed - ApproachDuration) / ImpactHoldDuration)
                    : 0f;
                return;
            }

            normalizedApproach = ApproachDuration > 0.0001f ? Clamp01(safeElapsed / ApproachDuration) : 1f;
            isImpactPhase = false;
            impactProgress = 0f;

            double startTime = _samples[0].Timestamp;
            double endTime = _samples[SampleCount - 1].Timestamp;
            double targetTime = startTime + (endTime - startTime) * normalizedApproach;

            int upper = SampleCount - 1;
            int lower = 0;
            while (lower + 1 < upper)
            {
                int mid = (lower + upper) >> 1;
                if (_samples[mid].Timestamp <= targetTime)
                {
                    lower = mid;
                }
                else
                {
                    upper = mid;
                }
            }

            EvadeKillcamClipSample a = _samples[lower];
            EvadeKillcamClipSample b = _samples[upper];
            double dt = b.Timestamp - a.Timestamp;
            float t = dt > 0.000001 ? Clamp01((float)((targetTime - a.Timestamp) / dt)) : 0f;

            sample = new EvadeKillcamClipSample
            {
                Timestamp = targetTime,
                BotX = Lerp(a.BotX, b.BotX, t),
                BotY = Lerp(a.BotY, b.BotY, t),
                BotZ = Lerp(a.BotZ, b.BotZ, t),
                BotFwdX = Lerp(a.BotFwdX, b.BotFwdX, t),
                BotFwdY = Lerp(a.BotFwdY, b.BotFwdY, t),
                BotFwdZ = Lerp(a.BotFwdZ, b.BotFwdZ, t),
                VictimX = Lerp(a.VictimX, b.VictimX, t),
                VictimY = Lerp(a.VictimY, b.VictimY, t),
                VictimZ = Lerp(a.VictimZ, b.VictimZ, t),
            };
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>
    /// Client-side zero-allocation ring buffer storing ~4 seconds of chaser transforms, variants,
    /// and local player positions at 30 Hz. Requires no extra network messages.
    /// </summary>
    public sealed class EvadeKillcamRingBuffer
    {
        public const float BufferDurationSeconds = 4.0f;
        public const int SampleRateHz = 30;
        public const int FrameCapacity = 128;
        public const int MaxTrackedChasers = 16;
        public const float DefaultMaxKillerDetectDistance = 6.5f;
        private const double MinFrameInterval = 1.0 / SampleRateHz;
        private const double MaxContiguousGapSeconds = 0.75;

        private readonly EvadeKillcamFrameMeta[] _frames = new EvadeKillcamFrameMeta[FrameCapacity];
        private readonly EvadeKillcamChaserSample[] _chasers = new EvadeKillcamChaserSample[FrameCapacity * MaxTrackedChasers];

        private int _head;
        private int _count;

        public int FrameCount => _count;
        public double OldestTimestamp => _count > 0 ? _frames[_head].Timestamp : 0.0;
        public double LatestTimestamp => _count > 0 ? _frames[GetSlot(_count - 1)].Timestamp : 0.0;
        public double BufferedDuration => _count > 1 ? LatestTimestamp - OldestTimestamp : 0.0;

        public void Clear()
        {
            _head = 0;
            _count = 0;
        }

        /// <summary>
        /// Opens a ring-buffer slot for the current frame. Returns -1 when throttled by SampleRateHz
        /// and forceRecord is false (zero allocations).
        /// </summary>
        public int BeginFrame(
            double timestamp,
            float localPlayerX,
            float localPlayerY,
            float localPlayerZ,
            float localLookX,
            float localLookZ,
            bool forceRecord = false)
        {
            if (double.IsNaN(timestamp) || double.IsInfinity(timestamp))
            {
                return -1;
            }

            if (_count > 0)
            {
                double gap = timestamp - LatestTimestamp;
                if (gap < 0.0 || gap > MaxContiguousGapSeconds)
                {
                    Clear();
                }
                else if (gap <= 0.000001)
                {
                    int latestSlot = GetSlot(_count - 1);
                    _frames[latestSlot] = new EvadeKillcamFrameMeta
                    {
                        Timestamp = timestamp,
                        LocalPlayerX = Sanitize(localPlayerX),
                        LocalPlayerY = Sanitize(localPlayerY),
                        LocalPlayerZ = Sanitize(localPlayerZ),
                        LocalLookX = Sanitize(localLookX),
                        LocalLookZ = Sanitize(localLookZ),
                        ChaserCount = 0,
                    };
                    return latestSlot;
                }
                else if (!forceRecord && gap < MinFrameInterval)
                {
                    return -1;
                }
            }

            int slot;
            if (_count == FrameCapacity)
            {
                slot = _head;
                _head = (_head + 1) % FrameCapacity;
            }
            else
            {
                slot = (_head + _count) % FrameCapacity;
                _count++;
            }

            _frames[slot] = new EvadeKillcamFrameMeta
            {
                Timestamp = timestamp,
                LocalPlayerX = Sanitize(localPlayerX),
                LocalPlayerY = Sanitize(localPlayerY),
                LocalPlayerZ = Sanitize(localPlayerZ),
                LocalLookX = Sanitize(localLookX),
                LocalLookZ = Sanitize(localLookZ),
                ChaserCount = 0,
            };

            // Prune frames strictly older than BufferDurationSeconds beyond the latest timestamp
            // while keeping at least 2 frames when available.
            double cutoff = timestamp - BufferDurationSeconds;
            while (_count > 2 && _frames[(_head + 1) % FrameCapacity].Timestamp < cutoff)
            {
                _head = (_head + 1) % FrameCapacity;
                _count--;
            }

            return slot;
        }

        public void AddChaserToFrame(
            int frameSlot,
            ushort chaserId,
            byte variantIndex,
            float posX,
            float posY,
            float posZ,
            float fwdX,
            float fwdY,
            float fwdZ)
        {
            if (frameSlot < 0 || frameSlot >= FrameCapacity)
            {
                return;
            }

            int chaserIdx = _frames[frameSlot].ChaserCount;
            if (chaserIdx >= MaxTrackedChasers)
            {
                return;
            }

            _chasers[(frameSlot * MaxTrackedChasers) + chaserIdx] = new EvadeKillcamChaserSample
            {
                ChaserId = chaserId,
                VariantIndex = variantIndex,
                PosX = Sanitize(posX),
                PosY = Sanitize(posY),
                PosZ = Sanitize(posZ),
                FwdX = Sanitize(fwdX),
                FwdY = Sanitize(fwdY),
                FwdZ = Sanitize(fwdZ),
            };
            _frames[frameSlot].ChaserCount = chaserIdx + 1;
        }

        /// <summary>
        /// Identifies which nextbot downed the local player using only the local ring buffer
        /// (no extra network packets): picks the chaser closest to the victim in the most recent frames.
        /// Returns false if no chaser was within maxContactDistance (e.g. a void fall).
        /// </summary>
        public bool TrySelectKillerChaser(
            out ushort killerChaserId,
            out byte killerVariantIndex,
            float maxContactDistance = DefaultMaxKillerDetectDistance)
        {
            killerChaserId = 0;
            killerVariantIndex = 0;
            if (_count <= 0)
            {
                return false;
            }

            float maxDistSq = maxContactDistance * maxContactDistance;
            float bestDistSq = float.MaxValue;
            bool found = false;

            double latestTime = LatestTimestamp;
            int inspected = 0;
            for (int offset = _count - 1; offset >= 0 && inspected < 8; offset--, inspected++)
            {
                int slot = GetSlot(offset);
                EvadeKillcamFrameMeta meta = _frames[slot];
                if (latestTime - meta.Timestamp > 0.30)
                {
                    break;
                }

                int baseIdx = slot * MaxTrackedChasers;
                for (int c = 0; c < meta.ChaserCount; c++)
                {
                    EvadeKillcamChaserSample cs = _chasers[baseIdx + c];
                    float dx = cs.PosX - meta.LocalPlayerX;
                    float dy = (cs.PosY + 1.5f) - meta.LocalPlayerY;
                    float dz = cs.PosZ - meta.LocalPlayerZ;
                    float distSq = dx * dx + dy * dy + dz * dz;
                    if (distSq <= maxDistSq && distSq < bestDistSq)
                    {
                        bestDistSq = distSq;
                        killerChaserId = cs.ChaserId;
                        killerVariantIndex = cs.VariantIndex;
                        found = true;
                    }
                }

                if (found)
                {
                    break;
                }
            }

            return found;
        }

        /// <summary>
        /// Copies the last maxApproachSeconds of the specified killer chaser + victim positions
        /// into destClip without allocating on the heap.
        /// </summary>
        public bool ExtractClip(
            ushort killerChaserId,
            byte killerVariantIndex,
            float maxApproachSeconds,
            float impactHoldSeconds,
            EvadeKillcamClip destClip)
        {
            if (destClip == null)
            {
                return false;
            }

            destClip.Clear();
            if (_count <= 0 || killerChaserId == 0)
            {
                return false;
            }

            float safeApproach = Math.Max(0.35f, Math.Min(BufferDurationSeconds, maxApproachSeconds));
            double startCutoff = LatestTimestamp - safeApproach;

            destClip.BeginPopulate(killerChaserId, killerVariantIndex);
            for (int i = 0; i < _count; i++)
            {
                int slot = GetSlot(i);
                EvadeKillcamFrameMeta meta = _frames[slot];
                if (meta.Timestamp < startCutoff)
                {
                    continue;
                }

                int baseIdx = slot * MaxTrackedChasers;
                for (int c = 0; c < meta.ChaserCount; c++)
                {
                    EvadeKillcamChaserSample cs = _chasers[baseIdx + c];
                    if (cs.ChaserId == killerChaserId)
                    {
                        destClip.AppendSample(new EvadeKillcamClipSample
                        {
                            Timestamp = meta.Timestamp,
                            BotX = cs.PosX,
                            BotY = cs.PosY,
                            BotZ = cs.PosZ,
                            BotFwdX = cs.FwdX,
                            BotFwdY = cs.FwdY,
                            BotFwdZ = cs.FwdZ,
                            VictimX = meta.LocalPlayerX,
                            VictimY = meta.LocalPlayerY,
                            VictimZ = meta.LocalPlayerZ,
                        });
                        break;
                    }
                }
            }

            destClip.FinalizeClip(safeApproach, impactHoldSeconds);
            return destClip.IsValid;
        }

        private int GetSlot(int logicalIndex)
        {
            return (_head + logicalIndex) % FrameCapacity;
        }

        private static float Sanitize(float v) => (float.IsNaN(v) || float.IsInfinity(v)) ? 0f : v;
    }

    /// <summary>
    /// Pure C# state machine for Nextbot Kill Cam playback:
    /// - Default ON, toggleable OFF.
    /// - Plays ~2.5-3.0s replay (2.0s chase approach + 0.8s impact hold).
    /// - Pauses the victim's downed timer and crawl input during the replay (starts after).
    /// - Ends the replay instantly if a teammate picks up or revives the victim.
    /// - On the 3rd down (elimination), plays the full replay then signals spectate transition.
    /// </summary>
    public sealed class EvadeKillcamController
    {
        public const float DefaultApproachDurationSeconds = 2.0f;
        public const float DefaultImpactHoldSeconds = 0.8f;
        public const string PlayerPrefsKey = "Evade.NextbotKillcamEnabled";

        public bool Enabled { get; set; } = true;
        public bool IsPlaying { get; private set; }
        public bool IsFinalDownReplay { get; private set; }
        public bool PendingSpectateAfterReplay { get; private set; }
        public float PlaybackElapsed { get; private set; }
        public float TotalDuration { get; private set; }
        public float DownedElapsedSeconds { get; private set; }

        public bool CrawlInputLocked => IsPlaying;
        public bool DownedTimerPaused => IsPlaying;

        public void ResetForRound()
        {
            IsPlaying = false;
            IsFinalDownReplay = false;
            PendingSpectateAfterReplay = false;
            PlaybackElapsed = 0f;
            TotalDuration = 0f;
            DownedElapsedSeconds = 0f;
        }

        public bool TryBeginReplay(bool isEliminationDown, float totalClipDuration)
        {
            DownedElapsedSeconds = 0f;
            if (!Enabled || float.IsNaN(totalClipDuration) || float.IsInfinity(totalClipDuration) || totalClipDuration <= 0.1f)
            {
                IsPlaying = false;
                IsFinalDownReplay = false;
                PendingSpectateAfterReplay = isEliminationDown;
                PlaybackElapsed = 0f;
                TotalDuration = 0f;
                return false;
            }

            IsPlaying = true;
            IsFinalDownReplay = isEliminationDown;
            PendingSpectateAfterReplay = false;
            PlaybackElapsed = 0f;
            TotalDuration = totalClipDuration;
            return true;
        }

        public void CancelImmediately()
        {
            IsPlaying = false;
            IsFinalDownReplay = false;
            PendingSpectateAfterReplay = false;
            PlaybackElapsed = 0f;
            TotalDuration = 0f;
        }

        public void Tick(
            float deltaTime,
            bool isStillDowned,
            bool isCarriedByTeammate,
            bool isStandingOrRevived,
            bool roundStopped,
            out bool endedThisTick,
            out bool enterSpectateNow)
        {
            endedThisTick = false;
            enterSpectateNow = false;

            float dt = (!float.IsNaN(deltaTime) && !float.IsInfinity(deltaTime) && deltaTime > 0f) ? deltaTime : 0f;

            if (roundStopped)
            {
                if (IsPlaying)
                {
                    endedThisTick = true;
                }

                CancelImmediately();
                return;
            }

            if (IsPlaying)
            {
                // Teammate pickup or revive ends the replay immediately so the victim can react seamlessly.
                if (isCarriedByTeammate || isStandingOrRevived)
                {
                    IsPlaying = false;
                    IsFinalDownReplay = false;
                    PlaybackElapsed = 0f;
                    TotalDuration = 0f;
                    endedThisTick = true;
                    return;
                }

                if (!IsFinalDownReplay && !isStillDowned)
                {
                    IsPlaying = false;
                    PlaybackElapsed = 0f;
                    TotalDuration = 0f;
                    endedThisTick = true;
                    return;
                }

                PlaybackElapsed += dt;
                if (PlaybackElapsed >= TotalDuration)
                {
                    bool wasFinal = IsFinalDownReplay;
                    IsPlaying = false;
                    IsFinalDownReplay = false;
                    PlaybackElapsed = TotalDuration;
                    endedThisTick = true;
                    enterSpectateNow = wasFinal;
                }

                return;
            }

            // Replay is not active: downed timer runs normally once standing -> downed replay finishes or cancels.
            if (isStillDowned)
            {
                DownedElapsedSeconds += dt;
            }
            else if (isStandingOrRevived)
            {
                DownedElapsedSeconds = 0f;
            }
        }
    }

    /// <summary>
    /// Pure C# camera framing and nextbot display-name formatting helpers for Evade Kill Cams.
    /// </summary>
    public static class EvadeKillcamMath
    {
        public static void ComputeChaseCameraPose(
            in EvadeKillcamClipSample sample,
            float normalizedApproach,
            bool isImpactPhase,
            float impactProgress,
            out float camX,
            out float camY,
            out float camZ,
            out float lookX,
            out float lookY,
            out float lookZ)
        {
            float dx = sample.VictimX - sample.BotX;
            float dz = sample.VictimZ - sample.BotZ;
            float distSq = dx * dx + dz * dz;

            float dirX;
            float dirZ;
            if (distSq > 0.0004f)
            {
                float inv = 1f / (float)Math.Sqrt(distSq);
                dirX = dx * inv;
                dirZ = dz * inv;
            }
            else
            {
                float fwdLenSq = sample.BotFwdX * sample.BotFwdX + sample.BotFwdZ * sample.BotFwdZ;
                if (fwdLenSq > 0.0004f)
                {
                    float inv = 1f / (float)Math.Sqrt(fwdLenSq);
                    dirX = sample.BotFwdX * inv;
                    dirZ = sample.BotFwdZ * inv;
                }
                else
                {
                    dirX = 0f;
                    dirZ = 1f;
                }
            }

            float rightX = dirZ;
            float rightZ = -dirX;

            if (isImpactPhase)
            {
                // At contact, frame directly into the giant nextbot picture so it fills the camera.
                float zoom = SmoothStep01(impactProgress);
                float frontDist = 2.35f - 0.75f * zoom;
                camX = sample.BotX + dirX * frontDist;
                camY = sample.BotY + 2.40f;
                camZ = sample.BotZ + dirZ * frontDist;
                lookX = sample.BotX;
                lookY = sample.BotY + 2.45f;
                lookZ = sample.BotZ;
                return;
            }

            float approach = SmoothStep01(normalizedApproach);
            float behindDist = 4.8f - 1.9f * approach;
            float heightAboveBot = 3.5f - 0.65f * approach;
            float shoulderRight = 0.85f * (1f - 0.35f * approach);

            camX = sample.BotX - dirX * behindDist + rightX * shoulderRight;
            camY = sample.BotY + heightAboveBot;
            camZ = sample.BotZ - dirZ * behindDist + rightZ * shoulderRight;

            // Smoothly pull focus from the charging nextbot onto the closing gap to the victim.
            float focusVictim = 0.35f + 0.45f * approach;
            lookX = sample.BotX + (sample.VictimX - sample.BotX) * focusVictim;
            lookY = (sample.BotY + 2.30f) + ((sample.VictimY + 0.15f) - (sample.BotY + 2.30f)) * focusVictim;
            lookZ = sample.BotZ + (sample.VictimZ - sample.BotZ) * focusVictim;
        }

        public static string FormatNextbotDisplayName(string rawAssetName, byte variantIndex)
        {
            if (string.IsNullOrWhiteSpace(rawAssetName))
            {
                return $"NEXTBOT #{variantIndex + 1}";
            }

            string stem = rawAssetName.Trim();
            int doubleUnderscore = stem.IndexOf("__", StringComparison.Ordinal);
            if (doubleUnderscore > 0)
            {
                stem = stem.Substring(0, doubleUnderscore);
            }

            int firstUnderscore = stem.IndexOf('_');
            if (firstUnderscore > 0 && IsAllDigits(stem, firstUnderscore))
            {
                stem = stem.Substring(firstUnderscore + 1);
            }

            stem = stem.Replace('_', ' ').Trim();
            if (string.IsNullOrEmpty(stem))
            {
                return $"NEXTBOT #{variantIndex + 1}";
            }

            return stem.ToUpperInvariant();
        }

        private static bool IsAllDigits(string s, int length)
        {
            for (int i = 0; i < length; i++)
            {
                char ch = s[i];
                if (ch < '0' || ch > '9')
                {
                    return false;
                }
            }

            return length > 0;
        }

        private static float SmoothStep01(float x)
        {
            if (x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            return x * x * (3f - 2f * x);
        }
    }
}

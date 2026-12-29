using System;

namespace Evade
{
    /// <summary>
    /// Pure C# quantization, motion-flag packing, and client-side snapshot extrapolation
    /// with short error-correction blending for Evade nextbot chasers.
    /// Eliminates the ~1.07m steady-state visual lag caused by raw exponential lerping.
    /// </summary>
    public static class EvadeChaserSyncMath
    {
        public const float VelocityQuantScale = 100f;
        public const float MaxQuantizableVelocity = 327.67f;

        /// <summary>
        /// Wire layout for <c>EvadeSyncOpcode.ChaserPositions</c>:
        /// 2-byte message ID + 1-byte opcode + 1-byte count + 21 bytes per chaser
        /// (2B ChaserId + 12B Vector3 position + 6B quantized velocity + 1B flags).
        /// Riptide default <c>Message.MaxPayloadSize</c> is 1225 bytes.
        /// </summary>
        public const int ChaserPositionsHeaderBytes = 4;
        public const int ChaserPositionEntryBytes = 21;
        public const int RiptideDefaultMaxPayloadBytes = 1225;
        public const int MaxChasersPerPositionPacket = 48;

        public static int ComputeChaserPositionsPayloadBytes(int chaserCount)
        {
            if (chaserCount <= 0)
            {
                return ChaserPositionsHeaderBytes;
            }

            return ChaserPositionsHeaderBytes + (chaserCount * ChaserPositionEntryBytes);
        }

        private const byte StateMask = 0x03;
        private const byte ClimbingFlag = 0x04;
        private const byte DroppingFlag = 0x08;

        public static short QuantizeVelocityComponent(float metersPerSecond)
        {
            if (float.IsNaN(metersPerSecond) || float.IsInfinity(metersPerSecond))
            {
                return 0;
            }

            float clamped = metersPerSecond;
            if (clamped > MaxQuantizableVelocity)
            {
                clamped = MaxQuantizableVelocity;
            }
            else if (clamped < -MaxQuantizableVelocity)
            {
                clamped = -MaxQuantizableVelocity;
            }

            int scaled = (int)Math.Round(clamped * VelocityQuantScale);
            if (scaled > short.MaxValue)
            {
                return short.MaxValue;
            }

            if (scaled < short.MinValue)
            {
                return short.MinValue;
            }

            return (short)scaled;
        }

        public static float DequantizeVelocityComponent(short quantized)
        {
            return quantized / VelocityQuantScale;
        }

        public static byte PackStateAndFlags(EvadeChaserState state, bool isClimbing, bool isDropping)
        {
            byte packed = (byte)((byte)state & StateMask);
            if (isClimbing)
            {
                packed |= ClimbingFlag;
            }

            if (isDropping)
            {
                packed |= DroppingFlag;
            }

            return packed;
        }

        public static void UnpackStateAndFlags(
            byte packed,
            out EvadeChaserState state,
            out bool isClimbing,
            out bool isDropping)
        {
            byte rawState = (byte)(packed & StateMask);
            state = rawState <= (byte)EvadeChaserState.Staggered
                ? (EvadeChaserState)rawState
                : EvadeChaserState.Wander;
            isClimbing = (packed & ClimbingFlag) != 0;
            isDropping = (packed & DroppingFlag) != 0;
        }
    }

    /// <summary>
    /// Client-side chaser position predictor: renders at the latest server snapshot extrapolated
    /// by (time since snapshot + estimated one-way latency), clamped to MaxExtrapolationSeconds (~0.15s),
    /// with a short exponential error-correction blend to absorb turns, bumps, and latency jitter.
    /// </summary>
    public sealed class EvadeChaserClientPredictor
    {
        public const float MaxExtrapolationSeconds = 0.15f;
        public const float ErrorCorrectionDecayRate = 18.0f;
        public const float TeleportSnapDistance = 10.0f;

        private float _snapX;
        private float _snapY;
        private float _snapZ;
        private float _velX;
        private float _velY;
        private float _velZ;
        private EvadeChaserState _state = EvadeChaserState.Wander;
        private bool _isClimbing;
        private bool _isDropping;
        private float _timeSinceSnapshot;
        private float _oneWayLatency;

        private float _errX;
        private float _errY;
        private float _errZ;

        public float RenderedX { get; private set; }
        public float RenderedY { get; private set; }
        public float RenderedZ { get; private set; }
        public float LastServerX => _snapX;
        public float LastServerY => _snapY;
        public float LastServerZ => _snapZ;
        public bool IsClimbing => _isClimbing;
        public bool IsDropping => _isDropping;

        public void Reset(float x, float y, float z)
        {
            _snapX = Sanitize(x);
            _snapY = Sanitize(y);
            _snapZ = Sanitize(z);
            _velX = 0f;
            _velY = 0f;
            _velZ = 0f;
            _state = EvadeChaserState.Wander;
            _isClimbing = false;
            _isDropping = false;
            _timeSinceSnapshot = 0f;
            _oneWayLatency = 0f;
            _errX = 0f;
            _errY = 0f;
            _errZ = 0f;
            RenderedX = _snapX;
            RenderedY = _snapY;
            RenderedZ = _snapZ;
        }

        public void ApplySnapshot(
            float snapX,
            float snapY,
            float snapZ,
            float velX,
            float velY,
            float velZ,
            EvadeChaserState state,
            bool isClimbing,
            bool isDropping,
            float oneWayLatencySeconds)
        {
            float prevRenderX = RenderedX;
            float prevRenderY = RenderedY;
            float prevRenderZ = RenderedZ;

            _snapX = Sanitize(snapX);
            _snapY = Sanitize(snapY);
            _snapZ = Sanitize(snapZ);
            _velX = Sanitize(velX);
            _velY = Sanitize(velY);
            _velZ = Sanitize(velZ);
            _state = state;
            _isClimbing = isClimbing;
            _isDropping = isDropping;
            _timeSinceSnapshot = 0f;
            _oneWayLatency = Clamp(Sanitize(oneWayLatencySeconds), 0f, MaxExtrapolationSeconds);

            EvaluateExtrapolated(0f, out float targetX, out float targetY, out float targetZ);

            float dx = prevRenderX - targetX;
            float dy = prevRenderY - targetY;
            float dz = prevRenderZ - targetZ;
            float distSq = dx * dx + dy * dy + dz * dz;
            if (distSq > TeleportSnapDistance * TeleportSnapDistance)
            {
                _errX = 0f;
                _errY = 0f;
                _errZ = 0f;
                RenderedX = targetX;
                RenderedY = targetY;
                RenderedZ = targetZ;
            }
            else
            {
                // Keep rendered position continuous on snapshot arrival and blend out residual error quickly.
                _errX = dx;
                _errY = dy;
                _errZ = dz;
            }
        }

        public void Step(float deltaTime, out float renderX, out float renderY, out float renderZ)
        {
            float dt = (!float.IsNaN(deltaTime) && !float.IsInfinity(deltaTime) && deltaTime > 0f)
                ? deltaTime
                : 0f;

            _timeSinceSnapshot += dt;
            if (dt > 0f)
            {
                float decay = (float)Math.Exp(-ErrorCorrectionDecayRate * dt);
                _errX *= decay;
                _errY *= decay;
                _errZ *= decay;
                if (Math.Abs(_errX) < 0.0005f) _errX = 0f;
                if (Math.Abs(_errY) < 0.0005f) _errY = 0f;
                if (Math.Abs(_errZ) < 0.0005f) _errZ = 0f;
            }

            EvaluateExtrapolated(_timeSinceSnapshot, out float baseX, out float baseY, out float baseZ);
            RenderedX = baseX + _errX;
            RenderedY = baseY + _errY;
            RenderedZ = baseZ + _errZ;

            renderX = RenderedX;
            renderY = RenderedY;
            renderZ = RenderedZ;
        }

        private void EvaluateExtrapolated(float elapsedSinceSnapshot, out float outX, out float outY, out float outZ)
        {
            if (_state == EvadeChaserState.Staggered)
            {
                outX = _snapX;
                outY = _snapY;
                outZ = _snapZ;
                return;
            }

            float lead = Clamp(elapsedSinceSnapshot + _oneWayLatency, 0f, MaxExtrapolationSeconds);
            outX = _snapX + _velX * lead;
            outZ = _snapZ + _velZ * lead;

            if (_isDropping)
            {
                outY = _snapY + (_velY * lead) - (0.5f * EvadeChaserBrain.DropGravity * lead * lead);
            }
            else if (_isClimbing)
            {
                outY = _snapY + _velY * lead;
            }
            else
            {
                // Grounded motion on slopes/ramps extrapolates Y cleanly without vertical overshoot.
                outY = _snapY + _velY * lead;
            }
        }

        private static float Sanitize(float value)
        {
            return (float.IsNaN(value) || float.IsInfinity(value)) ? 0f : value;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}

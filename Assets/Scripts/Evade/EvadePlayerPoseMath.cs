using System;

namespace Evade
{
    public enum EvadePlayerVisualPose : byte
    {
        Standing = 0,
        DownedProne = 1,
        CarriedShoulder = 2,
        RevivingKneel = 3,
    }

    public struct EvadeVec3
    {
        public float X;
        public float Y;
        public float Z;

        public EvadeVec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    public struct EvadeProceduralBonePose
    {
        public EvadeVec3 ModelLocalOffset;
        public EvadeVec3 ModelLocalEuler;
        public EvadeVec3 SpineEuler;
        public EvadeVec3 ChestEuler;
        public EvadeVec3 NeckEuler;
        public EvadeVec3 UpperArmLEuler;
        public EvadeVec3 LowerArmLEuler;
        public EvadeVec3 UpperArmREuler;
        public EvadeVec3 LowerArmREuler;
        public EvadeVec3 UpperLegLEuler;
        public EvadeVec3 LowerLegLEuler;
        public EvadeVec3 UpperLegREuler;
        public EvadeVec3 LowerLegREuler;
    }

    /// <summary>
    /// Smoothly blended per-player animation weights for Evade's Downed/Crawl,
    /// Carried-over-shoulder, and Revive-kneel visuals (~0.25s blend in/out).
    /// </summary>
    public sealed class EvadePoseBlendState
    {
        public float ProneWeight { get; private set; }
        public float CarryWeight { get; private set; }
        public float ReviveWeight { get; private set; }
        public float CarryingArmWeight { get; private set; }
        public float CrawlPhase { get; private set; }
        public float CrawlAmplitude { get; private set; }
        public float ReviveWorkPhase { get; private set; }

        public bool HasAnyActiveWeight =>
            ProneWeight > 0.0005f
            || CarryWeight > 0.0005f
            || ReviveWeight > 0.0005f
            || CarryingArmWeight > 0.0005f;

        public void ResetImmediate()
        {
            ProneWeight = 0f;
            CarryWeight = 0f;
            ReviveWeight = 0f;
            CarryingArmWeight = 0f;
            CrawlPhase = 0f;
            CrawlAmplitude = 0f;
            ReviveWorkPhase = 0f;
        }

        public void Step(
            EvadePlayerVisualPose targetPose,
            bool isCarryingTeammate,
            float horizontalSpeed,
            float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f)
            {
                return;
            }

            float safeSpeed = (!float.IsNaN(horizontalSpeed) && !float.IsInfinity(horizontalSpeed) && horizontalSpeed > 0f)
                ? horizontalSpeed
                : 0f;
            float step = deltaTime / EvadePlayerPoseMath.PoseBlendDurationSeconds;

            float wantProne = targetPose == EvadePlayerVisualPose.DownedProne ? 1f : 0f;
            float wantCarry = targetPose == EvadePlayerVisualPose.CarriedShoulder ? 1f : 0f;
            float wantRevive = targetPose == EvadePlayerVisualPose.RevivingKneel ? 1f : 0f;
            float wantCarryArm = (targetPose == EvadePlayerVisualPose.Standing && isCarryingTeammate) ? 1f : 0f;

            ProneWeight = MoveTowards(ProneWeight, wantProne, step);
            CarryWeight = MoveTowards(CarryWeight, wantCarry, step);
            ReviveWeight = MoveTowards(ReviveWeight, wantRevive, step);
            CarryingArmWeight = MoveTowards(CarryingArmWeight, wantCarryArm, step);

            float targetCrawlAmp = (targetPose == EvadePlayerVisualPose.DownedProne && safeSpeed > 0.15f)
                ? Math.Min(1f, safeSpeed / 3.0f)
                : 0f;
            CrawlAmplitude = MoveTowards(CrawlAmplitude, targetCrawlAmp, deltaTime * 5.5f);
            if (CrawlAmplitude > 0.001f)
            {
                float phaseRate = Math.Max(2.8f, safeSpeed * 2.4f);
                CrawlPhase += deltaTime * phaseRate;
                if (CrawlPhase > (float)(Math.PI * 200.0))
                {
                    CrawlPhase -= (float)(Math.PI * 200.0);
                }
            }

            if (ReviveWeight > 0.001f)
            {
                ReviveWorkPhase += deltaTime * 5.5f;
                if (ReviveWorkPhase > (float)(Math.PI * 200.0))
                {
                    ReviveWorkPhase -= (float)(Math.PI * 200.0);
                }
            }
            else
            {
                ReviveWorkPhase = 0f;
            }
        }

        private static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta)
            {
                return target;
            }

            return current + Math.Sign(target - current) * maxDelta;
        }
    }

    /// <summary>
    /// Pure C# pose, blend, and camera math for Evade's Downed/Crawl, Carry-over-shoulder,
    /// and Revive-kneel visuals. Shared by Unity runtime and RegressionTests.
    /// </summary>
    public static class EvadePlayerPoseMath
    {
        public const float PoseBlendDurationSeconds = 0.25f;

        // First-person local camera targets
        public const float DownedCameraEyeHeightAboveFloor = 0.50f;
        public const float DownedCameraBaseRollDegrees = 7.5f;
        public const float DownedCameraCrawlSwayRollDegrees = 2.5f;
        public const float CarriedCameraRollDegrees = -9.0f;
        public const float RevivingCameraDropMeters = -0.85f;

        // Remote prone / crawl model offsets (model pivot sits at player feet, y = -1.44 below capsule center)
        public const float PronePitchDegrees = 82.0f;
        public const float ProneLocalOffsetY = 0.26f;
        public const float ProneLocalOffsetZ = -1.05f;

        // Remote fireman-carry anchor relative to carrier Player transform (capsule center = floorY + 1.50m).
        // Model pivot is at the carried player's feet; CarryDrapedPitchDegrees (-105 deg) drapes legs in front
        // of the carrier's right shoulder while the torso and head hang cleanly down the carrier's back,
        // lowered well below the carrier's eye level (+1.17m above capsule center) with zero camera clipping.
        public const float CarryShoulderRightOffset = 0.46f;
        public const float CarryShoulderUpOffset = 0.28f;
        public const float CarryShoulderForwardOffset = -0.08f;
        public const float CarryDrapedFeetForwardOffset = 0.50f;
        public const float CarryDrapedPitchDegrees = -105.0f;
        public const float CarryDrapedRollDegrees = 10.0f;

        // Carried player first-person shoulder camera offset relative to carrier capsule center
        public const float CarryCameraRightOffset = 0.45f;
        public const float CarryCameraUpOffset = 0.72f;
        public const float CarryCameraForwardOffset = -0.25f;

        // Remote reviver kneeling drop
        public const float ReviveKneelOffsetY = -0.55f;

        public static EvadePlayerVisualPose ResolveTargetPose(
            EvadeSurvivalStatus status,
            ushort carriedByPlayerId,
            ushort revivingTargetId)
        {
            if (status == EvadeSurvivalStatus.Downed)
            {
                return carriedByPlayerId != 0
                    ? EvadePlayerVisualPose.CarriedShoulder
                    : EvadePlayerVisualPose.DownedProne;
            }

            if (status == EvadeSurvivalStatus.Standing && revivingTargetId != 0)
            {
                return EvadePlayerVisualPose.RevivingKneel;
            }

            return EvadePlayerVisualPose.Standing;
        }

        /// <summary>
        /// Returns true only when the local player is actively carrying targetPlayerId so the carried
        /// body switches to ShadowsOnly for the local carrier (keeping their screen clear) while
        /// third-party observers still see the full fireman carry. Immediately returns false on
        /// set-down, revive, death/elimination, carrier-downed drop, spectating, or round end.
        /// </summary>
        public static bool ShouldHideCarriedBodyFromLocalCarrier(
            ushort localPlayerId,
            ushort targetPlayerId,
            EvadeSurvivalStatus targetStatus,
            ushort targetCarriedByPlayerId,
            bool roundStopped,
            bool targetDeadOrSpectating,
            bool localDeadOrSpectating)
        {
            if (roundStopped || targetDeadOrSpectating || localDeadOrSpectating)
            {
                return false;
            }

            if (localPlayerId == 0 || targetPlayerId == 0 || targetPlayerId == localPlayerId)
            {
                return false;
            }

            return targetStatus == EvadeSurvivalStatus.Downed
                && targetCarriedByPlayerId == localPlayerId;
        }

        /// <summary>
        /// Computes carried player's feet pivot and mid-torso/head positions in carrier-local space
        /// (relative to carrier capsule center = floorY + 1.50m, +X right, +Y up, +Z forward).
        /// </summary>
        public static void ComputeFiremanCarryLocalPoints(
            out EvadeVec3 feetLocal,
            out EvadeVec3 torsoLocal,
            out EvadeVec3 headLocal)
        {
            float feetRight = CarryShoulderRightOffset;
            float feetUp = CarryShoulderUpOffset;
            float feetFwd = CarryShoulderForwardOffset + CarryDrapedFeetForwardOffset;
            feetLocal = new EvadeVec3(feetRight, feetUp, feetFwd);

            // In Unity left-handed coords, Quaternion.Euler(pitchX, 0, 0) maps local +Y (feet->head)
            // to (0, cos(pitch), sin(pitch)).
            double pitchRad = CarryDrapedPitchDegrees * (Math.PI / 180.0);
            float axisY = (float)Math.Cos(pitchRad);
            float axisZ = (float)Math.Sin(pitchRad);

            const float torsoLengthFromFeet = 1.15f;
            const float headLengthFromFeet = 1.70f;
            torsoLocal = new EvadeVec3(feetRight, feetUp + axisY * torsoLengthFromFeet, feetFwd + axisZ * torsoLengthFromFeet);
            headLocal = new EvadeVec3(feetRight, feetUp + axisY * headLengthFromFeet, feetFwd + axisZ * headLengthFromFeet);
        }

        /// <summary>
        /// Computes the vertical camera offset needed to bring the local player's first-person
        /// camera down to ~0.50m above the floor without ever clipping beneath the floor.
        /// </summary>
        public static float ComputeDownedCameraOffsetY(float headWorldY, float floorWorldY)
        {
            if (float.IsNaN(headWorldY) || float.IsInfinity(headWorldY)
                || float.IsNaN(floorWorldY) || float.IsInfinity(floorWorldY))
            {
                return -2.15f;
            }

            float desiredEyeY = floorWorldY + DownedCameraEyeHeightAboveFloor;
            float offset = desiredEyeY - headWorldY;
            if (offset > 0f)
            {
                return 0f;
            }

            if (offset < -2.35f)
            {
                return -2.35f;
            }

            return offset;
        }

        public static void ComputeLocalCameraPose(
            EvadePoseBlendState state,
            float headWorldY,
            float floorWorldY,
            out float offsetY,
            out float rollDegrees,
            out float carryWorldBlend)
        {
            offsetY = 0f;
            rollDegrees = 0f;
            carryWorldBlend = 0f;
            if (state == null)
            {
                return;
            }

            float proneW = SmoothStep01(state.ProneWeight);
            float carryW = SmoothStep01(state.CarryWeight);
            float reviveW = SmoothStep01(state.ReviveWeight);

            float downedOffsetY = ComputeDownedCameraOffsetY(headWorldY, floorWorldY);
            float crawlBobY = (float)Math.Abs(Math.Sin(state.CrawlPhase)) * 0.045f * state.CrawlAmplitude;
            float crawlSwayRoll = (float)Math.Sin(state.CrawlPhase) * DownedCameraCrawlSwayRollDegrees * state.CrawlAmplitude;

            offsetY = (downedOffsetY + crawlBobY) * proneW + (RevivingCameraDropMeters * reviveW);
            rollDegrees = (DownedCameraBaseRollDegrees + crawlSwayRoll) * proneW + (CarriedCameraRollDegrees * carryW);
            carryWorldBlend = carryW;
        }

        public static EvadeProceduralBonePose ComputeBonePose(EvadePoseBlendState state)
        {
            EvadeProceduralBonePose pose = default;
            if (state == null || !state.HasAnyActiveWeight)
            {
                return pose;
            }

            float proneW = SmoothStep01(state.ProneWeight);
            float carryW = SmoothStep01(state.CarryWeight);
            float reviveW = SmoothStep01(state.ReviveWeight);
            float carryArmW = SmoothStep01(state.CarryingArmWeight);

            float crawlSin = (float)Math.Sin(state.CrawlPhase) * state.CrawlAmplitude;
            float crawlCos = (float)Math.Cos(state.CrawlPhase) * state.CrawlAmplitude;
            float crawlAbs = (float)Math.Abs(crawlSin);
            float reviveWork = (float)Math.Sin(state.ReviveWorkPhase);

            // Model root offset & rotation (for Prone and Revive; Carried uses world-space shoulder anchor)
            pose.ModelLocalOffset = new EvadeVec3(
                0f,
                (ProneLocalOffsetY + 0.04f * crawlAbs) * proneW + (ReviveKneelOffsetY * reviveW),
                ProneLocalOffsetZ * proneW);

            pose.ModelLocalEuler = new EvadeVec3(
                PronePitchDegrees * proneW,
                0f,
                (7.0f * crawlSin) * proneW);

            // Spine / Chest / Neck
            pose.SpineEuler = new EvadeVec3(
                (-12.0f * proneW) + (32.0f * carryW) + (30.0f * reviveW),
                (6.0f * crawlSin) * proneW,
                0f);

            pose.ChestEuler = new EvadeVec3(
                (-10.0f * proneW) + (18.0f * carryW) + (18.0f * reviveW),
                0f,
                0f);

            pose.NeckEuler = new EvadeVec3(
                (-38.0f * proneW) + (12.0f * carryW) + (-14.0f * reviveW),
                0f,
                0f);

            // Arms: prone crawl pull, relaxed dangle while carried, reaching forward while reviving, or right-arm brace when carrying
            pose.UpperArmLEuler = new EvadeVec3(
                ((-58.0f + 32.0f * crawlSin) * proneW) + (34.0f * carryW) + ((46.0f + 5.0f * reviveWork) * reviveW),
                0f,
                (-12.0f * proneW) + (-10.0f * reviveW));

            pose.LowerArmLEuler = new EvadeVec3(
                ((-52.0f - 18.0f * crawlCos) * proneW) + (15.0f * carryW) + ((-32.0f - 6.0f * reviveWork) * reviveW),
                0f,
                0f);

            pose.UpperArmREuler = new EvadeVec3(
                ((-58.0f - 32.0f * crawlSin) * proneW) + (34.0f * carryW) + ((46.0f - 5.0f * reviveWork) * reviveW) + (-52.0f * carryArmW),
                0f,
                (12.0f * proneW) + (10.0f * reviveW) + (22.0f * carryArmW));

            pose.LowerArmREuler = new EvadeVec3(
                ((-52.0f + 18.0f * crawlCos) * proneW) + (15.0f * carryW) + ((-32.0f + 6.0f * reviveWork) * reviveW) + (-68.0f * carryArmW),
                0f,
                0f);

            // Legs: alternating crawl kicks when prone, relaxed bend over carrier's chest, one-knee crouch when reviving
            pose.UpperLegLEuler = new EvadeVec3(
                ((-8.0f - 18.0f * crawlSin) * proneW) + (26.0f * carryW) + (-62.0f * reviveW),
                0f,
                0f);

            pose.LowerLegLEuler = new EvadeVec3(
                ((20.0f + 14.0f * crawlAbs) * proneW) + (28.0f * carryW) + (74.0f * reviveW),
                0f,
                0f);

            pose.UpperLegREuler = new EvadeVec3(
                ((-8.0f + 18.0f * crawlSin) * proneW) + (26.0f * carryW) + (-22.0f * reviveW),
                0f,
                0f);

            pose.LowerLegREuler = new EvadeVec3(
                ((20.0f + 14.0f * (1f - crawlAbs)) * proneW) + (28.0f * carryW) + (86.0f * reviveW),
                0f,
                0f);

            return pose;
        }

        public static float SmoothStep01(float t)
        {
            if (float.IsNaN(t) || float.IsInfinity(t) || t <= 0f)
            {
                return 0f;
            }

            if (t >= 1f)
            {
                return 1f;
            }

            return t * t * (3f - 2f * t);
        }
    }
}

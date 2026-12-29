using System.Collections.Generic;
using Multiplayer;
using Multiplayer.Entity.Client;
using PlayerCameraController;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Scripting;

namespace Evade
{
    /// <summary>
    /// Client-side procedural animation and first-person camera controller for Evade's
    /// Downed/Crawl, Carry-over-shoulder, and Revive-kneel visuals.
    /// Runs at execution order +250 so LateUpdate always layers cleanly after Animator
    /// and ClientPlayer.LateUpdate without modifying prefabs or scene assets.
    /// </summary>
    [Preserve]
    [DefaultExecutionOrder(250)]
    public sealed class EvadePlayerPoseController : MonoBehaviour
    {
        private sealed class PlayerPoseRig
        {
            public ClientPlayer Client;
            public Transform ModelTransform;
            public Vector3 BaselineModelLocalPos;
            public Quaternion BaselineModelLocalRot;
            public Vector3 LastWorldPos;
            public bool HasLastWorldPos;
            public float SmoothedHorizSpeed;
            public float CarryStridePhase;
            public float ReviveFaceYawOffset;
            public bool HasAppliedPose;

            public Transform Spine;
            public Transform Chest;
            public Transform Neck;
            public Transform UpperArmL;
            public Transform LowerArmL;
            public Transform UpperArmR;
            public Transform LowerArmR;
            public Transform UpperLegL;
            public Transform LowerLegL;
            public Transform UpperLegR;
            public Transform LowerLegR;

            public Renderer[] CachedRenderers;
            public ShadowCastingMode[] BaselineShadowModes;
            public bool IsShadowsOnlyApplied;

            public readonly EvadePoseBlendState Blend = new EvadePoseBlendState();
        }

        private static int _cameraBlockMask = -1;

        private readonly Dictionary<ushort, PlayerPoseRig> _rigs = new Dictionary<ushort, PlayerPoseRig>();
        private readonly List<ushort> _staleIdsScratch = new List<ushort>(16);
        private readonly EvadePoseBlendState _localCameraBlend = new EvadePoseBlendState();

        private IReadOnlyDictionary<ushort, EvadeClientPlayerStatus> _statuses;
        private bool _roundStopped;
        private Vector3 _lastLocalWorldPos;
        private bool _hasLastLocalWorldPos;
        private float _localSmoothedHorizSpeed;
        private float _localCarryStridePhase;
        private Vector3 _lastValidCarryCamPos;
        private bool _hasLastValidCarryCamPos;

        public void BindStatuses(IReadOnlyDictionary<ushort, EvadeClientPlayerStatus> statuses)
        {
            _statuses = statuses;
        }

        public void SetRoundStopped(bool stopped)
        {
            if (_roundStopped == stopped)
            {
                return;
            }

            _roundStopped = stopped;
            if (stopped)
            {
                ResetAllImmediate();
            }
        }

        public void ClearPlayer(ushort playerId)
        {
            if (_rigs.TryGetValue(playerId, out PlayerPoseRig rig))
            {
                RestoreRigBaseline(rig);
                _rigs.Remove(playerId);
            }
        }

        public void ResetAllImmediate()
        {
            foreach (KeyValuePair<ushort, PlayerPoseRig> kv in _rigs)
            {
                RestoreRigBaseline(kv.Value);
            }

            _rigs.Clear();
            _localCameraBlend.ResetImmediate();
            _hasLastLocalWorldPos = false;
            _localSmoothedHorizSpeed = 0f;
            _localCarryStridePhase = 0f;
            _hasLastValidCarryCamPos = false;

#if !UNITY_SERVER
            if (MoveCamera.Instance != null)
            {
                MoveCamera.Instance.ResetEvadeCameraOverrides();
            }
#endif
        }

        private void OnDisable()
        {
            ResetAllImmediate();
        }

        private void OnDestroy()
        {
            ResetAllImmediate();
        }

        private void Update()
        {
#if UNITY_SERVER
            return;
#else
            if (_roundStopped || _statuses == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            // Runs at order +250 after Interpolator.Update() and before MoveCamera.LateUpdate()
            // so carried shoulder camera tracks the carrier on the exact same frame with zero lag.
            UpdateLocalFirstPersonCamera(dt);
#endif
        }

        private void LateUpdate()
        {
#if UNITY_SERVER
            return;
#else
            if (_roundStopped || _statuses == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            UpdateRemotePlayerModels(dt);
#endif
        }

#if !UNITY_SERVER
        private void UpdateLocalFirstPersonCamera(float dt)
        {
            MoveCamera moveCam = MoveCamera.Instance;
            if (moveCam == null)
            {
                return;
            }

            ClientPlayer local = ClientPlayer.LocalPlayer;
            if (local == null
                || local.Dead
                || local.specting
                || local.player == null
                || local.head == null
                || NetworkManager.Instance == null
                || NetworkManager.Instance.Client == null)
            {
                if (_localCameraBlend.HasAnyActiveWeight)
                {
                    _localCameraBlend.ResetImmediate();
                    moveCam.ResetEvadeCameraOverrides();
                }

                _hasLastLocalWorldPos = false;
                _hasLastValidCarryCamPos = false;
                return;
            }

            ushort localId = NetworkManager.Instance.Client.Id;
            _statuses.TryGetValue(localId, out EvadeClientPlayerStatus localStatus);

            EvadeSurvivalStatus survival = localStatus != null ? localStatus.Status : EvadeSurvivalStatus.Standing;
            ushort carriedBy = localStatus != null ? localStatus.CarriedByPlayerId : (ushort)0;
            ushort revivingTarget = localStatus != null ? localStatus.RevivingTargetId : (ushort)0;
            bool isCarrying = localStatus != null && localStatus.CarryingPlayerId != 0;

            ClientPlayer carrier = null;
            if (carriedBy != 0 && ClientPlayer.list.TryGetValue(carriedBy, out ClientPlayer candidateCarrier)
                && candidateCarrier != null && !candidateCarrier.Dead && candidateCarrier.player != null)
            {
                carrier = candidateCarrier;
            }
            else if (carriedBy != 0)
            {
                // Carrier not present/dead -> fall back cleanly to prone camera.
                carriedBy = 0;
            }

            Vector3 localPos = local.player.transform.position;
            float horizSpeed = 0f;
            if (_hasLastLocalWorldPos)
            {
                Vector3 delta = localPos - _lastLocalWorldPos;
                delta.y = 0f;
                horizSpeed = delta.magnitude / Mathf.Max(0.0001f, dt);
            }

            _lastLocalWorldPos = localPos;
            _hasLastLocalWorldPos = true;
            _localSmoothedHorizSpeed = Mathf.Lerp(_localSmoothedHorizSpeed, horizSpeed, Mathf.Clamp01(dt * 12f));

            EvadePlayerVisualPose targetPose = EvadePlayerPoseMath.ResolveTargetPose(survival, carriedBy, revivingTarget);
            _localCameraBlend.Step(targetPose, isCarrying, _localSmoothedHorizSpeed, dt);

            if (!_localCameraBlend.HasAnyActiveWeight)
            {
                moveCam.ResetEvadeCameraOverrides();
                _hasLastValidCarryCamPos = false;
                return;
            }

            float floorY = EstimateFloorY(localPos);
            float headY = local.head.position.y;
            EvadePlayerPoseMath.ComputeLocalCameraPose(
                _localCameraBlend,
                headY,
                floorY,
                out float offsetY,
                out float rollDegrees,
                out float carryWorldBlend);

            moveCam.evadeCameraOffset = new Vector3(0f, offsetY, 0f);
            moveCam.evadeCameraRoll = rollDegrees;

            if (carryWorldBlend > 0.001f)
            {
                if (carrier != null)
                {
                    float carrierSpeed = carrier.playerState != null
                        ? Vector3.ProjectOnPlane(carrier.playerState.GetVelocity(), Vector3.up).magnitude
                        : 0f;
                    if (carrierSpeed > 0.25f)
                    {
                        _localCarryStridePhase += dt * Mathf.Clamp(carrierSpeed * 1.15f, 4f, 11f);
                    }

                    float carryBobY = Mathf.Sin(_localCarryStridePhase) * 0.04f * Mathf.Clamp01(carrierSpeed / 8f);
                    _lastValidCarryCamPos = ComputeSafeCarrierShoulderCameraPosition(carrier.player.transform, carryBobY);
                    _hasLastValidCarryCamPos = true;
                }

                if (_hasLastValidCarryCamPos)
                {
                    moveCam.evadeWorldCameraPosition = _lastValidCarryCamPos;
                    moveCam.evadeCameraPositionBlend = carryWorldBlend;
                }
                else
                {
                    moveCam.evadeCameraPositionBlend = 0f;
                }
            }
            else
            {
                moveCam.evadeCameraPositionBlend = 0f;
                _hasLastValidCarryCamPos = false;
            }
        }

        private void UpdateRemotePlayerModels(float dt)
        {
            // Prune disconnected/destroyed rigs cleanly.
            _staleIdsScratch.Clear();
            foreach (KeyValuePair<ushort, PlayerPoseRig> kv in _rigs)
            {
                if (!ClientPlayer.list.TryGetValue(kv.Key, out ClientPlayer cp) || cp == null || cp != kv.Value.Client)
                {
                    _staleIdsScratch.Add(kv.Key);
                }
            }

            for (int i = 0; i < _staleIdsScratch.Count; i++)
            {
                ClearPlayer(_staleIdsScratch[i]);
            }

            ushort localId = (NetworkManager.Instance != null && NetworkManager.Instance.Client != null)
                ? NetworkManager.Instance.Client.Id
                : (ushort)0;
            bool localDeadOrSpectating = ClientPlayer.LocalPlayer == null
                || ClientPlayer.LocalPlayer.Dead
                || ClientPlayer.LocalPlayer.specting;

            foreach (KeyValuePair<ushort, ClientPlayer> kv in ClientPlayer.list)
            {
                ushort playerId = kv.Key;
                ClientPlayer cp = kv.Value;
                if (cp == null || cp.IsLocal || cp.player == null || cp.playerState == null || cp.playerState.model == null)
                {
                    continue;
                }

                if (cp.Dead || cp.specting)
                {
                    if (_rigs.ContainsKey(playerId))
                    {
                        ClearPlayer(playerId);
                    }

                    continue;
                }

                _statuses.TryGetValue(playerId, out EvadeClientPlayerStatus status);
                EvadeSurvivalStatus survival = status != null ? status.Status : EvadeSurvivalStatus.Standing;
                ushort carriedBy = status != null ? status.CarriedByPlayerId : (ushort)0;
                ushort revivingTarget = status != null ? status.RevivingTargetId : (ushort)0;
                bool isCarrying = status != null && status.CarryingPlayerId != 0;

                ClientPlayer carrier = null;
                if (carriedBy != 0 && ClientPlayer.list.TryGetValue(carriedBy, out ClientPlayer candidateCarrier)
                    && candidateCarrier != null && !candidateCarrier.Dead && candidateCarrier.player != null)
                {
                    carrier = candidateCarrier;
                }
                else if (carriedBy != 0)
                {
                    carriedBy = 0;
                }

                bool hideForLocalCarrier = EvadePlayerPoseMath.ShouldHideCarriedBodyFromLocalCarrier(
                    localId,
                    playerId,
                    survival,
                    carriedBy,
                    _roundStopped,
                    targetDeadOrSpectating: false,
                    localDeadOrSpectating: localDeadOrSpectating);

                EvadePlayerVisualPose targetPose = EvadePlayerPoseMath.ResolveTargetPose(survival, carriedBy, revivingTarget);

                if (targetPose == EvadePlayerVisualPose.Standing && !isCarrying && !hideForLocalCarrier && !_rigs.ContainsKey(playerId))
                {
                    continue;
                }

                PlayerPoseRig rig = GetOrCreateRig(playerId, cp);
                if (rig == null)
                {
                    continue;
                }

                ApplyRigCarrierVisibility(rig, cp, hideForLocalCarrier, survival);

                Vector3 worldPos = cp.player.transform.position;
                float horizSpeed = cp.playerState != null
                    ? Vector3.ProjectOnPlane(cp.playerState.GetVelocity(), Vector3.up).magnitude
                    : 0f;
                if (rig.HasLastWorldPos)
                {
                    Vector3 delta = worldPos - rig.LastWorldPos;
                    delta.y = 0f;
                    float posSpeed = delta.magnitude / Mathf.Max(0.0001f, dt);
                    horizSpeed = Mathf.Max(horizSpeed, posSpeed);
                }

                rig.LastWorldPos = worldPos;
                rig.HasLastWorldPos = true;
                rig.SmoothedHorizSpeed = Mathf.Lerp(rig.SmoothedHorizSpeed, horizSpeed, Mathf.Clamp01(dt * 12f));

                rig.Blend.Step(targetPose, isCarrying, rig.SmoothedHorizSpeed, dt);

                if (!rig.Blend.HasAnyActiveWeight)
                {
                    if (rig.HasAppliedPose || rig.IsShadowsOnlyApplied)
                    {
                        RestoreRigBaseline(rig);
                    }

                    continue;
                }

                ApplyRemoteRigPose(rig, cp, carrier, revivingTarget, dt);
            }
        }

        private void ApplyRemoteRigPose(
            PlayerPoseRig rig,
            ClientPlayer cp,
            ClientPlayer carrier,
            ushort revivingTargetId,
            float dt)
        {
            rig.HasAppliedPose = true;
            EvadeProceduralBonePose pose = EvadePlayerPoseMath.ComputeBonePose(rig.Blend);

            // Compute desired horizontal yaw offset when reviving so the reviver kneels facing the downed teammate.
            float desiredReviveYaw = 0f;
            if (revivingTargetId != 0
                && ClientPlayer.list.TryGetValue(revivingTargetId, out ClientPlayer targetCp)
                && targetCp != null
                && targetCp.player != null)
            {
                Vector3 toTarget = targetCp.player.transform.position - cp.player.transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    Vector3 localDir = cp.player.transform.InverseTransformDirection(toTarget.normalized);
                    desiredReviveYaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                }
            }

            rig.ReviveFaceYawOffset = Mathf.LerpAngle(rig.ReviveFaceYawOffset, desiredReviveYaw, Mathf.Clamp01(dt * 12f));

            float reviveW = EvadePlayerPoseMath.SmoothStep01(rig.Blend.ReviveWeight);
            Vector3 localPos = rig.BaselineModelLocalPos + ToUnityVec(pose.ModelLocalOffset);
            Quaternion localRot = rig.BaselineModelLocalRot
                * Quaternion.Euler(pose.ModelLocalEuler.X, pose.ModelLocalEuler.Y + rig.ReviveFaceYawOffset * reviveW, pose.ModelLocalEuler.Z);

            // Smoothly drape carried player's model onto the carrier's right shoulder in world space.
            float carryW = EvadePlayerPoseMath.SmoothStep01(rig.Blend.CarryWeight);
            if (carryW > 0.001f && carrier != null && carrier.player != null)
            {
                Transform carrierTf = carrier.player.transform;
                float carrierSpeed = carrier.playerState != null
                    ? Vector3.ProjectOnPlane(carrier.playerState.GetVelocity(), Vector3.up).magnitude
                    : 0f;
                if (carrierSpeed > 0.25f)
                {
                    rig.CarryStridePhase += dt * Mathf.Clamp(carrierSpeed * 1.15f, 4f, 11f);
                }

                float bounce = Mathf.Sin(rig.CarryStridePhase) * 0.05f * Mathf.Clamp01(carrierSpeed / 8f);
                float sway = Mathf.Cos(rig.CarryStridePhase * 0.5f) * 3.5f * Mathf.Clamp01(carrierSpeed / 8f);

                Vector3 carrierFlatForward = new Vector3(carrierTf.forward.x, 0f, carrierTf.forward.z);
                if (carrierFlatForward.sqrMagnitude < 0.0001f)
                {
                    carrierFlatForward = Vector3.forward;
                }
                else
                {
                    carrierFlatForward.Normalize();
                }

                Quaternion carrierYawRot = Quaternion.LookRotation(carrierFlatForward, Vector3.up);
                Vector3 carrierRight = carrierYawRot * Vector3.right;

                // Model pivot is at the carried player's feet; shifting feet forward by CarryDrapedFeetForwardOffset
                // centers their torso/hips squarely over the carrier's right shoulder.
                Vector3 shoulderPivotWorld = carrierTf.position
                    + carrierRight * EvadePlayerPoseMath.CarryShoulderRightOffset
                    + Vector3.up * (EvadePlayerPoseMath.CarryShoulderUpOffset + bounce)
                    + carrierFlatForward * (EvadePlayerPoseMath.CarryShoulderForwardOffset + EvadePlayerPoseMath.CarryDrapedFeetForwardOffset);

                Quaternion drapedWorldRot = carrierYawRot * Quaternion.Euler(
                    EvadePlayerPoseMath.CarryDrapedPitchDegrees,
                    0f,
                    EvadePlayerPoseMath.CarryDrapedRollDegrees + sway);

                Transform parentTf = rig.ModelTransform.parent;
                Vector3 nonCarryWorldPos = parentTf != null ? parentTf.TransformPoint(localPos) : localPos;
                Quaternion nonCarryWorldRot = parentTf != null ? parentTf.rotation * localRot : localRot;

                rig.ModelTransform.position = Vector3.Lerp(nonCarryWorldPos, shoulderPivotWorld, carryW);
                rig.ModelTransform.rotation = Quaternion.Slerp(nonCarryWorldRot, drapedWorldRot, carryW);

                if (cp.nameTrans != null)
                {
                    cp.nameTrans.position = carrierTf.position + Vector3.up * 2.1f + carrierRight * 0.45f;
                }
            }
            else
            {
                rig.ModelTransform.localPosition = localPos;
                rig.ModelTransform.localRotation = localRot;

                if (cp.nameTrans != null && cp.head != null)
                {
                    float proneW = EvadePlayerPoseMath.SmoothStep01(rig.Blend.ProneWeight);
                    if (proneW > 0.001f || reviveW > 0.001f)
                    {
                        float tagDrop = proneW * 1.45f + reviveW * 0.55f;
                        cp.nameTrans.position = cp.head.position + Vector3.up * (0.5f - tagDrop);
                    }
                }
            }

            // Apply additive procedural bone rotations on top of Animator/ClientPlayer.LateUpdate.
            ApplyAdditiveBoneRotation(rig.Spine, pose.SpineEuler);
            ApplyAdditiveBoneRotation(rig.Chest, pose.ChestEuler);
            ApplyAdditiveBoneRotation(rig.Neck, pose.NeckEuler);
            ApplyAdditiveBoneRotation(rig.UpperArmL, pose.UpperArmLEuler);
            ApplyAdditiveBoneRotation(rig.LowerArmL, pose.LowerArmLEuler);
            ApplyAdditiveBoneRotation(rig.UpperArmR, pose.UpperArmREuler);
            ApplyAdditiveBoneRotation(rig.LowerArmR, pose.LowerArmREuler);
            ApplyAdditiveBoneRotation(rig.UpperLegL, pose.UpperLegLEuler);
            ApplyAdditiveBoneRotation(rig.LowerLegL, pose.LowerLegLEuler);
            ApplyAdditiveBoneRotation(rig.UpperLegR, pose.UpperLegREuler);
            ApplyAdditiveBoneRotation(rig.LowerLegR, pose.LowerLegREuler);
        }

        private PlayerPoseRig GetOrCreateRig(ushort playerId, ClientPlayer cp)
        {
            if (_rigs.TryGetValue(playerId, out PlayerPoseRig existing) && existing.Client == cp && existing.ModelTransform != null)
            {
                return existing;
            }

            Transform modelTf = cp.playerState.model.transform;
            var rig = new PlayerPoseRig
            {
                Client = cp,
                ModelTransform = modelTf,
                BaselineModelLocalPos = modelTf.localPosition,
                BaselineModelLocalRot = modelTf.localRotation,
                Spine = cp.spine != null ? cp.spine : FindDescendantByName(modelTf, "Spine"),
                Chest = FindDescendantByName(modelTf, "Chest"),
                Neck = FindDescendantByName(modelTf, "Neck"),
                UpperArmL = FindDescendantByName(modelTf, "Upper Arm.L"),
                LowerArmL = FindDescendantByName(modelTf, "Lower Arm.L"),
                UpperArmR = FindDescendantByName(modelTf, "Upper Arm.R"),
                LowerArmR = FindDescendantByName(modelTf, "Lower Arm.R"),
                UpperLegL = FindDescendantByName(modelTf, "Upper Leg.L"),
                LowerLegL = FindDescendantByName(modelTf, "Lower Leg.L"),
                UpperLegR = FindDescendantByName(modelTf, "Upper Leg.R"),
                LowerLegR = FindDescendantByName(modelTf, "Lower Leg.R"),
            };

            _rigs[playerId] = rig;
            return rig;
        }
        private static void ApplyRigCarrierVisibility(
            PlayerPoseRig rig,
            ClientPlayer cp,
            bool hideForLocalCarrier,
            EvadeSurvivalStatus survival)
        {
            if (rig == null || rig.ModelTransform == null)
            {
                return;
            }

            if (hideForLocalCarrier)
            {
                if (!rig.IsShadowsOnlyApplied)
                {
                    Renderer[] renderers = rig.ModelTransform.GetComponentsInChildren<Renderer>(true);
                    rig.CachedRenderers = renderers;
                    rig.BaselineShadowModes = new ShadowCastingMode[renderers.Length];
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        Renderer r = renderers[i];
                        if (r != null)
                        {
                            rig.BaselineShadowModes[i] = r.shadowCastingMode;
                            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                        }
                    }

                    rig.IsShadowsOnlyApplied = true;
                }
                else if (rig.CachedRenderers != null)
                {
                    for (int i = 0; i < rig.CachedRenderers.Length; i++)
                    {
                        Renderer r = rig.CachedRenderers[i];
                        if (r != null && r.shadowCastingMode != ShadowCastingMode.ShadowsOnly)
                        {
                            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                        }
                    }
                }

                if (cp != null && cp.playerState != null)
                {
                    cp.playerState.ClearOutline();
                }
            }
            else if (rig.IsShadowsOnlyApplied)
            {
                RestoreRigRenderers(rig);
                if (survival == EvadeSurvivalStatus.Downed && cp != null && !cp.IsLocal && cp.playerState != null)
                {
                    cp.playerState.OutlineDisplay(new Color(1f, 0.45f, 0.1f, 1f), Outline.Mode.OutlineAll);
                }
            }
        }
#endif

        private static void RestoreRigRenderers(PlayerPoseRig rig)
        {
            if (rig == null || !rig.IsShadowsOnlyApplied)
            {
                return;
            }

            if (rig.CachedRenderers != null && rig.BaselineShadowModes != null)
            {
                int count = Mathf.Min(rig.CachedRenderers.Length, rig.BaselineShadowModes.Length);
                for (int i = 0; i < count; i++)
                {
                    Renderer r = rig.CachedRenderers[i];
                    if (r != null)
                    {
                        r.shadowCastingMode = rig.BaselineShadowModes[i];
                    }
                }
            }

            rig.CachedRenderers = null;
            rig.BaselineShadowModes = null;
            rig.IsShadowsOnlyApplied = false;
        }

        private static void RestoreRigBaseline(PlayerPoseRig rig)
        {
            if (rig == null)
            {
                return;
            }

            RestoreRigRenderers(rig);

            if (rig.ModelTransform != null)
            {
                rig.ModelTransform.localPosition = rig.BaselineModelLocalPos;
                rig.ModelTransform.localRotation = rig.BaselineModelLocalRot;
            }

            rig.Blend.ResetImmediate();
            rig.ReviveFaceYawOffset = 0f;
            rig.CarryStridePhase = 0f;
            rig.HasAppliedPose = false;
        }

#if !UNITY_SERVER
        private static void ApplyAdditiveBoneRotation(Transform bone, in EvadeVec3 euler)
        {
            if (bone == null)
            {
                return;
            }

            if (Mathf.Abs(euler.X) < 0.01f && Mathf.Abs(euler.Y) < 0.01f && Mathf.Abs(euler.Z) < 0.01f)
            {
                return;
            }

            bone.localRotation = bone.localRotation * Quaternion.Euler(euler.X, euler.Y, euler.Z);
        }

        private static Transform FindDescendantByName(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName))
            {
                return null;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == targetName)
                {
                    return child;
                }

                Transform found = FindDescendantByName(child, targetName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static float EstimateFloorY(Vector3 playerCenterPos)
        {
            int mask = GetCameraBlockMask();
            if (Physics.Raycast(
                playerCenterPos + Vector3.up * 0.25f,
                Vector3.down,
                out RaycastHit hit,
                2.5f,
                mask,
                QueryTriggerInteraction.Ignore))
            {
                return hit.point.y;
            }

            return playerCenterPos.y - 1.50f;
        }

        private static Vector3 ComputeSafeCarrierShoulderCameraPosition(Transform carrierTransform, float bobY)
        {
            Vector3 flatForward = new Vector3(carrierTransform.forward.x, 0f, carrierTransform.forward.z);
            if (flatForward.sqrMagnitude < 0.0001f)
            {
                flatForward = Vector3.forward;
            }
            else
            {
                flatForward.Normalize();
            }

            Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward).normalized;
            Vector3 anchorOrigin = carrierTransform.position + Vector3.up * 0.95f;
            Vector3 desired = carrierTransform.position
                + flatRight * EvadePlayerPoseMath.CarryCameraRightOffset
                + Vector3.up * (EvadePlayerPoseMath.CarryCameraUpOffset + bobY)
                + flatForward * EvadePlayerPoseMath.CarryCameraForwardOffset;

            Vector3 toDesired = desired - anchorOrigin;
            float dist = toDesired.magnitude;
            if (dist > 0.01f)
            {
                int mask = GetCameraBlockMask();
                if (Physics.Raycast(anchorOrigin, toDesired / dist, out RaycastHit hit, dist + 0.22f, mask, QueryTriggerInteraction.Ignore))
                {
                    float safeDist = Mathf.Max(0.05f, hit.distance - 0.22f);
                    return anchorOrigin + (toDesired / dist) * safeDist;
                }
            }

            return desired;
        }

        private static int GetCameraBlockMask()
        {
            if (_cameraBlockMask < 0)
            {
                _cameraBlockMask = LayerMask.GetMask("Default", "Ground", "Grapple");
            }

            return _cameraBlockMask;
        }

        private static Vector3 ToUnityVec(in EvadeVec3 v)
        {
            return new Vector3(v.X, v.Y, v.Z);
        }
#endif
    }
}

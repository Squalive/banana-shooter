using System.Collections.Generic;
using MapEditor;
using Multiplayer.Entity.Interface;
using Multiplayer.Entity.Server;
using UnityEngine;
using UnityEngine.AI;

namespace Evade
{
    /// <summary>
    /// Server-authoritative nextbot chaser driven by NavMeshAgent and EvadeChaserBrain,
    /// with vertical ledge-climbing / jumping onto crates & platforms and a direct-steering
    /// ground-projected fallback when off-NavMesh or on a map without a baked NavMesh.
    /// </summary>
    public sealed class EvadeChaserServer : MonoBehaviour
    {
        private const float StuckCheckInterval = 1.5f;
        private const float StuckMinMovement = 0.45f;
        private const float ChaseStuckCheckInterval = 0.45f;
        private const float ChaseStuckMinMovement = 0.55f;
        private const float DestinationUpdateInterval = 0.12f;
        private const float NavMeshReattachInterval = 0.35f;
        private const float ObstacleProbeDistance = 1.45f;
        private const float DirectFallSpeed = 18f;

        private static int _losBlockMask = -1;

        public ushort ChaserId { get; private set; }
        public byte VariantIndex { get; private set; }
        public bool UsingNavMesh => _useNavMesh;
        public bool IsClimbing => _isClimbing;
        public EvadeChaserBrain Brain { get; } = new EvadeChaserBrain();

        private NavMeshAgent _agent;
        private bool _mapHasNavMesh;
        private bool _useNavMesh;
        private bool _isClimbing;
        private float _climbElapsed;
        private float _climbCooldown;
        private float _chaseStuckTimer;
        private Vector3 _lastChaseProgressPos;
        private bool _isStuckWhileChasing;
        private float _navMeshReattachTimer;
        private readonly List<EvadeChaserCandidate> _candidates = new List<EvadeChaserCandidate>(16);
        private Vector3 _wanderDestination;
        private bool _hasWanderDestination;
        private Vector3 _lastProgressPos;
        private float _stuckTimer;
        private float _destinationTimer;
        private Vector3 _knockbackVelocity;
        private float _speedMultiplier = 1f;

        private static int GetLosBlockMask()
        {
            if (_losBlockMask < 0)
            {
                _losBlockMask = LayerMask.GetMask("Default", "Ground", "Grapple");
            }

            return _losBlockMask;
        }

        public void Initialize(ushort chaserId, byte variantIndex, Vector3 spawnPosition, float speedMultiplier)
        {
            ChaserId = chaserId;
            VariantIndex = variantIndex;
            _speedMultiplier = speedMultiplier > 0.1f ? speedMultiplier : 1f;

            bool foundNavMesh = NavMesh.SamplePosition(spawnPosition, out NavMeshHit hit, 12f, NavMesh.AllAreas);
            Vector3 startPos = foundNavMesh ? hit.position : ProjectToGround(spawnPosition);
            transform.position = startPos;
            _mapHasNavMesh = foundNavMesh;

            if (foundNavMesh)
            {
                _agent = gameObject.AddComponent<NavMeshAgent>();
                _agent.radius = 0.55f;
                _agent.height = 2.4f;
                _agent.acceleration = 34f;
                _agent.angularSpeed = 720f;
                _agent.stoppingDistance = 0.25f;
                _agent.autoBraking = false;
                _agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
                _agent.speed = EvadeChaserBrain.BaseWanderSpeed * _speedMultiplier;
                _useNavMesh = _agent.Warp(startPos) && _agent.isOnNavMesh;
                if (!_useNavMesh)
                {
                    _agent.enabled = false;
                }
            }
            else
            {
                _useNavMesh = false;
            }

            Brain.ResetToWander();
            _isClimbing = false;
            _climbElapsed = 0f;
            _climbCooldown = 0f;
            _lastProgressPos = startPos;
            _lastChaseProgressPos = startPos;
            _stuckTimer = 0f;
            _chaseStuckTimer = 0f;
            _isStuckWhileChasing = false;
            _destinationTimer = 0f;
            _navMeshReattachTimer = 0f;
            PickNewWanderDestination();
        }

        public void SetSpeedMultiplier(float multiplier)
        {
            _speedMultiplier = multiplier > 0.1f ? multiplier : 1f;
            if (_useNavMesh && _agent != null && _agent.enabled)
            {
                _agent.speed = Brain.GetMoveSpeed(_speedMultiplier);
            }
        }

        public void ApplyKnockback(Vector3 horizontalDirection, float impulseSpeed, float staggerSeconds)
        {
            if (_isClimbing)
            {
                FinishClimb(reattachNavMesh: true);
            }

            Vector3 flat = new Vector3(horizontalDirection.x, 0f, horizontalDirection.z);
            if (flat.sqrMagnitude < 0.0001f)
            {
                flat = -transform.forward;
                flat.y = 0f;
            }

            if (flat.sqrMagnitude < 0.0001f)
            {
                flat = Vector3.forward;
            }

            flat.Normalize();
            _knockbackVelocity = flat * impulseSpeed;
            Brain.TriggerStagger(staggerSeconds);

            if (_useNavMesh && _agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.ResetPath();
                _agent.velocity = Vector3.zero;
            }
        }

        public void TickServer(float deltaTime, bool chasingAllowed, System.Func<ushort, bool> canTargetPlayer)
        {
            if (_climbCooldown > 0f)
            {
                _climbCooldown = Mathf.Max(0f, _climbCooldown - deltaTime);
            }

            if (!_isClimbing && _useNavMesh)
            {
                if (_agent == null || !_agent.enabled)
                {
                    _useNavMesh = false;
                }
                else if (!_agent.isOnNavMesh)
                {
                    if (NavMesh.SamplePosition(transform.position, out NavMeshHit recoverHit, 3f, NavMesh.AllAreas)
                        && Mathf.Abs(recoverHit.position.y - transform.position.y) <= EvadeChaserBrain.ClimbNavMeshReattachMaxVerticalDelta
                        && _agent.Warp(recoverHit.position)
                        && _agent.isOnNavMesh)
                    {
                        // Recovered onto NavMesh cleanly at the same elevation.
                    }
                    else
                    {
                        // Gracefully fall back to direct steering instead of freezing or snapping off a crate.
                        _agent.enabled = false;
                        _useNavMesh = false;
                    }
                }
            }

            // Apply knockback slide while staggered.
            if (Brain.StaggerRemaining > 0f)
            {
                if (_isClimbing)
                {
                    FinishClimb(reattachNavMesh: true);
                }

                if (_knockbackVelocity.sqrMagnitude > 0.04f)
                {
                    Vector3 proposed = transform.position + _knockbackVelocity * deltaTime;
                    if (_useNavMesh && _agent != null && _agent.isOnNavMesh)
                    {
                        if (NavMesh.SamplePosition(proposed, out NavMeshHit slideHit, 2.5f, NavMesh.AllAreas))
                        {
                            _agent.Warp(slideHit.position);
                        }
                    }
                    else
                    {
                        MoveDirectStep(_knockbackVelocity, deltaTime);
                    }

                    _knockbackVelocity = Vector3.MoveTowards(_knockbackVelocity, Vector3.zero, 24f * deltaTime);
                }

                Brain.Update(deltaTime, null, false, out _);
                if (_useNavMesh && _agent != null && _agent.enabled)
                {
                    _agent.speed = Brain.GetMoveSpeed(_speedMultiplier);
                }

                return;
            }

            _knockbackVelocity = Vector3.zero;

            if (!chasingAllowed)
            {
                if (_isClimbing)
                {
                    FinishClimb(reattachNavMesh: true);
                }

                // During countdown, remain poised without hunting players.
                if (_useNavMesh && _agent != null && _agent.enabled && _agent.isOnNavMesh)
                {
                    _agent.speed = 0f;
                    if (_agent.hasPath)
                    {
                        _agent.ResetPath();
                    }
                }

                return;
            }

            BuildCandidates(canTargetPlayer);

            bool reachedWander;
            if (!_isClimbing && _useNavMesh && _agent != null && _agent.isOnNavMesh)
            {
                reachedWander = !_hasWanderDestination
                    || (!_agent.pathPending && _agent.remainingDistance <= 1.6f);
            }
            else
            {
                Vector3 toGoal = _wanderDestination - transform.position;
                toGoal.y = 0f;
                reachedWander = !_hasWanderDestination || toGoal.sqrMagnitude <= 1.8f * 1.8f;
            }

            Brain.Update(deltaTime, _candidates, reachedWander, out bool requestNewWanderPoint);
            float moveSpeed = Brain.GetMoveSpeed(_speedMultiplier);
            if (!_isClimbing && _useNavMesh && _agent != null && _agent.enabled)
            {
                _agent.speed = moveSpeed;
            }

            _destinationTimer -= deltaTime;
            if (Brain.State == EvadeChaserState.Chase && Brain.HasTarget)
            {
                if (ServerPlayer.list.TryGetValue(Brain.TargetPlayerId, out IPlayerServer targetPlayer)
                    && targetPlayer != null
                    && targetPlayer.PlayerTransform != null)
                {
                    Vector3 targetPos = targetPlayer.PlayerTransform.position;
                    UpdateChaseStuckProgress(deltaTime);

                    if (!_isClimbing)
                    {
                        TryPeriodicNavMeshReattach(deltaTime, targetPos);

                        Vector3 toTarget = targetPos - transform.position;
                        float horizDist = Mathf.Sqrt(toTarget.x * toTarget.x + toTarget.z * toTarget.z);
                        bool navPathBlockedOrPartial = !_useNavMesh
                            || _agent == null
                            || !_agent.isOnNavMesh
                            || (!_agent.pathPending && (_agent.pathStatus != NavMeshPathStatus.PathComplete || !_agent.hasPath));
                        bool obstacleAhead = HasObstacleAhead(targetPos, out _);

                        if (EvadeChaserBrain.ShouldStartClimbOrJump(
                            isChasing: true,
                            isAlreadyClimbing: false,
                            climbCooldownRemaining: _climbCooldown,
                            heightDeltaY: toTarget.y,
                            horizontalDistance: horizDist,
                            navPathBlockedOrPartial: navPathBlockedOrPartial,
                            isStuckWhileChasing: _isStuckWhileChasing,
                            obstacleAhead: obstacleAhead))
                        {
                            BeginClimb();
                        }
                    }

                    if (_isClimbing)
                    {
                        TickClimbStep(targetPos, moveSpeed, deltaTime);
                    }
                    else if (_useNavMesh && _agent != null && _agent.isOnNavMesh)
                    {
                        if (_destinationTimer <= 0f)
                        {
                            _destinationTimer = DestinationUpdateInterval;
                            if (NavMesh.SamplePosition(targetPos, out NavMeshHit targetHit, 4f, NavMesh.AllAreas))
                            {
                                _agent.SetDestination(targetHit.position);
                            }
                            else
                            {
                                _agent.SetDestination(targetPos);
                            }
                        }
                    }
                    else
                    {
                        SteerDirectlyToward(targetPos, moveSpeed, deltaTime);
                    }
                }
                else if (_isClimbing)
                {
                    FinishClimb(reattachNavMesh: true);
                }
            }
            else
            {
                _isStuckWhileChasing = false;
                _chaseStuckTimer = 0f;
                _lastChaseProgressPos = transform.position;

                if (_isClimbing)
                {
                    FinishClimb(reattachNavMesh: true);
                }

                TryPeriodicNavMeshReattach(deltaTime, transform.position);

                if (requestNewWanderPoint || !_hasWanderDestination)
                {
                    PickNewWanderDestination();
                }

                if (!_useNavMesh && _hasWanderDestination)
                {
                    SteerDirectlyToward(_wanderDestination, moveSpeed, deltaTime);
                }
            }

            // Stuck recovery so wandering chasers never freeze against corners or ledges.
            _stuckTimer += deltaTime;
            if (_stuckTimer >= StuckCheckInterval)
            {
                _stuckTimer = 0f;
                float moved = Vector3.Distance(transform.position, _lastProgressPos);
                _lastProgressPos = transform.position;
                if (moved < StuckMinMovement && Brain.State == EvadeChaserState.Wander)
                {
                    PickNewWanderDestination();
                }
            }
        }

        public bool IsTouchingPosition(Vector3 playerPosition)
        {
            Vector3 pos = transform.position;
            return EvadeChaserBrain.IsWithinContactBounds(
                pos.x, pos.y, pos.z,
                playerPosition.x, playerPosition.y, playerPosition.z);
        }

        private void BeginClimb()
        {
            _isClimbing = true;
            _climbElapsed = 0f;
            _isStuckWhileChasing = false;
            _chaseStuckTimer = 0f;
            _lastChaseProgressPos = transform.position;

            if (_agent != null && _agent.enabled)
            {
                if (_agent.isOnNavMesh)
                {
                    _agent.ResetPath();
                    _agent.velocity = Vector3.zero;
                }

                _agent.enabled = false;
            }

            _useNavMesh = false;
        }

        private void TickClimbStep(Vector3 targetPos, float moveSpeed, float deltaTime)
        {
            _climbElapsed += deltaTime;
            bool obstacleAhead = HasObstacleAhead(targetPos, out RaycastHit obstacleHit);

            Vector3 cur = transform.position;
            EvadeChaserBrain.ComputeClimbDisplacement(
                cur.x, cur.y, cur.z,
                targetPos.x, targetPos.y, targetPos.z,
                moveSpeed,
                _speedMultiplier,
                obstacleAhead,
                _climbElapsed,
                deltaTime,
                out float moveX,
                out float moveY,
                out float moveZ);

            int mask = GetLosBlockMask();
            bool ceilingBlocked = false;
            if (moveY > 0.001f)
            {
                ceilingBlocked = Physics.Raycast(
                    cur + Vector3.up * 1.4f,
                    Vector3.up,
                    moveY + 1.0f,
                    mask,
                    QueryTriggerInteraction.Ignore);
                if (ceilingBlocked)
                {
                    moveY = 0f;
                }
            }

            Vector3 horizMove = new Vector3(moveX, 0f, moveZ);
            float horizDist = horizMove.magnitude;
            if (horizDist > 0.0001f)
            {
                Vector3 horizDir = horizMove / horizDist;
                if (obstacleAhead)
                {
                    // Hug the wall/crate face cleanly while rising instead of clipping inside it.
                    float safeApproach = Mathf.Max(0f, obstacleHit.distance - 0.65f);
                    horizMove = horizDir * Mathf.Min(horizDist, safeApproach);
                }
                else if (Physics.Raycast(
                    cur + Vector3.up * 1.0f,
                    horizDir,
                    out RaycastHit wallHit,
                    horizDist + 0.55f,
                    mask,
                    QueryTriggerInteraction.Ignore))
                {
                    Vector3 slide = Vector3.ProjectOnPlane(horizMove, wallHit.normal);
                    slide.y = 0f;
                    horizMove = slide;
                }

                transform.forward = horizDir;
            }

            Vector3 nextPos = new Vector3(cur.x + horizMove.x, cur.y + moveY, cur.z + horizMove.z);
            transform.position = nextPos;

            bool hasWalkableBelow = HasWalkableSurfaceBelow(nextPos, out Vector3 groundPoint);
            if (EvadeChaserBrain.ShouldFinishClimb(
                _climbElapsed,
                nextPos.y,
                targetPos.y,
                obstacleAhead,
                ceilingBlocked,
                hasWalkableBelow))
            {
                if (hasWalkableBelow && Mathf.Abs(groundPoint.y - nextPos.y) <= 1.25f)
                {
                    transform.position = new Vector3(nextPos.x, groundPoint.y, nextPos.z);
                }

                FinishClimb(reattachNavMesh: true);
            }
        }

        private void FinishClimb(bool reattachNavMesh)
        {
            _isClimbing = false;
            _climbElapsed = 0f;
            _climbCooldown = EvadeChaserBrain.ClimbCooldownSeconds;
            _isStuckWhileChasing = false;
            _chaseStuckTimer = 0f;
            _lastChaseProgressPos = transform.position;

            if (!reattachNavMesh)
            {
                return;
            }

            if (HasWalkableSurfaceBelow(transform.position, out Vector3 groundPoint)
                && Mathf.Abs(groundPoint.y - transform.position.y) <= 2.0f)
            {
                transform.position = new Vector3(transform.position.x, groundPoint.y, transform.position.z);
            }

            TryReattachNavMeshAtCurrentElevation();
        }

        private void TryPeriodicNavMeshReattach(float deltaTime, Vector3 referenceTarget)
        {
            if (_useNavMesh || !_mapHasNavMesh || _agent == null)
            {
                return;
            }

            _navMeshReattachTimer += deltaTime;
            if (_navMeshReattachTimer < NavMeshReattachInterval)
            {
                return;
            }

            _navMeshReattachTimer = 0f;
            // Stay on direct steering while chasing someone above us until we land near a NavMesh at our elevation.
            if (referenceTarget.y - transform.position.y > EvadeChaserBrain.ClimbMinHeightDelta)
            {
                return;
            }

            TryReattachNavMeshAtCurrentElevation();
        }

        private bool TryReattachNavMeshAtCurrentElevation()
        {
            if (!_mapHasNavMesh || _agent == null)
            {
                return false;
            }

            if (NavMesh.SamplePosition(transform.position, out NavMeshHit navHit, 1.8f, NavMesh.AllAreas)
                && Mathf.Abs(navHit.position.y - transform.position.y) <= EvadeChaserBrain.ClimbNavMeshReattachMaxVerticalDelta)
            {
                _agent.enabled = true;
                if (_agent.Warp(navHit.position) && _agent.isOnNavMesh)
                {
                    _agent.speed = Brain.GetMoveSpeed(_speedMultiplier);
                    _useNavMesh = true;
                    _destinationTimer = 0f;
                    return true;
                }

                _agent.enabled = false;
            }

            _useNavMesh = false;
            return false;
        }

        private void UpdateChaseStuckProgress(float deltaTime)
        {
            _chaseStuckTimer += deltaTime;
            if (_chaseStuckTimer < ChaseStuckCheckInterval)
            {
                return;
            }

            _chaseStuckTimer = 0f;
            Vector3 diff = transform.position - _lastChaseProgressPos;
            diff.y = 0f;
            _isStuckWhileChasing = diff.magnitude < ChaseStuckMinMovement;
            _lastChaseProgressPos = transform.position;
        }

        private bool HasObstacleAhead(Vector3 targetPos, out RaycastHit hit)
        {
            hit = default;
            Vector3 dir = targetPos - transform.position;
            dir.y = 0f;
            float distSq = dir.sqrMagnitude;
            if (distSq < 0.01f)
            {
                return false;
            }

            dir /= Mathf.Sqrt(distSq);
            int mask = GetLosBlockMask();
            if (Physics.Raycast(transform.position + Vector3.up * 0.65f, dir, out hit, ObstacleProbeDistance, mask, QueryTriggerInteraction.Ignore))
            {
                return true;
            }

            return Physics.Raycast(transform.position + Vector3.up * 1.65f, dir, out hit, ObstacleProbeDistance, mask, QueryTriggerInteraction.Ignore);
        }

        private static bool HasWalkableSurfaceBelow(Vector3 position, out Vector3 groundPoint)
        {
            int mask = GetLosBlockMask();
            if (Physics.Raycast(position + Vector3.up * 0.6f, Vector3.down, out RaycastHit downHit, 1.5f, mask, QueryTriggerInteraction.Ignore))
            {
                groundPoint = downHit.point;
                return true;
            }

            if (NavMesh.SamplePosition(position, out NavMeshHit navHit, 1.2f, NavMesh.AllAreas)
                && Mathf.Abs(navHit.position.y - position.y) <= 0.9f)
            {
                groundPoint = navHit.position;
                return true;
            }

            groundPoint = position;
            return false;
        }

        private void BuildCandidates(System.Func<ushort, bool> canTargetPlayer)
        {
            _candidates.Clear();
            Vector3 eyePos = transform.position + Vector3.up * 2.2f;
            int losMask = GetLosBlockMask();

            foreach (KeyValuePair<ushort, IPlayerServer> kv in ServerPlayer.list)
            {
                IPlayerServer player = kv.Value;
                if (player == null || player.PlayerTransform == null)
                {
                    continue;
                }

                bool targetable = !EvadeMode.IsPlayerSpectating(player) && !player.Dead && player.Health > 0;
                if (targetable && canTargetPlayer != null)
                {
                    targetable = canTargetPlayer(kv.Key);
                }

                Vector3 playerPos = player.PlayerTransform.position;
                float distance = Vector3.Distance(transform.position, playerPos);
                bool hasLos = false;

                if (targetable && distance <= EvadeChaserBrain.SightRange)
                {
                    Vector3 targetEye = playerPos + Vector3.up * 1.25f;
                    Vector3 toPlayer = targetEye - eyePos;
                    float rayLen = toPlayer.magnitude;
                    if (rayLen <= 0.25f)
                    {
                        hasLos = true;
                    }
                    else
                    {
                        hasLos = !Physics.Raycast(eyePos, toPlayer / rayLen, rayLen, losMask, QueryTriggerInteraction.Ignore);
                    }
                }

                _candidates.Add(new EvadeChaserCandidate(kv.Key, distance, hasLos, targetable));
            }
        }

        private void PickNewWanderDestination()
        {
            _hasWanderDestination = false;

            if (MapBound.Instance != null && MapBound.Instance.spawnPos != null && MapBound.Instance.spawnPos.Count > 0)
            {
                // Often pick a random map spawn landmark so chasers roam across the whole map.
                if (Random.value < 0.6f)
                {
                    int idx = Random.Range(0, MapBound.Instance.spawnPos.Count);
                    Transform anchor = MapBound.Instance.spawnPos[idx];
                    if (anchor != null)
                    {
                        if (_useNavMesh && _agent != null && _agent.enabled && _agent.isOnNavMesh)
                        {
                            if (NavMesh.SamplePosition(anchor.position, out NavMeshHit spawnHit, 6f, NavMesh.AllAreas))
                            {
                                _wanderDestination = spawnHit.position;
                                _hasWanderDestination = true;
                                _agent.SetDestination(_wanderDestination);
                                return;
                            }
                        }
                        else
                        {
                            _wanderDestination = ProjectToGround(anchor.position);
                            _hasWanderDestination = true;
                            return;
                        }
                    }
                }
            }

            if (_useNavMesh && _agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    Vector3 randomOffset = Random.insideUnitSphere * 24f;
                    randomOffset.y = 0f;
                    Vector3 probe = transform.position + randomOffset;
                    if (NavMesh.SamplePosition(probe, out NavMeshHit hit, 8f, NavMesh.AllAreas))
                    {
                        _wanderDestination = hit.position;
                        _hasWanderDestination = true;
                        _agent.SetDestination(_wanderDestination);
                        return;
                    }
                }
            }
            else
            {
                Vector3 randomOffset = Random.insideUnitSphere * 20f;
                randomOffset.y = 0f;
                _wanderDestination = ProjectToGround(transform.position + randomOffset);
                _hasWanderDestination = true;
            }
        }

        private void SteerDirectlyToward(Vector3 targetPosition, float moveSpeed, float deltaTime)
        {
            Vector3 toTarget = targetPosition - transform.position;
            toTarget.y = 0f;
            float distSq = toTarget.sqrMagnitude;
            if (distSq < 0.01f || moveSpeed <= 0f)
            {
                return;
            }

            Vector3 dir = toTarget / Mathf.Sqrt(distSq);
            MoveDirectStep(dir * moveSpeed, deltaTime);
        }

        private void MoveDirectStep(Vector3 horizontalVelocity, float deltaTime)
        {
            Vector3 step = horizontalVelocity * deltaTime;
            step.y = 0f;
            float stepDist = step.magnitude;
            if (stepDist <= 0.0001f)
            {
                return;
            }

            Vector3 dir = step / stepDist;
            Vector3 chestOrigin = transform.position + Vector3.up * 1.1f;
            int mask = GetLosBlockMask();
            if (Physics.Raycast(chestOrigin, dir, out RaycastHit wallHit, stepDist + 0.6f, mask, QueryTriggerInteraction.Ignore))
            {
                Vector3 slideDir = Vector3.ProjectOnPlane(dir, wallHit.normal);
                slideDir.y = 0f;
                if (slideDir.sqrMagnitude > 0.001f)
                {
                    dir = slideDir.normalized;
                    step = dir * (stepDist * 0.75f);
                }
                else
                {
                    return;
                }
            }

            Vector3 candidatePos = transform.position + step;
            Vector3 groundPos = ProjectToGround(candidatePos);
            // Smoothly fall when stepping off a high crate/platform instead of teleporting downward.
            if (groundPos.y < candidatePos.y - 0.6f)
            {
                float nextY = Mathf.Max(groundPos.y, candidatePos.y - DirectFallSpeed * deltaTime);
                candidatePos.y = nextY;
            }
            else
            {
                candidatePos.y = groundPos.y;
            }

            transform.position = candidatePos;
            transform.forward = dir;
        }

        private static Vector3 ProjectToGround(Vector3 position)
        {
            int mask = GetLosBlockMask();
            if (Physics.Raycast(position + Vector3.up * 2.5f, Vector3.down, out RaycastHit groundHit, 16f, mask, QueryTriggerInteraction.Ignore))
            {
                return groundHit.point;
            }

            return position;
        }

        public static bool SampleNavMeshPoint(Vector3 origin, float maxDistance, out bool success)
        {
            success = NavMesh.SamplePosition(origin, out _, maxDistance, NavMesh.AllAreas);
            return success;
        }
    }
}

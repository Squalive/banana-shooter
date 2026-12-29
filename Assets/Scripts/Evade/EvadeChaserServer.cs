using System.Collections.Generic;
using MapEditor;
using Multiplayer.Entity.Interface;
using Multiplayer.Entity.Server;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Evade
{
    /// <summary>
    /// Server-authoritative nextbot chaser driven by NavMeshAgent and EvadeChaserBrain,
    /// with vertical ledge-climbing / jumping onto crates & platforms, direct ledge drop-off
    /// leaps toward lower targets, and a ground-projected direct-steering fallback.
    /// </summary>
    public sealed class EvadeChaserServer : MonoBehaviour
    {
        private const float StuckCheckInterval = 1.5f;
        private const float StuckMinMovement = 0.45f;
        private const float ChaseStuckCheckInterval = 0.45f;
        private const float ChaseStuckMinMovement = 0.55f;
        private const float DestinationUpdateInterval = 0.10f;
        private const float NavMeshReattachInterval = 0.35f;
        private const float ObstacleProbeDistance = 1.45f;
        private const float DirectFallSpeed = 24f;

        private static int _losBlockMask = -1;

        public ushort ChaserId { get; private set; }
        public byte VariantIndex { get; private set; }
        public bool UsingNavMesh => _useNavMesh;
        public bool IsClimbing => _isClimbing;
        public bool IsDropping => _isDropping;
        public Vector3 CurrentVelocity { get; private set; }
        public EvadeChaserBrain Brain { get; } = new EvadeChaserBrain();

        private NavMeshAgent _agent;
        private bool _mapHasNavMesh;
        private bool _isClassicMallScene;
        private bool _isMegaMallScene;
        private bool _useNavMesh;
        private bool _isClimbing;
        private bool _isDropping;
        private float _climbElapsed;
        private float _dropElapsed;
        private float _dropVelocityY;
        private float _climbCooldown;
        private float _chaseStuckTimer;
        private Vector3 _lastChaseProgressPos;
        private bool _isStuckWhileChasing;
        private readonly EvadeChaseProgressTracker _chaseProgressTracker = new EvadeChaseProgressTracker();
        private readonly EvadeSurfaceClimbHysteresis _surfaceHysteresis = new EvadeSurfaceClimbHysteresis();
        private Vector3 _dropTargetPos;
        private bool _hasExplicitDropTarget;
        private bool _wanderStuckFlag;
        private float _navMeshReattachTimer;
        private readonly List<EvadeChaserCandidate> _candidates = new List<EvadeChaserCandidate>(16);
        private Vector3 _wanderDestination;
        private bool _hasWanderDestination;
        private float _wanderCommitTimer;
        private float _partialLegRefreshCooldown;
        private Vector3 _lastProgressPos;
        private float _stuckTimer;
        private float _destinationTimer;
        private Vector3 _knockbackVelocity;
        private float _speedMultiplier = 1f;

        private bool IsInVerticalAction => _isClimbing || _isDropping;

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
            string activeSceneName = SceneManager.GetActiveScene().name;
            _isClassicMallScene = string.Equals(activeSceneName, EvadeClassicMallLayout.SceneName, System.StringComparison.Ordinal);
            _isMegaMallScene = string.Equals(activeSceneName, EvadeMallLayout.SceneName, System.StringComparison.Ordinal);

            if (foundNavMesh)
            {
                _agent = gameObject.AddComponent<NavMeshAgent>();
                _agent.radius = 0.55f;
                _agent.height = 2.4f;
                _agent.acceleration = 48f;
                _agent.angularSpeed = 900f;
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
            _isDropping = false;
            _climbElapsed = 0f;
            _dropElapsed = 0f;
            _dropVelocityY = 0f;
            _climbCooldown = 0f;
            _lastProgressPos = startPos;
            _lastChaseProgressPos = startPos;
            _stuckTimer = 0f;
            _chaseStuckTimer = 0f;
            _isStuckWhileChasing = false;
            _chaseProgressTracker.Reset();
            _surfaceHysteresis.Reset();
            _hasExplicitDropTarget = false;
            _wanderStuckFlag = false;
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
            AbortVerticalAction(reattachNavMesh: true);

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
            Vector3 startTickPos = transform.position;
            TickServerInternal(deltaTime, chasingAllowed, canTargetPlayer);
            if (!chasingAllowed || Brain.StaggerRemaining > 0f || deltaTime <= 0.0001f)
            {
                CurrentVelocity = Vector3.zero;
                return;
            }

            Vector3 vel;
            if (!IsInVerticalAction && _useNavMesh && _agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                vel = _agent.velocity;
            }
            else
            {
                vel = (transform.position - startTickPos) / deltaTime;
            }

            CurrentVelocity = new Vector3(
                Mathf.Clamp(vel.x, -64f, 64f),
                Mathf.Clamp(vel.y, -64f, 64f),
                Mathf.Clamp(vel.z, -64f, 64f));
        }

        private void TickServerInternal(float deltaTime, bool chasingAllowed, System.Func<ushort, bool> canTargetPlayer)
        {
            if (_climbCooldown > 0f)
            {
                _climbCooldown = Mathf.Max(0f, _climbCooldown - deltaTime);
            }

            _surfaceHysteresis.Tick(deltaTime);

            if (!IsInVerticalAction && _useNavMesh)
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
                AbortVerticalAction(reattachNavMesh: true);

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
                AbortVerticalAction(reattachNavMesh: true);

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
            if (!IsInVerticalAction && _useNavMesh && _agent != null && _agent.isOnNavMesh)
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
            if (!IsInVerticalAction && _useNavMesh && _agent != null && _agent.enabled)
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
                    Vector3 toTarget = targetPos - transform.position;
                    float horizDist = Mathf.Sqrt(toTarget.x * toTarget.x + toTarget.z * toTarget.z);
                    UpdateChaseStuckProgress(deltaTime);
                    _chaseProgressTracker.Update(Brain.TargetPlayerId, horizDist, deltaTime);

                    bool steeringTowardDropEdge = false;
                    Vector3 edgeApproachDest = targetPos;

                    if (!IsInVerticalAction)
                    {
                        TryPeriodicNavMeshReattach(deltaTime, targetPos);

                        bool navPathBlockedOrPartial = !_useNavMesh
                            || _agent == null
                            || !_agent.isOnNavMesh
                            || (!_agent.pathPending && (_agent.pathStatus != NavMeshPathStatus.PathComplete || !_agent.hasPath));
                        bool obstacleAhead = HasObstacleAhead(targetPos, out _);
                        bool targetIsAirborne = IsTargetAirborne(targetPos);
                        bool ceilingBlocked = IsClimbBlockedByCeilingOrRoof(transform.position, targetPos, 0.25f);
                        float targetFloorY = ResolveTargetFloorY(targetPos);
                        float floorHeightDeltaY = targetFloorY - transform.position.y;
                        float climbHeightDeltaY = (targetIsAirborne
                            ? (targetPos.y - EvadeChaserBrain.DefaultStandingPlayerCenterOffset)
                            : targetFloorY) - transform.position.y;
                        bool reclimbSuppressed = _surfaceHysteresis.IsReclimbSuppressed(
                            transform.position.x,
                            transform.position.y,
                            transform.position.z,
                            targetFloorY);

                        if (EvadeChaserBrain.ShouldStartClimbOrJump(
                            isChasing: true,
                            isAlreadyClimbing: false,
                            climbCooldownRemaining: _climbCooldown,
                            heightDeltaY: climbHeightDeltaY,
                            horizontalDistance: horizDist,
                            navPathBlockedOrPartial: navPathBlockedOrPartial,
                            isStuckWhileChasing: _isStuckWhileChasing,
                            obstacleAhead: obstacleAhead,
                            targetIsAirborne: targetIsAirborne,
                            ceilingBlocked: ceilingBlocked,
                            postDropSameSurfaceBlocked: reclimbSuppressed))
                        {
                            BeginClimb();
                        }
                        else
                        {
                            float navPathLength = (!navPathBlockedOrPartial && _agent != null && _agent.hasPath && !_agent.pathPending)
                                ? ComputeAgentPathLength(_agent.path)
                                : 0f;

                            if (EvadeChaserBrain.ShouldStartLedgeDrop(
                                isChasing: true,
                                isAlreadyInVerticalAction: false,
                                verticalCooldownRemaining: _climbCooldown,
                                heightDeltaY: floorHeightDeltaY,
                                horizontalDistance: horizDist,
                                navPathBlockedOrPartial: navPathBlockedOrPartial,
                                navPathLength: navPathLength,
                                wallBlockingLedgeEdge: false,
                                stalledTowardTarget: _chaseProgressTracker.IsStalledTowardTarget))
                            {
                                if (TryFindNearestDropEdge(targetPos, targetFloorY, out Vector3 dropTarget, out bool edgeIsImmediate))
                                {
                                    if (edgeIsImmediate)
                                    {
                                        BeginLedgeDrop(dropTarget, hasExplicitDropTarget: true);
                                    }
                                    else
                                    {
                                        steeringTowardDropEdge = true;
                                        edgeApproachDest = dropTarget;
                                    }
                                }
                                else if (!HasWallBlockingLedgeEdge(targetPos)
                                    && (_chaseProgressTracker.IsStalledTowardTarget || navPathBlockedOrPartial)
                                    && HasLowerGroundAhead(targetPos, 4.5f, out Vector3 directDropPoint))
                                {
                                    BeginLedgeDrop(directDropPoint, hasExplicitDropTarget: true);
                                }
                            }
                        }
                    }

                    if (_isClimbing)
                    {
                        TickClimbStep(targetPos, moveSpeed, deltaTime);
                    }
                    else if (_isDropping)
                    {
                        TickDropStep(targetPos, moveSpeed, deltaTime);
                    }
                    else if (steeringTowardDropEdge)
                    {
                        if (_useNavMesh && _agent != null && _agent.isOnNavMesh)
                        {
                            if (_destinationTimer <= 0f)
                            {
                                _destinationTimer = DestinationUpdateInterval;
                                _agent.SetDestination(edgeApproachDest);
                            }
                        }
                        else
                        {
                            SteerDirectlyToward(edgeApproachDest, moveSpeed, deltaTime);
                        }
                    }
                    else if (_useNavMesh && _agent != null && _agent.isOnNavMesh)
                    {
                        ResolveGroundProjectedTarget(targetPos, out Vector3 chaseDest, out bool useDirectFallback);
                        if (useDirectFallback)
                        {
                            // Target is far off-NavMesh (e.g. swinging over a gap): keep sprinting toward them instead of stalling.
                            DisableAgentForVerticalAction();
                            SteerDirectlyToward(chaseDest, moveSpeed, deltaTime);
                        }
                        else if (_destinationTimer <= 0f)
                        {
                            _destinationTimer = DestinationUpdateInterval;
                            _agent.SetDestination(chaseDest);
                        }
                    }
                    else
                    {
                        SteerDirectlyToward(targetPos, moveSpeed, deltaTime);
                    }
                }
                else
                {
                    AbortVerticalAction(reattachNavMesh: true);
                }
            }
            else
            {
                _isStuckWhileChasing = false;
                _chaseStuckTimer = 0f;
                _lastChaseProgressPos = transform.position;
                _chaseProgressTracker.Reset();

                if (_isClimbing)
                {
                    FinishClimb(reattachNavMesh: true);
                }

                if (_isDropping)
                {
                    TickDropStep(_dropTargetPos, moveSpeed, deltaTime);
                }
                else
                {
                    TryPeriodicNavMeshReattach(deltaTime, transform.position);

                    bool wanderPathPartialOrInvalid = _useNavMesh
                        && _agent != null
                        && _agent.isOnNavMesh
                        && !_agent.pathPending
                        && ((!_agent.hasPath && _hasWanderDestination)
                            || (_agent.pathStatus != NavMeshPathStatus.PathComplete && _agent.remainingDistance <= 2.4f));

                    if ((wanderPathPartialOrInvalid || _wanderStuckFlag)
                        && TryFindWanderLowerDropPoint(out Vector3 lowerDropPoint)
                        && EvadeChaserBrain.ShouldStartWanderIslandDrop(
                            isWandering: true,
                            isAlreadyInVerticalAction: false,
                            verticalCooldownRemaining: _climbCooldown,
                            wanderPathPartialOrInvalid: wanderPathPartialOrInvalid,
                            wanderStuckOnIsland: _wanderStuckFlag,
                            hasLowerDropPoint: true,
                            currentY: transform.position.y,
                            lowerPointY: lowerDropPoint.y))
                    {
                        _wanderStuckFlag = false;
                        BeginLedgeDrop(lowerDropPoint, hasExplicitDropTarget: true);
                        TickDropStep(_dropTargetPos, moveSpeed, deltaTime);
                    }
                    else
                    {
                        _wanderCommitTimer += deltaTime;
                        bool hasUsableLongRangePath = _agent.pathStatus == NavMeshPathStatus.PathComplete
                            || _agent.pathStatus == NavMeshPathStatus.PathPartial;
                        bool keepLongRangeWanderPath = IsLargeMap()
                            && _hasWanderDestination
                            && _useNavMesh
                            && _agent != null
                            && _agent.enabled
                            && _agent.isOnNavMesh
                            && !_agent.pathPending
                            && _agent.hasPath
                            && hasUsableLongRangePath
                            && _agent.remainingDistance > 8f
                            && _wanderCommitTimer < 22f;

                        // On massive maps, a long wander route may initially truncate as PathPartial
                        // due to Detour's node pool; throttle refreshing the same destination when approaching the leg end.
                        if (_partialLegRefreshCooldown > 0f)
                        {
                            _partialLegRefreshCooldown = Mathf.Max(0f, _partialLegRefreshCooldown - deltaTime);
                        }

                        if (keepLongRangeWanderPath
                            && _agent.pathStatus == NavMeshPathStatus.PathPartial
                            && _agent.remainingDistance <= 28f
                            && _partialLegRefreshCooldown <= 0f)
                        {
                            _agent.SetDestination(_wanderDestination);
                            _partialLegRefreshCooldown = 1.5f;
                        }

                        if ((requestNewWanderPoint && !keepLongRangeWanderPath) || !_hasWanderDestination)
                        {
                            PickNewWanderDestination();
                        }

                        if (!_useNavMesh && _hasWanderDestination)
                        {
                            SteerDirectlyToward(_wanderDestination, moveSpeed, deltaTime);
                        }
                    }
                }
            }

            // Stuck recovery so wandering chasers never freeze against corners or isolated islands.
            if (!IsInVerticalAction)
            {
                _stuckTimer += deltaTime;
                if (_stuckTimer >= StuckCheckInterval)
                {
                    _stuckTimer = 0f;
                    float moved = Vector3.Distance(transform.position, _lastProgressPos);
                    _lastProgressPos = transform.position;
                    if (moved < StuckMinMovement && Brain.State == EvadeChaserState.Wander)
                    {
                        _wanderStuckFlag = true;
                        PickNewWanderDestination();
                    }
                    else if (moved >= StuckMinMovement)
                    {
                        _wanderStuckFlag = false;
                    }
                }
            }
        }

        public bool IsTouchingPosition(Vector3 playerPosition)
        {
            return IsTouchingPosition(playerPosition, EvadeChaserBrain.ContactDownRadius);
        }

        public bool IsTouchingPosition(Vector3 playerPosition, float contactRadius)
        {
            Vector3 pos = transform.position;
            return EvadeChaserBrain.IsWithinContactBounds(
                pos.x, pos.y, pos.z,
                playerPosition.x, playerPosition.y, playerPosition.z,
                contactRadius);
        }

        private void AbortVerticalAction(bool reattachNavMesh)
        {
            if (_isClimbing)
            {
                FinishClimb(reattachNavMesh);
            }
            else if (_isDropping)
            {
                FinishLedgeDrop(reattachNavMesh);
            }
        }

        private void DisableAgentForVerticalAction()
        {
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

        private void BeginClimb()
        {
            _isClimbing = true;
            _isDropping = false;
            _climbElapsed = 0f;
            _isStuckWhileChasing = false;
            _chaseStuckTimer = 0f;
            _lastChaseProgressPos = transform.position;
            _chaseProgressTracker.Reset();
            DisableAgentForVerticalAction();
        }

        private void BeginLedgeDrop(Vector3 dropTarget, bool hasExplicitDropTarget)
        {
            _surfaceHysteresis.RecordDropFromSurface(transform.position.x, transform.position.y, transform.position.z);
            _isDropping = true;
            _isClimbing = false;
            _dropElapsed = 0f;
            _dropVelocityY = EvadeChaserBrain.DropInitialJumpVelocityY;
            _dropTargetPos = dropTarget;
            _hasExplicitDropTarget = hasExplicitDropTarget;
            _isStuckWhileChasing = false;
            _chaseStuckTimer = 0f;
            _lastChaseProgressPos = transform.position;
            _chaseProgressTracker.Reset();
            DisableAgentForVerticalAction();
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
                ceilingBlocked = IsClimbBlockedByCeilingOrRoof(cur, targetPos, moveY);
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

            float nextX = cur.x + horizMove.x;
            float nextZ = cur.z + horizMove.z;
            float nextY = cur.y + moveY;
            if (_isClassicMallScene || _isMegaMallScene)
            {
                float maxPivotY = _isMegaMallScene
                    ? EvadeMallLayout.GetMaxChaserPivotY(nextX, nextZ)
                    : EvadeClassicMallLayout.GetMaxChaserPivotY(nextX, nextZ);
                nextY = EvadeChaserBrain.ClampToInteriorCeiling(nextY, maxPivotY, out bool hitMallCeiling);
                if (hitMallCeiling)
                {
                    ceilingBlocked = true;
                }
            }

            Vector3 nextPos = new Vector3(nextX, nextY, nextZ);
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
                if (hasWalkableBelow && Mathf.Abs(groundPoint.y - nextPos.y) <= 1.5f)
                {
                    transform.position = new Vector3(nextPos.x, groundPoint.y, nextPos.z);
                    FinishClimb(reattachNavMesh: true, abortedAtCeiling: false);
                }
                else
                {
                    FinishClimb(reattachNavMesh: true, abortedAtCeiling: ceilingBlocked);
                }
            }
        }

        private void TickDropStep(Vector3 targetPos, float moveSpeed, float deltaTime)
        {
            _dropElapsed += deltaTime;
            Vector3 cur = transform.position;
            Vector3 steerTarget = (_hasExplicitDropTarget && (_dropElapsed < 0.35f || Brain.State != EvadeChaserState.Chase))
                ? _dropTargetPos
                : targetPos;

            EvadeChaserBrain.ComputeLedgeDropStep(
                cur.x, cur.y, cur.z,
                steerTarget.x, steerTarget.y, steerTarget.z,
                moveSpeed,
                ref _dropVelocityY,
                deltaTime,
                out float moveX,
                out float moveY,
                out float moveZ);

            int mask = GetLosBlockMask();
            Vector3 horizMove = new Vector3(moveX, 0f, moveZ);
            float horizDist = horizMove.magnitude;
            if (horizDist > 0.0001f)
            {
                Vector3 horizDir = horizMove / horizDist;
                if (Physics.Raycast(
                    cur + Vector3.up * 1.25f,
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

            float nextX = cur.x + horizMove.x;
            float nextZ = cur.z + horizMove.z;
            float nextY = cur.y + moveY;

            // Sweep downward while falling so high-speed drops land cleanly on thin floors without tunneling.
            bool hitGroundBelow = false;
            Vector3 landingPoint = new Vector3(nextX, nextY, nextZ);
            if (_dropVelocityY <= 0f)
            {
                float sweepStartOffset = 0.65f;
                float sweepDist = sweepStartOffset + Mathf.Abs(moveY) + 0.35f;
                Vector3 sweepOrigin = new Vector3(nextX, cur.y + sweepStartOffset, nextZ);
                if (Physics.Raycast(sweepOrigin, Vector3.down, out RaycastHit downHit, sweepDist, mask, QueryTriggerInteraction.Ignore))
                {
                    hitGroundBelow = true;
                    landingPoint = downHit.point;
                    nextY = downHit.point.y;
                }
                else if (NavMesh.SamplePosition(landingPoint, out NavMeshHit navHit, 1.0f, NavMesh.AllAreas)
                    && Mathf.Abs(navHit.position.y - landingPoint.y) <= 0.65f)
                {
                    hitGroundBelow = true;
                    landingPoint = navHit.position;
                    nextY = navHit.position.y;
                }
            }

            transform.position = new Vector3(nextX, nextY, nextZ);

            if (EvadeChaserBrain.ShouldFinishLedgeDrop(_dropElapsed, _dropVelocityY, hitGroundBelow))
            {
                if (hitGroundBelow)
                {
                    transform.position = new Vector3(nextX, landingPoint.y, nextZ);
                }

                FinishLedgeDrop(reattachNavMesh: true);
            }
        }

        private void FinishClimb(bool reattachNavMesh, bool abortedAtCeiling = false)
        {
            _isClimbing = false;
            _climbElapsed = 0f;
            _climbCooldown = abortedAtCeiling
                ? EvadeChaserBrain.ClimbAbortCooldownSeconds
                : EvadeChaserBrain.ClimbCooldownSeconds;
            _isStuckWhileChasing = false;
            _chaseStuckTimer = 0f;
            _lastChaseProgressPos = transform.position;

            if (!reattachNavMesh)
            {
                return;
            }

            if (HasWalkableSurfaceBelow(transform.position, out Vector3 groundPoint)
                && Mathf.Abs(groundPoint.y - transform.position.y) <= 2.2f)
            {
                transform.position = new Vector3(transform.position.x, groundPoint.y, transform.position.z);
                TryReattachNavMeshAtCurrentElevation();
                return;
            }

            if (abortedAtCeiling)
            {
                // Drop back down cleanly onto the walkable floor NavMesh instead of sticking under a ceiling.
                _surfaceHysteresis.RecordDropFromSurface(transform.position.x, transform.position.y, transform.position.z);
                _isDropping = true;
                _dropElapsed = 0f;
                _dropVelocityY = -2.0f;
                _hasExplicitDropTarget = false;
                return;
            }

            TryReattachNavMeshAtCurrentElevation();
        }

        private void FinishLedgeDrop(bool reattachNavMesh)
        {
            _isDropping = false;
            _dropElapsed = 0f;
            _dropVelocityY = 0f;
            _hasExplicitDropTarget = false;
            _climbCooldown = Mathf.Max(_climbCooldown, EvadeChaserBrain.DropCooldownSeconds);
            _isStuckWhileChasing = false;
            _chaseStuckTimer = 0f;
            _lastChaseProgressPos = transform.position;
            _chaseProgressTracker.Reset();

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
            if (Brain.State == EvadeChaserState.Wander)
            {
                PickNewWanderDestination();
            }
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
            // Reattach to NavMesh at the current elevation whenever standing on a valid surface
            // (for example right after finishing a tall climb onto an upper floor or balcony).
            TryReattachNavMeshAtCurrentElevation();
        }

        private bool TryReattachNavMeshAtCurrentElevation()
        {
            if (!_mapHasNavMesh || _agent == null)
            {
                return false;
            }

            if (NavMesh.SamplePosition(transform.position, out NavMeshHit navHit, 2.5f, NavMesh.AllAreas)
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

        private bool IsClimbBlockedByCeilingOrRoof(Vector3 chaserPos, Vector3 targetPos, float riseDistance)
        {
            if (_isClassicMallScene || _isMegaMallScene)
            {
                // Never treat ceilings or the sealed mall roof as climb targets.
                float targetCeilingY = _isMegaMallScene
                    ? EvadeMallLayout.GetInteriorCeilingY(targetPos.x, targetPos.z)
                    : EvadeClassicMallLayout.GetInteriorCeilingY(targetPos.x, targetPos.z);
                if (targetPos.y >= targetCeilingY - 0.25f)
                {
                    return true;
                }

                float maxPivotY = _isMegaMallScene
                    ? EvadeMallLayout.GetMaxChaserPivotY(chaserPos.x, chaserPos.z)
                    : EvadeClassicMallLayout.GetMaxChaserPivotY(chaserPos.x, chaserPos.z);
                if (chaserPos.y >= maxPivotY - 0.05f)
                {
                    return true;
                }
            }

            int mask = GetLosBlockMask();
            float probeDist = Mathf.Max(0.25f, riseDistance) + 1.35f;
            return Physics.SphereCast(
                chaserPos + Vector3.up * 1.2f,
                0.45f,
                Vector3.up,
                out _,
                probeDist,
                mask,
                QueryTriggerInteraction.Ignore);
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

        private static readonly float[] DropFanAnglesDegrees = { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 110f, -110f };
        private static readonly float[] ImmediateEdgeProbeDistances = { 1.5f, 3.0f, 4.5f };
        private static readonly float[] InlandEdgeProbeDistances = { 7.5f, 11.5f, 16.0f };

        private static float ResolveTargetFloorY(Vector3 targetPos)
        {
            int mask = GetLosBlockMask();
            bool hasGroundHit = Physics.Raycast(
                targetPos + Vector3.up * 0.5f,
                Vector3.down,
                out RaycastHit groundHit,
                80f,
                mask,
                QueryTriggerInteraction.Ignore);
            return EvadeChaserBrain.ResolveTargetFloorY(
                targetPos.y,
                hasGroundHit,
                hasGroundHit ? groundHit.point.y : 0f);
        }

        private bool HasWallBlockingDirection(Vector3 horizDir, float distance)
        {
            if (horizDir.sqrMagnitude < 0.0001f)
            {
                return true;
            }

            // Probe at chest height (1.35m) so low balcony railings don't block leaps while solid walls do.
            return Physics.Raycast(
                transform.position + Vector3.up * 1.35f,
                horizDir,
                distance,
                GetLosBlockMask(),
                QueryTriggerInteraction.Ignore);
        }

        private bool HasLowerGroundAhead(Vector3 targetPos, float probeDist, out Vector3 dropPoint)
        {
            dropPoint = targetPos;
            Vector3 dir = targetPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f)
            {
                return false;
            }

            dir.Normalize();
            return TryProbeLowerGroundAt(transform.position + dir * probeDist, out dropPoint);
        }

        private bool TryProbeLowerGroundAt(Vector3 probePos, out Vector3 lowerPoint)
        {
            lowerPoint = probePos;
            int mask = GetLosBlockMask();
            float curY = transform.position.y;
            float thresholdY = curY - EvadeChaserBrain.DropAboveTargetFloorEpsilon;

            if (Physics.Raycast(
                new Vector3(probePos.x, curY + 0.6f, probePos.z),
                Vector3.down,
                out RaycastHit downHit,
                40f,
                mask,
                QueryTriggerInteraction.Ignore))
            {
                if (downHit.point.y < thresholdY)
                {
                    lowerPoint = downHit.point;
                    return true;
                }

                return false;
            }

            if (NavMesh.SamplePosition(
                new Vector3(probePos.x, curY - 3.0f, probePos.z),
                out NavMeshHit navHit,
                6.0f,
                NavMesh.AllAreas)
                && navHit.position.y < thresholdY)
            {
                lowerPoint = navHit.position;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Finds the nearest clear drop-off edge in the target's direction.
        /// Returns edgeIsImmediate=true when an open ledge drop is within 4.5m so the bot leaps
        /// immediately; otherwise probes further inland on large multi-floor slabs so the bot steers
        /// cleanly to the atrium/balcony edge before leaping.
        /// </summary>
        private bool TryFindNearestDropEdge(Vector3 targetPos, float targetFloorY, out Vector3 dropPoint, out bool edgeIsImmediate)
        {
            dropPoint = targetPos;
            edgeIsImmediate = false;

            Vector3 toTarget = targetPos - transform.position;
            toTarget.y = 0f;
            Vector3 baseDir;
            if (toTarget.sqrMagnitude >= 0.01f)
            {
                baseDir = toTarget.normalized;
            }
            else
            {
                baseDir = transform.forward;
                baseDir.y = 0f;
                baseDir = baseDir.sqrMagnitude >= 0.01f ? baseDir.normalized : Vector3.forward;
            }

            for (int d = 0; d < ImmediateEdgeProbeDistances.Length; d++)
            {
                float dist = ImmediateEdgeProbeDistances[d];
                for (int a = 0; a < DropFanAnglesDegrees.Length; a++)
                {
                    Vector3 dir = Quaternion.Euler(0f, DropFanAnglesDegrees[a], 0f) * baseDir;
                    if (HasWallBlockingDirection(dir, dist))
                    {
                        continue;
                    }

                    Vector3 probe = transform.position + dir * dist;
                    if (TryProbeLowerGroundAt(probe, out Vector3 lowerHit)
                        && lowerHit.y <= transform.position.y - EvadeChaserBrain.DropAboveTargetFloorEpsilon)
                    {
                        // Aim slightly past the edge so the launch clears the lip cleanly.
                        dropPoint = new Vector3(probe.x + dir.x * 1.0f, Mathf.Min(lowerHit.y, targetFloorY), probe.z + dir.z * 1.0f);
                        edgeIsImmediate = true;
                        return true;
                    }
                }
            }

            // Wide upper floor: find an open edge further out in the target's direction to steer toward first.
            for (int d = 0; d < InlandEdgeProbeDistances.Length; d++)
            {
                float dist = InlandEdgeProbeDistances[d];
                for (int a = 0; a < DropFanAnglesDegrees.Length; a++)
                {
                    Vector3 dir = Quaternion.Euler(0f, DropFanAnglesDegrees[a], 0f) * baseDir;
                    if (HasWallBlockingDirection(dir, dist))
                    {
                        continue;
                    }

                    Vector3 probe = transform.position + dir * dist;
                    if (TryProbeLowerGroundAt(probe, out _))
                    {
                        dropPoint = new Vector3(probe.x, transform.position.y, probe.z);
                        edgeIsImmediate = false;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool TryFindWanderLowerDropPoint(out Vector3 lowerDropPoint)
        {
            lowerDropPoint = transform.position;

            Vector3 baseDir = transform.forward;
            if (_hasWanderDestination)
            {
                Vector3 toWander = _wanderDestination - transform.position;
                toWander.y = 0f;
                if (toWander.sqrMagnitude > 0.04f)
                {
                    baseDir = toWander.normalized;
                }
            }

            baseDir.y = 0f;
            if (baseDir.sqrMagnitude < 0.01f)
            {
                baseDir = Vector3.forward;
            }
            else
            {
                baseDir.Normalize();
            }

            for (int d = 0; d < ImmediateEdgeProbeDistances.Length; d++)
            {
                float dist = ImmediateEdgeProbeDistances[d];
                for (int i = 0; i < 8; i++)
                {
                    float angle = (i % 2 == 0) ? (i / 2) * 45f : -((i + 1) / 2) * 45f;
                    Vector3 dir = Quaternion.Euler(0f, angle, 0f) * baseDir;
                    if (HasWallBlockingDirection(dir, dist))
                    {
                        continue;
                    }

                    Vector3 probe = transform.position + dir * dist;
                    if (TryProbeLowerGroundAt(probe, out Vector3 lowerHit))
                    {
                        // Prefer a point that actually has NavMesh or walkable ground below so we don't drop into a void.
                        if (NavMesh.SamplePosition(lowerHit, out NavMeshHit navHit, 4.0f, NavMesh.AllAreas)
                            && navHit.position.y < transform.position.y - EvadeChaserBrain.DropAboveTargetFloorEpsilon)
                        {
                            lowerDropPoint = navHit.position;
                            return true;
                        }

                        if (!_mapHasNavMesh)
                        {
                            lowerDropPoint = lowerHit;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private bool HasWallBlockingLedgeEdge(Vector3 targetPos)
        {
            Vector3 dir = targetPos - transform.position;
            dir.y = 0f;
            float distSq = dir.sqrMagnitude;
            if (distSq < 0.01f)
            {
                return false;
            }

            dir /= Mathf.Sqrt(distSq);
            // Probe at chest height (1.35m) so low balcony railings don't stop a leap off, while real solid walls do.
            return Physics.Raycast(transform.position + Vector3.up * 1.35f, dir, ObstacleProbeDistance, GetLosBlockMask(), QueryTriggerInteraction.Ignore);
        }

        private static float ComputeAgentPathLength(NavMeshPath path)
        {
            if (path == null || path.corners == null || path.corners.Length < 2)
            {
                return 0f;
            }

            float total = 0f;
            Vector3[] corners = path.corners;
            for (int i = 1; i < corners.Length; i++)
            {
                total += Vector3.Distance(corners[i - 1], corners[i]);
            }

            return total;
        }

        private static bool IsTargetAirborne(Vector3 targetPos)
        {
            return !Physics.Raycast(
                targetPos + Vector3.up * 0.35f,
                Vector3.down,
                1.45f,
                GetLosBlockMask(),
                QueryTriggerInteraction.Ignore);
        }

        private void ResolveGroundProjectedTarget(Vector3 targetPos, out Vector3 chaseDest, out bool useDirectFallback)
        {
            int mask = GetLosBlockMask();
            bool hasGroundHit = Physics.Raycast(
                targetPos + Vector3.up * 0.5f,
                Vector3.down,
                out RaycastHit groundHit,
                80f,
                mask,
                QueryTriggerInteraction.Ignore);
            Vector3 probePoint = hasGroundHit
                ? groundHit.point
                : new Vector3(targetPos.x, transform.position.y, targetPos.z);

            bool hasNavSample = NavMesh.SamplePosition(probePoint, out NavMeshHit navHit, 12f, NavMesh.AllAreas);
            if (!hasNavSample)
            {
                Vector3 sameHeightProbe = new Vector3(targetPos.x, transform.position.y, targetPos.z);
                hasNavSample = NavMesh.SamplePosition(sameHeightProbe, out navHit, 16f, NavMesh.AllAreas);
            }

            EvadeChaserBrain.ResolveChaseDestination(
                transform.position.y,
                targetPos.x,
                targetPos.y,
                targetPos.z,
                hasGroundHit,
                hasGroundHit ? groundHit.point.y : 0f,
                hasNavSample,
                hasNavSample ? navHit.position.x : 0f,
                hasNavSample ? navHit.position.y : 0f,
                hasNavSample ? navHit.position.z : 0f,
                out float destX,
                out float destY,
                out float destZ,
                out useDirectFallback);

            chaseDest = new Vector3(destX, destY, destZ);
        }

        private static bool HasWalkableSurfaceBelow(Vector3 position, out Vector3 groundPoint)
        {
            int mask = GetLosBlockMask();
            if (Physics.Raycast(position + Vector3.up * 0.8f, Vector3.down, out RaycastHit downHit, 2.0f, mask, QueryTriggerInteraction.Ignore))
            {
                groundPoint = downHit.point;
                return true;
            }

            if (NavMesh.SamplePosition(position, out NavMeshHit navHit, 2.0f, NavMesh.AllAreas)
                && Mathf.Abs(navHit.position.y - position.y) <= EvadeChaserBrain.ClimbNavMeshReattachMaxVerticalDelta)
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

        private static bool IsLargeMap()
        {
            return MapBound.Instance != null
                && (MapBound.Instance.size.x >= 240f || MapBound.Instance.size.z >= 240f);
        }

        private void PickNewWanderDestination()
        {
            _hasWanderDestination = false;
            _wanderCommitTimer = 0f;
            _partialLegRefreshCooldown = 0f;

            bool largeMap = IsLargeMap();
            float landmarkChance = largeMap ? 0.85f : 0.6f;

            if (MapBound.Instance != null && MapBound.Instance.spawnPos != null && MapBound.Instance.spawnPos.Count > 0)
            {
                // Often pick a random map spawn landmark so chasers disperse across the whole map.
                if (Random.value < landmarkChance)
                {
                    int spawnCount = MapBound.Instance.spawnPos.Count;
                    int rolls = largeMap ? 4 : 1;
                    Transform bestAnchor = null;
                    float bestDistSq = -1f;
                    const float desiredLargeMinDistSq = 60f * 60f;

                    for (int r = 0; r < rolls; r++)
                    {
                        Transform candidate = MapBound.Instance.spawnPos[Random.Range(0, spawnCount)];
                        if (candidate == null)
                        {
                            continue;
                        }

                        float distSq = (candidate.position - transform.position).sqrMagnitude;
                        if (distSq > bestDistSq)
                        {
                            bestDistSq = distSq;
                            bestAnchor = candidate;
                        }

                        if (!largeMap || distSq >= desiredLargeMinDistSq)
                        {
                            break;
                        }
                    }

                    if (bestAnchor != null)
                    {
                        if (_useNavMesh && _agent != null && _agent.enabled && _agent.isOnNavMesh)
                        {
                            if (NavMesh.SamplePosition(bestAnchor.position, out NavMeshHit spawnHit, 6f, NavMesh.AllAreas))
                            {
                                _wanderDestination = spawnHit.position;
                                _hasWanderDestination = true;
                                _agent.SetDestination(_wanderDestination);
                                return;
                            }
                        }
                        else
                        {
                            _wanderDestination = ProjectToGround(bestAnchor.position);
                            _hasWanderDestination = true;
                            return;
                        }
                    }
                }
            }

            float localProbeRadius = largeMap ? 55f : 24f;
            if (_useNavMesh && _agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    Vector3 randomOffset = Random.insideUnitSphere * localProbeRadius;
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
                Vector3 randomOffset = Random.insideUnitSphere * (largeMap ? 45f : 20f);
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

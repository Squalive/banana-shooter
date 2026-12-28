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
    /// with a direct-steering ground-projected fallback when running on a map without a baked NavMesh.
    /// </summary>
    public sealed class EvadeChaserServer : MonoBehaviour
    {
        private const float StuckCheckInterval = 1.5f;
        private const float StuckMinMovement = 0.45f;
        private const float DestinationUpdateInterval = 0.12f;

        private static int _losBlockMask = -1;

        public ushort ChaserId { get; private set; }
        public byte VariantIndex { get; private set; }
        public bool UsingNavMesh => _useNavMesh;
        public EvadeChaserBrain Brain { get; } = new EvadeChaserBrain();

        private NavMeshAgent _agent;
        private bool _useNavMesh;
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

            if (foundNavMesh)
            {
                _agent = gameObject.AddComponent<NavMeshAgent>();
                _agent.radius = 0.55f;
                _agent.height = 2.4f;
                _agent.acceleration = 32f;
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
            _lastProgressPos = startPos;
            _stuckTimer = 0f;
            _destinationTimer = 0f;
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
            if (_useNavMesh)
            {
                if (_agent == null || !_agent.enabled)
                {
                    _useNavMesh = false;
                }
                else if (!_agent.isOnNavMesh)
                {
                    if (NavMesh.SamplePosition(transform.position, out NavMeshHit recoverHit, 8f, NavMesh.AllAreas)
                        && _agent.Warp(recoverHit.position)
                        && _agent.isOnNavMesh)
                    {
                        // Recovered onto NavMesh cleanly.
                    }
                    else
                    {
                        // Gracefully fall back to direct steering instead of freezing.
                        _agent.enabled = false;
                        _useNavMesh = false;
                    }
                }
            }

            // Apply knockback slide while staggered.
            if (Brain.StaggerRemaining > 0f)
            {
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
            if (_useNavMesh && _agent != null && _agent.isOnNavMesh)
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
            if (_useNavMesh && _agent != null && _agent.enabled)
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
                    if (_useNavMesh && _agent != null && _agent.isOnNavMesh)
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
            }
            else
            {
                if (requestNewWanderPoint || !_hasWanderDestination)
                {
                    PickNewWanderDestination();
                }

                if (!_useNavMesh && _hasWanderDestination)
                {
                    SteerDirectlyToward(_wanderDestination, moveSpeed, deltaTime);
                }
            }

            // Stuck recovery so chasers never freeze against corners or ledges.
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
            Vector3 diff = playerPosition - transform.position;
            float horizontalSq = diff.x * diff.x + diff.z * diff.z;
            float vertical = Mathf.Abs(diff.y);
            float radius = EvadeChaserBrain.ContactDownRadius;
            return horizontalSq <= radius * radius && vertical <= 2.3f;
        }

        private void BuildCandidates(System.Func<ushort, bool> canTargetPlayer)
        {
            _candidates.Clear();
            Vector3 eyePos = transform.position + Vector3.up * 1.6f;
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

            Vector3 nextPos = ProjectToGround(transform.position + step);
            transform.position = nextPos;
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

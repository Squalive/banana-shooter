using System.Collections.Generic;
using MapEditor;
using Multiplayer.Entity.Server;
using UnityEngine;
using UnityEngine.AI;

namespace Evade
{
    /// <summary>
    /// Server-authoritative nextbot chaser driven by NavMeshAgent and EvadeChaserBrain.
    /// </summary>
    public sealed class EvadeChaserServer : MonoBehaviour
    {
        private const float StuckCheckInterval = 1.5f;
        private const float StuckMinMovement = 0.45f;
        private const float DestinationUpdateInterval = 0.12f;

        private static int _losBlockMask = -1;

        public ushort ChaserId { get; private set; }
        public byte VariantIndex { get; private set; }
        public EvadeChaserBrain Brain { get; } = new EvadeChaserBrain();

        private NavMeshAgent _agent;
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

            Vector3 navPos = NavMesh.SamplePosition(spawnPosition, out NavMeshHit hit, 12f, NavMesh.AllAreas)
                ? hit.position
                : spawnPosition;

            transform.position = navPos;
            _agent = gameObject.AddComponent<NavMeshAgent>();
            _agent.radius = 0.55f;
            _agent.height = 2.4f;
            _agent.acceleration = 32f;
            _agent.angularSpeed = 720f;
            _agent.stoppingDistance = 0.25f;
            _agent.autoBraking = false;
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            _agent.speed = EvadeChaserBrain.BaseWanderSpeed * _speedMultiplier;
            _agent.Warp(navPos);

            Brain.ResetToWander();
            _lastProgressPos = navPos;
            _stuckTimer = 0f;
            _destinationTimer = 0f;
            PickNewWanderDestination();
        }

        public void SetSpeedMultiplier(float multiplier)
        {
            _speedMultiplier = multiplier > 0.1f ? multiplier : 1f;
            if (_agent != null && _agent.enabled)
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

            flat.Normalize();
            _knockbackVelocity = flat * impulseSpeed;
            Brain.TriggerStagger(staggerSeconds);

            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.ResetPath();
                _agent.velocity = Vector3.zero;
            }
        }

        public void TickServer(float deltaTime, bool chasingAllowed, System.Func<ushort, bool> canTargetPlayer)
        {
            if (_agent == null)
            {
                return;
            }

            if (!_agent.isOnNavMesh)
            {
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit recoverHit, 8f, NavMesh.AllAreas))
                {
                    _agent.Warp(recoverHit.position);
                }
                else
                {
                    return;
                }
            }

            // Apply knockback slide while staggered.
            if (Brain.StaggerRemaining > 0f)
            {
                if (_knockbackVelocity.sqrMagnitude > 0.04f)
                {
                    Vector3 proposed = transform.position + _knockbackVelocity * deltaTime;
                    if (NavMesh.SamplePosition(proposed, out NavMeshHit slideHit, 2.5f, NavMesh.AllAreas))
                    {
                        _agent.Warp(slideHit.position);
                    }

                    _knockbackVelocity = Vector3.MoveTowards(_knockbackVelocity, Vector3.zero, 24f * deltaTime);
                }

                Brain.Update(deltaTime, null, false, out _);
                _agent.speed = Brain.GetMoveSpeed(_speedMultiplier);
                return;
            }

            _knockbackVelocity = Vector3.zero;

            if (!chasingAllowed)
            {
                // During countdown, remain poised without hunting players.
                _agent.speed = 0f;
                if (_agent.hasPath)
                {
                    _agent.ResetPath();
                }

                return;
            }

            BuildCandidates(canTargetPlayer);

            bool reachedWander = !_hasWanderDestination
                || (!_agent.pathPending && _agent.remainingDistance <= 1.6f);

            Brain.Update(deltaTime, _candidates, reachedWander, out bool requestNewWanderPoint);
            _agent.speed = Brain.GetMoveSpeed(_speedMultiplier);

            _destinationTimer -= deltaTime;
            if (Brain.State == EvadeChaserState.Chase && Brain.HasTarget)
            {
                if (ServerPlayer.list.TryGetValue(Brain.TargetPlayerId, out ServerPlayer targetPlayer)
                    && targetPlayer != null
                    && targetPlayer.PlayerTransform != null)
                {
                    if (_destinationTimer <= 0f)
                    {
                        _destinationTimer = DestinationUpdateInterval;
                        Vector3 targetPos = targetPlayer.PlayerTransform.position;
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
            }
            else
            {
                if (requestNewWanderPoint || !_hasWanderDestination)
                {
                    PickNewWanderDestination();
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

            foreach (KeyValuePair<ushort, ServerPlayer> kv in ServerPlayer.list)
            {
                ServerPlayer player = kv.Value;
                if (player == null || player.PlayerTransform == null)
                {
                    continue;
                }

                bool targetable = !player.specting && !player.Dead && player.Health > 0;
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
                // Half the time pick a random map spawn landmark so chasers roam across the whole map.
                if (Random.value < 0.6f)
                {
                    int idx = Random.Range(0, MapBound.Instance.spawnPos.Count);
                    Transform anchor = MapBound.Instance.spawnPos[idx];
                    if (anchor != null && NavMesh.SamplePosition(anchor.position, out NavMeshHit spawnHit, 6f, NavMesh.AllAreas))
                    {
                        _wanderDestination = spawnHit.position;
                        _hasWanderDestination = true;
                        _agent.SetDestination(_wanderDestination);
                        return;
                    }
                }
            }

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

        public static bool SampleNavMeshPoint(Vector3 origin, float maxDistance, out bool success)
        {
            success = NavMesh.SamplePosition(origin, out _, maxDistance, NavMesh.AllAreas);
            return success;
        }
    }
}

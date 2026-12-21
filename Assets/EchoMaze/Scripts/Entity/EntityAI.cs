using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace EchoMaze
{
    public enum EntityState
    {
        Dormant,
        Investigating,
        Searching,
        Hunting,
        Returning
    }

    /// <summary>
    /// Sound-hunting entity AI.
    /// Strict rule: learns about the player ONLY through NoiseSystem.Emit(position, loudness)
    /// and close-range physical contact (&lt;= 1 m with line of sight). Never reads the player's
    /// transform outside catchRange.
    /// Awareness decay / cooldown phase concept adapted from UnitySensorySystem (Apache-2.0, ntk4).
    /// </summary>
    public class EntityAI : MonoBehaviour
    {
        [SerializeField] private EntityConfig config;
        [SerializeField] private Transform[] patrolPoints;
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private EntityProceduralAudio proceduralAudio;
        [SerializeField] private string playerTag = "Player";

        public EntityState State { get; private set; } = EntityState.Dormant;
        public Vector3 LastNoisePosition { get; private set; }
        public Vector3 CurrentTargetPosition { get; private set; }
        public float LastNoiseLoudness { get; private set; }
        public float TimeSinceLastNoise { get; private set; } = float.MaxValue;
        public float HearingMultiplier { get; private set; } = 1.0f;
        public float SearchTimeRemaining { get; private set; }

        public event Action<EntityState, EntityState> OnStateChanged;
        public event Action<Vector3> OnNoiseHeard;
        public event Action OnPlayerCaught;

        private Vector3 _homePosition;
        private int _patrolIndex;
        private float _stateTimer;
        private float _huntNoNoiseTimer;
        private float _patrolWaitTimer;
        private bool _hasTarget;
        private bool _caughtThisContact;
        private float _simTime;
        private float _searchDurationBonus;
        private float _patrolBiasWeight;
        private Vector3? _biasedPatrolTarget;
        private readonly Queue<float> _recentNoiseTimes = new Queue<float>();
        private readonly Collider[] _catchBuffer = new Collider[8];
        private System.Random _rng = new System.Random(9001);

        public void Configure(
            EntityConfig entityConfig,
            Transform[] waypoints,
            NavMeshAgent navAgent,
            EntityProceduralAudio audioDriver,
            string targetTag = "Player")
        {
            config = entityConfig;
            patrolPoints = waypoints;
            agent = navAgent;
            proceduralAudio = audioDriver;
            playerTag = targetTag;
            HearingMultiplier = config != null ? config.baseHearingMultiplier : 1f;
            _homePosition = transform.position;
        }

        private void Awake()
        {
            _homePosition = transform.position;
            if (agent == null)
            {
                agent = GetComponent<NavMeshAgent>();
            }
            if (proceduralAudio == null)
            {
                proceduralAudio = GetComponent<EntityProceduralAudio>();
            }
            if (config != null)
            {
                HearingMultiplier = config.baseHearingMultiplier;
                proceduralAudio?.Initialize(config);
            }
        }

        private void OnEnable()
        {
            NoiseSystem.OnNoiseEmitted += HandleNoise;
            if (_boundEcho != null) _boundEcho.OnVisibilityEnded += HandleEchoEnded;
        }

        private void OnDisable()
        {
            NoiseSystem.OnNoiseEmitted -= HandleNoise;
            if (_boundEcho != null) _boundEcho.OnVisibilityEnded -= HandleEchoEnded;
        }

        private void Update()
        {
            if (GamePauseController.IsPaused || config == null)
            {
                proceduralAudio?.TickAudio(State, 0f, 0f);
                return;
            }

            Advance(Time.deltaTime);
            CheckCloseRangeCatch();

            float speed = HasActiveAgent() ? agent.velocity.magnitude : 0f;
            proceduralAudio?.TickAudio(State, speed, Time.deltaTime);
        }

        /// <summary>
        /// Evaluates a NoiseSystem event. Ignores sounds outside effective hearing range.
        /// Moves strictly to the noise's world position — never reads any player Transform.
        /// </summary>
        public void HandleNoise(NoiseEvent noise)
        {
            if (config == null || GamePauseController.IsPaused || noise.IsMimic)
            {
                return;
            }

            float effectiveLoudness = noise.Loudness * Mathf.Clamp(HearingMultiplier, 0.1f, config.maxHearingMultiplier);

            Vector3 earPos = transform.position + Vector3.up * config.eyeHeight;
            if (IsOccludedByWall(earPos, noise.Position))
            {
                effectiveLoudness *= config.wallAttenuationFactor;
            }

            float distance = Vector3.Distance(transform.position, noise.Position);
            if (distance > effectiveLoudness)
            {
                return;
            }

            LastNoisePosition = noise.Position;
            LastNoiseLoudness = noise.Loudness;
            TimeSinceLastNoise = 0f;
            _huntNoNoiseTimer = 0f;

            // Prune escalation history window
            _recentNoiseTimes.Enqueue(_simTime);
            while (_recentNoiseTimes.Count > 0 && (_simTime - _recentNoiseTimes.Peek()) > config.escalationWindowSeconds)
            {
                _recentNoiseTimes.Dequeue();
            }

            bool closeLoud = distance <= config.huntTriggerDistance && noise.Loudness >= config.huntMinLoudness;
            bool escalated = _recentNoiseTimes.Count >= config.noisesToEscalate &&
                             (State == EntityState.Investigating || State == EntityState.Searching || State == EntityState.Hunting);

            if (closeLoud || escalated)
            {
                TransitionTo(EntityState.Hunting);
                SetDestination(LastNoisePosition, config.huntSpeed);
            }
            else
            {
                TransitionTo(EntityState.Investigating);
                SetDestination(LastNoisePosition, config.investigateSpeed);
            }

            OnNoiseHeard?.Invoke(LastNoisePosition);
        }

        /// <summary>
        /// Deterministic state update driven by scaled game time.
        /// Exposed for PlayMode testing without waiting real minutes.
        /// </summary>
        public void Advance(float scaledDeltaTime)
        {
            if (config == null || scaledDeltaTime <= 0f)
            {
                return;
            }

            _simTime += scaledDeltaTime;
            if (TimeSinceLastNoise < float.MaxValue)
            {
                TimeSinceLastNoise += scaledDeltaTime;
            }

            switch (State)
            {
                case EntityState.Dormant:
                    UpdateDormant(scaledDeltaTime);
                    break;
                case EntityState.Investigating:
                    UpdateInvestigating(scaledDeltaTime);
                    break;
                case EntityState.Searching:
                    UpdateSearching(scaledDeltaTime);
                    break;
                case EntityState.Hunting:
                    UpdateHunting(scaledDeltaTime);
                    break;
                case EntityState.Returning:
                    UpdateReturning();
                    break;
            }
        }

        /// <summary>
        /// Simulates reaching the current navigation target (used by non-NavMesh unit tests).
        /// </summary>
        public void ForceArriveAtTarget()
        {
            if (!_hasTarget)
            {
                return;
            }

            transform.position = CurrentTargetPosition;
        }

        public void ConfigureWaypointsAndHome(Transform[] waypoints, Vector3 homePos)
        {
            patrolPoints = waypoints;
            _homePosition = homePos;
            ResetToHome();
        }

        public void ResetToHome()
        {
            if (HasActiveAgent())
            {
                agent.Warp(_homePosition);
            }
            else
            {
                transform.position = _homePosition;
            }

            _hasTarget = false;
            _caughtThisContact = false;
            _recentNoiseTimes.Clear();
            _stateTimer = 0f;
            _huntNoNoiseTimer = 0f;
            SearchTimeRemaining = 0f;
            TransitionTo(EntityState.Dormant);
        }

        /// <summary>
        /// Checks strictly within catchRadius (1 m) using Physics.OverlapSphere + LOS raycast.
        /// Never queries a player reference outside contact distance.
        /// </summary>
        public void BindEchoEvents(EchoController echo)
        {
            if (_boundEcho != null)
            {
                _boundEcho.OnVisibilityEnded -= HandleEchoEnded;
            }
            _boundEcho = echo;
            if (_boundEcho != null && isActiveAndEnabled)
            {
                _boundEcho.OnVisibilityEnded += HandleEchoEnded;
            }
        }

        private EchoController _boundEcho;

        private void HandleEchoEnded()
        {
            // When darkness falls, if the entity previously heard a sound, keep stalking toward
            // that LAST KNOWN noise position (never reads live player transform).
            if (TimeSinceLastNoise < config.escalationWindowSeconds * 1.5f &&
                (State == EntityState.Dormant || State == EntityState.Returning))
            {
                TransitionTo(EntityState.Investigating);
                SetDestination(LastNoisePosition, config.investigateSpeed);
            }
        }

        public bool CheckCloseRangeCatch()
        {
            if (config == null || GamePauseController.IsPaused || !GamePauseController.IsGameplayActive)
            {
                return false;
            }

            int hits = Physics.OverlapSphereNonAlloc(
                transform.position + Vector3.up * 0.9f,
                config.catchRadius,
                _catchBuffer,
                ~0,
                QueryTriggerInteraction.Ignore);

            bool foundValidPlayer = false;
            for (int i = 0; i < hits; i++)
            {
                Collider col = _catchBuffer[i];
                if (col == null || col.transform == transform || col.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (!col.CompareTag(playerTag))
                {
                    continue;
                }

                Vector3 eyePos = transform.position + Vector3.up * config.eyeHeight;
                Vector3 targetPos = col.bounds.center;
                if (Vector3.Distance(transform.position, new Vector3(targetPos.x, transform.position.y, targetPos.z)) > config.catchRadius + 0.1f)
                {
                    continue;
                }

                if (!IsOccludedByWall(eyePos, targetPos, col.transform))
                {
                    foundValidPlayer = true;
                    break;
                }
            }

            if (foundValidPlayer && !_caughtThisContact)
            {
                _caughtThisContact = true;
                OnPlayerCaught?.Invoke();
                return true;
            }

            if (!foundValidPlayer)
            {
                _caughtThisContact = false;
            }

            return false;
        }

        public float EffectiveSearchDuration => config != null ? config.searchDurationSeconds + _searchDurationBonus : 0f;
        public float PatrolBiasWeight => _patrolBiasWeight;
        public Vector3? BiasedPatrolTarget => _biasedPatrolTarget;

        private void UpdateDormant(float dt)
        {
            if (!_hasTarget)
            {
                _patrolWaitTimer -= dt;
                if (_patrolWaitTimer <= 0f)
                {
                    if (_biasedPatrolTarget.HasValue && _patrolBiasWeight > 0f && _rng.NextDouble() < _patrolBiasWeight)
                    {
                        Vector3 zone = _biasedPatrolTarget.Value;
                        if (HasActiveAgent() && NavMesh.SamplePosition(zone, out NavMeshHit hit, 3.0f, NavMesh.AllAreas))
                        {
                            zone = hit.position;
                        }
                        SetDestination(zone, config.patrolSpeed);
                        return;
                    }

                    if (patrolPoints != null && patrolPoints.Length > 0)
                    {
                        Transform wp = patrolPoints[_patrolIndex % patrolPoints.Length];
                        _patrolIndex = (_patrolIndex + 1) % patrolPoints.Length;
                        if (wp != null)
                        {
                            SetDestination(wp.position, config.patrolSpeed);
                        }
                    }
                }
            }
            else if (HasArrived())
            {
                _hasTarget = false;
                _patrolWaitTimer = config.patrolWaitSeconds;
            }
        }

        private void UpdateInvestigating(float dt)
        {
            if (HasArrived())
            {
                _stateTimer += dt;
                if (_stateTimer >= config.investigatePauseSeconds)
                {
                    EnterSearching();
                }
            }
        }

        private void UpdateSearching(float dt)
        {
            SearchTimeRemaining -= dt;
            if (SearchTimeRemaining <= 0f)
            {
                // Lost the trail -> return home
                SearchTimeRemaining = 0f;
                TransitionTo(EntityState.Returning);
                SetDestination(GetReturnDestination(), config.returnSpeed);
                return;
            }

            if (!_hasTarget || HasArrived())
            {
                Vector3 nextSpot = PickSearchPointAround(LastNoisePosition);
                SetDestination(nextSpot, config.searchSpeed);
            }
        }

        private void UpdateHunting(float dt)
        {
            _huntNoNoiseTimer += dt;
            if (HasArrived() || _huntNoNoiseTimer >= config.huntMaxTimeWithoutNoise)
            {
                // Reached last known noise position or trail went cold -> drop to Searching
                EnterSearching();
            }
        }

        private void UpdateReturning()
        {
            if (HasArrived())
            {
                _hasTarget = false;
                _patrolWaitTimer = config.patrolWaitSeconds;
                TransitionTo(EntityState.Dormant);
            }
        }

        private void EnterSearching()
        {
            SearchTimeRemaining = config.searchDurationSeconds + _searchDurationBonus;
            TransitionTo(EntityState.Searching);
            SetDestination(PickSearchPointAround(LastNoisePosition), config.searchSpeed);
        }

        private void TransitionTo(EntityState next)
        {
            if (State == next)
            {
                _stateTimer = 0f;
                return;
            }

            EntityState prev = State;
            State = next;
            _stateTimer = 0f;
            OnStateChanged?.Invoke(prev, next);
        }

        private void SetDestination(Vector3 target, float speed)
        {
            CurrentTargetPosition = target;
            _hasTarget = true;

            if (HasActiveAgent())
            {
                agent.speed = speed;
                agent.SetDestination(target);
            }
        }

        private bool HasArrived()
        {
            if (!_hasTarget)
            {
                return true;
            }

            if (HasActiveAgent())
            {
                if (agent.pathPending)
                {
                    return false;
                }

                float stopDist = Mathf.Max(agent.stoppingDistance, config.arrivalDistance);
                return agent.remainingDistance <= stopDist;
            }

            Vector3 flatSelf = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 flatTarget = new Vector3(CurrentTargetPosition.x, 0f, CurrentTargetPosition.z);
            return Vector3.Distance(flatSelf, flatTarget) <= config.arrivalDistance;
        }

        private Vector3 PickSearchPointAround(Vector3 center)
        {
            float angle = (float)_rng.NextDouble() * Mathf.PI * 2f;
            float dist = (float)_rng.NextDouble() * config.searchRadius;
            Vector3 candidate = center + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);

            if (HasActiveAgent() && NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            {
                return hit.position;
            }

            return candidate;
        }

        private Vector3 GetReturnDestination()
        {
            if (patrolPoints != null && patrolPoints.Length > 0 && patrolPoints[0] != null)
            {
                return patrolPoints[0].position;
            }
            return _homePosition;
        }

        private bool IsOccludedByWall(Vector3 from, Vector3 to, Transform allowedHit = null)
        {
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            if (dist < 0.05f)
            {
                return false;
            }

            if (Physics.Raycast(from, dir / dist, out RaycastHit hit, dist, config.obstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform))
                {
                    return false;
                }
                if (allowedHit != null && (hit.transform == allowedHit || hit.transform.IsChildOf(allowedHit)))
                {
                    return false;
                }
                if (hit.collider.CompareTag(playerTag))
                {
                    return false;
                }
                return true;
            }

            return false;
        }

        private bool HasActiveAgent()
        {
            return agent != null && agent.enabled && agent.isOnNavMesh;
        }

        public void SetHearingMultiplier(float multiplier)
        {
            float max = config != null ? config.maxHearingMultiplier : 1.5f;
            HearingMultiplier = Mathf.Clamp(multiplier, 0.5f, max);
        }

        /// <summary>
        /// Applies capped deterministic adaptation values computed from past NoiseSystem events.
        /// Never receives the player's live transform.
        /// </summary>
        public void SetAdaptationModifiers(
            float hearingMultiplier,
            float searchDurationBonusSeconds,
            float patrolBiasWeight,
            Vector3? coarseHotZoneTarget)
        {
            SetHearingMultiplier(hearingMultiplier);
            _searchDurationBonus = Mathf.Max(0f, searchDurationBonusSeconds);
            _patrolBiasWeight = Mathf.Clamp01(patrolBiasWeight);
            _biasedPatrolTarget = coarseHotZoneTarget;
        }
    }
}

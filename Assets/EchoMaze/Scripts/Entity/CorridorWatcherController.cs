using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace EchoMaze
{
    /// <summary>
    /// Signature Corridor Watcher controller.
    /// Occasionally places the gaunt silhouette motionless at a valid distant corridor point
    /// facing the clap origin so the player catches a rare glimpse during an echo pulse.
    /// Strict rules:
    ///   - Never spawns point-blank (&lt; minDistance).
    ///   - Never spawns inside walls (verified on NavMesh + clearance).
    ///   - Never teleports visibly (only positions before/at start of an echo, disappears when darkness returns).
    /// </summary>
    public class CorridorWatcherController : MonoBehaviour
    {
        [SerializeField] private EchoController echoController;
        [SerializeField] private EntityAI entityAI;
        [SerializeField] private CreatureAnimator creatureAnimator;
        [SerializeField] private float minWatcherDistance = 7.5f;
        [SerializeField] private float maxWatcherDistance = 14.5f;
        [SerializeField] private float watcherCooldownSeconds = 22f;
        [SerializeField] private float watcherChance = 0.55f;
        [SerializeField] private float closeRevealDistance = 12.5f;
        [SerializeField] private LayerMask obstacleMask = ~0;

        public bool IsWatching { get; private set; }
        public int WatchEncounterCount { get; private set; }
        public Vector3 LastWatcherPosition { get; private set; }

        private readonly List<Vector3> _watcherSpots = new List<Vector3>();
        private float _cooldownTimer;
        private float _watchTimer;
        private Vector3 _watchOrigin;
        private readonly System.Random _rng = new System.Random(3033);

        public void Configure(
            EchoController echo,
            EntityAI entity,
            CreatureAnimator animator,
            IEnumerable<Vector3> validCorridorSpots)
        {
            echoController = echo;
            entityAI = entity;
            creatureAnimator = animator;
            SetWatcherSpots(validCorridorSpots);
        }

        public void SetWatcherSpots(IEnumerable<Vector3> spots)
        {
            _watcherSpots.Clear();
            if (spots == null) return;
            foreach (Vector3 s in spots)
            {
                _watcherSpots.Add(s);
            }
        }

        private void OnEnable()
        {
            if (echoController != null)
            {
                echoController.OnClapTriggered += HandleClapTriggered;
                echoController.OnVisibilityEnded += HandleEchoEnded;
            }
        }

        private void OnDisable()
        {
            if (echoController != null)
            {
                echoController.OnClapTriggered -= HandleClapTriggered;
                echoController.OnVisibilityEnded -= HandleEchoEnded;
            }
        }

        private void Update()
        {
            if (GamePauseController.IsPaused || !GamePauseController.IsGameplayActive)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= dt;
            }

            if (IsWatching)
            {
                _watchTimer -= dt;
                if (_watchTimer <= 0f)
                {
                    EndWatch();
                    return;
                }

                // Keep motionless facing toward the echo origin (NOT live tracking player transform)
                Vector3 lookDir = _watchOrigin - transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                }

                creatureAnimator?.SetVisualReveal(true);
                creatureAnimator?.TickAnimation(CreaturePose.Watch, 0f, dt);
            }
            else
            {
                UpdateNormalVisibility(dt);
            }
        }

        public bool TryStartWatch(Vector3 echoOrigin, bool ignoreChance = false)
        {
            if (entityAI == null || _watcherSpots.Count == 0)
            {
                return false;
            }

            if (!ignoreChance && (_cooldownTimer > 0f || entityAI.State == EntityState.Hunting))
            {
                return false;
            }

            if (!ignoreChance && _rng.NextDouble() > watcherChance)
            {
                return false;
            }

            if (!TryPickValidSpot(echoOrigin, out Vector3 chosen))
            {
                return false;
            }

            // Place creature at distant corridor end before echo expands over it
            NavMeshAgent agent = GetComponent<NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.ResetPath();
                agent.Warp(chosen);
            }
            else
            {
                transform.position = chosen;
            }

            Vector3 faceDir = echoOrigin - chosen;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
            }

            IsWatching = true;
            _watchOrigin = echoOrigin;
            _watchTimer = 9.2f;
            _cooldownTimer = watcherCooldownSeconds;
            LastWatcherPosition = chosen;
            WatchEncounterCount++;

            creatureAnimator?.SetVisualReveal(true);
            return true;
        }

        public void EndWatch()
        {
            if (!IsWatching) return;
            IsWatching = false;
            _watchTimer = 0f;
            // Disappear into darkness once echo fades
            creatureAnimator?.SetVisualReveal(false);
        }

        private void HandleClapTriggered(Vector3 origin)
        {
            TryStartWatch(origin, false);
        }

        private void HandleEchoEnded()
        {
            if (IsWatching)
            {
                EndWatch();
            }
        }

        private void UpdateNormalVisibility(float dt)
        {
            if (creatureAnimator == null || entityAI == null)
            {
                return;
            }

            // Mode A: Invisible Presence most of the time.
            // Mode B: Rare silhouette reveal ONLY during an active echo pulse within distance.
            bool echoVisible = echoController != null && echoController.State == EchoState.Visible;
            bool nearEcho = echoVisible && Vector3.Distance(transform.position, echoController.LastClapPosition) <= closeRevealDistance;
            creatureAnimator.SetVisualReveal(nearEcho);

            NavMeshAgent agent = GetComponent<NavMeshAgent>();
            float speed = (agent != null && agent.enabled && agent.isOnNavMesh) ? agent.velocity.magnitude : 0f;
            CreaturePose pose = entityAI.State == EntityState.Hunting
                ? CreaturePose.Hunt
                : (speed > 0.25f ? CreaturePose.Walk : CreaturePose.Idle);

            creatureAnimator.TickAnimation(pose, speed, dt);
        }

        private bool TryPickValidSpot(Vector3 echoOrigin, out Vector3 bestSpot)
        {
            var candidates = new List<Vector3>();
            for (int i = 0; i < _watcherSpots.Count; i++)
            {
                Vector3 p = _watcherSpots[i];
                float d = Vector3.Distance(echoOrigin, p);
                if (d < minWatcherDistance || d > maxWatcherDistance)
                {
                    continue;
                }

                // Never spawn directly inside geometry or on top of walls
                if (Physics.CheckSphere(p + Vector3.up * 1.1f, 0.38f, obstacleMask, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                candidates.Add(p);
            }

            if (candidates.Count == 0)
            {
                bestSpot = Vector3.zero;
                return false;
            }

            // Prefer spots with unobstructed sightline to echoOrigin so silhouette reads cleanly in corridor
            var visibleCandidates = new List<Vector3>();
            for (int i = 0; i < candidates.Count; i++)
            {
                Vector3 from = echoOrigin + Vector3.up * 0.2f;
                Vector3 to = candidates[i] + Vector3.up * 1.4f;
                if (!Physics.Linecast(from, to, obstacleMask, QueryTriggerInteraction.Ignore))
                {
                    visibleCandidates.Add(candidates[i]);
                }
            }

            var pool = visibleCandidates.Count > 0 ? visibleCandidates : candidates;
            bestSpot = pool[_rng.Next(pool.Count)];
            return true;
        }
    }
}

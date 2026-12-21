using System;
using System.Collections.Generic;
using UnityEngine;

namespace EchoMaze
{
    /// <summary>
    /// Deterministic (no ML) habit tracker.
    /// Infers claps, sprinting, walking, revisited areas, reused routes, and stillness
    /// STRICTLY from NoiseSystem.Emit(position, loudness) — never reads any player Transform.
    /// Outputs capped hearing, search-duration, and coarse hot-zone patrol bias values to EntityAI.
    /// </summary>
    public class AdaptiveBehaviourTracker : MonoBehaviour
    {
        [SerializeField] private AdaptiveConfig config;
        [SerializeField] private EntityAI targetEntity;
        [SerializeField] private EchoMimicSystem targetMimic;

        public int ClapCount { get; private set; }
        public int SprintNoiseCount { get; private set; }
        public int WalkNoiseCount { get; private set; }
        public int RevisitedAreaCount { get; private set; }
        public int ReusedRouteCount { get; private set; }
        public float TimeSpentStill { get; private set; }
        public int LifeLosses { get; private set; }

        public float CurrentHearingMultiplier { get; private set; } = 1.0f;
        public float CurrentSearchDurationBonus { get; private set; }
        public float CurrentPatrolBiasWeight { get; private set; }
        public Vector3? PreferredHotZoneCenter { get; private set; }

        public event Action OnAdaptationUpdated;

        private readonly Dictionary<Vector2Int, int> _cellVisitCounts = new Dictionary<Vector2Int, int>();
        private readonly Dictionary<(Vector2Int, Vector2Int), int> _routeCounts = new Dictionary<(Vector2Int, Vector2Int), int>();
        private Vector2Int? _lastNoiseCell;
        private float _timeSinceLastNoise;
        private float _habitHearingBonus;
        private float _habitSearchBonus;
        private float _habitPatrolBias;

        public void Configure(AdaptiveConfig adaptiveConfig, EntityAI entity, EchoMimicSystem mimic = null)
        {
            config = adaptiveConfig;
            targetEntity = entity;
            targetMimic = mimic;
            RecalculateAndApply();
        }

        private void Awake()
        {
            if (targetEntity == null)
            {
                targetEntity = FindAnyObjectByType<EntityAI>();
            }
            RecalculateAndApply();
        }

        private void OnEnable()
        {
            NoiseSystem.OnNoiseEmitted += HandleNoise;
        }

        private void OnDisable()
        {
            NoiseSystem.OnNoiseEmitted -= HandleNoise;
        }

        private void Update()
        {
            if (GamePauseController.IsPaused || config == null)
            {
                return;
            }

            Advance(Time.deltaTime);
        }

        public void HandleNoise(NoiseEvent noise)
        {
            if (config == null || GamePauseController.IsPaused || noise.IsMimic)
            {
                return;
            }

            _timeSinceLastNoise = 0f;

            // Classify noise solely from its loudness
            if (noise.Loudness >= config.clapMinLoudness)
            {
                ClapCount++;
                _habitHearingBonus += config.hearingPerClap;
            }
            else if (noise.Loudness >= config.sprintMinLoudness)
            {
                SprintNoiseCount++;
                _habitHearingBonus += config.hearingPerSprint;
            }
            else if (noise.Loudness >= config.walkMinLoudness)
            {
                WalkNoiseCount++;
                _habitHearingBonus += config.hearingPerWalk;
            }

            // Coarse cell quantization (prevents tracking exact player coordinates)
            Vector2Int cell = WorldToCell(noise.Position);
            if (_cellVisitCounts.TryGetValue(cell, out int visits))
            {
                _cellVisitCounts[cell] = visits + 1;
                RevisitedAreaCount++;
                _habitSearchBonus += config.searchPerRevisit;
                _habitPatrolBias += config.patrolBiasPerRevisit;
            }
            else
            {
                _cellVisitCounts[cell] = 1;
            }

            // Track directed transitions between distinct cells to detect reused routes
            if (_lastNoiseCell.HasValue && _lastNoiseCell.Value != cell)
            {
                var edge = (_lastNoiseCell.Value, cell);
                if (_routeCounts.TryGetValue(edge, out int edgeCount))
                {
                    _routeCounts[edge] = edgeCount + 1;
                    ReusedRouteCount++;
                    _habitPatrolBias += config.patrolBiasPerReusedRoute;
                }
                else
                {
                    _routeCounts[edge] = 1;
                }
            }

            _lastNoiseCell = cell;
            UpdatePreferredHotZone();
            RecalculateAndApply();
        }

        public void Advance(float scaledDeltaTime)
        {
            if (config == null || scaledDeltaTime <= 0f)
            {
                return;
            }

            _timeSinceLastNoise += scaledDeltaTime;

            if (_timeSinceLastNoise >= config.stillDelaySeconds)
            {
                TimeSpentStill += scaledDeltaTime;
                _habitSearchBonus += config.searchPerStillSecond * scaledDeltaTime;
            }

            // Gentle decay keeps habit bonuses responsive without locking forever
            _habitHearingBonus = Mathf.Max(0f, _habitHearingBonus - config.hearingDecayPerSecond * scaledDeltaTime);
            _habitPatrolBias = Mathf.Max(0f, _habitPatrolBias - config.patrolDecayPerSecond * scaledDeltaTime);

            RecalculateAndApply();
        }

        /// <summary>
        /// Hook for Milestone 5: each lost life slightly raises responsiveness & search time (capped).
        /// </summary>
        public void NotifyLifeLost()
        {
            if (config == null)
            {
                return;
            }

            LifeLosses++;
            RecalculateAndApply();
        }

        public void ResetStats()
        {
            ClapCount = 0;
            SprintNoiseCount = 0;
            WalkNoiseCount = 0;
            RevisitedAreaCount = 0;
            ReusedRouteCount = 0;
            TimeSpentStill = 0f;
            LifeLosses = 0;
            _timeSinceLastNoise = 0f;
            _habitHearingBonus = 0f;
            _habitSearchBonus = 0f;
            _habitPatrolBias = 0f;
            _lastNoiseCell = null;
            _cellVisitCounts.Clear();
            _routeCounts.Clear();
            PreferredHotZoneCenter = null;
            RecalculateAndApply();
        }

        private Vector2Int WorldToCell(Vector3 pos)
        {
            float size = Mathf.Max(0.5f, config.cellSize);
            return new Vector2Int(
                Mathf.FloorToInt(pos.x / size),
                Mathf.FloorToInt(pos.z / size));
        }

        private Vector3 CellToWorldCenter(Vector2Int cell)
        {
            float size = Mathf.Max(0.5f, config.cellSize);
            return new Vector3((cell.x + 0.5f) * size, 0f, (cell.y + 0.5f) * size);
        }

        private void UpdatePreferredHotZone()
        {
            Vector2Int bestCell = default;
            int bestCount = 0;
            foreach (var kvp in _cellVisitCounts)
            {
                if (kvp.Value > bestCount)
                {
                    bestCount = kvp.Value;
                    bestCell = kvp.Key;
                }
            }

            PreferredHotZoneCenter = bestCount >= 2 ? CellToWorldCenter(bestCell) : (Vector3?)null;
        }

        private void RecalculateAndApply()
        {
            if (config == null)
            {
                return;
            }

            float lifeHearing = LifeLosses * config.lifeLossHearingBump;
            float lifeSearch = LifeLosses * config.lifeLossSearchBumpSeconds;

            _habitHearingBonus = Mathf.Min(_habitHearingBonus, Mathf.Max(0f, config.maxHearingMultiplier - config.baseHearingMultiplier));
            _habitSearchBonus = Mathf.Min(_habitSearchBonus, config.maxSearchDurationBonusSeconds);
            _habitPatrolBias = Mathf.Min(_habitPatrolBias, config.maxPatrolBiasWeight);

            CurrentHearingMultiplier = Mathf.Clamp(
                config.baseHearingMultiplier + _habitHearingBonus + lifeHearing,
                config.baseHearingMultiplier,
                config.maxHearingMultiplier);

            CurrentSearchDurationBonus = Mathf.Clamp(
                _habitSearchBonus + lifeSearch,
                0f,
                config.maxSearchDurationBonusSeconds);

            CurrentPatrolBiasWeight = Mathf.Clamp(_habitPatrolBias, 0f, config.maxPatrolBiasWeight);

            if (targetEntity != null)
            {
                targetEntity.SetAdaptationModifiers(
                    CurrentHearingMultiplier,
                    CurrentSearchDurationBonus,
                    CurrentPatrolBiasWeight,
                    PreferredHotZoneCenter);
            }

            if (targetMimic != null)
            {
                // More claps/sprinting gradually boosts mimicry probability (capped inside EchoMimicSystem)
                float habitRatio = Mathf.Clamp01((CurrentHearingMultiplier - config.baseHearingMultiplier) /
                                                 Mathf.Max(0.01f, config.maxHearingMultiplier - config.baseHearingMultiplier));
                targetMimic.SetAdaptiveChanceBonus(habitRatio * 0.25f);
            }

            OnAdaptationUpdated?.Invoke();
        }
    }
}

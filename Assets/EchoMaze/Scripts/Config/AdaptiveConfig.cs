using UnityEngine;

namespace EchoMaze
{
    /// <summary>
    /// Tuning values for deterministic, non-ML adaptive entity behaviour.
    /// Every adjustment is strictly capped and never grants exact player position.
    /// </summary>
    [CreateAssetMenu(fileName = "AdaptiveConfig", menuName = "Echo Maze/Adaptive Config")]
    public class AdaptiveConfig : ScriptableObject
    {
        [Header("Spatial Quantization (coarse hot zones only)")]
        public float cellSize = 3.0f;

        [Header("Noise Classification Thresholds (meters)")]
        public float clapMinLoudness = 30f;
        public float sprintMinLoudness = 14f;
        public float walkMinLoudness = 4f;

        [Header("Stillness Tracking")]
        public float stillDelaySeconds = 4.0f;

        [Header("Habit Weights (deterministic)")]
        public float hearingPerClap = 0.06f;
        public float hearingPerSprint = 0.025f;
        public float hearingPerWalk = 0.006f;
        public float searchPerStillSecond = 0.12f;
        public float searchPerRevisit = 0.35f;
        public float patrolBiasPerRevisit = 0.08f;
        public float patrolBiasPerReusedRoute = 0.14f;

        [Header("Life-Loss Escalation Hooks (used by Milestone 5)")]
        public float lifeLossHearingBump = 0.08f;
        public float lifeLossSearchBumpSeconds = 1.0f;

        [Header("Strict Caps (never exceed)")]
        public float baseHearingMultiplier = 1.0f;
        public float maxHearingMultiplier = 1.45f;
        public float maxSearchDurationBonusSeconds = 4.0f;
        [Range(0f, 1f)]
        public float maxPatrolBiasWeight = 0.70f;

        [Header("Gentle Decay")]
        public float hearingDecayPerSecond = 0.004f;
        public float patrolDecayPerSecond = 0.008f;
    }
}

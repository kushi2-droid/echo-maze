using UnityEngine;

namespace EchoMaze
{
    /// <summary>
    /// Tuning values for the sound-hunting entity AI.
    /// Every gameplay number lives in a ScriptableObject per Echo Maze code rules.
    /// </summary>
    [CreateAssetMenu(fileName = "EntityConfig", menuName = "Echo Maze/Entity Config")]
    public class EntityConfig : ScriptableObject
    {
        [Header("Movement Speeds (m/s)")]
        public float patrolSpeed = 1.6f;
        public float investigateSpeed = 2.6f;
        public float searchSpeed = 2.0f;
        public float huntSpeed = 4.5f;       // spec default
        public float returnSpeed = 2.0f;
        public float arrivalDistance = 0.75f;

        [Header("Hearing (NoiseSystem.Emit only)")]
        [Tooltip("Scales incoming noise radius (clamped by Milestone 3 adaptation).")]
        public float baseHearingMultiplier = 1.0f;
        public float maxHearingMultiplier = 1.5f;
        [Range(0.1f, 1f)]
        [Tooltip("Multiplier applied to loudness when solid geometry lies between entity and noise source.")]
        public float wallAttenuationFactor = 0.8f;
        [Tooltip("Distance within which a loud noise immediately triggers Hunting instead of Investigating.")]
        public float huntTriggerDistance = 12f;
        public float huntMinLoudness = 12f;
        [Tooltip("Seconds window during which repeated noises escalate Investigating -> Hunting.")]
        public float escalationWindowSeconds = 8f;
        public int noisesToEscalate = 2;

        [Header("State Timers (seconds, scaled game time)")]
        public float investigatePauseSeconds = 0.6f;
        public float searchDurationSeconds = 7.5f;
        public float searchRadius = 4.5f;
        public float huntMaxTimeWithoutNoise = 6.0f;
        public float patrolWaitSeconds = 2.0f;

        [Header("Close-Range Catch (spec default: 1 m with LOS)")]
        public float catchRadius = 1.0f;
        public LayerMask obstacleMask = ~0;
        public float eyeHeight = 1.6f;

        [Header("Spatial Audio (3D procedural placeholders)")]
        public float breathingMaxDistance = 18f;
        public float breathingBaseVolume = 0.16f;
        public float breathingHuntVolume = 0.36f;
        public float footstepMaxDistance = 24f;
        public float footstepVolume = 0.45f;
        public float footstepIntervalWalk = 0.72f;
        public float footstepIntervalHunt = 0.38f;
        public float scratchMaxDistance = 22f;
        public float scratchVolume = 0.32f;
        public float scratchMinInterval = 4.5f;
        public float scratchMaxInterval = 9.0f;
    }
}

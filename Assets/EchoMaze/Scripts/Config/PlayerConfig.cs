using UnityEngine;

namespace EchoMaze
{
    /// <summary>
    /// Gameplay tuning values for first-person movement.
    /// Pattern adapted from Welding (PlayerSettings.cs, MIT, Hamza Ezzaoui Rahali).
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerConfig", menuName = "Echo Maze/Player Config")]
    public class PlayerConfig : ScriptableObject
    {
        [Header("Speeds (m/s)")]
        public float crouchSpeed = 1.5f;
        public float walkSpeed = 3.0f;
        public float sprintSpeed = 5.5f;
        public float gravity = -19.62f;

        [Header("Capsule & Camera")]
        public float standingHeight = 1.8f;
        public float crouchHeight = 1.15f;
        public float eyeHeightRatio = 0.88f;
        public float crouchTransitionSpeed = 8.0f;
        public float capsuleRadius = 0.35f;

        [Header("Mouse Look")]
        public float mouseSensitivity = 0.14f;
        public float minPitch = -80f;
        public float maxPitch = 80f;

        [Header("Footstep Noise Cadence")]
        public float crouchStepInterval = 0.70f;
        public float walkStepInterval = 0.50f;
        public float sprintStepInterval = 0.32f;
        public float collisionNoiseMinSpeed = 2.5f;
        public float collisionNoiseCooldown = 0.45f;
    }
}

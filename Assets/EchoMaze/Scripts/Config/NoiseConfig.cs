using UnityEngine;

namespace EchoMaze
{
    /// <summary>
    /// Noise radii (meters) emitted through NoiseSystem.Emit(position, loudness).
    /// </summary>
    [CreateAssetMenu(fileName = "NoiseConfig", menuName = "Echo Maze/Noise Config")]
    public class NoiseConfig : ScriptableObject
    {
        public float crouchRadius = 2f;
        public float walkRadius = 8f;
        public float sprintRadius = 18f;
        public float collisionRadius = 12f;
        public float clapRadius = 40f;
    }
}

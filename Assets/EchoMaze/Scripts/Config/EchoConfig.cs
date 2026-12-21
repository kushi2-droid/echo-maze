using UnityEngine;

namespace EchoMaze
{
    /// <summary>
    /// Fixed & tunable parameters for the clap echo pulse and cooldown.
    /// Spec fixed values: 10 s visible, 40 s cooldown starting when visibility ends.
    /// </summary>
    [CreateAssetMenu(fileName = "EchoConfig", menuName = "Echo Maze/Echo Config")]
    public class EchoConfig : ScriptableObject
    {
        [Header("Fixed Spec Durations (seconds)")]
        public float visibleDuration = 10f;
        public float cooldownDuration = 40f;

        [Header("Echo Geometry & Falloff")]
        public float maxRange = 15f;
        public float expandDuration = 2.2f;
        public float ringWidth = 0.9f;
        public float fadeStartNormalized = 0.45f;
        public float ringIntensity = 2.4f;
        public float trailIntensity = 1.25f;
        public Color echoColor = new Color(0.62f, 0.84f, 0.96f, 1f);

        [Header("Faint Touch Glow (keeps 40 s cooldown playable)")]
        public float touchGlowRange = 1.5f;
        public float touchGlowIntensity = 0.65f;
        public Color touchGlowColor = new Color(0.45f, 0.55f, 0.65f, 1f);
    }
}

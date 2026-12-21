using UnityEngine;

namespace EchoMaze
{
    public enum DifficultyMode
    {
        Easy,
        Medium,
        Hard
    }

    [CreateAssetMenu(fileName = "GameSessionConfig", menuName = "Echo Maze/Game Session Config")]
    public class GameSessionConfig : ScriptableObject
    {
        public int startingLives = 3;
        public int defaultSeed = 4242;

        [Header("Echo Cooldown by Difficulty (seconds)")]
        public DifficultyMode defaultDifficulty = DifficultyMode.Hard;
        public float easyCooldownSeconds = 10f;
        public float mediumCooldownSeconds = 30f;
        public float hardCooldownSeconds = 40f;

        [Header("Transitions & Airlock")]
        public float captureFadeOutSeconds = 1.4f;
        public float captureHoldSeconds = 0.7f;
        public float captureFadeInSeconds = 0.9f;
        public float victoryLightFadeSeconds = 2.6f;
        public float gameOverFadeSeconds = 1.8f;
        public float airlockOpenSeconds = 3.2f;
        public float airlockInteractRange = 3.2f;
        public float airlockNoiseRadius = 46f;

        public float GetCooldownForDifficulty(DifficultyMode mode)
        {
            return mode switch
            {
                DifficultyMode.Easy => easyCooldownSeconds,
                DifficultyMode.Medium => mediumCooldownSeconds,
                _ => hardCooldownSeconds
            };
        }
    }
}

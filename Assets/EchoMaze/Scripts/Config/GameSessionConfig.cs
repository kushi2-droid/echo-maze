using UnityEngine;

namespace EchoMaze
{
    [CreateAssetMenu(fileName = "GameSessionConfig", menuName = "Echo Maze/Game Session Config")]
    public class GameSessionConfig : ScriptableObject
    {
        public int startingLives = 3;
        public int defaultSeed = 4242;
        public float captureFadeOutSeconds = 1.4f;
        public float captureHoldSeconds = 0.7f;
        public float captureFadeInSeconds = 0.9f;
        public float victoryLightFadeSeconds = 2.6f;
        public float gameOverFadeSeconds = 1.8f;
        public float airlockOpenSeconds = 3.2f;
        public float airlockInteractRange = 3.2f;
        public float airlockNoiseRadius = 46f;
    }
}

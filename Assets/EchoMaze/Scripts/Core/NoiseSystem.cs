using System;
using UnityEngine;

namespace EchoMaze
{
    public readonly struct NoiseEvent
    {
        public readonly Vector3 Position;
        public readonly float Loudness;
        public readonly float Time;

        public NoiseEvent(Vector3 position, float loudness, float time)
        {
            Position = position;
            Loudness = loudness;
            Time = time;
        }
    }

    /// <summary>
    /// Single global event bus for all player and world noises.
    /// The entity learns about the player only through these events (and close-range contact).
    /// </summary>
    public static class NoiseSystem
    {
        public static event Action<NoiseEvent> OnNoiseEmitted;

        public static void Emit(Vector3 position, float loudness)
        {
            if (loudness <= 0f)
            {
                return;
            }

            OnNoiseEmitted?.Invoke(new NoiseEvent(position, loudness, Time.time));
        }

        public static void ClearListeners()
        {
            OnNoiseEmitted = null;
        }
    }
}

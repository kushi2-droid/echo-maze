using System;
using UnityEngine;

namespace EchoMaze
{
    public enum NoiseKind
    {
        Unknown,
        Crouch,
        Walk,
        Sprint,
        Collision,
        Clap,
        Airlock
    }

    public readonly struct NoiseEvent
    {
        public readonly Vector3 Position;
        public readonly float Loudness;
        public readonly float Time;
        public readonly NoiseKind Kind;
        public readonly bool IsMimic;

        public NoiseEvent(Vector3 position, float loudness, float time, NoiseKind kind = NoiseKind.Unknown, bool isMimic = false)
        {
            Position = position;
            Loudness = loudness;
            Time = time;
            Kind = kind;
            IsMimic = isMimic;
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
            Emit(position, loudness, ClassifyByLoudness(loudness), false);
        }

        public static void Emit(Vector3 position, float loudness, NoiseKind kind, bool isMimic = false)
        {
            if (loudness <= 0f)
            {
                return;
            }

            OnNoiseEmitted?.Invoke(new NoiseEvent(position, loudness, Time.time, kind, isMimic));
        }

        public static NoiseKind ClassifyByLoudness(float loudness)
        {
            if (loudness >= 30f) return NoiseKind.Clap;
            if (loudness >= 14f) return NoiseKind.Sprint;
            if (loudness >= 4f) return NoiseKind.Walk;
            return NoiseKind.Crouch;
        }

        public static void ClearListeners()
        {
            OnNoiseEmitted = null;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace EchoMaze
{
    public readonly struct RecordedPlayerSound
    {
        public readonly NoiseKind Kind;
        public readonly float Loudness;
        public readonly float RecordedAt;
        public readonly int DirectionOctant;

        public RecordedPlayerSound(NoiseKind kind, float loudness, float recordedAt, int octant)
        {
            Kind = kind;
            Loudness = loudness;
            RecordedAt = recordedAt;
            DirectionOctant = octant;
        }
    }

    /// <summary>
    /// Signature ECHO MAZE audio: delayed echo mimicry.
    /// Records real previous player sound events (never random fake clips), holds them
    /// for a configurable delay, and occasionally replays distorted versions spatially
    /// from the creature's position. Never replays every sound; never feeds back into AI.
    /// </summary>
    public class EchoMimicSystem : MonoBehaviour
    {
        [SerializeField] private float minDelaySeconds = 4.5f;
        [SerializeField] private float maxDelaySeconds = 11.0f;
        [SerializeField] private float baseMimicChance = 0.35f;
        [SerializeField] private float maxMimicChance = 0.72f;
        [SerializeField] private float mimicCooldownSeconds = 9.0f;
        [SerializeField] private float maxDistance = 28f;
        [SerializeField] private int maxHistory = 12;

        public int MimicCount { get; private set; }
        public int RecordedCount => _history.Count;
        public bool HasPendingMimic => _pendingActive;
        public NoiseKind LastMimickedKind { get; private set; } = NoiseKind.Unknown;

        public event Action<NoiseKind, Vector3> OnMimicPlayed;

        private readonly Queue<RecordedPlayerSound> _history = new Queue<RecordedPlayerSound>();
        private AudioSource _spatialSource;
        private AudioClip _mimicClapClip;
        private AudioClip _mimicStepClip;

        private bool _pendingActive;
        private RecordedPlayerSound _pendingSound;
        private float _pendingTimer;
        private float _cooldownTimer;
        private float _simTime;
        private float _adaptiveChanceBonus;
        private readonly System.Random _rng = new System.Random(7711);

        public void Configure(float minDelay, float maxDelay, float baseChance, float cooldown)
        {
            minDelaySeconds = Mathf.Max(0.5f, minDelay);
            maxDelaySeconds = Mathf.Max(minDelaySeconds, maxDelay);
            baseMimicChance = Mathf.Clamp01(baseChance);
            mimicCooldownSeconds = Mathf.Max(0f, cooldown);
        }

        public void SetAdaptiveChanceBonus(float bonus)
        {
            _adaptiveChanceBonus = Mathf.Clamp(bonus, 0f, Mathf.Max(0f, maxMimicChance - baseMimicChance));
        }

        private void Awake()
        {
            _spatialSource = gameObject.AddComponent<AudioSource>();
            _spatialSource.spatialBlend = 1.0f;
            _spatialSource.rolloffMode = AudioRolloffMode.Logarithmic;
            _spatialSource.minDistance = 2.0f;
            _spatialSource.maxDistance = maxDistance;
            _spatialSource.dopplerLevel = 0f;
            _spatialSource.playOnAwake = false;

            _mimicClapClip = CreateDistortedClapClip();
            _mimicStepClip = CreateDistortedStepClip();
        }

        private void OnDestroy()
        {
            if (_mimicClapClip != null) Destroy(_mimicClapClip);
            if (_mimicStepClip != null) Destroy(_mimicStepClip);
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
            if (GamePauseController.IsPaused || !GamePauseController.IsGameplayActive)
            {
                return;
            }

            Advance(Time.deltaTime);
        }

        public void HandleNoise(NoiseEvent noise)
        {
            // Ignore creature's own mimicry and non-player/unknown quiet sounds
            if (noise.IsMimic || GamePauseController.IsPaused)
            {
                return;
            }

            NoiseKind kind = noise.Kind == NoiseKind.Unknown ? NoiseSystem.ClassifyByLoudness(noise.Loudness) : noise.Kind;
            if (kind != NoiseKind.Clap && kind != NoiseKind.Sprint && kind != NoiseKind.Walk)
            {
                return;
            }

            int octant = ComputeDirectionOctant(noise.Position - transform.position);
            var rec = new RecordedPlayerSound(kind, noise.Loudness, _simTime, octant);
            _history.Enqueue(rec);
            while (_history.Count > maxHistory)
            {
                _history.Dequeue();
            }

            // Decide deterministically-biased whether to schedule a delayed echo of this sound
            if (!_pendingActive && _cooldownTimer <= 0f)
            {
                float chance = Mathf.Clamp(baseMimicChance + _adaptiveChanceBonus, 0f, maxMimicChance);
                // Claps are eerie signature mimicry triggers
                if (kind == NoiseKind.Clap)
                {
                    chance = Mathf.Min(maxMimicChance, chance + 0.18f);
                }

                if (_rng.NextDouble() < chance)
                {
                    _pendingSound = rec;
                    _pendingTimer = Mathf.Lerp(minDelaySeconds, maxDelaySeconds, (float)_rng.NextDouble());
                    _pendingActive = true;
                }
            }
        }

        public void Advance(float scaledDeltaTime)
        {
            if (scaledDeltaTime <= 0f)
            {
                return;
            }

            _simTime += scaledDeltaTime;
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= scaledDeltaTime;
            }

            if (_pendingActive)
            {
                _pendingTimer -= scaledDeltaTime;
                if (_pendingTimer <= 0f)
                {
                    PlayMimic(_pendingSound);
                    _pendingActive = false;
                    _cooldownTimer = mimicCooldownSeconds;
                }
            }
        }

        public void ClearHistory()
        {
            _history.Clear();
            _pendingActive = false;
            _cooldownTimer = 0f;
            MimicCount = 0;
            LastMimickedKind = NoiseKind.Unknown;
        }

        private void PlayMimic(RecordedPlayerSound rec)
        {
            MimicCount++;
            LastMimickedKind = rec.Kind;

            if (_spatialSource != null)
            {
                AudioClip clip = rec.Kind == NoiseKind.Clap ? _mimicClapClip : _mimicStepClip;
                float vol = rec.Kind == NoiseKind.Clap ? 0.55f : (rec.Kind == NoiseKind.Sprint ? 0.44f : 0.32f);
                // Slight uncanny pitch shift down so it sounds *almost* like your own sound
                _spatialSource.pitch = rec.Kind == NoiseKind.Clap
                    ? (0.76f + (float)_rng.NextDouble() * 0.14f)
                    : (0.82f + (float)_rng.NextDouble() * 0.18f);

                if (clip != null)
                {
                    _spatialSource.PlayOneShot(clip, vol);
                }
            }

            OnMimicPlayed?.Invoke(rec.Kind, transform.position);
        }

        private static int ComputeDirectionOctant(Vector3 delta)
        {
            float angle = Mathf.Atan2(delta.z, delta.x) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            return Mathf.FloorToInt(angle / 45f) % 8;
        }

        private static AudioClip CreateDistortedClapClip()
        {
            const int sr = 16000;
            int len = (int)(sr * 0.65f);
            float[] data = new float[len];
            var rng = new System.Random(551);
            float prev = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                // Primary hollow clap + eerie delayed ghost slap
                float env1 = Mathf.Exp(-t * 22f) * 0.72f;
                float env2 = t > 0.18f ? Mathf.Exp(-(t - 0.18f) * 14f) * 0.38f : 0f;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float snap = n - prev * 0.55f;
                prev = n;
                float tone = Mathf.Sin(t * Mathf.PI * 2f * 210f) * 0.12f * (env1 + env2);
                data[i] = Mathf.Clamp(snap * (env1 + env2) + tone, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("MimicClap", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDistortedStepClip()
        {
            const int sr = 16000;
            int len = (int)(sr * 0.45f);
            float[] data = new float[len];
            var rng = new System.Random(552);
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env1 = Mathf.Exp(-t * 20f);
                float env2 = t > 0.22f ? Mathf.Exp(-(t - 0.22f) * 18f) * 0.42f : 0f;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.85f + n * 0.15f;
                float thud = Mathf.Sin(t * Mathf.PI * 2f * 72f) * (env1 + env2) * 0.55f;
                data[i] = Mathf.Clamp(thud + lp * (env1 + env2), -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("MimicStep", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

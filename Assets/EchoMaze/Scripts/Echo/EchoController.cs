using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EchoMaze
{
    public enum EchoState
    {
        Ready,
        Visible,
        Cooldown
    }

    /// <summary>
    /// Drives the clap echo mechanic using scaled game time (pausing freezes both timers).
    /// Controls global shader uniforms plus two shadow-casting URP point lights so
    /// geometry behind walls never lights up (echo pulse + 1.5 m touch glow).
    /// </summary>
    public class EchoController : MonoBehaviour
    {
        private static readonly int EchoOriginId = Shader.PropertyToID("_EchoOrigin");
        private static readonly int EchoParamsId = Shader.PropertyToID("_EchoParams");
        private static readonly int EchoStyleId = Shader.PropertyToID("_EchoStyle");
        private static readonly int EchoColorId = Shader.PropertyToID("_EchoColor");
        private static readonly int TouchOriginId = Shader.PropertyToID("_TouchOrigin");

        [SerializeField] private EchoConfig echoConfig;
        [SerializeField] private NoiseConfig noiseConfig;
        [SerializeField] private Transform clapOrigin;
        [SerializeField] private Light echoLight;
        [SerializeField] private Light touchGlowLight;
        [SerializeField] private AudioSource clapAudioSource;

        public EchoState State { get; private set; } = EchoState.Ready;
        public float StateElapsed { get; private set; }
        public float CurrentCooldownDuration => _cooldownOverride >= 0f
            ? _cooldownOverride
            : (echoConfig != null ? echoConfig.cooldownDuration : 40f);

        public float StateRemaining => State switch
        {
            EchoState.Visible => Mathf.Max(0f, echoConfig.visibleDuration - StateElapsed),
            EchoState.Cooldown => Mathf.Max(0f, CurrentCooldownDuration - StateElapsed),
            _ => 0f
        };

        /// <summary>
        /// Normalized 0..1 progress of current phase (visible drains 1->0, cooldown fills 0->1, ready = 1).
        /// </summary>
        public float RingFillNormalized => State switch
        {
            EchoState.Visible => echoConfig.visibleDuration > 0f ? Mathf.Clamp01(1f - StateElapsed / echoConfig.visibleDuration) : 0f,
            EchoState.Cooldown => CurrentCooldownDuration > 0f ? Mathf.Clamp01(StateElapsed / CurrentCooldownDuration) : 1f,
            _ => 1f
        };

        private float _cooldownOverride = -1f;

        public void SetCooldownDuration(float seconds)
        {
            _cooldownOverride = Mathf.Max(0.1f, seconds);
        }

        public Vector3 LastClapPosition { get; private set; }
        public float CurrentEchoRadius { get; private set; }
        public float CurrentEchoFade { get; private set; }

        public event Action<Vector3> OnClapTriggered;
        public event Action OnVisibilityEnded;
        public event Action OnCooldownEnded;

        private AudioClip _proceduralClapClip;

        public void Configure(
            EchoConfig eConfig,
            NoiseConfig nConfig,
            Transform origin,
            Light echoPointLight,
            Light touchPointLight,
            AudioSource audioSource)
        {
            echoConfig = eConfig;
            noiseConfig = nConfig;
            clapOrigin = origin;
            echoLight = echoPointLight;
            touchGlowLight = touchPointLight;
            clapAudioSource = audioSource;
            ApplyLightDefaults();
            PushShaderGlobals();
        }

        private void Awake()
        {
            if (clapOrigin == null)
            {
                clapOrigin = transform;
            }

            if (clapAudioSource != null && clapAudioSource.clip == null)
            {
                _proceduralClapClip = GeneratePlaceholderClapClip();
                clapAudioSource.clip = _proceduralClapClip;
            }

            ApplyLightDefaults();
            PushShaderGlobals();
        }

        private void OnDestroy()
        {
            if (_proceduralClapClip != null)
            {
                Destroy(_proceduralClapClip);
            }
        }

        private void ApplyLightDefaults()
        {
            if (echoConfig == null)
            {
                return;
            }

            if (echoLight != null)
            {
                echoLight.type = LightType.Point;
                echoLight.range = echoConfig.maxRange + 1f;
                echoLight.color = echoConfig.echoColor;
                echoLight.intensity = 1f;
                echoLight.shadows = LightShadows.Hard;
                echoLight.shadowBias = 0.02f;
                echoLight.shadowNormalBias = 0.08f;
                echoLight.shadowNearPlane = 0.1f;
                echoLight.enabled = false;
            }

            if (touchGlowLight != null)
            {
                touchGlowLight.type = LightType.Point;
                touchGlowLight.range = echoConfig.touchGlowRange;
                touchGlowLight.color = echoConfig.touchGlowColor;
                touchGlowLight.intensity = echoConfig.touchGlowIntensity;
                touchGlowLight.shadows = LightShadows.Hard;
                touchGlowLight.shadowBias = 0.02f;
                touchGlowLight.shadowNormalBias = 0.08f;
                touchGlowLight.shadowNearPlane = 0.1f;
                touchGlowLight.enabled = true;
            }
        }

        private void Update()
        {
            if (GamePauseController.IsPaused || !GamePauseController.IsGameplayActive || echoConfig == null)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                TryClap();
            }

            Advance(Time.deltaTime);
        }

        public void ResetState()
        {
            State = EchoState.Ready;
            StateElapsed = 0f;
            CurrentEchoRadius = 0f;
            CurrentEchoFade = 0f;
            if (echoLight != null)
            {
                echoLight.enabled = false;
            }
            PushShaderGlobals();
        }

        /// <summary>
        /// Attempts to trigger a clap echo. Rejected during both Visible (10 s) and Cooldown (40 s).
        /// </summary>
        public bool TryClap()
        {
            if (GamePauseController.IsPaused || echoConfig == null || State != EchoState.Ready)
            {
                return false;
            }

            Vector3 origin = clapOrigin != null ? clapOrigin.position : transform.position;
            LastClapPosition = origin;
            State = EchoState.Visible;
            StateElapsed = 0f;
            CurrentEchoRadius = 0f;
            CurrentEchoFade = 1f;

            if (echoLight != null)
            {
                echoLight.transform.position = origin;
                echoLight.range = echoConfig.maxRange + 1f;
                echoLight.enabled = true;
            }

            if (clapAudioSource != null && clapAudioSource.clip != null)
            {
                clapAudioSource.PlayOneShot(clapAudioSource.clip);
            }

            if (noiseConfig != null)
            {
                NoiseSystem.Emit(origin, noiseConfig.clapRadius);
            }

            PushShaderGlobals();
            OnClapTriggered?.Invoke(origin);
            return true;
        }

        /// <summary>
        /// Advances echo and cooldown timers using scaled delta time.
        /// Public so PlayMode tests can step deterministically or let Update drive it.
        /// </summary>
        public void Advance(float scaledDeltaTime)
        {
            if (echoConfig == null || scaledDeltaTime <= 0f)
            {
                return;
            }

            if (State == EchoState.Visible)
            {
                StateElapsed += scaledDeltaTime;

                if (StateElapsed >= echoConfig.visibleDuration)
                {
                    float overflow = StateElapsed - echoConfig.visibleDuration;
                    State = EchoState.Cooldown;
                    StateElapsed = overflow;
                    CurrentEchoRadius = echoConfig.maxRange;
                    CurrentEchoFade = 0f;

                    if (echoLight != null)
                    {
                        echoLight.enabled = false;
                    }

                    OnVisibilityEnded?.Invoke();

                    if (StateElapsed >= CurrentCooldownDuration)
                    {
                        State = EchoState.Ready;
                        StateElapsed = 0f;
                        OnCooldownEnded?.Invoke();
                    }
                }
                else
                {
                    float expandT = echoConfig.expandDuration > 0f
                        ? Mathf.Clamp01(StateElapsed / echoConfig.expandDuration)
                        : 1f;
                    CurrentEchoRadius = echoConfig.maxRange * (1f - (1f - expandT) * (1f - expandT));

                    float visibleT = Mathf.Clamp01(StateElapsed / echoConfig.visibleDuration);
                    float fadeStart = Mathf.Clamp01(echoConfig.fadeStartNormalized);
                    if (visibleT <= fadeStart)
                    {
                        CurrentEchoFade = 1f;
                    }
                    else
                    {
                        float fadeT = Mathf.Clamp01((visibleT - fadeStart) / Mathf.Max(0.001f, 1f - fadeStart));
                        CurrentEchoFade = 1f - fadeT * fadeT;
                    }
                }
            }
            else if (State == EchoState.Cooldown)
            {
                StateElapsed += scaledDeltaTime;
                if (StateElapsed >= CurrentCooldownDuration)
                {
                    State = EchoState.Ready;
                    StateElapsed = 0f;
                    OnCooldownEnded?.Invoke();
                }
            }

            PushShaderGlobals();
        }

        private void PushShaderGlobals()
        {
            if (echoConfig == null)
            {
                return;
            }

            float active = State == EchoState.Visible ? 1f : 0f;
            Shader.SetGlobalVector(EchoOriginId, new Vector4(LastClapPosition.x, LastClapPosition.y, LastClapPosition.z, 0f));
            Shader.SetGlobalVector(EchoParamsId, new Vector4(CurrentEchoRadius, echoConfig.maxRange, StateElapsed, active));
            Shader.SetGlobalVector(EchoStyleId, new Vector4(echoConfig.ringWidth, CurrentEchoFade, echoConfig.ringIntensity, echoConfig.trailIntensity));
            Shader.SetGlobalColor(EchoColorId, echoConfig.echoColor);

            Vector3 touchPos = touchGlowLight != null ? touchGlowLight.transform.position : transform.position;
            Shader.SetGlobalVector(TouchOriginId, new Vector4(touchPos.x, touchPos.y, touchPos.z, echoConfig.touchGlowRange));
        }

        // Tiny procedural clap placeholder (sharp transient + brief filtered tail) so no third-party audio is required.
        private static AudioClip GeneratePlaceholderClapClip()
        {
            const int sampleRate = 22050;
            int length = (int)(sampleRate * 0.28f);
            float[] samples = new float[length];
            var rng = new System.Random(1337);
            float prev = 0f;

            for (int i = 0; i < length; i++)
            {
                float t = i / (float)sampleRate;
                float env = Mathf.Exp(-t * 26f) * 0.85f + Mathf.Exp(-t * 9f) * 0.15f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Simple high-pass-ish snap + quick slap decay
                float sample = (noise - prev * 0.45f) * env;
                prev = noise;
                samples[i] = Mathf.Clamp(sample, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("PlaceholderClap", length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}

using UnityEngine;

namespace EchoMaze
{
    /// <summary>
    /// Synthesizes minimal WebGL-safe 3D spatial placeholder audio for the entity
    /// (breathing loop, footsteps, periodic scratching). No third-party clips or AudioEffects.
    /// </summary>
    public class EntityProceduralAudio : MonoBehaviour
    {
        private EntityConfig _config;
        private AudioSource _breathingSource;
        private AudioSource _sfxSource;
        private AudioClip _breathClip;
        private AudioClip _stepClip;
        private AudioClip _scratchClip;

        private float _stepTimer;
        private float _scratchTimer;
        private readonly System.Random _rng = new System.Random(4242);

        public void Initialize(EntityConfig config)
        {
            _config = config;
            if (_config == null)
            {
                return;
            }

            _breathClip = CreateBreathingClip();
            _stepClip = CreateFootstepClip();
            _scratchClip = CreateScratchClip();

            _breathingSource = CreateSpatialSource("EntityBreathing", _config.breathingMaxDistance, true);
            _breathingSource.clip = _breathClip;
            _breathingSource.volume = _config.breathingBaseVolume;
            _breathingSource.Play();

            _sfxSource = CreateSpatialSource("EntitySFX", _config.footstepMaxDistance, false);
            ResetScratchTimer();
        }

        private AudioSource CreateSpatialSource(string childName, float maxDist, bool loop)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            child.transform.localPosition = Vector3.up * 1.3f;

            AudioSource src = child.AddComponent<AudioSource>();
            src.spatialBlend = 1.0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 2.0f;
            src.maxDistance = Mathf.Max(4f, maxDist);
            src.dopplerLevel = 0.0f;
            src.loop = loop;
            src.playOnAwake = false;
            return src;
        }

        private void OnDestroy()
        {
            if (_breathClip != null) Destroy(_breathClip);
            if (_stepClip != null) Destroy(_stepClip);
            if (_scratchClip != null) Destroy(_scratchClip);
        }

        public void TickAudio(EntityState state, float currentSpeed, float scaledDeltaTime)
        {
            if (_config == null || _breathingSource == null || _sfxSource == null)
            {
                return;
            }

            bool intense = state == EntityState.Hunting || state == EntityState.Searching;
            float targetBreathVol = state == EntityState.Hunting
                ? _config.breathingHuntVolume
                : (intense ? (_config.breathingBaseVolume + _config.breathingHuntVolume) * 0.5f : _config.breathingBaseVolume);
            _breathingSource.volume = Mathf.MoveTowards(_breathingSource.volume, targetBreathVol, scaledDeltaTime * 0.6f);
            _breathingSource.pitch = state == EntityState.Hunting ? 1.28f : (state == EntityState.Searching ? 1.1f : 0.92f);

            // Pause breathing cleanly when game is paused
            if (GamePauseController.IsPaused)
            {
                if (_breathingSource.isPlaying) _breathingSource.Pause();
                return;
            }
            if (!_breathingSource.isPlaying)
            {
                _breathingSource.UnPause();
            }

            if (currentSpeed > 0.35f)
            {
                float interval = state == EntityState.Hunting ? _config.footstepIntervalHunt : _config.footstepIntervalWalk;
                _stepTimer += scaledDeltaTime;
                if (_stepTimer >= interval)
                {
                    _stepTimer -= interval;
                    _sfxSource.maxDistance = _config.footstepMaxDistance;
                    _sfxSource.pitch = 0.88f + (float)_rng.NextDouble() * 0.24f;
                    _sfxSource.PlayOneShot(_stepClip, _config.footstepVolume);
                }
            }
            else
            {
                _stepTimer = 0f;
            }

            if (state == EntityState.Searching || state == EntityState.Investigating || state == EntityState.Dormant)
            {
                _scratchTimer -= scaledDeltaTime;
                if (_scratchTimer <= 0f)
                {
                    _sfxSource.maxDistance = _config.scratchMaxDistance;
                    _sfxSource.pitch = 0.9f + (float)_rng.NextDouble() * 0.2f;
                    _sfxSource.PlayOneShot(_scratchClip, _config.scratchVolume);
                    ResetScratchTimer();
                }
            }
        }

        private void ResetScratchTimer()
        {
            float t = (float)_rng.NextDouble();
            _scratchTimer = Mathf.Lerp(_config.scratchMinInterval, _config.scratchMaxInterval, t);
        }

        private static AudioClip CreateBreathingClip()
        {
            const int sr = 16000;
            int len = sr * 3;
            float[] data = new float[len];
            var rng = new System.Random(101);
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                // Slow exhale/inhale cycle
                float cycle = Mathf.Sin(t * Mathf.PI * 2f / 3f);
                float env = Mathf.Pow(Mathf.Abs(cycle), 1.6f) * (cycle >= 0f ? 0.8f : 0.45f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.92f + noise * 0.08f;
                float sub = Mathf.Sin(t * Mathf.PI * 2f * 58f) * 0.12f * env;
                data[i] = Mathf.Clamp(lp * 2.2f * env + sub, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("EntityBreathing", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateFootstepClip()
        {
            const int sr = 16000;
            int len = (int)(sr * 0.22f);
            float[] data = new float[len];
            var rng = new System.Random(202);
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float thudEnv = Mathf.Exp(-t * 24f);
                float gritEnv = Mathf.Exp(-t * 18f);
                float thud = Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(95f, 38f, Mathf.Clamp01(t * 8f))) * thudEnv;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.82f + n * 0.18f;
                data[i] = Mathf.Clamp(thud * 0.75f + lp * 0.9f * gritEnv, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("EntityStep", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateScratchClip()
        {
            const int sr = 16000;
            int len = (int)(sr * 0.55f);
            float[] data = new float[len];
            var rng = new System.Random(303);
            float prev = 0f;
            float bp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float scrape = Mathf.Sin(t * Mathf.PI / 0.55f);
                float stutter = 0.65f + 0.35f * Mathf.Sin(t * 42f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = n - prev * 0.8f;
                prev = n;
                bp = bp * 0.75f + hp * 0.25f;
                data[i] = Mathf.Clamp(bp * 1.4f * scrape * stutter, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("EntityScratch", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

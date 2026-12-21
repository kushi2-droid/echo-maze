using UnityEngine;
using UnityEngine.InputSystem;

namespace EchoMaze
{
    public enum AirlockState
    {
        Sealed,
        Opening,
        Open
    }

    /// <summary>
    /// Final sealed industrial bulkhead airlock.
    /// Player presses E within interactRange -> loud metallic sound emitted via NoiseSystem
    /// (attracting the entity for one final tense moment) while the heavy door slides open.
    /// Crossing the open threshold triggers GameSessionManager.TriggerVictory().
    /// </summary>
    public class AirlockController : MonoBehaviour
    {
        [SerializeField] private Transform doorLeaf;
        [SerializeField] private Transform exitThresholdZone;
        [SerializeField] private GameSessionConfig sessionConfig;
        [SerializeField] private GameSessionManager sessionManager;
        [SerializeField] private Transform player;

        public AirlockState State { get; private set; } = AirlockState.Sealed;
        public bool PlayerInInteractRange { get; private set; }
        public float OpenProgress { get; private set; }

        private Vector3 _closedLocalPos;
        private Vector3 _openLocalPos;
        private AudioSource _audioSource;
        private AudioClip _metallicOpenClip;

        public void Configure(
            Transform leaf,
            Transform threshold,
            GameSessionConfig cfg,
            GameSessionManager session,
            Transform playerTransform)
        {
            doorLeaf = leaf;
            exitThresholdZone = threshold;
            sessionConfig = cfg;
            sessionManager = session;
            player = playerTransform;
            if (doorLeaf != null)
            {
                _closedLocalPos = doorLeaf.localPosition;
                _openLocalPos = _closedLocalPos + new Vector3(0f, 2.75f, 0f);
            }
            State = AirlockState.Sealed;
            OpenProgress = 0f;
        }

        private void Awake()
        {
            if (doorLeaf != null)
            {
                _closedLocalPos = doorLeaf.localPosition;
                _openLocalPos = _closedLocalPos + new Vector3(0f, 2.75f, 0f);
            }

            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.spatialBlend = 1.0f;
            _audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            _audioSource.minDistance = 2f;
            _audioSource.maxDistance = 30f;
            _audioSource.dopplerLevel = 0f;
            _audioSource.playOnAwake = false;
            _metallicOpenClip = CreateMetallicGroanClip();
        }

        private void OnDestroy()
        {
            if (_metallicOpenClip != null) Destroy(_metallicOpenClip);
        }

        private void Update()
        {
            if (GamePauseController.IsPaused || sessionManager == null || sessionManager.Phase != GamePhase.Playing)
            {
                PlayerInInteractRange = false;
                return;
            }

            float range = sessionConfig != null ? sessionConfig.airlockInteractRange : 3.2f;
            if (player != null)
            {
                float d = Vector3.Distance(player.position, transform.position);
                PlayerInInteractRange = State == AirlockState.Sealed && d <= range;

                if (PlayerInInteractRange)
                {
                    Keyboard kb = Keyboard.current;
                    if (kb != null && kb.eKey.wasPressedThisFrame)
                    {
                        TryInteract();
                    }
                }

                // Check threshold crossing once open (or almost open)
                if (State == AirlockState.Open && exitThresholdZone != null)
                {
                    Vector3 delta = player.position - exitThresholdZone.position;
                    delta.y = 0f;
                    if (delta.magnitude <= 1.65f)
                    {
                        sessionManager.TriggerVictory();
                    }
                }
            }

            Advance(Time.deltaTime);
        }

        public bool TryInteract()
        {
            if (State != AirlockState.Sealed)
            {
                return false;
            }

            State = AirlockState.Opening;
            OpenProgress = 0f;

            // Loud metallic airlock opening sound attracts the entity via NoiseSystem
            float loudness = sessionConfig != null ? sessionConfig.airlockNoiseRadius : 46f;
            NoiseSystem.Emit(transform.position, loudness, NoiseKind.Airlock, false);

            if (_audioSource != null && _metallicOpenClip != null)
            {
                _audioSource.PlayOneShot(_metallicOpenClip, 0.78f);
            }

            return true;
        }

        public void Advance(float scaledDeltaTime)
        {
            if (State != AirlockState.Opening || scaledDeltaTime <= 0f)
            {
                return;
            }

            float duration = sessionConfig != null ? Mathf.Max(0.2f, sessionConfig.airlockOpenSeconds) : 3.2f;
            OpenProgress = Mathf.Clamp01(OpenProgress + scaledDeltaTime / duration);

            if (doorLeaf != null)
            {
                float eased = OpenProgress * OpenProgress * (3f - 2f * OpenProgress);
                doorLeaf.localPosition = Vector3.Lerp(_closedLocalPos, _openLocalPos, eased);
            }

            if (OpenProgress >= 1f)
            {
                State = AirlockState.Open;
            }
        }

        private static AudioClip CreateMetallicGroanClip()
        {
            const int sr = 16000;
            int len = (int)(sr * 2.8f);
            float[] data = new float[len];
            var rng = new System.Random(889);
            float lp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                // Initial heavy latch clang + rising hydraulic steel scrape
                float clangEnv = Mathf.Exp(-t * 9f);
                float clang = (Mathf.Sin(t * Mathf.PI * 2f * 185f) + Mathf.Sin(t * Mathf.PI * 2f * 412f) * 0.6f) * clangEnv * 0.7f;
                float scrapeEnv = Mathf.Clamp01(t * 3f) * Mathf.Clamp01((2.8f - t) * 1.6f);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.88f + n * 0.12f;
                float groan = Mathf.Sin(t * Mathf.PI * 2f * Mathf.Lerp(58f, 84f, t / 2.8f)) * 0.35f * scrapeEnv;
                data[i] = Mathf.Clamp(clang + (groan + lp * 0.9f * scrapeEnv) * 0.65f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("AirlockOpen", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

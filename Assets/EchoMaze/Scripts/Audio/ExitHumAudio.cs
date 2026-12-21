using UnityEngine;

namespace EchoMaze
{
    /// <summary>
    /// Quiet directional spatial hum emitted from the exit landmark so the player has
    /// an audio goal to orient toward in pitch darkness (WebGL-safe procedural clip).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class ExitHumAudio : MonoBehaviour
    {
        [SerializeField] private float volume = 0.22f;
        [SerializeField] private float maxDistance = 24f;
        [SerializeField] private float baseFrequency = 110f;

        private AudioClip _humClip;
        private AudioSource _source;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.spatialBlend = 1.0f;
            _source.rolloffMode = AudioRolloffMode.Logarithmic;
            _source.minDistance = 2.0f;
            _source.maxDistance = maxDistance;
            _source.loop = true;
            _source.dopplerLevel = 0f;
            _source.volume = volume;

            _humClip = CreateHumClip(baseFrequency);
            _source.clip = _humClip;
            _source.Play();
        }

        private void OnDestroy()
        {
            if (_humClip != null) Destroy(_humClip);
        }

        private static AudioClip CreateHumClip(float freq)
        {
            const int sr = 16000;
            int len = sr * 2;
            float[] data = new float[len];

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float mod = 0.85f + 0.15f * Mathf.Sin(t * Mathf.PI * 2f * 0.5f);
                float tone = Mathf.Sin(t * Mathf.PI * 2f * freq) * 0.6f
                           + Mathf.Sin(t * Mathf.PI * 2f * (freq * 1.5f)) * 0.25f;
                data[i] = tone * mod * 0.5f;
            }

            AudioClip clip = AudioClip.Create("ExitHum", len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

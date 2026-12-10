using System.Collections.Generic;
using UnityEngine;

namespace Tiangong.Gameplay
{
    public enum TiangongAudioBus
    {
        Master = 0,
        Music = 1,
        SFX = 2,
        UI = 3,
        Voice = 4
    }

    /// <summary>
    /// Audio bus & voice-pooled procedural SFX director:
    /// - 5 buses (Master/Music/SFX/UI/Voice) with squared slider loudness -> dB mapping & persistence.
    /// - Pooled 12-voice AudioSource cap, per-SFX retrigger guard (0.045s), and +-1 semitone pitch jitter.
    /// - Synthesizes crisp Daoist pentatonic clips on startup with zero external audio file bloat.
    /// </summary>
    public sealed class TiangongAudioDirector : MonoBehaviour
    {
        private const int VoicePoolSize = 12;
        private const string PrefPrefix = "tg_vol_";

        private readonly float[] _busVolumes = { 0.85f, 0.65f, 0.85f, 0.85f, 0.90f };
        private readonly List<AudioSource> _voices = new List<AudioSource>(VoicePoolSize);
        private readonly Dictionary<string, float> _lastPlayTimes = new Dictionary<string, float>();

        private AudioClip _buildClip;
        private AudioClip _hitClip;
        private AudioClip _uiClip;
        private AudioClip _skillClip;
        private AudioClip _waveClip;
        private bool _audioAvailable = true;

        private void Awake()
        {
            for (int i = 0; i < _busVolumes.Length; i++)
            {
                _busVolumes[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefPrefix + i, _busVolumes[i]));
            }
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                _audioAvailable = false;
                return;
            }
            try
            {
                for (int i = 0; i < VoicePoolSize; i++)
                {
                    var go = new GameObject($"AudioVoice_{i}");
                    go.transform.SetParent(transform, false);
                    var src = go.AddComponent<AudioSource>();
                    src.playOnAwake = false;
                    src.spatialBlend = 0f;
                    _voices.Add(src);
                }
                _buildClip = SynthesizeTone("tg_sfx_build", 523.25f, 659.25f, 0.14f, 0.28f); // C5 -> E5 jade chime
                _hitClip = SynthesizeTone("tg_sfx_hit", 196.0f, 110.0f, 0.08f, 0.22f);     // G3 impact thud
                _uiClip = SynthesizeTone("tg_sfx_ui", 783.99f, 783.99f, 0.06f, 0.20f);     // G5 crisp click
                _skillClip = SynthesizeTone("tg_sfx_skill", 392.0f, 783.99f, 0.28f, 0.30f); // G4 -> G5 harmonic cast
                _waveClip = SynthesizeTone("tg_sfx_wave", 261.63f, 392.0f, 0.32f, 0.28f);   // C4 -> G4 gong horn
            }
            catch
            {
                _audioAvailable = false;
            }
        }

        public float GetBusVolume(TiangongAudioBus bus) => _busVolumes[(int)bus];

        public void SetBusVolume(TiangongAudioBus bus, float linearSlider)
        {
            int idx = (int)bus;
            _busVolumes[idx] = Mathf.Clamp01(linearSlider);
            PlayerPrefs.SetFloat(PrefPrefix + idx, _busVolumes[idx]);
            PlayerPrefs.Save();
        }

        public static float LinearToDecibels(float linearSlider)
        {
            if (linearSlider <= 0.0001f) return -80f;
            return 20f * Mathf.Log10(linearSlider * linearSlider);
        }

        public void PlayBuild() => PlayClip("build", _buildClip, TiangongAudioBus.SFX, 0.7f, 1f);
        public void PlayHit() => PlayClip("hit", _hitClip, TiangongAudioBus.SFX, 0.45f, 1f);
        public void PlayUiClick() => PlayClip("ui", _uiClip, TiangongAudioBus.UI, 0.55f, 0.5f);
        public void PlaySkill() => PlayClip("skill", _skillClip, TiangongAudioBus.SFX, 0.85f, 0.5f);
        public void PlayWaveStart() => PlayClip("wave", _waveClip, TiangongAudioBus.SFX, 0.85f, 0.3f);

        private void PlayClip(string id, AudioClip clip, TiangongAudioBus bus, float gain, float semitoneJitter)
        {
            if (!_audioAvailable || clip == null) return;
            float now = Time.unscaledTime;
            if (_lastPlayTimes.TryGetValue(id, out float prev) && now - prev < 0.045f) return;
            _lastPlayTimes[id] = now;

            float master = _busVolumes[(int)TiangongAudioBus.Master];
            float busVol = _busVolumes[(int)bus];
            float effGain = gain * (master * master) * (busVol * busVol);
            if (effGain <= 0.001f) return;

            AudioSource free = null;
            for (int i = 0; i < _voices.Count; i++)
            {
                if (!_voices[i].isPlaying)
                {
                    free = _voices[i];
                    break;
                }
            }
            if (free == null) free = _voices[0];
            free.pitch = semitoneJitter > 0f ? Mathf.Pow(2f, Random.Range(-semitoneJitter, semitoneJitter) / 12f) : 1f;
            free.volume = Mathf.Clamp01(effGain);
            free.clip = clip;
            free.Play();
        }

        private static AudioClip SynthesizeTone(string clipName, float freqStart, float freqEnd, float durationSec, float peakAmp)
        {
            const int sampleRate = 22050;
            int samples = Mathf.Max(64, Mathf.RoundToInt(sampleRate * durationSec));
            var pcm = new float[samples];
            double phase = 0.0;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(Mathf.Min(1f, t * 8f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - t, 1.8f);
                float freq = Mathf.Lerp(freqStart, freqEnd, t);
                phase += (2.0 * System.Math.PI * freq) / sampleRate;
                float harmonic = Mathf.Sin((float)phase) * 0.72f + Mathf.Sin((float)phase * 2f) * 0.20f;
                pcm[i] = harmonic * env * peakAmp;
            }
            var clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(pcm, 0);
            return clip;
        }
    }
}

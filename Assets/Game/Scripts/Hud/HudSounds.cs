using UnityEngine;
using UnityEngine.Audio;

namespace PoliticalShift.Hud
{
    /**
     * The little sounds of the HUD, synthesized once (no audio files): a chime for every
     * vote in the box - higher with every step of the streak -, a short fanfare for a new
     * record, a tick for every line of the receipt and a falling pair of notes when a streak
     * is over. Played in 2D through the SFX group of the
     * settings' mixer (WebGL: straight to the listener, the source carrying the SFX slider,
     * like every SFX - AudioChannels, #3616).
     */
    public sealed class HudSounds
    {
        private const int SampleRate = 44100;
        private const string MixerGroup = "SFX";

        private readonly AudioSource m_Source;
        private readonly AudioClip m_Chime;
        private readonly AudioClip m_Fanfare;
        private readonly AudioClip m_Tick;
        private readonly AudioClip m_Break;

        public HudSounds(GameObject owner)
        {
            m_Source = owner.AddComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 0f;
            m_Source.volume = 0.55f;
            m_Source.ignoreListenerPause = true;
            Settings.SettingsManager settings = Settings.SettingsManager.Instance;
            AudioMixerGroup output = settings != null ? settings.FindOutput(MixerGroup) : null;
            m_Source.outputAudioMixerGroup = output;

            m_Chime = Notes("HUD Chime", new[] { 1318.5f }, 0.22f, 0.0f);
            m_Fanfare = Notes("HUD Fanfare", new[] { 784f, 988f, 1175f, 1568f }, 0.34f, 0.09f);
            m_Tick = Notes("HUD Tick", new[] { 2093f }, 0.05f, 0f);
            m_Break = Notes("HUD Break", new[] { 523f, 392f }, 0.18f, 0.08f);
        }

        /// <summary>A vote in the box; <paramref name="streak"/> (1 = no streak) raises the pitch.</summary>
        public void Vote(int streak)
        {
            m_Source.pitch = 1f + 0.09f * Mathf.Clamp(streak - 1, 0, 6);
            m_Source.PlayOneShot(m_Chime, 0.8f * Channel());
        }

        /// <summary>A line of the receipt comes in.</summary>
        public void Tick()
        {
            m_Source.pitch = 1f;
            m_Source.PlayOneShot(m_Tick, 0.45f * Channel());
        }

        /// <summary>A streak is over.</summary>
        public void Break()
        {
            m_Source.pitch = 1f;
            m_Source.PlayOneShot(m_Break, 0.5f * Channel());
        }

        public void Record()
        {
            m_Source.pitch = 1f;
            m_Source.PlayOneShot(m_Fanfare, Channel());
        }

        /// <summary>1 into the mixer; the SFX slider where the sources skip it (WebGL, #3616).</summary>
        private static float Channel() => Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Sfx);

        public void Dispose()
        {
            Object.Destroy(m_Chime);
            Object.Destroy(m_Fanfare);
            Object.Destroy(m_Tick);
            Object.Destroy(m_Break);
        }

        /// <summary>Bell-like notes one after the other (<paramref name="gap"/> s apart), each ringing <paramref name="ring"/> s.</summary>
        private static AudioClip Notes(string name, float[] frequencies, float ring, float gap)
        {
            int length = Mathf.CeilToInt((gap * (frequencies.Length - 1) + ring) * SampleRate);
            var data = new float[length];
            for (int n = 0; n < frequencies.Length; n++)
            {
                int start = Mathf.RoundToInt(gap * n * SampleRate);
                float f = frequencies[n];
                bool last = n == frequencies.Length - 1;
                float decay = last ? 9f : 14f;
                for (int i = start; i < length; i++)
                {
                    float t = (i - start) / (float)SampleRate;
                    float attack = Mathf.Clamp01(t / 0.004f);
                    float envelope = attack * Mathf.Exp(-decay * t);
                    // Fundamental plus a soft octave and a bell-like partial.
                    float s = Mathf.Sin(2f * Mathf.PI * f * t)
                              + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2f * t)
                              + 0.12f * Mathf.Sin(2f * Mathf.PI * f * 2.76f * t);
                    data[i] += 0.32f * envelope * s;
                }
            }

            var clip = AudioClip.Create(name, length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Gibberish
{
    /**
     * Says lines in gibberish (Animalese style): Speak turns the text into letter sounds
     * (GibberishText) and plays them one after the other in the speaker's Voice. Nothing
     * is shown; the text only gives rhythm and melody.
     *
     * The letters overlap a little (a letter sound is longer than the step to the next),
     * so the speaker plays them on a few AudioSources of its own, always on one that is
     * free - each letter keeps its own pitch and none is cut off with a click. The sources are 3D
     * (spatialBlend 1, linear roll-off up to MaxDistance) and go to Output, e.g. the SFX
     * group of the mixer.
     *
     * The line moves on with Time.deltaTime, so it stops in the pause (Time.timeScale = 0)
     * and goes on afterwards. A new line replaces the current one unless asked not to.
     *
     * Many speakers cost nothing while they are silent (#3563): the sources are only made for
     * the first letter that is heard, are switched on for a letter and off again once it has
     * played. A letter beyond MaxDistance from the AudioListener - where the linear roll-off
     * has nothing left of it - plays on no source at all; the line still moves on, so it
     * takes as long as ever and Finished comes at the same time.
     */
    public class GibberishSpeaker : MonoBehaviour
    {
        /// <summary>
        /// Enough for the slowest, deepest voice: a letter at pitch 0.3 lasts a third of a
        /// second, so several overlap even at a few letters per second.
        /// </summary>
        private const int SourceCount = 6;

        [SerializeField]
        private GibberishVoice m_Voice = GibberishVoice.Default;

        [Tooltip("Mixer group the voice goes to (e.g. SFX); none = straight to the listener.")]
        [SerializeField]
        private AudioMixerGroup m_Output;

        [Tooltip("Up to this distance (m) the voice is at full volume.")]
        [SerializeField, Min(0.1f)]
        private float m_MinDistance = 1.5f;

        [Tooltip("From this distance (m) on the voice can't be heard.")]
        [SerializeField, Min(0.2f)]
        private float m_MaxDistance = 14f;

        private readonly List<GibberishSyllable> m_Line = new();
        private readonly AudioSource[] m_Sources = new AudioSource[SourceCount];
        private System.Random m_Random;
        private int m_Next;
        private int m_NextSource;
        private int m_Enabled;
        private float m_Wait;

        private static AudioListener s_Listener;

        public GibberishVoice Voice
        {
            get => m_Voice;
            set => m_Voice = value;
        }

        public AudioMixerGroup Output
        {
            get => m_Output;
            set
            {
                m_Output = value;
                ApplySourceSettings();
            }
        }

        /// <summary>
        /// Asked for every letter: a factor on its volume, e.g. a volume slider where the voice
        /// skips the mixer (#3616). None = 1.
        /// </summary>
        public Func<float> VolumeScale { get; set; }

        public float MaxDistance
        {
            get => m_MaxDistance;
            set
            {
                m_MaxDistance = Mathf.Max(0.2f, value);
                ApplySourceSettings();
            }
        }

        /// <summary>True while a line is being said.</summary>
        public bool IsSpeaking => m_Next < m_Line.Count;

        /// <summary>Raised when a line was said to the end (not when it was stopped or replaced).</summary>
        public event Action<GibberishSpeaker> Finished;

        #region Public Methods

        /// <summary>
        /// Says <paramref name="text"/> in <paramref name="mood"/>. With <paramref name="interrupt"/>
        /// false nothing happens while another line is being said. Returns whether it started.
        /// </summary>
        public bool Speak(string text, GibberishMood mood = GibberishMood.Neutral, bool interrupt = true)
        {
            if (IsSpeaking && !interrupt)
            {
                return false;
            }

            m_Random ??= new System.Random(GetInstanceID());
            m_Line.Clear();
            m_Line.AddRange(GibberishText.ToSyllables(text, m_Voice, mood, m_Random));
            m_Next = 0;
            m_Wait = 0f;
            if (m_Line.Count == 0)
            {
                return false;
            }

            // The first letter right away, not a frame later: a hit should be answered at once.
            Step(0f);
            return true;
        }

        /// <summary>Stops the line; the letter that is playing fades out on its own.</summary>
        public void Stop()
        {
            m_Line.Clear();
            m_Next = 0;
        }

        #endregion

        #region Unity Event Functions

        private void OnDisable()
        {
            Stop();
        }

        private void OnValidate()
        {
            m_MaxDistance = Mathf.Max(m_MaxDistance, m_MinDistance + 0.1f);
            ApplySourceSettings();
        }

        private void Update()
        {
            if (IsSpeaking)
            {
                Step(Time.deltaTime);
            }

            if (m_Enabled > 0)
            {
                SwitchOffSilentSources();
            }
        }

        #endregion

        #region Private Methods

        /// <summary>Lets <paramref name="deltaTime"/> pass and plays every letter that is due.</summary>
        private void Step(float deltaTime)
        {
            m_Wait -= deltaTime;
            while (m_Wait <= 0f && m_Next < m_Line.Count)
            {
                GibberishSyllable syllable = m_Line[m_Next++];
                m_Wait += syllable.Duration;
                if (!syllable.IsPause)
                {
                    Play(syllable);
                }
            }

            if (m_Next >= m_Line.Count && m_Line.Count > 0)
            {
                m_Line.Clear();
                m_Next = 0;
                Finished?.Invoke(this);
            }
        }

        private void Play(GibberishSyllable syllable)
        {
            AudioClip clip = GibberishSounds.Clip(syllable.Sound);
            if (clip == null || !InEarshot())
            {
                return;
            }

            EnsureSources();
            AudioSource source = FreeSource();
            if (source == null)
            {
                return;
            }

            if (!source.enabled)
            {
                source.enabled = true;
                m_Enabled++;
            }

            source.Stop();
            source.clip = clip;
            source.pitch = syllable.Pitch;
            source.volume = syllable.Volume * (VolumeScale != null ? Mathf.Max(0f, VolumeScale()) : 1f);
            source.Play();
        }

        /// <summary>
        /// A source that isn't playing, starting after the last one used. Cutting a letter
        /// off mid-sound clicks, so a playing source is only taken when all are busy - then
        /// the one furthest through its letter, which is the quietest by then.
        /// </summary>
        private AudioSource FreeSource()
        {
            AudioSource furthest = null;
            float furthestThrough = -1f;
            for (int i = 0; i < SourceCount; i++)
            {
                int index = (m_NextSource + i) % SourceCount;
                AudioSource source = m_Sources[index];
                if (source == null)
                {
                    continue;
                }

                if (!source.isPlaying)
                {
                    m_NextSource = (index + 1) % SourceCount;
                    return source;
                }

                float through = source.clip != null && source.clip.length > 0f ? source.time / source.clip.length : 1f;
                if (through > furthestThrough)
                {
                    furthestThrough = through;
                    furthest = source;
                }
            }

            return furthest;
        }

        /// <summary>Whether a letter said here can be heard: within MaxDistance of the listener (none: always).</summary>
        private bool InEarshot()
        {
            if (s_Listener == null || !s_Listener.isActiveAndEnabled)
            {
                s_Listener = FindFirstObjectByType<AudioListener>();
                if (s_Listener == null)
                {
                    return true;
                }
            }

            return (s_Listener.transform.position - transform.position).sqrMagnitude <= m_MaxDistance * m_MaxDistance;
        }

        /// <summary>Sources whose letter has played are switched off: the audio system leaves them alone.</summary>
        private void SwitchOffSilentSources()
        {
            foreach (AudioSource source in m_Sources)
            {
                if (source != null && source.enabled && !source.isPlaying)
                {
                    source.enabled = false;
                    m_Enabled--;
                }
            }
        }

        private void EnsureSources()
        {
            if (m_Sources[0] != null)
            {
                return;
            }

            for (int i = 0; i < SourceCount; i++)
            {
                if (m_Sources[i] == null)
                {
                    m_Sources[i] = gameObject.AddComponent<AudioSource>();
                    m_Sources[i].enabled = false;
                }
            }

            ApplySourceSettings();
        }

        private void ApplySourceSettings()
        {
            foreach (AudioSource source in m_Sources)
            {
                if (source == null)
                {
                    continue;
                }

                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = m_MinDistance;
                source.maxDistance = m_MaxDistance;
                source.dopplerLevel = 0f;
                source.outputAudioMixerGroup = m_Output;
            }
        }

        #endregion
    }
}

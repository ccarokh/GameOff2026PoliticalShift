using System.Collections.Generic;
using Gibberish;
using UnityEngine;
using UnityEngine.Audio;

namespace PoliticalShift.Voters
{
    /**
     * The voice of a voter (#3482): gibberish in Animalese style (GibberishSpeaker), with a
     * fixed voice from the voter's seed, so every voter keeps sounding like itself. Added
     * by VoterNpc.Create. Only audio, no text.
     *
     * When it talks (lines and timings: VoterVoiceRules):
     * - Hit with the bat: at once, interrupting anything else, in the mood of the reaction -
     *   indignant (carries on), panicked (flees), angry (fights back), a groan (knocked out).
     * - Squirted with water (#3609): the first time a short indignant shout, at once; at more
     *   water nothing - it is wet already.
     * - Waiting in the queue: now and then a quiet murmur, at most MaxMurmurs voters at the
     *   same time and only near the player.
     * - Looked at: when the player looks at the voter's head from close by for a moment,
     *   it says hello; then it doesn't greet again for GreetCooldown seconds.
     * Knocked out, fighting or fleeing it starts no line of its own. Lines move on with
     * Time.deltaTime, so the voters are silent in the pause.
     *
     * The voice sits at head height and goes to the SFX group of the mixer
     * (SettingsManager), so the SFX slider controls it.
     */
    public class VoterVoice : MonoBehaviour
    {
        private const string MixerGroup = "SFX";

        /// <summary>Head height as a share of the body height.</summary>
        private const float HeadShare = 0.9f;

        private static readonly HashSet<VoterVoice> s_Murmuring = new();
        private static AudioMixerGroup s_Output;
        private static bool s_LookedForOutput;

        private VoterNpc m_Voter;
        private GibberishSpeaker m_Speaker;
        private float m_MurmurIn;
        private float m_LookedFor;
        private float m_GreetIn;

        public GibberishSpeaker Speaker => m_Speaker;

        #region Unity Event Functions

        private void Awake()
        {
            m_Voter = GetComponent<VoterNpc>();

            var voice = new GameObject("Voice");
            voice.transform.SetParent(transform, false);
            m_Speaker = voice.AddComponent<GibberishSpeaker>();
            m_Speaker.Output = FindOutput();
            m_Speaker.VolumeScale = SfxFactor;
        }

        private void Start()
        {
            if (m_Voter != null)
            {
                m_Speaker.Voice = GibberishVoice.FromSeed(m_Voter.Seed);
                m_Speaker.transform.localPosition = new Vector3(0f, m_Voter.Size.y * HeadShare, 0f);
            }

            m_MurmurIn = VoterVoiceRules.MurmurDelay(Random.value);
        }

        private void OnEnable()
        {
            if (m_Voter != null)
            {
                m_Voter.Hit += OnHit;
                m_Voter.Splashed += OnSplashed;
            }
        }

        private void OnDisable()
        {
            if (m_Voter != null)
            {
                m_Voter.Hit -= OnHit;
                m_Voter.Splashed -= OnSplashed;
            }

            s_Murmuring.Remove(this);
        }

        private void Update()
        {
            if (m_Voter == null || Time.deltaTime <= 0f)
            {
                return;
            }

            if (!m_Speaker.IsSpeaking)
            {
                s_Murmuring.Remove(this);
            }

            m_GreetIn -= Time.deltaTime;

            // Far from the player (#3563): nobody to greet, too far to murmur to.
            if (!VoterVoiceRules.CanChat(m_Voter.State) || m_Voter.UpdateEvery > 1)
            {
                m_LookedFor = 0f;
                return;
            }

            Camera view = ViewCamera();
            UpdateGreeting(view);
            UpdateMurmur(view);
        }

        #endregion

        #region Private Methods

        private void OnHit(VoterNpc voter, HitReaction reaction)
        {
            // Running off, it sounds like the way it runs (#3678): a cry of panic, a groan, indignation.
            GibberishMood? mood = reaction == HitReaction.Flee && voter != null ? FleeStyleRules.Mood(voter.FleeStyle) : VoterVoiceRules.MoodFor(reaction);
            string line = VoterVoiceRules.Pick(mood.HasValue ? VoterVoiceRules.LinesFor(mood.Value) ?? VoterVoiceRules.LinesFor(reaction) : null, Random.value);
            if (mood == null || line == null)
            {
                return;
            }

            s_Murmuring.Remove(this);
            m_Speaker.Speak(line, mood.Value);

            // Somebody who was just hit doesn't say hello right after.
            m_GreetIn = VoterVoiceRules.GreetCooldown;
        }

        /// <summary>Squirted (#3609): an indignant shout the first time, interrupting anything else.</summary>
        private void OnSplashed(VoterNpc voter, bool first)
        {
            string line = first ? VoterVoiceRules.Pick(VoterVoiceRules.Splashed, Random.value) : null;
            if (line == null)
            {
                return;
            }

            s_Murmuring.Remove(this);
            m_Speaker.Speak(line, GibberishMood.Indignant);
            m_GreetIn = VoterVoiceRules.GreetCooldown;
        }

        private void UpdateGreeting(Camera view)
        {
            bool looked = view != null && VoterVoiceRules.IsLookedAt(view.transform.position, view.transform.forward,
                m_Speaker.transform.position);
            m_LookedFor = looked ? m_LookedFor + Time.deltaTime : 0f;
            if (m_LookedFor < VoterVoiceRules.LookSeconds || m_GreetIn > 0f || m_Speaker.IsSpeaking)
            {
                return;
            }

            string line = VoterVoiceRules.Pick(VoterVoiceRules.Greetings, Random.value);
            if (m_Speaker.Speak(line, GibberishMood.Neutral, false))
            {
                m_GreetIn = VoterVoiceRules.GreetCooldown;
                m_LookedFor = 0f;
            }
        }

        private void UpdateMurmur(Camera view)
        {
            if (m_Voter.State != VoterState.Waiting || m_Voter.IsWalking)
            {
                return;
            }

            m_MurmurIn -= Time.deltaTime;
            if (m_MurmurIn > 0f)
            {
                return;
            }

            m_MurmurIn = VoterVoiceRules.MurmurDelay(Random.value);
            bool near = view != null && Vector3.Distance(view.transform.position, transform.position)
                <= VoterVoiceRules.MurmurDistance;
            if (!near || m_Speaker.IsSpeaking || s_Murmuring.Count >= VoterVoiceRules.MaxMurmurs)
            {
                return;
            }

            string line = VoterVoiceRules.Pick(VoterVoiceRules.Murmurs, Random.value);
            if (m_Speaker.Speak(line, GibberishMood.Murmur, false))
            {
                s_Murmuring.Add(this);
            }
        }

        /// <summary>The player's view camera; the main camera if there is no player.</summary>
        private static Camera ViewCamera()
        {
            GameManager manager = GameManager.Instance;
            if (manager != null && manager.Player != null && manager.Player.Camera != null
                && manager.Player.Camera.ViewCamera != null)
            {
                return manager.Player.Camera.ViewCamera;
            }

            return Camera.main;
        }

        /// <summary>1 into the mixer; the SFX slider where the voices skip it (WebGL, #3616).</summary>
        private static float SfxFactor() => Settings.AudioChannels.SourceFactor(Settings.AudioChannel.Sfx);

        /// <summary>
        /// The SFX group of the settings' mixer, looked up once; null if there is none, and
        /// always in WebGL, where the voices go straight to the listener (#3508). The poll workers
        /// chatting at the end of the night speak into it too (#3589).
        /// </summary>
        public static AudioMixerGroup FindOutput()
        {
            if (s_Output != null || s_LookedForOutput)
            {
                return s_Output;
            }

            if (!Settings.SettingsManager.RoutesToMixer)
            {
                s_LookedForOutput = true;
                return null;
            }

            Settings.SettingsManager settings = Settings.SettingsManager.Instance;
            if (settings == null || settings.Mixer == null)
            {
                // Maybe not up yet: try again for the next voter.
                return null;
            }

            s_LookedForOutput = true;
            s_Output = settings.FindOutput(MixerGroup);
            if (s_Output == null)
            {
                Debug.LogWarning($"{nameof(VoterVoice)}: no \"{MixerGroup}\" group in the mixer, voices go straight to the listener.");
            }

            return s_Output;
        }

        #endregion
    }
}

using Gibberish;
using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * What voters say and when (VoterVoice), kept free of Unity objects for the tests.
     * The lines are never shown - they only feed the gibberish voice its rhythm and
     * melody - so they are plain English and not localized.
     */
    public static class VoterVoiceRules
    {
        /// <summary>A voter counts as looked at within this distance (m) of the camera ...</summary>
        public const float LookDistance = 3.5f;

        /// <summary>... and this angle (degrees) off the view direction.</summary>
        public const float LookAngle = 12f;

        /// <summary>Seconds the player has to look before the voter says hello (not while sweeping past).</summary>
        public const float LookSeconds = 0.35f;

        /// <summary>Seconds before the same voter greets again.</summary>
        public const float GreetCooldown = 20f;

        /// <summary>Seconds between two murmurs of a waiting voter.</summary>
        public const float MinMurmurSeconds = 7f;

        public const float MaxMurmurSeconds = 18f;

        /// <summary>At most this many voters murmur at the same time.</summary>
        public const int MaxMurmurs = 2;

        /// <summary>Voters farther than this (m) from the player don't murmur (nobody would hear it).</summary>
        public const float MurmurDistance = 14f;

        public static readonly string[] Greetings =
        {
            "Hello there!",
            "Oh, hi!",
            "Nice day to vote, huh?",
            "Can I help you?",
            "Do I know you?",
            "Good morning!",
            "Hm? What is it?",
            "Lovely weather today.",
        };

        public static readonly string[] Murmurs =
        {
            "How long is this going to take?",
            "I hope they have pens.",
            "My feet hurt.",
            "Who even runs this place?",
            "Same as last year, I guess.",
            "Is this the right line?",
            "Hmm, hmm, hmm.",
            "Why is it so slow today?",
            "I should have stayed home.",
        };

        private static readonly string[] Indignant =
        {
            "Hey! What was that?",
            "Ow! Watch it!",
            "Excuse me?!",
            "Rude!",
            "Ouch! Hey!",
        };

        /// <summary>What a voter shouts when the water hits it first (#3609) - indignant, short.</summary>
        public static readonly string[] Splashed =
        {
            "Hey! I'm soaked!",
            "Eww! Water?!",
            "Are you kidding me?!",
            "My good shirt!",
            "Pfff! Hey!",
        };

        private static readonly string[] Panicked =
        {
            "Aaah! Help!",
            "No no no no!",
            "I'm out of here!",
            "Somebody call the police!",
        };

        private static readonly string[] Angry =
        {
            "Oh, you want a fight?",
            "That's it!",
            "You'll regret that!",
            "Come here, you!",
        };

        private static readonly string[] Groans =
        {
            "Ugh...",
            "Ooh, my head...",
            "Mmmh...",
        };

        /// <summary>The mood of the answer to a hit; null = the voter says nothing.</summary>
        public static GibberishMood? MoodFor(HitReaction reaction)
        {
            return reaction switch
            {
                HitReaction.CarryOn => GibberishMood.Indignant,
                HitReaction.Flee => GibberishMood.Panicked,
                HitReaction.FightBack => GibberishMood.Angry,
                HitReaction.KnockOut => GibberishMood.Groan,
                _ => null,
            };
        }

        /// <summary>The lines a hit can be answered with; empty if the voter says nothing.</summary>
        public static string[] LinesFor(HitReaction reaction)
        {
            return reaction switch
            {
                HitReaction.CarryOn => Indignant,
                HitReaction.Push => Indignant,
                HitReaction.Flee => Panicked,
                HitReaction.FightBack => Angry,
                HitReaction.KnockOut => Groans,
                _ => System.Array.Empty<string>(),
            };
        }

        /// <summary>The lines of <paramref name="mood"/> as an answer to a hit (#3678: how a voter runs off); null for a mood without any.</summary>
        public static string[] LinesFor(GibberishMood mood)
        {
            return mood switch
            {
                GibberishMood.Indignant => Indignant,
                GibberishMood.Panicked => Panicked,
                GibberishMood.Angry => Angry,
                GibberishMood.Groan => Groans,
                _ => null,
            };
        }

        /// <summary>One of <paramref name="lines"/> for <paramref name="roll"/> in [0, 1); null if there are none.</summary>
        public static string Pick(string[] lines, float roll)
        {
            if (lines == null || lines.Length == 0)
            {
                return null;
            }

            int index = Mathf.Clamp(Mathf.FloorToInt(roll * lines.Length), 0, lines.Length - 1);
            return lines[index];
        }

        /// <summary>
        /// True if a point (the voter's head) is close in front of the camera, within
        /// LookDistance and LookAngle of the view direction.
        /// </summary>
        public static bool IsLookedAt(Vector3 camera, Vector3 viewDirection, Vector3 point,
            float maxDistance = LookDistance, float maxAngle = LookAngle)
        {
            Vector3 toPoint = point - camera;
            float distance = toPoint.magnitude;
            if (distance > maxDistance || distance < 1e-4f || viewDirection.sqrMagnitude < 1e-8f)
            {
                return false;
            }

            return Vector3.Angle(viewDirection, toPoint) <= maxAngle;
        }

        /// <summary>
        /// True if a voter in <paramref name="state"/> may start a line of its own (murmur,
        /// greeting): not while knocked out or fighting. Answers to hits don't ask.
        /// </summary>
        public static bool CanChat(VoterState state)
        {
            return state != VoterState.KnockedOut && state != VoterState.Fighting && state != VoterState.Fleeing;
        }

        /// <summary>Seconds until the next murmur for <paramref name="roll"/> in [0, 1].</summary>
        public static float MurmurDelay(float roll)
        {
            return Mathf.Lerp(MinMurmurSeconds, MaxMurmurSeconds, Mathf.Clamp01(roll));
        }
    }
}

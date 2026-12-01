using Gibberish;
using PoliticalShift.Tools;

namespace PoliticalShift.Voters
{
    /// <summary>How a voter runs off once it has had enough (#3678, FleeStyleRules).</summary>
    public enum FleeStyle
    {
        /// <summary>Hit again and again: a panicked sprint with a cry.</summary>
        Panic,

        /// <summary>Beaten (hammer, fists): it runs, its hand at its head.</summary>
        Hurt,

        /// <summary>Squirted: dripping wet, it shakes itself and hurries off.</summary>
        Dripping,

        /// <summary>Darted: annoyed, it grumbles and walks off briskly.</summary>
        Grumbling,
    }

    /**
     * How a voter flees, as pure functions (#3678). What drove it off shows: water leaves it
     * dripping and hurrying, darts annoyed and walking off briskly, the hammer or the fists
     * running with its hand at its head. And how hard it was: who had to be hit again and
     * again (PanicHits and more) runs in panic, at a sprint and with a cry - whatever it was.
     * The look comes from the reaction to the hit itself (the shake of the water #3609, the
     * huff, the hit to the head); here are the pace and the voice.
     */
    public static class FleeStyleRules
    {
        /// <summary>From this many hits a voter runs in panic, whatever hit it.</summary>
        public const int DefaultPanicHits = 4;

        /// <summary>The way a voter flees after <paramref name="hits"/> hits, the last with <paramref name="weapon"/>.</summary>
        public static FleeStyle Choose(PlayerAttack weapon, int hits, int panicHits = DefaultPanicHits)
        {
            if (hits >= panicHits)
            {
                return FleeStyle.Panic;
            }

            return weapon switch
            {
                PlayerAttack.Water => FleeStyle.Dripping,
                PlayerAttack.Dart => FleeStyle.Grumbling,
                _ => FleeStyle.Hurt,
            };
        }

        /// <summary>
        /// Its speed as a share of the flee speed: the panic a sprint above it, the beaten its
        /// run, the wet a hurry, the darted a brisk walk - all faster than a walk home.
        /// </summary>
        public static float SpeedFactor(FleeStyle style) => style switch
        {
            FleeStyle.Panic => 1.2f,
            FleeStyle.Hurt => 1f,
            FleeStyle.Dripping => 0.7f,
            _ => 0.6f,
        };

        /// <summary>The voice it runs off with (VoterVoice): a cry of panic, a groan, or indignation.</summary>
        public static GibberishMood Mood(FleeStyle style) => style switch
        {
            FleeStyle.Panic => GibberishMood.Panicked,
            FleeStyle.Hurt => GibberishMood.Groan,
            _ => GibberishMood.Indignant,
        };
    }
}

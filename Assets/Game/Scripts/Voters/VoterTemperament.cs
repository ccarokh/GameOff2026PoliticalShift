using UnityEngine;

namespace PoliticalShift.Voters
{
    /**
     * A voter's temperament (#3516), rolled from its seed: the same voter always has the same
     * one, a crowd has all sorts. It weights which variant of an expression the voter shows
     * (VoterMoodRules.LookFor) and how strongly - so a row of voters leaving doesn't grin in
     * unison like clones.
     */
    public readonly struct VoterTemperament
    {
        public VoterTemperament(float cheer, float patience, float expressiveness, float liveliness, bool specialEyes)
        {
            Cheer = Mathf.Clamp01(cheer);
            Patience = Mathf.Clamp01(patience);
            Expressiveness = expressiveness;
            Liveliness = Mathf.Clamp01(liveliness);
            SpecialEyes = specialEyes;
        }

        /// <summary>0 grumpy .. 1 sunny: how often the cheerful variants turn up.</summary>
        public float Cheer { get; }

        /// <summary>0 impatient .. 1 patient: when the queue gets boring, and how annoyed.</summary>
        public float Patience { get; }

        /// <summary>How strongly the face plays an expression (about 0.7 .. 1.15 of the preset).</summary>
        public float Expressiveness { get; }

        /// <summary>0 still .. 1 lively: how often the body joins in (waving, hopping, a thumb up).</summary>
        public float Liveliness { get; }

        /// <summary>True if the voter's joy shows as ^^ eyes; the others keep their eyes open.</summary>
        public bool SpecialEyes { get; }

        /// <summary>Seconds in the queue until this voter gets bored (12 .. 35).</summary>
        public float BoredAfter => Mathf.Lerp(12f, 35f, Patience);

        /// <summary>The temperament of the voter with <paramref name="seed"/>.</summary>
        public static VoterTemperament FromSeed(int seed)
        {
            // Its own stream, apart from the look's and the voice's rolls of the same seed.
            var random = new System.Random(Mix(seed, 0x3c6ef372u));
            float cheer = (float)random.NextDouble();
            float patience = (float)random.NextDouble();
            float expressiveness = Mathf.Lerp(0.7f, 1.15f, (float)random.NextDouble());
            float liveliness = (float)random.NextDouble();
            bool specialEyes = random.NextDouble() < 0.4;
            return new VoterTemperament(cheer, patience, expressiveness, liveliness, specialEyes);
        }

        /// <summary>
        /// A well-mixed, non-negative seed for System.Random from <paramref name="seed"/> and
        /// <paramref name="salt"/>. (System.Random takes the absolute value of its seed, so a
        /// plain seed * a + b gives pairs of voters the same stream.)
        /// </summary>
        public static int Mix(int seed, uint salt)
        {
            unchecked
            {
                uint x = (uint)seed ^ salt;
                x ^= x >> 16;
                x *= 0x7feb352du;
                x ^= x >> 15;
                x *= 0x846ca68bu;
                x ^= x >> 16;
                return (int)(x & 0x7fffffffu);
            }
        }
    }
}

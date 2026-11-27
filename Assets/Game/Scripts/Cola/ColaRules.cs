using System;
using System.Text;
using UnityEngine;

namespace PoliticalShift.Cola
{
    /// <summary>The two cans of the vending machine in the corridor (#3571).</summary>
    public enum ColaFlavor
    {
        Red,
        Blue,
    }

    /// <summary>What a can of cola does to the player (#3571): three good, three bad.</summary>
    public enum ColaEffect
    {
        /// <summary>Nothing (no can drunk, or it wore off).</summary>
        None,

        /// <summary>+ Walks faster, swings again sooner.</summary>
        SpeedBoost,

        /// <summary>+ The guards see less of the player, suspicion rises slower.</summary>
        Unnoticed,

        /// <summary>+ The clock runs slower; the people and everything else run on as usual.</summary>
        SlowMotion,

        /// <summary>- Audible hiccups: the guards see more of the player, suspicion rises faster.</summary>
        Hiccups,

        /// <summary>- Clearly slower for a while.</summary>
        SugarCrash,

        /// <summary>- A drop of alcohol in it: the view sways, the letters on the ballots swim.</summary>
        Spiked,
    }

    /**
     * What a can from the vending machine does (#3571), as pure rules.
     *
     * - A can costs CanPrice (the sign says "$2.00 · EITHER WAY"), paid from the wallet; with
     *   less than that the buttons are locked.
     * - Every can rolls its effect anew from the pool of six - three good, three bad, equally
     *   likely overall: two of money is a coin toss. Red and Blue only shift the weights within
     *   the pool (Red rather the boost, Blue rather the calm ones), never which half wins.
     * - The player only learns the effect after drinking.
     * - Effects don't stack: a new can replaces the running effect and lasts its own duration
     *   (ColaSettings, one minute real time by default) - never longer than that.
     * - Suspicion changes its slope only: Unnoticed slows it, Hiccups speed it up; none is
     *   ever taken away.
     *
     * Tested in ColaRulesTests.
     */
    public static class ColaRules
    {
        /// <summary>The effects in the order of the weights in ColaSettings.</summary>
        public static readonly ColaEffect[] Pool =
        {
            ColaEffect.SpeedBoost, ColaEffect.Unnoticed, ColaEffect.SlowMotion,
            ColaEffect.Hiccups, ColaEffect.SugarCrash, ColaEffect.Spiked,
        };

        /// <summary>Whether <paramref name="effect"/> helps the player.</summary>
        public static bool IsGood(ColaEffect effect) =>
            effect == ColaEffect.SpeedBoost || effect == ColaEffect.Unnoticed || effect == ColaEffect.SlowMotion;

        /// <summary>Whether a can can be bought with <paramref name="balance"/> at <paramref name="price"/>.</summary>
        public static bool CanBuy(int balance, int price) => price >= 0 && balance >= price;

        /// <summary>
        /// The effect of a can: <paramref name="roll"/> (0..1) picked from <paramref name="weights"/>
        /// (one per entry of Pool, negatives count as 0). All weights 0: the pool, equally weighted.
        /// </summary>
        public static ColaEffect Pick(float[] weights, float roll)
        {
            float total = 0f;
            for (int i = 0; i < Pool.Length; i++)
            {
                total += Weight(weights, i);
            }

            roll = Mathf.Clamp01(roll);
            if (total <= 0f)
            {
                return Pool[Mathf.Min(Pool.Length - 1, (int)(roll * Pool.Length))];
            }

            float at = roll * total;
            for (int i = 0; i < Pool.Length; i++)
            {
                at -= Weight(weights, i);
                if (at < 0f)
                {
                    return Pool[i];
                }
            }

            // roll == 1: the last effect with any weight.
            for (int i = Pool.Length - 1; i >= 0; i--)
            {
                if (Weight(weights, i) > 0f)
                {
                    return Pool[i];
                }
            }

            return Pool[0];
        }

        /// <summary>The share of the good half in <paramref name="weights"/> (0..1).</summary>
        public static float GoodShare(float[] weights)
        {
            float good = 0f, total = 0f;
            for (int i = 0; i < Pool.Length; i++)
            {
                float w = Weight(weights, i);
                total += w;
                if (IsGood(Pool[i]))
                {
                    good += w;
                }
            }

            return total > 0f ? good / total : 0.5f;
        }

        private static float Weight(float[] weights, int i) => weights != null && i < weights.Length ? Mathf.Max(0f, weights[i]) : 0f;

        /// <summary>
        /// Mixes the letters inside the words of <paramref name="text"/>: each word longer than
        /// three letters keeps its first and last letter and has its inner ones shuffled with
        /// <paramref name="seed"/>; <paramref name="share"/> (0..1) is how many words are hit. Still
        /// readable with effort - the ballots under "Spiked" (#3571).
        /// </summary>
        public static string Scramble(string text, float share, int seed)
        {
            if (string.IsNullOrEmpty(text) || share <= 0f)
            {
                return text;
            }

            var random = new System.Random(seed);
            var result = new StringBuilder(text.Length);
            int i = 0;
            while (i < text.Length)
            {
                if (!char.IsLetter(text[i]))
                {
                    result.Append(text[i++]);
                    continue;
                }

                int start = i;
                while (i < text.Length && char.IsLetter(text[i]))
                {
                    i++;
                }

                char[] word = text.Substring(start, i - start).ToCharArray();
                if (word.Length > 3 && random.NextDouble() < share)
                {
                    Shuffle(word, random);
                }

                result.Append(word);
            }

            return result.ToString();
        }

        /// <summary>Shuffles the inner letters of <paramref name="word"/>; at least one moves when there are two different ones.</summary>
        private static void Shuffle(char[] word, System.Random random)
        {
            string before = new(word);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                for (int k = word.Length - 2; k > 1; k--)
                {
                    int j = 1 + random.Next(k);
                    (word[k], word[j]) = (word[j], word[k]);
                }

                if (new string(word) != before)
                {
                    return;
                }
            }
        }
    }

    /**
     * The drink the player has in him right now (#3571): which effect and how long it still
     * lasts. Not stackable - a new can replaces the old effect with its own full duration.
     * Plain C#: tested in ColaRulesTests.
     */
    public class ColaState
    {
        public ColaEffect Effect { get; private set; } = ColaEffect.None;

        /// <summary>Real seconds the effect still lasts.</summary>
        public float Remaining { get; private set; }

        /// <summary>The full duration of the running effect (for the HUD).</summary>
        public float Duration { get; private set; }

        public bool IsActive => Effect != ColaEffect.None && Remaining > 0f;

        /// <summary>Raised when the effect changes (a can drunk, or worn off).</summary>
        public event Action Changed;

        /// <summary>Drinks a can with <paramref name="effect"/> for <paramref name="seconds"/>: replaces whatever ran.</summary>
        public void Drink(ColaEffect effect, float seconds)
        {
            Effect = seconds > 0f ? effect : ColaEffect.None;
            Duration = Mathf.Max(0f, seconds);
            Remaining = Duration;
            Changed?.Invoke();
        }

        /// <summary>Lets <paramref name="seconds"/> of real time pass; the effect wears off at 0.</summary>
        public void Tick(float seconds)
        {
            if (!IsActive)
            {
                return;
            }

            Remaining = Mathf.Max(0f, Remaining - Mathf.Max(0f, seconds));
            if (Remaining <= 0f)
            {
                Effect = ColaEffect.None;
                Changed?.Invoke();
            }
        }

        /// <summary>Ends the effect at once (a new level).</summary>
        public void Clear()
        {
            bool was = IsActive;
            Effect = ColaEffect.None;
            Remaining = Duration = 0f;
            if (was)
            {
                Changed?.Invoke();
            }
        }
    }
}

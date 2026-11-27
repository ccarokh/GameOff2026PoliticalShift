using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.BallotMiniGame;

/**
 * How the ballots of one stack are shuffled (BallotShuffle): two candidates leave only two
 * possible orders (six with the misprinted third one), so plain dice give the same ballot
 * again about every second time. The rule hands out the prints of a stack one by one and
 * never repeats the order of the ballot before.
 */
public class BallotShuffleTests
{
    private const int Draws = 400;

    /// <summary>The key of every print a difficulty can produce at all.</summary>
    private static HashSet<string> AllKeys(BallotDifficulty difficulty, bool misprint)
    {
        var keys = new HashSet<string>();
        var random = new System.Random(3524);
        for (int i = 0; i < 2000; i++)
        {
            keys.Add(BallotPrint.For(difficulty, misprint, random).Key);
        }

        return keys;
    }

    [Test]
    public void TwoCandidates_LeaveTwoOrders_SixWithTheMisprint()
    {
        Assert.AreEqual(2, BallotLayout.OptionCount);
        Assert.AreEqual(2, AllKeys(BallotDifficulty.Shuffled, false).Count, "two rows, two orders");
        Assert.AreEqual(6, AllKeys(BallotDifficulty.Shuffled, true).Count, "three rows, six orders");
        Assert.AreEqual(1, AllKeys(BallotDifficulty.Normal, false).Count, "normal ballots never shuffle");
    }

    [Test]
    public void For_ShufflesWithoutABias()
    {
        var counts = new Dictionary<string, int>();
        var random = new System.Random(3524);
        for (int i = 0; i < 6000; i++)
        {
            string key = BallotPrint.For(BallotDifficulty.Shuffled, true, random).Key;
            counts.TryGetValue(key, out int seen);
            counts[key] = seen + 1;
        }

        Assert.AreEqual(6, counts.Count);
        foreach (KeyValuePair<string, int> pair in counts)
        {
            Assert.That(pair.Value, Is.InRange(850, 1150), "every order about as often: " + pair.Key);
        }
    }

    [Test]
    public void WithTwoOrders_TheSameOneComesTwiceAtMost()
    {
        // Zwei Kandidaten = zwei Reihenfolgen. Striktes Abwechseln waere ein Takt, den man
        // mitzaehlen kann - eine Wiederholung ist erlaubt, drei gleiche nie.
        var shuffle = new BallotShuffle(new System.Random(3524));
        string previous = null;
        int run = 0;
        bool sawARepeat = false;
        for (int i = 0; i < Draws; i++)
        {
            string key = shuffle.Next(BallotDifficulty.Shuffled, false).Key;
            run = key == previous ? run + 1 : 0;
            if (run > 0)
            {
                sawARepeat = true;
            }

            Assert.LessOrEqual(run, 1, "ballot " + i + " is the third " + key + " in a row");
            previous = key;
        }

        Assert.IsTrue(sawARepeat, "with two orders a repeat has to happen - else it is just alternation");
    }

    [Test]
    public void WithTheMisprint_NeverRepeats_AndStillUsesEveryOrder()
    {
        var shuffle = new BallotShuffle(new System.Random(7));
        var seen = new HashSet<string>();
        string previous = null;
        for (int i = 0; i < Draws; i++)
        {
            BallotPrint print = shuffle.Next(BallotDifficulty.ShuffledCopy, true);
            Assert.AreNotEqual(previous, print.Key, "ballot " + i + " looks like the one before");
            Assert.IsTrue(print.Grayscale, "a copy stays grey");
            Assert.IsTrue(print.Misprint, "the misprinted candidate stays on the ballot");
            Assert.AreEqual(3, print.RowCount);
            seen.Add(print.Key);
            previous = print.Key;
        }

        Assert.AreEqual(6, seen.Count, "all six orders still come up");
    }

    [Test]
    public void Normal_StaysTheSameBallotEveryTime()
    {
        var shuffle = new BallotShuffle(new System.Random(1));
        for (int i = 0; i < 20; i++)
        {
            Assert.IsTrue(shuffle.Next(BallotDifficulty.Normal, false).IsNormal);
        }

        for (int i = 0; i < 20; i++)
        {
            BallotPrint print = shuffle.Next(BallotDifficulty.Normal, true);
            Assert.IsTrue(print.IsInOrder, "with the misprint the rows stay in order as well");
            Assert.IsTrue(print.Misprint);
        }
    }

    [Test]
    public void AfterANormalStack_TheNextShuffledBallot_IsFree()
    {
        var shuffle = new BallotShuffle(new System.Random(2));
        shuffle.Next(BallotDifficulty.Shuffled, false);
        shuffle.Next(BallotDifficulty.Normal, false);

        Assert.IsNull(shuffle.Last, "the normal ballot clears what came before");
    }

    [Test]
    public void Reset_StartsANewStack()
    {
        var shuffle = new BallotShuffle(new System.Random(5));
        shuffle.Next(BallotDifficulty.Shuffled, false);
        Assert.IsNotNull(shuffle.Last);

        shuffle.Reset();
        Assert.IsNull(shuffle.Last);
    }

    [Test]
    public void Last_IsTheOrderOfTheBallotJustHandedOut()
    {
        var shuffle = new BallotShuffle(new System.Random(9));
        BallotPrint print = shuffle.Next(BallotDifficulty.Shuffled, true);
        int[] last = shuffle.Last;

        Assert.AreEqual(3, last.Length);
        for (int row = 0; row < last.Length; row++)
        {
            Assert.AreEqual(print.OptionInRow(row), last[row]);
        }

        last[0] = -1;
        Assert.AreNotEqual(-1, shuffle.Last[0], "a copy, not the rule's own memory");
    }
}

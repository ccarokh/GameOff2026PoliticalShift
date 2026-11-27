using NUnit.Framework;
using PoliticalShift;
using PoliticalShift.BallotMiniGame;

/**
 * Which ballots the running election uses (BallotDifficultyRules): the stage says it, and
 * without a GameManager they are the normal ones - plus the news that announces them.
 */
public class BallotDifficultyTests
{
    [Test]
    public void WithoutAGameManager_TheBallotsAreNormal()
    {
        Assert.AreEqual(BallotDifficulty.Normal, BallotDifficultyRules.Current);
        Assert.IsFalse(BallotDifficultyRules.CurrentMisprint);
    }

    [Test]
    public void OnlyNewBallotsMakeTheNews()
    {
        Assert.IsNull(BallotDifficultyRules.HeadlineKey(BallotDifficulty.Normal));
        Assert.AreEqual("head_ballots_shuffled", BallotDifficultyRules.HeadlineKey(BallotDifficulty.Shuffled));
        Assert.AreEqual("head_ballots_copy", BallotDifficultyRules.HeadlineKey(BallotDifficulty.ShuffledCopy));
        Assert.AreEqual("head_ballots_misprint", BallotDifficultyRules.MisprintHeadlineKey);
        Assert.AreEqual("msg_ballots_misprint", BallotDifficultyRules.MisprintMessageKey);
    }
}

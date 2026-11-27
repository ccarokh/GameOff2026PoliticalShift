using NUnit.Framework;
using PoliticalShift.BallotMiniGame;

public class VotingBoothTests
{
    private static BallotSessionSummary Summary(BallotSessionResult result, int red, int blue, int invalid = 0)
    {
        return new BallotSessionSummary(red + blue, invalid, result, new[] { red, blue });
    }

    [Test]
    public void CountVotes_Left_CountsEachBallotForItsParty()
    {
        var votes = new VoteCounter();

        VotingBooth.CountVotes(votes, Summary(BallotSessionResult.Left, red: 3, blue: 2, invalid: 4));

        Assert.AreEqual(3, votes.Get(Party.Red));
        Assert.AreEqual(2, votes.Get(Party.Blue));
    }

    [Test]
    public void CountVotes_Left_AddsToExistingCount()
    {
        var votes = new VoteCounter();
        votes.Add(Party.Blue, 10);

        VotingBooth.CountVotes(votes, Summary(BallotSessionResult.Left, red: 1, blue: 1));

        Assert.AreEqual(1, votes.Get(Party.Red));
        Assert.AreEqual(11, votes.Get(Party.Blue));
    }

    [Test]
    public void CountVotes_Caught_ForfeitsAll()
    {
        var votes = new VoteCounter();
        int changes = 0;
        votes.Changed += () => changes++;

        VotingBooth.CountVotes(votes, Summary(BallotSessionResult.Caught, red: 5, blue: 2));

        Assert.AreEqual(0, votes.Get(Party.Red));
        Assert.AreEqual(0, votes.Get(Party.Blue));
        Assert.AreEqual(0, changes);
    }

    [Test]
    public void CountVotes_Left_NoBallots_ChangesNothing()
    {
        var votes = new VoteCounter();
        int changes = 0;
        votes.Changed += () => changes++;

        VotingBooth.CountVotes(votes, Summary(BallotSessionResult.Left, red: 0, blue: 0, invalid: 0));

        Assert.AreEqual(0, changes);
    }

    [Test]
    public void CountVotes_IgnoresOptionsWithoutParty()
    {
        var votes = new VoteCounter();

        VotingBooth.CountVotes(votes, new BallotSessionSummary(9, 0, BallotSessionResult.Left, new[] { 1, 2, 6 }));

        Assert.AreEqual(1, votes.Get(Party.Red));
        Assert.AreEqual(2, votes.Get(Party.Blue));
    }

    [Test]
    public void CountVotes_WithoutCounter_DoesNothing()
    {
        Assert.DoesNotThrow(() => VotingBooth.CountVotes(null, Summary(BallotSessionResult.Left, red: 1, blue: 1)));
    }

    [Test]
    public void Summary_ValidFor_OutOfRange_IsZero()
    {
        BallotSessionSummary summary = Summary(BallotSessionResult.Left, red: 2, blue: 3);

        Assert.AreEqual(2, summary.ValidFor(0));
        Assert.AreEqual(3, summary.ValidFor(1));
        Assert.AreEqual(0, summary.ValidFor(2));
        Assert.AreEqual(0, summary.ValidFor(-1));
        Assert.AreEqual(0, default(BallotSessionSummary).ValidFor(0));
    }

    [Test]
    public void Summary_KeepsItsOwnCopyOfTheCounts()
    {
        int[] perOption = { 1, 1 };
        var summary = new BallotSessionSummary(2, 0, BallotSessionResult.Left, perOption);

        // The mini game clears its array on the next round.
        perOption[0] = 0;

        Assert.AreEqual(1, summary.ValidFor(0));
    }

    [Test]
    public void CountVotes_Left_CountsInvalidBallots()
    {
        var votes = new VoteCounter();

        VotingBooth.CountVotes(votes, Summary(BallotSessionResult.Left, red: 1, blue: 0, invalid: 4));

        Assert.AreEqual(4, votes.Invalid);
        Assert.AreEqual(1, votes.Get(Party.Red));
    }

    [Test]
    public void CountVotes_Caught_ForfeitsInvalidBallotsToo()
    {
        var votes = new VoteCounter();

        VotingBooth.CountVotes(votes, Summary(BallotSessionResult.Caught, red: 0, blue: 0, invalid: 3));

        Assert.AreEqual(0, votes.Invalid);
    }

    private const int Reward = 1;
    private const int Penalty = 2;

    [Test]
    public void Payout_OwnPartyBallots_EarnTheReward()
    {
        Assert.AreEqual(3, VotingBooth.Payout(Summary(BallotSessionResult.Left, red: 3, blue: 0), Party.Red, Reward, Penalty));
    }

    [Test]
    public void Payout_BallotsForTheOtherParty_CostThePenalty()
    {
        Assert.AreEqual(-4, VotingBooth.Payout(Summary(BallotSessionResult.Left, red: 2, blue: 0), Party.Blue, Reward, Penalty));
    }

    [Test]
    public void Payout_OnlyInvalidBallots_IsNothing()
    {
        // #3529: invalid ballots are neutral - no penalty, no reward.
        Assert.AreEqual(0, VotingBooth.Payout(Summary(BallotSessionResult.Left, red: 0, blue: 0, invalid: 3), Party.Red, Reward, Penalty));
    }

    [Test]
    public void Payout_Mixed_IsTheNetSum_InvalidOnesFree()
    {
        // 5 right (+5), 1 for the other party (-2), 2 invalid (0).
        Assert.AreEqual(3, VotingBooth.Payout(Summary(BallotSessionResult.Left, red: 1, blue: 5, invalid: 2), Party.Blue, Reward, Penalty));
    }

    [Test]
    public void Payout_InvalidBallots_ChangeNothing()
    {
        BallotSessionSummary without = Summary(BallotSessionResult.Left, red: 3, blue: 2);
        BallotSessionSummary with = Summary(BallotSessionResult.Left, red: 3, blue: 2, invalid: 4);

        Assert.AreEqual(VotingBooth.Payout(without, Party.Red, Reward, Penalty), VotingBooth.Payout(with, Party.Red, Reward, Penalty));
    }

    [Test]
    public void WrongBallots_AreTheVotesForTheOtherParty_NotTheInvalidOnes()
    {
        Assert.AreEqual(2, VotingBooth.WrongBallots(Summary(BallotSessionResult.Left, red: 3, blue: 2, invalid: 4), Party.Red));
        Assert.AreEqual(3, VotingBooth.WrongBallots(Summary(BallotSessionResult.Left, red: 3, blue: 2, invalid: 4), Party.Blue));
        Assert.AreEqual(0, VotingBooth.WrongBallots(Summary(BallotSessionResult.Left, red: 0, blue: 0, invalid: 4), Party.Red));
    }

    [Test]
    public void Payout_Caught_IsNothing()
    {
        Assert.AreEqual(0, VotingBooth.Payout(Summary(BallotSessionResult.Caught, red: 4, blue: 1, invalid: 2), Party.Red, Reward, Penalty));
    }

    [Test]
    public void Payout_UsesTheGivenValues()
    {
        Assert.AreEqual(2 * 10 - 1 * 3, VotingBooth.Payout(Summary(BallotSessionResult.Left, red: 2, blue: 1), Party.Red, 10, 3));
    }

    [Test]
    public void PayVotes_BooksThePayout_IntoDebtIfNeedBe()
    {
        var wallet = new Wallet();
        int changes = 0;
        wallet.Changed += () => changes++;

        VotingBooth.PayVotes(wallet, Summary(BallotSessionResult.Left, red: 1, blue: 2, invalid: 2), Party.Red, Reward, Penalty);

        Assert.AreEqual(-3, wallet.Balance);
        Assert.AreEqual(1, changes);
    }

    [Test]
    public void PayVotes_Caught_ChangesNothing()
    {
        var wallet = new Wallet();
        wallet.Add(5);

        VotingBooth.PayVotes(wallet, Summary(BallotSessionResult.Caught, red: 0, blue: 0, invalid: 4), Party.Red, Reward, Penalty);

        Assert.AreEqual(5, wallet.Balance);
    }

    [Test]
    public void PayVotes_WithoutWallet_DoesNothing()
    {
        Assert.DoesNotThrow(() => VotingBooth.PayVotes(null, Summary(BallotSessionResult.Left, red: 1, blue: 1), Party.Red, Reward, Penalty));
    }
}

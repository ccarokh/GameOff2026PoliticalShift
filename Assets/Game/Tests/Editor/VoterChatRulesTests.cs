using NUnit.Framework;
using PoliticalShift.Voters;

/**
 * Voters chatting in the queue (#3556): only while they stand at their place in the queue,
 * for a few seconds now and then.
 */
public class VoterChatRulesTests
{
    [Test]
    public void OnlyStandingInTheQueue()
    {
        Assert.IsTrue(VoterChatRules.CanChat(VoterState.Waiting, false, false));
        Assert.IsFalse(VoterChatRules.CanChat(VoterState.Waiting, true, false), "walking up in the queue");
        Assert.IsFalse(VoterChatRules.CanChat(VoterState.Waiting, false, true), "held in a dart battle");
        foreach (VoterState state in new[] { VoterState.WalkingToBooth, VoterState.Voting, VoterState.Leaving, VoterState.Fleeing, VoterState.Fighting, VoterState.KnockedOut })
        {
            Assert.IsFalse(VoterChatRules.CanChat(state, false, false), state.ToString());
        }
    }

    [Test]
    public void ChatsAreShort_PausesLonger()
    {
        Assert.AreEqual(VoterChatRules.ChatSeconds.x, VoterChatRules.ChatFor(0f), 1e-5f);
        Assert.AreEqual(VoterChatRules.ChatSeconds.y, VoterChatRules.ChatFor(1f), 1e-5f);
        Assert.AreEqual(VoterChatRules.PauseSeconds.y, VoterChatRules.PauseFor(2f), 1e-5f);
        Assert.That(VoterChatRules.PauseSeconds.x, Is.GreaterThan(VoterChatRules.ChatSeconds.x));
        // On average about a third of the time: a queue that chats, not one that never stops.
        float share = (VoterChatRules.ChatSeconds.x + VoterChatRules.ChatSeconds.y)
                      / (VoterChatRules.ChatSeconds.x + VoterChatRules.ChatSeconds.y + VoterChatRules.PauseSeconds.x + VoterChatRules.PauseSeconds.y);
        Assert.That(share, Is.InRange(0.2f, 0.45f));
    }

    [Test]
    public void SomePauses_EndInAGlanceAtTheWatch()
    {
        Assert.IsTrue(VoterChatRules.LooksAtWatch(0f));
        Assert.IsFalse(VoterChatRules.LooksAtWatch(0.99f));
        // Now and then, not instead of every chat.
        Assert.That(VoterChatRules.WatchShare, Is.InRange(0.15f, 0.5f));
    }
}

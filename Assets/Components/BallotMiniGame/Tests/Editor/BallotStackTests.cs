using NUnit.Framework;
using PoliticalShift.BallotMiniGame;

/**
 * The stack of a booth visit (BallotStack): it hands out only so many ballots, the prepared
 * ones count towards it, and with the last one in the box it is empty - that ends the visit.
 */
public class BallotStackTests
{
    [Test]
    public void FiveBallots_HandedOutOneAfterTheOther()
    {
        var stack = new BallotStack(5);

        Assert.AreEqual(5, stack.Left);
        Assert.AreEqual(0, stack.Prepared);
        Assert.IsTrue(stack.HandOut());

        for (int i = 0; i < 5; i++)
        {
            Assert.IsFalse(stack.IsEmpty, "still ballots left");
            stack.Use();
            if (i < 4)
            {
                Assert.IsTrue(stack.HandOut(), "the next one comes from the stack");
            }
        }

        Assert.AreEqual(0, stack.Left);
        Assert.IsTrue(stack.IsEmpty);
        Assert.IsFalse(stack.HandOut(), "nothing left to hand out");
    }

    [Test]
    public void PreparedBallots_ArePartOfTheStack()
    {
        var stack = new BallotStack(5, 3);

        Assert.AreEqual(3, stack.Prepared);
        Assert.AreEqual(3, stack.Out, "the prepared ones are already on the table");
        Assert.AreEqual(5, stack.Left);

        // Two fresh ones on top of the three prepared, then the stack is spoken for.
        Assert.IsTrue(stack.HandOut());
        stack.Use();
        Assert.IsTrue(stack.HandOut());
        stack.Use();
        Assert.IsFalse(stack.HandOut(), "three prepared ones are still out there");
        Assert.AreEqual(3, stack.Left);

        stack.Use();
        stack.Use();
        stack.Use();
        Assert.IsTrue(stack.IsEmpty);
    }

    [Test]
    public void MorePreparedThanTheStack_ComeOnlyAsOftenAsItHolds()
    {
        var stack = new BallotStack(2, 4);

        Assert.AreEqual(2, stack.Prepared);
        Assert.IsFalse(stack.HandOut());
        Assert.AreEqual(2, stack.Left);
    }

    [Test]
    public void WhatLiesOnTheStack_IsWhatIsNeitherInTheHandNorInTheUrn()
    {
        var stack = new BallotStack(5);

        Assert.AreEqual(5, stack.OnStack, "nothing handed out yet");
        stack.HandOut();
        Assert.AreEqual(4, stack.OnStack, "one ballot is in the hand");
        stack.Use();
        Assert.AreEqual(4, stack.OnStack, "it went into the urn - the stack stays as it is");

        for (int i = 0; i < 4; i++)
        {
            Assert.IsTrue(stack.HandOut());
            stack.Use();
        }

        Assert.AreEqual(0, stack.OnStack, "the stack is empty once all of them are out");
        Assert.IsTrue(stack.IsEmpty);
    }

    [Test]
    public void PreparedBallots_AreAlreadyOffTheStack()
    {
        var stack = new BallotStack(5, 2);

        Assert.AreEqual(3, stack.OnStack);
    }

    [Test]
    public void Unlimited_NeverRunsOut()
    {
        var stack = new BallotStack(0, 2);

        Assert.IsFalse(stack.IsLimited);
        for (int i = 0; i < 50; i++)
        {
            Assert.IsTrue(stack.HandOut());
            stack.Use();
        }

        Assert.IsFalse(stack.IsEmpty);
    }
}

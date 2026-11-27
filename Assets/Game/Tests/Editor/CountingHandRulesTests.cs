using NUnit.Framework;
using PoliticalShift.Counting;
using UnityEngine;

/**
 * #3564: while a counting helper counts a box, both hands lie on the table top and work -
 * never below the top, never in front of the near edge, never beyond the arm's reach.
 */
public class CountingHandRulesTests
{
    // Roughly a helper at a standing table: the shoulders as high as the top, the edge close.
    private static readonly Vector3 RightShoulder = new(0.45f, 1.29f, 0f);
    private static readonly Vector3 LeftShoulder = new(-0.45f, 1.29f, 0f);
    private const float Reach = 0.68f;
    private const float Top = 1.32f;
    private const float Edge = 0.3f;

    private static void HandsAt(float time, out Vector3 right, out Vector3 left)
    {
        CountingHandRules.Hands(time, RightShoulder, LeftShoulder, Reach, Top, Edge, out right, out left);
    }

    [Test]
    public void Hands_AlwaysOnTheTop_BehindTheEdge_WithinReach()
    {
        for (float t = 0f; t < CountingHandRules.CycleSeconds * 2f; t += 0.05f)
        {
            HandsAt(t, out Vector3 right, out Vector3 left);
            foreach (Vector3 hand in new[] { right, left })
            {
                Assert.GreaterOrEqual(hand.y, Top, $"t={t}: above the top");
                Assert.GreaterOrEqual(hand.z, Edge + CountingHandRules.EdgeMargin - 1e-4f, $"t={t}: behind the near edge");
            }

            Assert.LessOrEqual(Vector3.Distance(RightShoulder, right), Reach + 1e-3f, $"t={t}: right hand within reach");
            Assert.LessOrEqual(Vector3.Distance(LeftShoulder, left), Reach + 1e-3f, $"t={t}: left hand within reach");
            Assert.Greater(right.x, left.x, $"t={t}: the hands don't cross");
        }
    }

    [Test]
    public void Hands_Move_OverTheRound()
    {
        HandsAt(0f, out Vector3 right0, out Vector3 left0);
        float rightPath = 0f, leftPath = 0f;
        Vector3 lastRight = right0, lastLeft = left0;
        for (float t = 0.05f; t <= CountingHandRules.CycleSeconds; t += 0.05f)
        {
            HandsAt(t, out Vector3 right, out Vector3 left);
            rightPath += Vector3.Distance(lastRight, right);
            leftPath += Vector3.Distance(lastLeft, left);
            lastRight = right;
            lastLeft = left;
        }

        Assert.Greater(rightPath, 0.3f, "the right hand goes to the box and to the pile");
        Assert.Greater(leftPath, 0.1f, "the left hand sorts");
    }

    [Test]
    public void Hands_RightHand_GoesFromTheBoxToThePileOnTheRight()
    {
        float atBox = 0.1f * CountingHandRules.CycleSeconds, onPile = 0.6f * CountingHandRules.CycleSeconds;
        HandsAt(atBox, out Vector3 box, out _);
        HandsAt(onPile, out Vector3 pile, out _);
        Assert.Greater(pile.x, box.x, "the pile is out to the right");
        Assert.Greater(box.z, pile.z, "the box is farther ahead");
    }

    [Test]
    public void ToPile_AtTheBox_ThenOnThePile_ThenBack()
    {
        Assert.AreEqual(0f, CountingHandRules.ToPile(0.05f));
        Assert.AreEqual(1f, CountingHandRules.ToPile(0.6f));
        Assert.AreEqual(0f, CountingHandRules.ToPile(1f), 1e-5f);
        Assert.AreEqual(CountingHandRules.ToPile(0.3f), CountingHandRules.ToPile(1.3f), 1e-5f, "a loop");
    }

    [Test]
    public void MaxAhead_IsTheReachOfTheArm()
    {
        float z = CountingHandRules.MaxAhead(RightShoulder, Reach, 0.3f, 1.35f);
        var hand = new Vector3(0.3f, 1.35f, z);
        Assert.AreEqual(Reach * CountingHandRules.ReachShare, Vector3.Distance(RightShoulder, hand), 1e-4f);
    }

    [Test]
    public void MaxAhead_OutOfReachSideways_InFrontOfTheShoulder()
    {
        Assert.AreEqual(RightShoulder.z, CountingHandRules.MaxAhead(RightShoulder, Reach, 2f, 1.3f), 1e-5f);
    }

    [Test]
    public void Square_TurnedShoulders_StandSquare()
    {
        // Mid PickUp_Table: the right shoulder pulled back, the left one pushed forward.
        CountingHandRules.Square(new Vector3(0.44f, 1.26f, -0.13f), new Vector3(-0.45f, 1.29f, 0.11f), out Vector3 right, out Vector3 left);
        Assert.AreEqual(0.445f, right.x, 1e-5f);
        Assert.AreEqual(-0.445f, left.x, 1e-5f);
        Assert.AreEqual(right.y, left.y, "level");
        Assert.AreEqual(right.z, left.z, "square to the table");
        Assert.AreEqual(-0.01f, right.z, 1e-5f);
    }

    [Test]
    public void StepIn_UpToTheEdge_NotIntoIt()
    {
        Assert.AreEqual(0.2f - CountingHandRules.BellyGap, CountingHandRules.StepIn(0.3f, 0.5f), 1e-5f);
        Assert.AreEqual(0f, CountingHandRules.StepIn(0.3f, 0.31f), "close enough already");
        Assert.AreEqual(0f, CountingHandRules.StepIn(0.3f, 0.2f), "never backwards into the table");
    }
}

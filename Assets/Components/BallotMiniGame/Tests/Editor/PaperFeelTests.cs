using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using UnityEngine;

/**
 * The ballot behaves like a sheet of paper, not a cloth (PaperSimulation): held, it follows
 * the hand exactly and bends only along its height; folded, the moving half turns over the
 * crease and lies exactly on the other one, never in the table.
 */
public class PaperFeelTests
{
    private static PaperSimulation NewSheet(PaperSettings settings, Vector3 origin)
    {
        var sim = new PaperSimulation(settings, (x, z) => 0f);
        sim.SnapTo(origin);
        return sim;
    }

    [Test]
    public void Held_WithoutSag_IsTheRigidSheet()
    {
        var settings = new PaperSettings();
        PaperSimulation sim = NewSheet(settings, Vector3.zero);
        Vector3 grip = sim.GripPoint(new Vector3(0.1f, 0f, 0.2f), out Vector3 gripWorld);

        sim.SetHeldPose(gripWorld + Vector3.up * 0.14f, Quaternion.identity, grip, 0f);

        for (int i = 0; i < sim.Count; i++)
        {
            Assert.AreEqual(gripWorld.y + 0.14f, sim.Positions[i].y, 1e-5f, "flat and lifted, no droop");
        }
    }

    [Test]
    public void Held_BendsOnlyAlongTheHeight_LikePaper()
    {
        var settings = new PaperSettings();
        PaperSimulation sim = NewSheet(settings, Vector3.zero);
        Vector3 grip = sim.GripPoint(new Vector3(0f, 0f, 0.2f), out Vector3 gripWorld);
        const float sag = 0.04f;

        sim.SetHeldPose(gripWorld, Quaternion.identity, grip, sag);

        float lowest = float.MaxValue;
        for (int j = 0; j < sim.Rows; j++)
        {
            float rowY = sim.Positions[j * sim.Cols].y;
            for (int i = 1; i < sim.Cols; i++)
            {
                // Every row across the width stays straight: no bowl, no cloth.
                Assert.AreEqual(rowY, sim.Positions[i + j * sim.Cols].y, 1e-5f);
            }

            lowest = Mathf.Min(lowest, rowY);
        }

        Assert.AreEqual(gripWorld.y - sag, lowest, 1e-4f, "the far end droops by the sag");
    }

    [Test]
    public void Held_GripPointStaysInTheHand()
    {
        var settings = new PaperSettings();
        PaperSimulation sim = NewSheet(settings, Vector3.zero);
        Vector3 grip = sim.GripPoint(new Vector3(-0.15f, 0f, -0.25f), out Vector3 gripWorld);
        var hand = new Vector3(0.3f, 0.2f, 0.1f);

        sim.SetHeldPose(hand, Quaternion.Euler(8f, 0f, -5f), grip, 0.03f);

        float nearest = float.MaxValue;
        for (int i = 0; i < sim.Count; i++)
        {
            nearest = Mathf.Min(nearest, (sim.Positions[i] - hand).magnitude);
        }

        Assert.Less(nearest, 1e-4f);
    }

    [Test]
    public void Fold_EndsExactlyOnTheOtherHalf_AndNeverGoesIntoTheTable()
    {
        var settings = new PaperSettings();
        PaperSimulation sim = NewSheet(settings, new Vector3(0f, settings.restOffset, 0f));
        sim.BeginFold(true, 0f, 0.14f, new Vector3(0f, settings.restOffset, 0f));

        for (float theta = 0f; theta <= Mathf.PI + 1e-4f; theta += Mathf.PI / 24f)
        {
            sim.SetFoldAngle(theta);
            for (int i = 0; i < sim.Count; i++)
            {
                Assert.GreaterOrEqual(sim.Positions[i].y, settings.restOffset - 1e-5f, "nothing goes into the table");
            }
        }

        sim.SetFoldAngle(Mathf.PI);
        for (int j = sim.CreaseRow + 1; j < sim.Rows; j++)
        {
            int mirror = 2 * sim.CreaseRow - j;
            for (int i = 0; i < sim.Cols; i++)
            {
                Vector3 top = sim.Positions[i + j * sim.Cols];
                Vector3 below = sim.Positions[i + mirror * sim.Cols];
                Assert.AreEqual(below.x, top.x, 1e-5f);
                Assert.AreEqual(below.z, top.z, 1e-5f, "the top half lies exactly over the bottom half");
                Assert.GreaterOrEqual(top.y, below.y - 1e-5f);
            }
        }
    }

    [Test]
    public void Spring_FlexesOnceThenRests()
    {
        // Sag spring of a held ballot: picked up, the ends drop, overshoot a little and settle.
        float value = 0f, velocity = 0f;
        float peak = 0f;
        for (int frame = 0; frame < 60; frame++)
        {
            PaperSpring.Step(ref value, ref velocity, 1f, 3.5f, 0.4f, 1f / 60f);
            peak = Mathf.Max(peak, value);
        }

        Assert.Greater(peak, 1.05f, "it flexes past the rest pose - paper, not a plank");
        Assert.Less(peak, 1.35f, "but only a little - no cloth");
        Assert.AreEqual(1f, value, 0.03f, "after a second it rests");
    }

    [Test]
    public void Spring_StaysCalm_OnALongFrame()
    {
        float value = 0f, velocity = 0f;
        PaperSpring.Step(ref value, ref velocity, 1f, 3.5f, 0.4f, 0.5f);

        Assert.That(value, Is.InRange(0f, 1.5f));
    }
}

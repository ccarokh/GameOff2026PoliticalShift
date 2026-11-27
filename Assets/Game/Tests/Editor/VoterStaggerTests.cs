using NUnit.Framework;
using PoliticalShift.Voters;

/// <summary>
/// Every hit that doesn't knock a voter out makes it stagger (#3496): it stumbles
/// StumbleDistance in the direction of the hit within StaggerSeconds, fast at first and
/// slower until it stands - always on the NavMesh (NavMeshAgent.Move, checked in play mode).
/// </summary>
public class VoterStaggerTests
{
    [Test]
    public void StumblesTheWholeDistance_WithinTheStagger()
    {
        float moved = 0f;
        const float dt = 1f / 120f;
        for (float left = VoterNpc.StaggerSeconds; left > 0f; left -= dt)
            moved += VoterNpc.StumbleStep(left, dt);
        Assert.AreEqual(VoterNpc.StumbleDistance, moved, 0.01f);
    }

    [Test]
    public void FastAtFirst_ThenSlower_ThenStill()
    {
        float start = VoterNpc.StumbleStep(VoterNpc.StaggerSeconds, 0.02f);
        float middle = VoterNpc.StumbleStep(VoterNpc.StaggerSeconds * 0.5f, 0.02f);
        Assert.Greater(start, middle);
        Assert.Greater(middle, 0f);
        Assert.AreEqual(0f, VoterNpc.StumbleStep(0f, 0.02f));
        Assert.AreEqual(0f, VoterNpc.StumbleStep(-1f, 0.02f));
    }

    [Test]
    public void StaggerLasts_HalfASecondToASecond()
    {
        Assert.That(VoterNpc.StaggerSeconds, Is.InRange(0.5f, 1f));
    }
}

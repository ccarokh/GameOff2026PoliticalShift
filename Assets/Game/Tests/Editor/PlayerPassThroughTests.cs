using NUnit.Framework;
using PoliticalShift.Counting;
using UnityEngine;
using UnityEngine.AI;

/**
 * #3703: while the player counts at the table, the figure has no collision - helpers and the
 * supervisor walk through it. PlayerPassThrough takes it off and puts back what was there.
 */
public class PlayerPassThroughTests
{
    private GameObject m_Player;
    private GameObject m_Walker;
    private GameObject m_Bystander;
    private CharacterController m_Controller;
    private NavMeshObstacle m_Obstacle;
    private CapsuleCollider m_Body;
    private BoxCollider m_Trigger;
    private CapsuleCollider m_Other;

    [SetUp]
    public void SetUp()
    {
        m_Player = new GameObject("Player (#3703)");
        m_Controller = m_Player.AddComponent<CharacterController>();
        m_Obstacle = m_Player.AddComponent<NavMeshObstacle>();

        m_Walker = new GameObject("Helper (#3703)");
        var model = new GameObject("Model");
        model.transform.SetParent(m_Walker.transform, false);
        m_Body = model.AddComponent<CapsuleCollider>();
        m_Trigger = m_Walker.AddComponent<BoxCollider>();
        m_Trigger.isTrigger = true;

        m_Bystander = new GameObject("Wall (#3703)");
        m_Other = m_Bystander.AddComponent<CapsuleCollider>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Player);
        Object.DestroyImmediate(m_Walker);
        Object.DestroyImmediate(m_Bystander);
    }

    [Test]
    public void Begin_TakesTheCollisionOff()
    {
        var pass = new PlayerPassThrough();
        pass.Begin(m_Controller, new Component[] { m_Walker.transform, null });

        Assert.IsTrue(pass.IsActive);
        Assert.IsFalse(m_Controller.detectCollisions);
        Assert.IsFalse(m_Obstacle.enabled);
        Assert.IsTrue(Physics.GetIgnoreCollision(m_Controller, m_Body), "walks through the helper's body");
        Assert.IsFalse(Physics.GetIgnoreCollision(m_Controller, m_Trigger), "triggers stay out of it");
        Assert.IsFalse(Physics.GetIgnoreCollision(m_Controller, m_Other), "walls and everything else stay solid");
    }

    [Test]
    public void End_GivesItBack()
    {
        var pass = new PlayerPassThrough();
        pass.Begin(m_Controller, new Component[] { m_Walker.transform });
        pass.End();

        Assert.IsFalse(pass.IsActive);
        Assert.IsTrue(m_Controller.detectCollisions);
        Assert.IsTrue(m_Obstacle.enabled);
        Assert.IsFalse(Physics.GetIgnoreCollision(m_Controller, m_Body));
    }

    [Test]
    public void End_KeepsWhatWasOffBefore()
    {
        m_Controller.detectCollisions = false;
        m_Obstacle.enabled = false;
        Physics.IgnoreCollision(m_Controller, m_Body, true);

        var pass = new PlayerPassThrough();
        pass.Begin(m_Controller, new Component[] { m_Walker.transform });
        pass.End();

        Assert.IsFalse(m_Controller.detectCollisions);
        Assert.IsFalse(m_Obstacle.enabled);
        Assert.IsTrue(Physics.GetIgnoreCollision(m_Controller, m_Body), "an ignore set by someone else stays");
    }

    [Test]
    public void BeginTwice_EndsTheFirst()
    {
        var pass = new PlayerPassThrough();
        pass.Begin(m_Controller, new Component[] { m_Walker.transform });
        pass.Begin(m_Controller, new Component[] { m_Walker.transform });
        pass.End();

        Assert.IsTrue(m_Controller.detectCollisions);
        Assert.IsTrue(m_Obstacle.enabled);
        Assert.IsFalse(Physics.GetIgnoreCollision(m_Controller, m_Body));
    }

    [Test]
    public void End_WithoutBegin_AndAfterTheWalkerIsGone_DoNothingWrong()
    {
        var pass = new PlayerPassThrough();
        pass.End();
        Assert.IsTrue(m_Controller.detectCollisions);

        pass.Begin(m_Controller, new Component[] { m_Walker.transform });
        Object.DestroyImmediate(m_Walker);
        Assert.DoesNotThrow(pass.End);
        Assert.IsTrue(m_Controller.detectCollisions);
        Assert.IsTrue(m_Obstacle.enabled);
    }

    [Test]
    public void Begin_WithoutPlayer_StaysInactive()
    {
        var pass = new PlayerPassThrough();
        pass.Begin(null, new Component[] { m_Walker.transform });
        Assert.IsFalse(pass.IsActive);
    }
}

using System.Linq;
using NUnit.Framework;
using PoliticalShift.ShiftScreens;
using UnityEngine;

/**
 * The capsule people of the shift screens get arms and legs (#3607): the queue in the
 * corridor stands on short legs with feet, in profile towards the door, and swings legs and
 * arms while it steps up, the
 * three on the bench let short shins hang over its edge, and the supervisor in his door
 * pane shows his upper arms.
 */
public class ShiftRoomFiguresTests
{
    private GameObject m_Stage;

    [TearDown]
    public void TearDown()
    {
        if (m_Stage != null)
        {
            Object.DestroyImmediate(m_Stage);
        }
    }

    private ShiftRoom Build(ShiftMoment moment)
    {
        m_Stage = new GameObject("ShiftRoomFiguresTests Stage", typeof(RectTransform));
        return ShiftRoom.Build(ShiftFacts.Capture(null, moment, null), m_Stage.GetComponent<RectTransform>());
    }

    private Transform[] Named(string name) => m_Stage.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToArray();

    private Transform[] QueueLegs() => m_Stage.transform.Find("Queue").GetComponentsInChildren<Transform>(true).Where(t => t.name == "Leg L").ToArray();

    [Test]
    public void Corridor_EveryoneHasArmsAndLegs()
    {
        Build(ShiftMoment.DayStart);

        Assert.AreEqual(8, Named("Arm L").Length, "three on the bench, five in the queue");
        Assert.AreEqual(8, Named("Arm R").Length);
        Assert.AreEqual(16, Named("Hand").Length, "a round hand on every arm");
        Transform queue = m_Stage.transform.Find("Queue");
        Assert.AreEqual(5, queue.GetComponentsInChildren<Transform>(true).Count(x => x.name == "Leg L"), "the queue stands on its legs (the bench has a \"Leg L\" of its own)");
        Assert.AreEqual(5, queue.GetComponentsInChildren<Transform>(true).Count(x => x.name == "Leg R"));
        Assert.AreEqual(3, Named("Shin L").Length, "the bench lets its shins hang");
        Assert.AreEqual(3, Named("Shin R").Length);
        Assert.AreEqual(16, Named("Foot").Length, "a foot on every leg and shin");
    }

    [Test]
    public void CountingRoom_TheSupervisorHasArms()
    {
        Build(ShiftMoment.Halftime);

        Transform guard = m_Stage.GetComponentsInChildren<Transform>(true).First(t => t.name == "Guard");
        Assert.IsNotNull(guard.Find("Arm L"));
        Assert.IsNotNull(guard.Find("Arm R"));
        Assert.Less(guard.Find("Arm L").GetSiblingIndex(), guard.Find("Head").GetSiblingIndex(), "behind his body");
        Assert.Less(guard.Find("Arm R").GetSiblingIndex(), guard.Find("Head").GetSiblingIndex(), "behind his body");
    }

    [Test]
    public void Queue_FeetOnTheFloor()
    {
        Build(ShiftMoment.DayStart);
        RectTransform stage = m_Stage.GetComponent<RectTransform>();
        RectTransform skirting = (RectTransform)Named("Skirting")[0];
        var corners = new Vector3[4];

        skirting.GetWorldCorners(corners);
        float floor = stage.InverseTransformPoint(corners[0]).y; // the skirting's lower edge: the floor

        foreach (Transform leg in QueueLegs())
        {
            ((RectTransform)leg.Find("Foot")).GetWorldCorners(corners);
            float feet = stage.InverseTransformPoint(corners[0]).y;
            Assert.AreEqual(floor, feet, 0.5f, "the feet stand where the wall meets the floor");
        }
    }

    [Test]
    public void Queue_SwingsItsLegs_OnlyWhileItSteps()
    {
        Assert.AreEqual(0f, ShiftRoom.Walking(5f), "waiting in its place");
        Assert.AreEqual(0f, ShiftRoom.Walking(28f), "waiting in the next place");
        Assert.Greater(ShiftRoom.Walking(17f), 0.9f, "in the middle of a step up");
        Assert.Greater(ShiftRoom.Walking(76f), 0.5f, "through the door");

        ShiftRoom room = Build(ShiftMoment.DayStart);
        Transform first = QueueLegs()[0]; // the capsule with no delay: waiting until 14 % of 15 s

        room.Tick(1f);
        Assert.AreEqual(0f, Mathf.DeltaAngle(0f, first.localEulerAngles.z), 0.01f, "standing still");

        room.Tick(2.55f); // 17 %: stepping up
        Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(0f, first.localEulerAngles.z)), 1f, "the leg swings");
        Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(0f, first.localEulerAngles.z)), ShiftRoom.LegSwing + 0.01f);
    }

    /// <summary>
    /// The three on the bench sit in it, not on it (#3607): resting on the seat, the round bottom
    /// of the body tapered to a point at the edge, and the shins below started on their own with
    /// a strip of bench between them and the body.
    /// </summary>
    [Test]
    public void Bench_LegsComeOutOfTheBodies()
    {
        Build(ShiftMoment.DayStart);
        RectTransform stage = m_Stage.GetComponent<RectTransform>();
        var corners = new Vector3[4];

        Vector3 Corner(Transform t, int i)
        {
            ((RectTransform)t).GetWorldCorners(corners);
            return stage.InverseTransformPoint(corners[i]);
        }

        float seat = Corner(Named("Bench")[0], 1).y;
        Transform[] sitters = m_Stage.transform.Cast<Transform>().Where(t => t.name == "Capsule").ToArray();
        Assert.AreEqual(3, sitters.Length, "three on the bench (the queue has its own group)");

        foreach (Transform shin in Named("Shin L").Concat(Named("Shin R")))
        {
            float x = (Corner(shin, 0).x + Corner(shin, 2).x) * 0.5f;
            Transform body = sitters.OrderBy(s => Mathf.Abs((Corner(s, 0).x + Corner(s, 2).x) * 0.5f - x)).First();
            float bottom = Corner(body, 0).y;
            float top = Corner(shin, 1).y;

            Assert.Less(bottom, seat, "the body sinks behind the seat's front edge");
            Assert.Greater(top, seat, "the shin starts above the seat, in the trousers");
            Assert.Greater(top, bottom, "and inside the body");
            Assert.That(x, Is.InRange(Corner(body, 0).x, Corner(body, 2).x), "under its own body");
        }
    }

    /// <summary>
    /// The shins on the bench are short, as the voters' legs (#3607): down to the floor they were
    /// nearly three times a standing one's legs. The feet dangle above the floor, clear of it.
    /// </summary>
    [Test]
    public void Bench_ShinsAreShort_FeetDangle()
    {
        Build(ShiftMoment.DayStart);
        RectTransform stage = m_Stage.GetComponent<RectTransform>();
        var corners = new Vector3[4];

        Vector3 Corner(Transform t, int i)
        {
            ((RectTransform)t).GetWorldCorners(corners);
            return stage.InverseTransformPoint(corners[i]);
        }

        float floor = Corner(Named("Skirting")[0], 0).y;
        float seat = Corner(Named("Bench")[0], 1).y;
        float standing = Corner(QueueLegs()[0], 1).y - Corner(QueueLegs()[0], 0).y;

        foreach (Transform shin in Named("Shin L").Concat(Named("Shin R")))
        {
            float length = Corner(shin, 1).y - Corner(shin, 0).y;
            float feet = Corner(shin.Find("Foot"), 0).y;
            Assert.Less(length, standing * 2.2f, "not much longer than a standing one's legs");
            Assert.Greater(length, standing, "a little longer: knee to foot, over the seat's edge");
            Assert.Greater(feet, floor + 10f, "the feet dangle above the floor");
            Assert.Less(feet, seat - 10f, "below the seat, though");
        }
    }

    [Test]
    public void Queue_StandsLowerThanTheCapsulesDid_TheBenchStays()
    {
        Assert.Greater(ShiftRoom.StandingY(66f), 252f, "the capsules floated in front of the wall before (#3607)");
        Assert.Less(ShiftRoom.StandingY(66f), 300f, "but the heads stay in the corridor");
    }

    /// <summary>
    /// The queue walks to the door on the right, so it is seen from the side (#3607): with two
    /// arms and two feet side by side it looked as if it faced the wall.
    /// </summary>
    [Test]
    public void Queue_StandsInProfile_FacingTheDoor()
    {
        Build(ShiftMoment.DayStart);
        Transform queue = m_Stage.transform.Find("Queue");
        Transform[] people = queue.Cast<Transform>().Where(t => t.name == "Capsule").ToArray();
        Assert.AreEqual(5, people.Length);

        foreach (Transform person in people)
        {
            var wrap = (RectTransform)person;
            float w = wrap.sizeDelta.x;
            Transform body = person.Find("Body");
            float X(Transform t) => ((RectTransform)t).anchoredPosition.x;

            Assert.IsNull(body.Find("Eye L"), "no pair of eyes looking at the viewer");
            Assert.Greater(X(body.Find("Eye")) + 0.01f, w * 0.5f, "the eye on the door side");
            Assert.Greater(X(person.Find("Nose")), w * 0.75f, "the nose points to the door");

            Transform near = person.Find("Arm R");
            Transform far = person.Find("Arm L");
            Assert.Greater(near.GetSiblingIndex(), body.GetSiblingIndex(), "the near arm in front of the body");
            Assert.Less(far.GetSiblingIndex(), body.GetSiblingIndex(), "the far arm behind it");
            Assert.AreEqual(w * 0.5f, X(near), w * 0.05f, "the near arm at the middle of the side, not at the edge");

            foreach (string name in new[] { "Leg L", "Leg R" })
            {
                Transform leg = person.Find(name);
                Assert.That(X(leg), Is.InRange(w * 0.35f, w * 0.65f), $"{name}: one behind the other, under the body");
                var foot = (RectTransform)leg.Find("Foot");
                float legMiddle = ((RectTransform)leg).sizeDelta.x * 0.5f;
                Assert.Greater(foot.anchoredPosition.x + foot.sizeDelta.x * 0.5f, legMiddle, $"{name}: the foot points to the door");
            }
        }
    }
}

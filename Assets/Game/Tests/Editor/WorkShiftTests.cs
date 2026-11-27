using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PoliticalShift.Voters;
using UnityEditor;
using UnityEngine;

/**
 * The shifts of the figures working outside (#3566): every few game hours another person, the
 * handover and the lunch break with nobody there, nobody in the evening; changes only out of
 * the player's sight; the poster further each shift. The campaigners, the TV team and the
 * paster have their shifts in Exterior.prefab, the one waiting for the bus doesn't. The one on
 * the courtyard bench (#3611) has one long shift: it sits there all day and goes home when the
 * polling station closes.
 */
public class WorkShiftTests
{
    private const string ExteriorPath = "Assets/Game/Prefabs/World/Exterior.prefab";
    private static readonly Vector2 Lunch = new(12f, 12.75f);

    [Test]
    public void ShiftIndex_EveryFewHours_ShiftedPerRole()
    {
        Assert.AreEqual(0, WorkShiftRules.ShiftIndex(0f, 2.5f, 0f));
        Assert.AreEqual(0, WorkShiftRules.ShiftIndex(2.4f, 2.5f, 0f));
        Assert.AreEqual(1, WorkShiftRules.ShiftIndex(2.5f, 2.5f, 0f));
        Assert.AreEqual(4, WorkShiftRules.ShiftIndex(11f, 2.5f, 0f));
        Assert.AreEqual(1, WorkShiftRules.ShiftIndex(1.3f, 2.5f, 1.25f), "an offset changes earlier");
        Assert.AreEqual(0, WorkShiftRules.ShiftIndex(-1f, 2.5f, 0f), "before opening: the first");
    }

    [Test]
    public void OnDuty_ButNotAtTheHandover_OverLunch_OrInTheEvening()
    {
        Assert.IsTrue(WorkShiftRules.OnDuty(0f, 8f, 2.5f, 0.3f, 0f, Lunch, false), "at opening");
        Assert.IsTrue(WorkShiftRules.OnDuty(-0.5f, 7.5f, 2.5f, 0.3f, 0f, Lunch, false), "before opening");
        Assert.IsTrue(WorkShiftRules.OnDuty(2.1f, 10.1f, 2.5f, 0.3f, 0f, Lunch, false));
        Assert.IsFalse(WorkShiftRules.OnDuty(2.3f, 10.3f, 2.5f, 0.3f, 0f, Lunch, false), "the handover");
        Assert.IsTrue(WorkShiftRules.OnDuty(2.6f, 10.6f, 2.5f, 0.3f, 0f, Lunch, false), "the next one");
        Assert.IsFalse(WorkShiftRules.OnDuty(4.2f, 12.2f, 2.5f, 0.3f, 0f, Lunch, false), "lunch");
        Assert.IsFalse(WorkShiftRules.OnDuty(1f, 14f, 2.5f, 0.3f, 0f, Lunch, true), "evening");
        Assert.IsTrue(WorkShiftRules.OnDuty(4.2f, 12.2f, 2.5f, 0.3f, 0f, Vector2.zero, false), "no lunch break");
    }

    [Test]
    public void SeedFor_TheFirstIsAsPlaced_TheOthersDiffer()
    {
        Assert.AreEqual(1207, WorkShiftRules.SeedFor(1207, 0));
        var seeds = new HashSet<int> { 1207 };
        for (int shift = 1; shift < 12; shift++)
            Assert.IsTrue(seeds.Add(WorkShiftRules.SeedFor(1207, shift)), $"shift {shift}");
        Assert.AreEqual(WorkShiftRules.SeedFor(1207, 3), WorkShiftRules.SeedFor(1207, 3));
    }

    [Test]
    public void OutOfSight_OnlyWhereThePlayerCantSee()
    {
        Assert.IsFalse(WorkShiftRules.OutOfSight(true, true, false, 20f), "in view, nothing in between");
        Assert.IsTrue(WorkShiftRules.OutOfSight(true, false, false, 20f), "behind the player");
        Assert.IsTrue(WorkShiftRules.OutOfSight(true, true, true, 20f), "behind a wall");
        Assert.IsTrue(WorkShiftRules.OutOfSight(true, true, false, WorkShiftRules.FarDistance + 1f), "too far");
        Assert.IsTrue(WorkShiftRules.OutOfSight(false, true, false, 1f), "no player");
    }

    [Test]
    public void APlainDay_ChangesPeople_HasALunchBreak_AndEndsEmpty()
    {
        // 8 to 20, the defaults of WorkShift: ticks of 6 game minutes.
        var people = new HashSet<int>();
        bool lunchEmpty = false, eveningEmpty = true;
        for (float h = 0f; h < 14f; h += 0.1f)
        {
            float tod = 8f + h;
            bool evening = tod >= 20f;
            bool duty = WorkShiftRules.OnDuty(h, tod, 2.5f, 0.3f, 0f, Lunch, evening);
            if (duty)
                people.Add(WorkShiftRules.ShiftIndex(h, 2.5f, 0f));
            if (tod >= 12.1f && tod < 12.7f && !duty)
                lunchEmpty = true;
            if (evening && duty)
                eveningEmpty = false;
        }

        Assert.GreaterOrEqual(people.Count, 4, "several people over the day");
        Assert.IsTrue(lunchEmpty);
        Assert.IsTrue(eveningEmpty);
    }

    [Test]
    public void PosterStrips_FurtherEachShift_AllAtTheEnd()
    {
        Assert.AreEqual(0, WorkShiftRules.PosterStrips(0, 6, 2));
        Assert.AreEqual(2, WorkShiftRules.PosterStrips(1, 6, 2));
        Assert.AreEqual(4, WorkShiftRules.PosterStrips(2, 6, 2));
        Assert.AreEqual(6, WorkShiftRules.PosterStrips(3, 6, 2));
        Assert.AreEqual(6, WorkShiftRules.PosterStrips(9, 6, 2));
    }

    [Test]
    public void CutPoster_ShowsTheStripsFromTheLeft_WithoutSqueezingThePicture()
    {
        // The billboard's poster: a quad at x 55.83, z 8.4..20.6, u 0.7554 at z 8.4 and 0.2563 at z 20.6.
        var poster = new Mesh
        {
            vertices = new[]
            {
                new Vector3(55.83f, 2.45f, 20.6f), new Vector3(55.83f, 6.85f, 20.6f), new Vector3(55.83f, 6.85f, 8.4f),
                new Vector3(55.83f, 2.45f, 20.6f), new Vector3(55.83f, 6.85f, 8.4f), new Vector3(55.83f, 2.45f, 8.4f),
            },
            uv = new[]
            {
                new Vector2(0.2563f, 0.1313f), new Vector2(0.2563f, 0.3179f), new Vector2(0.7554f, 0.3179f),
                new Vector2(0.2563f, 0.1313f), new Vector2(0.7554f, 0.3179f), new Vector2(0.7554f, 0.1313f),
            },
            triangles = new[] { 0, 1, 2, 3, 4, 5 },
        };
        poster.RecalculateNormals();
        var cut = new Mesh();
        try
        {
            PosterPaster.CutPoster(poster, cut, 0.5f);
            Assert.That(cut.bounds.max.z, Is.EqualTo(20.6f).Within(1e-3f), "starts where the picture starts (u small)");
            Assert.That(cut.bounds.min.z, Is.EqualTo(14.5f).Within(1e-3f), "half of it");
            Assert.That(cut.uv.Max(u => u.x), Is.EqualTo((0.2563f + 0.7554f) * 0.5f).Within(1e-4f), "the picture is cut, not squeezed");

            PosterPaster.CutPoster(poster, cut, 1f);
            CollectionAssert.AreEqual(poster.vertices, cut.vertices);
            CollectionAssert.AreEqual(poster.uv, cut.uv);
        }
        finally
        {
            Object.DestroyImmediate(poster);
            Object.DestroyImmediate(cut);
        }
    }

    [Test]
    public void Exterior_TheWorkersHaveShifts_TheWaitingFiguresDont()
    {
        var exterior = AssetDatabase.LoadAssetAtPath<GameObject>(ExteriorPath);
        string[] walkers = { "Figures/Campaigner_TheDon", "Figures/Campaigner_TiredJoey", "Figures/Reporter", "Figures/CameraOperator", "Figures/BenchSitter" };
        foreach (string path in walkers)
        {
            Transform figure = exterior.transform.Find(path);
            Assert.IsNotNull(figure, path);
            var shift = figure.GetComponent<WorkShift>();
            Assert.IsNotNull(shift, path);
            Assert.IsTrue(shift.Walks, path);
            float ends = Mathf.Min(Vector3.Distance(figure.position, shift.SidewalkA), Vector3.Distance(figure.position, shift.SidewalkB));
            Assert.Greater(ends, 25f, $"{path}: the sidewalk leads far away");
        }

        var paster = exterior.transform.Find("East/Paster");
        Assert.IsNotNull(paster.GetComponent<WorkShift>());
        Assert.IsFalse(paster.GetComponent<WorkShift>().Walks, "no climbing: swapped out of sight");
        var so = new SerializedObject(paster.GetComponent<PosterPaster>());
        Assert.IsNotNull(so.FindProperty("m_Poster").objectReferenceValue, "the poster gets further");
        var mesh = so.FindProperty("m_PosterMesh").objectReferenceValue as Mesh;
        Assert.IsNotNull(mesh, "its own mesh - static batching swaps the one of the MeshFilter");
        Assert.IsTrue(mesh.isReadable, "it is cut at runtime");

        Assert.IsNull(exterior.transform.Find("Figures/BusStopWaiting").GetComponent<WorkShift>(), "waiting for the bus");

        // The reporter and the camera operator are one team: they change together.
        var reporter = new SerializedObject(exterior.transform.Find("Figures/Reporter").GetComponent<WorkShift>());
        var camera = new SerializedObject(exterior.transform.Find("Figures/CameraOperator").GetComponent<WorkShift>());
        Assert.AreEqual(reporter.FindProperty("m_OffsetHours").floatValue, camera.FindProperty("m_OffsetHours").floatValue);
    }

    // #3611: the one on the courtyard bench sits there all day - one person, no break - and not at night.
    [Test]
    public void BenchSitter_OnePersonAllDay_GoesHomeAtClosing()
    {
        var exterior = AssetDatabase.LoadAssetAtPath<GameObject>(ExteriorPath);
        var shift = new SerializedObject(exterior.transform.Find("Figures/BenchSitter").GetComponent<WorkShift>());
        float hours = shift.FindProperty("m_ShiftHours").floatValue;
        float gap = shift.FindProperty("m_GapHours").floatValue;
        float offset = shift.FindProperty("m_OffsetHours").floatValue;
        Vector2 lunch = shift.FindProperty("m_LunchBreak").vector2Value;

        for (float sinceOpen = -2f; sinceOpen <= 18f; sinceOpen += 0.25f)
        {
            float timeOfDay = 8f + sinceOpen;
            Assert.AreEqual(0, WorkShiftRules.ShiftIndex(sinceOpen, hours, offset), $"the same person at {timeOfDay}h");
            Assert.IsTrue(WorkShiftRules.OnDuty(sinceOpen, timeOfDay, hours, gap, offset, lunch, false), $"sits there at {timeOfDay}h");
            Assert.IsFalse(WorkShiftRules.OnDuty(sinceOpen, timeOfDay, hours, gap, offset, lunch, true), "home in the evening");
        }
    }

    // #3578: nobody walks up to the gate just before closing, and one still on the way in turns round.
    [Test]
    public void HoursLeftOnDuty_TheFirstOfHandoverLunchAndClosing()
    {
        var lunch = new Vector2(12f, 12.75f);
        // 3 h after opening at 9:00 = 10:00, 2.5 h shifts, 0.3 h handover: 0.5 h into the second shift.
        Assert.AreEqual(1.7f, WorkShiftRules.HoursLeftOnDuty(3f, 10f, 2.5f, 0.3f, 0f, lunch, 10f), 1e-4f, "until the handover");
        Assert.AreEqual(0.5f, WorkShiftRules.HoursLeftOnDuty(2.6f, 11.5f, 2.5f, 0.3f, 0f, lunch, 10f), 1e-4f, "until lunch");
        Assert.AreEqual(0.25f, WorkShiftRules.HoursLeftOnDuty(10.6f, 19.75f, 2.5f, 0.3f, 0f, lunch, 0.25f), 1e-4f, "until closing");
        Assert.AreEqual(0f, WorkShiftRules.HoursLeftOnDuty(11f, 20.5f, 2.5f, 0.3f, 0f, lunch, -0.5f), "closed");
    }

    [Test]
    public void WorthComing_TheWayInAndSomeWorkHaveToFit()
    {
        Assert.IsTrue(WorkShiftRules.WorthComing(2f, 0.9f, 0.75f));
        Assert.IsFalse(WorkShiftRules.WorthComing(1.5f, 0.9f, 0.75f), "would only stand there for a moment");
        Assert.IsFalse(WorkShiftRules.WorthComing(0.05f, 0f, 0.75f), "the paster on the ladder too");
    }

    [Test]
    public void TurnsBack_WhenTheShiftEndsOnTheWayIn()
    {
        Assert.IsFalse(WorkShiftRules.TurnsBack(true, 3, 3));
        Assert.IsTrue(WorkShiftRules.TurnsBack(false, 3, 3), "the polling station closed, or the break began");
        Assert.IsTrue(WorkShiftRules.TurnsBack(true, 4, 3), "the next one is due");
    }

    // #3566: the poster only grows over the day; a finished one stays finished.
    [Test]
    public void PosterForward_NeverBack()
    {
        Assert.AreEqual(0, WorkShiftRules.PosterForward(-1, 0), "nobody on the ladder at the start: the bare board, not the poster as placed");
        Assert.AreEqual(2, WorkShiftRules.PosterForward(-1, 2));
        Assert.AreEqual(4, WorkShiftRules.PosterForward(2, 4));
        Assert.AreEqual(6, WorkShiftRules.PosterForward(6, 2), "finished stays finished");
        Assert.AreEqual(4, WorkShiftRules.PosterForward(4, 0));
    }
}

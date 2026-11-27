using NUnit.Framework;
using PoliticalShift.Counting;
using PoliticalShift.Hud;

/**
 * The zones of the HUD (#3542): the popup card must end before the alarm zone, the alarm zone must
 * have exactly one occupant, and the whole point - a popup and the supervisor can no longer share a
 * pixel - has to hold for the reference resolution the canvas is scaled to.
 */
public class HudZonesTests
{
    private const float Reference = 1920f;

    [Test]
    public void TheAlarmZoneIsCentred()
    {
        Assert.AreEqual(510f, HudZones.AlarmLeft(Reference), 0.01f);
        Assert.AreEqual(1410f, HudZones.AlarmRight(Reference), 0.01f);
    }

    [Test]
    public void ThePopupCardEndsBeforeTheAlarmZone()
    {
        float width = HudZones.PopupWidth(Reference);

        Assert.AreEqual(456f, width, 0.01f, "510 minus the margin and the gap");
        Assert.LessOrEqual(HudZones.Margin + width, HudZones.AlarmLeft(Reference), "it may touch, never cross");
        Assert.IsFalse(HudZones.Overlaps(width, Reference));
    }

    [Test]
    public void ThePopupCardKeepsTheRowItHasToday()
    {
        // The card does not move - only its width is bounded. 42 + 60 + 11 is where it sits now.
        Assert.AreEqual(113f, HudZones.PopupTop, 0.01f);
    }

    [Test]
    public void TodaysUnboundedPopupWouldStillOverlap()
    {
        // What the measurement found: a headline of median length reaches past x = 510 and lands on
        // the supervisor's area. This is the case the zones exist to make impossible.
        Assert.IsTrue(HudZones.Overlaps(700f, Reference), "a long headline grown to the right");
    }

    [Test]
    public void TheScoreBugHangsOnTheRightMargin()
    {
        Assert.AreEqual(1578f, HudZones.ScoreLeft(Reference), 0.01f);
        Assert.Greater(HudZones.ScoreLeft(Reference), HudZones.AlarmRight(Reference),
            "the score bug starts right of the alarm zone");
    }

    [Test]
    public void OnAVeryNarrowScreen_ThePopupCardStopsShrinking()
    {
        Assert.AreEqual(HudZones.PopupMinWidth, HudZones.PopupWidth(900f), 0.01f);
    }

    [Test]
    public void TheAlarmZoneHasExactlyOneOccupant_WorstFirst()
    {
        Assert.AreEqual(HudAlarm.Watching, HudZones.Alarm(true, true, true), "being watched beats everything");
        Assert.AreEqual(HudAlarm.Watching, HudZones.Alarm(true, true, false));
        Assert.AreEqual(HudAlarm.Coming, HudZones.Alarm(true, false, true));
        Assert.AreEqual(HudAlarm.Resting, HudZones.Alarm(true, false, false));
    }

    [Test]
    public void ByDay_TheAlarmZoneStaysEmpty()
    {
        Assert.AreEqual(HudAlarm.None, HudZones.Alarm(false, true, true), "no counting night, no supervisor");
        Assert.AreEqual(HudAlarm.None, HudZones.Alarm(false, false, false));
    }

    [Test]
    public void OnlyTheWatchedStateGrowsTheZone_AndItGrowsDownward()
    {
        Assert.AreEqual(HudZones.AlarmHeight, HudZones.AlarmHeightFor(HudAlarm.Resting), 0.01f);
        Assert.AreEqual(HudZones.AlarmHeight, HudZones.AlarmHeightFor(HudAlarm.Coming), 0.01f);
        Assert.Greater(HudZones.AlarmHeightFor(HudAlarm.Watching), HudZones.AlarmHeight,
            "the attention bar makes it taller, not wider");

        // Growing downward must not reach the popup card, which is in its own column anyway.
        Assert.AreEqual(456f, HudZones.PopupWidth(Reference), 0.01f);
    }

    [Test]
    public void TheDayLaneGrowsDownwardTheSameWay()
    {
        Assert.AreEqual(76f, HudZones.DayStackHeight(false, false), 0.01f, "the lane alone");
        Assert.AreEqual(110f, HudZones.DayStackHeight(true, false), 0.01f, "with the suspicion bar");
        Assert.AreEqual(162f, HudZones.DayStackHeight(true, true), 0.01f, "with the catch report");
        Assert.AreEqual(162f, HudZones.DayStackHeight(false, true), 0.01f,
            "a catch is reported whether there is a bar above it or not");

        // The measured pixels of the pulled GuardDayHud, which these constants must reproduce.
        Assert.AreEqual(126f, HudZones.DaySuspicionTop, 0.01f);
        Assert.AreEqual(162f, HudZones.DayCaughtTop, 0.01f);
    }

    [Test]
    public void TheSeenLineNeverSharesAPixelWithTheZone()
    {
        // The fixed 132 px it used to sit at, against every occupant that can be up at the same time.
        const float oldTop = 132f;
        const float lineHeight = 40f;
        float[] heights =
        {
            HudZones.DayStackHeight(false, false),
            HudZones.DayStackHeight(true, false),
            HudZones.DayStackHeight(true, true),
            HudZones.AlarmHeightFor(HudAlarm.Resting),
            HudZones.AlarmHeightFor(HudAlarm.Watching),
        };

        bool overlappedBefore = false;
        foreach (float height in heights)
        {
            float zoneBottom = HudZones.Margin + height;
            overlappedBefore |= oldTop < zoneBottom && oldTop + lineHeight > HudZones.Margin;

            float top = HudZones.SeenTop(height);
            Assert.GreaterOrEqual(top, zoneBottom, "the line starts at or below the zone's lower edge");
            Assert.AreEqual(HudZones.Gap, top - zoneBottom, 0.01f, "and keeps exactly one gap from it");
        }

        Assert.IsTrue(overlappedBefore, "the old fixed height did overlap - that is why this exists");
    }

    [Test]
    public void WithAnEmptyZone_TheSeenLineTakesItsTopEdge()
    {
        Assert.AreEqual(HudZones.Margin, HudZones.SeenTop(0f), 0.01f);
        Assert.AreEqual(HudZones.Margin, HudZones.SeenTop(-10f), 0.01f, "a negative height is no height");
    }

    [Test]
    public void TheLaneTurnsAmberOnlyWhileHeIsOutOfHisRoom()
    {
        Assert.IsTrue(HudZones.SupervisorComing(SupervisorLane.Coming));
        Assert.IsTrue(HudZones.SupervisorComing(SupervisorLane.Door));
        Assert.IsTrue(HudZones.SupervisorComing(SupervisorLane.Room));
        Assert.IsFalse(HudZones.SupervisorComing(SupervisorLane.Home));
        Assert.IsFalse(HudZones.SupervisorComing(SupervisorLane.Returning));
    }

    #region The warning row (#3582)

    [Test]
    public void TheWarningRow_TakesTheSlotUnderTheZone()
    {
        foreach (float height in Heights())
        {
            Assert.AreEqual(HudZones.SeenTop(height), HudZones.WarnTop(height), 0.01f,
                "the row sits exactly where the seen line sits when it is alone");
            Assert.GreaterOrEqual(HudZones.WarnTop(height), HudZones.Margin + height,
                "and never inside the zone above it");
        }
    }

    [Test]
    public void WithTheWarningRowUp_TheSeenLineMovesOneRowDown()
    {
        foreach (float height in Heights())
        {
            float warnTop = HudZones.WarnTop(height);
            float seenTop = HudZones.SeenTop(height, true);
            Assert.Greater(seenTop, warnTop, "the seen line goes under the row, not over it");
            Assert.GreaterOrEqual(seenTop, warnTop + HudZones.WarnHeight,
                "and clears the whole row - covering the line is what #3542 forbids");
            Assert.AreEqual(HudZones.Gap, seenTop - warnTop - HudZones.WarnHeight, 0.01f,
                "with exactly one gap between them");
        }
    }

    [Test]
    public void WithoutTheWarningRow_TheSeenLineStaysWhereItWas()
    {
        foreach (float height in Heights())
        {
            Assert.AreEqual(HudZones.SeenTop(height), HudZones.SeenTop(height, false), 0.01f);
        }
    }

    [Test]
    public void TheWarningRowHasAHeightToClear()
    {
        Assert.Greater(HudZones.WarnHeight, 0f, "a row of no height would let the seen line onto it");
    }

    /// <summary>Every height the alarm zone can have, day and night.</summary>
    private static float[] Heights()
    {
        return new[]
        {
            0f,
            HudZones.AlarmHeight,
            HudZones.AlarmAlertHeight,
            HudZones.DayLaneHeight,
            HudZones.DayStackHeight(true, false),
            HudZones.DayStackHeight(true, true),
        };
    }

    #endregion
}

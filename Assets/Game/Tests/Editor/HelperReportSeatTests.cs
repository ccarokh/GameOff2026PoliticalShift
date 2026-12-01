using NUnit.Framework;
using PoliticalShift.Counting;

/// <summary>
/// A poll worker can be reported only while he sits at his table (#3682): once he is done and
/// waits in the middle (#3589), gets up, walks or chats, there is no report - the other rules stay.
/// </summary>
public class HelperReportSeatTests
{
    private static readonly UrnPlace[] Counting = { UrnPlace.Helper, UrnPlace.Platform };

    [Test]
    public void AtHisTable_TheRulesAsBefore()
    {
        Assert.IsTrue(FarewellRules.CanReport(true, true, false, false, false, Counting));
        Assert.IsFalse(FarewellRules.CanReport(true, true, false, false, false, new[] { UrnPlace.Counted }), "all boxes gone");
        Assert.IsFalse(FarewellRules.CanReport(true, true, false, true, false, Counting), "reported already");
        Assert.IsFalse(FarewellRules.CanReport(false, true, false, false, false, Counting), "by day");
    }

    [Test]
    public void AwayFromHisTable_NoReport()
    {
        Assert.IsFalse(FarewellRules.CanReport(true, false, false, false, false, Counting), "waiting in the middle, walking or chatting");
        Assert.IsFalse(FarewellRules.CanReport(true, false, false, false, false, new[] { UrnPlace.VotingRoom }), "even with boxes still to come");
    }
}

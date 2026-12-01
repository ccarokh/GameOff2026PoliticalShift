using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.BallotMiniGame;
using PoliticalShift.EndScreen;
using PoliticalShift.Printing;
using PoliticalShift.Savegame;
using PoliticalShift.Shop;
using UnityEngine;

/**
 * The ballot printer and the pockets (#3631):
 *
 * - PaperStock: the printer fills its tray on the game clock and stands still when it is full,
 *   E takes as many as fit into the pockets, the booth and the table spend from them;
 * - PrinterRules: level I prints 2 an hour into 5, level II twice as fast into 10 - both full after
 *   2.5 game hours; a full printer beeps every 5 s;
 * - the booth: the pocket's ballots come on top of the stack, the unused ones go back, caught they
 *   are gone (VotingBooth.PocketReturned);
 * - the tray and the pockets outlast the day: the savegame carries them, a restarted day goes back
 *   to how it began (CampaignState).
 */
public class BallotPrinterTests
{
    private static readonly PrinterLevel LevelOne = PrinterRules.Level(PrinterRules.DefaultLevels(), 1);
    private static readonly PrinterLevel LevelTwo = PrinterRules.Level(PrinterRules.DefaultLevels(), 2);

    #region Printing

    [Test]
    public void LevelOne_TwoAnHour_IntoATrayOfFive()
    {
        Assert.AreEqual(2f, LevelOne.SheetsPerHour);
        Assert.AreEqual(5, LevelOne.TrayCapacity);
    }

    [Test]
    public void LevelTwo_TwiceAsFast_IntoATrayOfTen()
    {
        Assert.AreEqual(LevelOne.SheetsPerHour * 2f, LevelTwo.SheetsPerHour);
        Assert.AreEqual(10, LevelTwo.TrayCapacity);
    }

    [Test]
    public void BothLevels_AreFullAfterTwoAndAHalfHours()
    {
        Assert.AreEqual(2.5f, PrinterRules.HoursToFill(LevelOne), 1e-4f);
        Assert.AreEqual(2.5f, PrinterRules.HoursToFill(LevelTwo), 1e-4f);
    }

    [Test]
    public void NoPrinter_PrintsNothing()
    {
        PrinterLevel none = PrinterRules.Level(PrinterRules.DefaultLevels(), 0);
        var paper = new PaperStock();

        Assert.AreEqual(0, paper.Print(10f, none.SheetsPerHour, none.TrayCapacity));
        Assert.AreEqual(0, paper.Tray);
    }

    [Test]
    public void ALevelAboveTheList_IsItsLastEntry()
    {
        Assert.AreEqual(LevelTwo.TrayCapacity, PrinterRules.Level(PrinterRules.DefaultLevels(), 5).TrayCapacity);
    }

    [Test]
    public void OneHour_TwoSheets()
    {
        var paper = new PaperStock();

        Assert.AreEqual(2, paper.Print(1f, LevelOne.SheetsPerHour, LevelOne.TrayCapacity));
        Assert.AreEqual(2, paper.Tray);
    }

    [Test]
    public void SmallSteps_AddUpLikeOneBigOne()
    {
        var paper = new PaperStock();
        for (int frame = 0; frame < 120; frame++)
        {
            paper.Print(1f / 120f, LevelOne.SheetsPerHour, LevelOne.TrayCapacity);
        }

        Assert.AreEqual(2, paper.Tray, "an hour in 120 frames is an hour");
    }

    [Test]
    public void AFullTray_StopsThePrinter_AndTheHalfSheetIsLost()
    {
        var paper = new PaperStock();
        paper.Print(10f, LevelOne.SheetsPerHour, LevelOne.TrayCapacity);

        Assert.AreEqual(5, paper.Tray, "never more than the tray holds");
        Assert.IsTrue(paper.IsTrayFull(LevelOne.TrayCapacity));
        Assert.AreEqual(0f, paper.Progress, "idle: nothing is half done");

        paper.Take(3);
        Assert.AreEqual(0, paper.Print(0.25f, LevelOne.SheetsPerHour, LevelOne.TrayCapacity), "half a sheet after a quarter of an hour");
        Assert.AreEqual(1, paper.Print(0.25f, LevelOne.SheetsPerHour, LevelOne.TrayCapacity), "it starts from nothing once there is room");
    }

    [Test]
    public void AFullPrinter_BeepsEveryFiveSeconds()
    {
        float timer = 0f;
        int beeps = 0;
        for (int frame = 0; frame < 600; frame++)
        {
            if (PrinterRules.Beep(true, ref timer, 1f / 60f, PrinterRules.DefaultBeepSeconds))
            {
                beeps++;
            }
        }

        Assert.AreEqual(2, beeps, "10 seconds full: two beeps");
    }

    [Test]
    public void ANotFullPrinter_NeverBeeps_AndStartsCountingAgain()
    {
        float timer = 4.9f;

        Assert.IsFalse(PrinterRules.Beep(false, ref timer, 1f, 5f));
        Assert.AreEqual(0f, timer, "the first beep comes 5 s after it filled, not at once");
    }

    [Test]
    public void Paused_NoTimePasses_NoBeep()
    {
        float timer = 4.5f;

        Assert.IsFalse(PrinterRules.Beep(true, ref timer, 0f, 5f));
        Assert.AreEqual(4.5f, timer);
    }

    #endregion

    #region Taking and spending

    [Test]
    public void E_TakesAsManyAsFitIntoThePockets()
    {
        var paper = new PaperStock();
        paper.Restore(5, 1);

        Assert.AreEqual(2, paper.Takeable(3));
        Assert.AreEqual(2, paper.Take(3));
        Assert.AreEqual(3, paper.Pocket);
        Assert.AreEqual(3, paper.Tray, "the rest stays in the tray");
    }

    [Test]
    public void FullPockets_TakeNothing()
    {
        var paper = new PaperStock();
        paper.Restore(5, 6);

        Assert.AreEqual(0, paper.Take(6));
        Assert.AreEqual(5, paper.Tray);
    }

    [Test]
    public void TheBoothTakesTheWholePocket_AndReturnsTheRest()
    {
        var paper = new PaperStock();
        paper.Restore(0, 6);

        int laidOut = paper.TakeFromPocket(paper.Pocket);
        Assert.AreEqual(6, laidOut);
        Assert.AreEqual(0, paper.Pocket);

        var left = new BallotSessionSummary(9, 0, BallotSessionResult.Left, new[] { 9, 0 }, 9f, 9, 1f, 4);
        paper.Return(VotingBooth.PocketReturned(laidOut, left));
        Assert.AreEqual(2, paper.Pocket, "4 in the box, 2 back in the pocket");
    }

    [Test]
    public void CaughtInTheBooth_TheLaidOutBallotsAreGone()
    {
        var caught = new BallotSessionSummary(3, 0, BallotSessionResult.Caught, new[] { 3, 0 }, 3f, 3, 1f, 1);

        Assert.AreEqual(0, VotingBooth.PocketReturned(6, caught));
    }

    [Test]
    public void ThePocketsBallots_ComeOnTopOfTheStack()
    {
        // What VotingBooth hands the mini game: the visit's stack plus everything from the pocket.
        const int stackOfTheVisit = 5;
        const int fromThePocket = 6;
        var stack = new BallotStack(stackOfTheVisit + fromThePocket, fromThePocket);

        Assert.AreEqual(fromThePocket, stack.Prepared);
        Assert.AreEqual(stackOfTheVisit, stack.OnStack, "the blank ones are as many as without a pocket");
        Assert.AreEqual(stackOfTheVisit + fromThePocket, stack.Left, "every pocket ballot is a vote more");
    }

    #endregion

    #region Shop and savegame

    [Test]
    public void ThePocket_IsThreeWithoutDeepPockets()
    {
        var shop = new ShopState();

        Assert.AreEqual(PrinterRules.DefaultPocket, UpgradeEffects.PocketSize(shop, PrinterRules.DefaultPocket));
        Assert.AreEqual(3, PrinterRules.DefaultPocket);
    }

    [Test]
    public void TheShopItems_AreBalancedAsDecided()
    {
        var items = new Dictionary<string, ShopItem>();
        foreach (string name in new[] { "Printer", "Printer2", "DeepPockets", "DeepPockets2" })
        {
            items[name] = UnityEditor.AssetDatabase.LoadAssetAtPath<ShopItem>("Assets/Config/Shop/Items/" + name + ".asset");
            Assert.IsNotNull(items[name], name);
        }

        Assert.AreEqual("Printer 1 from 3 needs -", Describe(items["Printer"]));
        Assert.AreEqual("Printer 2 from 5 needs Printer", Describe(items["Printer2"]));
        Assert.AreEqual("Pockets 6 from 3 needs Printer", Describe(items["DeepPockets"]), "useless without a printer");
        Assert.AreEqual("Pockets 10 from 4 needs DeepPockets", Describe(items["DeepPockets2"]));

        var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<ShopCatalog>("Assets/Config/Shop/ShopCatalog.asset");
        CollectionAssert.Contains(new List<ShopItem>(catalog.Items), items["DeepPockets2"]);
    }

    private static string Describe(ShopItem item)
    {
        return item.EffectId + " " + item.EffectValue + " from " + item.AvailableFromElection + " needs " + (item.RequiredItem != null ? item.RequiredItem.name : "-");
    }

    [Test]
    public void TheTrayAndThePockets_AreSaved()
    {
        CampaignSaveData data = CampaignSave.Create(Party.Red, new[] { ElectionOutcome.Won }, 50, null);
        data.PrinterTray = 4;
        data.Pocket = 6;

        Assert.IsTrue(CampaignSave.TryParse(CampaignSave.ToJson(data), out CampaignSaveData read, out _, out _));
        Assert.AreEqual(4, read.PrinterTray);
        Assert.AreEqual(6, read.Pocket);
    }

    [Test]
    public void ASavegameFromBeforeThePrinter_HasNoPaper()
    {
        CampaignSaveData data = CampaignSave.Create(Party.Red, new[] { ElectionOutcome.Won }, 50, null);
        string json = CampaignSave.ToJson(data).Replace(",\"PrinterTray\":0", string.Empty).Replace(",\"Pocket\":0", string.Empty);

        Assert.IsTrue(CampaignSave.TryParse(json, out CampaignSaveData read, out _, out _));
        Assert.AreEqual(0, read.PrinterTray);
        Assert.AreEqual(0, read.Pocket);
    }

    [Test]
    public void ARestartedDay_RemembersThePaperItStartedWith()
    {
        var campaign = new CampaignState();
        campaign.Begin();
        campaign.MarkDayStartPaper(3, 2);

        Assert.AreEqual(3, campaign.DayStartTray);
        Assert.AreEqual(2, campaign.DayStartPocket);

        campaign.Begin();
        Assert.AreEqual(0, campaign.DayStartTray, "a new campaign starts without paper");
        Assert.AreEqual(0, campaign.DayStartPocket);
    }

    #endregion
}

namespace PoliticalShift.Sounds
{
    /// <summary>The sound effects of the fight and the guards (#3590, #3591) and of the menus (#3594); their clips are in the SfxLibrary.</summary>
    public enum SfxSound
    {
        /// <summary>A punch of the player's fists lands on a voter or a guard: a dull "puff" (#3590).</summary>
        FistHit,

        /// <summary>The stream of the water pistol, a loop for as long as it sprays (#3590).</summary>
        WaterSpray,

        /// <summary>A foam dart leaves the blaster: "plop" (#3590).</summary>
        BlasterShot,

        /// <summary>A voter the player hit goes down: the "bonk" (#3590).</summary>
        KnockOut,

        /// <summary>A guard sees the player with a weapon - the "!" over his head: a short alert (#3591).</summary>
        Spotted,

        /// <summary>A guard tasers the player: "zzzt" (#3591).</summary>
        Taser,

        /// <summary>Caught - the taser's penalty or the arrest: a guard's whistle (#3591).</summary>
        Caught,

        /// <summary>A button of a menu or the shop is pressed: a soft click (#3594, UI).</summary>
        UiClick,

        /// <summary>The pointer moves onto a button: a very quiet tick (#3594, UI).</summary>
        UiHover,

        /// <summary>A purchase at the upgrade computer went through: the till, "ka-ching" (#3594, UI).</summary>
        Purchase,

        /// <summary>A purchase that can't be made, or any button that can't be pressed: a short, dull "nope" (#3594, UI).</summary>
        PurchaseDenied,

        /// <summary>The end screen of a won election: a bright little jingle (#3594, UI).</summary>
        ElectionWon,

        /// <summary>The end screen of a lost or tied election: a falling jingle (#3594, UI).</summary>
        ElectionLost,

        /// <summary>A stroke of the pen on a ballot - in the booth or at the counting table: a short scratch (#3592).</summary>
        PenScratch,

        /// <summary>A ballot slides into the urn: paper in the slot and a soft drop (#3592).</summary>
        BallotIntoUrn,

        /// <summary>A ballot filed on the right pile at the counting table (#3592).</summary>
        CountRight,

        /// <summary>A ballot on the wrong pile at the counting table: it doesn't go (#3592).</summary>
        CountWrong,

        /// <summary>The time clock stamps the card when the player punches in (#3593).</summary>
        PunchIn,

        /// <summary>The time clock stamps the card when the player punches out (#3593).</summary>
        PunchOut,

        /// <summary>The time clock's chime: there is nothing left to do (#3593).</summary>
        ClockAlert,

        /// <summary>The automatic glass door slides open (#3593).</summary>
        DoorOpen,

        /// <summary>The automatic glass door slides shut (#3593).</summary>
        DoorClose,

        /// <summary>A coin goes into the vending machine (#3593).</summary>
        CoinIn,

        /// <summary>The can lands in the vending machine's tray (#3593).</summary>
        CanDrop,

        /// <summary>The can is opened: "pssht" (#3593).</summary>
        CanOpen,

        /// <summary>The microwave hums while it runs, a loop (#3593).</summary>
        MicrowaveHum,

        /// <summary>The egg in the microwave pops (#3593).</summary>
        EggPop,

        /// <summary>A ballot taken in hand, off the stack or folded (#3592): a light rustle.</summary>
        PaperTake,

        /// <summary>A ballot laid down on the table, or folded (#3592): a soft pat of paper.</summary>
        PaperDown,

        /// <summary>A ballot put back on the stack (#3592): paper on paper.</summary>
        PaperOnStack,

        /// <summary>A box opened on the counting table: the lid of the urn comes off (#3592).</summary>
        UrnOpen,

        /// <summary>A counted box signed and handed in: the lid of the urn goes back on (#3592).</summary>
        UrnClose,
        /// <summary>The ballot printer pushes out a sheet: a short whirr and the paper feed (#3631).</summary>
        PrinterPrint,
        /// <summary>The ballot printer's tray is full: a short double beep, every few seconds (#3631).</summary>
        PrinterBeep,

        /// <summary>A door with a handle is opened: the handle pressed and let go (#3593, own recording).</summary>
        HandleDoorOpen,

        /// <summary>A door with a handle falls shut: its latch snaps in (#3593, own recording).</summary>
        HandleDoorClose,

        /// <summary>The stamp of a report lands on the screen, CAUGHT or INNOCENT: the thump of a stamp (#3641, UI).</summary>
        ReportStamp,

        /// <summary>A report was a hit - under the stamp's thump, the till (#3641, UI).</summary>
        ReportCaught,

        /// <summary>A report hit an honest one - under the stamp's thump, a dull "nope" (#3641, UI).</summary>
        ReportFalse,

        /// <summary>A footstep of the player on the floor (#3594, CC0 recording).</summary>
        Footstep,

        /// <summary>Suspicion went up (#3594, UI): a short falling warning tone.</summary>
        SuspicionUp,

        /// <summary>The day shift is over, the polling station closes (#3688, UI): the guards' whistle, in the background.</summary>
        ShiftOver,
    }
}

using System;
using PoliticalShift.Characters;
using PoliticalShift.Counting;

namespace PoliticalShift.Automation
{
    /**
     * When the player can warn his own people in the counting room, and when one of them is
     * caught (#3582; the concept is in Docs/Concepts/Automation.md). Plain C#, so the whole
     * mechanic can be measured in EditMode (WarnRulesTests).
     *
     * What this replaces: until #3582 a bought poll worker's record was looked at with a
     * chance rolled once per closed box, out of the player's own suspicion
     * (HelperRules.ExposureChance). That made the biggest risk of the game invisible, and a
     * measurement over 522 boxes found it firing in 44 % of the beginner's nights and 0 % of
     * the expert's - the upgrade was free for the strong player and paid for by the weak one
     * (#3488).
     *
     * Now the risk hangs on the one thing the player can already see coming: the supervisor
     * walking over to look through the door. He never enters the room
     * (ElectionSupervisor.State.AtDoor); he stands in the doorway for a few seconds and goes
     * back.
     *
     *   he sets off  ──►  walks over  ──────────►  reaches the door  ──►  goes back
     *   lane amber        last WindowSeconds:          caught, unless
     *                     the red "!" is up            he was warned
     *
     * Three rules carry it:
     *
     * - CanWarn: the player may warn while the sign is up and he is in the room - at the
     *   counting table too, where he cannot see the figure at all. The key is G, not E at the
     *   figure: at night the player is sitting in the table's mini game, and standing up would
     *   cost him the very box he is faking himself.
     * - IsCaught: unwarned and still faking when the supervisor gets there - certain, not
     *   rolled. Everything about it is announced: the HUD lane turns amber when he sets off,
     *   the sign and the nerves come WindowSeconds before he arrives.
     * - HoldsBack: a man who has not started yet does not start while the supervisor is out.
     *   Without this there would be a case the player cannot answer - the box beginning while
     *   the supervisor already stands in the door - and the mechanic would be unfair rather
     *   than hard. Mid-box it does NOT apply: once he is at it, only the player's warning
     *   saves him. That is where the attention is bought.
     *
     * What a warning costs is throughput, not the box: the warned man puts his pen down until
     * the supervisor is gone and finishes the box afterwards (CountingHelper.Warn). Over a
     * night that is 11 % of his yield in the second election and 17 % in the fifth, because
     * the rounds get shorter up the ladder (CampaignRules.PatrolFactor) - and 34 % at full
     * suspicion, which halves the interval again (ElectionSupervisor.NextPatrol). So suspicion
     * still has its full grip on the upgrade; it works through throughput now instead of
     * through a hidden chance.
     */
    public static class WarnRules
    {
        /// <summary>
        /// Real seconds before the supervisor reaches the door that the sign goes up and the
        /// player may warn. Short on purpose: it is a reaction, not a planning window - and the
        /// lane has already been amber for about twice as long by then.
        /// </summary>
        public const float DefaultWindowSeconds = 3f;

        /// <summary>
        /// How far from the middle of the counting room the player still counts as "in the
        /// room" (m). Being in the room is the whole condition - he does not have to see the
        /// figure, and at the counting table he always counts as in it.
        /// </summary>
        public const float DefaultRoomRange = 18f;

        /// <summary>
        /// Which share of a box's counting time the opponent's forger carries the yellow "?"
        /// (#3582): the end of it, while he is writing. The far tell; the pen in his hand stays
        /// the near one, the same two layers the voters' party markers use (#3506).
        /// </summary>
        public const float DefaultForgerTellShare = 0.4f;

        /// <summary>
        /// Whether a poll worker of this role and level can be caught at the door at all.
        ///
        /// Only the player's own man, and only from HelperRules.ForgeLevel up. The quiet level 1
        /// moves a couple of opponent ballots onto the invalid pile, which is within the normal
        /// (the reason the old rules gave him half the chance): he is the buy-and-forget step of
        /// the shop, and he shows no sign either. Without that, level 1 would carry the same
        /// risk as level 2 for 18 % of its yield at two thirds of its price - measured over 522
        /// boxes - and nobody would ever buy it.
        ///
        /// The opponent's forger is not caught by the supervisor: he is the opponent's man, and
        /// the only thing that stops him is the player reporting him (CountingCentre.ReportHelper).
        /// </summary>
        public static bool CanBeCaught(HelperRole role, int level)
        {
            return role == HelperRole.Bought && level >= HelperRules.ForgeLevel;
        }

        /// <summary>
        /// The sign is up: the supervisor is <paramref name="secondsToDoor"/> s from the door
        /// (negative while he is not on his way) and that is inside
        /// <paramref name="windowSeconds"/>.
        /// </summary>
        public static bool InWindow(float secondsToDoor, float windowSeconds)
        {
            return secondsToDoor >= 0f && secondsToDoor <= Math.Max(0f, windowSeconds);
        }

        /// <summary>
        /// The player is in the counting room: within <paramref name="range"/> m of its middle,
        /// or sitting at the counting table (<paramref name="atTable"/>), where he is in the
        /// room by definition and cannot see anything of it.
        /// </summary>
        public static bool InRoom(float distanceToRoomCentre, float range, bool atTable)
        {
            return atTable || distanceToRoomCentre <= Math.Max(0f, range);
        }

        /// <summary>
        /// Pressing the warning key does something to this figure: he is faking, has not been
        /// warned for this visit yet, his sign is up and the player is in the room.
        /// </summary>
        public static bool CanWarn(bool faking, bool warned, bool inWindow, bool inRoom)
        {
            return faking && !warned && inWindow && inRoom;
        }

        /// <summary>
        /// The figure shows the red "!": whatever could be warned, whether or not the player is
        /// anywhere near. The sign hangs over the figure's own head, so it cannot depend on
        /// where the player stands - he has to be able to see it from the door and decide to
        /// come in.
        /// </summary>
        public static bool ShowsSign(bool faking, bool warned, bool inWindow)
        {
            return faking && !warned && inWindow;
        }

        /// <summary>
        /// The supervisor has reached the door and this figure is caught: still faking, and
        /// nobody warned him. Certain - the whole point of #3582.
        /// </summary>
        public static bool IsCaught(bool faking, bool warned)
        {
            return faking && !warned;
        }

        /// <summary>
        /// A box that has not been started yet waits: nobody starts forging while the supervisor
        /// is out of his room, because that is a case the player could not answer. Once a box IS
        /// running, this says nothing - only the warning saves it.
        /// </summary>
        public static bool HoldsBack(bool wouldFake, bool supervisorOut)
        {
            return wouldFake && supervisorOut;
        }

        /// <summary>
        /// The opponent's forger carries the yellow "?" now: he is writing, and he is in the
        /// last <paramref name="share"/> of the box's counting time
        /// (<paramref name="progress"/> 0 at the start, 1 when it is written).
        ///
        /// Inside the window in which reporting him is a hit, never wider: the hit condition
        /// (CountingHelper.IsForgingNow) is unchanged by #3582, so a player who sees the "?"
        /// always hits, and one who reports earlier hits just as he did before. The sign adds
        /// no way to be wrong.
        /// </summary>
        public static bool ShowsForgerSign(bool counting, float progress, float share)
        {
            return counting && progress >= 1f - Math.Clamp(share, 0f, 1f);
        }

        /// <summary>The sign a poll worker wears right now, for CharacterTell.</summary>
        public static TellSign SignFor(bool ownSign, bool forgerSign)
        {
            if (ownSign)
            {
                return TellSign.Alert;
            }

            return forgerSign ? TellSign.Doubt : TellSign.None;
        }
    }
}

using PoliticalShift.BallotMiniGame;
using UnityEngine;

namespace PoliticalShift.Sounds
{
    /**
     * The sounds of voting and counting (#3592), from the events of the mini games - the
     * mini games themselves know nothing of sound:
     *
     * - every stroke of the pen on a ballot, in the booth or at the counting table, scratches
     *   once (Ballot.PenStroke) - per stroke, not for every bit of line it draws;
     * - a ballot sliding into the urn: paper in the slot and a soft drop (Ballot.SlidingIntoUrn).
     *   The HUD's chime for the vote (HudSounds.Vote) rings as before, a moment earlier, when the
     *   ballot is let go;
     * - at the counting table, a ballot filed on the right pile and one put on a wrong one
     *   (CountingMiniGameController.FeedbackGiven, CountingFeedback.Filed and WrongTray).
     *
     * - the paper: a ballot taken off the stack or folded (Ballot.Taken), laid on the table or
     *   folded, and put back on the stack (Ballot.Landed) - at the counting table every ballot
     *   coming out of the box onto the table too;
     * - the lid of the urn: off when a box is opened at the counting table, back on when the
     *   counted box is signed (CountingMiniGameController.SessionBegun, SessionClosed).
     *
     * All of them 3D on the table: the player's camera sits right over it in both games.
     */
    public static class BallotSounds
    {
        /// <summary>The sound of a counting table's feedback, null for the ones that make none.</summary>
        public static SfxSound? SoundFor(CountingFeedback feedback)
        {
            return feedback switch
            {
                CountingFeedback.Filed => SfxSound.CountRight,
                CountingFeedback.WrongTray => SfxSound.CountWrong,
                _ => null,
            };
        }

        /// <summary>The sound of a ballot coming down in <paramref name="state"/>, null for none (#3592).</summary>
        public static SfxSound? SoundFor(BallotState state)
        {
            return state switch
            {
                BallotState.OnStack => SfxSound.PaperOnStack,
                BallotState.OnTable or BallotState.Folded => SfxSound.PaperDown,
                _ => null,
            };
        }

        /// <summary>The lid at the end of a box: back on when it was signed, nothing when it was taken away (#3592).</summary>
        public static SfxSound? SoundFor(CountingSessionEnd end)
        {
            return end == CountingSessionEnd.Signed ? SfxSound.UrnClose : null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Subscribe()
        {
            Ballot.Taken -= OnTaken;
            Ballot.Taken += OnTaken;
            Ballot.Landed -= OnLanded;
            Ballot.Landed += OnLanded;
            CountingMiniGameController.SessionBegun -= OnSessionBegun;
            CountingMiniGameController.SessionBegun += OnSessionBegun;
            CountingMiniGameController.SessionClosed -= OnSessionClosed;
            CountingMiniGameController.SessionClosed += OnSessionClosed;
            Ballot.PenStroke -= OnPenStroke;
            Ballot.PenStroke += OnPenStroke;
            Ballot.SlidingIntoUrn -= OnSlidingIntoUrn;
            Ballot.SlidingIntoUrn += OnSlidingIntoUrn;
            CountingMiniGameController.FeedbackGiven -= OnFeedback;
            CountingMiniGameController.FeedbackGiven += OnFeedback;
        }

        private static void OnTaken(Ballot ballot)
        {
            if (ballot != null)
            {
                Sfx.Play(SfxSound.PaperTake, ballot.transform.position);
            }
        }

        private static void OnLanded(Ballot ballot, BallotState state)
        {
            SfxSound? sound = SoundFor(state);
            if (sound.HasValue && ballot != null)
            {
                Sfx.Play(sound.Value, ballot.transform.position);
            }
        }

        private static void OnSessionBegun(CountingMiniGameController table)
        {
            if (table != null)
            {
                Sfx.Play(SfxSound.UrnOpen, table.transform.position);
            }
        }

        private static void OnSessionClosed(CountingMiniGameController table, CountingSessionEnd end)
        {
            SfxSound? sound = SoundFor(end);
            if (sound.HasValue && table != null)
            {
                Sfx.Play(sound.Value, table.transform.position);
            }
        }

        private static void OnPenStroke(Ballot ballot)
        {
            if (ballot != null)
            {
                Sfx.Play(SfxSound.PenScratch, ballot.transform.position);
            }
        }

        private static void OnSlidingIntoUrn(Ballot ballot)
        {
            if (ballot != null)
            {
                Sfx.Play(SfxSound.BallotIntoUrn, ballot.transform.position);
            }
        }

        private static void OnFeedback(CountingMiniGameController table, CountingFeedback feedback)
        {
            SfxSound? sound = SoundFor(feedback);
            if (sound.HasValue && table != null)
            {
                Sfx.Play(sound.Value, table.transform.position);
            }
        }
    }
}

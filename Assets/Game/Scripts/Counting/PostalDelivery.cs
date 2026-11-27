using System;

namespace PoliticalShift.Counting
{
    /**
     * The postal ballots of one election as they come in over the day (#3573): the pile is
     * planned once (CampaignRules.SplitPostalVotes - the opponent ends up exactly the head
     * start of the election ahead) and is then handed over piece by piece, as evenly as the
     * day allows.
     *
     * Why not in one lump: before this the whole pile was added when the counting centre
     * opened. The projection in the HUD was then worth nothing all day - the player could
     * lead by 40 at 19:00 and be twelve behind a minute later, so the only number the day
     * had to offer was obsolete until the night began. Now the pile grows with the day:
     * whatever the projection says at 16:00 already has the postal ballots that have
     * arrived in it, and the head start the opponent ends up with is the same as before.
     *
     * The progress of the day drives it, not the frames that went by (Progress): 0 at the
     * opening hour, 1 once the counting centre opens. Every delivery is the difference
     * between what that progress asks for and what has already been handed over, so a
     * clock that jumps (debug, a knockout, fast forward), a held clock or a night that
     * starts early all come out the same and nothing is ever counted twice.
     *
     * Plain C#, owned by the CountingCentre, so the whole arrival can be measured in
     * EditMode (PostalDeliveryTests).
     */
    public class PostalDelivery
    {
        private int m_DeliveredForPlayer;
        private int m_DeliveredForOpponent;

        /// <summary>The pile has been planned (Plan) and knows what it will bring.</summary>
        public bool IsPlanned { get; private set; }

        /// <summary>Postal ballots of the whole pile for the player's party.</summary>
        public int ForPlayer { get; private set; }

        /// <summary>Postal ballots of the whole pile for the opponent - the head start more than the player's.</summary>
        public int ForOpponent { get; private set; }

        /// <summary>Ballots of the pile, both parties together.</summary>
        public int Total => ForPlayer + ForOpponent;

        public int DeliveredForPlayer => m_DeliveredForPlayer;

        public int DeliveredForOpponent => m_DeliveredForOpponent;

        /// <summary>Ballots handed over so far, both parties together.</summary>
        public int Delivered => m_DeliveredForPlayer + m_DeliveredForOpponent;

        /// <summary>The first ballots of the pile are in.</summary>
        public bool HasStarted => Delivered > 0;

        /// <summary>The whole pile is in - nothing more will arrive this election.</summary>
        public bool IsComplete => IsPlanned && Delivered >= Total;

        #region Public Methods

        /// <summary>
        /// Plans the pile of this election: <paramref name="total"/> ballots, split so that
        /// the opponent ends up exactly <paramref name="headStart"/> ahead of the player
        /// (CampaignRules.SplitPostalVotes). Only the first call plans - the pile of a
        /// running election never changes under the day.
        /// </summary>
        public void Plan(int total, int headStart)
        {
            if (IsPlanned)
            {
                return;
            }

            CampaignRules.SplitPostalVotes(total, headStart, out int forPlayer, out int forOpponent);
            ForPlayer = forPlayer;
            ForOpponent = forOpponent;
            IsPlanned = true;
        }

        /// <summary>
        /// Hands over what <paramref name="progress"/> of the day asks for and has not been
        /// handed over yet (0 to 1, clamped). Both sides grow with the progress, so the
        /// opponent's lead builds up over the day instead of hitting at once. Returns
        /// whether anything arrived at all; a progress behind the one before brings nothing
        /// back out.
        /// </summary>
        public bool Deliver(float progress, out int forPlayer, out int forOpponent)
        {
            forPlayer = 0;
            forOpponent = 0;
            if (!IsPlanned)
            {
                return false;
            }

            float share = progress < 0f ? 0f : progress > 1f ? 1f : progress;
            forPlayer = Math.Max(0, Share(ForPlayer, share) - m_DeliveredForPlayer);
            forOpponent = Math.Max(0, Share(ForOpponent, share) - m_DeliveredForOpponent);
            m_DeliveredForPlayer += forPlayer;
            m_DeliveredForOpponent += forOpponent;
            return forPlayer + forOpponent > 0;
        }

        /// <summary>Hands over the whole rest of the pile - the night counts all of it (CountingCentre.BeginNight).</summary>
        public bool Finish(out int forPlayer, out int forOpponent)
        {
            return Deliver(1f, out forPlayer, out forOpponent);
        }

        /// <summary>
        /// How far the day has come for the postal ballots: 0 at its start, 1 once the
        /// counting centre opens at <paramref name="nightMinute"/> (game minutes since the
        /// start of the run). <paramref name="everyMinutes"/> is the rate they are delivered
        /// at - the progress only moves on a whole one of those, so the ballots arrive in
        /// deliveries the player can read in the projection instead of one ballot at a time
        /// (0 = with every minute the clock brings). A day without a night ahead is over.
        /// </summary>
        public static float Progress(float elapsedMinutes, float nightMinute, float everyMinutes)
        {
            if (nightMinute <= 0f)
            {
                return 1f;
            }

            float elapsed = elapsedMinutes < 0f ? 0f : elapsedMinutes > nightMinute ? nightMinute : elapsedMinutes;
            if (everyMinutes > 0f)
            {
                elapsed = (float)Math.Floor(elapsed / everyMinutes) * everyMinutes;
            }

            float progress = elapsed / nightMinute;
            return progress < 0f ? 0f : progress > 1f ? 1f : progress;
        }

        #endregion

        #region Private Methods

        /// <summary>The ballots of one side that <paramref name="share"/> of the day has brought, rounded to whole ones.</summary>
        private static int Share(int ballots, float share)
        {
            return (int)Math.Round(ballots * (double)share, MidpointRounding.AwayFromZero);
        }

        #endregion
    }
}

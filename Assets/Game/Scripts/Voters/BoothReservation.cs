namespace PoliticalShift.Voters
{
    /**
     * Who has a voting booth, as plain C# so the rules can be tested in EditMode. Every
     * VotingBooth owns one; whether the player is inside is the booth's own state
     * (VotingBooth.IsInUse) and is passed in.
     *
     * | Booth                               | Free (for spawning) | Player may use it          |
     * |-------------------------------------|---------------------|----------------------------|
     * | nobody there                        | yes                 | yes                        |
     * | reserved, voter still on the way    | no                  | yes - the voter turns back |
     * | occupied, the voter is voting       | no                  | no ("occupied")            |
     * | the player is voting                | no                  | -                          |
     */
    public class BoothReservation<TVoter> where TVoter : class
    {
        /// <summary>The voter that reserved the booth, null if none.</summary>
        public TVoter Voter { get; private set; }

        public bool IsReserved => Voter != null;

        /// <summary>The voter arrived and is voting.</summary>
        public bool IsOccupied { get; private set; }

        /// <summary>Nobody has the booth: no voter reserved it and the player isn't inside.</summary>
        public bool IsFree(bool playerInside)
        {
            return !IsReserved && !playerInside;
        }

        /// <summary>The player may start voting here: anything but a voter who is voting right now.</summary>
        public bool PlayerMayUse => !IsOccupied;

        /// <summary>Reserves a free booth for <paramref name="voter"/>; false if it isn't free.</summary>
        public bool TryReserve(TVoter voter, bool playerInside)
        {
            if (voter == null || !IsFree(playerInside))
            {
                return false;
            }

            Voter = voter;
            IsOccupied = false;
            return true;
        }

        /// <summary>
        /// <paramref name="voter"/> arrived at its booth and starts voting; false if the booth
        /// isn't reserved for it (any more) or the player is inside.
        /// </summary>
        public bool TryOccupy(TVoter voter, bool playerInside)
        {
            if (voter == null || Voter != voter || playerInside)
            {
                return false;
            }

            IsOccupied = true;
            return true;
        }

        /// <summary>Frees the booth if <paramref name="voter"/> has it; false otherwise.</summary>
        public bool Release(TVoter voter)
        {
            if (voter == null || Voter != voter)
            {
                return false;
            }

            Voter = null;
            IsOccupied = false;
            return true;
        }

        /// <summary>
        /// The player takes the booth: a voter who reserved it but isn't voting yet loses it
        /// and is returned (to turn back); null if there was none. A voting voter keeps it.
        /// </summary>
        public TVoter DisplaceForPlayer()
        {
            if (!IsReserved || IsOccupied)
            {
                return null;
            }

            TVoter displaced = Voter;
            Voter = null;
            return displaced;
        }
    }
}

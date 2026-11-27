using System.Collections.Generic;

namespace PoliticalShift.Voters
{
    /**
     * Closing time of the polling station (#3515): when the voting window closes (20:00, or
     * wherever upgrades moved it - also when the clock jumps over it: knock-out, debug F6),
     * every voter still in the building leaves at once, along the exit walkway out of the
     * building (#3502): in the queue, on the way to a booth, in a booth (the booth is free
     * again, the vote does not count - the booths take no votes after closing anyway, #3455)
     * and fighting voters, who let go. Knocked-out voters stay down and run out when they
     * are up again (as always after a knock-out). Voters already on their way out go on.
     * The queue outside is sent home by the VoterSpawner itself (SendOutsideHome).
     *
     * Called by VoterSpawner.OnClosed. The rule is pure C#: tested in ClosingTimeTests.
     */
    public static class ClosingTime
    {
        /// <summary>Whether a voter in <paramref name="state"/> is sent out at closing time.</summary>
        public static bool SendsOut(VoterState state)
        {
            return state == VoterState.Waiting || state == VoterState.WalkingToBooth || state == VoterState.Voting
                   || state == VoterState.Fighting;
        }

        /// <summary>Sends every voter of <paramref name="voters"/> out who isn't leaving or lying down; returns how many.</summary>
        public static int SendAllOut(IEnumerable<VoterNpc> voters)
        {
            int sent = 0;
            if (voters == null)
            {
                return sent;
            }

            // A copy: leaving may change the list handed in (e.g. VoterNpc.Active).
            foreach (VoterNpc voter in new List<VoterNpc>(voters))
            {
                if (voter != null && SendsOut(voter.State) && voter.Leave())
                {
                    sent++;
                }
            }

            return sent;
        }
    }
}

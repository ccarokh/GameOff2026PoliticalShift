namespace PoliticalShift.Voters
{
    /// <summary>What an honest voter (<see cref="VoterNpc"/>) is doing right now.</summary>
    public enum VoterState
    {
        /// <summary>On the way to a voting booth (or any other point given with GoTo).</summary>
        WalkingToBooth,

        /// <summary>Standing at the booth, filling in the ballot.</summary>
        Voting,

        /// <summary>Walking to the door, where the voter disappears.</summary>
        Leaving,

        /// <summary>Running to the door at flee speed, where the voter disappears.</summary>
        Fleeing,

        /// <summary>Knocked out, lying still.</summary>
        KnockedOut,

        /// <summary>Fighting back.</summary>
        Fighting,

        /// <summary>In the queue (inside at the barrier or outside the entrance), walking to its place or standing there.</summary>
        Waiting,
    }
}

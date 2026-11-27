using System;

namespace PoliticalShift.Voters
{
    /**
     * The state of one voter as plain C#, without Unity, so the rules can be tested in
     * EditMode. VoterNpc owns one and moves its NavMeshAgent accordingly.
     *
     * Rules:
     * - A voter starts on the way to a booth (the spawner puts it into the queue, Waiting).
     * - Voting only starts once the voter arrived at the booth, so only from WalkingToBooth.
     * - Once on the way to the door (Leaving, Fleeing), the voter doesn't come back to vote
     *   or queue up again.
     * - Everything else is allowed; the later tickets (voting, bonk) may tighten it.
     */
    public class VoterStateMachine
    {
        public VoterStateMachine(VoterState initial = VoterState.WalkingToBooth)
        {
            State = initial;
        }

        public VoterState State { get; private set; }

        /// <summary>Raised with (previous, current) after every change.</summary>
        public event Action<VoterState, VoterState> Changed;

        /// <summary>True if the voter walks or runs by itself in <paramref name="state"/>.</summary>
        public static bool IsMoving(VoterState state)
        {
            return state == VoterState.WalkingToBooth || state == VoterState.Waiting
                   || state == VoterState.Leaving || state == VoterState.Fleeing;
        }

        /// <summary>True if the voter heads for the door and disappears there.</summary>
        public static bool IsHeadingOut(VoterState state)
        {
            return state == VoterState.Leaving || state == VoterState.Fleeing;
        }

        /// <summary>Movement speed in <paramref name="state"/>: flee speed while fleeing, walk speed otherwise.</summary>
        public static float SpeedFor(VoterState state, float walkSpeed, float fleeSpeed)
        {
            return state == VoterState.Fleeing ? fleeSpeed : walkSpeed;
        }

        public static bool CanChange(VoterState from, VoterState to)
        {
            if (from == to)
            {
                return false;
            }

            if (to == VoterState.Voting)
            {
                return from == VoterState.WalkingToBooth;
            }

            if (to == VoterState.WalkingToBooth || to == VoterState.Waiting)
            {
                return !IsHeadingOut(from);
            }

            return true;
        }

        /// <summary>Changes to <paramref name="state"/> if the rules allow it; returns whether it changed.</summary>
        public bool TryChange(VoterState state)
        {
            if (!CanChange(State, state))
            {
                return false;
            }

            VoterState previous = State;
            State = state;
            Changed?.Invoke(previous, state);
            return true;
        }
    }
}

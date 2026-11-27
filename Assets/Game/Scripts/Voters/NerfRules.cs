namespace PoliticalShift.Voters
{
    /**
     * What a foam dart does to a voter (#3550), as pure functions for EditMode tests: the
     * voter is "nerfed" - annoyed, it leaves the queue and walks home without voting. No KO,
     * that stays with the hammer. Nerfed once, it doesn't react to darts again. Like the
     * water pistol's SplashRules, only the cause differs; whatever else nerfs a voter later
     * goes through VoterNpc.TakeNerf as well.
     */
    public static class NerfRules
    {
        /// <summary>Nerfed, unless the voter already is or lies knocked out (then Ignored).</summary>
        public static HitReaction ReactionTo(bool nerfed, VoterState state)
        {
            return nerfed || state == VoterState.KnockedOut ? HitReaction.Ignored : HitReaction.Nerfed;
        }

        /// <summary>Whether a voter nerfed in <paramref name="state"/> turns for home; one already on its way out carries on.</summary>
        public static bool GoesHome(VoterState state) => SplashRules.GoesHome(state);
    }
}

namespace PoliticalShift.Tools
{
    /**
     * Something on a voter that handles a foam dart hit itself (FoamDart): returns true when
     * it took care of the hit - then the voter is not nerfed and no attack is reported. The
     * dart's Hit event is raised either way.
     */
    public interface IDartHitHandler
    {
        bool HandleDartHit(FoamDart dart);
    }
}

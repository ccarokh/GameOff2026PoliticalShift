using NUnit.Framework;
using PoliticalShift.Voters;

public class BoothReservationTests
{
    private readonly object m_VoterA = new();
    private readonly object m_VoterB = new();

    [Test]
    public void NewBooth_IsFreeAndUsable()
    {
        var booth = new BoothReservation<object>();

        Assert.IsTrue(booth.IsFree(false));
        Assert.IsTrue(booth.PlayerMayUse);
        Assert.IsNull(booth.Voter);
    }

    [Test]
    public void PlayerInside_IsNotFree_AndCantBeReserved()
    {
        var booth = new BoothReservation<object>();

        Assert.IsFalse(booth.IsFree(true));
        Assert.IsFalse(booth.TryReserve(m_VoterA, true));
    }

    [Test]
    public void Reserved_IsNotFree_ButPlayerMayUse()
    {
        var booth = new BoothReservation<object>();

        Assert.IsTrue(booth.TryReserve(m_VoterA, false));

        Assert.IsFalse(booth.IsFree(false));
        Assert.IsTrue(booth.PlayerMayUse);
        Assert.AreSame(m_VoterA, booth.Voter);
    }

    [Test]
    public void TwoVoters_NeverGetTheSameBooth()
    {
        var booth = new BoothReservation<object>();

        Assert.IsTrue(booth.TryReserve(m_VoterA, false));
        Assert.IsFalse(booth.TryReserve(m_VoterB, false));
        Assert.AreSame(m_VoterA, booth.Voter);
    }

    [Test]
    public void Occupied_PlayerMayNotUse()
    {
        var booth = new BoothReservation<object>();
        booth.TryReserve(m_VoterA, false);

        Assert.IsTrue(booth.TryOccupy(m_VoterA, false));

        Assert.IsTrue(booth.IsOccupied);
        Assert.IsFalse(booth.PlayerMayUse);
        Assert.IsFalse(booth.IsFree(false));
    }

    [Test]
    public void TryOccupy_OnlyByTheReservingVoter_AndNotWithPlayerInside()
    {
        var booth = new BoothReservation<object>();
        booth.TryReserve(m_VoterA, false);

        Assert.IsFalse(booth.TryOccupy(m_VoterB, false));
        Assert.IsFalse(booth.TryOccupy(m_VoterA, true));
        Assert.IsFalse(booth.IsOccupied);
    }

    [Test]
    public void Release_FreesTheBooth_OnlyForItsVoter()
    {
        var booth = new BoothReservation<object>();
        booth.TryReserve(m_VoterA, false);
        booth.TryOccupy(m_VoterA, false);

        Assert.IsFalse(booth.Release(m_VoterB));
        Assert.IsTrue(booth.Release(m_VoterA));

        Assert.IsTrue(booth.IsFree(false));
        Assert.IsFalse(booth.IsOccupied);
        Assert.IsTrue(booth.PlayerMayUse);
    }

    [Test]
    public void DisplaceForPlayer_TakesTheBoothFromAWalkingVoter()
    {
        var booth = new BoothReservation<object>();
        booth.TryReserve(m_VoterA, false);

        Assert.AreSame(m_VoterA, booth.DisplaceForPlayer());

        Assert.IsFalse(booth.IsReserved);
        Assert.IsFalse(booth.TryOccupy(m_VoterA, false), "the displaced voter can't come back");
    }

    [Test]
    public void DisplaceForPlayer_NeverTakesItFromAVotingVoter()
    {
        var booth = new BoothReservation<object>();
        booth.TryReserve(m_VoterA, false);
        booth.TryOccupy(m_VoterA, false);

        Assert.IsNull(booth.DisplaceForPlayer());
        Assert.AreSame(m_VoterA, booth.Voter);
    }

    [Test]
    public void DisplaceForPlayer_EmptyBooth_ReturnsNull()
    {
        Assert.IsNull(new BoothReservation<object>().DisplaceForPlayer());
    }
}

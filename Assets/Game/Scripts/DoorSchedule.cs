using Doors;
using PoliticalShift.Voters;
using UnityEngine;

/**
 * Closes a room off outside its opening hours: the door (Door) stands open the whole
 * time the chosen window of the election day (GameManager.Schedule) is open, and is
 * locked - closed, a barrier - once it has closed. It follows the window when an
 * upgrade moves it, so the times only live in the TimeSettings.
 *
 * Wait For Voters (the voting room): the queue inside still votes after the closing,
 * so the door stays open until no voter needs the room any more - nobody waiting,
 * on the way to a booth or voting, and nobody still inside on the way out - and the
 * day staff are out too (NightShift, #3568: the post guard leaves last). Then it
 * closes once and stays closed, instead of opening and closing for every voter.
 *
 * The door itself still lets the player out from inside (Door). Without a
 * GameManager (a test scene) the door stays open.
 */
[RequireComponent(typeof(Door))]
public class DoorSchedule : MonoBehaviour
{
    [Tooltip("The window during which the door is open.")]
    [SerializeField]
    private ElectionWindow m_Window = ElectionWindow.Voting;

    [Tooltip("After the closing, stay open until no voter needs the room any more (voting room).")]
    [SerializeField]
    private bool m_WaitForVoters;

    /// <summary>How far from the door the room behind it reaches (m) - the voting room is about 12 m deep.</summary>
    public const float RoomReach = 15f;

    private Door m_Door;
    private TimeSystem.ScheduledWindow m_Scheduled;

    public ElectionWindow Window => m_Window;

    #region Public Methods

    /// <summary>
    /// Whether the door should be locked: never while the window is open; after that only
    /// once no voter needs the room any more.
    /// </summary>
    public static bool ShouldLock(bool windowOpen, bool votersStillNeedRoom)
    {
        return !windowOpen && !votersStillNeedRoom;
    }

    /// <summary>
    /// Whether a voter still needs the room behind a door: waiting in the queue, on the way
    /// to a booth or voting - or on the way out but still <paramref name="inside"/> the room.
    /// </summary>
    public static bool NeedsRoom(VoterState state, bool inside)
    {
        switch (state)
        {
            case VoterState.Waiting:
            case VoterState.WalkingToBooth:
            case VoterState.Voting:
                return true;
            case VoterState.Leaving:
            case VoterState.Fleeing:
                return inside;
            default:
                return false;
        }
    }

    #endregion

    #region Unity Event Functions

    private void Awake()
    {
        m_Door = GetComponent<Door>();
    }

    private void Start()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null)
        {
            m_Door.SetLocked(false, true);
            return;
        }

        m_Scheduled = manager.Schedule.Get(m_Window);

        // The level starts with the door already as it should be, without swinging.
        m_Door.SetLocked(ShouldLock(m_Scheduled.IsOpen, VotersStillNeedRoom()), true);
    }

    private void Update()
    {
        if (m_Scheduled != null)
        {
            m_Door.SetLocked(ShouldLock(m_Scheduled.IsOpen, VotersStillNeedRoom()));
        }
    }

    #endregion

    #region Private Methods

    private bool VotersStillNeedRoom()
    {
        if (!m_WaitForVoters)
        {
            return false;
        }

        foreach (VoterNpc voter in VoterNpc.Active)
        {
            // Inside = on the room's side of the door and near it: since #3563 voters walk home
            // along the sidewalk, far beyond the door on the same side.
            Vector3 position = voter.transform.position;
            bool inside = Door.IsInsideAt(transform.InverseTransformPoint(position)) && Vector3.Distance(position, transform.position) < RoomReach;
            if (NeedsRoom(voter.State, inside))
            {
                return true;
            }
        }

        // Nor while the day staff are still on their way out (#3568: the guard leaves last).
        return PoliticalShift.Staff.NightShift.StaffStillInside(transform);
    }

    #endregion
}

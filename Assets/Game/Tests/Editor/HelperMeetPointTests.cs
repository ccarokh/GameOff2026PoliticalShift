using NUnit.Framework;
using PoliticalShift.Counting;
using UnityEngine;

/// <summary>
/// Where the poll workers meet in the counting room (#3589): in the free middle between their
/// tables, a little towards the door - not in the corner by the door and the first table.
/// </summary>
public class HelperMeetPointTests
{
    [Test]
    public void RoomMeet_FromTheSeatsTowardsTheDoor()
    {
        Vector3 meet = FarewellRules.RoomMeet(new Vector3(10f, 0f, 3f), new Vector3(10f, 0f, 11f), 0.9f);
        Assert.AreEqual(10f, meet.x, 1e-4f);
        Assert.AreEqual(3.9f, meet.z, 1e-4f);
    }

    [Test]
    public void RoomMeet_NeverPastTheDoor()
    {
        Vector3 door = new Vector3(9f, 0f, 10.75f);
        Vector3 meet = FarewellRules.RoomMeet(new Vector3(9f, 0f, 10f), door, 5f);
        Assert.AreEqual(door.z, meet.z, 1e-4f);
    }

    [Test]
    public void RoomMeet_StaysAtTheSeatsHeight()
    {
        Vector3 meet = FarewellRules.RoomMeet(new Vector3(9.77f, 0f, 3.53f), new Vector3(9f, 1f, 10.75f), 0.9f);
        Assert.AreEqual(0f, meet.y, 1e-4f);
        Assert.AreEqual(0.9f, Vector2.Distance(new Vector2(9.77f, 3.53f), new Vector2(meet.x, meet.z)), 1e-4f);
    }

    [Test]
    public void TheCountingRoomMeet_IsNearerTheTablesThanTheDoor()
    {
        // Seats of the game scene's counting room and its door (#3668): the middle of the room.
        Vector3 seats = (new Vector3(12f, 0f, 5.93f) + new Vector3(12f, 0f, 2.33f) + new Vector3(5.3f, 0f, 2.33f)) / 3f;
        Vector3 door = new Vector3(9f, 0f, 10.75f);
        var settings = ScriptableObject.CreateInstance<CountingSettings>();
        try
        {
            Vector3 meet = FarewellRules.RoomMeet(seats, door, settings.RoomMeetDistance);
            Assert.Less(Vector3.Distance(meet, seats), Vector3.Distance(meet, door));
        }
        finally
        {
            Object.DestroyImmediate(settings);
        }
    }
}

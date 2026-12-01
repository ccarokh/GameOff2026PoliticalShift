using NUnit.Framework;
using PoliticalShift.Sounds;
using PoliticalShift.Voters;
using UnityEngine;

/// <summary>
/// The sounds of the building and its things (#3593): the time clock, the automatic door, the
/// vending machine and the microwave each have their variations in the SfxLibrary, the long and
/// tonal ones are turned down against the hammer squeaks, the hum loops without a seam, and the
/// door sounds once when it starts to open or to close.
/// </summary>
public class SfxBuildingTests
{
    private static readonly SfxSound[] Building =
    {
        SfxSound.PunchIn, SfxSound.PunchOut, SfxSound.ClockAlert, SfxSound.DoorOpen, SfxSound.DoorClose,
        SfxSound.CoinIn, SfxSound.CanDrop, SfxSound.CanOpen, SfxSound.MicrowaveHum, SfxSound.EggPop,
        SfxSound.HandleDoorOpen, SfxSound.HandleDoorClose,
    };

    [Test]
    public void EveryBuildingSound_HasItsVariations_3DInTheLibrary()
    {
        SfxLibrary library = Resources.Load<SfxLibrary>(SfxLibrary.ResourceName);
        Assert.IsNotNull(library);
        foreach (SfxSound sound in Building)
        {
            SfxEntry entry = library.Get(sound);
            Assert.IsNotNull(entry, sound.ToString());
            Assert.GreaterOrEqual(entry.Clips.Length, 2, $"{sound}: variations");
            foreach (AudioClip clip in entry.Clips)
            {
                Assert.IsNotNull(clip, sound.ToString());
                Assert.AreEqual(1, clip.channels, $"{clip.name}: mono, for 3D at the place");
            }

            Assert.Greater(entry.Volume, 0f, sound.ToString());
            Assert.LessOrEqual(entry.Volume, 1f, sound.ToString());
            Assert.Greater(entry.MaxDistance, entry.MinDistance, sound.ToString());
        }
    }

    [Test]
    public void TheLongAndTonalOnes_AreTurnedDown()
    {
        SfxLibrary library = Resources.Load<SfxLibrary>(SfxLibrary.ResourceName);
        Assert.Less(library.Get(SfxSound.MicrowaveHum).Volume, 0.5f, "the hum runs for the whole countdown");
        Assert.LessOrEqual(library.Get(SfxSound.ClockAlert).Volume, 0.6f, "a chime carries further than a click");
        Assert.LessOrEqual(library.Get(SfxSound.DoorOpen).Volume, 0.7f, "the door goes all day");
        Assert.LessOrEqual(library.Get(SfxSound.DoorClose).Volume, 0.7f, "the door goes all day");
    }

    [Test]
    public void TheHum_LoopsWithoutASeam()
    {
        SfxLibrary library = Resources.Load<SfxLibrary>(SfxLibrary.ResourceName);
        foreach (AudioClip clip in library.Get(SfxSound.MicrowaveHum).Clips)
        {
            var data = new float[clip.samples * clip.channels];
            Assert.IsTrue(clip.GetData(data, 0), clip.name);
            float jump = Mathf.Abs(data[data.Length - 1] - data[0]);
            Assert.Less(jump, 0.15f, $"{clip.name}: the end runs into the start");
        }
    }

    [Test]
    public void TheDoor_SoundsWhenALeafStartsToOpenOrToClose()
    {
        Assert.AreEqual((true, false), AutomaticDoor.SoundsFor(DoorSides.None, DoorSides.Left, 0f, 0f), "a voter walks up");
        Assert.AreEqual((true, false), AutomaticDoor.SoundsFor(DoorSides.None, DoorSides.Both, 0f, 0f), "both leaves: one sound");
        Assert.AreEqual((false, false), AutomaticDoor.SoundsFor(DoorSides.Left, DoorSides.Left, 0.5f, 0f), "nothing changes");
        Assert.AreEqual((false, true), AutomaticDoor.SoundsFor(DoorSides.Left, DoorSides.None, 1f, 0f), "the voter is through");
        Assert.AreEqual((false, false), AutomaticDoor.SoundsFor(DoorSides.Left, DoorSides.None, 0f, 0f), "already shut: no sound");
        Assert.AreEqual((false, false), AutomaticDoor.SoundsFor(DoorSides.None, DoorSides.Right, 0f, 1f), "already open: no sound");
        Assert.AreEqual((true, true), AutomaticDoor.SoundsFor(DoorSides.Left, DoorSides.Right, 1f, 0f), "one leaf shuts, the other opens");
    }

    // #3593: the doors with a handle sound by themselves - Sfx listens to every Door.
    [Test]
    public void ADoorWithAHandle_SoundsAtItsHandle()
    {
        var played = new System.Collections.Generic.List<(SfxSound sound, Vector3 at)>();
        void OnPlayed(SfxSound sound, int index, float pitch, Vector3 at) => played.Add((sound, at));
        var go = new GameObject("Door (#3593 test)");
        go.transform.position = new Vector3(3f, 0f, 4f);
        var door = go.AddComponent<Doors.Door>();
        var swung = typeof(Sfx).GetMethod("OnDoorSwung", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        Sfx.Played += OnPlayed;
        try
        {
            swung.Invoke(null, new object[] { door, true });
            swung.Invoke(null, new object[] { door, false });
        }
        finally
        {
            Sfx.Played -= OnPlayed;
            Object.DestroyImmediate(go);
        }

        Assert.AreEqual(SfxSound.HandleDoorOpen, played[0].sound);
        Assert.AreEqual(SfxSound.HandleDoorClose, played[1].sound);
        Assert.AreEqual(new Vector3(3f, Sfx.DoorHandleHeight, 4f), played[0].at);
    }

    // #3593: the desk phone rings with the recording of a real phone, a ring and its pause, looped.
    [Test]
    public void TheDeskPhone_RingsWithTheRecording()
    {
        var room = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Rooms/Room_GuardRoom.prefab");
        var phone = room.GetComponentInChildren<PoliticalShift.GuardRoom.DeskPhone>(true);
        Assert.IsNotNull(phone);
        AudioClip ring = phone.RingSound;
        Assert.IsNotNull(ring, "the recorded ring");
        Assert.AreEqual(1, ring.channels, "mono, at the phone");
        Assert.That(ring.length, Is.InRange(2f, 5f), "one ring and its pause");
        var data = new float[ring.samples];
        Assert.IsTrue(ring.GetData(data, 0));
        float tail = 0f;
        for (int i = data.Length - ring.frequency / 2; i < data.Length; i++)
            tail = Mathf.Max(tail, Mathf.Abs(data[i]));
        Assert.Less(tail, 0.02f, "it ends in the pause, so the loop has no seam");
    }
}

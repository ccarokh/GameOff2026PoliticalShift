using System.Collections.Generic;
using NUnit.Framework;
using PoliticalShift.Guard;
using PoliticalShift.Sounds;
using UnityEngine;

/// <summary>
/// The sounds of the building stay where they are made (#3593): the automatic door carries a
/// few metres, not through the whole building, and a wall between a 3D sound and the ear makes
/// it quieter and - where filters work - duller. Only the building stands in the way, not the
/// people or what flies about, and not the thing that makes the sound itself.
/// </summary>
public class SfxOcclusionTests
{
    private readonly List<GameObject> m_Made = new();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject made in m_Made)
        {
            if (made != null)
            {
                Object.DestroyImmediate(made);
            }
        }

        m_Made.Clear();
    }

    private static readonly Vector3 Sound = new(1000f, 1f, 1000f);
    private static readonly Vector3 Ear = new(1006f, 1.6f, 1000f);

    private GameObject Box(string name, Vector3 at, Vector3 size)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.position = at;
        box.transform.localScale = size;
        m_Made.Add(box);
        Physics.SyncTransforms();
        return box;
    }

    private GameObject Wall() => Box("Wall", new Vector3(1003f, 1.5f, 1000f), new Vector3(0.2f, 3f, 4f));

    [Test]
    public void BehindAWall_ItIsQuieter_AsAGuardHearsAFightThroughOne()
    {
        Assert.AreEqual(1f, SfxOcclusion.VolumeFactor(false));
        Assert.AreEqual(0.35f, SfxOcclusion.VolumeFactor(true), 1e-4f, "GuardHearingSettings.WallFactor (#3577)");
        Assert.Greater(SfxOcclusion.Cutoff(false), 20000f, "nothing cut in the open");
        Assert.Less(SfxOcclusion.Cutoff(true), 2000f, "duller behind a wall");
    }

    [Test]
    public void WebGl_HasNoFilters_OnlyQuieter()
    {
        Assert.IsFalse(SfxOcclusion.UsesFilterOn(RuntimePlatform.WebGLPlayer));
        Assert.IsTrue(SfxOcclusion.UsesFilterOn(RuntimePlatform.LinuxPlayer));
        Assert.IsTrue(SfxOcclusion.UsesFilterOn(RuntimePlatform.WindowsPlayer));
    }

    [Test]
    public void AWall_OnTheLine_Blocks_NothingThereDoesNot()
    {
        Assert.IsFalse(SfxOcclusion.Blocked(Sound, Ear), "open line");
        Wall();
        Assert.IsTrue(SfxOcclusion.Blocked(Sound, Ear), "the wall between");
        Assert.IsFalse(SfxOcclusion.Blocked(Sound, new Vector3(1000f, 1.6f, 1006f)), "the wall beside the line");
    }

    [Test]
    public void TheThingThatMakesTheSound_DoesNotStandInTheWay()
    {
        Box("Door leaf", Sound, new Vector3(0.1f, 2f, 1f)); // the sound sits on the door's leaf
        Box("Machine", Sound + new Vector3(0.2f, 0f, 0f), new Vector3(0.1f, 1f, 1f)); // a housing's face right beside it
        Assert.IsFalse(SfxOcclusion.Blocked(Sound, Ear));
    }

    [Test]
    public void PeopleTriggersAndThingsThatFly_DoNotBlock()
    {
        GameObject trigger = Box("Trigger", new Vector3(1003f, 1.5f, 1000f), new Vector3(1f, 3f, 4f));
        trigger.GetComponent<Collider>().isTrigger = true;
        Assert.IsFalse(SfxOcclusion.Blocked(Sound, Ear), "a trigger");
        Object.DestroyImmediate(trigger);

        GameObject can = Box("Can", new Vector3(1003f, 1.3f, 1000f), new Vector3(0.5f, 1f, 0.5f));
        can.AddComponent<Rigidbody>();
        Assert.IsFalse(SfxOcclusion.IsBuilding(can.GetComponent<Collider>()), "something that moves by physics");
        Object.DestroyImmediate(can);

        GameObject guard = Box("Guard", new Vector3(1003f, 1.3f, 1000f), new Vector3(0.6f, 2f, 0.6f));
        guard.AddComponent<GuardHitTarget>();
        Assert.IsFalse(SfxOcclusion.Blocked(Sound, Ear), "a guard");

        GameObject kinematic = Box("Lift", new Vector3(1004f, 1.3f, 1000f), new Vector3(0.2f, 3f, 4f));
        kinematic.AddComponent<Rigidbody>().isKinematic = true;
        Assert.IsTrue(SfxOcclusion.Blocked(Sound, Ear), "a kinematic part of the building still does");
    }

    [Test]
    public void Apply_TurnsTheSourceDown_AndDullsIt_WhereFiltersWork()
    {
        var holder = new GameObject("Source");
        m_Made.Add(holder);
        AudioSource source = holder.AddComponent<AudioSource>();

        SfxOcclusion.Apply(source, 0.6f, true);
        Assert.AreEqual(0.6f * 0.35f, source.volume, 1e-4f);
        if (SfxOcclusion.UsesFilter)
        {
            Assert.AreEqual(SfxOcclusion.WallCutoff, holder.GetComponent<AudioLowPassFilter>().cutoffFrequency, 1f);
        }

        SfxOcclusion.Apply(source, 0.6f, false);
        Assert.AreEqual(0.6f, source.volume, 1e-4f, "back in the open: its full level");
        if (SfxOcclusion.UsesFilter)
        {
            Assert.AreEqual(SfxOcclusion.OpenCutoff, holder.GetComponent<AudioLowPassFilter>().cutoffFrequency, 1f);
            Assert.AreEqual(1, holder.GetComponents<AudioLowPassFilter>().Length, "one filter, reused");
        }
    }

    [Test]
    public void TheDoor_IsFullOnlyCloseBy_AndGoneWithinTenMetres()
    {
        SfxLibrary library = Resources.Load<SfxLibrary>(SfxLibrary.ResourceName);
        foreach (SfxSound sound in new[] { SfxSound.DoorOpen, SfxSound.DoorClose })
        {
            SfxEntry entry = library.Get(sound);
            Assert.That(entry.MinDistance, Is.InRange(1f, 2f), $"{sound}: full only right at the door");
            Assert.That(entry.MaxDistance, Is.InRange(8f, 10f), $"{sound}: silent across the corridor");
        }
    }

    [Test]
    public void TheOtherBuildingSounds_StayInTheirRoom()
    {
        SfxLibrary library = Resources.Load<SfxLibrary>(SfxLibrary.ResourceName);
        foreach (SfxSound sound in new[] { SfxSound.PunchIn, SfxSound.PunchOut, SfxSound.CoinIn, SfxSound.CanDrop, SfxSound.CanOpen, SfxSound.MicrowaveHum })
        {
            Assert.LessOrEqual(library.Get(sound).MaxDistance, 10f, sound.ToString());
        }

        Assert.LessOrEqual(library.Get(SfxSound.ClockAlert).MaxDistance, 14f, "the chime calls a little further");
        Assert.LessOrEqual(library.Get(SfxSound.EggPop).MaxDistance, 16f, "the bang of an egg, the furthest");
    }
}

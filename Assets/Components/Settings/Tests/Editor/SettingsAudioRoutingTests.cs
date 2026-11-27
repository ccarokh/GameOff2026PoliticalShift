using NUnit.Framework;
using Settings;
using UnityEngine;

/**
 * Code-created sounds in WebGL (#3508): there every Play() of a source with a mixer group
 * as output logs FMOD errors, so the sources are not routed into the mixer - the listener
 * carries the master volume instead, every source its channel's (AudioChannels, #3616).
 * Everywhere else they stay in the mixer.
 */
public class SettingsAudioRoutingTests
{
    [Test]
    public void WebGL_DoesNotRouteIntoTheMixer()
    {
        Assert.IsFalse(SettingsManager.RoutesToMixerOn(RuntimePlatform.WebGLPlayer));
    }

    [TestCase(RuntimePlatform.LinuxPlayer)]
    [TestCase(RuntimePlatform.WindowsPlayer)]
    [TestCase(RuntimePlatform.OSXPlayer)]
    [TestCase(RuntimePlatform.LinuxEditor)]
    [TestCase(RuntimePlatform.WindowsEditor)]
    public void Desktop_RoutesIntoTheMixer(RuntimePlatform platform)
    {
        Assert.IsTrue(SettingsManager.RoutesToMixerOn(platform));
    }

    [TestCase(1f)]
    [TestCase(0.5f)]
    [TestCase(0f)]
    public void ListenerVolume_IsTheMaster(float master)
    {
        Assert.AreEqual(master, SettingsManager.ListenerVolume(master), 1e-5f);
    }

    [Test]
    public void ListenerVolume_StaysBetweenZeroAndOne()
    {
        // The mixer takes values up to 1.5 (a little above 0 dB); the listener stops at 1.
        Assert.AreEqual(1f, SettingsManager.ListenerVolume(1.5f), 1e-5f);
        Assert.AreEqual(0f, SettingsManager.ListenerVolume(-1f), 1e-5f);
    }
}

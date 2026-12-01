using NUnit.Framework;
using Settings;
using UnityEngine;

/**
 * Code-created sounds in WebGL (#3508): there every Play() of a source with a mixer group
 * as output logs FMOD errors, so the sources are not routed into the mixer - every source
 * carries the master and its channel's slider instead (AudioChannels, #3616).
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
}

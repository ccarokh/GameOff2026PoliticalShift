using NUnit.Framework;
using UnityEngine;

/**
 * Which builds can close themselves (#3528): the browser cannot, so the main menu and
 * the pause menu hide their quit buttons there. Desktop builds and the editor keep them.
 */
public class GameManagerQuitTests
{
    [Test]
    public void CanQuitOn_WebGL_IsFalse()
    {
        Assert.IsFalse(GameManager.CanQuitOn(RuntimePlatform.WebGLPlayer));
    }

    [TestCase(RuntimePlatform.LinuxPlayer)]
    [TestCase(RuntimePlatform.WindowsPlayer)]
    [TestCase(RuntimePlatform.OSXPlayer)]
    [TestCase(RuntimePlatform.LinuxEditor)]
    [TestCase(RuntimePlatform.WindowsEditor)]
    [TestCase(RuntimePlatform.OSXEditor)]
    public void CanQuitOn_DesktopAndEditor_IsTrue(RuntimePlatform platform)
    {
        Assert.IsTrue(GameManager.CanQuitOn(platform));
    }

    [Test]
    public void CanQuit_InTheEditor_IsTrue()
    {
        Assert.IsTrue(GameManager.CanQuit);
    }
}

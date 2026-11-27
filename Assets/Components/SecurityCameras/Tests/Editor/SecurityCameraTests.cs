using NUnit.Framework;
using SecurityCameras;
using UnityEngine;

public class SecurityCameraTests
{
    [Test]
    public void NextIndex_GoesRoundInTurn()
    {
        Assert.AreEqual(0, SecurityCameraNetwork.NextIndex(-1, 3, _ => true));
        Assert.AreEqual(1, SecurityCameraNetwork.NextIndex(0, 3, _ => true));
        Assert.AreEqual(2, SecurityCameraNetwork.NextIndex(1, 3, _ => true));
        Assert.AreEqual(0, SecurityCameraNetwork.NextIndex(2, 3, _ => true));
    }

    [Test]
    public void NextIndex_SkipsUnusableCameras()
    {
        Assert.AreEqual(2, SecurityCameraNetwork.NextIndex(0, 3, i => i != 1));
        Assert.AreEqual(0, SecurityCameraNetwork.NextIndex(2, 3, i => i != 1));
    }

    [Test]
    public void NextIndex_ReturnsTheSameCamera_WhenItIsTheOnlyUsableOne()
    {
        Assert.AreEqual(1, SecurityCameraNetwork.NextIndex(1, 3, i => i == 1));
    }

    [Test]
    public void NextIndex_IsMinusOne_WhenNothingIsUsable()
    {
        Assert.AreEqual(-1, SecurityCameraNetwork.NextIndex(0, 3, _ => false));
        Assert.AreEqual(-1, SecurityCameraNetwork.NextIndex(-1, 0, _ => true));
    }

    [Test]
    public void NextIndex_StartsAtZero_AfterAnOutOfRangeLast()
    {
        Assert.AreEqual(0, SecurityCameraNetwork.NextIndex(7, 3, _ => true));
    }

    [Test]
    public void ClampResolution_KeepsSaneSizes()
    {
        Assert.AreEqual(new Vector2Int(256, 144), SecurityCamera.ClampResolution(new Vector2Int(256, 144)));
        Assert.AreEqual(new Vector2Int(16, 2048), SecurityCamera.ClampResolution(new Vector2Int(0, 9000)));
    }

    [Test]
    public void BlinkingLight_IsOnForItsFractionOfTheCycle()
    {
        Assert.IsTrue(BlinkingLight.IsOn(0.1f, 1f, 0.5f, 0f));
        Assert.IsFalse(BlinkingLight.IsOn(0.7f, 1f, 0.5f, 0f));
        Assert.IsTrue(BlinkingLight.IsOn(1.1f, 1f, 0.5f, 0f));
    }

    [Test]
    public void BlinkingLight_PhaseShiftsTheCycle()
    {
        Assert.IsFalse(BlinkingLight.IsOn(0.1f, 1f, 0.5f, 0.5f));
        Assert.IsTrue(BlinkingLight.IsOn(0.6f, 1f, 0.5f, 0.5f));
    }
}

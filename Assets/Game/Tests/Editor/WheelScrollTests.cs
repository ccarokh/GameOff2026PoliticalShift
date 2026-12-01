using System.Linq;
using Hud;
using NUnit.Framework;
using PoliticalShift.Menus;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The mouse wheel on the scroll views (#3681): one notch moves a fixed step - a few lines of the
/// credits, one entry of a dropdown list - however large the platform reports the notch; in the
/// WebGL build it skipped whole licence texts.
/// </summary>
public class WheelScrollTests
{
    [Test]
    public void ANotch_IsAFrameWithTheWheelTurned_WhateverItsSize()
    {
        Assert.AreEqual(1, WheelScroll.Notch(1f), "a tick on the desktop");
        Assert.AreEqual(1, WheelScroll.Notch(120f), "a browser's pixels");
        Assert.AreEqual(1, WheelScroll.Notch(3f), "a browser's lines");
        Assert.AreEqual(-1, WheelScroll.Notch(-0.2f), "a touchpad's small step, down");
        Assert.AreEqual(0, WheelScroll.Notch(0f));
        Assert.AreEqual(0, WheelScroll.Notch(0.001f), "noise");
    }

    [Test]
    public void ANotch_MovesOneStep_WithinTheContent()
    {
        Assert.AreEqual(80f, WheelScroll.Next(0f, -1, 80f, 1000f), "down from the top");
        Assert.AreEqual(120f, WheelScroll.Next(200f, 1, 80f, 1000f), "up");
        Assert.AreEqual(0f, WheelScroll.Next(30f, 1, 80f, 1000f), "not above the top");
        Assert.AreEqual(1000f, WheelScroll.Next(990f, -1, 80f, 1000f), "not below the end");
        Assert.AreEqual(0f, WheelScroll.Next(0f, -1, 80f, -50f), "content shorter than the view: nothing moves");
    }

    [Test]
    public void TheCredits_ScrollTwoToThreeLinesANotch()
    {
        Assert.That(MenuCreditsPage.LinesPerNotch, Is.InRange(2f, 3f));
        var root = new GameObject("root", typeof(RectTransform));
        try
        {
            MenuCreditsPage page = MenuCreditsPage.Build(root.transform);
            WheelScroll wheel = page.GetComponentInChildren<WheelScroll>(true);
            Assert.IsNotNull(wheel, "the credits scroll by notches");
            Assert.AreEqual(MenuCreditsPage.LinesPerNotch * MenuCreditsPage.BodyLine, wheel.Step, 0.01f);
            Assert.That(wheel.Step / MenuCreditsPage.BodyLine, Is.InRange(2f, 3f), "lines of the body text per notch");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void EveryDropdownListOfTheSettings_ScrollsOneEntryANotch()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Components/Settings/Prefabs/SettingsMenu.prefab");
        ScrollRect[] lists = prefab.GetComponentsInChildren<ScrollRect>(true).Where(s => s.name == "Template").ToArray();
        Assert.Greater(lists.Length, 5);
        foreach (ScrollRect list in lists)
        {
            WheelScroll wheel = list.GetComponent<WheelScroll>();
            Assert.IsNotNull(wheel, list.transform.parent.name);
            var item = (RectTransform)list.content.GetChild(0);
            Assert.AreEqual(item.rect.height, wheel.Step, 0.01f, $"{list.transform.parent.name}: one entry");
        }
    }
}

using Hud;
using NUnit.Framework;
using UnityEngine;

/**
 * #3641: the stamp the HUD slams onto the screen - SIGNED at the counting table, CAUGHT /
 * INNOCENT for a report. Its motion (StampMotion) and the component around it (HudStamp).
 */
public class HudStampTests
{
    private GameObject m_Root;
    private HudStamp m_Stamp;
    private int m_Landed;

    [SetUp]
    public void SetUp()
    {
        m_Root = HudUi.Canvas("Stamp Test", 0).gameObject;
        m_Stamp = HudStamp.Create("Stamp", m_Root.transform, null, null, new Vector2(0f, 150f));
        m_Landed = 0;
        m_Stamp.Landed += () => m_Landed++;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(m_Root);
    }

    [Test]
    public void Motion_SlamsFromTwiceItsSize_DownInAFifthOfASecond()
    {
        Assert.AreEqual(2f, StampMotion.Scale(0f), 1e-5f);
        Assert.AreEqual(1.5f, StampMotion.Scale(StampMotion.LandSeconds / 2f), 1e-5f);
        Assert.AreEqual(1f, StampMotion.Scale(0.22f), 1e-5f);
        Assert.AreEqual(1f, StampMotion.Scale(2f), 1e-5f, "and stays its own size");
        Assert.AreEqual(0.22f, StampMotion.LandSeconds, 1e-5f);
        Assert.IsFalse(StampMotion.HasLanded(0.2f));
        Assert.IsTrue(StampMotion.HasLanded(0.22f));
    }

    [Test]
    public void Motion_Stands_ThenFades_ThenIsGone()
    {
        const float seconds = 2.3f, fade = 0.25f;
        Assert.IsFalse(StampMotion.IsUp(-0.1f, seconds), "not before it was shown");
        Assert.AreEqual(1f, StampMotion.Alpha(0f, seconds, fade));
        Assert.AreEqual(1f, StampMotion.Alpha(1.8f + 0.22f, seconds, fade), "about 1.8 s standing after landing");
        Assert.AreEqual(0.5f, StampMotion.Alpha(seconds - fade / 2f, seconds, fade), 1e-4f);
        Assert.AreEqual(0f, StampMotion.Alpha(seconds, seconds, fade), "gone at the end");
        Assert.IsFalse(StampMotion.IsUp(seconds, seconds));
    }

    [Test]
    public void Motion_WithoutAFade_FullUntilTheEnd_AsTheTableStampsWere()
    {
        Assert.AreEqual(1f, StampMotion.Alpha(1.29f, 1.3f, 0f));
        Assert.AreEqual(0f, StampMotion.Alpha(1.3f, 1.3f, 0f));
    }

    [Test]
    public void ALongLine_GetsSmaller_NotWiderThanTheFrame()
    {
        Assert.AreEqual(32, HudStamp.FitSize(500f, 620f), "fits: its own size");
        Assert.AreEqual(24, HudStamp.FitSize(800f, 620f), "as much smaller as it must");
        Assert.AreEqual(20, HudStamp.FitSize(2000f, 620f), "but not below 20 pt");

        m_Stamp.Show(Color.green, "CAUGHT", "short", 2f, 0f, 0f);
        Assert.AreEqual(32, m_Stamp.SubFontSize);
        m_Stamp.Show(Color.green, "CAUGHT", new string('W', 120), 2f, 0f, 0f);
        Assert.Less(m_Stamp.SubFontSize, 32, "a line far too long shrinks");
        m_Stamp.Show(Color.green, "CAUGHT", "short", 2f, 0f, 0f);
        Assert.AreEqual(32, m_Stamp.SubFontSize, "and the next short one is big again");
    }

    [Test]
    public void Stamp_LooksLikeSigned_DarkBoxColouredFrameTilted()
    {
        var rect = (RectTransform)m_Stamp.transform;
        Assert.AreEqual(new Vector2(640f, 170f), rect.sizeDelta);
        Assert.AreEqual(new Vector2(0f, 150f), rect.anchoredPosition);
        Assert.AreEqual(5f, rect.localEulerAngles.z, 1e-3f);
        Assert.IsFalse(m_Stamp.gameObject.activeSelf, "hidden until shown");

        m_Stamp.Show(Color.green, "CAUGHT", "3 votes stopped · +€10", 2.3f, 0.25f, 10f);
        Assert.AreEqual("CAUGHT", m_Stamp.Title);
        Assert.AreEqual("3 votes stopped · +€10", m_Stamp.Sub);
        Assert.AreEqual(Color.green, m_Stamp.Color, "the frame in the colour of the title");
        Assert.AreEqual(Color.green, rect.Find("Title").GetComponent<UnityEngine.UI.Text>().color);
        Assert.AreEqual(Color.white, rect.Find("Sub").GetComponent<UnityEngine.UI.Text>().color);
        Assert.Less(rect.Find("Box").GetComponent<UnityEngine.UI.Image>().color.grayscale, 0.05f, "a dark box");
    }

    [Test]
    public void Stamp_Shows_Lands_Once_AndGoes()
    {
        m_Stamp.Show(Color.red, "INNOCENT", "+10 suspicion", 2.3f, 0.25f, 10f);

        m_Stamp.Tick(true, 10f);
        Assert.IsTrue(m_Stamp.gameObject.activeSelf);
        Assert.AreEqual(2f, m_Stamp.transform.localScale.x, 1e-4f, "twice its size at first");
        Assert.AreEqual(0, m_Landed);

        m_Stamp.Tick(true, 10.3f);
        Assert.AreEqual(1f, m_Stamp.transform.localScale.x, 1e-4f);
        Assert.AreEqual(1, m_Landed, "landed");

        m_Stamp.Tick(true, 11f);
        Assert.AreEqual(1, m_Landed, "only once");
        Assert.IsTrue(m_Stamp.IsUpAt(12.2f));
        m_Stamp.Tick(true, 12.2f);
        Assert.Less(m_Stamp.GetComponent<CanvasGroup>().alpha, 1f, "fading");

        m_Stamp.Tick(true, 12.4f);
        Assert.IsFalse(m_Stamp.gameObject.activeSelf, "gone after its time");
        Assert.IsFalse(m_Stamp.IsUpAt(12.4f));
    }

    [Test]
    public void Stamp_NotSeen_StillLands_TheSoundDoesNotHangOnTheCamera()
    {
        m_Stamp.Show(Color.green, "CAUGHT", "", 2.3f, 0.25f, 10f);
        m_Stamp.Tick(false, 10f);
        Assert.IsFalse(m_Stamp.gameObject.activeSelf, "the owner hides it");
        m_Stamp.Tick(false, 10.25f);
        Assert.AreEqual(1, m_Landed);

        m_Stamp.Tick(true, 10.5f);
        Assert.IsTrue(m_Stamp.gameObject.activeSelf, "and it is there again where it may be seen");
    }

    [Test]
    public void Stamp_ANewOne_ReplacesTheOld_AndLandsAgain()
    {
        m_Stamp.Show(Color.white, "SIGNED", "counted honestly", 1.3f, 0f, 10f);
        m_Stamp.Tick(true, 10.5f);
        m_Stamp.Show(Color.green, "WARNED", "he waits it out", 2.2f, 0f, 10.6f);
        m_Stamp.Tick(true, 10.6f);
        Assert.AreEqual("WARNED", m_Stamp.Title);
        Assert.AreEqual(2f, m_Stamp.transform.localScale.x, 1e-4f, "slams in anew");
        m_Stamp.Tick(true, 11f);
        Assert.AreEqual(2, m_Landed);
        Assert.IsTrue(m_Stamp.IsUpAt(12.5f), "its own time, from its own start");

        m_Stamp.Hide();
        Assert.IsFalse(m_Stamp.gameObject.activeSelf);
        Assert.IsFalse(m_Stamp.IsUpAt(11f));
        m_Stamp.Tick(true, 11.1f);
        Assert.IsFalse(m_Stamp.gameObject.activeSelf, "hidden stays hidden");
        Assert.AreEqual(2, m_Landed, "a hidden stamp does not land");
    }
}

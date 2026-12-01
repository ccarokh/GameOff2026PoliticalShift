using Hud;
using NUnit.Framework;
using UnityEngine;

/**
 * #3688: the TV switching off and on - its shapes (TvSwitchMotion, the main menu's since
 * #3634) and the overlay that switches every screen of the game (TvSwitch).
 */
public class TvSwitchTests
{
    private const float Eps = 1e-4f;

    private GameObject m_PictureCanvas;
    private RectTransform m_Picture;

    [SetUp]
    public void SetUp()
    {
        m_PictureCanvas = HudUi.Canvas("TvSwitch Test Picture", 0).gameObject;
        m_Picture = HudUi.Rect("Picture", m_PictureCanvas.transform);
        HudUi.Fill(m_Picture);
    }

    [TearDown]
    public void TearDown()
    {
        if (TvSwitch.Exists)
        {
            Object.DestroyImmediate(TvSwitch.Instance.gameObject);
        }

        Object.DestroyImmediate(m_PictureCanvas);
    }

    #region Motion

    [Test]
    public void Off_StandsAMoment_GoesWhiteWhileItCollapses_ThenTheLineGoes()
    {
        AssertPicture(new TvPicture(1f, 1f, 0f), TvSwitchMotion.Off(0f), "the whole picture at first");
        AssertPicture(new TvPicture(1f, 1f, 0f), TvSwitchMotion.Off(0.1f), "still whole after a tenth");

        TvPicture white = TvSwitchMotion.Off(0.24f);
        Assert.AreEqual(1f, white.White, Eps, "white before it has collapsed");
        Assert.Greater(white.Height, 0.3f, "while it still has height");

        TvPicture line = TvSwitchMotion.Off(0.32f);
        Assert.AreEqual(0f, line.Height, Eps, "a line");
        Assert.AreEqual(1f, line.Width, Eps, "across the whole screen");

        Assert.IsTrue(TvSwitchMotion.Off(0.44f).IsGone, "the line is gone");
        Assert.IsTrue(TvSwitchMotion.Off(TvSwitchMotion.OffSeconds).IsGone, "black at the end");
    }

    [Test]
    public void On_ALineGrows_OpensIntoThePicture_TheWhiteFades()
    {
        Assert.IsTrue(TvSwitchMotion.On(0f).IsGone, "black at first");

        TvPicture line = TvSwitchMotion.On(0.2f);
        Assert.AreEqual(1f, line.Width, Eps, "the line across the screen");
        Assert.AreEqual(0f, line.Height, Eps, "still a line");
        Assert.AreEqual(1f, line.White, Eps, "and white");

        TvPicture open = TvSwitchMotion.On(0.45f);
        Assert.AreEqual(1f, open.Height, Eps, "opened");
        Assert.Greater(open.White, 0f, "the white still fading");

        AssertPicture(new TvPicture(1f, 1f, 0f), TvSwitchMotion.On(TvSwitchMotion.OnSeconds), "the whole picture, no white");
    }

    /// <summary>The numbers the main menu had before they moved here: the same look everywhere.</summary>
    [Test]
    public void Shapes_AreTheMainMenus()
    {
        // AnimateLeave: collapse 0.1-0.32 squared, shrink 0.32-0.44 squared, white 1.2 x 0.1-0.26.
        TvPicture off = TvSwitchMotion.Off(0.2f);
        float collapse = (0.2f - 0.1f) / 0.22f;
        Assert.AreEqual(1f - collapse * collapse, off.Height, Eps);
        Assert.AreEqual(Mathf.Min(1f, (0.2f - 0.1f) / 0.16f * 1.2f), off.White, Eps);
        float shrink = (0.38f - 0.32f) / 0.12f;
        Assert.AreEqual(1f - shrink * shrink, TvSwitchMotion.Off(0.38f).Width, Eps);

        // AnimateReopen: line 0.05-0.2, open 0.2-0.45 (ease out), white fades 0.25-0.6.
        float p = (0.1f - 0.05f) / 0.15f;
        Assert.AreEqual(1f - (1f - p) * (1f - p) * (1f - p), TvSwitchMotion.On(0.1f).Width, Eps);
        Assert.AreEqual(1f - (0.4f - 0.25f) / 0.35f, TvSwitchMotion.On(0.4f).White, Eps);

        // AnimateIntro: dark for a quarter second, then line 0.25-0.42, open 0.42-0.72.
        Assert.IsTrue(TvSwitchMotion.TitleOn(0.24f).IsGone);
        Assert.AreEqual(0f, TvSwitchMotion.TitleOn(0.24f).White, Eps);
        Assert.AreEqual(1f, TvSwitchMotion.TitleOn(0.42f).Width, Eps);
        AssertPicture(new TvPicture(1f, 1f, 0f), TvSwitchMotion.TitleOn(TvSwitchMotion.TitleOnSeconds), "whole at the end");
    }

    [Test]
    public void Scale_ALineKeepsAHairOfHeight_NothingIsNeverZero()
    {
        Vector3 line = new TvPicture(1f, 0f, 1f).Scale;
        Assert.AreEqual(0.004f, line.y, Eps, "the bright line of the tube");
        Assert.Greater(new TvPicture(0f, 0f, 0f).Scale.x, 0f, "never a zero scale (a broken matrix)");
        Assert.AreEqual(Vector3.one, new TvPicture(1f, 1f, 0f).Scale);
    }

    #endregion

    #region The overlay

    [Test]
    public void SwitchOn_OpensTheCallersPicture_ThenGetsOutOfTheWay()
    {
        TvSwitch tv = TvSwitch.Instance;
        int done = 0;
        tv.SwitchOn(m_Picture, () => done++);

        Assert.IsTrue(TvSwitch.IsBusy);
        Assert.Less(m_Picture.localScale.x, 0.01f, "squashed to nothing at first");

        Run(tv, 0.3f);
        Assert.AreEqual(1f, m_Picture.localScale.x, Eps, "a line across the screen");
        Assert.Less(m_Picture.localScale.y, 1f, "still opening");
        Assert.AreEqual(0, done);

        Run(tv, TvSwitchMotion.OnSeconds);
        Assert.AreEqual(Vector3.one, m_Picture.localScale, "whole again");
        Assert.AreEqual(1, done, "done once");
        Assert.IsFalse(TvSwitch.IsBusy, "out of the way - no clicks swallowed");
    }

    [Test]
    public void SwitchOff_SquashesTheCallersPicture_ThenStaysBlack()
    {
        TvSwitch tv = TvSwitch.Instance;
        int done = 0;
        tv.SwitchOff(m_Picture, () => done++);
        Assert.IsTrue(TvSwitch.IsSwitchingOff);

        Run(tv, TvSwitchMotion.OffSeconds + 0.05f);
        Assert.AreEqual(1, done);
        Assert.IsTrue(TvSwitch.IsBlack, "black until somebody switches on");
        Assert.IsFalse(TvSwitch.IsSwitchingOff);

        tv.SwitchOn(null, null);
        Assert.AreEqual(Vector3.one, m_Picture.localScale, "a picture it lets go is left whole");
    }

    [Test]
    public void SwitchOn_RightAfterOff_StaysBlackHalfASecond()
    {
        TvSwitch tv = TvSwitch.Instance;
        tv.SwitchOff(m_Picture, null);
        Run(tv, TvSwitchMotion.OffSeconds + 0.05f);
        float black = Time.unscaledTime;
        Assert.IsTrue(TvSwitch.IsBlack);

        int done = 0;
        tv.SwitchOn(m_Picture, () => done++, black + 0.1f);
        Assert.IsTrue(TvSwitch.IsBlack, "asked at once: still black");
        Assert.Less(m_Picture.localScale.x, 0.01f, "the picture waits squashed to nothing");

        tv.Step(0.05f, black + TvSwitch.BlackSeconds - 0.01f);
        Assert.IsTrue(TvSwitch.IsBlack, "a hair short of half a second: black");

        tv.Step(0.05f, black + TvSwitch.BlackSeconds);
        Assert.IsFalse(TvSwitch.IsBlack, "half a second black: it comes on");
        Assert.IsTrue(TvSwitch.IsBusy, "the picture opening");
        Assert.AreEqual(0.5f, TvSwitch.BlackSeconds, 1e-5f);

        for (int i = 0; i < 20; i++)
        {
            tv.Step(0.05f, black + 1f + i * 0.05f);
        }

        Assert.AreEqual(1, done, "and is done once it is whole");
        Assert.AreEqual(Vector3.one, m_Picture.localScale);
    }

    [Test]
    public void SwitchOn_AfterALongBlack_ComesOnAtOnce()
    {
        TvSwitch tv = TvSwitch.Instance;
        tv.HoldBlack();
        float black = Time.unscaledTime;
        tv.SwitchOn(null, null, black + 2f);

        Assert.IsFalse(TvSwitch.IsBlack, "a long load was black enough");
        Assert.IsTrue(TvSwitch.IsBusy);
    }

    [Test]
    public void SwitchOff_WithoutAPhoto_StillGoesBlack()
    {
        // Edit mode draws no frame: no photo comes, the hole closes over the live screen.
        TvSwitch tv = TvSwitch.Instance;
        int done = 0;
        tv.SwitchOff(null, () => done++);
        Run(tv, 1f);

        Assert.AreEqual(1, done);
        Assert.IsTrue(TvSwitch.IsBlack);
    }

    [Test]
    public void Black_NobodySwitchesOn_GoesOnByItself()
    {
        TvSwitch tv = TvSwitch.Instance;
        tv.HoldBlack();
        float start = Time.unscaledTime;
        tv.Step(0.1f, start + TvSwitch.AutoOnSeconds - 0.1f);
        Assert.IsTrue(TvSwitch.IsBlack, "waits a moment for the next screen");

        tv.Step(0.1f, start + TvSwitch.AutoOnSeconds + 0.1f);
        Assert.IsFalse(TvSwitch.IsBlack, "then switches on by itself");
        Assert.IsTrue(TvSwitch.IsBusy, "the picture opening");
    }

    [Test]
    public void Clear_LeavesNothingBlack()
    {
        TvSwitch tv = TvSwitch.Instance;
        tv.SwitchOff(m_Picture, null);
        tv.Clear();

        Assert.IsFalse(TvSwitch.IsBusy);
        Assert.AreEqual(Vector3.one, m_Picture.localScale);
    }

    #endregion

    private static void Run(TvSwitch tv, float seconds)
    {
        const float step = 1f / 60f;
        for (float t = 0f; t < seconds; t += step)
        {
            tv.Step(step, Time.unscaledTime);
        }
    }

    private static void AssertPicture(TvPicture expected, TvPicture actual, string message)
    {
        Assert.AreEqual(expected.Width, actual.Width, Eps, message + " (width)");
        Assert.AreEqual(expected.Height, actual.Height, Eps, message + " (height)");
        Assert.AreEqual(expected.White, actual.White, Eps, message + " (white)");
    }
}

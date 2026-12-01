using System.Linq;
using Hud;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

/**
 * The news ticker after the window changed size (#3647): the line is laid out in whole pixels
 * at the font size times the canvas scale, so its width changes with the scale. Measured once,
 * the second copy then sat inside the first (or left a gap); Refit measures again and puts the
 * copies end to end.
 */
public class NewsTickerTests
{
    private const string Line = "   Ballot box complains of back pain after a long count   +++   The supervisor's coffee machine missing   +++   Analysts: more costumes would have helped   +++";

    private GameObject m_Canvas;

    [TearDown]
    public void TearDown()
    {
        if (m_Canvas != null)
        {
            Object.DestroyImmediate(m_Canvas);
        }
    }

    private NewsTicker Build(float scale)
    {
        m_Canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
        Canvas canvas = m_Canvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.scaleFactor = scale;
        RectTransform view = HudUi.Rect("View", m_Canvas.transform);
        view.sizeDelta = new Vector2(900f, 42f);
        var ticker = view.gameObject.AddComponent<NewsTicker>();
        ticker.Build(null, 20, Color.white);
        ticker.SetContent(string.Concat(Enumerable.Repeat(Line, 3)));
        return ticker;
    }

    private Text Copy(string name) => m_Canvas.GetComponentsInChildren<Text>().First(t => t.name == name);

    private void Rescale(float scale)
    {
        m_Canvas.GetComponent<Canvas>().scaleFactor = scale;
        Canvas.ForceUpdateCanvases();
    }

    [TestCase(1f, 0.333f)]
    [TestCase(0.333f, 1f)]
    [TestCase(0.333f, 0.667f)]
    [TestCase(0.667f, 0.5f)]
    [TestCase(1f, 1.5f)]
    public void AfterAResize_TheCopiesStayEndToEnd(float measuredAt, float shownAt)
    {
        NewsTicker ticker = Build(measuredAt);
        Rescale(shownAt);
        ticker.Refit();

        float line = Copy("Copy A").preferredWidth;
        Assert.AreEqual(line, Copy("Copy B").rectTransform.anchoredPosition.x, 0.5f, "the second copy starts where the first ends: no overlap, no gap");
        Assert.AreEqual(line, Copy("Copy A").rectTransform.sizeDelta.x, 0.5f);
    }

    [Test]
    public void TheLine_IsNotAsWide_AtEveryScale()
    {
        // Why it has to measure again: the same line at two scales.
        NewsTicker ticker = Build(1f);
        float wide = Copy("Copy A").preferredWidth;
        Rescale(0.333f);
        Assert.Greater(Mathf.Abs(Copy("Copy A").preferredWidth - wide), 5f, "the whole pixels at a third of the size round differently");
    }

    [Test]
    public void WithoutAResize_NothingMoves()
    {
        NewsTicker ticker = Build(0.5f);
        RectTransform track = (RectTransform)ticker.transform.Find("Track");
        track.anchoredPosition = new Vector2(-300f, 0f);
        float second = Copy("Copy B").rectTransform.anchoredPosition.x;

        ticker.Refit();

        Assert.AreEqual(-300f, track.anchoredPosition.x, 1e-4f, "the ticker goes on where it was");
        Assert.AreEqual(second, Copy("Copy B").rectTransform.anchoredPosition.x, 1e-4f);
    }

    [Test]
    public void AfterAResize_ItStaysAtTheSamePlaceInTheLine()
    {
        NewsTicker ticker = Build(1f);
        float before = Copy("Copy B").rectTransform.anchoredPosition.x;
        ticker.Running = true;
        // A third of the way along the line.
        typeof(NewsTicker).GetField("m_X", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(ticker, -before / 3f);

        Rescale(0.333f);
        ticker.Refit();

        float after = Copy("Copy B").rectTransform.anchoredPosition.x;
        RectTransform track = (RectTransform)ticker.transform.Find("Track");
        Assert.AreEqual(-after / 3f, track.anchoredPosition.x, 0.5f, "still a third of the way along");
    }
}

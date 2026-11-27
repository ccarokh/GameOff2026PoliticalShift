using Hud;
using NUnit.Framework;
using UnityEngine;

/**
 * The picture of a video feed fills its area like a cover image (UiVideoFeed.CoverRect):
 * never stretched, never with bars, cut evenly on both sides, and the slow zoom of a still
 * stays inside the picture.
 */
public class UiVideoFeedTests
{
    private const float Tolerance = 1e-4f;

    [Test]
    public void SameAspect_ShowsTheWholePicture()
    {
        Rect rect = UiVideoFeed.CoverRect(new Vector2(1280f, 720f), new Vector2(1920f, 1080f), 1f);

        Assert.That(rect.x, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(rect.y, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(rect.width, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(rect.height, Is.EqualTo(1f).Within(Tolerance));
    }

    [Test]
    public void WiderArea_CutsTopAndBottomEvenly()
    {
        // 21:9 window, 16:9 clip: full width, less height, centred.
        Rect rect = UiVideoFeed.CoverRect(new Vector2(1280f, 720f), new Vector2(2520f, 1080f), 1f);

        Assert.That(rect.width, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(rect.height, Is.EqualTo(1920f / 2520f).Within(Tolerance));
        Assert.That(rect.y, Is.EqualTo((1f - rect.height) * 0.5f).Within(Tolerance));
    }

    [Test]
    public void TallerArea_CutsTheSidesEvenly()
    {
        // 4:3 window: full height, less width, centred.
        Rect rect = UiVideoFeed.CoverRect(new Vector2(1280f, 720f), new Vector2(1920f, 1440f), 1f);

        Assert.That(rect.height, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(rect.width, Is.EqualTo(0.75f).Within(Tolerance));
        Assert.That(rect.x, Is.EqualTo(0.125f).Within(Tolerance));
    }

    [Test]
    public void Zoom_StaysInsideThePicture()
    {
        Rect rect = UiVideoFeed.CoverRect(new Vector2(1280f, 720f), new Vector2(1920f, 1080f), 1.08f);

        Assert.That(rect.width, Is.EqualTo(1f / 1.08f).Within(Tolerance));
        Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(0f));
        Assert.That(rect.xMax, Is.LessThanOrEqualTo(1f + Tolerance));
        Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(0f));
        Assert.That(rect.yMax, Is.LessThanOrEqualTo(1f + Tolerance));
    }

    [Test]
    public void Nonsense_GivesTheWholePicture()
    {
        Rect rect = UiVideoFeed.CoverRect(Vector2.zero, new Vector2(1920f, 1080f), 1f);

        Assert.That(rect, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)));
    }
}

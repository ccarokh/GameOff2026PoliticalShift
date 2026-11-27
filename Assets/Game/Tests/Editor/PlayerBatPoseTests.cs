using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The squeaky hammer in the player's view (#3547): its big head never comes through the
/// camera during a swing, and at rest it sits whole in the upper right of the view.
/// </summary>
public class PlayerBatPoseTests
{
    // The hammer's head (Tools/CharacterModels/hammer.py): its middle 0.66 m up the handle,
    // 0.141 m round (with the band) and 0.23 m to each striking face along forward.
    private const float HeadHeight = 0.66f;
    private const float HeadRadius = 0.141f;
    private const float HeadHalfLength = 0.23f;

    // The player camera (Player.prefab): near clip plane 0.05, vertical field of view 70.
    private const float NearClip = 0.05f;
    private const float HalfFieldOfView = 35f;
    private const float Aspect = 16f / 9f;

    [Test]
    public void Swing_HeadStaysWellInFrontOfTheCamera()
    {
        for (int i = 0; i <= 40; i++)
        {
            Quaternion rotation = Quaternion.Slerp(PlayerBat.RestRotation, PlayerBat.StrikeRotation, i / 40f);
            foreach (Vector3 corner in HeadCorners())
            {
                Vector3 view = PlayerBat.HoldPosition + rotation * corner;
                Assert.That(view.z, Is.GreaterThan(NearClip + 0.25f), $"step {i}, corner {corner}");
            }
        }
    }

    [Test]
    public void Rest_HeadIsWholeInTheView()
    {
        float tanVertical = Mathf.Tan(HalfFieldOfView * Mathf.Deg2Rad);
        float tanHorizontal = tanVertical * Aspect;
        foreach (Vector3 corner in HeadCorners())
        {
            Vector3 view = PlayerBat.HoldPosition + PlayerBat.RestRotation * corner;
            Assert.That(view.y / view.z, Is.InRange(-tanVertical, tanVertical), $"vertical, corner {corner}");
            Assert.That(view.x / view.z, Is.InRange(-tanHorizontal, tanHorizontal), $"horizontal, corner {corner}");
        }
    }

    [Test]
    public void Rest_HeadSitsInTheUpperRight()
    {
        Vector3 head = PlayerBat.HoldPosition + PlayerBat.RestRotation * new Vector3(0f, HeadHeight, 0f);

        Assert.That(head.x, Is.GreaterThan(0f));
        Assert.That(head.y, Is.GreaterThan(0f));
    }

    [Test]
    public void PutAway_IsBelowTheView()
    {
        // The hammer slides in from below: put away, even its head is out of sight.
        float tanVertical = Mathf.Tan(HalfFieldOfView * Mathf.Deg2Rad);
        foreach (Vector3 corner in HeadCorners())
        {
            Vector3 view = PlayerBat.PutAwayPosition + PlayerBat.RestRotation * corner;
            Assert.That(view.y / view.z, Is.LessThan(-tanVertical), $"corner {corner}");
        }
    }

    private static Vector3[] HeadCorners()
    {
        var corners = new Vector3[8];
        int n = 0;
        foreach (float x in new[] { -HeadRadius, HeadRadius })
        {
            foreach (float y in new[] { HeadHeight - HeadRadius, HeadHeight + HeadRadius })
            {
                foreach (float z in new[] { -HeadHalfLength, HeadHalfLength })
                {
                    corners[n++] = new Vector3(x, y, z);
                }
            }
        }

        return corners;
    }
}

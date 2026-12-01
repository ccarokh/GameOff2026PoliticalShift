using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SecurityCameras;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The surveillance cameras of the game scene hang on something (#3659): the plate of every
/// holder lies flat on a wall or the ceiling, and its arm reaches from the plate to the housing.
/// </summary>
public class SecurityCameraMountTests
{
    private const string GameScenePath = "Assets/Game/Scenes/GameScene.unity";

    /// <summary>How far a plate may stand off the wall behind it (m).</summary>
    private const float Flush = 0.01f;

    /// <summary>How far an end of the arm may be from what it holds (m).</summary>
    private const float Reach = 0.05f;

    [Test]
    public void EveryCamera_HangsOnAWallOrTheCeiling()
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
        try
        {
            Physics.SyncTransforms();
            List<SecurityCamera> cameras = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SecurityCamera>(true)).ToList();
            Assert.Greater(cameras.Count, 0, "the scene has its surveillance cameras");
            var problems = new List<string>();
            foreach (SecurityCamera camera in cameras)
            {
                Transform model = camera.transform.parent;
                Transform plate = model.Find("WallPlate"), arm = model.Find("Arm"), body = model.Find("Body");
                Assert.IsNotNull(plate, $"{model.name}: a wall plate");
                Assert.IsNotNull(arm, $"{model.name}: an arm");
                Assert.IsNotNull(body, $"{model.name}: a housing");

                // From the plate's middle along its thin axis, both ways: the wall or the ceiling right behind it.
                float gap = float.PositiveInfinity;
                foreach (Vector3 direction in new[] { plate.forward, -plate.forward })
                {
                    RaycastHit hit = Physics.RaycastAll(plate.position, direction, 2f, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => !h.collider.transform.IsChildOf(model)).OrderBy(h => h.distance).FirstOrDefault();
                    if (hit.collider != null)
                        gap = Mathf.Min(gap, hit.distance - plate.lossyScale.z * 0.5f);
                }

                if (gap > Flush)
                    problems.Add($"{model.name}: its plate stands {gap:F3} m off the nearest wall or ceiling");

                // The arm from the plate to the back of the housing.
                Vector3 a = arm.TransformPoint(new Vector3(0f, 0f, -0.5f)), b = arm.TransformPoint(new Vector3(0f, 0f, 0.5f));
                Vector3 back = body.TransformPoint(new Vector3(0f, 0f, -0.5f));
                float toPlate = Mathf.Min(Vector3.Distance(a, plate.position), Vector3.Distance(b, plate.position));
                float toBody = Mathf.Min(Vector3.Distance(a, back), Vector3.Distance(b, back));
                if (toPlate > Reach + plate.lossyScale.x * 0.5f || toBody > Reach + body.lossyScale.x * 0.5f)
                    problems.Add($"{model.name}: its arm doesn't reach plate ({toPlate:F3}) and housing ({toBody:F3})");
            }

            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}

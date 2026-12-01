using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// The NPC review in the editor menu (#3654): open its scene, and evaluate the verdicts -
    /// per kind of figure, which parts, colours and pairs go badly together and which go well.
    /// The evaluation is written next to the verdicts (Recordings/npc-review/report.md) and
    /// shown in the console.
    /// </summary>
    public static class NpcReviewMenu
    {
        public const string ScenePath = "Assets/Components/CharacterGenerator/Scenes/NpcReview.unity";

        /// <summary>Features seen fewer times are left out of the evaluation.</summary>
        public const int MinCount = 3;

        [MenuItem("Tools/Political Shift/NPC Review/Open Review Scene")]
        public static void OpenScene()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Tools/Political Shift/NPC Review/Evaluate Verdicts")]
        public static void Evaluate()
        {
            string path = NpcReviewLog.DefaultPath;
            if (!File.Exists(path))
            {
                EditorUtility.DisplayDialog("NPC Review", $"No verdicts yet:\n{path}", "OK");
                return;
            }

            string report = WriteReport(path, out string reportPath);
            Debug.Log($"[NPC Review] Evaluation written to {reportPath}\n\n{report}");
            EditorUtility.RevealInFinder(reportPath);
        }

        /// <summary>Evaluates the verdicts in <paramref name="path"/> and writes report.md next to them.</summary>
        public static string WriteReport(string path, out string reportPath)
        {
            var lines = NpcReviewLog.Read(path, out int broken);
            string report = NpcReviewAnalysis.Report(NpcReviewLog.Effective(lines), path, broken, MinCount);
            reportPath = Path.Combine(Path.GetDirectoryName(path) ?? ".", "report.md");
            File.WriteAllText(reportPath, report);
            return report;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// Runs the clipping check (#3657) from the editor menu or in batch mode:
    ///     Unity -batchmode -projectPath . -executeMethod PoliticalShift.Characters.ClipCheckMenu.RunBatch
    ///           [-clipCount 1000] [-clipFirstSeed 1] [-clipRandom] [-clipOut Recordings/clip-check]
    /// Builds the figures - four in five voters, one in five election helpers - measures them
    /// (ClipCheck), renders the faces of the worst seeds of every pair that clips, compares the
    /// seeds of every ratings file in Recordings/ (the NPC review's and the ones handed round)
    /// and writes report.md, results.jsonl and tiles/ to Recordings/clip-check/.
    /// </summary>
    public static class ClipCheckMenu
    {
        public const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";
        private const int TileSize = 256;
        private const int TilesPerPair = 6;

        [MenuItem("Tools/Political Shift/NPC Review/Clip Check (1000 Figures)")]
        public static void RunFromMenu()
        {
            string report = Run(1000, 1, false, DefaultFolder, true);
            UnityEngine.Debug.Log($"[Clip check] {report}");
            EditorUtility.RevealInFinder(Path.Combine(DefaultFolder, "report.md"));
        }

        /// <summary>For -executeMethod: the arguments above, then quits.</summary>
        public static void RunBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            string Arg(string name) => Array.IndexOf(args, name) is int i && i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            int count = int.TryParse(Arg("-clipCount"), out int n) ? n : 1000;
            int first = int.TryParse(Arg("-clipFirstSeed"), out int s) ? s : 1;
            string folder = Arg("-clipOut") ?? DefaultFolder;
            int exit = 0;
            try
            {
                UnityEngine.Debug.Log($"[Clip check] {Run(count, first, args.Contains("-clipRandom"), folder, true)}");
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogError($"[Clip check] failed: {exception}");
                exit = 1;
            }

            EditorApplication.Exit(exit);
        }

        public static string DefaultFolder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "clip-check"));

        /// <summary>Checks <paramref name="count"/> figures and writes the report to <paramref name="folder"/>; gives a one-line summary.</summary>
        public static string Run(int count, int firstSeed, bool random, string folder, bool tiles, bool compareRatings = true)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            var watch = Stopwatch.StartNew();
            var seeds = new System.Random(firstSeed);
            var results = new List<ClipResult>(count);
            int helpers = count / 5;
            for (int i = 0; i < count; i++)
            {
                string kind = i < count - helpers ? ClipCheck.Voter : ClipCheck.Helper;
                int seed = random ? seeds.Next(1, int.MaxValue) : firstSeed + i;
                results.Add(ClipCheck.Measure(catalog, ClipCheck.Genome(catalog, kind, seed), kind));
            }

            double measuring = watch.Elapsed.TotalSeconds;
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, "results.jsonl"), results.Select(r => r.ToJson()));

            var images = new Dictionary<string, (string image, int[] seeds)>();
            if (tiles)
            {
                string tileFolder = Path.Combine(folder, "tiles");
                Directory.CreateDirectory(tileFolder);
                foreach (var (id, _) in ClipCheck.Pairs)
                {
                    ClipResult[] worst = results.Where(r => r.ClipsIn(id)).OrderByDescending(r => r.Metric(id).value).Take(TilesPerPair).ToArray();
                    if (worst.Length == 0)
                        continue;
                    string file = $"{id}.png";
                    RenderSheet(catalog, worst, id, Path.Combine(tileFolder, file));
                    images[id] = ($"tiles/{file}", worst.Select(r => r.seed).ToArray());
                }
            }

            var ratings = new List<(string, List<NpcReviewRecord>, Dictionary<int, ClipResult>)>();
            foreach (string file in compareRatings ? RatingsFiles() : Enumerable.Empty<string>())
            {
                List<NpcReviewRecord> verdicts = NpcReviewLog.ReadEffective(file).Where(v => v.Kind != NpcReviewKind.Guard).ToList();
                if (verdicts.Count == 0)
                    continue;
                var checks = new Dictionary<int, ClipResult>();
                foreach (NpcReviewRecord verdict in verdicts)
                {
                    string kind = verdict.Kind == NpcReviewKind.Helper ? ClipCheck.Helper : ClipCheck.Voter;
                    if (!checks.ContainsKey(verdict.seed))
                        checks[verdict.seed] = ClipCheck.Measure(catalog, ClipCheck.Genome(catalog, kind, verdict.seed), kind);
                }

                ratings.Add((Path.GetFileName(file), verdicts, checks));
            }

            double seconds = watch.Elapsed.TotalSeconds;
            string run = string.Format(CultureInfo.InvariantCulture,
                "{0} Figuren ({1} Wähler, {2} Wahlhelfer), Seeds {3}, gemessen in {4:0.0} s ({5:0.0} ms je Figur), mit Bildern und Abgleich {6:0.0} s.",
                count, count - helpers, helpers, random ? $"zufällig (Startwert {firstSeed})" : $"{firstSeed} bis {firstSeed + count - 1}",
                measuring, measuring * 1000.0 / Math.Max(1, count), seconds);
            string markdown = ClipReport.Markdown(results, run, images, ratings);
            File.WriteAllText(Path.Combine(folder, "report.md"), markdown);
            int clipping = results.Count(r => r.Clips);
            return $"{clipping} of {results.Count} figures clip somewhere; {seconds:0.0} s; report in {folder}";
        }

        /// <summary>The ratings files in Recordings/: the NPC review's and every "… ratings.jsonl" next to it.</summary>
        private static IEnumerable<string> RatingsFiles()
        {
            string recordings = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings"));
            var files = new List<string>();
            if (File.Exists(NpcReviewLog.DefaultPath))
                files.Add(NpcReviewLog.DefaultPath);
            if (Directory.Exists(recordings))
                files.AddRange(Directory.GetFiles(recordings, "*ratings*.jsonl", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.Ordinal));
            return files;
        }

        /// <summary>
        /// The faces of <paramref name="results"/> side by side in one image - for a costume or an
        /// outfit the whole figure half from the side, in the pose where the body came out furthest.
        /// </summary>
        private static void RenderSheet(CharacterPartCatalog catalog, ClipResult[] results, string pair, string path)
        {
            bool wholeBody = pair.EndsWith("_body", StringComparison.Ordinal);
            var sheet = new Texture2D(TileSize * results.Length, TileSize, TextureFormat.RGB24, false);
            var target = new RenderTexture(TileSize, TileSize, 24);
            var tile = new Texture2D(TileSize, TileSize, TextureFormat.RGB24, false);
            var stage = new GameObject("Clip check stage");
            stage.transform.position = new Vector3(0f, -500f, 0f);
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(stage.transform, false);
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.transform.rotation = Quaternion.Euler(30f, 160f, 0f);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(stage.transform, false);
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.36f, 0.38f, 0.42f);
            camera.fieldOfView = 30f;
            camera.nearClipPlane = 0.05f;
            camera.targetTexture = target;
            try
            {
                for (int i = 0; i < results.Length; i++)
                {
                    ClipResult result = results[i];
                    CharacterGenome genome = ClipCheck.Genome(catalog, result.kind, result.seed);
                    var figure = new GameObject($"Figure {result.seed}");
                    figure.transform.SetParent(stage.transform, false);
                    var appearance = figure.AddComponent<CharacterAppearance>();
                    appearance.Initialize(catalog, result.seed);
                    appearance.Apply(genome);
                    if (wholeBody)
                        ClipCheck.Pose(appearance, result.Metric(pair)?.detail);
                    Transform visual = figure.transform.Find("Visual");
                    HumanLook look = genome.Human;
                    Vector3 aim = wholeBody
                        ? visual.TransformPoint(new Vector3(0f, 1.2f, 0f))
                        : visual.TransformPoint(new Vector3(0f, (look.EyesBottom + look.EyesTop) * 0.5f + look.LegLift - 0.12f, 0.4f));
                    float distance = wholeBody ? 7f : 2.4f;
                    Vector3 from = wholeBody ? new Vector3(0.75f, 0.1f, 0.65f).normalized : Vector3.forward;
                    camera.transform.position = aim + from * distance;
                    camera.transform.LookAt(aim);
                    camera.Render();
                    RenderTexture.active = target;
                    tile.ReadPixels(new Rect(0, 0, TileSize, TileSize), 0, 0);
                    tile.Apply();
                    RenderTexture.active = null;
                    sheet.SetPixels(i * TileSize, 0, TileSize, TileSize, tile.GetPixels());
                    UnityEngine.Object.DestroyImmediate(figure);
                }

                sheet.Apply();
                File.WriteAllBytes(path, sheet.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(stage);
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(tile);
                UnityEngine.Object.DestroyImmediate(sheet);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PoliticalShift.Characters.Tests
{
    /// <summary>
    /// The NPC review (#3654): a seed gives the same figure again, every verdict is in the file
    /// right after the click and stays there - through an aborted session, over several
    /// sessions, with corrections appended instead of rewritten - and the evaluation finds the
    /// parts and pairs that are rejected most.
    /// </summary>
    public class NpcReviewTests
    {
        private const string CatalogPath = "Assets/Components/CharacterGenerator/Data/VoterPartCatalog.asset";
        private static readonly DateTime Time = new(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

        private string m_Folder;
        private string m_Path;
        private CharacterPartCatalog m_Catalog;

        [SetUp]
        public void SetUp()
        {
            m_Folder = Path.Combine(Path.GetTempPath(), "NpcReviewTests-" + Guid.NewGuid().ToString("N"));
            m_Path = Path.Combine(m_Folder, "npc-review", "ratings.jsonl");
            m_Catalog = AssetDatabase.LoadAssetAtPath<CharacterPartCatalog>(CatalogPath);
            Assert.IsNotNull(m_Catalog, CatalogPath);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(m_Folder))
                Directory.Delete(m_Folder, true);
        }

        private NpcReviewRecord Verdict(int seed, bool ok, string session, int index, bool correction = false) =>
            NpcReviewRecord.Create(m_Catalog, CharacterGenome.Generate(m_Catalog, seed), ok, session, index, correction, Time);

        [Test]
        public void TheSeed_GivesTheSameFigureAgain_AsTheLineDescribesIt()
        {
            foreach (int seed in new[] { 1, 42, 77031, 123456789, int.MaxValue - 1 })
            {
                string line = Verdict(seed, false, "s", 0).ToJson();

                // Read back, rolled again from the seed alone: the same line.
                NpcReviewRecord read = NpcReviewRecord.FromJson(line);
                Assert.IsNotNull(read, line);
                Assert.AreEqual(seed, read.seed);
                Assert.AreEqual(line, Verdict(read.seed, read.IsOk, read.session, read.index).ToJson(), $"seed {seed}");
            }
        }

        [Test]
        public void TheLine_NamesThePartAndColourOfEverySlot_AndTheLook()
        {
            NpcReviewRecord record = Verdict(77031, true, "s", 0);
            CharacterGenome genome = CharacterGenome.Generate(m_Catalog, 77031);
            Assert.AreEqual(CharacterPartCatalog.Slots.Length, record.parts.Length);
            foreach (CharacterSlot slot in CharacterPartCatalog.Slots)
            {
                NpcReviewPart part = record.Part(slot);
                Assert.IsNotNull(part, slot.ToString());
                Assert.AreEqual(CharacterGenome.PartName(m_Catalog, genome, slot) ?? string.Empty, part.part, slot.ToString());
                if (part.recolored)
                    Assert.IsNotEmpty(part.color.name, slot.ToString());
            }

            Assert.AreEqual(genome.Human.Enabled, record.look.human);
            Assert.AreEqual(genome.Human.Hair.ToString(), record.look.hair);
            Assert.AreEqual(genome.Human.Outfit.ToString(), record.look.outfit);
            Assert.IsNotEmpty(record.look.skin.name);
        }

        [Test]
        public void TheColourOfAPart_IsReadBackFromItsPaletteSpot()
        {
            var blue = new PaletteColor { Hue = 0.62f, Shade = 0.5f };
            NpcReviewColor read = NpcReviewColor.FromUv(blue.ToUv());
            Assert.AreEqual(0.62f, read.hue, 0.002f);
            Assert.AreEqual(0.5f, read.shade, 0.002f);
            Assert.AreEqual("blue", read.name);
            Assert.AreEqual("black", NpcReviewColor.FromUv(new PaletteColor { Gray = true, Shade = 0.05f }.ToUv()).name);
            Assert.AreEqual("light red", NpcReviewColor.NameOf(new PaletteColor { Hue = 0.99f, Shade = 0.8f }));
            Assert.AreEqual("dark green", NpcReviewColor.NameOf(new PaletteColor { Hue = 0.33f, Shade = 0.2f }));
        }

        [Test]
        public void EveryVerdict_IsInTheFile_RightAfterTheClick()
        {
            var log = new NpcReviewLog(m_Path);
            var queue = new NpcReviewQueue(new Sequence(11, 12, 13, 14).Next);
            for (int i = 0; i < 3; i++)
            {
                int seed = queue.Seed;
                bool ok = i != 1;
                log.Append(Verdict(seed, ok, "a", queue.Index));
                queue.Rate(ok);

                // Read by someone else while the session goes on: the line is there already.
                List<NpcReviewRecord> lines = NpcReviewLog.Read(m_Path, out int broken);
                Assert.AreEqual(0, broken);
                Assert.AreEqual(i + 1, lines.Count, $"after verdict {i + 1}");
                Assert.AreEqual(seed, lines[i].seed);
                Assert.AreEqual(ok ? NpcReviewRecord.Ok : NpcReviewRecord.Rejected, lines[i].verdict);
            }

            Assert.AreEqual(3, File.ReadAllLines(m_Path).Length, "one line per verdict");
            Assert.IsTrue(File.ReadAllText(m_Path).EndsWith("\n"), "every line closed");
        }

        [Test]
        public void AnAbortedSession_KeepsWhatWasSaved_AndTheNextGoesOnAfterIt()
        {
            var first = new NpcReviewLog(m_Path);
            first.Append(Verdict(21, true, "a", 0));
            first.Append(Verdict(22, false, "a", 1));
            byte[] saved = File.ReadAllBytes(m_Path);

            // The editor dies while writing the third line: half of it is on the disk, no line break.
            string third = Verdict(23, true, "a", 2).ToJson();
            File.AppendAllText(m_Path, third.Substring(0, third.Length / 2));

            // The next session (nothing of the first one is left but the file) appends to it.
            var next = new NpcReviewLog(m_Path);
            next.Append(Verdict(31, false, "b", 0));

            CollectionAssert.AreEqual(saved, File.ReadAllBytes(m_Path).Take(saved.Length).ToArray(), "the saved lines stay as they were");
            List<NpcReviewRecord> lines = NpcReviewLog.Read(m_Path, out int broken);
            Assert.AreEqual(1, broken, "only the line cut short is lost");
            CollectionAssert.AreEqual(new[] { 21, 22, 31 }, lines.Select(l => l.seed).ToArray());
        }

        [Test]
        public void TwoSessions_AppendToTheSameFile()
        {
            var first = new NpcReviewLog(m_Path);
            first.Append(Verdict(41, true, "a", 0));
            first.Append(Verdict(42, false, "a", 1));
            byte[] firstSession = File.ReadAllBytes(m_Path);

            var second = new NpcReviewLog(m_Path);
            second.Append(Verdict(43, false, "b", 0));
            second.Append(Verdict(44, true, "b", 1));

            CollectionAssert.AreEqual(firstSession, File.ReadAllBytes(m_Path).Take(firstSession.Length).ToArray(), "never rewritten");
            List<NpcReviewRecord> verdicts = NpcReviewLog.ReadEffective(m_Path);
            CollectionAssert.AreEqual(new[] { 41, 42, 43, 44 }, verdicts.Select(v => v.seed).ToArray());
            CollectionAssert.AreEqual(new[] { "a", "a", "b", "b" }, verdicts.Select(v => v.session).ToArray());
        }

        [Test]
        public void GoingBack_CorrectsTheVerdict_WithALineOfItsOwn()
        {
            var log = new NpcReviewLog(m_Path);
            var queue = new NpcReviewQueue(new Sequence(51, 52, 53, 54).Next);

            void Rate(bool ok)
            {
                log.Append(Verdict(queue.Seed, ok, "a", queue.Index, queue.Verdict != null));
                queue.Rate(ok);
            }

            Rate(true);
            Rate(true);
            Assert.AreEqual(53, queue.Seed, "a new figure after every verdict");
            byte[] before = File.ReadAllBytes(m_Path);

            Assert.IsTrue(queue.Back());
            Assert.AreEqual(52, queue.Seed, "back to the figure before");
            Assert.AreEqual(NpcReviewRecord.Ok, queue.Verdict, "with the verdict it had");
            Rate(false);
            Assert.AreEqual(53, queue.Seed, "after the correction on with the newest figure");
            Assert.IsFalse(queue.IsRevisit);

            CollectionAssert.AreEqual(before, File.ReadAllBytes(m_Path).Take(before.Length).ToArray(), "the corrected line stays, a new one is appended");
            List<NpcReviewRecord> lines = NpcReviewLog.Read(m_Path, out _);
            Assert.AreEqual(3, lines.Count);
            Assert.IsTrue(lines[2].correction);
            Assert.AreEqual(1, lines[2].index);

            List<NpcReviewRecord> verdicts = NpcReviewLog.Effective(lines);
            Assert.AreEqual(2, verdicts.Count, "one verdict per figure");
            Assert.AreEqual(52, verdicts[1].seed);
            Assert.AreEqual(NpcReviewRecord.Rejected, verdicts[1].verdict, "the correction counts");
            Assert.AreEqual(1, queue.OkCount);
            Assert.AreEqual(1, queue.RejectedCount);

            // The evaluation counts the corrected verdict, not both.
            NpcReviewAnalysis.Result result = NpcReviewAnalysis.Analyse(verdicts, 1);
            Assert.AreEqual(2, result.Count);
            Assert.AreEqual(1, result.Rejected);
        }

        [Test]
        public void Skipping_LeavesNoLine_AndBackOverItRatesItFresh()
        {
            var queue = new NpcReviewQueue(new Sequence(61, 62, 63).Next);
            queue.Skip();
            Assert.AreEqual(62, queue.Seed);
            Assert.IsTrue(queue.Back());
            Assert.AreEqual(61, queue.Seed);
            Assert.IsNull(queue.Verdict, "skipped: no verdict yet");
            var (seed, index, correction) = queue.Rate(false);
            Assert.AreEqual((61, 0, false), (seed, index, correction));
            Assert.AreEqual(62, queue.Seed, "on with the newest figure");
            Assert.IsFalse(new NpcReviewQueue(new Sequence(1).Next).Back(), "nothing before the first");
        }

        [Test]
        public void TheEvaluation_ListsTheMostRejectedParts_AndPairs()
        {
            var verdicts = new List<NpcReviewRecord>();
            int index = 0;

            void Add(string hat, string glasses, bool ok)
            {
                // One seed for all: the rest of the figure is the same, only hat and glasses differ.
                NpcReviewRecord record = Verdict(1000, ok, "a", index++);
                record.Part(CharacterSlot.Headwear).part = hat;
                record.Part(CharacterSlot.Eyewear).part = glasses;
                verdicts.Add(record);
            }

            // Hat and glasses each fine on their own - together always rejected.
            for (int i = 0; i < 3; i++)
            {
                Add("Hat_Tall", "Glasses_Round", false);
                Add("Hat_Tall", string.Empty, true);
                Add(string.Empty, "Glasses_Round", true);
                Add(string.Empty, string.Empty, true);
            }

            NpcReviewAnalysis.Result result = NpcReviewAnalysis.Analyse(verdicts, 3);
            Assert.AreEqual(12, result.Count);
            Assert.AreEqual(3, result.Rejected);

            NpcReviewAnalysis.Stat pair = result.Pairs.First(p => p.Feature == "Eyewear: Glasses_Round + Headwear: Hat_Tall");
            Assert.AreEqual((3, 3), (pair.Rejected, pair.Count));
            Assert.AreEqual(1f, result.Pairs[0].Rate, "the pair that is always rejected on top");
            NpcReviewAnalysis.Stat hat = result.Items.First(s => s.Feature == "Headwear: Hat_Tall");
            Assert.AreEqual((3, 6), (hat.Rejected, hat.Count));
            Assert.IsFalse(result.Items.Any(s => s.Feature == "Headwear: none" && s.Rejected > 0));

            // Goes well (the list asked for after #3654): never rejected, where the average is a quarter.
            List<NpcReviewAnalysis.Stat> good = NpcReviewAnalysis.Good(result.Items, result.Rate);
            NpcReviewAnalysis.Stat noHat = good.First(s => s.Feature == "Headwear: none");
            Assert.AreEqual((0, 6, 1f), (noHat.Rejected, noHat.Count, noHat.OkRate));
            Assert.IsFalse(good.Any(s => s.Feature == "Headwear: Hat_Tall"), "rejected half the time: not good");
            Assert.IsTrue(NpcReviewAnalysis.Good(result.Pairs, result.Rate).Any(s => s.Feature == "Eyewear: none + Headwear: Hat_Tall"),
                "the hat without the glasses goes well");
            Assert.IsFalse(NpcReviewAnalysis.Bad(result.Items, result.Rate).Any(s => s.Feature == "Headwear: none"));

            string report = NpcReviewAnalysis.Report(verdicts, "ratings.jsonl", 0, 3);
            StringAssert.Contains("Bewertete Figuren: 12 – OK: 9 (75 %), abgelehnt: 3 (25 %)", report);
            int bad = report.IndexOf("### Passt schlecht", StringComparison.Ordinal);
            int well = report.IndexOf("### Passt gut", StringComparison.Ordinal);
            Assert.That(bad, Is.GreaterThan(0).And.LessThan(well), "both lists, the bad one first");
            StringAssert.Contains("| Eyewear: Glasses_Round + Headwear: Hat_Tall | 3 | 0 % (0) | 100 % (3) | 0 % |", report.Substring(bad, well - bad));
            StringAssert.Contains("| Headwear: none | 6 | 100 % (6) | 0 % (0) |", report.Substring(well));
        }

        [Test]
        public void TheEvaluation_PutsNumbersInClasses_AndSetsThemAgainstTheRest()
        {
            // A hat over high eyes: rejected; the hat over low eyes and high eyes without a hat: fine (#3657).
            var verdicts = new List<NpcReviewRecord>();
            int index = 0;

            void Add(string hat, float eyeOffset, bool ok)
            {
                NpcReviewRecord record = Verdict(1000, ok, "a", index++);
                record.Part(CharacterSlot.Headwear).part = hat;
                record.Part(CharacterSlot.Eyes).offsetY = eyeOffset;
                verdicts.Add(record);
            }

            for (int i = 0; i < 4; i++)
            {
                Add("Cap", 0.02f, false);
                Add("Cap", -0.03f, true);
                Add(string.Empty, 0.02f, true);
            }

            NpcReviewAnalysis.Result result = NpcReviewAnalysis.Analyse(verdicts, 3);
            NpcReviewAnalysis.Stat pair = result.Pairs.First(s => s.Feature == "Augenversatz: hoch + Headwear: Cap");
            Assert.AreEqual((4, 4), (pair.Rejected, pair.Count));
            Assert.AreEqual(0f, pair.OutsideRate, "without the pair nothing was rejected");
            NpcReviewAnalysis.Stat high = result.Items.First(s => s.Feature == "Augenversatz: hoch");
            Assert.AreEqual((4, 8), (high.Rejected, high.Count), "high eyes alone: half");
            Assert.IsTrue(result.Items.Any(s => s.Feature == "Augenversatz: tief"));

            string report = NpcReviewAnalysis.Report(verdicts, "ratings.jsonl", 0, 3);
            StringAssert.Contains("| Augenversatz: hoch + Headwear: Cap | 4 | 0 % (0) | 100 % (4) | 0 % |", report);
            StringAssert.Contains("Abgelehnt ohne das Merkmal", report);
        }

        [Test]
        public void TheScene_SaysWhatTheButtonsDo_AndConfirmsEveryVerdict()
        {
            // Every button with what it does.
            string help = NpcReviewOverlay.Help;
            StringAssert.Contains("Linksklick: OK</color></size>\nwird gespeichert, nächste Figur", help);
            StringAssert.Contains("Rechtsklick: Abgelehnt</color></size>\nwird gespeichert, nächste Figur", help);
            StringAssert.Contains("Backspace:</color> zurück zur vorigen Figur, um ihr Urteil zu korrigieren", help);
            StringAssert.Contains("Der neue Klick ersetzt das alte Urteil", help);
            StringAssert.Contains("Leertaste:</color> überspringen, ohne Urteil", help);
            StringAssert.Contains("P:</color> Drehen an/aus", help);

            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Art/Fonts/BarlowCondensed-Bold.ttf");
            var go = new GameObject("Overlay test");
            try
            {
                var overlay = new NpcReviewOverlay(go.transform, font);
                Assert.IsNull(overlay.Feedback, "nothing before a verdict");

                overlay.ShowVerdict(true, false, 10f);
                Assert.AreEqual("✓ OK gespeichert", overlay.Feedback);
                overlay.Tick(10f + NpcReviewOverlay.FeedbackSeconds * 0.9f);
                Assert.IsNotNull(overlay.Feedback, "stays about a second");
                overlay.Tick(10f + NpcReviewOverlay.FeedbackSeconds);
                Assert.IsNull(overlay.Feedback, "then goes");

                overlay.ShowVerdict(false, false, 20f);
                Assert.AreEqual("✗ Abgelehnt gespeichert", overlay.Feedback);
                overlay.ShowVerdict(true, true, 21f);
                Assert.AreEqual("✓ Korrigiert: OK gespeichert", overlay.Feedback, "a new verdict replaces the last at once");

                // Back to an earlier figure: plainly a correction, with its verdict so far.
                Assert.IsNull(overlay.Correction);
                overlay.ShowCorrection(NpcReviewRecord.Rejected);
                Assert.AreEqual("Korrektur: vorher Abgelehnt – neu bewerten mit Links/Rechts", overlay.Correction);
                overlay.ShowCorrection(null);
                Assert.IsNull(overlay.Correction, "gone with the newest figure");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }

            // Unity's built-in font has no ✓ and ✗: without a font of ours, words only.
            Assert.AreEqual("Abgelehnt gespeichert", NpcReviewOverlay.VerdictText(false, false, false));
        }

        private const string Prefabs = "Assets/Components/CharacterGenerator/Prefabs/";

        private static NpcReviewHelperStyle Shirt() => new()
        {
            Colour = new PaletteColor { Hue = 0.12f, Shade = 0.56f },
            LongSleeves = true,
            Lettering = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Helper_Shirt_ILikeHelping.prefab"),
        };

        [Test]
        public void SeedAndKind_GiveTheSameFigure_AsTheGameDressesIt()
        {
            foreach (int seed in new[] { 7, 42, 77031 })
            {
                foreach (NpcReviewKind kind in NpcReviewKinds.All)
                {
                    string once = NpcReviewRecord.Describe(m_Catalog, NpcReviewKinds.Genome(m_Catalog, kind, seed, Shirt())).ToJson();
                    string again = NpcReviewRecord.Describe(m_Catalog, NpcReviewKinds.Genome(m_Catalog, kind, seed, Shirt())).ToJson();
                    Assert.AreEqual(once, again, $"{kind} {seed}");
                }

                // The same look the game's own builders make: HelperShirt and GuardOutfit.
                Assert.AreEqual(Describe(NpcReviewKinds.Genome(m_Catalog, NpcReviewKind.Helper, seed, Shirt())), Describe(BuiltHelper(seed)), $"helper {seed}");
                Assert.AreEqual(Describe(NpcReviewKinds.Genome(m_Catalog, NpcReviewKind.Guard, seed, null)), Describe(BuiltGuard(seed)), $"guard {seed}");

                NpcReviewLook helper = NpcReviewRecord.Describe(m_Catalog, NpcReviewKinds.Genome(m_Catalog, NpcReviewKind.Helper, seed, Shirt())).look;
                NpcReviewLook guard = NpcReviewRecord.Describe(m_Catalog, NpcReviewKinds.Genome(m_Catalog, NpcReviewKind.Guard, seed, null)).look;
                Assert.AreEqual(0.12f, helper.shirt.hue, 1e-4f, "the helper in his shirt");
                Assert.IsTrue(helper.longSleeves);
                Assert.IsTrue(guard.shirt.gray && guard.capped, "the guard in uniform, his cap on");
            }

            Assert.AreEqual(NpcReviewKinds.StyleFor(77031, 3), NpcReviewKinds.StyleFor(77031, 3), "a seed keeps its shirt");
            Assert.AreEqual(-1, NpcReviewKinds.StyleFor(5, 0));
        }

        private string Describe(CharacterGenome genome) => NpcReviewRecord.Describe(m_Catalog, genome).ToJson();

        private CharacterGenome BuiltHelper(int seed)
        {
            var go = new GameObject("helper");
            try
            {
                var appearance = go.AddComponent<CharacterAppearance>();
                appearance.Initialize(m_Catalog, seed);
                NpcReviewHelperStyle shirt = Shirt();
                var helper = go.AddComponent<HelperShirt>();
                helper.Initialize(shirt.Colour, shirt.LongSleeves, shirt.Lettering);
                helper.Build();
                return appearance.Genome;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private CharacterGenome BuiltGuard(int seed)
        {
            var go = new GameObject("guard");
            try
            {
                var appearance = go.AddComponent<CharacterAppearance>();
                var guard = go.AddComponent<GuardOutfit>();
                guard.Initialize(m_Catalog, seed, null, null, null, null);
                guard.Build();
                return appearance.Genome;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheKind_IsSaved_AndALineWithoutOne_IsAVoter()
        {
            var log = new NpcReviewLog(m_Path);
            CharacterGenome genome = NpcReviewKinds.Genome(m_Catalog, NpcReviewKind.Helper, 42, Shirt());
            log.Append(NpcReviewRecord.Create(m_Catalog, genome, true, "a", 0, false, Time, NpcReviewKind.Helper, 1, "ILikeHelping"));
            log.Append(Verdict(43, false, "a", 1));

            List<NpcReviewRecord> lines = NpcReviewLog.Read(m_Path, out _);
            Assert.AreEqual(NpcReviewKind.Helper, lines[0].Kind);
            Assert.AreEqual(("helper", 1, "ILikeHelping"), (lines[0].kind, lines[0].style, lines[0].styleName));
            Assert.AreEqual(NpcReviewKind.Voter, lines[1].Kind);

            // A line from before the kinds came: no "kind" in it.
            string old = Verdict(44, true, "old", 0).ToJson().Replace("\"kind\":\"voter\",", string.Empty);
            StringAssert.DoesNotContain("\"kind\"", old);
            NpcReviewRecord read = NpcReviewRecord.FromJson(old);
            Assert.IsNotNull(read);
            Assert.AreEqual(NpcReviewKind.Voter, read.Kind);
        }

        [Test]
        public void Tab_SwitchesTheKind_OfTheNewFigures()
        {
            var queue = new NpcReviewQueue(new Sequence(71, 72, 73, 74).Next);
            Assert.AreEqual(NpcReviewKind.Voter, queue.FigureKind);
            queue.Rate(true);

            // The newest figure has no verdict yet: the same seed, now as a helper.
            queue.SetKind(NpcReviewKind.Helper);
            Assert.AreEqual((72, NpcReviewKind.Helper), (queue.Seed, queue.FigureKind));
            queue.Rate(false);
            Assert.AreEqual((73, NpcReviewKind.Helper), (queue.Seed, queue.FigureKind), "new figures are helpers");

            Assert.IsTrue(queue.Back());
            Assert.IsTrue(queue.Back());
            Assert.AreEqual((71, NpcReviewKind.Voter), (queue.Seed, queue.FigureKind), "a rated figure keeps its kind");
            queue.SetKind(NpcReviewKind.Guard);
            Assert.AreEqual((73, NpcReviewKind.Guard), (queue.Seed, queue.FigureKind), "Tab goes on with the newest figure");
            Assert.AreEqual(NpcReviewKind.Voter, NpcReviewKinds.Next(NpcReviewKind.Guard), "round");
        }

        [Test]
        public void TheEvaluation_KeepsTheKindsApart()
        {
            var verdicts = new List<NpcReviewRecord>();
            for (int i = 0; i < 4; i++)
                verdicts.Add(Verdict(1000, i > 0, "a", i));

            // Helpers: one slogan always rejected, the other always ok.
            CharacterGenome helper = NpcReviewKinds.Genome(m_Catalog, NpcReviewKind.Helper, 1000, Shirt());
            for (int i = 0; i < 6; i++)
            {
                bool countOnMe = i >= 3;
                verdicts.Add(NpcReviewRecord.Create(m_Catalog, helper, countOnMe, "a", 10 + i, false, Time, NpcReviewKind.Helper,
                    countOnMe ? 0 : 1, countOnMe ? "CountOnMe" : "ILikeHelping"));
            }

            string report = NpcReviewAnalysis.Report(verdicts, "ratings.jsonl", 0, 3);
            int voters = report.IndexOf("## Wähler: 4 Figuren – OK 75 %, abgelehnt 25 %", StringComparison.Ordinal);
            int helpers = report.IndexOf("## Wahlhelfer: 6 Figuren – OK 50 %, abgelehnt 50 %", StringComparison.Ordinal);
            Assert.That(voters, Is.GreaterThan(0), report);
            Assert.That(helpers, Is.GreaterThan(voters), report);
            StringAssert.DoesNotContain("## Wache", report, "no guard rated, no guard list");
            StringAssert.DoesNotContain("Schriftzug", report.Substring(voters, helpers - voters), "the helpers' slogan only with the helpers");

            string helperPart = report.Substring(helpers);
            int good = helperPart.IndexOf("### Passt gut", StringComparison.Ordinal);
            StringAssert.Contains("| Schriftzug: ILikeHelping | 3 | 0 % (0) | 100 % (3) |", helperPart.Substring(0, good));
            StringAssert.Contains("| Schriftzug: CountOnMe | 3 | 100 % (3) | 0 % (0) |", helperPart.Substring(good));
        }

        [Test]
        public void TheLogFile_IsInRecordings_NotInTempLibraryOrACache()
        {
            string path = NpcReviewLog.DefaultPath.Replace('\\', '/');
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/');
            Assert.AreEqual(project + "/Recordings/npc-review/ratings.jsonl", path);
        }

        [Test]
        public void TheScene_IsThere_WithTheRealCatalog_AndNotInTheBuild()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(NpcReviewMenu.ScenePath), NpcReviewMenu.ScenePath);
            string[] uses = AssetDatabase.GetDependencies(NpcReviewMenu.ScenePath, false);
            CollectionAssert.Contains(uses, CatalogPath, "the voters' catalog");
            CollectionAssert.Contains(uses, "Assets/Components/CharacterGenerator/Scripts/Review/NpcReviewStage.cs");
            CollectionAssert.Contains(uses, "Assets/Game/Art/Fonts/BarlowCondensed-Bold.ttf", "the overlay's font, which falls back on ✓ and ✗");
            foreach (string gear in new[] { "Guard_Cap", "Guard_Badge", "Guard_Radio", "Guard_Belt" })
                CollectionAssert.Contains(uses, Prefabs + gear + ".prefab", "the guard's gear");
            Assert.AreEqual(3, uses.Count(u => u.StartsWith(Prefabs + "Helper_Shirt_")), "the three helper shirts of the game");
            CollectionAssert.DoesNotContain(EditorBuildSettings.scenes.Select(s => s.path).ToArray(), NpcReviewMenu.ScenePath, "for the team only");
        }

        /// <summary>Hands out fixed seeds in order, for the queue.</summary>
        private class Sequence
        {
            private readonly int[] m_Seeds;
            private int m_Next;

            public Sequence(params int[] seeds) => m_Seeds = seeds;

            public int Next() => m_Seeds[m_Next++];
        }
    }
}

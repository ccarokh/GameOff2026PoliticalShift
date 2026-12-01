using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// The report of the clipping check (#3657), in German for the team: how many figures
    /// clip, per pair, and in which combinations - every feature and every pair of features
    /// with the rate among the figures that have it against the rate among those that don't,
    /// so a combination that clips stands out (the hat with high eyes, the cyclops with a low
    /// eye). Numbers (body width, eye scale, ...) go into thirds of the run first.
    /// </summary>
    public static class ClipReport
    {
        /// <summary>A feature or a pair of features and how often the figures that have it clip.</summary>
        public class Combination
        {
            public string Name;
            public int Count;
            public int Clipping;
            public float Inside;
            public float Outside;

            public float Difference => Inside - Outside;
        }

        /// <summary>The numbers that go into thirds, with their name in the report.</summary>
        private static readonly (string key, string label)[] Thirds =
        {
            ("width", "Breite"),
            ("height", "Größe"),
            ("eyeScale", "Augenskalierung"),
            ("noseSize", "Nasengröße"),
            ("eyeNoseGap", "Abstand Augen–Nase"),
            ("hatScale", "Skalierung Kopfbedeckung"),
        };

        /// <summary>The features of every figure: its words, and its numbers put into thirds of <paramref name="results"/>.</summary>
        public static List<Dictionary<string, string>> Features(IReadOnlyList<ClipResult> results)
        {
            var features = results.Select(r =>
            {
                var map = new Dictionary<string, string> { ["Art"] = r.kind };
                for (int i = 0; i < r.featureKeys.Count; i++)
                    map[r.featureKeys[i]] = r.featureValues[i];
                return map;
            }).ToList();

            foreach (var (key, label) in Thirds)
            {
                float[] values = results.Select(r => Value(r, key)).ToArray();
                float[] sorted = values.Where(v => !float.IsNaN(v)).OrderBy(v => v).ToArray();
                if (sorted.Length < 3)
                    continue;
                float low = sorted[sorted.Length / 3], high = sorted[sorted.Length * 2 / 3];
                if (sorted[0] >= sorted[sorted.Length - 1])
                    continue; // all the same: nothing to tell apart
                for (int i = 0; i < results.Count; i++)
                {
                    float v = values[i];
                    if (!float.IsNaN(v))
                        features[i][label] = v < low ? "unteres Drittel" : v < high ? "mittleres Drittel" : "oberes Drittel";
                }
            }

            return features;
        }

        private static float Value(ClipResult r, string key) => key switch
        {
            "eyeNoseGap" => r.Number("eyesBottom") - r.Number("noseY"),
            "hatScale" => r.Number(key) < 0f ? float.NaN : r.Number(key),
            _ => r.Number(key),
        };

        /// <summary>Every feature and every pair of features among the figures measured for <paramref name="pair"/>: rate inside against outside.</summary>
        public static List<Combination> Combinations(IReadOnlyList<ClipResult> results, string pair, bool pairs, int minCount)
        {
            List<Dictionary<string, string>> features = Features(results);
            var measured = Enumerable.Range(0, results.Count).Where(i => results[i].Metric(pair) != null).ToList();
            int total = measured.Count, totalClipping = measured.Count(i => results[i].ClipsIn(pair));
            var counts = new Dictionary<string, (int count, int clipping)>();
            foreach (int i in measured)
            {
                bool clips = results[i].ClipsIn(pair);
                var items = features[i].OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => $"{f.Key} = {f.Value}").ToList();
                IEnumerable<string> names = items;
                if (pairs)
                {
                    var both = new List<string>();
                    for (int a = 0; a < items.Count; a++)
                        for (int b = a + 1; b < items.Count; b++)
                            both.Add($"{items[a]} × {items[b]}");
                    names = both;
                }

                foreach (string name in names)
                {
                    counts.TryGetValue(name, out var c);
                    counts[name] = (c.count + 1, c.clipping + (clips ? 1 : 0));
                }
            }

            // Enough figures on both sides: a feature all of them have says nothing against the rest.
            return counts.Where(c => c.Value.count >= minCount && total - c.Value.count >= minCount).Select(c =>
            {
                int outCount = total - c.Value.count, outClipping = totalClipping - c.Value.clipping;
                return new Combination
                {
                    Name = c.Key,
                    Count = c.Value.count,
                    Clipping = c.Value.clipping,
                    Inside = (float)c.Value.clipping / c.Value.count,
                    Outside = outCount > 0 ? (float)outClipping / outCount : 0f,
                };
            }).OrderByDescending(c => c.Difference).ThenByDescending(c => c.Count).ThenBy(c => c.Name, StringComparer.Ordinal).ToList();
        }

        /// <summary>The rate of <paramref name="pair"/> among the figures it was measured on (a hat pair only where there is a hat).</summary>
        public static (int clipping, int measured) Rate(IEnumerable<ClipResult> results, string pair)
        {
            var measured = results.Where(r => r.Metric(pair) != null).ToList();
            return (measured.Count(r => r.ClipsIn(pair)), measured.Count);
        }

        /// <summary>
        /// The report as Markdown. <paramref name="tiles"/>: per pair the image file of its worst
        /// seeds and the seeds in it; <paramref name="ratings"/>: per ratings file the verdicts that
        /// count and the check of those seeds, to compare.
        /// </summary>
        public static string Markdown(IReadOnlyList<ClipResult> results, string run, IDictionary<string, (string image, int[] seeds)> tiles,
            IEnumerable<(string file, List<NpcReviewRecord> verdicts, Dictionary<int, ClipResult> checks)> ratings)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            text.AppendLine("# Clipping-Prüfung");
            text.AppendLine();
            text.AppendLine(run);
            text.AppendLine();
            text.AppendLine($"Grenzwerte: Überlappung zweier Gesichtsteile von vorn > {P(ClipCheck.OverlapLimit, c)} der kleineren Fläche · " +
                            $"Schirm/Krempe näher als {ClipCheck.HatClearance.ToString("0.000", c)} über den Augen · " +
                            $"Gesichtsteil zu > {P(ClipCheck.OutsideLimit, c)} außerhalb des Kopfumrisses · " +
                            $"Gesichtsteil kommt nicht {ClipCheck.SunkLimit.ToString("0.000", c)} aus der Haut · " +
                            $"Körper ragt > {ClipCheck.PenetrationLimit.ToString("0.000", c)} aus Kostüm/Outfit (Einheiten der Figur, Kopfradius 0,5).");
            text.AppendLine();

            int any = results.Count(r => r.Clips);
            text.AppendLine($"**Figuren mit mindestens einer Überschneidung: {any} von {results.Count} ({P((float)any / Math.Max(1, results.Count), c)})**");
            text.AppendLine();
            text.AppendLine("| Paar | betroffen | gemessen an | Quote |");
            text.AppendLine("|---|---:|---:|---:|");
            foreach (var (id, label) in ClipCheck.Pairs)
            {
                var (clipping, measured) = Rate(results, id);
                text.AppendLine($"| {label} | {clipping} | {measured} | {(measured > 0 ? P((float)clipping / measured, c) : "–")} |");
            }

            foreach (var (id, label) in ClipCheck.Pairs)
            {
                var (clipping, measured) = Rate(results, id);
                if (clipping == 0)
                    continue;

                text.AppendLine();
                text.AppendLine($"## {label}: {clipping} von {measured} ({P((float)clipping / measured, c)})");
                text.AppendLine();
                text.AppendLine("Quote der Figuren mit dem Merkmal (drinnen) gegen die ohne (draußen), die größten Unterschiede zuerst.");
                Table(text, "Einzelmerkmale (ab 8 Figuren)", Combinations(results, id, false, 8).Take(12), c);
                Table(text, "Zweierkombinationen (ab 5 Figuren)", Combinations(results, id, true, 5).Take(15), c);
                if (tiles != null && tiles.TryGetValue(id, out var tile))
                {
                    text.AppendLine();
                    text.AppendLine($"Die schlimmsten Seeds, von links: {string.Join(", ", tile.seeds)}");
                    text.AppendLine();
                    text.AppendLine($"![{label}]({tile.image})");
                }
            }

            foreach (var (file, verdicts, checks) in ratings ?? Enumerable.Empty<(string, List<NpcReviewRecord>, Dictionary<int, ClipResult>)>())
            {
                text.AppendLine();
                text.AppendLine($"## Abgleich mit den Bewertungen in `{file}`");
                text.AppendLine();
                var rejected = verdicts.Where(v => !v.IsOk).ToList();
                var ok = verdicts.Where(v => v.IsOk).ToList();
                int rejectedFlagged = rejected.Count(v => checks[v.seed].Clips), okFlagged = ok.Count(v => checks[v.seed].Clips);
                text.AppendLine($"Die Prüfung meldet **{rejectedFlagged} von {rejected.Count} abgelehnten** Figuren ({P((float)rejectedFlagged / Math.Max(1, rejected.Count), c)}) " +
                                $"und {okFlagged} von {ok.Count} mit OK bewerteten ({P((float)okFlagged / Math.Max(1, ok.Count), c)}) als überschneidend.");
                text.AppendLine();
                text.AppendLine("| Paar | abgelehnt und gemeldet | OK und gemeldet |");
                text.AppendLine("|---|---:|---:|");
                foreach (var (id, label) in ClipCheck.Pairs)
                {
                    int r = rejected.Count(v => checks[v.seed].ClipsIn(id)), o = ok.Count(v => checks[v.seed].ClipsIn(id));
                    if (r + o > 0)
                        text.AppendLine($"| {label} | {r} | {o} |");
                }

                text.AppendLine();
                text.AppendLine("| Abgelehnter Seed | Augenstil | Augenversatz | Mund | Kopfbedeckung | Kostüm | gemeldet |");
                text.AppendLine("|---:|---|---|---|---|---|---|");
                foreach (NpcReviewRecord v in rejected.OrderBy(v => v.seed))
                {
                    ClipResult check = checks[v.seed];
                    string flagged = check.Clips
                        ? string.Join(", ", check.metrics.Where(m => m.clips).Select(m => ClipCheck.Pairs.First(p => p.id == m.id).label))
                        : "–";
                    text.AppendLine($"| {v.seed} | {check.Feature("Augenstil")} | {check.Feature("Augenversatz")} ({check.Number("eyeOffsetY").ToString("+0.000;-0.000", c)}) | " +
                                    $"{check.Feature("Mundstil")} | {check.Feature("Kopfbedeckung")} | {check.Feature("Kostüm")} | {flagged} |");
                }
            }

            return text.ToString();
        }

        private static void Table(StringBuilder text, string title, IEnumerable<Combination> combinations, CultureInfo c)
        {
            text.AppendLine();
            text.AppendLine($"### {title}");
            text.AppendLine();
            text.AppendLine("| Merkmal | Figuren | betroffen | drinnen | draußen | Unterschied |");
            text.AppendLine("|---|---:|---:|---:|---:|---:|");
            foreach (Combination combination in combinations)
            {
                text.AppendLine($"| {combination.Name} | {combination.Count} | {combination.Clipping} | {P(combination.Inside, c)} | {P(combination.Outside, c)} | " +
                                $"{(combination.Difference * 100f).ToString("+0;-0", c)} Pkt. |");
            }
        }

        private static string P(float rate, CultureInfo c) => (rate * 100f).ToString("0.0", c) + " %";
    }
}

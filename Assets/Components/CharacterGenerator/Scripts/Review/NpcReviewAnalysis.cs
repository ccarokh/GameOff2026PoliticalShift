using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// Evaluates the NPC review (#3654): which parts, colours and pairs of them go badly
    /// together - rejected more often than the figures on the whole - and which go well -
    /// rejected at most half as often - for every kind of figure (voter, helper, guard) on its
    /// own. Works on the verdicts that count (<see cref="NpcReviewLog.Effective"/>); turning
    /// them into rules is left to people.
    /// </summary>
    public static class NpcReviewAnalysis
    {
        /// <summary>How often a feature was seen and rejected.</summary>
        public class Stat
        {
            public string Feature;
            public int Count;
            public int Rejected;

            public float Rate => Count > 0 ? (float)Rejected / Count : 0f;

            public float OkRate => Count > 0 ? 1f - Rate : 0f;

            /// <summary>The rejected rate of the figures without the feature (#3657) - what it is set against.</summary>
            public float OutsideRate = float.NaN;
        }

        public class Result
        {
            public int Count;
            public int Rejected;
            public List<Stat> Items = new();
            public List<Stat> Colors = new();
            public List<Stat> Pairs = new();

            public float Rate => Count > 0 ? (float)Rejected / Count : 0f;
        }

        /// <summary>
        /// The features of a figure: per slot its part (or "none"), the styles of the human
        /// look, and the colours of the recoloured parts and of the look. Items are parts and
        /// styles, colours are prefixed with what they colour.
        /// </summary>
        public static (List<string> items, List<string> colors) Features(NpcReviewRecord record) => Features(record, null);

        /// <summary>
        /// As above, with the numbers of the figure in classes (#3657): the eyes' offset low,
        /// middle or high (the classes of the clipping check), and eye scale, nose size, the top
        /// of the nose, width and height in thirds of <paramref name="thirds"/> - so a hat over
        /// high eyes or a cyclops over a high nose shows as a pair.
        /// </summary>
        public static (List<string> items, List<string> colors) Features(NpcReviewRecord record, Thirds thirds)
        {
            var items = new List<string>();
            var colors = new List<string>();
            NpcReviewPart eyesPart = record.Part(CharacterSlot.Eyes);
            if (eyesPart != null && !eyesPart.IsEmpty)
                items.Add($"Augenversatz: {(eyesPart.offsetY <= -0.015f ? "tief" : eyesPart.offsetY >= 0.01f ? "hoch" : "mittel")}");
            if (thirds != null)
            {
                foreach (var (key, label) in Thirds.Numbers)
                {
                    string third = thirds.Class(key, Thirds.Value(record, key));
                    if (third != null)
                        items.Add($"{label}: {third}");
                }
            }

            foreach (NpcReviewPart part in record.parts)
            {
                if (part == null)
                    continue;

                items.Add($"{part.slot}: {(part.IsEmpty ? "none" : part.part)}");
                if (!part.IsEmpty && part.recolored && part.color != null)
                    colors.Add($"{part.slot} colour: {part.color.name}");
            }

            if (record.Kind == NpcReviewKind.Helper && !string.IsNullOrEmpty(record.styleName))
                items.Add($"Schriftzug: {record.styleName}");

            NpcReviewLook look = record.look;
            if (look != null && look.human)
            {
                if (look.outfit != "None")
                    items.Add($"Outfit: {look.outfit}");
                items.Add($"Hair: {look.hair}");
                items.Add($"Nose: {look.nose}");
                items.Add($"Eyes: {look.eyes}");
                items.Add($"Brows: {look.brows}");
                items.Add($"Mouth: {look.mouth}");
                if (!look.ears)
                    items.Add("No ears");
                if (look.longSleeves)
                    items.Add("Long sleeves");

                AddColor(colors, "Skin", look.skin);
                AddColor(colors, "Hair colour", look.hairColor);
                if (look.outfit == "None")
                {
                    AddColor(colors, "Shirt", look.shirt);
                    AddColor(colors, "Pants", look.pants);
                }

                AddColor(colors, "Shoes", look.shoes);
            }

            return (items, colors);
        }

        private static void AddColor(List<string> colors, string what, NpcReviewColor color)
        {
            if (color != null && !string.IsNullOrEmpty(color.name))
                colors.Add($"{what}: {color.name}");
        }

        /// <summary>
        /// Counts every feature and every pair of features (items with items, items with
        /// colours) over <paramref name="verdicts"/>, sorted by how often they were rejected:
        /// rate first, then count. Features seen fewer than <paramref name="minCount"/> times
        /// are left out - one rejected figure says nothing yet.
        /// </summary>
        public static Result Analyse(IEnumerable<NpcReviewRecord> verdicts, int minCount = 3)
        {
            var result = new Result();
            var items = new Dictionary<string, Stat>();
            var colors = new Dictionary<string, Stat>();
            var pairs = new Dictionary<string, Stat>();
            List<NpcReviewRecord> all = verdicts.Where(v => v != null && v.IsValid).ToList();
            Thirds thirds = Thirds.Of(all);
            foreach (NpcReviewRecord record in all)
            {
                if (record == null || !record.IsValid)
                    continue;

                bool rejected = !record.IsOk;
                result.Count++;
                if (rejected)
                    result.Rejected++;

                var (itemFeatures, colorFeatures) = Features(record, thirds);
                foreach (string item in itemFeatures)
                    Add(items, item, rejected);
                foreach (string color in colorFeatures)
                    Add(colors, color, rejected);

                // Pairs: two items, or an item and a colour (what clashes is mostly a part with a part or with a colour).
                for (int i = 0; i < itemFeatures.Count; i++)
                {
                    for (int j = i + 1; j < itemFeatures.Count; j++)
                        Add(pairs, Pair(itemFeatures[i], itemFeatures[j]), rejected);
                    foreach (string color in colorFeatures)
                        Add(pairs, Pair(itemFeatures[i], color), rejected);
                }
            }

            foreach (Stat stat in items.Values.Concat(colors.Values).Concat(pairs.Values))
            {
                int outside = result.Count - stat.Count;
                stat.OutsideRate = outside > 0 ? (float)(result.Rejected - stat.Rejected) / outside : float.NaN;
            }

            result.Items = Sorted(items, minCount);
            result.Colors = Sorted(colors, minCount);
            result.Pairs = Sorted(pairs, minCount);
            return result;
        }

        /// <summary>Thirds of the numbers of a set of figures (#3657): the borders between the lower, middle and upper third.</summary>
        public sealed class Thirds
        {
            public static readonly (string key, string label)[] Numbers =
            {
                ("eyeScale", "Augenskalierung"),
                ("noseSize", "Nasengröße"),
                ("noseTop", "Nasenoberkante"),
                ("width", "Breite"),
                ("height", "Größe"),
            };

            private readonly Dictionary<string, (float low, float high)> m_Borders = new();

            public static float Value(NpcReviewRecord record, string key)
            {
                NpcReviewLook look = record.look;
                NpcReviewPart eyes = record.Part(CharacterSlot.Eyes);
                return key switch
                {
                    "eyeScale" => eyes != null && !eyes.IsEmpty ? eyes.scale : float.NaN,
                    "noseSize" => look != null && look.human ? look.noseSize : float.NaN,
                    "noseTop" => look != null && look.human ? look.noseY + look.noseSize : float.NaN,
                    "width" => record.width,
                    "height" => record.height,
                    _ => float.NaN,
                };
            }

            public static Thirds Of(IEnumerable<NpcReviewRecord> records)
            {
                var thirds = new Thirds();
                List<NpcReviewRecord> list = records.ToList();
                foreach (var (key, _) in Numbers)
                {
                    float[] sorted = list.Select(r => Value(r, key)).Where(v => !float.IsNaN(v)).OrderBy(v => v).ToArray();
                    if (sorted.Length >= 3 && sorted[0] < sorted[sorted.Length - 1])
                        thirds.m_Borders[key] = (sorted[sorted.Length / 3], sorted[sorted.Length * 2 / 3]);
                }

                return thirds;
            }

            /// <summary>"unteres", "mittleres" or "oberes Drittel"; null if the number is missing or all are the same.</summary>
            public string Class(string key, float value)
            {
                if (float.IsNaN(value) || !m_Borders.TryGetValue(key, out var border))
                    return null;
                return value < border.low ? "unteres Drittel" : value < border.high ? "mittleres Drittel" : "oberes Drittel";
            }
        }

        /// <summary>Goes badly together: rejected more often than <paramref name="overall"/> (the rate of all figures), most rejected first.</summary>
        public static List<Stat> Bad(IEnumerable<Stat> stats, float overall) =>
            stats.Where(s => s.Rate > overall).OrderByDescending(s => s.Rate).ThenByDescending(s => s.Count)
                .ThenBy(s => s.Feature, System.StringComparer.Ordinal).ToList();

        /// <summary>Goes well together: rejected at most half as often as all figures, the best OK rate first.</summary>
        public static List<Stat> Good(IEnumerable<Stat> stats, float overall) =>
            overall <= 0f
                ? new List<Stat>()
                : stats.Where(s => s.Rate <= overall * 0.5f).OrderByDescending(s => s.OkRate).ThenByDescending(s => s.Count)
                    .ThenBy(s => s.Feature, System.StringComparer.Ordinal).ToList();

        private static string Pair(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? $"{a} + {b}" : $"{b} + {a}";

        private static void Add(Dictionary<string, Stat> stats, string feature, bool rejected)
        {
            if (!stats.TryGetValue(feature, out Stat stat))
                stats[feature] = stat = new Stat { Feature = feature };
            stat.Count++;
            if (rejected)
                stat.Rejected++;
        }

        private static List<Stat> Sorted(Dictionary<string, Stat> stats, int minCount) =>
            stats.Values.Where(s => s.Count >= minCount)
                .OrderByDescending(s => s.Rate).ThenByDescending(s => s.Count).ThenBy(s => s.Feature, System.StringComparer.Ordinal)
                .ToList();

        /// <summary>
        /// The evaluation as Markdown, in German for the team: the totals, then for every kind
        /// of figure that was rated on its own what goes badly together and what goes well,
        /// each with parts and styles, colours and pairs (at most <paramref name="top"/> lines
        /// each): name, count, OK and rejected rate.
        /// </summary>
        public static string Report(IReadOnlyCollection<NpcReviewRecord> verdicts, string source, int broken, int minCount, int top = 30)
        {
            var text = new StringBuilder();
            CultureInfo c = CultureInfo.InvariantCulture;
            Result all = Analyse(verdicts, minCount);
            text.AppendLine("# NPC-Review – Auswertung");
            text.AppendLine();
            text.AppendLine($"Datei: `{source}`");
            text.AppendLine();
            text.AppendLine($"Bewertete Figuren: {all.Count} – OK: {all.Count - all.Rejected} ({Percent(1f - all.Rate, c)}), " +
                            $"abgelehnt: {all.Rejected} ({Percent(all.Rate, c)})" +
                            (broken > 0 ? $" – unlesbare Zeilen übersprungen: {broken}" : string.Empty));
            text.AppendLine($"Gezählt wird, was mindestens {minCount}-mal vorkam. Jede Art für sich, verglichen mit dem Durchschnitt ihrer Art.");

            foreach (NpcReviewKind kind in NpcReviewKinds.All)
            {
                List<NpcReviewRecord> ofKind = verdicts.Where(v => v != null && v.Kind == kind).ToList();
                if (ofKind.Count == 0)
                    continue;

                Result result = Analyse(ofKind, minCount);
                text.AppendLine();
                text.AppendLine($"## {NpcReviewKinds.Label(kind)}: {result.Count} Figuren – OK {Percent(1f - result.Rate, c)}, abgelehnt {Percent(result.Rate, c)}");
                text.AppendLine();
                text.AppendLine($"### Passt schlecht – öfter abgelehnt als der Durchschnitt ({Percent(result.Rate, c)})");
                Section(text, "Teile und Stile", Bad(result.Items, result.Rate), top, c);
                Section(text, "Farben", Bad(result.Colors, result.Rate), top, c);
                Section(text, "Paare", Bad(result.Pairs, result.Rate), top, c);
                text.AppendLine();
                text.AppendLine($"### Passt gut – höchstens halb so oft abgelehnt wie der Durchschnitt (bis {Percent(result.Rate * 0.5f, c)})");
                Section(text, "Teile und Stile", Good(result.Items, result.Rate), top, c);
                Section(text, "Farben", Good(result.Colors, result.Rate), top, c);
                Section(text, "Paare", Good(result.Pairs, result.Rate), top, c);
            }

            return text.ToString();
        }

        private static void Section(StringBuilder text, string title, List<Stat> stats, int top, CultureInfo c)
        {
            text.AppendLine();
            text.AppendLine($"#### {title}");
            text.AppendLine();
            if (stats.Count == 0)
            {
                text.AppendLine("Nichts.");
                return;
            }

            text.AppendLine("| Merkmal | Anzahl | OK | Abgelehnt | Abgelehnt ohne das Merkmal |");
            text.AppendLine("|---|---:|---:|---:|---:|");
            foreach (Stat stat in stats.Take(top))
            {
                string outside = float.IsNaN(stat.OutsideRate) ? "–" : Percent(stat.OutsideRate, c);
                text.AppendLine($"| {stat.Feature} | {stat.Count} | {Percent(stat.OkRate, c)} ({stat.Count - stat.Rejected}) | {Percent(stat.Rate, c)} ({stat.Rejected}) | {outside} |");
            }
        }

        private static string Percent(float rate, CultureInfo c) => (rate * 100f).ToString("0", c) + " %";
    }
}

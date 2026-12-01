using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PoliticalShift.BallotMiniGame
{
    /// <summary>
    /// Aufbau des Wahlzettels: Position der Ankreuzkreise und die prozedural erzeugte Grundtextur.
    /// Pixelkoordinaten: x nach rechts, y nach oben (v = 0 ist die Unterkante des Zettels).
    ///
    /// Jede Zeile gehört einem Kandidaten: ein Farbfeld, groß sein Name, rechts der Kreis zum
    /// Ankreuzen. Was gedruckt wird - Titel, Hinweis, Namen, Farben, Schrift -, setzt das Spiel
    /// mit Configure; ohne das steht ein neutraler Zettel da. Ändert sich der Druck (z. B. die
    /// Sprache), meldet Changed das, und schon liegende Zettel drucken sich neu (BallotPaintSurface).
    ///
    /// Render kann die Zeilen auch in anderer Reihenfolge und als Schwarz-Weiß-Kopie drucken -
    /// für schwerere Zettel (BallotPrint, GetPixels). Die Kreise liegen Zeile für Zeile an derselben
    /// Stelle (CircleCenterPx(row)); wo der Kreis eines Kandidaten liegt, weiß der einzelne Zettel
    /// (BallotPaintSurface.CircleCenterPx).
    ///
    /// Porträts (#3619): Bekommt Configure Bilder der Kandidaten, steht statt des kleinen Farbfelds
    /// ein Porträt in einem Rahmen der Parteifarbe vor dem Namen - so ist auch bei zwei gleichen
    /// Namen sofort klar, welches Feld wer ist. Kreise und Zeilen bleiben, wo sie sind; nur der
    /// Name rückt etwas nach rechts. (Das Spiel selbst druckt seit #3664 keine Porträts mehr.)
    ///
    /// Fehldruck (BallotPrint.Misprint): Dann steht eine Zeile mehr auf dem Zettel - ein dritter
    /// Kandidat (MisprintOption), der gar nicht zur Wahl steht. Wählbar sind weiter nur
    /// OptionCount Optionen; ein Kreuz bei ihm macht den Zettel ungültig (BallotValidator).
    /// </summary>
    public static class BallotLayout
    {
        public const int TexWidth = 384;
        public const int TexHeight = 512;
        public const int OptionCount = 2;
        public const float CircleRadiusPx = 26f;

        /// <summary>Die „Option“ des fehlgedruckten Kandidaten - keine gültige Stimme, nur eine Zeile mehr.</summary>
        public const int MisprintOption = OptionCount;

        /// <summary>So viele Zeilen hat ein Zettel: mit Fehldruck eine mehr.</summary>
        public static int RowCount(bool misprint) => misprint ? OptionCount + 1 : OptionCount;

        /// <summary>So viele Namen und Farben hält der Druck: die Optionen und der Fehldruck.</summary>
        public const int NameCount = OptionCount + 1;

        const float FirstRowV = 0.63f;
        const float RowSpacingV = 0.25f;
        const float CircleU = 0.80f;

        /// <summary>Linke und rechte Kante des Namens in einer Zeile (u).</summary>
        const float NameLeftU = 0.225f;
        const float NameRightU = 0.648f;

        /// <summary>Mit Porträts: das Porträt (u, und halbe Höhe in v um die Zeilenmitte) und der Name rechts davon.</summary>
        public const float PortraitLeftU = 0.075f;
        public const float PortraitRightU = 0.235f;
        public const float PortraitHalfV = 0.08f;
        const float PortraitFramePx = 3f;
        const float PortraitNameLeftU = 0.258f;

        /// <summary>Das Porträt in Pixeln (ohne Rahmen).</summary>
        public static int PortraitWidthPx => Mathf.RoundToInt((PortraitRightU - PortraitLeftU) * TexWidth);
        public static int PortraitHeightPx => Mathf.RoundToInt(2f * PortraitHalfV * TexHeight);

        static readonly Color32 Paper = new Color32(250, 248, 240, 255);
        static readonly Color32 Line = new Color32(60, 60, 66, 255);
        static readonly Color32 TextInk = new Color32(34, 34, 40, 255);
        static readonly Color32 TextDark = new Color32(95, 95, 102, 255);
        static readonly Color32 TextLight = new Color32(175, 175, 180, 255);
        static readonly Color32[] DefaultColors =
        {
            new Color32(200, 60, 55, 255),  // Rot
            new Color32(50, 95, 180, 255),  // Blau
            new Color32(135, 131, 124, 255),  // Fehldruck: ausgewaschenes Grau
        };
        static readonly string[] DefaultNames = { "Candidate A", "Candidate B", DefaultMisprintName };

        /// <summary>Der Name des fehlgedruckten Kandidaten - er steht nicht zur Wahl.</summary>
        public const string DefaultMisprintName = "Blurry Bob";
        const string DefaultTitle = "BALLOT";
        const string DefaultHint = "ONE CROSS ONLY";

        static string title = DefaultTitle;
        static string hint = DefaultHint;
        static string[] names = DefaultNames;
        static Color32[] colors = DefaultColors;
        static Font font;
        static Font defaultFont;
        static Texture[] portraits = new Texture[NameCount];
        static Rect portraitArea = new Rect(0f, 0f, 1f, 1f);
        static Color32[][] portraitPixels;

        static Color32[] basePixels;
        static readonly Dictionary<string, Color32[]> prints = new Dictionary<string, Color32[]>();

        /// <summary>Ein gedruckter Zettel als Textur, samt seinem Druck - zum Neudrucken bei Changed.</summary>
        sealed class PrintedTexture
        {
            public BallotPrint Print;
            public Texture2D Texture;
        }

        static readonly Dictionary<string, PrintedTexture> textures = new Dictionary<string, PrintedTexture>();

        /// <summary>Der Druck hat sich geändert: GetBasePixels liefert ein neues Feld.</summary>
        public static event Action Changed;

        /// <summary>Mitte des Kreises in Zeile <paramref name="row"/> (0 = oberste) - auf einem normalen Zettel die der Option mit dieser Nummer.</summary>
        public static Vector2 CircleCenterPx(int row)
        {
            return new Vector2(CircleU * TexWidth, RowV(row) * TexHeight);
        }

        /// <summary>Mitte der Zeile <paramref name="row"/> (0 = oberste) als v.</summary>
        static float RowV(int row) => FirstRowV - row * RowSpacingV;

        /// <summary>Der Name, der für <paramref name="option"/> auf dem Zettel steht (MisprintOption: der Fehldruck).</summary>
        public static string NameOf(int option)
        {
            return names != null && option >= 0 && option < names.Length && !string.IsNullOrEmpty(names[option])
                ? names[option]
                : option >= 0 && option < DefaultNames.Length ? DefaultNames[option] : string.Empty;
        }

        /// <summary>
        /// Was auf dem Zettel steht: Titel, Hinweis darunter, je Option der Name des Kandidaten und
        /// seine Farbe, und die Schrift. null lässt den jeweiligen Standard stehen; wer nur die
        /// Optionen nennt, lässt dem Fehldruck (MisprintOption) Name und Farbe aus den Standards.
        /// Löst Changed aus, wenn sich etwas geändert hat.
        /// </summary>
        public static void Configure(string newTitle, string newHint, string[] newNames, Color32[] newColors, Font newFont)
        {
            Configure(newTitle, newHint, newNames, newColors, newFont, null, new Rect(0f, 0f, 1f, 1f));
        }

        /// <summary>
        /// Wie oben, dazu je Option ein Bild des Kandidaten (#3619): <paramref name="portraitArea"/>
        /// ist der Ausschnitt jedes Bilds (uv), der ins Porträt kommt. Nur wenn alle Optionen ein
        /// Bild haben, stehen Porträts auf dem Zettel; null oder ein fehlendes Bild = der Zettel
        /// ohne Porträts. Die Bilder müssen nicht lesbar sein (sie werden über die GPU gelesen).
        /// </summary>
        public static void Configure(string newTitle, string newHint, string[] newNames, Color32[] newColors, Font newFont,
            Texture[] newPortraits, Rect portraitArea)
        {
            newTitle = string.IsNullOrEmpty(newTitle) ? DefaultTitle : newTitle;
            newHint = newHint ?? DefaultHint;
            // Immer NameCount Einträge, damit auch der Fehldruck einen Namen und eine Farbe hat.
            newNames = FillNames(newNames);
            newColors = FillColors(newColors);

            Texture[] wantedPortraits = FillPortraits(newPortraits);
            bool same = newTitle == title && newHint == hint && newFont == font && portraitArea == BallotLayout.portraitArea;
            for (int i = 0; same && i < NameCount; i++)
            {
                same = newNames[i] == names[i] && newColors[i].Equals(colors[i]) && wantedPortraits[i] == portraits[i];
            }

            if (same)
            {
                return;
            }

            title = newTitle;
            hint = newHint;
            names = newNames;
            colors = newColors;
            font = newFont;
            portraits = wantedPortraits;
            BallotLayout.portraitArea = portraitArea;
            portraitPixels = null;
            Reprint();
        }

        /// <summary>Ob der Zettel Porträts trägt: jede Option hat ein Bild.</summary>
        public static bool HasPortraits
        {
            get
            {
                for (int i = 0; i < OptionCount; i++)
                {
                    if (portraits[i] == null) return false;
                }

                return true;
            }
        }

        /// <summary>NameCount Bilder: die der Optionen, der Fehldruck hat nie eins.</summary>
        static Texture[] FillPortraits(Texture[] wanted)
        {
            var filled = new Texture[NameCount];
            for (int i = 0; i < OptionCount; i++)
            {
                filled[i] = wanted != null && i < wanted.Length ? wanted[i] : null;
            }

            return filled;
        }

        /// <summary>Die Porträts als Pixel in Porträtgröße, einmal je Druck gelesen; null, wo keins steht.</summary>
        static Color32[][] PortraitPixels()
        {
            if (portraitPixels != null) return portraitPixels;
            portraitPixels = new Color32[NameCount][];
            if (!HasPortraits) return portraitPixels;
            for (int i = 0; i < OptionCount; i++)
            {
                portraitPixels[i] = Grab(portraits[i], portraitArea, PortraitWidthPx, PortraitHeightPx);
            }

            return portraitPixels;
        }

        /// <summary>
        /// Der Ausschnitt <paramref name="area"/> von <paramref name="texture"/> in
        /// <paramref name="width"/> × <paramref name="height"/> Pixeln: über die GPU gelesen (das
        /// Bild muss nicht lesbar sein), doppelt so groß und dann gemittelt, damit es nicht flimmert.
        /// null ohne Grafik.
        /// </summary>
        static Color32[] Grab(Texture texture, Rect area, int width, int height)
        {
            if (texture == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            int w2 = width * 2, h2 = height * 2;
            RenderTexture rt = RenderTexture.GetTemporary(w2, h2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            var read = new Texture2D(w2, h2, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(texture, rt, area.size, area.position);
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, w2, h2), 0, 0, false);
                read.Apply(false);
                Color32[] big = read.GetPixels32();
                var px = new Color32[width * height];
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int i = 2 * x + 2 * y * w2;
                        Color32 a = big[i], b = big[i + 1], c = big[i + w2], d = big[i + w2 + 1];
                        px[x + y * width] = new Color32(
                            (byte)((a.r + b.r + c.r + d.r + 2) / 4),
                            (byte)((a.g + b.g + c.g + d.g + 2) / 4),
                            (byte)((a.b + b.b + c.b + d.b + 2) / 4),
                            255);
                    }
                }

                return px;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                if (Application.isPlaying) UnityEngine.Object.Destroy(read);
                else UnityEngine.Object.DestroyImmediate(read);
            }
        }

        /// <summary>
        /// Ein Filter für alles Gedruckte (Titel, Hinweis, Namen), null = keiner - z. B. Buchstaben,
        /// die vor den Augen verschwimmen (#3571). Schon liegende Zettel drucken sich neu (Changed).
        /// </summary>
        public static Func<string, string> TextFilter
        {
            get => textFilter;
            set
            {
                if (textFilter == value) return;
                textFilter = value;
                Reprint();
            }
        }

        static Func<string, string> textFilter;

        /// <summary>Der Druck hat sich geändert: alles neu drucken, auch die schon vergebenen Texturen.</summary>
        static void Reprint()
        {
            basePixels = null;
            prints.Clear();
            // Schon vergebene Texturen bleiben, wo sie sind - sie werden nur neu bedruckt.
            foreach (PrintedTexture printed in textures.Values)
            {
                if (printed.Texture == null) continue;
                printed.Texture.SetPixels32(GetPixels(printed.Print));
                printed.Texture.Apply(false);
            }

            Changed?.Invoke();
        }

        /// <summary>Ein Text, wie er gedruckt wird: groß und durch den TextFilter.</summary>
        static string Printed(string text)
        {
            string upper = text.ToUpperInvariant();
            return textFilter != null ? textFilter(upper) ?? upper : upper;
        }

        /// <summary>Zurück zum neutralen Zettel (Tests, Szenenwechsel ohne Spiel).</summary>
        public static void ResetPrint()
        {
            Configure(null, null, null, null, null);
        }

        /// <summary>NameCount Namen: die genannten, der Rest aus den Standards.</summary>
        static string[] FillNames(string[] wanted)
        {
            var filled = new string[NameCount];
            for (int i = 0; i < NameCount; i++)
            {
                filled[i] = wanted != null && i < wanted.Length && !string.IsNullOrEmpty(wanted[i]) ? wanted[i] : DefaultNames[i];
            }

            return filled;
        }

        /// <summary>NameCount Farben: die genannten, der Rest aus den Standards.</summary>
        static Color32[] FillColors(Color32[] wanted)
        {
            var filled = new Color32[NameCount];
            for (int i = 0; i < NameCount; i++)
            {
                filled[i] = wanted != null && i < wanted.Length ? wanted[i] : DefaultColors[i];
            }

            return filled;
        }

        /// <summary>
        /// Ein Zettel mit <paramref name="print"/> als fertige Textur - für Flächen, die keinen
        /// eigenen Zettel sind, vor allem die Oberseite des Stapels. Je Druck wird sie einmal
        /// gebaut und dann behalten; ändert sich der Druck (Configure), wird sie neu bedruckt
        /// und bleibt dieselbe Textur. Nicht verändern.
        /// </summary>
        public static Texture2D TextureFor(BallotPrint print)
        {
            string key = print.Key;
            PrintedTexture printed;
            if (textures.TryGetValue(key, out printed) && printed.Texture != null)
            {
                return printed.Texture;
            }

            printed = new PrintedTexture
            {
                Print = print,
                Texture = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false)
                {
                    name = "BallotPrint " + key,
                    wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 4
                }
            };
            printed.Texture.SetPixels32(GetPixels(print));
            printed.Texture.Apply(false);
            textures[key] = printed;
            return printed.Texture;
        }

        /// <summary>Der Zettel in der üblichen Reihenfolge und Farbe (zwischengespeichert - nicht verändern).</summary>
        public static Color32[] GetBasePixels()
        {
            if (basePixels == null) basePixels = Render(null, false);
            return basePixels;
        }

        /// <summary>Der Druck eines Zettels mit <paramref name="print"/> (zwischengespeichert - nicht verändern).</summary>
        public static Color32[] GetPixels(BallotPrint print)
        {
            if (print.IsNormal) return GetBasePixels();
            string key = print.Key;
            if (!prints.TryGetValue(key, out Color32[] px))
            {
                px = Render(print.RowOrder, print.Grayscale, print.Misprint);
                prints[key] = px;
            }

            return px;
        }

        /// <summary>
        /// Druckt einen Zettel: <paramref name="rowOrder"/> nennt je Zeile (von oben) die Option,
        /// die dort steht (null = der Reihe nach), <paramref name="grayscale"/> macht eine
        /// Schwarz-Weiß-Kopie daraus, <paramref name="misprint"/> druckt eine Zeile mehr - den
        /// fehlgedruckten Kandidaten (MisprintOption). Die Kreise bleiben, wo sie sind: Zeile für Zeile.
        /// </summary>
        public static Color32[] Render(int[] rowOrder, bool grayscale, bool misprint = false)
        {
            var px = new Color32[TexWidth * TexHeight];
            for (int i = 0; i < px.Length; i++) px[i] = Paper;

            // Schrift: alle Texte anmelden, den Atlas einmal lesen, dann drucken.
            Font printFont = font != null ? font : DefaultFont;
            var text = new BallotText(printFont);
            Color32[][] faces = PortraitPixels();
            bool withPortraits = faces[0] != null && faces[1] != null;
            float nameLeftU = withPortraits ? PortraitNameLeftU : NameLeftU;
            float nameWidth = (NameRightU - nameLeftU) * TexWidth;
            string printedTitle = Printed(title);
            string printedHint = Printed(hint);
            int titleSize = text.Fit(printedTitle, 46, 22, 0.8f * TexWidth);
            int hintSize = text.Fit(printedHint, 18, 11, 0.84f * TexWidth);
            int rows = RowCount(misprint);
            var printedNames = new string[NameCount];
            var nameSizes = new int[NameCount];
            int nameSize = 44;
            for (int option = 0; option < rows; option++)
            {
                printedNames[option] = Printed(NameOf(option));
                nameSizes[option] = text.Fit(printedNames[option], 44, 16, nameWidth);
                // Gleiche Größe für alle Namen: keiner wirkt wichtiger.
                nameSize = Mathf.Min(nameSize, nameSizes[option]);
            }

            text.Add(printedTitle, titleSize);
            text.Add(printedHint, hintSize);
            for (int option = 0; option < rows; option++) text.Add(printedNames[option], nameSize);
            bool printed = text.Read();

            // Kopfzeile
            if (printed)
            {
                text.Draw(px, TexWidth, TexHeight, printedTitle, titleSize, 0.5f * TexWidth, 0.912f * TexHeight, TextInk, BallotText.Align.Center);
                text.Draw(px, TexWidth, TexHeight, printedHint, hintSize, 0.5f * TexWidth, 0.848f * TexHeight, TextDark, BallotText.Align.Center);
            }
            else
            {
                FillRect(px, 0.22f, 0.895f, 0.78f, 0.925f, Line);
                FillRect(px, 0.32f, 0.862f, 0.68f, 0.874f, TextLight);
            }

            FillRect(px, 0.06f, 0.812f, 0.94f, 0.816f, Line);

            for (int row = 0; row < rows; row++)
            {
                int option = rowOrder != null && row < rowOrder.Length ? Mathf.Clamp(rowOrder[row], 0, rows - 1) : row;
                float v = RowV(row);
                float top = v + 0.095f, bottom = v - 0.095f;

                // Rahmen der Zeile
                FillRect(px, 0.06f, top - 0.004f, 0.94f, top, Line);
                FillRect(px, 0.06f, bottom, 0.94f, bottom + 0.004f, Line);
                FillRect(px, 0.06f, bottom, 0.065f, top, Line);
                FillRect(px, 0.935f, bottom, 0.94f, top, Line);
                FillRect(px, 0.665f, bottom, 0.67f, top, Line);

                // Farbe des Kandidaten, sein Name und eine Zeile Kleingedrucktes
                bool misprinted = option == MisprintOption;
                if (withPortraits)
                {
                    // Das Porträt im Rahmen seiner Parteifarbe; der Fehldruck hat kein Bild, nur die Fläche.
                    DrawPortrait(px, v, faces[option], colors[option]);
                }
                else
                {
                    FillRect(px, 0.085f, v - 0.06f, 0.2f, v + 0.06f, colors[option]);
                }

                if (printed)
                {
                    float nameX = nameLeftU * TexWidth, nameY = (v + 0.014f) * TexHeight;
                    // Der dritte Kandidat ist ein Fehldruck: sein Name steht verrutscht und blass da.
                    if (misprinted)
                    {
                        text.Draw(px, TexWidth, TexHeight, printedNames[option], nameSize, nameX + 5f, nameY - 4f, TextLight);
                    }

                    text.Draw(px, TexWidth, TexHeight, printedNames[option], nameSize, nameX, nameY, misprinted ? TextDark : TextInk);
                    FillRect(px, nameLeftU, v - 0.056f, nameLeftU + 0.26f - 0.05f * row, v - 0.046f, TextLight);
                }
                else
                {
                    FillRect(px, 0.30f, v + 0.012f, 0.52f + 0.06f * option, v + 0.034f, TextDark);
                    FillRect(px, 0.30f, v - 0.03f, 0.60f - 0.06f * option, v - 0.018f, TextLight);
                }

                Vector2 c = new Vector2(CircleU * TexWidth, v * TexHeight);
                Ring(px, c.x, c.y, CircleRadiusPx, 2.4f, Line);
            }

            if (grayscale)
            {
                for (int i = 0; i < px.Length; i++)
                {
                    Color32 c = px[i];
                    byte g = (byte)Mathf.RoundToInt(0.299f * c.r + 0.587f * c.g + 0.114f * c.b);
                    px[i] = new Color32(g, g, g, 255);
                }
            }

            return px;
        }

        /// <summary>Ein Porträt mit der Mitte auf Zeilenhöhe <paramref name="v"/>, im Rahmen der Farbe <paramref name="frame"/>; ohne Bild die Fläche allein.</summary>
        static void DrawPortrait(Color32[] px, float v, Color32[] face, Color32 frame)
        {
            int width = PortraitWidthPx, height = PortraitHeightPx;
            int x0 = Mathf.RoundToInt(PortraitLeftU * TexWidth);
            int y0 = Mathf.RoundToInt((v - PortraitHalfV) * TexHeight);
            int border = Mathf.RoundToInt(PortraitFramePx);
            for (int y = y0 - border; y < y0 + height + border; y++)
            {
                for (int x = x0 - border; x < x0 + width + border; x++)
                {
                    if (x < 0 || y < 0 || x >= TexWidth || y >= TexHeight) continue;
                    bool inside = x >= x0 && x < x0 + width && y >= y0 && y < y0 + height;
                    px[x + y * TexWidth] = inside && face != null ? face[(x - x0) + (y - y0) * width] : frame;
                }
            }
        }

        static Font DefaultFont
        {
            get
            {
                if (defaultFont == null) defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return defaultFont;
            }
        }

        static void FillRect(Color32[] px, float u0, float v0, float u1, float v1, Color32 color)
        {
            int x0 = Mathf.Clamp(Mathf.RoundToInt(u0 * TexWidth), 0, TexWidth);
            int x1 = Mathf.Clamp(Mathf.RoundToInt(u1 * TexWidth), 0, TexWidth);
            int y0 = Mathf.Clamp(Mathf.RoundToInt(v0 * TexHeight), 0, TexHeight);
            int y1 = Mathf.Clamp(Mathf.RoundToInt(v1 * TexHeight), 0, TexHeight);
            if (x1 == x0) x1 = Mathf.Min(TexWidth, x0 + 1);
            if (y1 == y0) y1 = Mathf.Min(TexHeight, y0 + 1);
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++) px[x + y * TexWidth] = color;
            }
        }

        static void Ring(Color32[] px, float cx, float cy, float radius, float thickness, Color32 color)
        {
            int r = Mathf.CeilToInt(radius + thickness + 1f);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx) - r), x1 = Mathf.Min(TexWidth - 1, Mathf.CeilToInt(cx) + r);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy) - r), y1 = Mathf.Min(TexHeight - 1, Mathf.CeilToInt(cy) + r);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - radius);
                    float a = Mathf.Clamp01(thickness * 0.5f + 0.5f - d);
                    if (a <= 0f) continue;
                    int idx = x + y * TexWidth;
                    px[idx] = Color32.Lerp(px[idx], color, a);
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            title = DefaultTitle;
            hint = DefaultHint;
            names = DefaultNames;
            colors = DefaultColors;
            font = null;
            portraits = new Texture[NameCount];
            portraitArea = new Rect(0f, 0f, 1f, 1f);
            portraitPixels = null;
            textFilter = null;
            basePixels = null;
            prints.Clear();
            textures.Clear();
            Changed = null;
        }
    }
}

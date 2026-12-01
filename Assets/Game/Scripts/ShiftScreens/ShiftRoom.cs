using System.Collections.Generic;
using Hud;
using UnityEngine;
using UnityEngine.UI;

namespace PoliticalShift.ShiftScreens
{
    /**
     * The room behind the band of a ShiftScreen, drawn from flat boxes and capsules, with the
     * loop that keeps it alive. Two rooms, so the two moments never look alike:
     *
     * - Day: the corridor outside the polling room. The queue steps up every three seconds, the
     *   front capsule goes through the door while it stands open, a new one fades in at the back.
     *   One slot is 3 s; five capsules run the same 15 s path with 3 s between them, so all four
     *   places are filled and the fifth is inside. The door runs its own 3 s cycle - one fifth of
     *   the queue's - which is what makes it open for every single entry.
     * - Night: the counting room. The lamp over the table swings, its cone breathes, the stacks
     *   on the table grow, the tally sheet fills up, the coffee steams, and the supervisor looks
     *   in through the lit pane of his door and stands there for a moment.
     *
     * All measurements are the design's own (1280 x 720) and are scaled by ShiftScreen.
     */
    public sealed class ShiftRoom
    {
        private const float Scale = 1.5f;

        /// <summary>
        /// Light over a dark room costs about a fifth of what the design's CSS asks for. The
        /// design blends in sRGB, the game renders in linear colour space: there a nearly black
        /// wall is almost 0, so a white sheet at 5 % already lifts it to 26 % instead of 16 %
        /// (measured). Every glow therefore goes through here.
        /// </summary>
        private static float Glow(float cssAlpha)
        {
            return cssAlpha * 0.22f;
        }

        private static readonly Dictionary<int, Sprite> s_Capsules = new();
        private static readonly Dictionary<int, Sprite> s_Glows = new();
        private static Sprite s_Cap;

        private readonly List<Mover> m_Marchers = new();
        private readonly List<Limbs> m_MarcherLimbs = new();
        private readonly List<Limbs> m_Sitters = new();
        private readonly List<Graphic> m_Marks = new();
        private readonly List<Mover> m_Motes = new();
        private readonly List<RectTransform> m_Stacks = new();

        /// <summary>The cone's own strength before the linear-space correction.</summary>
        private const float ConeAlpha = 0.08f;

        private bool m_IsDay;
        private Graphic m_Tube;
        private RectTransform m_DoorLeaf;
        private Graphic m_DoorGlow;
        private RectTransform m_SecondHand;
        private RectTransform m_Lamp;
        private Graphic m_Cone;
        private RectTransform m_Guard;
        private Mover m_Steam;

        /// <summary>The sign over the polling room's door by day, the head of the tally sheet at night (#3625).</summary>
        private Text m_Sign;

        private ShiftRoom()
        {
        }

        /// <summary>Builds the room for <paramref name="facts"/> into <paramref name="stage"/>.</summary>
        public static ShiftRoom Build(ShiftFacts facts, RectTransform stage)
        {
            var room = new ShiftRoom { m_IsDay = facts.Moment == ShiftMoment.DayStart };
            if (room.m_IsDay)
            {
                room.BuildCorridor(stage);
            }
            else
            {
                room.BuildCountingRoom(stage);
            }

            return room;
        }

        /// <summary>
        /// The room's only words (#3625): the sign over the polling room's door by day, the head of the
        /// tally sheet at night - in the player's language, set by ShiftScreen whenever its texts change.
        /// </summary>
        public void SetTexts(string sign)
        {
            if (m_Sign != null)
            {
                m_Sign.text = sign;
            }
        }

        /// <summary>Every frame, with the seconds since the screen came up (unscaled - the game is held).</summary>
        public void Tick(float t)
        {
            if (m_IsDay)
            {
                TickCorridor(t);
            }
            else
            {
                TickCountingRoom(t);
            }

            foreach (Mover mote in m_Motes)
            {
                float p = Repeat(t + mote.Delay, 10f);
                mote.Rect.anchoredPosition = mote.Home + new Vector2(0f, p * 120f * Scale);
                mote.Graphic.color = Alpha(mote.Graphic.color,
                    Glow(p < 0.18f ? p / 0.18f * 0.6f : Mathf.Lerp(0.6f, 0f, (p - 0.18f) / 0.82f)) * 2f);
            }
        }

        #region Corridor

        private void BuildCorridor(RectTransform stage)
        {
            Box("Wall", stage, 0f, 0f, 1280f, 720f, new Color32(0x12, 0x1A, 0x29, 0xFF));
            Box("Floor", stage, 0f, 404f, 1280f, 316f, new Color32(0x0C, 0x13, 0x20, 0xFF));
            Box("Skirting", stage, 0f, 398f, 1280f, 6f, new Color32(0x1A, 0x24, 0x39, 0xFF));

            m_Tube = Box("Tube", stage, 250f, 18f, 780f, 7f, new Color32(0xFF, 0xF1, 0xD2, 0xFF));
            Fade("Tube Light", stage, 250f, 25f, 780f, 120f, new Color(1f, 0.92f, 0.75f, Glow(0.10f)), 0.46f, 0.5f);

            Box("Board Frame", stage, 120f, 116f, 182f, 120f, new Color32(0x1F, 0x2B, 0x44, 0xFF));
            Box("Board", stage, 123f, 119f, 176f, 114f, new Color32(0x16, 0x20, 0x3A, 0xFF));
            Box("Note 1", stage, 134f, 130f, 68f, 44f, new Color32(0x27, 0x33, 0x4B, 0xFF));
            Box("Note 2", stage, 216f, 136f, 62f, 34f, new Color32(0x21, 0x2C, 0x44, 0xFF));
            Box("Note 3", stage, 140f, 186f, 130f, 30f, new Color32(0x21, 0x2C, 0x44, 0xFF));

            BuildClock(stage);
            BuildBench(stage);
            BuildDoor(stage);
            BuildQueue(stage);
            BuildPlant(stage);
            Motes(stage, new Color(1f, 0.91f, 0.69f, 0.55f), new[] { 620f, 760f, 440f }, new[] { 380f, 392f, 386f });
        }

        private void BuildClock(RectTransform stage)
        {
            Image ring = Round("Clock", stage, 452f, 92f, 74f, 74f, new Color32(0x22, 0x30, 0x4B, 0xFF));
            Round("Face", ring.rectTransform, 4f, 4f, 66f, 66f, new Color32(0x12, 0x1A, 0x29, 0xFF));
            RectTransform hour = Box("Hour", ring.rectTransform, 35f, 12f, 4f, 24f, new Color32(0x4A, 0x5B, 0x7A, 0xFF)).rectTransform;
            hour.pivot = new Vector2(0.5f, 0f);
            hour.anchoredPosition = At(37f, 36f);
            hour.localRotation = Quaternion.Euler(0f, 0f, 60f);
            m_SecondHand = Box("Second", ring.rectTransform, 36f, 6f, 2f, 30f, new Color32(0xC8, 0x32, 0x2A, 0xFF)).rectTransform;
            m_SecondHand.pivot = new Vector2(0.5f, 0f);
            m_SecondHand.anchoredPosition = At(37f, 36f);
        }

        private void BuildBench(RectTransform stage)
        {
            float[] xs = { 88f, 186f, 292f };
            float[] ys = { 249f, 253f, 247f };
            float[] ws = { 62f, 60f, 62f };
            // Sunk into the seat (#3607): the round bottom of the body goes behind the bench's
            // front edge, so the body is still nearly its full width where the seat cuts it.
            // Resting on top of the seat, it tapered to a point there and the legs below it
            // hung on their own.
            for (int i = 0; i < xs.Length; i++)
            {
                Capsule(stage, xs[i], ys[i] + SitDepth, ws[i], Body(i), true, null);
            }

            Box("Bench", stage, 60f, SeatY, 350f, 13f, new Color32(0x1C, 0x27, 0x40, 0xFF));
            Box("Leg L", stage, 74f, 361f, 11f, 44f, new Color32(0x16, 0x20, 0x3A, 0xFF));
            Box("Leg R", stage, 386f, 361f, 11f, 44f, new Color32(0x16, 0x20, 0x3A, 0xFF));

            // Sitting, their legs come out of the trousers above the seat and hang down over its
            // front edge (#3607) - drawn after the bench, which would hide them otherwise.
            // Starting at the edge itself left a strip of bench between body and legs. Short
            // legs, as the voters have: the feet dangle above the floor (SittingShinLength).
            for (int i = 0; i < xs.Length; i++)
            {
                m_Sitters.Add(HangingLegs(stage, xs[i], ws[i], SeatY - KneeRise));
            }
        }

        private void BuildDoor(RectTransform stage)
        {
            Box("Doorway", stage, 862f, 120f, 158f, 286f, new Color32(0x40, 0x55, 0x8A, 0xFF));
            m_DoorGlow = Fade("Door Glow", stage, 846f, 398f, 210f, 56f, new Color(0.52f, 0.64f, 0.87f, Glow(0.22f)), 0.5f, 0.3f);
            m_DoorGlow.color = Alpha(m_DoorGlow.color, 0f);

            Box("Room Floor", stage, 862f, 330f, 158f, 76f, new Color32(0x2E, 0x3F, 0x6B, 0xFF));

            Image leaf = Box("Door Leaf", stage, 862f, 120f, 158f, 286f, new Color32(0x1E, 0x2A, 0x42, 0xFF));
            m_DoorLeaf = leaf.rectTransform;
            m_DoorLeaf.pivot = new Vector2(1f, 1f);
            m_DoorLeaf.anchoredPosition = At(1020f, 120f);
            Box("Panel", m_DoorLeaf, 3f, 3f, 152f, 280f, new Color32(0x10, 0x18, 0x27, 0xFF));

            // Two sunk panels, a rail between them and the handle: a door, not a slab.
            Box("Panel Top", m_DoorLeaf, 18f, 22f, 122f, 104f, new Color32(0x17, 0x21, 0x37, 0xFF));
            Box("Panel Top Light", m_DoorLeaf, 18f, 22f, 122f, 3f, new Color32(0x25, 0x33, 0x50, 0xFF));
            Box("Rail", m_DoorLeaf, 14f, 136f, 130f, 6f, new Color32(0x25, 0x33, 0x50, 0xFF));
            Box("Panel Bottom", m_DoorLeaf, 18f, 152f, 122f, 104f, new Color32(0x17, 0x21, 0x37, 0xFF));
            Box("Panel Bottom Light", m_DoorLeaf, 18f, 152f, 122f, 3f, new Color32(0x25, 0x33, 0x50, 0xFF));
            // The leaf swings away towards its right edge, so the hinge is there - the handle
            // belongs on the opposite side.
            Round("Handle", m_DoorLeaf, 14f, 140f, 18f, 8f, new Color32(0x6B, 0x7D, 0xA3, 0xFF));

            Image sign = Box("Sign", stage, 878f, 82f, 126f, 26f, new Color32(0xF3, 0xF1, 0xEA, 0xFF));
            Text label = HudUi.Text("Text", sign.rectTransform, null, Mathf.RoundToInt(11f * Scale), new Color32(0x11, 0x11, 0x11, 0xFF),
                TextAnchor.MiddleCenter);
            HudUi.Fill(label.rectTransform);
            label.text = "POLLING ROOM";
            m_Sign = label;
        }

        private void BuildQueue(RectTransform stage)
        {
            RectTransform group = HudUi.Rect("Queue", stage);
            HudUi.Place(group, new Vector2(0f, 1f), At(556f, 0f), new Vector2(320f * Scale, 420f * Scale));
            // Caps in the party colours, toned down into the dim room like the old blue and red
            // were (#3512: Olaf against Fritz is red against black).
            Color blue = QueueCap(Party.Blue);
            Color red = QueueCap(Party.Red);
            Color?[] caps = { blue, null, red, null, blue };
            for (int i = 0; i < 5; i++)
            {
                // On its own legs now (#3607): a little lower, so the feet stand on the floor.
                RectTransform capsule = Capsule(group, 0f, StandingY(66f), 66f, Body(i), true, caps[i], out Limbs limbs);
                m_Marchers.Add(new Mover(capsule, null, capsule.anchoredPosition, i * 3f));
                m_MarcherLimbs.Add(limbs);
            }
        }

        /// <summary>A voter's cap in <paramref name="party"/>'s colour, dimmed into the room's light.</summary>
        private static Color QueueCap(Party party)
        {
            Color colour = Color.Lerp(GameManager.PartyColorOf(party), new Color32(0x1A, 0x21, 0x30, 0xFF), 0.22f);
            colour.a = 1f;
            return colour;
        }

        private void BuildPlant(RectTransform stage)
        {
            Box("Pot", stage, 1086f, 330f, 64f, 74f, new Color32(0x16, 0x20, 0x3A, 0xFF));
            Round("Leaf L", stage, 1074f, 286f, 44f, 18f, new Color32(0x1E, 0x3A, 0x2C, 0xFF));
            Round("Leaf R", stage, 1114f, 282f, 44f, 18f, new Color32(0x24, 0x44, 0x34, 0xFF));
            Round("Leaf T", stage, 1098f, 262f, 38f, 16f, new Color32(0x1E, 0x3A, 0x2C, 0xFF));
        }

        private void TickCorridor(float t)
        {
            for (int i = 0; i < m_Marchers.Count; i++)
            {
                Mover marcher = m_Marchers[i];
                float p = Repeat(t + marcher.Delay, 15f) * 100f;
                marcher.Rect.anchoredPosition = marcher.Home + new Vector2(MarchX(p) * Scale, 0f);
                SetAlpha(marcher.Rect, MarchAlpha(p));
                Walk(m_MarcherLimbs[i], t + marcher.Delay, Walking(p));
            }

            // The ones on the bench swing their feet a little, each in his own time (#3607).
            for (int i = 0; i < m_Sitters.Count; i++)
            {
                float swing = Mathf.Sin((t + i * 0.9f) / 2.6f * Mathf.PI * 2f) * 5f;
                m_Sitters[i].LegL.localRotation = Quaternion.Euler(0f, 0f, swing);
                m_Sitters[i].LegR.localRotation = Quaternion.Euler(0f, 0f, -swing * 0.7f);
            }

            // The walk through the door ends exactly at the end of a slot period (the capsule is
            // gone at 80 % of its own 15 s, which is 0 % here), so the leaf may only start
            // closing after that - otherwise it shuts in the voter's back while he is still in
            // the doorway. Open again from 58 %, well before the next one steps up at 60 %.
            float door = Repeat(t, 3f) * 100f;
            float open = door < 5f ? 0.12f
                : door < 20f ? Mathf.Lerp(0.12f, 1f, Ease((door - 5f) / 15f))
                : door < 45f ? 1f
                : door < 58f ? Mathf.Lerp(1f, 0.12f, Ease((door - 45f) / 13f))
                : 0.12f;
            m_DoorLeaf.localScale = new Vector3(open, 1f, 1f);

            float glow = door < 6f ? 0.5f
                : door < 18f ? Mathf.Lerp(0.5f, 0f, (door - 6f) / 12f)
                : door < 46f ? 0f
                : door < 57f ? Mathf.Lerp(0f, 0.5f, (door - 46f) / 11f)
                : 0.5f;
            m_DoorGlow.color = Alpha(m_DoorGlow.color, glow);

            float buzz = Repeat(t, 6f) * 100f;
            float tube = buzz > 99f ? 0.3f : buzz > 97.5f ? 0.95f : buzz > 96f ? 0.2f : 0.9f;
            m_Tube.color = Alpha(m_Tube.color, tube);

            m_SecondHand.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Floor(t % 60f) * 6f);
        }

        /// <summary>The queue path in design pixels: four holds, four steps, then through the door.</summary>
        private static float MarchX(float p)
        {
            if (p < 14f)
            {
                return 0f;
            }

            if (p < 20f)
            {
                return Mathf.Lerp(0f, 86f, Ease((p - 14f) / 6f));
            }

            if (p < 34f)
            {
                return 86f;
            }

            if (p < 40f)
            {
                return Mathf.Lerp(86f, 172f, Ease((p - 34f) / 6f));
            }

            if (p < 54f)
            {
                return 172f;
            }

            if (p < 60f)
            {
                return Mathf.Lerp(172f, 258f, Ease((p - 54f) / 6f));
            }

            if (p < 72f)
            {
                return 258f;
            }

            if (p < 79f)
            {
                return Mathf.Lerp(258f, 330f, Ease((p - 72f) / 7f));
            }

            return p < 80f ? Mathf.Lerp(330f, 344f, p - 79f) : 344f;
        }

        /// <summary>
        /// How much a queue capsule is walking at <paramref name="p"/> (% of its 15 s loop): 0
        /// while it waits in its place, 1 in the middle of a step up or through the door (#3607).
        /// </summary>
        public static float Walking(float p)
        {
            float dx = Mathf.Abs(MarchX(p + 0.6f) - MarchX(p - 0.6f));
            return Mathf.Clamp01(dx / WalkingDx);
        }

        /// <summary>The distance (design px) a capsule covers in 1.2 % of its loop when it walks at full pace.</summary>
        private const float WalkingDx = 10f;

        /// <summary>Degrees a leg swings forward and back at full pace; the arms swing against it, a little less.</summary>
        public const float LegSwing = 20f;

        /// <summary>Steps (one leg forward and back) a second.</summary>
        private const float StepsPerSecond = 1.8f;

        /// <summary>The legs swing against each other, the arms against the legs on their side (#3607).</summary>
        private static void Walk(Limbs limbs, float t, float walking)
        {
            float phase = Mathf.Sin(t * StepsPerSecond * Mathf.PI * 2f);
            float leg = LegSwing * walking * phase;
            limbs.LegL.localRotation = Quaternion.Euler(0f, 0f, leg);
            limbs.LegR.localRotation = Quaternion.Euler(0f, 0f, -leg);
            limbs.ArmL.localRotation = Quaternion.Euler(0f, 0f, -leg * 0.75f);
            limbs.ArmR.localRotation = Quaternion.Euler(0f, 0f, leg * 0.75f);
        }

        private static float MarchAlpha(float p)
        {
            if (p < 4f)
            {
                return p / 4f;
            }

            return p < 79f ? 1f : p < 80f ? 1f - (p - 79f) : 0f;
        }

        #endregion

        #region Counting room

        private void BuildCountingRoom(RectTransform stage)
        {
            Box("Wall", stage, 0f, 0f, 1280f, 720f, new Color32(0x0E, 0x16, 0x26, 0xFF));
            Box("Floor", stage, 0f, 404f, 1280f, 316f, new Color32(0x0A, 0x10, 0x19, 0xFF));

            BuildTally(stage);
            BuildLamp(stage);
            BuildTable(stage);
            BuildBoxes(stage);
            BuildSupervisorDoor(stage);
            Motes(stage, new Color(1f, 0.84f, 0.47f, 0.6f), new[] { 596f, 664f, 712f }, new[] { 320f, 336f, 312f });
        }

        private void BuildTally(RectTransform stage)
        {
            Box("Sheet Frame", stage, 112f, 74f, 226f, 158f, new Color32(0x1D, 0x29, 0x41, 0xFF));
            Image sheet = Box("Sheet", stage, 116f, 78f, 218f, 150f, new Color32(0x14, 0x1E, 0x33, 0xFF));
            Text head = HudUi.Text("Head", sheet.rectTransform, null, Mathf.RoundToInt(10f * Scale), new Color(0.95f, 0.91f, 0.86f, 0.55f));
            HudUi.Place(head.rectTransform, new Vector2(0f, 1f), At(14f, 10f), new Vector2(120f * Scale, 16f * Scale));
            head.text = "COUNT";
            m_Sign = head;

            float[] xs = { 18f, 28f, 38f, 48f, 82f, 92f, 102f };
            foreach (float x in xs)
            {
                m_Marks.Add(Box("Mark", sheet.rectTransform, x, 42f, 3f, 28f, new Color32(0xE8, 0xE4, 0xD8, 0xFF)));
            }

            // The fifth stroke of a group crosses the four before it, from bottom left to top
            // right. It turns around its own middle, so it stays inside the group.
            Image slash = Box("Slash", sheet.rectTransform, 0f, 0f, 50f, 3f, new Color32(0xE8, 0xE4, 0xD8, 0xFF));
            slash.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            slash.rectTransform.anchoredPosition = At(34.5f, 56f);
            slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 34f);
            m_Marks.Insert(4, slash);

            Box("Rule 1", sheet.rectTransform, 16f, 100f, 190f, 2f, new Color32(0x1D, 0x29, 0x41, 0xFF));
            Box("Rule 2", sheet.rectTransform, 16f, 116f, 140f, 2f, new Color32(0x1D, 0x29, 0x41, 0xFF));
        }

        private void BuildLamp(RectTransform stage)
        {
            m_Lamp = HudUi.Rect("Lamp", stage);
            HudUi.Place(m_Lamp, new Vector2(0f, 1f), At(640f, 0f), new Vector2(320f * Scale, 330f * Scale));
            m_Lamp.pivot = new Vector2(0.5f, 1f);

            Box("Rod", m_Lamp, 157f, 0f, 6f, 76f, new Color32(0x19, 0x23, 0x3A, 0xFF));
            Box("Shade", m_Lamp, 118f, 76f, 84f, 28f, new Color32(0x24, 0x30, 0x49, 0xFF));
            Round("Bulb", m_Lamp, 150f, 100f, 20f, 7f, new Color(1f, 0.88f, 0.63f, 0.3f));
            m_Cone = Fade("Cone", m_Lamp, 46f, 104f, 228f, 224f, new Color(1f, 0.85f, 0.59f, Glow(ConeAlpha)), 0.16f, 0.5f);
        }

        private void BuildTable(RectTransform stage)
        {
            Box("Table", stage, 180f, 326f, 900f, 18f, new Color32(0x24, 0x30, 0x49, 0xFF));
            Round("Pool", stage, 468f, 318f, 344f, 22f, new Color(1f, 0.85f, 0.59f, Glow(0.13f)));
            Box("Leg L", stage, 206f, 344f, 14f, 62f, new Color32(0x1A, 0x24, 0x39, 0xFF));
            Box("Leg R", stage, 1040f, 344f, 14f, 62f, new Color32(0x1A, 0x24, 0x39, 0xFF));

            m_Stacks.Add(Stack(stage, 252f, new Color32(0xD8, 0xD3, 0xC4, 0xFF)));
            m_Stacks.Add(Stack(stage, 352f, new Color32(0xC9, 0xC4, 0xB6, 0xFF)));
            m_Stacks.Add(Stack(stage, 452f, new Color32(0xD8, 0xD3, 0xC4, 0xFF)));
            Box("Pile 1", stage, 700f, 302f, 86f, 24f, new Color32(0xB9, 0xB4, 0xA6, 0xFF));
            Box("Pile 2", stage, 812f, 308f, 86f, 18f, new Color32(0xA9, 0xA4, 0x96, 0xFF));

            Box("Mug", stage, 930f, 292f, 34f, 34f, new Color32(0x1F, 0x2B, 0x44, 0xFF));
            Image steam = Round("Steam", stage, 944f, 268f, 6f, 22f, new Color(0.95f, 0.94f, 0.92f, Glow(0.35f)));
            m_Steam = new Mover(steam.rectTransform, steam, steam.rectTransform.anchoredPosition, 0f);
        }

        private RectTransform Stack(RectTransform stage, float x, Color color)
        {
            RectTransform rect = Box("Stack", stage, x, 286f, 72f, 40f, color).rectTransform;
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = At(x, 326f);
            return rect;
        }

        private void BuildBoxes(RectTransform stage)
        {
            Image low = Box("Box Low", stage, 40f, 300f, 120f, 104f, new Color32(0x14, 0x1D, 0x2E, 0xFF));
            Box("Lid", low.rectTransform, 0f, 0f, 120f, 8f, new Color32(0x1F, 0x2B, 0x44, 0xFF));
            Box("Slot", low.rectTransform, 37f, 22f, 46f, 7f, new Color32(0x0A, 0x0F, 0x1A, 0xFF));
            Image high = Box("Box High", stage, 40f, 226f, 120f, 74f, new Color32(0x12, 0x1A, 0x29, 0xFF));
            Box("Lid", high.rectTransform, 0f, 0f, 120f, 8f, new Color32(0x1C, 0x27, 0x40, 0xFF));
            Box("Slot", high.rectTransform, 37f, 20f, 46f, 7f, new Color32(0x0A, 0x0F, 0x1A, 0xFF));
        }

        /// <summary>The supervisor's door: a lit pane that crops him, so only his face and cap show.</summary>
        private void BuildSupervisorDoor(RectTransform stage)
        {
            Image door = Box("Supervisor Door", stage, 1094f, 96f, 164f, 310f, new Color32(0x1C, 0x27, 0x40, 0xFF));
            Box("Panel", door.rectTransform, 3f, 3f, 158f, 304f, new Color32(0x0C, 0x13, 0x20, 0xFF));

            // Centred in the door's 164, not in the 158 inside its frame: (164 - 108) / 2.
            Image pane = Box("Pane", door.rectTransform, 28f, 29f, 108f, 84f, new Color32(0x4F, 0x60, 0x8A, 0xFF));
            pane.gameObject.AddComponent<RectMask2D>();
            Box("Rail", door.rectTransform, 28f, 125f, 108f, 4f, new Color32(0x1C, 0x27, 0x40, 0xFF));
            Round("Handle", door.rectTransform, 28f, 199f, 16f, 7f, new Color32(0x35, 0x45, 0x6A, 0xFF));

            m_Guard = HudUi.Rect("Guard", pane.rectTransform);
            HudUi.Place(m_Guard, new Vector2(0f, 1f), Vector2.zero, new Vector2(108f * Scale, 84f * Scale));

            // His arms at his sides (#3607): the pane shows his upper arms, it crops his hands and legs.
            Arms(m_Guard, 18f, 18f, 72f, 94f, new Color32(0x1A, 0x21, 0x30, 0xFF), 6f);
            Image head = Capsule("Head", m_Guard, 18f, 18f, 72f, 94f, new Color32(0x1A, 0x21, 0x30, 0xFF));
            Box("Collar", head.rectTransform, 0f, 62f, 72f, 32f, new Color32(0x22, 0x2C, 0x3E, 0xFF));

            // Two lenses with a gap between them, not one bar: a bar on a wide dark shape reads
            // as a windscreen, and the whole guard turns into the front of a van.
            Capsule("Lens L", m_Guard, 30f, 50f, 20f, 9f, new Color32(0x3C, 0x4A, 0x66, 0xFF));
            Capsule("Lens R", m_Guard, 58f, 50f, 20f, 9f, new Color32(0x3C, 0x4A, 0x66, 0xFF));
            Box("Bridge", m_Guard, 50f, 53f, 8f, 3f, new Color32(0x2A, 0x34, 0x48, 0xFF));

            // The cap is ONE silhouette - crown and peak in a single shape, the peak's lower edge
            // curved like a real one. Stacking a dome, a bar and a pill on top of each other
            // never reads as a hat, it reads as three primitives.
            Image cap = HudUi.Image("Cap", m_Guard, new Color32(0x12, 0x17, 0x22, 0xFF), CapSprite);
            HudUi.Place(cap.rectTransform, new Vector2(0f, 1f), At(8f, 2f), Of(92f, 44f));
            // As wide as the crown is at that height - any wider and it is a bar lying across
            // the cap instead of a band around it.
            Box("Cap Band", m_Guard, 23f, 26f, 62f, 5f, new Color32(0x07, 0x0A, 0x10, 0xFF));
        }

        private void TickCountingRoom(float t)
        {
            float sway = Mathf.Sin(t / 7f * Mathf.PI * 2f) * 1.1f;
            m_Lamp.localRotation = Quaternion.Euler(0f, 0f, sway);
            m_Cone.color = Alpha(m_Cone.color, Mathf.Lerp(0.78f, 1f, 0.5f + 0.5f * Mathf.Cos(t / 5.5f * Mathf.PI * 2f)) * Glow(ConeAlpha));

            for (int i = 0; i < m_Stacks.Count; i++)
            {
                float p = Repeat(t + i * 2.6f, 8f) * 100f;
                float grow = p < 18f ? 0.35f : p < 38f ? 0.6f : p < 58f ? 0.78f : 1f;
                m_Stacks[i].localScale = new Vector3(1f, grow, 1f);
            }

            for (int i = 0; i < m_Marks.Count; i++)
            {
                float p = Repeat(t - i * 0.8f, 10f) * 100f;
                float a = p < 8f ? p / 8f : p < 88f ? 1f : Mathf.Lerp(1f, 0f, (p - 88f) / 12f);
                m_Marks[i].color = Alpha(m_Marks[i].color, a);
            }

            float steam = Repeat(t, 4f);
            m_Steam.Rect.anchoredPosition = m_Steam.Home + new Vector2(0f, steam * 38f * Scale);
            m_Steam.Graphic.color = Alpha(m_Steam.Graphic.color,
                Glow(steam < 0.25f ? steam / 0.25f * 0.45f : Mathf.Lerp(0.45f, 0f, (steam - 0.25f) / 0.75f)));

            float guard = Repeat(t, 11f) * 100f;
            float x = guard < 54f ? -130f
                : guard < 68f ? Mathf.Lerp(-130f, 0f, Ease((guard - 54f) / 14f))
                : guard < 84f ? 0f
                : guard < 94f ? Mathf.Lerp(0f, 130f, Ease((guard - 84f) / 10f))
                : 130f;
            float alpha = guard < 54f ? 0f : guard < 58f ? (guard - 54f) / 4f * 0.92f : guard < 94f ? 0.92f : guard < 97f ? Mathf.Lerp(0.92f, 0f, (guard - 94f) / 3f) : 0f;
            m_Guard.anchoredPosition = new Vector2(x * Scale, 0f);
            SetAlpha(m_Guard, alpha);
        }

        #endregion

        #region Drawing helpers

        private static Vector2 At(float x, float y)
        {
            return new Vector2(x * Scale, -y * Scale);
        }

        private static Vector2 Of(float w, float h)
        {
            return new Vector2(w * Scale, h * Scale);
        }

        private static float Repeat(float t, float period)
        {
            return Mathf.Repeat(t, period) / period;
        }

        /// <summary>The ease the design uses on every step (cubic-bezier(.45, 0, .45, 1)).</summary>
        private static float Ease(float p)
        {
            p = Mathf.Clamp01(p);
            return p * p * (3f - 2f * p);
        }

        private static Color Alpha(Color color, float a)
        {
            color.a = Mathf.Clamp01(a);
            return color;
        }

        private static void SetAlpha(RectTransform rect, float alpha)
        {
            var group = rect.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = rect.gameObject.AddComponent<CanvasGroup>();
            }

            group.alpha = Mathf.Clamp01(alpha);
        }

        private static Color32 Body(int index)
        {
            Color32[] bodies =
            {
                new Color32(0x25, 0x30, 0x44, 0xFF),
                new Color32(0x1F, 0x2A, 0x3C, 0xFF),
                new Color32(0x22, 0x2E, 0x42, 0xFF),
                new Color32(0x1C, 0x26, 0x38, 0xFF),
                new Color32(0x23, 0x2F, 0x42, 0xFF),
            };
            return bodies[Mathf.Abs(index) % bodies.Length];
        }

        private static Image Box(string name, Transform parent, float x, float y, float w, float h, Color color)
        {
            Image image = HudUi.Image(name, parent, color);
            HudUi.Place(image.rectTransform, new Vector2(0f, 1f), At(x, y), Of(w, h));
            return image;
        }

        private static Image Round(string name, Transform parent, float x, float y, float w, float h, Color color)
        {
            Image image = HudUi.Image(name, parent, color, HudUi.Circle);
            HudUi.Place(image.rectTransform, new Vector2(0f, 1f), At(x, y), Of(w, h));
            return image;
        }

        /// <summary>Light that fades out downward - never a flat wedge with hard edges.</summary>
        private static Image Fade(string name, Transform parent, float x, float y, float w, float h, Color color,
            float topHalf = 0.5f, float bottomHalf = 0.5f)
        {
            Image image = HudUi.Image(name, parent, color, GlowSprite(topHalf, bottomHalf));
            HudUi.Place(image.rectTransform, new Vector2(0f, 1f), At(x, y), Of(w, h));
            return image;
        }

        /// <summary>A capsule as the voters are built: round at both ends, radius = half the width.</summary>
        private static Image Capsule(string name, Transform parent, float x, float y, float w, float h, Color color)
        {
            Image image = HudUi.Image(name, parent, color, CapsuleSprite(h / w));
            HudUi.Place(image.rectTransform, new Vector2(0f, 1f), At(x, y), Of(w, h));
            return image;
        }

        /// <summary>One of the capsule people: body, collar, trousers, eyes, an optional cap and its arms (#3607) - sitting, so no legs: those hang in front of the bench (HangingLegs).</summary>
        private RectTransform Capsule(RectTransform parent, float x, float y, float w, Color32 body, bool eyes, Color? cap)
        {
            RectTransform wrap = CapsuleBody(parent, x, y, w, body, eyes, cap);
            Arms(wrap, 0f, 0f, w, w * 1.6f, body, 3f);
            return wrap;
        }

        /// <summary>
        /// A capsule person of the queue on its own short legs, seen from the side as it walks to
        /// the door on the right (#3607): one eye and the nose on the door side, the cap's peak
        /// pointing there, the near arm hanging at the middle of the body in front of it, the far
        /// arm behind it, the legs one behind the other with the feet pointing to the door. Seen
        /// from the front - two arms, two feet side by side - the queue faced the wall.
        /// <paramref name="limbs"/> to walk them: ArmR and LegR are the near ones, ArmL and LegL the far ones.
        /// </summary>
        private RectTransform Capsule(RectTransform parent, float x, float y, float w, Color32 body, bool eyes, Color? cap, out Limbs limbs)
        {
            RectTransform wrap = CapsuleBody(parent, x, y, w, body, false, null);
            float h = w * 1.6f;
            var shape = (RectTransform)wrap.Find("Body");
            if (eyes)
            {
                Round("Eye", shape, w * ProfileEyeX, h * 0.26f, 7f, 7f, new Color(0.95f, 0.95f, 0.92f, 0.28f));
            }

            Round("Nose", wrap, w * ProfileNoseX, h * 0.29f, w * 0.15f, w * 0.12f, Hands);
            if (cap.HasValue)
            {
                Capsule("Cap", wrap, w * 0.1f, -h * 0.06f, w * 0.74f, h * 0.15f, cap.Value);
                Box("Peak", wrap, w * 0.62f, h * 0.05f, w * 0.5f, h * 0.045f, cap.Value);
            }

            limbs = new Limbs
            {
                LegR = ProfileLeg("Leg R", wrap, w * NearLegX, w, h, Trousers, Shoes),
                LegL = ProfileLeg("Leg L", wrap, w * FarLegX, w, h, Far(Trousers), Far(Shoes)),
                ArmL = Limb("Arm L", wrap, w * FarArmX, h * ShoulderY, w * ArmWidth, h * ArmLength, Far(Sleeve(body)), w * HandSize, Far(Hands)),
            };

            // Behind the body, the far ones furthest back.
            limbs.LegR.SetAsFirstSibling();
            limbs.LegL.SetAsFirstSibling();
            limbs.ArmL.SetAsFirstSibling();

            // The near arm in front of it, at the middle of the side the viewer sees.
            limbs.ArmR = Limb("Arm R", wrap, w * 0.5f, h * ShoulderY, w * ArmWidth, h * ArmLength, Near(body), w * HandSize, Hands);
            return wrap;
        }

        /// <summary>In profile: where the eye and the nose sit across the body (of its width) - on the door side.</summary>
        private const float ProfileEyeX = 0.68f;
        private const float ProfileNoseX = 0.9f;

        /// <summary>In profile: the near leg a little ahead of the far one, the far arm a little behind the near one (of the body's width).</summary>
        private const float NearLegX = 0.6f;
        private const float FarLegX = 0.38f;
        private const float FarArmX = 0.42f;

        /// <summary>The near sleeve, in front of the body: a shade lighter than it, or it disappears into it.</summary>
        private static Color32 Near(Color32 body)
        {
            return Color32.Lerp(body, new Color32(0x45, 0x55, 0x74, 0xFF), 0.45f);
        }

        /// <summary>A far limb: a shade darker than the near one, as if in the body's shadow.</summary>
        private static Color32 Far(Color32 color)
        {
            return Color32.Lerp(color, new Color32(0x0A, 0x0F, 0x1A, 0xFF), 0.35f);
        }

        /// <summary>A leg seen from the side: hanging from the hip, the foot pointing forward - to the door on the right.</summary>
        private static RectTransform ProfileLeg(string name, RectTransform parent, float x, float w, float h, Color32 trousers, Color32 shoes)
        {
            float legW = w * LegWidth;
            RectTransform leg = Limb(name, parent, x, h * HipY, legW, h * LegLength, trousers, 0f, shoes);
            float footW = w * ProfileFootWidth;
            float footH = h * FootHeight;
            Round("Foot", leg, legW * 0.5f - footW * 0.3f, h * LegLength - footH * 0.5f, footW, footH, shoes);
            return leg;
        }

        /// <summary>A foot seen from the side is longer than one seen from the front.</summary>
        private const float ProfileFootWidth = 0.34f;

        #region Arms and legs (#3607)

        /// <summary>Where the floor meets the wall (the skirting's lower edge): the feet of the capsule people stand there.</summary>
        private const float FloorY = 404f;

        /// <summary>The top of the bench's seat in the corridor (design px).</summary>
        private const float SeatY = 348f;

        /// <summary>How far the sitting people sink behind the seat's front edge (design px).</summary>
        private const float SitDepth = 10f;

        /// <summary>How far above the seat the sitting people's legs start, inside their trousers (design px).</summary>
        private const float KneeRise = 6f;

        /// <summary>
        /// The shins of the sitting people, of their body's height (#3607): short legs, as the
        /// standing ones have - their feet dangle above the floor. Down to the floor, they were
        /// nearly three times as long as a standing one's legs.
        /// </summary>
        public const float SittingShinLength = 0.4f;

        /// <summary>The shoulders: this far down the body (of its height); the arms are this long and this thick (of its height and width).</summary>
        private const float ShoulderY = 0.4f;
        private const float ArmLength = 0.36f;
        private const float ArmWidth = 0.15f;
        private const float HandSize = 0.21f;

        /// <summary>How far an arm's middle sits outside the body's edge, in arm widths: most of the arm shows, its top stays behind the body.</summary>
        private const float ArmOut = 0.1f;

        /// <summary>The hips: the legs start inside the bottom of the body. Short legs, as the voters have; the feet a flat oval.</summary>
        private const float HipY = 0.88f;
        private const float LegLength = 0.2f;
        private const float LegWidth = 0.2f;
        private const float LegX = 0.32f;
        private const float FootWidth = 0.3f;
        private const float FootHeight = 0.075f;

        /// <summary>The sleeves a shade darker than the body, the trousers and shoes as dark as the room; the hands a dimmed skin.</summary>
        private static readonly Color32 Trousers = new(0x17, 0x20, 0x32, 0xFF);
        private static readonly Color32 Shoes = new(0x0E, 0x14, 0x20, 0xFF);
        private static readonly Color32 Hands = new(0x55, 0x4F, 0x55, 0xFF);

        /// <summary>The y (design px) of a standing capsule person <paramref name="w"/> wide whose feet are on the floor.</summary>
        public static float StandingY(float w)
        {
            float h = w * 1.6f;
            return FloorY - h * (HipY + LegLength) - h * FootHeight * 0.5f;
        }

        private static Color32 Sleeve(Color32 body)
        {
            return Color32.Lerp(body, new Color32(0x0A, 0x0F, 0x1A, 0xFF), 0.3f);
        }

        /// <summary>
        /// Both arms of a capsule person whose body is the box <paramref name="x"/>, <paramref name="y"/>,
        /// <paramref name="w"/> x <paramref name="h"/> in <paramref name="parent"/>: hanging at its sides
        /// from the shoulders, <paramref name="spread"/> degrees outwards, a round hand at the end.
        /// Behind the body, so the shoulders disappear into it.
        /// </summary>
        private static Limbs Arms(RectTransform parent, float x, float y, float w, float h, Color32 body, float spread)
        {
            float width = w * ArmWidth;
            float shoulder = y + h * ShoulderY;
            var limbs = new Limbs
            {
                // Just outside the body's edge: hanging behind it, they would only show their hands.
                ArmL = Limb("Arm L", parent, x - width * ArmOut, shoulder, width, h * ArmLength, Sleeve(body), w * HandSize, Hands),
                ArmR = Limb("Arm R", parent, x + w + width * ArmOut, shoulder, width, h * ArmLength, Sleeve(body), w * HandSize, Hands),
            };
            limbs.ArmL.localRotation = Quaternion.Euler(0f, 0f, -spread);
            limbs.ArmR.localRotation = Quaternion.Euler(0f, 0f, spread);
            limbs.ArmL.SetAsFirstSibling();
            limbs.ArmR.SetAsFirstSibling();
            return limbs;
        }

        private static RectTransform Leg(string name, RectTransform parent, float x, float y, float w, float h)
        {
            RectTransform leg = Limb(name, parent, x, y, w * LegWidth, h * LegLength, Trousers, 0f, Shoes);
            float footW = w * FootWidth;
            float footH = h * FootHeight;
            Round("Foot", leg, (w * LegWidth - footW) * 0.5f, h * LegLength - footH * 0.5f, footW, footH, Shoes);
            return leg;
        }

        /// <summary>
        /// The shins of a capsule person <paramref name="w"/> wide sitting at <paramref name="x"/>:
        /// from the seat (<paramref name="seatY"/>) straight down, SittingShinLength of its height,
        /// the feet hanging above the floor.
        /// </summary>
        private static Limbs HangingLegs(RectTransform stage, float x, float w, float seatY)
        {
            float h = w * 1.6f;
            float length = h * SittingShinLength;
            var limbs = new Limbs
            {
                LegL = Limb("Shin L", stage, x + w * LegX, seatY, w * LegWidth, length, Trousers, 0f, Shoes),
                LegR = Limb("Shin R", stage, x + w * (1f - LegX), seatY, w * LegWidth, length, Trousers, 0f, Shoes),
            };
            foreach (RectTransform leg in new[] { limbs.LegL, limbs.LegR })
            {
                float footW = w * FootWidth;
                float footH = h * FootHeight;
                Round("Foot", leg, (w * LegWidth - footW) * 0.5f, length - footH * 0.5f, footW, footH, Shoes);
            }

            return limbs;
        }

        /// <summary>
        /// One arm or leg: a capsule <paramref name="w"/> x <paramref name="h"/> hanging from the point
        /// <paramref name="x"/>, <paramref name="y"/> (its pivot, so it swings around it) with an
        /// optional round end (a hand) of <paramref name="end"/> across.
        /// </summary>
        private static RectTransform Limb(string name, RectTransform parent, float x, float y, float w, float h, Color color, float end, Color endColor)
        {
            RectTransform limb = Capsule(name, parent, x - w * 0.5f, y, w, h, color).rectTransform;
            limb.pivot = new Vector2(0.5f, 1f);
            limb.anchoredPosition = At(x, y);
            if (end > 0f)
            {
                Round("Hand", limb, (w - end) * 0.5f, h - end * 0.75f, end, end, endColor);
            }

            return limb;
        }

        #endregion

        /// <summary>The body of a capsule person: body, collar, trousers, eyes and an optional cap.</summary>
        private RectTransform CapsuleBody(RectTransform parent, float x, float y, float w, Color32 body, bool eyes, Color? cap)
        {
            float h = w * 1.6f;
            RectTransform wrap = HudUi.Rect("Capsule", parent);
            HudUi.Place(wrap, new Vector2(0f, 1f), At(x, y), Of(w, h));

            Image shape = HudUi.Image("Body", wrap, body, CapsuleSprite(1.6f));
            HudUi.Fill(shape.rectTransform);
            var mask = shape.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;

            Box("Outfit", shape.rectTransform, 0f, h * 0.49f, w, h * 0.17f, new Color32(0x1C, 0x26, 0x39, 0xFF));
            Box("Legs", shape.rectTransform, 0f, h * 0.66f, w, h * 0.34f, new Color32(0x17, 0x20, 0x32, 0xFF));
            if (eyes)
            {
                Round("Eye L", shape.rectTransform, w * 0.28f, h * 0.26f, 7f, 7f, new Color(0.95f, 0.95f, 0.92f, 0.28f));
                Round("Eye R", shape.rectTransform, w * 0.62f, h * 0.26f, 7f, 7f, new Color(0.95f, 0.95f, 0.92f, 0.28f));
            }

            if (cap.HasValue)
            {
                Capsule("Cap", wrap, w * 0.12f, -h * 0.06f, w * 0.76f, h * 0.15f, cap.Value);
                Box("Peak", wrap, w * 0.48f, h * 0.05f, w * 0.44f, h * 0.05f, cap.Value);
            }

            return wrap;
        }

        private void Motes(RectTransform stage, Color color, float[] xs, float[] ys)
        {
            for (int i = 0; i < xs.Length; i++)
            {
                Image mote = Round("Mote", stage, xs[i], ys[i], 3f, 3f, color);
                m_Motes.Add(new Mover(mote.rectTransform, mote, mote.rectTransform.anchoredPosition, i * 3.3f));
            }
        }

        /// <summary>
        /// Light falling from a lamp: a trapezoid that is <paramref name="topHalf"/> of the width
        /// at the lamp and <paramref name="bottomHalf"/> at the floor, bright at the top and gone
        /// at the bottom, with soft sides. A flat box with hard edges reads as a slab, not as
        /// light - that is the one mistake this shape exists to prevent.
        /// </summary>
        private static Sprite GlowSprite(float topHalf, float bottomHalf)
        {
            int key = Mathf.RoundToInt(topHalf * 100f) * 1000 + Mathf.RoundToInt(bottomHalf * 100f);
            if (s_Glows.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            const int width = 96;
            const int height = 128;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            for (int y = 0; y < height; y++)
            {
                float up = y / (float)(height - 1);
                float half = Mathf.Lerp(bottomHalf, topHalf, up);
                float down = Mathf.Pow(up, 1.3f);
                for (int x = 0; x < width; x++)
                {
                    float d = Mathf.Abs(x / (float)(width - 1) - 0.5f);
                    float edge = Mathf.Clamp01((half - d) / 0.06f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, down * edge));
                }
            }

            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new UnityEngine.Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = HideFlags.DontSave;
            s_Glows[key] = sprite;
            return sprite;
        }

        /// <summary>
        /// A peaked cap seen from the front, as one shape: a crown that widens towards the band
        /// and a peak whose lower edge curves down in the middle and lifts at the ends.
        /// </summary>
        private static Sprite CapSprite
        {
            get
            {
                if (s_Cap != null)
                {
                    return s_Cap;
                }

                const int w = 128;
                const int h = 96;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.DontSave,
                };
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float px = x + 0.5f;
                        float py = y + 0.5f;

                        // The peak: thick in the middle, running out to a point at both ends -
                        // its lower edge dips, its upper edge is almost straight, and where the
                        // two meet the peak ends. A bar with the same outline is a plank.
                        // Only a little wider than the crown: seen head on, the peak points at the
                        // viewer and is foreshortened. Reaching out to both sides makes it a brim
                        // and the cap a bowler hat.
                        float nx = (px - w * 0.5f) / 48f;
                        float peak = 0f;
                        if (Mathf.Abs(nx) < 1f)
                        {
                            float bottom = 13f + 15f * nx * nx;
                            float top = 33f - 3f * nx * nx;
                            peak = Mathf.Clamp01(Mathf.Min(py - bottom, top - py) / 1.5f);
                        }

                        // The crown: nearly straight sides from the band upwards, a touch narrower
                        // at the top and only rounded over the last few rows. An ellipse here
                        // gives a bowler hat, not a service cap.
                        float crown = 0f;
                        if (py >= 27f && py <= 74f)
                        {
                            float half = Mathf.Lerp(43f, 36f, Mathf.InverseLerp(27f, 74f, py));
                            if (py > 64f)
                            {
                                float k = (py - 64f) / 10f;
                                half *= Mathf.Sqrt(Mathf.Max(0f, 1f - k * k));
                            }

                            crown = Mathf.Clamp01((half - Mathf.Abs(px - w * 0.5f)) / 1.5f);
                        }

                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Max(peak, crown)));
                    }
                }

                tex.Apply();
                s_Cap = Sprite.Create(tex, new UnityEngine.Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f);
                s_Cap.hideFlags = HideFlags.DontSave;
                return s_Cap;
            }
        }

        /// <summary>A stadium shape of the given height-to-width ratio, cached per ratio.</summary>
        private static Sprite CapsuleSprite(float ratio)
        {
            int key = Mathf.Clamp(Mathf.RoundToInt(ratio * 10f), 1, 40);
            if (s_Capsules.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            const int width = 96;
            int height = Mathf.Max(8, Mathf.RoundToInt(width * (key / 10f)));
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };

            // Round at both ends of the longer side: standing for a voter, lying for a cap peak.
            float r = Mathf.Min(width, height) * 0.5f;
            bool standing = height >= width;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    Vector2 centre = standing
                        ? new Vector2(r, Mathf.Clamp(py, r, height - r))
                        : new Vector2(Mathf.Clamp(px, r, width - r), r);
                    float d = Vector2.Distance(new Vector2(px, py), centre);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
                }
            }

            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new UnityEngine.Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = HideFlags.DontSave;
            s_Capsules[key] = sprite;
            return sprite;
        }

        #endregion

        /// <summary>The arms and legs of one capsule person (#3607), to swing them.</summary>
        private sealed class Limbs
        {
            public RectTransform ArmL;
            public RectTransform ArmR;
            public RectTransform LegL;
            public RectTransform LegR;
        }

        /// <summary>One moving piece: where it started, how far its loop is shifted.</summary>
        private readonly struct Mover
        {
            public Mover(RectTransform rect, Graphic graphic, Vector2 home, float delay)
            {
                Rect = rect;
                Graphic = graphic;
                Home = home;
                Delay = delay;
            }

            public RectTransform Rect { get; }

            public Graphic Graphic { get; }

            public Vector2 Home { get; }

            public float Delay { get; }
        }
    }
}

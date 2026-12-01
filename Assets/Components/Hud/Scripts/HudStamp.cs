using System;
using UnityEngine;
using UnityEngine.UI;

namespace Hud
{
    /**
     * How a stamp moves (#3641) - pure, so it can be measured in EditMode (HudStampTests).
     *
     * It slams in: twice its size at first, its own size after LandSeconds. Then it stands, and
     * for the last fade seconds of its time it fades out (0: it is simply gone at the end, as
     * the counting table's stamps always were).
     */
    public static class StampMotion
    {
        /// <summary>How long the stamp takes from twice its size down onto the screen (s).</summary>
        public const float LandSeconds = 0.22f;

        /// <summary>Its size when it appears, as a multiple of its own.</summary>
        public const float StartScale = 2f;

        /// <summary>Its scale <paramref name="age"/> seconds after it was shown: 2 down to 1, then 1.</summary>
        public static float Scale(float age)
        {
            return Mathf.Lerp(StartScale, 1f, Mathf.Clamp01(age / LandSeconds));
        }

        /// <summary>Whether a stamp shown for <paramref name="seconds"/> is still up at <paramref name="age"/>.</summary>
        public static bool IsUp(float age, float seconds)
        {
            return age >= 0f && age < seconds;
        }

        /// <summary>
        /// Its opacity at <paramref name="age"/>: full, and over the last <paramref name="fade"/>
        /// seconds of <paramref name="seconds"/> down to nothing. 0 once it is over.
        /// </summary>
        public static float Alpha(float age, float seconds, float fade)
        {
            if (!IsUp(age, seconds))
            {
                return 0f;
            }

            if (fade <= 0f)
            {
                return 1f;
            }

            return Mathf.Clamp01((seconds - age) / fade);
        }

        /// <summary>It has come down onto the screen - the moment its sound belongs to.</summary>
        public static bool HasLanded(float age)
        {
            return age >= LandSeconds;
        }
    }

    /**
     * The stamp the HUD slams onto the screen (#3641): a dark box with a coloured frame, tilted
     * 5°, a big title in the frame's colour and a white line under it - SIGNED at the counting
     * table, and CAUGHT / INNOCENT for a report. One component, so all of them share the look
     * and the motion (StampMotion).
     *
     * Knows nothing of the game: the owner says what it reads and in which colour (Show) and
     * whether it may be seen at all (Tick, every frame - at the table only while the player sits
     * there, in the hall only while the HUD is up). The time runs on unscaled time, so a stamp
     * stands the same whether the clock runs fast or not.
     *
     * Landed is raised once per Show, when the stamp has come down - whether it may be seen or
     * not: the sound of a report must not depend on where the camera looks.
     */
    public class HudStamp : MonoBehaviour
    {
        /// <summary>The stamp's own size (canvas units) - the size SIGNED has always had.</summary>
        public static readonly Vector2 DefaultSize = new(640f, 170f);

        /// <summary>The tilt (degrees).</summary>
        public const float Tilt = 5f;

        private const int TitleSize = 70;
        private const int SubSize = 32;
        private const int SubSizeMin = 20;

        private CanvasGroup m_Group;
        private Image m_Frame;
        private Text m_Title;
        private Text m_Sub;
        private float m_ShownAt = float.NegativeInfinity;
        private float m_Seconds;
        private float m_Fade;
        private bool m_Landed = true;

        /// <summary>The stamp has come down onto the screen (once per Show).</summary>
        public event Action Landed;

        /// <summary>The title it reads now (for tests and probes).</summary>
        public string Title => m_Title != null ? m_Title.text : string.Empty;

        /// <summary>The line under the title.</summary>
        public string Sub => m_Sub != null ? m_Sub.text : string.Empty;

        /// <summary>The colour of the title and the frame.</summary>
        public Color Color => m_Frame != null ? m_Frame.color : Color.clear;

        /// <summary>
        /// Builds a stamp under <paramref name="parent"/>, its centre <paramref name="offset"/>
        /// above (below) the parent's centre. Hidden until Show.
        /// </summary>
        public static HudStamp Create(string name, Transform parent, Font titleFont, Font subFont, Vector2 offset)
        {
            RectTransform rect = HudUi.Rect(name, parent);
            HudUi.Place(rect, new Vector2(0.5f, 0.5f), offset, DefaultSize);
            rect.localRotation = Quaternion.Euler(0f, 0f, Tilt);

            var stamp = rect.gameObject.AddComponent<HudStamp>();
            stamp.m_Group = rect.gameObject.AddComponent<CanvasGroup>();
            stamp.m_Group.interactable = false;
            stamp.m_Group.blocksRaycasts = false;

            Image box = HudUi.Image("Box", rect, new Color(0f, 0f, 0f, 0.7f));
            HudUi.Fill(box.rectTransform);
            stamp.m_Frame = HudUi.Image("Frame", rect, Color.white, HudUi.Frame);
            HudUi.Fill(stamp.m_Frame.rectTransform);

            float width = DefaultSize.x - 20f;
            stamp.m_Title = HudUi.Text("Title", rect, titleFont, TitleSize, Color.white, TextAnchor.MiddleCenter);
            HudUi.Place(stamp.m_Title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(width, 86f));

            // A long line (the forger's: what he brought and what it took off the suspicion)
            // gets smaller rather than running over the frame.
            stamp.m_Sub = HudUi.Text("Sub", rect, subFont, SubSize, Color.white, TextAnchor.MiddleCenter);
            HudUi.Place(stamp.m_Sub.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(width, 44f));

            rect.gameObject.SetActive(false);
            return stamp;
        }

        /// <summary>Whether it is up right now (shown and not over yet).</summary>
        public bool IsUp => IsUpAt(Time.unscaledTime);

        /// <summary>Whether it is up at the time <paramref name="now"/> (unscaled seconds; for tests).</summary>
        public bool IsUpAt(float now) => StampMotion.IsUp(now - m_ShownAt, m_Seconds);

        /// <summary>
        /// Slams the stamp in: <paramref name="title"/> in <paramref name="color"/> (the frame
        /// too) over <paramref name="sub"/> in white, for <paramref name="seconds"/>, the last
        /// <paramref name="fade"/> of them fading out. A stamp still up is replaced.
        /// </summary>
        public void Show(Color color, string title, string sub, float seconds, float fade = 0f)
        {
            Show(color, title, sub, seconds, fade, Time.unscaledTime);
        }

        /// <summary>As above, at the time <paramref name="now"/> (unscaled seconds; for tests).</summary>
        public void Show(Color color, string title, string sub, float seconds, float fade, float now)
        {
            m_Frame.color = m_Title.color = color;
            m_Title.text = title ?? string.Empty;
            m_Sub.text = sub ?? string.Empty;
            m_Sub.fontSize = FitSize(m_Sub.preferredWidth * SubSize / Mathf.Max(1, m_Sub.fontSize), m_Sub.rectTransform.sizeDelta.x);
            m_Seconds = Mathf.Max(0f, seconds);
            m_Fade = Mathf.Clamp(fade, 0f, m_Seconds);
            m_ShownAt = now;
            m_Landed = false;
        }

        /// <summary>The size of the line under the title (pt).</summary>
        public int SubFontSize => m_Sub != null ? m_Sub.fontSize : 0;

        /// <summary>
        /// The size of the line under the title: its own 32 pt while a line <paramref name="widthAt32"/>
        /// wide (at 32 pt) fits <paramref name="room"/>, smaller as far as it must - 20 pt at the least.
        /// </summary>
        public static int FitSize(float widthAt32, float room)
        {
            if (widthAt32 <= room || widthAt32 <= 0f)
            {
                return SubSize;
            }

            return Mathf.Max(SubSizeMin, Mathf.FloorToInt(SubSize * room / widthAt32));
        }

        /// <summary>Takes it off the screen at once.</summary>
        public void Hide()
        {
            m_ShownAt = float.NegativeInfinity;
            m_Landed = true;
            gameObject.SetActive(false);
        }

        /// <summary>Moves it on: call every frame. <paramref name="visible"/>: whether the owner lets it be seen now.</summary>
        public void Tick(bool visible)
        {
            Tick(visible, Time.unscaledTime);
        }

        /// <summary>As above, at the time <paramref name="now"/> (unscaled seconds; for tests).</summary>
        public void Tick(bool visible, float now)
        {
            float age = now - m_ShownAt;
            bool up = StampMotion.IsUp(age, m_Seconds);
            if (!m_Landed && (StampMotion.HasLanded(age) || !up))
            {
                m_Landed = true;
                Landed?.Invoke();
            }

            bool shown = up && visible;
            if (gameObject.activeSelf != shown)
            {
                gameObject.SetActive(shown);
            }

            if (!shown)
            {
                return;
            }

            transform.localScale = Vector3.one * StampMotion.Scale(age);
            m_Group.alpha = StampMotion.Alpha(age, m_Seconds, m_Fade);
        }
    }
}

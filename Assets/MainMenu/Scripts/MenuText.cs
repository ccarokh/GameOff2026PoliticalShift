using System;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace PoliticalShift.Menus
{
    /**
     * Keeps a Text filled with an entry of the "Menu" table (#3629): it arrives when the
     * table has loaded and comes again after a language change. An optional format turns
     * the entry into the shown text - placeholders, upper case. Refresh() runs the format
     * again when its values changed (the day of the savegame, a name that arrived later).
     */
    public class MenuText : MonoBehaviour
    {
        public const string Table = "Menu";

        private Text m_Text;
        private LocalizedString m_String;
        private Func<string, string> m_Format;
        private string m_Value = string.Empty;
        private bool m_Listening;

        /// <summary>The entry as the table gives it, before the format.</summary>
        public string Value => m_Value;

        /// <summary>Fills <paramref name="text"/> with <paramref name="key"/> of the Menu table.</summary>
        public static MenuText Bind(Text text, string key, Func<string, string> format = null)
        {
            return Bind(text, new LocalizedString(Table, key), format);
        }

        /// <summary>Fills <paramref name="text"/> with <paramref name="localized"/> (any table).</summary>
        public static MenuText Bind(Text text, LocalizedString localized, Func<string, string> format = null)
        {
            var binding = text.gameObject.AddComponent<MenuText>();
            binding.m_Text = text;
            binding.m_String = localized;
            binding.m_Format = format;
            binding.Listen(true);
            return binding;
        }

        /// <summary>Upper case, the way menu rows and chips are set.</summary>
        public static string Upper(string value)
        {
            return string.IsNullOrEmpty(value) ? string.Empty : value.ToUpper(PoliticalShift.Hud.HudTexts.Culture);
        }

        /// <summary>Replaces {0}, {1} ... in <paramref name="text"/> with <paramref name="values"/>.</summary>
        public static string Fill(string text, params object[] values)
        {
            if (string.IsNullOrEmpty(text) || values == null)
            {
                return text ?? string.Empty;
            }

            for (int i = 0; i < values.Length; i++)
            {
                text = text.Replace("{" + i + "}", values[i] != null ? values[i].ToString() : string.Empty);
            }

            return text;
        }

        /// <summary>Shows the text again with the current values of the format.</summary>
        public void Refresh()
        {
            if (m_Text != null)
            {
                m_Text.text = m_Format != null ? m_Format(m_Value) : m_Value;
            }
        }

        private void OnEnable()
        {
            Listen(true);
        }

        private void OnDisable()
        {
            Listen(false);
        }

        private void OnDestroy()
        {
            Listen(false);
        }

        private void Listen(bool on)
        {
            if (m_String == null || m_Listening == on)
            {
                return;
            }

            // An inactive object stays silent until it is shown - its Awake/OnEnable have not run.
            if (on && !isActiveAndEnabled)
            {
                return;
            }

            m_Listening = on;
            if (on)
            {
                m_String.StringChanged += OnChanged;
            }
            else
            {
                m_String.StringChanged -= OnChanged;
            }
        }

        private void OnChanged(string value)
        {
            m_Value = value ?? string.Empty;
            Refresh();
        }
    }
}

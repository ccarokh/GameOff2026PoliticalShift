using System;
using System.Globalization;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace PoliticalShift.Hud
{
    /**
     * The texts of the HUD from the string table "Hud" in the current language, with
     * string.Format placeholders ({0}, {1}) filled in the language's number format.
     * Changed comes when the table has loaded or the language changed - the HUD then
     * builds its texts again. Everything shown in the HUD goes through here; only the
     * channel logo "CTV 24" is the same in every language.
     */
    public sealed class HudTexts : IDisposable
    {
        public const string TableName = "Hud";

        private readonly StringTableHandler m_Handler;

        public HudTexts()
        {
            m_Handler = new StringTableHandler(new LocalizedStringTable { TableReference = TableName });
            m_Handler.LocalizationTableLoaded += OnLoaded;
        }

        /// <summary>The table has loaded (again): texts may have changed.</summary>
        public event Action Changed;

        public bool IsReady => m_Handler.StringTable != null;

        /// <summary>Number and date format of the current language.</summary>
        public static CultureInfo Culture
        {
            get
            {
                var operation = LocalizationSettings.SelectedLocaleAsync;
                Locale locale = operation.IsDone ? operation.Result : null;
                return locale != null ? locale.Identifier.CultureInfo ?? CultureInfo.InvariantCulture : CultureInfo.InvariantCulture;
            }
        }

        /// <summary>The text for <paramref name="key"/>; empty while the table is loading.</summary>
        public string Get(string key, params object[] args)
        {
            string text = m_Handler.GetLocalizedTextFor(key, null) ?? string.Empty;
            if (args == null || args.Length == 0 || text.Length == 0)
            {
                return text;
            }

            try
            {
                return string.Format(Culture, text, args);
            }
            catch (FormatException)
            {
                return text;
            }
        }

        /// <summary>Money in the language's format: "€37" / "37 €", with a real minus for debt.</summary>
        public string Money(int amount)
        {
            string number = Math.Abs(amount).ToString("N0", Culture);
            return (amount < 0 ? "−" : string.Empty) + Get("money", number);
        }

        /// <summary>A signed amount: "+€12" / "+12 €", "−€20" / "−20 €"; zero without a sign.</summary>
        public string SignedMoney(int amount)
        {
            string sign = amount < 0 ? "−" : amount > 0 ? "+" : string.Empty;
            return sign + Get("money", Math.Abs(amount).ToString("N0", Culture));
        }

        public string Number(int value)
        {
            return value.ToString("N0", Culture);
        }

        /// <summary>A percentage with one decimal, without the % sign: "52.4" / "52,4".</summary>
        public string Percent(float value)
        {
            return value.ToString("0.0", Culture);
        }

        public void Dispose()
        {
            m_Handler.LocalizationTableLoaded -= OnLoaded;
            m_Handler.Dispose();
        }

        private void OnLoaded()
        {
            Changed?.Invoke();
        }
    }
}

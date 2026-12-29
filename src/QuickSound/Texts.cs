using System.Globalization;

namespace QuickSound
{
    internal static class Texts
    {
        public static bool French { get; private set; }

        /// <param name="language">"fr", "en" or "auto" (the language of Windows).</param>
        public static void Use(string language) =>
            French = language == "fr" || (language != "en" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr");

        public static string T(string french, string english) => French ? french : english;

        public static string Percent(int value) => value + T(" %", "%");
    }
}

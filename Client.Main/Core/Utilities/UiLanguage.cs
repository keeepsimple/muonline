namespace Client.Main.Core.Utilities
{
    /// <summary>
    /// Interface language chosen in the settings window (saved with the other options). Only texts written with
    /// <see cref="T"/> are translated; everything else, including text_eng.bmd, stays English.
    /// Server messages follow the account language instead, set in chat with "/language vi".
    /// </summary>
    public static class UiLanguage
    {
        public static readonly string[] Names = { "English", "Tiếng Việt" };

        public static bool Vietnamese { get; set; }

        public static string T(string english, string vietnamese) => Vietnamese ? vietnamese : english;
    }
}

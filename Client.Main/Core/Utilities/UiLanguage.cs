using System;
using System.Collections.Generic;
using System.Text.Json;
using Client.Main.Data;

namespace Client.Main.Core.Utilities
{
    /// <summary>
    /// Interface language chosen in the settings window (saved with the other options); the single place that knows it.
    /// Text is translated with <see cref="T"/> (written in place), <see cref="Name"/> (item, skill, monster, map and class
    /// names from names_vi.json), <c>LabelControl.TextVi</c> and text_vi.json (<see cref="GlobalText"/>).
    /// Server messages follow the account language instead: the client sends "/language vi" or "/language en".
    /// </summary>
    public static class UiLanguage
    {
        public static readonly string[] Names = { "English", "Tiếng Việt" };

        private static bool _vietnamese;
        private static readonly Lazy<Dictionary<string, string>> s_names = new(() => LoadJson("names_vi.json"));

        /// <summary>Raised when <see cref="Vietnamese"/> actually changes. Static: unsubscribe in Dispose.</summary>
        public static event Action Changed;

        /// <summary>Incremented on every change. Cheap alternative to <see cref="Changed"/> for short-lived controls: remember it and rebuild when it differs.</summary>
        public static int Version { get; private set; }

        public static bool Vietnamese
        {
            get => _vietnamese;
            set
            {
                if (_vietnamese == value)
                    return;
                _vietnamese = value;
                Version++;
                Changed?.Invoke();
            }
        }

        public static string T(string english, string vietnamese) => Vietnamese ? vietnamese : english;

        /// <summary>Vietnamese name for an English item/skill/monster/map/class name; the input itself when not Vietnamese or unknown.</summary>
        public static string Name(string english)
        {
            if (!Vietnamese || string.IsNullOrEmpty(english))
                return english;
            var table = s_names.Value;
            if (table.TryGetValue(english, out var vi))
                return vi;
            if (!HasOddWhitespace(english))
                return english;
            // Client data has stray spaces ("Hyon ", "Dark  Steed"): look up the normalised text once per distinct input.
            return s_normalized.GetOrAdd(english, e => table.TryGetValue(NormalizeSpaces(e), out var v) ? v : e);
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> s_normalized = new();

        private static bool HasOddWhitespace(string s)
        {
            if (s[0] == ' ' || s[^1] == ' ')
                return true;
            for (int i = 1; i < s.Length; i++)
                if (s[i] == ' ' && s[i - 1] == ' ')
                    return true;
            return false;
        }

        internal static string NormalizeSpaces(string s)
            => string.Join(' ', s.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        internal static IReadOnlyDictionary<string, string> NamesTable => s_names.Value;

        internal static Dictionary<string, string> LoadJson(string fileName)
        {
            try
            {
                using var stream = EmbeddedS6Data.Open(fileName);
                return JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? new();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"UiLanguage: failed to load {fileName}: {ex.Message}");
                return new();
            }
        }
    }
}

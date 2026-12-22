// Offline checks of the Vietnamese interface: language switch and Changed event, UiLanguage.Name and its fallback,
// GlobalText lookup in text_vi.json, the settings window texts, and the quality of every embedded Vietnamese string
// (NFC, only characters the UI font has, placeholders identical to the English text).
// Also prints how many client item / skill names are found in names_vi.json.
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Client.Main.Controls.UI.Game.PauseMenu.Settings;
using Client.Main.Core.Utilities;
using Client.Main.Core.Utilities.ItemTooltip;

int failures = 0;
void Check(bool ok, string name, string detail = "")
{
    if (!ok) failures++;
    Console.WriteLine($"[{(ok ? "PASS" : "FAIL")}] {name}{(detail.Length > 0 ? " - " + detail : "")}");
}

// ───────────────────────── language switch ─────────────────────────
UiLanguage.Vietnamese = false;
int changed = 0;
void OnChanged() => changed++;
UiLanguage.Changed += OnChanged;
int version = UiLanguage.Version;
UiLanguage.Vietnamese = false;
Check(changed == 0 && UiLanguage.Version == version, "setting the same language raises nothing");
UiLanguage.Vietnamese = true;
Check(changed == 1 && UiLanguage.Version == version + 1 && UiLanguage.T("a", "b") == "b", "switch to Vietnamese raises Changed once");
UiLanguage.Vietnamese = false;
Check(changed == 2 && UiLanguage.T("a", "b") == "a", "switch back raises Changed again, T gives English");
UiLanguage.Changed -= OnChanged;

// ───────────────────────── UiLanguage.Name ─────────────────────────
var names = UiLanguage.NamesTable;
Check(names.Count > 0, "names_vi.json loaded", $"{names.Count} names");
string sampleEnglish = names.Keys.First();
Check(UiLanguage.Name(sampleEnglish) == sampleEnglish, "Name returns the English text while English");
UiLanguage.Vietnamese = true;
Check(UiLanguage.Name(sampleEnglish) == names[sampleEnglish], "Name translates a known name in Vietnamese");
Check(UiLanguage.Name("Definitely Not A Real Name") == "Definitely Not A Real Name", "Name falls back to the input for unknown names");
Check(UiLanguage.Name("") == "" && UiLanguage.Name(null) == null, "Name handles empty and null");
UiLanguage.Vietnamese = false;

// ───────────────────────── GlobalText ─────────────────────────
var viTexts = GlobalText.ViTexts;
Check(GlobalText.Get(71) == "Durability: [%d/%d]", "GlobalText key 71 is the English text by default");
Check(viTexts.Count > 0, "text_vi.json loaded", $"{viTexts.Count} texts");
UiLanguage.Vietnamese = true;
Check(viTexts.TryGetValue(71, out var vi71) && GlobalText.Get(71) == vi71 && GlobalText.TryGet(71, out var tryVi71) && tryVi71 == vi71,
    "GlobalText returns the Vietnamese text", GlobalText.Get(71));
int missingKey = Enumerable.Range(1, 5000).First(k => !viTexts.ContainsKey(k) && GlobalText.Table[k].Length > 0);
UiLanguage.Vietnamese = false;
string english = GlobalText.Get(missingKey);
UiLanguage.Vietnamese = true;
Check(GlobalText.Get(missingKey) == english, "GlobalText falls back to English for keys without a translation", $"key {missingKey}");
UiLanguage.Vietnamese = false;
Check(GlobalText.Get(71) == "Durability: [%d/%d]", "GlobalText is English again after switching back");

// ───────────────────────── embedded Vietnamese strings ─────────────────────────
HashSet<char> fontChars = LoadFontChars();
Check(fontChars.Contains('ế') && fontChars.Contains('Ơ') && fontChars.Contains('đ'), "font characters parsed", $"{fontChars.Count} chars");

static List<string> Placeholders(string text)
    => Regex.Matches(text, @"%[-+ 0#]*(\d+|\*)?(\.\d+)?[hlLIz]*[a-zA-Z]|%%|\{\d+\}").Select(m => m.Value).ToList();

void CheckStrings(string what, IEnumerable<(string Key, string English, string Vi)> entries)
{
    var notNfc = new List<string>();
    var badChars = new List<string>();
    var badPlaceholders = new List<string>();
    int count = 0;
    foreach (var (key, en, vi) in entries)
    {
        count++;
        if (!vi.IsNormalized(NormalizationForm.FormC)) notNfc.Add(key);
        var unknown = vi.Where(c => !fontChars.Contains(c)).Distinct().ToArray();
        if (unknown.Length > 0) badChars.Add($"{key} [{new string(unknown)}]");
        if (en != null && !Placeholders(en).SequenceEqual(Placeholders(vi))) badPlaceholders.Add(key);
    }
    Check(notNfc.Count == 0, $"{what}: all {count} entries are NFC", string.Join("; ", notNfc.Take(5)));
    Check(badChars.Count == 0, $"{what}: only characters of the UI font", string.Join("; ", badChars.Take(5)));
    Check(badPlaceholders.Count == 0, $"{what}: placeholders match the English text", string.Join("; ", badPlaceholders.Take(5)));
}

CheckStrings("names_vi.json", names.Select(p => (p.Key, p.Key, p.Value)));
var noEnglish = viTexts.Keys.Where(k => GlobalText.Get(k).Length == 0).ToList();
Check(noEnglish.Count == 0, "text_vi.json: every key exists in text_eng.bmd", string.Join(",", noEnglish.Take(5)));
CheckStrings("text_vi.json", viTexts.Select(p => (p.Key.ToString(), GlobalText.Get(p.Key), p.Value)));

// ───────────────────────── every GlobalText key the client can use has a translation ─────────────────────────
// Keys written literally: GlobalText[n], GlobalText.Table[n], GlobalText.Get(n), GlobalText.TryGet(n).
var sourceRoot = FindClientMain();
var literalKeys = new SortedSet<int>();
var keyPattern = new Regex(@"GlobalText(?:\.Table\[|\[|\.Get\(|\.TryGet\()\s*(\d+)\s*[\],)]");
foreach (var file in Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories))
{
    if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
    foreach (Match m in keyPattern.Matches(File.ReadAllText(file)))
        literalKeys.Add(int.Parse(m.Groups[1].Value));
}
Check(literalKeys.Count > 300, "source scan found the literal GlobalText keys", $"{literalKeys.Count} keys");
var untranslatedKeys = literalKeys.Where(k => GlobalText.Get(k).Length > 0 && !viTexts.ContainsKey(k)).ToList();
Check(untranslatedKeys.Count == 0, "text_vi.json: every literal key used by the code is translated", string.Join(",", untranslatedKeys.Take(10)));

// Keys the code computes; each range is the real one, worked out from the code that builds the index.
var computedRanges = new (string Where, int[] Keys)[]
{
    ("SourceSocketItems.cs:118, SourceItemTooltipExtras.cs:82,105 (2640 + element - 1)", Enumerable.Range(2640, 7).ToArray()),
    ("SourceItemTooltip.cs:816,2407 (COMGEM.GetJewelIndex)", new[] { 1806, 1807, 2081, 3312, 3313, 3314, 3315, 3316, 3317, 3318 }),
    ("SourceItemTooltip.cs:984,1008,2091 (map names iMap)", new[] { 39, 56, 57, 58, 2806, 3057, 3107 }),
    ("SourceItemTooltip.cs:1114 (2500 + 0..1)", Enumerable.Range(2500, 2).ToArray()),
    ("SourceItemTooltip.cs:1123 (2503 + 0..5)", Enumerable.Range(2503, 6).ToArray()),
    ("SourceItemTooltip.cs:1189 (2512 + 0..4)", Enumerable.Range(2512, 5).ToArray()),
    ("SourceItemTooltip.cs:1848,2956 (2732 + EWS_BEGIN..EWS_END)", Enumerable.Range(2732, 11).ToArray()),
    ("SourceItemTooltip.cs:2170,2188,2190 (40 + 0..2)", Enumerable.Range(40, 3).ToArray()),
    ("SourceItemTooltip.cs:3006 (48 + resistance 0..MAX_RESISTANCE-1)", Enumerable.Range(48, 7).ToArray()),
    ("SourceItemTooltip.cs:3239 (1691 or 79)", new[] { 79, 1691 }),
    ("SourceItemTooltip.cs:3607 (976 + 0..6)", Enumerable.Range(976, 7).ToArray()),
    ("SourceItemSetOptions.cs:202,216,235 (950..984, 632)", Enumerable.Range(950, 35).Append(632).ToArray()),
};
foreach (var (where, keys) in computedRanges)
{
    var missing = keys.Where(k => GlobalText.Get(k).Length > 0 && !viTexts.ContainsKey(k)).ToList();
    Check(missing.Count == 0, $"text_vi.json: computed range {where}", string.Join(",", missing.Take(10)));
}

// ───────────────────────── settings window ─────────────────────────
var windowStrings = new[] { "SETTINGS", "ESC  -  Back", "Hover over an option to see what it does.", "Back", "Resume Game", "Custom" };
var used = new HashSet<string>(windowStrings);
foreach (var category in SettingsCatalog.Create(() => { }))
{
    used.Add(category.Name);
    used.Add(category.Subtitle);
    foreach (var option in category.Build())
    {
        used.Add(option.Label);
        if (option.Description != null) used.Add(option.Description);
        if (option is SettingChoice choice && !ReferenceEquals(choice.Choices, UiLanguage.Names))
            foreach (var c in choice.Choices.Where(c => !Regex.IsMatch(c, @"^[\d.]+(x|%)?$| x ")))
                used.Add(c);
    }
}
used.Remove("Language / Ngôn ngữ");
var untranslated = used.Where(s => !SettingsText.Vi.ContainsKey(s)).ToList();
Check(untranslated.Count == 0, $"settings window: all {used.Count} texts have a Vietnamese version", string.Join(" | ", untranslated.Take(5)));
// Built only when the game settings exist (MuGame.AppSettings), so not visible to this offline test.
var onlyInGame = new[] { "Resolution", "Window or screen size. 16:9 modes keep the interface proportions intact.", "Fullscreen", "Run the game in exclusive fullscreen instead of a window." };
var unused = SettingsText.Vi.Keys.Where(k => !used.Contains(k) && !onlyInGame.Contains(k)).ToList();
Check(unused.Count == 0, "settings window: no translation for a text that does not exist", string.Join(" | ", unused.Take(5)));
CheckStrings("settings window", SettingsText.Vi.Select(p => (p.Key, (string)null, p.Value)));  // plain text: "%" is not a placeholder here
Check(SettingsText.Tr("Quality") == "Quality", "settings window: English unchanged");
UiLanguage.Vietnamese = true;
Check(SettingsText.Tr("Quality") == "Chất lượng" && SettingsText.Tr("no such text") == "no such text", "settings window: Vietnamese and fallback");
UiLanguage.Vietnamese = false;

// Saved options are keyed by the English Category/Label and Choices[index]: the catalog itself must stay English in both languages.
UiLanguage.Vietnamese = true;
var keysVi = SettingsCatalog.AllOptions().Select(o => o.Key).ToList();
var choicesVi = SettingsCatalog.AllOptions().Where(o => o.Option is SettingChoice).SelectMany(o => ((SettingChoice)o.Option).Choices).ToList();
UiLanguage.Vietnamese = false;
var keysEn = SettingsCatalog.AllOptions().Select(o => o.Key).ToList();
var choicesEn = SettingsCatalog.AllOptions().Where(o => o.Option is SettingChoice).SelectMany(o => ((SettingChoice)o.Option).Choices).ToList();
Check(keysVi.SequenceEqual(keysEn) && choicesVi.SequenceEqual(choicesEn) && keysEn.Contains("Interface/Language / Ngôn ngữ"),
    "settings persistence keys and choices do not depend on the language", $"{keysEn.Count} keys");

// ───────────────────────── item option names from the *_eng.bmd files ─────────────────────────
// Jewel of Harmony and socket option names are shown with UiLanguage.Name, so each one needs a names_vi.json entry.
var optionNames = new List<(string Where, string Text)>();
foreach (var kind in new[] { StrengthenItem.SI_Weapon, StrengthenItem.SI_Staff, StrengthenItem.SI_Defense })
    for (int option = 1; option <= JewelHarmonyInfo.MAXHARMONYJEWELOPTIONINDEX; option++)
    {
        var h = JewelHarmonyInfo.Instance.GetHarmonyJewelOptionInfo(kind, option);
        if (!string.IsNullOrWhiteSpace(h.Name)) optionNames.Add(($"harmony {kind} {option}", h.Name));
    }
for (int type = 0; type < SourceSocketItems.MAX_SOCKET_OPTION_TYPES; type++)
    for (int index = 0; index < SourceSocketItems.MAX_SOCKET_OPTION; index++)
    {
        var s = SourceSocketItems.Info(type, index);
        if (!string.IsNullOrWhiteSpace(s.m_szOptionName)) optionNames.Add(($"socket {type}/{index}", s.m_szOptionName));
    }
var untranslatedOptions = optionNames.Where(o => !names.ContainsKey(string.Join(' ', o.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries)))).ToList();
Check(optionNames.Count >= 40 && untranslatedOptions.Count == 0, $"names_vi.json: all {optionNames.Count} harmony and socket option names have an entry",
    string.Join(" | ", untranslatedOptions.Take(5).Select(o => $"{o.Where}: {o.Text}")));

// ───────────────────────── names hit rate (informational) ─────────────────────────
await SkillDatabase.Initialize();
var itemNames = Enumerable.Range(0, 16).SelectMany(g => ItemDatabase.GetItemDefinitions((byte)g)).Select(d => d.Name)
    .Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
var skillNames = SkillDatabase.GetAllSkills().Values.Select(s => s.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
void HitRate(string what, List<string> list)
{
    var misses = list.Where(n => !names.ContainsKey(string.Join(' ', n.Split(' ', StringSplitOptions.RemoveEmptyEntries)))).ToList();
    Console.WriteLine($"[INFO] {what}: {list.Count - misses.Count}/{list.Count} found in names_vi.json ({100.0 * (list.Count - misses.Count) / Math.Max(1, list.Count):0.#}%)");
    if (Environment.GetEnvironmentVariable("SHOW_MISSES") == "1")
        foreach (var m in misses) Console.WriteLine($"   miss: {m}");
}
HitRate("item names (item.bmd)", itemNames);
HitRate("skill names (skill_eng.bmd)", skillNames);
var npcNames = NpcDatabase.Names.Values.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
HitRate("monster / NPC names (NpcInfo)", npcNames);
var worldNames = typeof(UiLanguage).Assembly.GetTypes().Select(t => t.GetCustomAttributes(typeof(WorldInfoAttribute), false).Cast<WorldInfoAttribute>().FirstOrDefault())
    .Where(a => a != null).Select(a => a.DisplayName).Distinct().ToList();
HitRate("map names (WorldInfo)", worldNames);
var otherNames = ServerMasterSkills.All.Select(e => e.Name).Concat(MapListNames()).Concat(new[] { "Elf", "Dark Spirit", "Dinorant", "Fenrir" }).Distinct().ToList();
HitRate("master tree, map list and other client names", otherNames);

// ───────────────────────── names shown through UiLanguage.Name ─────────────────────────
// Names the server never names fall back to English; those that exist must be translated and stay English when switched back.
string staffEnglish = ItemDatabase.GetItemDefinition(5, 5).Name;
Check(names.TryGetValue(staffEnglish, out var staffVi) && staffVi != staffEnglish, "sample item has a Vietnamese name", staffEnglish);

byte[] StaffData(int level) => new byte[] { 5 << 4, 5, (byte)level, 60, 0 };
List<string> TooltipTitle()
{
    var raw = StaffData(9);
    var item = new InventoryItem(ItemDatabase.GetItemDefinition(raw), Microsoft.Xna.Framework.Point.Zero, raw, 60);
    return Client.Main.Controls.UI.Game.Common.ItemUiHelper.BuildTooltipLines(item).Select(l => l.text).ToList();
}
UiLanguage.Vietnamese = false;
Check(TooltipTitle()[0] == $"{staffEnglish} +9", "item tooltip title is English", TooltipTitle()[0]);
UiLanguage.Vietnamese = true;
Check(TooltipTitle()[0] == $"{staffVi} +9", "item tooltip title is Vietnamese (cache follows the language)", TooltipTitle()[0]);
UiLanguage.Vietnamese = false;
Check(TooltipTitle()[0] == $"{staffEnglish} +9", "item tooltip title is English again after switching back", TooltipTitle()[0]);
Check(ItemDatabase.GetItemDefinition(5, 5).Name == staffEnglish, "ItemDatabase keeps the English name (logic uses it)");

UiLanguage.Vietnamese = true;
Check(UiLanguage.Name(" " + staffEnglish + " ") == staffVi && UiLanguage.Name(staffEnglish.Replace(" ", "  ")) == staffVi,
    "Name ignores leading, trailing and doubled spaces", $"'{staffVi}'");
Check(UiLanguage.Name("Not  A  Real  Name") == "Not  A  Real  Name", "Name keeps unknown text with odd spaces as it was");
UiLanguage.Vietnamese = false;
Check(UiLanguage.Name(" " + staffEnglish) == " " + staffEnglish, "English text is returned unchanged, spaces included");

// ───────────────────────── Vietnamese literals written in the source ─────────────────────────
// UiLanguage.T(english, "vi"), any "...Vi = "vi"" / "...Vi: "vi"" (TextVi, TitleVi, LabelVi, ...) and every other string
// literal that contains Vietnamese letters must be NFC and use only characters of the UI font. Interpolated strings: literal parts.
var sourceProblems = new List<string>();
int sourceLiterals = 0, sourceFiles = 0;
foreach (var file in Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories))
{
    if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
    sourceFiles++;
    var scanned = SourceScan.Scan(File.ReadAllText(file));
    foreach (var (text, line) in scanned)
    {
        sourceLiterals++;
        var unknown = text.Where(c => !char.IsControl(c) && !fontChars.Contains(c)).Distinct().ToArray();   // line breaks are layout, not glyphs
        string where = $"{Path.GetRelativePath(sourceRoot, file)}:{line}";
        if (!text.IsNormalized(NormalizationForm.FormC)) sourceProblems.Add($"{where} not NFC: {text}");
        if (unknown.Length > 0) sourceProblems.Add($"{where} characters missing in the font [{new string(unknown)}]: {text}");
    }
}
Check(sourceLiterals > 100, "source scan found the Vietnamese literals", $"{sourceLiterals} literals in {sourceFiles} files");
Check(sourceProblems.Count == 0, "Vietnamese literals in the source are NFC and use only characters of the UI font", string.Join(" | ", sourceProblems.Take(8)));

// The scanner itself: it must catch what it is meant to catch.
Check(SourceScan.Scan("var a = UiLanguage.T(\"x\", \"Tie\u0302\u0301ng\");").Any(s => !s.Text.IsNormalized(NormalizationForm.FormC)),
    "scanner: finds a non-NFC literal in UiLanguage.T");
Check(SourceScan.Scan("l.TextVi = $\"Cấp {level} \u2603\";").Any(s => s.Text.Contains('\u2603') && s.Text.Contains("Cấp ") && !s.Text.Contains("level")),
    "scanner: reads the literal parts of an interpolated TextVi");
Check(!SourceScan.Scan("var a = UiLanguage.T(\"Level {0}\", $\"Cấp {x}\");").Any(s => s.Text.Contains("Level")),
    "scanner: ignores the English argument");
Check(SourceScan.Scan("Foo(NameVi: \"Máy chủ\");").Any(s => s.Text == "Máy chủ"), "scanner: finds a ...Vi: argument");

// ───────────────────────── fixed Vietnamese tables ─────────────────────────
Check(Client.Main.Controls.UI.Loading.LoadingArt.Tips.Count == Client.Main.Controls.UI.Loading.LoadingArt.TipsVi.Count,
    "loading tips: every tip has a Vietnamese version");
Check(Client.Main.Controls.UI.SelectCharacter.CharacterClasses.Creatable.All(c => c.DescriptionVi != null
        && c.DescriptionVi.Split('\n').Length == c.Description.Split('\n').Length),
    "class descriptions: every class has a Vietnamese description with the same number of lines");
UiLanguage.Vietnamese = true;
Check(Client.Main.Controls.UI.Loading.LoadingArt.Tip(0) == Client.Main.Controls.UI.Loading.LoadingArt.TipsVi[0]
        && Client.Main.Controls.UI.SelectCharacter.CharacterClasses.ValidateName("") == "Hãy nhập tên nhân vật.",
    "loading tip and name validation follow the language");
UiLanguage.Vietnamese = false;
Check(Client.Main.Controls.UI.Loading.LoadingArt.Tip(0) == Client.Main.Controls.UI.Loading.LoadingArt.Tips[0]
        && Client.Main.Controls.UI.SelectCharacter.CharacterClasses.ValidateName("") == "Enter a character name.",
    "loading tip and name validation are English again after switching back");

Console.WriteLine(failures == 0 ? "ALL LOCALIZATION CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
Environment.ExitCode = failures == 0 ? 0 : 1;

static IEnumerable<string> MapListNames()
{
    // MapListControl keeps its names in constructor initialisers; read them from the source text.
    var text = File.ReadAllText(Path.Combine(FindClientMain(), "Controls", "UI", "Game", "Map", "MapListControl.cs"));
    return Regex.Matches(text, @"Name = ""([^""]+)""").Select(m => m.Groups[1].Value);
}

static HashSet<char> LoadFontChars()
{
    string dir = AppContext.BaseDirectory;
    while (dir != null && !File.Exists(Path.Combine(dir, "Client.Main", "MGContent", "ArialUi13.spritefont")))
        dir = Path.GetDirectoryName(dir);
    var doc = XDocument.Load(Path.Combine(dir, "Client.Main", "MGContent", "ArialUi13.spritefont"), LoadOptions.PreserveWhitespace);
    var set = new HashSet<char>();
    foreach (var region in doc.Descendants("CharacterRegion"))
        for (int c = region.Element("Start").Value[0]; c <= region.Element("End").Value[0]; c++)
            set.Add((char)c);
    return set;
}

static string FindClientMain()
{
    string dir = AppContext.BaseDirectory;
    while (dir != null && !File.Exists(Path.Combine(dir, "Client.Main", "MGContent", "ArialUi13.spritefont")))
        dir = Path.GetDirectoryName(dir);
    return Path.Combine(dir, "Client.Main");
}

/// <summary>Finds the Vietnamese string literals of a C# source file (see the check above).</summary>
static class SourceScan
{
    private static readonly Regex Vi = new(@"[ăâđêôơưĂÂĐÊÔƠƯ\u0300-\u036F\u1EA0-\u1EF9]", RegexOptions.Compiled);

    public static List<(string Text, int Line)> Scan(string src)
    {
        var result = new List<(string, int)>();
        var literals = Tokenize(src);   // every string literal: start index, end index (exclusive), literal text
        var seen = new HashSet<int>();

        // (a) second argument of UiLanguage.T( ... )
        foreach (Match m in Regex.Matches(src, @"\bUiLanguage\s*\.\s*T\s*\("))
        {
            int open = m.Index + m.Length, depth = 1, commas = 0, argStart = -1, argEnd = -1;
            for (int i = open; i < src.Length && depth > 0; i++)
            {
                var lit = literals.FirstOrDefault(l => l.Start == i);
                if (lit.End > 0) { i = lit.End - 1; continue; }
                char c = src[i];
                if (c == '(' || c == '[' || c == '{') depth++;
                else if (c == ')' || c == ']' || c == '}')
                {
                    depth--;
                    if (depth == 0 && commas == 1) argEnd = i;
                }
                else if (c == ',' && depth == 1)
                {
                    commas++;
                    if (commas == 1) argStart = i + 1;
                    else if (commas == 2) { argEnd = i; break; }
                }
            }
            if (argStart < 0 || argEnd < 0) continue;
            foreach (var l in literals.Where(l => l.Start >= argStart && l.End <= argEnd))
                if (seen.Add(l.Start)) result.Add((l.Text, LineOf(src, l.Start)));
        }

        // (b) ...Vi = "x" / ...Vi: "x"
        foreach (Match m in Regex.Matches(src, @"\b\w*Vi\s*[=:](?![=>])\s*"))
        {
            int at = m.Index + m.Length;
            var lit = literals.FirstOrDefault(l => l.Start == at);
            if (lit.End > 0 && seen.Add(lit.Start)) result.Add((lit.Text, LineOf(src, lit.Start)));
        }

        // (c) any other literal with Vietnamese letters
        foreach (var l in literals)
            if (Vi.IsMatch(l.Text) && seen.Add(l.Start))
                result.Add((l.Text, LineOf(src, l.Start)));
        return result;
    }

    private static int LineOf(string src, int index)
    {
        int line = 1;
        for (int i = 0; i < index; i++) if (src[i] == '\n') line++;
        return line;
    }

    /// <summary>String literals outside comments and char literals. Start includes the $ / @ prefix.</summary>
    private static List<(int Start, int End, string Text)> Tokenize(string s)
    {
        var list = new List<(int, int, string)>();
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; continue; }
            if (c == '/' && i + 1 < s.Length && s[i + 1] == '*') { int e = s.IndexOf("*/", i + 2, StringComparison.Ordinal); i = e < 0 ? s.Length : e + 1; continue; }
            if (c == '\'') { i = SkipChar(s, i); continue; }
            if (c == '"' || ((c == '$' || c == '@') && IsStringStart(s, i)))
            {
                int start = i;
                if (TryReadString(s, ref i, out string text))
                    list.Add((start, i, text));
                i--;
            }
        }
        return list;
    }

    private static int SkipChar(string s, int i)
    {
        int j = i + 1;
        if (j < s.Length && s[j] == '\\') j++;
        j++;
        while (j < s.Length && s[j] != '\'' && s[j] != '\n') j++;
        return j;
    }

    private static bool IsStringStart(string s, int i)
    {
        int j = i;
        while (j < s.Length && (s[j] == '$' || s[j] == '@')) j++;
        return j < s.Length && s[j] == '"';
    }

    /// <summary>Reads a string literal starting at <paramref name="i"/> (prefix included); leaves i just after it.</summary>
    private static bool TryReadString(string s, ref int i, out string text)
    {
        bool verbatim = false, interpolated = false;
        while (i < s.Length && (s[i] == '$' || s[i] == '@')) { if (s[i] == '$') interpolated = true; else verbatim = true; i++; }
        i++;   // opening quote
        var sb = new StringBuilder();
        while (i < s.Length)
        {
            char c = s[i];
            if (c == '"')
            {
                if (verbatim && i + 1 < s.Length && s[i + 1] == '"') { sb.Append('"'); i += 2; continue; }
                i++;
                text = sb.ToString();
                return true;
            }
            if (c == '\n' && !verbatim) break;   // unterminated: not a real literal
            if (interpolated && c == '{')
            {
                if (i + 1 < s.Length && s[i + 1] == '{') { sb.Append('{'); i += 2; continue; }
                int depth = 1; i++;
                while (i < s.Length && depth > 0)
                {
                    if (s[i] == '"') { int dummy = i; TryReadString(s, ref dummy, out _); i = dummy; continue; }
                    if (s[i] == '{') depth++; else if (s[i] == '}') depth--;
                    i++;
                }
                continue;
            }
            if (interpolated && c == '}' && i + 1 < s.Length && s[i + 1] == '}') { sb.Append('}'); i += 2; continue; }
            if (c == '\\' && !verbatim && i + 1 < s.Length)
            {
                char n = s[i + 1];
                switch (n)
                {
                    case 'n': sb.Append('\n'); i += 2; continue;
                    case 'r': sb.Append('\r'); i += 2; continue;
                    case 't': sb.Append('\t'); i += 2; continue;
                    case '0': sb.Append('\0'); i += 2; continue;
                    case 'u' when i + 5 < s.Length && int.TryParse(s.AsSpan(i + 2, 4), NumberStyles.HexNumber, null, out int u):
                        sb.Append((char)u); i += 6; continue;
                    default: sb.Append(n); i += 2; continue;
                }
            }
            sb.Append(c); i++;
        }
        text = null;
        return false;
    }
}

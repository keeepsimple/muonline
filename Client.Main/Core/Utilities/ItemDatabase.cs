// <file path="Client.Main/Core/Utilities/ItemDatabase.cs">
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Client.Data.BMD;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Data;
using Microsoft.Extensions.Logging;
using System.Text;
using System.Threading;

namespace Client.Main.Core.Utilities
{
    public static class ItemDatabase
    {
        /// <summary>Lookup cache: (Group, Id) → item definition.</summary>
        private static readonly Lazy<Task<Dictionary<(byte Group, short Id), ItemDefinition>>> _definitionsTask =
            new(() => Task.Run(InitializeItemDataAsync), LazyThreadSafetyMode.ExecutionAndPublication);
        private static readonly ILogger _logger = MuGame.AppLoggerFactory?.CreateLogger("ItemDatabase");

        private static Dictionary<(byte Group, short Id), ItemDefinition> Definitions
            => _definitionsTask.Value.GetAwaiter().GetResult();

        /// <summary>
        /// Starts loading item definitions during application startup so the first inventory or
        /// shop access does not synchronously initialize the whole database on the render thread.
        /// </summary>
        public static Task PreloadAsync() => _definitionsTask.Value;

        /// <summary>
        /// SourceMain5.2 items with no model of their own: ZzzOpenData.cpp loads no MODEL_HELPER + 20, and
        /// ZzzObject.cpp:6214 / ZzzInventory.cpp:10614 draw Wizard's Ring (level 0) as MODEL_EVENT + 15
        /// (Data\Item\MagicRing00.bmd, ZzzOpenData.cpp:1002).
        /// </summary>
        private static readonly Dictionary<(byte, short), string> ModelOverrides = new()
        {
            [(13, 20)] = "Item/MagicRing00.bmd",
        };

        /// <summary>
        /// Loads items.bmd from an embedded resource and builds the definition table.
        /// </summary>
        private static async Task<Dictionary<(byte, short), ItemDefinition>> InitializeItemDataAsync()
        {
            var data = new Dictionary<(byte, short), ItemDefinition>();
            await LoadBmdItems(data).ConfigureAwait(false);

            try
            {
                using var json = EmbeddedS6Data.Open("custom-items.json");
                ApplyCustomItems(data, json);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error while loading 'custom-items.json': {ex}");
            }

            return data;
        }

        internal static async Task LoadBmdItems(Dictionary<(byte, short), ItemDefinition> data)
        {
            try
            {
                var reader = new ItemBMDReader();

                using var stream = EmbeddedS6Data.Open("item.bmd");
                var items = await reader.Load(stream).ConfigureAwait(false);

                foreach (var item in items)
                {
                    var key = ((byte)item.ItemSubGroup, (short)item.ItemSubIndex);
                    if (data.ContainsKey(key))
                        continue;

                    string texturePath = null;
                    if (ModelOverrides.TryGetValue(((byte)item.ItemSubGroup, (short)item.ItemSubIndex), out var overridePath))
                    {
                        texturePath = overridePath;
                    }
                    else if (!string.IsNullOrEmpty(item.szModelFolder) &&
                        !string.IsNullOrEmpty(item.szModelName))
                    {
                        texturePath = Path.Combine(
                                          item.szModelFolder.Replace("Data\\", string.Empty)
                                                            .Replace("Data/", string.Empty),
                                          item.szModelName)
                                          .Replace("\\", "/");
                    }

                    var itemName = Constants.DATA_TEXT_ENCODING
            .GetString(item.szItemName)
            .TrimEnd('\0');

                    int width = item.Width;
                    int height = item.Height;

                    // Fix for bows and crossbows - they should always be 2 slots wide
                    // Exclude arrows and bolts (ammunition)
                    if (item.ItemSubGroup == 4 && itemName != "Arrow" && itemName != "Bolt") // Group 4
                    {
                        width = 2;
                    }

                    var definition = new ItemDefinition(
                        id: item.ItemSubIndex,
                        name: itemName,
                        width: width,
                        height: height,
                        texturePath: texturePath)
                    {
                        DamageMin = item.DamageMin,
                        DamageMax = item.DamageMax,
                        MagicPower = item.MagicPower,
                        AttackSpeed = item.AttackSpeed,
                        Defense = item.Defense,
                        DefenseRate = item.DefenseRate,
                        BaseDurability = item.Durability,
                        MagicDurability = item.MagicDur,
                        WalkSpeed = item.WalkSpeed,
                        DropLevel = item.DropLevel,
                        RequiredStrength = item.ReqStr,
                        RequiredDexterity = item.ReqDex,
                        RequiredEnergy = item.ReqEne,
                        RequiredLevel = item.ReqLvl,
                        TwoHanded = item.TwoHands != 0,
                        Group = item.ItemSubGroup,
                        AllowedClasses = BuildAllowedClasses(item),
                        IsExpensive = item.Expensive != 0,
                        CanSellToNpc = item.SellNpc != 0,
                        Money = item.Money,
                        ItemValue = item.ItemValue,
                        SkillIndex = item.SkillIndex,
                        MagicDefense = item.MagicResistance,
                        RequiredVitality = item.ReqVit,
                        RequiredCommand = item.ReqCmd,
                        SetAttribute = item.SetAttr,
                        RequireClass = new[] { item.DW, item.DK, item.FE, item.MG, item.DL, item.SU, item.RF },
                        Resistance = new[] { item.Resist_0, item.Resist_1, item.Resist_2, item.Resist_3, item.Resist_4, item.Resist_5, item.Resist_6 }
                    };

                    data.Add(key, definition);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error while loading 'items.bmd': {ex}");
            }
        }

        private sealed class CustomItemJson
        {
            public byte Group { get; set; }
            public short Number { get; set; }
            public string Name { get; set; }
            public int Width { get; set; } = 1;
            public int Height { get; set; } = 1;
            public string TexturePath { get; set; }
            public int Defense { get; set; }
            public int DamageMin { get; set; }
            public int DamageMax { get; set; }
            public int DropLevel { get; set; }
            public int RequiredLevel { get; set; }
            public int RequiredStrength { get; set; }
            public int RequiredDexterity { get; set; }
            public int RequiredEnergy { get; set; }
            public int[] RequireClass { get; set; } = new int[7];
        }

        /// <summary>
        /// Adds/overrides definitions from a custom-items JSON array. Never throws: a bad file is logged
        /// and leaves <paramref name="data"/> as it was. The texture path is stored as a string only.
        /// </summary>
        internal static void ApplyCustomItems(Dictionary<(byte, short), ItemDefinition> data, Stream json)
        {
            try
            {
                var items = System.Text.Json.JsonSerializer.Deserialize<List<CustomItemJson>>(
                    json, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                var parsed = new List<((byte, short), ItemDefinition)>();
                foreach (var c in items ?? new())
                {
                    var requireClass = (c.RequireClass ?? new int[7]).Select(v => (byte)v).ToArray();
                    parsed.Add(((c.Group, c.Number), new ItemDefinition(c.Number, c.Name, c.Width, c.Height, c.TexturePath)
                    {
                        Group = c.Group,
                        IsCustom = true,
                        Defense = c.Defense,
                        DamageMin = c.DamageMin,
                        DamageMax = c.DamageMax,
                        DropLevel = c.DropLevel,
                        RequiredLevel = c.RequiredLevel,
                        RequiredStrength = c.RequiredStrength,
                        RequiredDexterity = c.RequiredDexterity,
                        RequiredEnergy = c.RequiredEnergy,
                        RequireClass = requireClass,
                        AllowedClasses = BuildAllowedClasses(requireClass),
                    }));
                }

                foreach (var (key, def) in parsed)
                    data[key] = def;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error while loading custom items: {ex}");
            }
        }

        #region Public API ------------------------------------------------------

        public static ItemDefinition GetItemDefinition(byte group, short id)
        {
            Definitions.TryGetValue((group, id), out var def);

            return def;
        }

        public static bool TryGetItemDefinitionByName(string name, out ItemDefinition definition)
        {
            definition = null;
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            // Fast path: exact (case-insensitive) match.
            foreach (var def in Definitions.Values)
            {
                if (def?.Name != null && def.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    definition = def;
                    return true;
                }
            }

            // Fallback: normalized match (ignores punctuation and article "the").
            string normalized = NormalizeItemName(name);
            if (string.IsNullOrEmpty(normalized))
            {
                return false;
            }

            foreach (var def in Definitions.Values)
            {
                if (def?.Name == null)
                {
                    continue;
                }

                if (NormalizeItemName(def.Name) == normalized)
                {
                    definition = def;
                    return true;
                }
            }

            return false;
        }

        private static string NormalizeItemName(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(input.Length);
            bool prevSpace = false;

            foreach (char c in input)
            {
                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(char.ToLowerInvariant(c));
                    prevSpace = false;
                    continue;
                }

                if (!prevSpace)
                {
                    sb.Append(' ');
                    prevSpace = true;
                }
            }

            var parts = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return string.Empty;
            }

            // Remove "the" to match strings like "Scroll of the Emperor" vs "Scroll of Emperor".
            var filtered = parts.Where(p => !p.Equals("the", StringComparison.Ordinal)).ToArray();
            return string.Join(' ', filtered);
        }

        public static IEnumerable<ItemDefinition> GetItemDefinitions(byte group)
        {
            return Definitions.Where(predicate => predicate.Key.Group == group).Select(p => p.Value);
        }

        public static IEnumerable<ItemDefinition> GetWeapons()
        {
            return Definitions.Where(predicate => predicate.Key.Group <= 6).Select(p => p.Value);
        }
        public static IEnumerable<ItemDefinition> GetWings()
        {
            List<short> wingIds = [
                0, 1, 2, 3, 4, 5, 6,
                27, 28,
                36, 37, 38, 39, 40, 41, 42, 43,
                49, 50,
                130, 131, 132, 133, 134, 135,
                152, 154, 155, 156, 157, 158, 159, 160,
                172, 173, 174, 175, 176, 177, 178,
                180, 181,182, 183, 184, 185, 186, 187, 188, 189,
                190, 191, 192, 193,
                262, 263, 264, 265, 266, 267, 268, 269, 270,
                278, 279, 280, 281, 282, 283, 284, 285, 286, 287,
                414, 415, 416, 417, 418, 419, 420, 421, 422, 423, 424, 425, 426, 427, 428, 429, 430, 431, 432, 433, 434, 435, 436, 437,
                467, 468, 469, 472, 473, 474,
                480, 489, 490, 496,
            ];
            return Definitions.Where(predicate => predicate.Key.Group == 12 && wingIds.Contains(predicate.Key.Id)).Select(p => p.Value);
        }
        public static IEnumerable<ItemDefinition> GetArmors()
        {
            return Definitions.Where(predicate => predicate.Key.Group == 8).Select(p => p.Value);
        }
        public static IEnumerable<ItemDefinition> GetPets()
        {
            return Definitions.Where(predicate => predicate.Key.Group == 13).Select(p => p.Value);
        }

        public static ItemDefinition GetItemDefinition(ReadOnlySpan<byte> itemData)
        {
            if (itemData.IsEmpty) return null;

            if (ItemDataParser.TryParseExtendedItemData(itemData, out var ext) && ext.Length <= itemData.Length)
            {
                var def = GetItemDefinition(ext.Group, ext.Number);
                if (def != null)
                {
                    return def;
                }
            }

            if (itemData.Length < 6) return null;
            short id = itemData[0];
            byte group = (byte)(itemData[5] >> 4);
            return GetItemDefinition(group, id);
        }

        public static byte GetItemGroup(ReadOnlySpan<byte> itemData)
        {
            if (itemData.IsEmpty) return 0;

            if (ItemDataParser.TryParseExtendedItemData(itemData, out var ext) && ext.Length <= itemData.Length)
            {
                return ext.Group;
            }

            if (itemData.Length < 6) return 0;
            return (byte)(itemData[5] >> 4);
        }

        public static bool IsJewelItem(ReadOnlySpan<byte> itemData)
        {
            return TryGetItemGroupAndNumber(itemData, out var group, out var number)
                && IsJewelItem(group, number);
        }

        public static bool IsJewelItem(byte group, short number)
        {
            return (group == 12 && number == 15) ||
                   (group == 14 && number is 13 or 14 or 16 or 22 or 31 or 41 or 42 or 43 or 44);
        }

        public static bool IsGemstone(byte group, short number) => group == 14 && number == 41;

        public static bool IsStandardJewel(byte group, short number)
        {
            return (group == 12 && number == 15) ||
                   (group == 14 && number is 13 or 14 or 16 or 22 or 31);
        }

        public static string GetItemName(byte group, short id) =>
            GetItemDefinition(group, id)?.Name;

        public static string GetItemName(ReadOnlySpan<byte> itemData) =>
            GetItemDefinition(itemData)?.Name;

        public struct ItemDetails
        {
            public int Level;
            public bool HasSkill;
            public bool HasLuck;
            public int OptionLevel;
            public bool IsExcellent;
            public bool IsAncient;
            public byte ExcellentFlags;
            public byte Durability;
            public byte SocketCount;

            public bool HasBlueOptions => HasSkill || HasLuck || OptionLevel > 0;
        }

        public static ItemDetails ParseItemDetails(ReadOnlySpan<byte> itemData)
        {
            var d = new ItemDetails();
            if (itemData.IsEmpty || itemData.Length < 3) return d;

            if (ItemDataParser.TryParseExtendedItemData(itemData, out var ext) && ext.Length <= itemData.Length)
            {
                d.Level = ext.Level;
                d.HasSkill = ext.HasSkill;
                d.HasLuck = ext.HasLuck;
                d.OptionLevel = ext.OptionLevel;
                d.IsExcellent = (ext.ExcellentFlags & 0x3F) != 0;
                d.IsAncient = ext.HasAncient && ext.AncientDiscriminator > 0;
                d.ExcellentFlags = ext.ExcellentFlags;
                d.Durability = ext.Durability;
                d.SocketCount = ext.SocketCount;
                return d;
            }

            byte optByte = itemData[1];
            byte excByte = itemData.Length > 3 ? itemData[3] : (byte)0;
            byte ancientByte = itemData.Length > 4 ? itemData[4] : (byte)0;

            d.Level = (optByte & 0x78) >> 3;
            d.HasSkill = (optByte & 0x80) != 0;
            d.HasLuck = (optByte & 0x04) != 0;

            int optionLevel = optByte & 0x03;
            if ((excByte & 0x40) != 0) optionLevel |= 0b100;
            d.OptionLevel = optionLevel;

            d.IsExcellent = (excByte & 0x3F) != 0;
            d.IsAncient = (ancientByte & 0x0F) > 0;
            d.ExcellentFlags = excByte;
            d.Durability = itemData.Length > 2 ? itemData[2] : (byte)0;

            return d;
        }

        public static bool TryGetItemGroupAndNumber(ReadOnlySpan<byte> itemData, out byte group, out short number)
        {
            return ItemDataParser.TryGetGroupAndNumber(itemData, out group, out number);
        }

        public static byte GetItemDurability(ReadOnlySpan<byte> itemData)
        {
            return ItemDataParser.TryGetDurability(itemData, out var durability) ? durability : (byte)0;
        }

        public static bool TrySetItemDurability(byte[] itemData, byte durability)
        {
            if (itemData == null)
            {
                return false;
            }

            return ItemDataParser.TrySetDurability(itemData, durability);
        }

        public static bool TryGetExcellentFlags(ReadOnlySpan<byte> itemData, out byte flags)
        {
            return ItemDataParser.TryGetExcellentFlags(itemData, out flags);
        }

        public static List<string> ParseExcellentOptions(byte excByte)
        {
            var list = new List<string>();
            if ((excByte & 0b0000_0001) != 0) list.Add("MP/8");
            if ((excByte & 0b0000_0010) != 0) list.Add("HP/8");
            if ((excByte & 0b0000_0100) != 0) list.Add("Dmg%");
            if ((excByte & 0b0000_1000) != 0) list.Add("Speed");
            if ((excByte & 0b0001_0000) != 0) list.Add("Rate");
            if ((excByte & 0b0010_0000) != 0) list.Add("Zen");
            return list;
        }


        public static string ParseSocketOption(byte socketByte) => $"S:{socketByte}";

        #endregion

        #region Helpers ---------------------------------------------------------

        private static readonly string[] ClassNames =
        {
            "Dark Wizard", "Dark Knight", "Fairy Elf", "Magic Gladiator", "Dark Lord", "Summoner", "Rage Fighter",
            "Grow Lancer", "Rune Wizard", "Slayer", "Gun Crusher",
        };

        private static List<string> BuildAllowedClasses(ItemBMD item) => BuildAllowedClasses(
            new[] { item.DW, item.DK, item.FE, item.MG, item.DL, item.SU, item.RF, item.GL, item.RW, item.SL, item.GC });

        /// <summary>Class flags in order DW, DK, Elf, MG, DL, SU, RF, GL, RW, SL, GC.</summary>
        private static List<string> BuildAllowedClasses(IReadOnlyList<byte> flags)
        {
            var classes = new List<string>();
            for (int i = 0; i < flags.Count && i < ClassNames.Length; i++)
                if (flags[i] != 0) classes.Add(ClassNames[i]);
            return classes;
        }

        #endregion
    }
}

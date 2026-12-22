// Offline checks for custom-items.json loading in ItemDatabase.
using System.Text;
using Client.Data.BMD;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Core.Utilities;
using Client.Main;
using Client.Main.Content;
using Client.Main.Core.Client;
using Client.Main.Networking.PacketHandling;
using Client.Main.Objects.Pets;
using Client.Main.Objects.Player;

int failures = 0;
void Check(bool ok, string name, string detail = "")
{
    if (!ok) failures++;
    Console.WriteLine($"[{(ok ? "PASS" : "FAIL")}] {name}{(detail.Length > 0 ? " - " + detail : "")}");
}

var expectedList = new List<(byte G, short N, string Name, string Tex)>
{
    (7, 80, "Celestial Dragon Helm", "Item/HelmClass402.bmd"),
    (8, 80, "Celestial Dragon Armor", "Item/ArmorClass402.bmd"),
    (9, 80, "Celestial Dragon Pants", "Item/PantClass402.bmd"),
    (10, 80, "Celestial Dragon Gloves", "Item/GloveClass402.bmd"),
    (11, 80, "Celestial Dragon Boots", "Item/BootClass402.bmd"),
    (12, 247, "Wing of Celestial Dragon", "Item/Wing402.bmd"),
    (13, 200, "Celestial Spirit", "Item/dragonpet_evol.bmd"),
};
// Source pairs (group, sourceNumber, customNumber) for every armor piece / wing of both batches.
var pairs = new List<(byte G, short Src, short Custom)> { (7, 29, 80), (8, 29, 80), (9, 29, 80), (10, 29, 80), (11, 29, 80), (12, 36, 247) };
// (set name, helm suffix, armor number source, custom number, model digit, hasHelm, hasGloves, wing name, wing src, wing custom)
foreach (var (set, helm, src, num, x, hasHelm, hasGloves, wing, wSrc, wNum) in new (string, string, short, short, int, bool, bool, string, short, short)[]
{
    ("Celestial Arcane", "Helm", 30, 81, 1, true, true, "Wing of Celestial Arcane", 37, 243),
    ("Celestial Sylph", "Helm", 31, 82, 3, true, true, "Wing of Celestial Sylph", 38, 244),
    ("Celestial Magma", "Helm", 32, 83, 4, false, true, "Wing of Celestial Magma", 39, 245),
    ("Celestial Sovereign", "Mask", 33, 84, 5, true, true, "Cape of Celestial Sovereign", 40, 246),
    ("Celestial Aura", "Helm", 43, 85, 6, true, true, "Wing of Celestial Aura", 43, 248),
    ("Celestial Phoenix", "Helm", 73, 86, 7, true, false, "Cape of Celestial Phoenix", 50, 249),
})
{
    var parts = new (byte G, string Name, string File, bool Has)[]
    {
        (7, helm, "Helm", hasHelm), (8, "Armor", "Armor", true), (9, "Pants", "Pant", true),
        (10, "Gloves", "Glove", hasGloves), (11, "Boots", "Boot", true),
    };
    foreach (var p in parts.Where(p => p.Has))
    {
        expectedList.Add((p.G, num, $"{set} {p.Name}", $"Item/{p.File}Class40{x}.bmd"));
        pairs.Add((p.G, src, num));
    }
    expectedList.Add((12, wNum, wing, $"Item/Wing40{x}.bmd"));
    pairs.Add((12, wSrc, wNum));
}
var expected = expectedList.ToArray();

// Base data straight from item.bmd (no custom items).
Dictionary<(byte, short), ItemDefinition> LoadBase()
{
    var d = new Dictionary<(byte, short), ItemDefinition>();
    ItemDatabase.LoadBmdItems(d).GetAwaiter().GetResult();
    return d;
}
Stream Json(string s) => new MemoryStream(Encoding.UTF8.GetBytes(s));

// CustomItemsLoaded
{
    var ok = true; var detail = "";
    foreach (var e in expected)
    {
        var d = ItemDatabase.GetItemDefinition(e.G, e.N);
        if (d == null || !d.IsCustom || d.TexturePath != e.Tex || d.Name != e.Name) { ok = false; detail += $" {e.G}/{e.N}"; }
    }
    Check(ok, "AllCustomItemsLoaded", detail);
    Check(ItemDatabase.GetItemDefinition(8, 80)?.Name == "Celestial Dragon Armor", "CustomItemsLoaded (8,80) name");

    // Every custom item mirrors its source in item.bmd (x1.2 defense, same size / requirements / classes).
    var statsOk = true; var sd = "";
    foreach (var (g, src, n) in pairs)
    {
        var c = ItemDatabase.GetItemDefinition(g, n); var o = ItemDatabase.GetItemDefinition(g, src);
        if (c == null || o == null || c.Defense != (int)Math.Round(o.Defense * 1.2, MidpointRounding.AwayFromZero)
            || c.Width != o.Width || c.Height != o.Height || c.DropLevel != o.DropLevel || c.RequiredLevel != o.RequiredLevel
            || c.RequiredStrength != o.RequiredStrength || c.RequiredDexterity != o.RequiredDexterity || c.RequiredEnergy != o.RequiredEnergy
            || !c.RequireClass.SequenceEqual(o.RequireClass)
            || !c.AllowedClasses.SequenceEqual(o.AllowedClasses)) { statsOk = false; sd += $" {g}/{n}"; }
    }
    var pet = ItemDatabase.GetItemDefinition(13, 200);
    if (pet == null || pet.Width != 1 || pet.Height != 1 || pet.RequiredLevel != 1 || pet.RequireClass.Any(v => v != 1)) { statsOk = false; sd += " pet"; }
    Check(statsOk, "CustomItemsMatchSourceClasses", sd);
    Check(expected.Length == 41 && pairs.Count == 40, "AllCustomItemsLoaded (41 items incl. pet)", $"{expected.Length}/{pairs.Count}");
}

// EarringItemsLoaded
{
    var ear = new (short N, string Name, string Tex)[]
    {
        (191, "Earring of Vitality", "Item/earring6th_L.bmd"),
        (192, "Earring of Fury", "Item/earring7th_L.bmd"),
        (193, "Celestial Earring", "Item/gloryearringL.bmd"),
    };
    var ok = true; var detail = "";
    foreach (var e in ear)
    {
        var d = ItemDatabase.GetItemDefinition(13, e.N);
        if (d == null || !d.IsCustom || d.Name != e.Name || d.TexturePath != e.Tex || d.Width != 1 || d.Height != 1
            || d.RequiredLevel != 150 || d.RequireClass.Any(v => v != 1)) { ok = false; detail += $" 13/{e.N}"; }
    }
    Check(ok, "EarringItemsLoaded", detail);
}

// EarringSlotsRecognized
Check(InventoryControl.IsEquipSlot(236) && InventoryControl.IsEquipSlot(237) && InventoryControl.IsEquipSlot(0)
    && InventoryControl.IsEquipSlot(11) && !InventoryControl.IsEquipSlot(12) && !InventoryControl.IsEquipSlot(235)
    && !InventoryControl.IsEquipSlot(238) && InventoryControl.EarringLeftSlot == 236 && InventoryControl.EarringRightSlot == 237,
    "EarringSlotsRecognized");

// OriginalItemsUntouched
{
    var d = ItemDatabase.GetItemDefinition(7, 29);
    Check(d != null && d.Name == "Dragon Knight Helm" && !d.IsCustom, "OriginalItemsUntouched", d?.Name ?? "null");
}

// CustomNumbersWereFreeInItemBmd
{
    var b = LoadBase();
    var taken = expected.Where(e => b.ContainsKey((e.G, e.N))).Select(e => $"{e.G}/{e.N}").ToArray();
    // Reserved ranges must be free too: groups 7..11 -> 77..90, group 12 -> 243..250, group 13 -> 191..209.
    for (byte g = 7; g <= 11; g++) for (short n = 77; n <= 90; n++) if (b.ContainsKey((g, n))) taken = taken.Append($"{g}/{n}").ToArray();
    for (short n = 243; n <= 250; n++) if (b.ContainsKey(((byte)12, n))) taken = taken.Append($"12/{n}").ToArray();
    for (short n = 191; n <= 209; n++) if (b.ContainsKey(((byte)13, n))) taken = taken.Append($"13/{n}").ToArray();
    Check(b.Count > 0 && taken.Length == 0, "CustomNumbersWereFreeInItemBmd", string.Join(",", taken));
}

// MissingModelDoesNotThrow
{
    var b = LoadBase();
    string? err = null;
    try { ItemDatabase.ApplyCustomItems(b, Json("[{\"group\":7,\"number\":101,\"name\":\"Ghost Helm\",\"width\":2,\"height\":2,\"texturePath\":\"Item/DoesNotExist.bmd\",\"requireClass\":[0,2,0,0,0,0,0]}]")); }
    catch (Exception ex) { err = ex.Message; }
    var d = b.GetValueOrDefault(((byte)7, (short)101));
    Check(err == null && d?.Name == "Ghost Helm" && d.IsCustom && d.TexturePath == "Item/DoesNotExist.bmd", "MissingModelDoesNotThrow", err ?? "");
}

// BadJsonKeepsBaseItems
{
    var b = LoadBase(); int before = b.Count;
    string? err = null;
    try { ItemDatabase.ApplyCustomItems(b, Json("{ this is not json")); } catch (Exception ex) { err = ex.Message; }
    Check(err == null && b.Count == before && before > 100 && b.ContainsKey(((byte)7, (short)29)), "BadJsonKeepsBaseItems", err ?? $"count={b.Count}");
}

// ParsesCustomAppearance
{
    byte[] pkt = { 0xC1, 0x0B, 0xBF, 0x62, 0x34, 0x12, 0xF7, 0x00, 0x0D, 0xC8, 0x00 };
    bool ok = CustomAppearancePacket.TryParse(pkt, out var st);
    Check(ok && st.PlayerId == 0x1234 && st.WingNumber == 247 && st.WingLevel == 13 && st.PetNumber == 200, "ParsesCustomAppearance", st.ToString());
    byte[] none = { 0xC1, 0x0B, 0xBF, 0x62, 0x34, 0x12, 0xFF, 0xFF, 0x00, 0xFF, 0xFF };
    ok = CustomAppearancePacket.TryParse(none, out st);
    Check(ok && st.WingNumber == null && st.PetNumber == null, "ParsesCustomAppearance (0xFFFF = none)", st.ToString());
}

// ShortPacketIsRejected
{
    string? err = null; bool ok = true;
    try { ok = CustomAppearancePacket.TryParse(new byte[] { 0xC1, 0x0B, 0xBF, 0x62, 0x34, 0x12, 0xF7, 0x00, 0x0D, 0xC8 }, out _); } catch (Exception ex) { err = ex.Message; }
    Check(!ok && err == null, "ShortPacketIsRejected", err ?? "");
}

// ManagerClearsOnReset / ManagerRemovesWhenBothNull / Changed event
{
    var m = new CustomAppearanceManager();
    var fired = new List<ushort>();
    m.Changed += fired.Add;
    m.Set(new CustomAppearanceState(5, 247, 9, null));
    Check(m.Get(5)?.WingNumber == 247 && fired.SequenceEqual(new ushort[] { 5 }), "ManagerSetGet");
    m.Set(new CustomAppearanceState(5, null, 0, null));
    Check(m.Get(5) == null, "ManagerRemovesWhenBothNull");
    m.Set(new CustomAppearanceState(6, null, 0, 200));
    m.Reset();
    Check(m.Get(6) == null, "ManagerClearsOnReset");
}

// MapFlyingHelperRecognisesCustomPet
Check(PlayerObject.MapFlyingHelper(13, 200) == FlyingHelperKind.Custom
    && PlayerObject.MapFlyingHelper(13, 0) == FlyingHelperKind.GuardianAngel
    && PlayerObject.MapFlyingHelper(13, 1) == FlyingHelperKind.Imp
    && PlayerObject.MapFlyingHelper(12, 200) == FlyingHelperKind.None, "MapFlyingHelperRecognisesCustomPet");

// Standard wing/pet record survives a custom state (I1)
{
    var cust = new CustomAppearanceState(1, 247, 9, 200);
    var t = new AppearanceTracker();
    t.OnStandardWingChanged(36, 3); t.OnCustom(cust);
    t.OnStandardWingRemoved(); // 0x25 unequip while custom is active
    t.OnCustom(null);
    Check(t.DisplayedWing == null, "ClearingCustomAfterUnequipShowsNoWing", t.DisplayedWing?.ToString() ?? "none");

    t = new AppearanceTracker();
    t.OnStandardWingChanged(36, 3); t.OnCustom(cust);
    Check(t.DisplayedWing == 247 && t.DisplayedWingLevel == 9, "CustomWingWinsWhileActive");
    t.OnCustom(null);
    Check(t.DisplayedWing == 36 && t.DisplayedWingLevel == 3, "ClearingCustomRestoresCurrentStandardWing");

    t = new AppearanceTracker();
    t.OnStandardWingChanged(36, 0); t.OnCustom(cust);
    t.OnStandardWingChanged(5, 0);
    Check(t.DisplayedWing == 247, "StandardChangeDoesNotOverrideCustom");
    t.OnCustom(null);
    Check(t.DisplayedWing == 5, "StandardChangeWhileCustomIsRemembered");

    t = new AppearanceTracker();
    t.OnStandardPetChanged(0); t.OnCustom(cust);
    t.OnStandardPetRemoved();
    Check(t.DisplayedPet == 200, "CustomPetWinsWhileActive");
    t.OnCustom(null);
    Check(t.DisplayedPet == null, "ClearingCustomAfterUnequipShowsNoPet");

    t = new AppearanceTracker();
    t.OnStandardPetChanged(0); t.OnCustom(cust); t.OnStandardPetChanged(1); t.OnCustom(null);
    Check(t.DisplayedPet == 1, "StandardPetChangeWhileCustomIsRemembered");
}

// BundledCustomItemAssetsLoadWithoutData
{
    string previousPath = Constants.DataPath;
    Constants.DataPath = Path.Combine(Path.GetTempPath(), "CustomItemsChecks-empty-data", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Constants.DataPath);
    try
    {
        var helm = await BMDLoader.Instance.Prepare("Player/HelmClass402.bmd");
        var helmFromItemPath = await BMDLoader.Instance.Prepare("Item/HelmClass402.bmd");
        var wing = await BMDLoader.Instance.Prepare("Item/Wing402.bmd");
        var pet = await BMDLoader.Instance.Prepare("Item/dragonpet_evol.bmd");
        var skin = await TextureLoader.Instance.Prepare("Player/HQskinClass402.jpg");
        var wingTexture = await TextureLoader.Instance.Prepare("Item/dknightwing4da.jpg");
        Check(helm != null && ReferenceEquals(helm, helmFromItemPath), "BundledCustomArmorModelLoads");
        Check(wing != null && pet != null, "BundledCustomWingAndPetModelsLoad");
        Check(skin != null && wingTexture != null, "BundledCustomItemTexturesLoad");
        Check(await BMDLoader.Instance.AssestExist("Item/HelmClass402.bmd"), "BundledCustomItemAssetExists");
        var bundledHudOzj = await TextureLoader.Instance.Prepare("Interface/HUD/Look-1/buy_01.ozj");
        var bundledHudOzp = await TextureLoader.Instance.Prepare("Interface/HUD/Button.ozp");
        Check(bundledHudOzj?.Width > 0 && bundledHudOzj.Height > 0, "BundledHudOzjTextureLoads");
        Check(bundledHudOzp?.Width == 40 && bundledHudOzp.Height == 19, "BundledHudOzpTextureLoads");
    }
    finally
    {
        Constants.DataPath = previousPath;
    }
}

Console.WriteLine(failures == 0 ? "ALL PASSED" : $"{failures} FAILED");
return failures == 0 ? 0 : 1;

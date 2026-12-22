// Offline checks for custom-items.json loading in ItemDatabase.
using System.Text;
using Client.Data.BMD;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Core.Utilities;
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

var expected = new (byte G, short N, string Name, string Tex)[]
{
    (7, 80, "Celestial Dragon Helm", "Item/HelmClass402.bmd"),
    (8, 80, "Celestial Dragon Armor", "Item/ArmorClass402.bmd"),
    (9, 80, "Celestial Dragon Pants", "Item/PantClass402.bmd"),
    (10, 80, "Celestial Dragon Gloves", "Item/GloveClass402.bmd"),
    (11, 80, "Celestial Dragon Boots", "Item/BootClass402.bmd"),
    (12, 247, "Wing of Celestial Dragon", "Item/Wing402.bmd"),
    (13, 200, "Celestial Spirit", "Item/dragonpet_evol.bmd"),
};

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
    Check(ok, "CustomItemsLoaded", detail);
    Check(ItemDatabase.GetItemDefinition(8, 80)?.Name == "Celestial Dragon Armor", "CustomItemsLoaded (8,80) name");

    // Stats mirror the Dragon Knight pieces (x1.2 defense, same requirements / size / class value).
    var statsOk = true; var sd = "";
    foreach (var (g, n, src) in new (byte, short, short)[] { (7, 80, 29), (8, 80, 29), (9, 80, 29), (10, 80, 29), (11, 80, 29), (12, 247, 36) })
    {
        var c = ItemDatabase.GetItemDefinition(g, n); var o = ItemDatabase.GetItemDefinition(g, src);
        if (c == null || o == null || c.Defense != (int)Math.Round(o.Defense * 1.2, MidpointRounding.AwayFromZero)
            || c.Width != o.Width || c.Height != o.Height || c.DropLevel != o.DropLevel || c.RequiredLevel != o.RequiredLevel
            || c.RequiredStrength != o.RequiredStrength || c.RequiredDexterity != o.RequiredDexterity || c.RequiredEnergy != o.RequiredEnergy
            || c.RequireClass[1] != o.RequireClass[1] || c.RequireClass.Where((v, i) => i != 1).Any(v => v != 0)
            || !c.AllowedClasses.SequenceEqual(o.AllowedClasses)) { statsOk = false; sd += $" {g}/{n}"; }
    }
    var pet = ItemDatabase.GetItemDefinition(13, 200);
    if (pet == null || pet.Width != 1 || pet.Height != 1 || pet.RequiredLevel != 1 || pet.RequireClass.Any(v => v != 1)) { statsOk = false; sd += " pet"; }
    Check(statsOk, "CustomItemsStatsMatchSource", sd);
}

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

Console.WriteLine(failures == 0 ? "ALL PASSED" : $"{failures} FAILED");
return failures == 0 ? 0 : 1;

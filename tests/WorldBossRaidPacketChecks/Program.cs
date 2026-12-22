// Offline checks for the custom World Boss Raid packets (0xBF/0x60 state and 0xBF/0x61 result):
// packets built with the exact OpenMU ServerToClientPackets.xml layout are routed through the real
// PacketRouter and the manager, HUD and result view models are verified.
using System.Buffers;
using System.Buffers.Binary;
using System.Reflection;
using System.Text;
using Client.Main;
using Client.Main.Configuration;
using Client.Main.Controls.UI.Game.Hud;
using Client.Main.Controllers;
using Client.Main.Core.Client;
using Client.Main.Networking;
using Client.Main.Networking.PacketHandling;
using Microsoft.Extensions.Logging.Abstractions;

System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;

var logs = NullLoggerFactory.Instance;
var settings = new MuOnlineSettings { ProtocolVersion = "Season6" };
var state = new CharacterState(logs) { Id = 0x0042, Name = "Tester" };
var network = new NetworkManager(logs, settings, state, new ScopeManager(logs, state));
var router = (PacketRouter)typeof(NetworkManager).GetField("_packetRouter", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(network)!;
var dispatcher = (MainThreadDispatcher)typeof(MuGame).GetField("_mainThreadDispatcher", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
router.SetRoutingMode(false);
var manager = network.GetWorldBossRaidManager();

int failures = 0;
void Check(bool ok, string name, string detail = "")
{
    if (!ok) failures++;
    Console.WriteLine($"[{(ok ? "PASS" : "FAIL")}] {name}{(detail.Length > 0 ? " - " + detail : "")}");
}

async Task Route(byte[] packet)
{
    await router.RoutePacketAsync(new ReadOnlySequence<byte>(packet));
    dispatcher.ProcessPending();
}

byte[] C1(int length, byte code, byte sub)
{
    var data = new byte[length];
    data[0] = 0xC1; data[1] = (byte)length; data[2] = code; data[3] = sub;
    return data;
}

void Str(byte[] data, int offset, int length, string value)
{
    var bytes = Encoding.UTF8.GetBytes(value);
    Array.Clear(data, offset, length);
    Array.Copy(bytes, 0, data, offset, Math.Min(bytes.Length, length));
}

void WriteEntry(byte[] data, int offset, string name, uint damage, bool isBot, bool isSelf)
{
    Str(data, offset, 10, name);
    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset + 10), damage);
    data[offset + 14] = (byte)((isBot ? 0x01 : 0) | (isSelf ? 0x02 : 0));
}

byte[] BuildState(
    byte phase, ushort bossMonster, ushort map, byte x, byte y,
    uint currentHealth, uint maxHealth, ushort remainingSeconds, ushort participants,
    ushort ownRank, uint ownDamage, string bossName,
    params (string Name, uint Damage, bool IsBot, bool IsSelf)[] top)
{
    var data = C1(54 + 15 * top.Length, 0xBF, 0x60);
    data[4] = phase;
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(5), bossMonster);
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(7), map);
    data[9] = x;
    data[10] = y;
    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(11), currentHealth);
    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(15), maxHealth);
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(19), remainingSeconds);
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(21), participants);
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(23), ownRank);
    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(25), ownDamage);
    Str(data, 29, 24, bossName);
    data[53] = (byte)top.Length;
    for (int i = 0; i < top.Length; i++)
        WriteEntry(data, 54 + i * 15, top[i].Name, top[i].Damage, top[i].IsBot, top[i].IsSelf);
    return data;
}

byte[] BuildResult(
    byte outcome, ushort map, ushort durationSeconds, ushort ownRank, uint ownDamage,
    uint rewardZen, uint rewardExperience, string bossName, string killerName,
    params (string Name, uint Damage, bool IsBot, bool IsSelf)[] top)
{
    var data = C1(58 + 15 * top.Length, 0xBF, 0x61);
    data[4] = outcome;
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(5), map);
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(7), durationSeconds);
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(9), ownRank);
    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(11), ownDamage);
    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(15), rewardZen);
    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(19), rewardExperience);
    Str(data, 23, 24, bossName);
    Str(data, 47, 10, killerName);
    data[57] = (byte)top.Length;
    for (int i = 0; i < top.Length; i++)
        WriteEntry(data, 58 + i * 15, top[i].Name, top[i].Damage, top[i].IsBot, top[i].IsSelf);
    return data;
}

// ───────────────────────── Countdown (phase 1) ─────────────────────────
var top = new[]
{
    ("BotOne", 4200u, true, false),
    ("Hero", 1500u, false, true),
    ("PlayerTwo", 900u, false, false),
    ("BotTwo", 700u, true, false),
    ("PlayerThree", 300u, false, false),
};
var countdown = BuildState(1, 44, 0, 135, 125, 8000, 10000, 9, 5, 2, 1500, "Red Dragon", top);
await Route(countdown);
Check(manager.State is { } countdownState && countdownState.Phase == 1 && countdownState.BossMonsterNumber == 44
      && countdownState.MapNumber == 0 && countdownState.PosX == 135 && countdownState.PosY == 125,
    "BF/60 countdown state routed", $"{manager.State}");
Check(manager.State is { } cdState && Math.Abs(cdState.HealthFraction - 0.8f) < 0.001f, "countdown health fraction", $"{manager.State?.HealthFraction}");
Check(manager.State?.BossName == "Red Dragon" && manager.State?.OwnRank == 2 && manager.State?.OwnDamage == 1500u && manager.State?.RemainingSeconds == 9,
    "countdown boss name, own rank, own damage and timer");
Check(manager.State is { } topState && topState.TopEntries.Count == 5
      && topState.TopEntries[0].IsBot && topState.TopEntries[0].Name == "BotOne"
      && topState.TopEntries[1].IsSelf && topState.TopEntries[1].Name == "Hero"
      && topState.TopEntries[1].Damage == 1500u
      && topState.TopEntries[3].IsBot && !topState.TopEntries[3].IsSelf,
    "countdown top 5 flags (IsBot, IsSelf) and damage");

var hud = WorldBossRaidHudControl.BuildViewModel(manager);
Check(hud is not null && hud.Phase == 1 && hud.PhaseLabel == "PREPARING" && hud.BossName == "Red Dragon" && hud.MapText == "Map 0"
      && hud.CoordinatesText == "(135, 125)" && hud.HealthFraction > 0.79f && hud.HealthFraction < 0.81f
      && hud.HealthText.Contains("80%") && hud.TimerText == "0:09" && hud.OwnRankText == "Rank #2" && hud.OwnDamageText.Contains("1,500"),
    "HUD view model for countdown", hud?.HealthText ?? "null");
Check(hud is not null && hud.TopRows.Count == 5 && hud.TopRows[0].DisplayName == "[BOT] BotOne" && hud.TopRows[0].IsBot
      && hud.TopRows[1].IsSelf && hud.TopRows[1].DisplayName == "Hero" && hud.TopRows[1].DamageText == "1,500",
    "HUD top rows with [BOT] label and highlighted self");

// ───────────────────────── Active (phase 2) ─────────────────────────
var active = BuildState(2, 44, 0, 136, 126, 5000, 10000, 240, 6, 1, 3200, "Red Dragon",
    ("Hero", 3200u, false, true),
    ("BotOne", 2800u, true, false),
    ("PlayerTwo", 1100u, false, false),
    ("BotTwo", 800u, true, false),
    ("PlayerThree", 450u, false, false));
await Route(active);
Check(manager.State is { } routedActive && routedActive.Phase == 2 && routedActive.PosX == 136 && routedActive.PosY == 126
      && routedActive.RemainingSeconds == 240 && routedActive.OwnRank == 1 && routedActive.OwnDamage == 3200u,
    "BF/60 active state updates the manager", $"{manager.State}");
Check(manager.State is { } activeState && Math.Abs(activeState.HealthFraction - 0.5f) < 0.001f, "active health fraction is 50%");

hud = WorldBossRaidHudControl.BuildViewModel(manager);
Check(hud is not null && hud.PhaseLabel == "WORLD BOSS RAID" && hud.TimerText == "4:00" && hud.OwnRankText == "Rank #1"
      && hud.HealthText.Contains("50%") && hud.TopRows[0].IsSelf && hud.TopRows[1].DisplayName == "[BOT] BotOne",
    "HUD view model for active raid", hud?.HealthText ?? "null");

// More than five entries are clamped to the top five.
var manyTop = new[]
{
    ("A", 500u, false, false), ("B", 400u, false, false), ("C", 300u, false, false),
    ("D", 200u, false, false), ("E", 100u, false, false), ("F", 50u, false, false), ("G", 25u, false, false),
};
await Route(BuildState(2, 44, 0, 136, 126, 4000, 10000, 200, 7, 1, 500, "Red Dragon", manyTop));
Check(manager.State?.TopEntries.Count == 5 && WorldBossRaidHudControl.BuildViewModel(manager)?.TopRows.Count == 5,
    "more than five leaderboard entries are clamped to top 5");

// ───────────────────────── Inactive (phase 0) ─────────────────────────
await Route(BuildState(0, 44, 0, 0, 0, 0, 0, 0, 0, 0, 0, ""));
Check(manager.State is null && manager.Phase == 0 && !manager.IsHudVisible && WorldBossRaidHudControl.BuildViewModel(manager) is null,
    "BF/60 inactive phase clears state and hides the HUD");

// ───────────────────────── Result: Defeated (0) ─────────────────────────
await Route(BuildState(2, 44, 0, 136, 126, 100, 10000, 100, 5, 1, 5000, "Red Dragon", top));
var defeated = BuildResult(0, 0, 123, 1, 5000, 2_000_000, 10_000_000, "Red Dragon", "Hero", top);
await Route(defeated);
Check(manager.Result is { } routedDefeated && routedDefeated.Outcome == 0 && routedDefeated.MapNumber == 0
      && routedDefeated.DurationSeconds == 123 && routedDefeated.OwnRank == 1 && routedDefeated.OwnDamage == 5000u
      && routedDefeated.Defeated && routedDefeated.RewardZen == 2_000_000 && routedDefeated.RewardExperience == 10_000_000
      && routedDefeated.BossName == "Red Dragon" && routedDefeated.KillerName == "Hero",
    "BF/61 defeated result routed", $"{manager.Result}");
Check(manager.State is null && !manager.IsHudVisible && WorldBossRaidHudControl.BuildViewModel(manager) is null,
    "result hides the HUD");

var resultVm = WorldBossRaidResultControl.BuildViewModel(manager);
Check(resultVm is not null && resultVm.Defeated && resultVm.Headline == "VICTORY" && resultVm.Subtitle.Contains("defeated")
      && resultVm.BossName == "Red Dragon" && resultVm.KillerName == "Hero" && resultVm.KillerText.Contains("Hero")
      && resultVm.DurationText == "2:03" && resultVm.OwnRankText == "Rank #1" && resultVm.OwnDamageText.Contains("5,000")
      && resultVm.RewardZen == 2_000_000 && resultVm.RewardExperience == 10_000_000
      && resultVm.RewardText.Contains("2,000,000") && resultVm.RewardText.Contains("10,000,000"),
    "result control view model for defeated boss", resultVm?.RewardText ?? "null");
Check(resultVm is not null && resultVm.TopRows.Count == 5 && resultVm.TopRows[0].DisplayName == "[BOT] BotOne"
      && resultVm.TopRows[0].IsBot && resultVm.TopRows[1].IsSelf && resultVm.TopRows[1].DamageText == "1,500",
    "result top rows with [BOT] label and own highlight");

manager.DismissResult();
Check(manager.Result is null && WorldBossRaidResultControl.BuildViewModel(manager) is null, "dismissing the result hides the result window");

// ───────────────────────── Result: Escaped (1) ─────────────────────────
await Route(BuildState(2, 44, 0, 136, 126, 100, 10000, 100, 1, 0, 0, "Red Dragon"));
var escaped = BuildResult(1, 0, 300, 0, 0, 0, 0, "Red Dragon", "", ("Hero", 0u, false, true));
await Route(escaped);
resultVm = WorldBossRaidResultControl.BuildViewModel(manager);
Check(manager.Result is { } routedEscaped && routedEscaped.Outcome == 1 && !routedEscaped.Defeated, "BF/61 escaped result routed");
Check(resultVm is not null && !resultVm.Defeated && resultVm.Headline == "TIME UP" && resultVm.Subtitle.Contains("escaped")
      && resultVm.KillerName == "" && resultVm.DurationText == "5:00" && resultVm.OwnRankText == "Rank -"
      && resultVm.OwnDamageText.Contains("0") && resultVm.RewardZen == 0 && resultVm.RewardExperience == 0,
    "result control view model for escaped boss", resultVm?.Subtitle ?? "null");

// ───────────────────────── Disconnect clears everything ─────────────────────────
Check(manager.IsResultVisible && WorldBossRaidResultControl.BuildViewModel(manager) is not null, "result visible before disconnect");
await router.OnDisconnected();
dispatcher.ProcessPending();
Check(manager.State is null && manager.Result is null && manager.Phase == 0 && !manager.IsHudVisible && !manager.IsResultVisible
      && WorldBossRaidHudControl.BuildViewModel(manager) is null && WorldBossRaidResultControl.BuildViewModel(manager) is null,
    "OnDisconnected clears raid state and hides HUD and result");

// ───────────────────────── Malformed / short packets ─────────────────────────
bool threw = false;
try
{
    await Route(C1(10, 0xBF, 0x60));
    await Route(C1(20, 0xBF, 0x61));
}
catch
{
    threw = true;
}
Check(!threw && manager.State is null && manager.Result is null, "short state/result packets are ignored without exceptions");
Check(!WorldBossRaidPackets.TryParseState(ReadOnlySpan<byte>.Empty, out _)
      && !WorldBossRaidPackets.TryParseState(new byte[53], out _)
      && !WorldBossRaidPackets.TryParseResult(new byte[57], out _),
    "direct parser rejects packets shorter than the fixed header part");

// Declared TopCount larger than the actually present entries is clamped safely; invalid UTF-8 must not throw.
var truncatedEntries = BuildState(2, 44, 0, 10, 20, 50, 100, 60, 1, 1, 50, "Boss",
    ("Hero", 50u, false, true));
truncatedEntries[53] = 5;
threw = false;
try
{
    await Route(truncatedEntries);
}
catch
{
    threw = true;
}
Check(!threw && manager.State is { } clampedState && clampedState.TopEntries.Count == 1
      && WorldBossRaidHudControl.BuildViewModel(manager)?.TopRows.Count == 1,
    "declared top count larger than available entries is clamped");

var invalidUtf8 = BuildState(2, 44, 0, 10, 20, 50, 100, 60, 1, 1, 50, "Boss", ("Hero", 50u, false, true));
invalidUtf8[29] = 0xFF; invalidUtf8[30] = 0xFE;
threw = false;
try
{
    await Route(invalidUtf8);
}
catch
{
    threw = true;
}
Check(!threw && manager.State is not null, "invalid UTF-8 in names does not throw");

var unhandled = router.GetUnhandledPacketCounts();
Check(!unhandled.Keys.Any(k => !k.ConnectServer && k.Code == 0xBF && (k.SubCode is 0x60 or 0x61)),
    "BF/60 and BF/61 are registered handlers (no unhandled packet counts)");

// ───────────────────────── Additional boundary & edge-case checks ─────────────────────────
// 1. Exact full-width 24-byte BossName and 10-byte Name/KillerName without null terminator, plus multi-byte UTF-8.
const string exact24Boss = "123456789012345678901234";
const string exact10Player = "ABCDEFGHIJ";
await Route(BuildState(2, 275, 36, 50, 60, 15000, 10000, 5, 2, 0, 0, exact24Boss,
    (exact10Player, 9999u, false, false),
    ("RồngĐ", 1234u, true, true)));
var edgeHud = WorldBossRaidHudControl.BuildViewModel(manager);
Check(manager.State is { } fullWidthState && fullWidthState.BossName == exact24Boss
      && fullWidthState.TopEntries[0].Name == exact10Player
      && fullWidthState.TopEntries[1].Name == "RồngĐ"
      && fullWidthState.TopEntries[1].IsBot && fullWidthState.TopEntries[1].IsSelf,
    "exact 24-byte/10-byte names without null padding and UTF-8 names parse cleanly");
Check(edgeHud is not null && Math.Abs(edgeHud.HealthFraction - 1.0f) < 0.0001f
      && edgeHud.HealthText.Contains("100%") && edgeHud.OwnRankText == "Rank -",
    "CurrentHealth > MaxHealth clamps HealthFraction to 100% and rank 0 renders Rank -");

// 2. MaxHealth == 0 guards against division by zero.
await Route(BuildState(2, 44, 0, 10, 10, 500, 0, 30, 0, 0, 0, "ZeroMaxBoss"));
var zeroMaxHud = WorldBossRaidHudControl.BuildViewModel(manager);
Check(zeroMaxHud is not null && zeroMaxHud.HealthFraction == 0f && zeroMaxHud.HealthText.Contains("(0%)"),
    "MaxHealth == 0 produces 0f HealthFraction without NaN or exception");

// 3. Unknown phase value hides HUD and clears visible raid state.
await Route(BuildState(99, 44, 0, 10, 10, 500, 1000, 30, 1, 1, 500, "UnknownPhaseBoss"));
Check(manager.State is null && !manager.IsHudVisible && WorldBossRaidHudControl.BuildViewModel(manager) is null,
    "unknown phase byte hides HUD and clears active state");

// 4. Defeated result with empty KillerName falls back to victory subtitle in KillerText.
await Route(BuildResult(0, 36, 95, 2, 12000, 1_500_000, 7_500_000, exact24Boss, "   ", (exact10Player, 20000u, false, false)));
var emptyKillerVm = WorldBossRaidResultControl.BuildViewModel(manager);
Check(emptyKillerVm is not null && emptyKillerVm.Defeated && emptyKillerVm.BossName == exact24Boss
      && emptyKillerVm.KillerText == emptyKillerVm.Subtitle && !emptyKillerVm.KillerText.Contains("Killing blow"),
    "defeated result with blank killer name falls back cleanly to victory subtitle");
// 5. Declared TopCount larger than the available entries in a result packet is clamped safely.
var truncatedResult = BuildResult(0, 0, 60, 1, 2500, 1000, 2000, "Red Dragon", "Hero", ("Hero", 2500u, false, true));
truncatedResult[57] = 5;
threw = false;
try
{
    await Route(truncatedResult);
}
catch
{
    threw = true;
}
Check(!threw && manager.Result is { } clampedResult && clampedResult.TopEntries.Count == 1
      && WorldBossRaidResultControl.BuildViewModel(manager)?.TopRows.Count == 1,
    "declared result top count larger than available entries is clamped");

// 6. View models reject a missing manager without throwing.
Check(WorldBossRaidHudControl.BuildViewModel(null) is null
      && WorldBossRaidResultControl.BuildViewModel(null) is null,
    "null manager produces no HUD or result view model");

// 7. Exact fixed-header packet boundary lengths and truncated trailing entry bytes.
var exactEmptyState = C1(54, 0xBF, 0x60);
exactEmptyState[4] = WorldBossRaidPackets.PhaseActive;
BinaryPrimitives.WriteUInt32LittleEndian(exactEmptyState.AsSpan(11), 250);
BinaryPrimitives.WriteUInt32LittleEndian(exactEmptyState.AsSpan(15), 1000);
Str(exactEmptyState, 29, 24, "ExactHeaderBoss");
Check(WorldBossRaidPackets.TryParseState(exactEmptyState, out var parsedExactState)
      && parsedExactState.IsHudVisible && parsedExactState.TopEntries.Count == 0
      && Math.Abs(parsedExactState.HealthFraction - 0.25f) < 0.0001f,
    "exact 54-byte state packet with 0 entries parses cleanly");

var exactEmptyResult = C1(58, 0xBF, 0x61);
exactEmptyResult[4] = WorldBossRaidPackets.OutcomeEscaped;
BinaryPrimitives.WriteUInt16LittleEndian(exactEmptyResult.AsSpan(7), 605);
Str(exactEmptyResult, 23, 24, "ExactResultBoss");
Check(WorldBossRaidPackets.TryParseResult(exactEmptyResult, out var parsedExactResult)
      && !parsedExactResult.Defeated && parsedExactResult.TopEntries.Count == 0
      && parsedExactResult.DurationSeconds == 605,
    "exact 58-byte result packet with 0 entries parses cleanly");

// Partial trailing entry (14 bytes instead of 15) must not throw IndexOutOfRangeException.
var partialEntryState = new byte[54 + 14];
Array.Copy(exactEmptyState, partialEntryState, 54);
partialEntryState[1] = (byte)partialEntryState.Length;
partialEntryState[53] = 1;
Check(WorldBossRaidPackets.TryParseState(partialEntryState, out var parsedPartialState)
      && parsedPartialState.TopEntries.Count == 0,
    "partial 14-byte trailing entry in state packet is ignored safely");

var partialEntryResult = new byte[58 + 14];
Array.Copy(exactEmptyResult, partialEntryResult, 58);
partialEntryResult[1] = (byte)partialEntryResult.Length;
partialEntryResult[57] = 1;
Check(WorldBossRaidPackets.TryParseResult(partialEntryResult, out var parsedPartialResult)
      && parsedPartialResult.TopEntries.Count == 0,
    "partial 14-byte trailing entry in result packet is ignored safely");

// 8. Out-of-order trailing Inactive state after Result does NOT wipe out an open Result summary,
//    while large uint.MaxValue rewards/damage and multi-hour timers format cleanly.
await Route(BuildResult(0, 57, 3665, 1, uint.MaxValue, uint.MaxValue, uint.MaxValue, "Selupan", "Hero",
    ("Hero", uint.MaxValue, false, true)));
await Route(BuildState(WorldBossRaidPackets.PhaseInactive, 459, 57, 0, 0, 0, 0, 0, 0, 0, 0, "Selupan"));
var maxResultVm = WorldBossRaidResultControl.BuildViewModel(manager);
Check(manager.IsResultVisible && !manager.IsHudVisible && maxResultVm is not null
      && maxResultVm.DurationText == "61:05"
      && maxResultVm.OwnDamageText.Contains("4,294,967,295")
      && maxResultVm.RewardText.Contains("4,294,967,295 Zen")
      && maxResultVm.TopRows[0].DamageText == "4,294,967,295",
    "trailing inactive state preserves open result window and uint.MaxValue / 61:05 timer format cleanly");

// 9. Control & handler constructor guards, ResultControl.Hide() dismissal, and logout ScheduleSessionReset().
bool hudNullGuard = false, resultNullGuard = false, handlerNullGuard = false;
try { _ = new WorldBossRaidHudControl(null!); } catch (ArgumentNullException) { hudNullGuard = true; }
try { _ = new WorldBossRaidResultControl(null!); } catch (ArgumentNullException) { resultNullGuard = true; }
try { _ = new Client.Main.Networking.PacketHandling.Handlers.WorldBossRaidHandler(null!); } catch (ArgumentNullException) { handlerNullGuard = true; }
Check(hudNullGuard && resultNullGuard && handlerNullGuard,
    "HUD control, result control and packet handler reject null manager");

var hudControl = new WorldBossRaidHudControl(manager);
var resultControl = new WorldBossRaidResultControl(manager);
await Route(BuildState(WorldBossRaidPackets.PhaseCountdown, 44, 0, 100, 110, 5000, 5000, 3605, 3, 0, 0, "Red Dragon"));
hudControl.Update(new Microsoft.Xna.Framework.GameTime());
Check(hudControl.Visible && hudControl.ViewModel?.TimerText == "60:05",
    "HUD control becomes visible on Update during active countdown and formats 60:05 timer");

resultControl.Hide();
Check(!manager.IsResultVisible && manager.IsHudVisible,
    "ResultControl.Hide() dismisses result without clearing active HUD state");

var scheduleSessionReset = typeof(NetworkManager).GetMethod("ScheduleSessionReset", BindingFlags.Instance | BindingFlags.NonPublic)!;
await Route(BuildResult(0, 0, 45, 1, 1000, 500, 1000, "Red Dragon", "Hero"));
await Route(BuildState(WorldBossRaidPackets.PhaseActive, 49, 7, 20, 25, 9000, 10000, 180, 2, 1, 1000, "Hydra"));
scheduleSessionReset.Invoke(network, null);
dispatcher.ProcessPending();
hudControl.Update(new Microsoft.Xna.Framework.GameTime());
Check(!manager.IsHudVisible && !manager.IsResultVisible && !hudControl.Visible,
    "NetworkManager.ScheduleSessionReset (logout) clears both active raid state and open result");

// ───────────────────────── Vietnamese interface texts ─────────────────────────
Client.Main.Core.Utilities.UiLanguage.Vietnamese = true;
await Route(BuildState(WorldBossRaidPackets.PhaseCountdown, 49, 7, 20, 25, 9000, 10000, 180, 2, 1, 1000, "Hydra"));
hud = WorldBossRaidHudControl.BuildViewModel(manager);
Check(hud is not null && hud.PhaseLabel == "CHUẨN BỊ" && hud.MapText == "Bản đồ 7" && hud.OwnRankText == "Hạng #1"
      && hud.OwnDamageText.StartsWith("Sát thương"),
    "HUD texts in Vietnamese", $"{hud?.PhaseLabel} | {hud?.MapText} | {hud?.OwnRankText}");
await Route(BuildResult(0, 0, 45, 1, 1000, 500, 1000, "Hydra", "Hero"));
resultVm = WorldBossRaidResultControl.BuildViewModel(manager);
Check(resultVm is not null && resultVm.Headline == "CHIẾN THẮNG" && resultVm.KillerText == "Đòn kết liễu: Hero"
      && resultVm.RewardText.StartsWith("Phần thưởng:"),
    "result texts in Vietnamese", $"{resultVm?.Headline} | {resultVm?.KillerText} | {resultVm?.RewardText}");
Client.Main.Core.Utilities.UiLanguage.Vietnamese = false;

manager.Reset();

Console.WriteLine(failures == 0 ? "ALL WORLD BOSS CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
Environment.ExitCode = failures == 0 ? 0 : 1;

#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Threading.Tasks;
using Client.Main.Controls.UI;
using Client.Main.Controls.UI.Game.CastleSiege;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Client.Main.Scenes;
using Client.Main.Worlds;
using Microsoft.Extensions.Logging;
using static Client.Main.Core.Client.CastleSiegeManager;

namespace Client.Main.Networking.PacketHandling.Handlers
{
    /// <summary>
    /// Castle Siege packets of OpenMU (ServerToClientPackets.xml 0xB2-0xBB). The OpenMU packet NuGet has no
    /// server-to-client siege structs, so the fields are read at the offsets of the server specification.
    /// </summary>
    public class CastleSiegeHandler : IGamePacketHandler
    {
        private readonly ILogger<CastleSiegeHandler> _logger;
        private readonly CastleSiegeManager _siege;

        public CastleSiegeHandler(ILoggerFactory loggerFactory, CastleSiegeManager siege)
        {
            _logger = loggerFactory.CreateLogger<CastleSiegeHandler>();
            _siege = siege;
        }

        // ─────────────────────────────── Status / registration ───────────────────────────────

        [PacketHandler(0xB2, 0x00)] // CastleSiegeStatusResponse
        public Task HandleStatusAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 46, "status")) return Task.CompletedTask;
            var s = packet.Span;
            bool ok = s[4] == 1;
            var state = (SiegeState)s[5];
            var start = ReadDate(s[6..]);
            var end = ReadDate(s[12..]);
            var siegeStart = ReadDate(s[18..]);
            string guild = ReadString(s.Slice(24, 8));
            string master = ReadString(s.Slice(32, 10));
            uint remaining = BinaryPrimitives.ReadUInt32BigEndian(s[42..]);
            Run(() =>
            {
                bool wasRunning = _siege.IsBattleRunning;
                if (ok) _siege.SetStatus(state, start, end, siegeStart, guild, master, remaining);
                else _siege.SetStatusUnavailable();
                if (wasRunning != _siege.IsBattleRunning)
                    ValleyOfLorenWorld.SetCastleSiegeBattleActive(_siege.IsBattleRunning);
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x01)] // CastleSiegeRegistrationResponse
        public Task HandleRegistrationAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 5, "registration")) return Task.CompletedTask;
            byte result = packet.Span[4];
            string text = result switch
            {
                1 => UiLanguage.T("Your guild has been registered for the Castle Siege.", "Bang hội của bạn đã đăng ký Công thành."),
                2 => UiLanguage.T("Your guild is already registered.", "Bang hội của bạn đã đăng ký rồi."),
                3 => UiLanguage.T("The castle owner's guild defends the castle and cannot register.", "Bang hội chủ thành phòng thủ lâu đài nên không thể đăng ký."),
                4 => UiLanguage.T("Only the guild master can register the guild.", "Chỉ bang chủ mới có thể đăng ký bang hội."),
                5 => UiLanguage.T("The guild master's level is too low to register.", "Cấp của bang chủ quá thấp để đăng ký."),
                6 => UiLanguage.T("You are not a member of a guild.", "Bạn không phải thành viên của bang hội nào."),
                7 => UiLanguage.T("Guild registration is closed.", "Đã đóng đăng ký bang hội."),
                8 => UiLanguage.T("Your guild does not have enough members.", "Bang hội của bạn không đủ thành viên."),
                _ => UiLanguage.T("The guild could not be registered.", "Không thể đăng ký bang hội."),
            };
            Run(() =>
            {
                RequestDialog.ShowInfo(text);
                if (result == 1) CastleSiegeWindow.Instance.RequestData();
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x02)] // CastleSiegeUnregisterResponse
        public Task HandleUnregisterAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 5, "unregister")) return Task.CompletedTask;
            byte result = packet.Span[4];
            string text = result switch
            {
                1 => UiLanguage.T("Your guild gave up the Castle Siege registration.", "Bang hội của bạn đã hủy đăng ký Công thành."),
                2 => UiLanguage.T("Your guild is not registered.", "Bang hội của bạn chưa đăng ký."),
                3 => UiLanguage.T("The registration can only be withdrawn during the guild registration period.", "Chỉ có thể hủy đăng ký trong thời gian đăng ký bang hội."),
                _ => UiLanguage.T("The registration could not be withdrawn.", "Không thể hủy đăng ký."),
            };
            Run(() =>
            {
                RequestDialog.ShowInfo(text);
                if (result == 1) CastleSiegeWindow.Instance.RequestData();
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x03)] // CastleSiegeRegistrationStateResponse
        public Task HandleRegistrationStateAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 19, "registration state")) return Task.CompletedTask;
            var s = packet.Span;
            bool registered = s[4] == 1;
            string guild = ReadString(s.Slice(5, 8));
            uint marks = BinaryPrimitives.ReadUInt32BigEndian(s[13..]);
            bool givingUp = s[17] != 0;
            byte rank = s[18];
            Run(() => _siege.SetRegistration(registered, guild, marks, givingUp, rank));
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x04)] // CastleSiegeMarkRegistrationResponse
        public Task HandleMarkRegistrationAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 17, "mark registration")) return Task.CompletedTask;
            var s = packet.Span;
            byte result = s[4];
            uint marks = BinaryPrimitives.ReadUInt32BigEndian(s[13..]);
            Run(() =>
            {
                if (result == 1)
                {
                    _siege.SetMarks(marks);
                    Chat(UiLanguage.T($"Sign of Lord registered. Your guild has {marks} mark(s).", $"Đã đăng ký Dấu Chúa. Bang hội của bạn có {marks} dấu."));
                    return;
                }

                RequestDialog.ShowInfo(result switch
                {
                    2 => UiLanguage.T("Your guild is not registered for the Castle Siege.", "Bang hội của bạn chưa đăng ký Công thành."),
                    3 => UiLanguage.T("This item is not a Sign of Lord.", "Vật phẩm này không phải Dấu Chúa."),
                    _ => UiLanguage.T("Signs of Lord can only be registered during the mark registration period.", "Chỉ có thể đăng ký Dấu Chúa trong thời gian đăng ký dấu."),
                });
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB9, 0x02)] // CastleSiegeOwnerLogo: all zeros without owner
        public Task HandleOwnerLogoAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 36, "owner logo")) return Task.CompletedTask;
            var mark = GuildInfo.UnpackMark(packet.Span.Slice(4, 32));
            Run(() => _siege.SetOwnerGuildMark(mark));
            return Task.CompletedTask;
        }

        [PacketHandler(0xB4, PacketRouter.NoSubCode)] // CastleSiegeRegisteredGuildList (C2)
        public Task HandleRegisteredGuildListAsync(Memory<byte> packet)
        {
            if (!TryGetEntries(packet, 14, out int count, "registered guild list")) return Task.CompletedTask;
            var s = packet.Span;
            var guilds = new List<RegisteredGuild>(count);
            for (int i = 0; i < count; i++)
            {
                var e = s.Slice(12 + i * 14, 14);
                guilds.Add(new RegisteredGuild(ReadString(e[..8]), BinaryPrimitives.ReadUInt32BigEndian(e[8..]), e[12] != 0, e[13]));
            }
            Run(() => _siege.SetRegisteredGuilds(guilds));
            return Task.CompletedTask;
        }

        [PacketHandler(0xB5, PacketRouter.NoSubCode)] // CastleSiegeGuildList (C2): selected guilds and sides
        public Task HandleParticipantListAsync(Memory<byte> packet)
        {
            if (!TryGetEntries(packet, 16, out int count, "participant list")) return Task.CompletedTask;
            var s = packet.Span;
            var guilds = new List<Participant>(count);
            if (s[4] == 1)
            {
                for (int i = 0; i < count; i++)
                {
                    var e = s.Slice(12 + i * 16, 16);
                    guilds.Add(new Participant((JoinSide)e[0], e[1] != 0, ReadString(e.Slice(2, 8)), BinaryPrimitives.ReadUInt32LittleEndian(e[12..])));
                }
            }
            Run(() => _siege.SetParticipants(guilds));
            return Task.CompletedTask;
        }

        // ─────────────────────────────── Senior: taxes and defenses ───────────────────────────────

        [PacketHandler(0xB2, 0x05)] // CastleSiegeDefenseBuyResponse: a destroyed gate/statue was rebuilt
        public Task HandleDefenseBuyAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 16, "defense buy")) return Task.CompletedTask;
            var s = packet.Span;
            byte result = s[4];
            uint number = BinaryPrimitives.ReadUInt32LittleEndian(s[8..]);
            uint index = BinaryPrimitives.ReadUInt32LittleEndian(s[12..]);
            Run(() =>
            {
                if (result == 1)
                {
                    _siege.SetDefenseNpcBuilt(number, index);
                    RefreshDefenseList(number);
                }
                RequestDialog.ShowInfo(result switch
                {
                    1 => UiLanguage.T($"{DefenseName(number)} #{index} has been built.", $"Đã xây {DefenseName(number)} #{index}."),
                    2 => UiLanguage.T("Only the castle owner's guild master or assistant can build structures.", "Chỉ bang chủ hoặc phó bang chủ của bang hội chủ thành mới có thể xây công trình."),
                    3 => UiLanguage.T("You do not have enough Zen.", "Bạn không đủ Zen."),
                    4 => UiLanguage.T("This structure already exists.", "Công trình này đã tồn tại."),
                    7 => UiLanguage.T("The structure was not found.", "Không tìm thấy công trình."),
                    _ => UiLanguage.T("The structure could not be built.", "Không thể xây công trình."),
                });
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x06)] // CastleSiegeDefenseRepairResponse
        public Task HandleDefenseRepairAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 24, "defense repair")) return Task.CompletedTask;
            var s = packet.Span;
            byte result = s[4];
            uint number = BinaryPrimitives.ReadUInt32LittleEndian(s[8..]);
            uint index = BinaryPrimitives.ReadUInt32LittleEndian(s[12..]);
            uint hp = BinaryPrimitives.ReadUInt32LittleEndian(s[16..]);
            uint maxHp = BinaryPrimitives.ReadUInt32LittleEndian(s[20..]);
            Run(() =>
            {
                if (result == 1) _siege.UpdateDefenseNpcHp(number, index, hp, maxHp);
                RequestDialog.ShowInfo(result switch
                {
                    1 => UiLanguage.T("The structure has been repaired.", "Công trình đã được sửa chữa."),
                    2 => UiLanguage.T("Only the castle owner's guild master can repair structures.", "Chỉ bang chủ của bang hội chủ thành mới có thể sửa chữa công trình."),
                    3 => UiLanguage.T("You do not have enough Zen.", "Bạn không đủ Zen."),
                    7 => UiLanguage.T("The structure was not found.", "Không tìm thấy công trình."),
                    _ => UiLanguage.T("The structure could not be repaired.", "Không thể sửa chữa công trình."),
                });
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x07)] // CastleSiegeDefenseUpgradeResponse
        public Task HandleDefenseUpgradeAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 24, "defense upgrade")) return Task.CompletedTask;
            var s = packet.Span;
            byte result = s[4];
            uint number = BinaryPrimitives.ReadUInt32LittleEndian(s[8..]);
            uint index = BinaryPrimitives.ReadUInt32LittleEndian(s[12..]);
            uint type = BinaryPrimitives.ReadUInt32LittleEndian(s[16..]);
            uint level = BinaryPrimitives.ReadUInt32LittleEndian(s[20..]);
            Run(() =>
            {
                if (result == 1)
                {
                    _siege.SetDefenseNpcUpgrade(number, index, type, level);
                    RefreshDefenseList(number); // a life upgrade changes the HP
                }
                string kind = type switch { 1 => UiLanguage.T("Defense", "Phòng thủ"), 2 => UiLanguage.T("Regeneration", "Hồi phục"), 3 => UiLanguage.T("Life", "Sinh lực"), _ => UiLanguage.T("Upgrade", "Nâng cấp") };
                RequestDialog.ShowInfo(result switch
                {
                    1 => UiLanguage.T($"{DefenseName(number)} #{index}: {kind} upgraded to level {level}.", $"{DefenseName(number)} #{index}: {kind} đã nâng lên cấp {level}."),
                    2 => UiLanguage.T("Only the castle owner's guild master or assistant can upgrade structures.", "Chỉ bang chủ hoặc phó bang chủ của bang hội chủ thành mới có thể nâng cấp công trình."),
                    3 => UiLanguage.T("You do not have enough Zen.", "Bạn không đủ Zen."),
                    4 => UiLanguage.T("You do not have enough Jewels of Guardian.", "Bạn không đủ Ngọc Hộ Vệ."),
                    5 => UiLanguage.T("This upgrade is not available for the structure.", "Công trình này không có nâng cấp đó."),
                    6 => UiLanguage.T("This upgrade level is not available (upgrade one level at a time).", "Chưa thể nâng đến cấp này (mỗi lần nâng một cấp)."),
                    7 => UiLanguage.T("The structure was not found.", "Không tìm thấy công trình."),
                    _ => UiLanguage.T("The structure could not be upgraded (not during the battle).", "Không thể nâng cấp công trình (không được nâng trong trận chiến)."),
                });
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x08)] // CastleSiegeTaxInfoResponse
        public Task HandleTaxInfoAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 15, "tax info")) return Task.CompletedTask;
            var s = packet.Span;
            if (s[4] != 1)
            {
                _logger.LogInformation("Castle Siege tax info refused ({Result}).", s[4]);
                return Task.CompletedTask;
            }
            byte chaos = s[5], store = s[6];
            ulong treasury = BinaryPrimitives.ReadUInt64BigEndian(s[7..]);
            Run(() => _siege.SetTaxInfo(chaos, store, treasury));
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x09)] // CastleSiegeTaxChangeResponse
        public Task HandleTaxChangeAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 10, "tax change")) return Task.CompletedTask;
            var s = packet.Span;
            byte result = s[4], type = s[5];
            uint value = BinaryPrimitives.ReadUInt32BigEndian(s[6..]);
            Run(() =>
            {
                if (result == 1)
                {
                    _siege.SetTaxRate(type, value);
                    if (type == 3) Chat(UiLanguage.T($"The Land of Trials entrance fee is now {value:N0} Zen.", $"Phí vào Vùng Đất Thử Thách hiện là {value:N0} Zen."));
                }
                else RequestDialog.ShowInfo(result == 2
                    ? UiLanguage.T("Only the castle owner's guild master can change the taxes.", "Chỉ bang chủ của bang hội chủ thành mới có thể đổi thuế.")
                    : type == 3 ? UiLanguage.T($"The entrance fee could not be changed (0-{MaxHuntZoneFee:N0} Zen, not during the battle).", $"Không thể đổi phí vào cửa (0-{MaxHuntZoneFee:N0} Zen, không được đổi trong trận chiến).")
                    : UiLanguage.T("The tax rate could not be changed (0-3 %, not during the battle).", "Không thể đổi mức thuế (0-3 %, không được đổi trong trận chiến)."));
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x10)] // CastleSiegeTributeWithdrawResponse
        public Task HandleTributeWithdrawAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 13, "tribute withdraw")) return Task.CompletedTask;
            byte result = packet.Span[4];
            ulong amount = BinaryPrimitives.ReadUInt64BigEndian(packet.Span[5..]);
            Run(() =>
            {
                if (result == 1)
                {
                    _siege.SetTreasury(_siege.Treasury >= amount ? _siege.Treasury - amount : 0);
                    Chat(UiLanguage.T($"{amount:N0} Zen withdrawn from the castle treasury.", $"Đã rút {amount:N0} Zen từ ngân khố lâu đài."));
                }
                else RequestDialog.ShowInfo(result == 2
                    ? UiLanguage.T("Only the castle owner's guild master can withdraw the treasury.", "Chỉ bang chủ của bang hội chủ thành mới có thể rút ngân khố.")
                    : UiLanguage.T("The Zen could not be withdrawn.", "Không thể rút Zen."));
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x1A)] // CastleSiegeTaxRateNotification
        public Task HandleTaxRateAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 6, "tax rate")) return Task.CompletedTask;
            byte type = packet.Span[4], rate = packet.Span[5];
            Run(() => _siege.SetTaxRate(type, rate));
            return Task.CompletedTask;
        }

        [PacketHandler(0xB3, PacketRouter.NoSubCode)] // CastleSiegeNpcList (C2): gates or statues
        public Task HandleNpcListAsync(Memory<byte> packet)
        {
            if (!TryGetEntries(packet, 28, out int count, "npc list")) return Task.CompletedTask;
            var s = packet.Span;
            var npcs = new List<DefenseNpc>(count);
            for (int i = 0; i < count; i++)
            {
                var e = s.Slice(12 + i * 28, 28);
                npcs.Add(new DefenseNpc(
                    BinaryPrimitives.ReadUInt32LittleEndian(e),
                    BinaryPrimitives.ReadUInt32LittleEndian(e[4..]),
                    BinaryPrimitives.ReadUInt32LittleEndian(e[8..]),
                    BinaryPrimitives.ReadUInt32LittleEndian(e[12..]),
                    BinaryPrimitives.ReadUInt32LittleEndian(e[16..]),
                    BinaryPrimitives.ReadUInt32LittleEndian(e[20..]),
                    e[24], e[25], e[26] != 0));
            }
            Run(() => _siege.SetDefenseNpcs(npcs));
            return Task.CompletedTask;
        }

        // ─────────────────────────────── Gates ───────────────────────────────

        [PacketHandler(0xB2, 0x11)] // CastleSiegeGateInterfaceResponse: a lever was talked to
        public Task HandleGateInterfaceAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 7, "gate interface")) return Task.CompletedTask;
            byte result = packet.Span[4];
            ushort gate = BinaryPrimitives.ReadUInt16BigEndian(packet.Span[5..]);
            Run(() =>
            {
                if (result != 1)
                {
                    CloseNpc();
                    RequestDialog.ShowInfo(result == 2
                        ? UiLanguage.T("Only the defending guilds can operate the castle gates.", "Chỉ các bang hội phòng thủ mới có thể điều khiển cổng thành.")
                        : UiLanguage.T("The gate cannot be operated.", "Không thể điều khiển cổng."));
                    return;
                }

                bool open = _siege.GateOpen.TryGetValue(gate, out bool isOpen) && isOpen;
                RequestDialog.Show(open ? UiLanguage.T("The castle gate is open. Close it?", "Cổng thành đang mở. Đóng cổng?") : UiLanguage.T("The castle gate is closed. Open it?", "Cổng thành đang đóng. Mở cổng?"),
                    onAccept: () => _ = MuGame.Network?.GetCastleSiegeService()?.SendGateToggleAsync(!open, gate),
                    onReject: CloseNpc,
                    acceptText: open ? UiLanguage.T("Close gate", "Đóng cổng") : UiLanguage.T("Open gate", "Mở cổng"),
                    rejectText: UiLanguage.T("Cancel", "Hủy"));
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x12)] // CastleSiegeGateOperateResponse
        public Task HandleGateOperateAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 8, "gate operate")) return Task.CompletedTask;
            byte result = packet.Span[4];
            bool open = packet.Span[5] != 0;
            ushort gate = BinaryPrimitives.ReadUInt16BigEndian(packet.Span[6..]);
            Run(() =>
            {
                CloseNpc();
                if (result == 1)
                {
                    _siege.GateOpen[gate] = open;
                    Chat(open ? UiLanguage.T("The castle gate has been opened.", "Cổng thành đã được mở.") : UiLanguage.T("The castle gate has been closed.", "Cổng thành đã được đóng."));
                }
                else RequestDialog.ShowInfo(UiLanguage.T("The gate could not be operated.", "Không thể điều khiển cổng."));
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x13)] // CastleSiegeGateStateNotification
        public Task HandleGateStateAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 7, "gate state")) return Task.CompletedTask;
            bool open = packet.Span[4] != 0;
            ushort gate = BinaryPrimitives.ReadUInt16BigEndian(packet.Span[5..]);
            Run(() => _siege.GateOpen[gate] = open);
            return Task.CompletedTask;
        }

        // ─────────────────────────────── Battle ───────────────────────────────

        [PacketHandler(0xB2, 0x19)] // CastleSiegeJoinSideNotification
        public Task HandleJoinSideAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 5, "join side")) return Task.CompletedTask;
            var side = (JoinSide)packet.Span[4];
            Run(() =>
            {
                _siege.SetSide(side);
                // The server sends the side when the siege map is entered during Ready/Start: get the state timer.
                _ = MuGame.Network?.GetCastleSiegeService()?.SendStatusRequestAsync();
                if (side != JoinSide.None) Chat(UiLanguage.T($"Castle Siege: you fight on the {GetSideName(side)} side.", $"Công thành: bạn chiến đấu ở phe {GetSideName(side)}."));
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x15)] // CastleSiegeCrownAccessState
        public Task HandleCrownAccessAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 12, "crown access")) return Task.CompletedTask;
            var state = (CrownAccess)packet.Span[4];
            uint ms = BinaryPrimitives.ReadUInt32LittleEndian(packet.Span[8..]);
            Run(() =>
            {
                _siege.SetCrownAccess(state, ms);
                string? text = state switch
                {
                    CrownAccess.Started => UiLanguage.T("Crown registration started. Hold your position!", "Đã bắt đầu đăng ký Vương Miện. Hãy giữ vị trí!"),
                    CrownAccess.Failed => UiLanguage.T("Crown registration was interrupted.", "Đăng ký Vương Miện đã bị gián đoạn."),
                    CrownAccess.OccupiedByOtherPlayer => UiLanguage.T("Another player is registering at the Crown.", "Người chơi khác đang đăng ký tại Vương Miện."),
                    CrownAccess.OccupiedByOtherSide => UiLanguage.T("The Crown switches are not held by your side.", "Phe của bạn chưa giữ các công tắc Vương Miện."),
                    _ => null,
                };
                if (text != null) Chat(text);
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x16)] // CastleSiegeCrownStateUpdate: 0 accessible, 1 protected
        public Task HandleCrownStateAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 5, "crown state")) return Task.CompletedTask;
            byte state = packet.Span[4];
            Run(() => _siege.SetCrownAccessible(state == 0));
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x18)] // CastleSiegeBattleProcess: 1 = the crown was registered (ownership change)
        public Task HandleBattleProcessAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 13, "battle process")) return Task.CompletedTask;
            byte state = packet.Span[4];
            string guild = ReadString(packet.Span.Slice(5, 8));
            Run(() =>
            {
                if (state == 1)
                {
                    Chat(UiLanguage.T($"The guild {guild} has seized the Crown and taken the castle!", $"Bang hội {guild} đã chiếm Vương Miện và giành lâu đài!"));
                    // Sides swap on capture: refresh owner and side-dependent data.
                    _ = MuGame.Network?.GetCastleSiegeService()?.SendStatusRequestAsync();
                }
                else Chat(UiLanguage.T($"The guild {guild} started the Crown registration.", $"Bang hội {guild} đã bắt đầu đăng ký Vương Miện."));
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x1D)] // CastleSiegeGuildCommand from the commander
        public Task HandleGuildCommandAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 8, "guild command")) return Task.CompletedTask;
            var s = packet.Span;
            string command = s[7] switch { 0 => UiLanguage.T("Attack", "Tấn công"), 1 => UiLanguage.T("Defend", "Phòng thủ"), _ => UiLanguage.T("Wait", "Chờ") };
            string text = UiLanguage.T($"Command (group {s[4] + 1}): {command} at {s[5]}, {s[6]}", $"Lệnh (nhóm {s[4] + 1}): {command} tại {s[5]}, {s[6]}");
            Run(() =>
            {
                _siege.SetCommand(text);
                Chat(text);
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x20)] // CastleSiegeSwitchInfo
        public Task HandleSwitchInfoAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 27, "switch info")) return Task.CompletedTask;
            var s = packet.Span;
            ushort id = BinaryPrimitives.ReadUInt16BigEndian(s[4..]);
            var info = new SwitchInfo(s[6] != 0, (JoinSide)s[7], ReadString(s.Slice(8, 8)), ReadString(s.Slice(16, 11)));
            Run(() => _siege.Switches[id] = info);
            return Task.CompletedTask;
        }

        [PacketHandler(0xB9, 0x01)] // CastleSiegeLifeStoneBuildTime: build stage 0-5 of a Life Stone in view
        public Task HandleLifeStoneAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 7, "life stone")) return Task.CompletedTask;
            ushort id = BinaryPrimitives.ReadUInt16BigEndian(packet.Span[4..]);
            byte stage = packet.Span[6];
            Run(() => _siege.LifeStoneBuildTime[id] = stage);
            return Task.CompletedTask;
        }

        [PacketHandler(0xB6, PacketRouter.NoSubCode)] // CastleSiegeMiniMapPlayerPositions (C2, commanders)
        public Task HandleMiniMapPlayersAsync(Memory<byte> packet)
        {
            var s = packet.Span;
            if (s.Length < 8) return Task.CompletedTask;
            int count = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(s[4..]), (uint)(s.Length - 8) / 2);
            var players = new List<(byte, byte)>(count);
            for (int i = 0; i < count; i++) players.Add((s[8 + i * 2], s[9 + i * 2]));
            Run(() => _siege.SetMiniMapPlayers(players));
            return Task.CompletedTask;
        }

        [PacketHandler(0xBB, PacketRouter.NoSubCode)] // CastleSiegeMiniMapNpcPositions (C2, commanders)
        public Task HandleMiniMapNpcsAsync(Memory<byte> packet)
        {
            var s = packet.Span;
            if (s.Length < 5) return Task.CompletedTask;
            int count = Math.Min(s[4], (s.Length - 5) / 3);
            var npcs = new List<(bool, byte, byte)>(count);
            for (int i = 0; i < count; i++) npcs.Add((s[5 + i * 3] == 0, s[6 + i * 3], s[7 + i * 3]));
            Run(() => _siege.SetMiniMapNpcs(npcs));
            return Task.CompletedTask;
        }

        // ─────────────────────────────── Siege machines ───────────────────────────────

        [PacketHandler(0xB7, 0x00)] // CastleSiegeMachineInterface: a catapult was talked to
        public Task HandleMachineInterfaceAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 8, "machine interface")) return Task.CompletedTask;
            bool ok = packet.Span[4] == 1;
            bool attack = packet.Span[5] == 1;
            ushort id = BinaryPrimitives.ReadUInt16BigEndian(packet.Span[6..]);
            Run(() =>
            {
                if (ok) CastleSiegeMachineWindow.Instance.ShowMachine(id, attack);
                else Chat(UiLanguage.T("The siege machine cannot be used right now.", "Hiện không thể dùng máy công thành."));
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB7, 0x01)] // CastleSiegeMachineUseResult
        public Task HandleMachineUseAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 10, "machine use")) return Task.CompletedTask;
            bool ok = packet.Span[4] == 1;
            byte x = packet.Span[8], y = packet.Span[9];
            Run(() => Chat(ok ? UiLanguage.T($"Siege machine fired at {x}, {y}.", $"Máy công thành đã bắn vào {x}, {y}.") : UiLanguage.T("The siege machine could not fire.", "Máy công thành không bắn được.")));
            return Task.CompletedTask;
        }

        [PacketHandler(0xB7, 0x02)] // CastleSiegeMachineRegionNotify: impact warning
        public Task HandleMachineRegionAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 7, "machine region")) return Task.CompletedTask;
            byte x = packet.Span[5], y = packet.Span[6];
            Run(() => Chat(UiLanguage.T($"Siege machine strike incoming at {x}, {y}!", $"Máy công thành sắp bắn vào {x}, {y}!")));
            return Task.CompletedTask;
        }

        // ─────────────────────────────── Land of Trials (hunting zone) ───────────────────────────────

        [PacketHandler(0xB9, 0x03)] // CastleSiegeHuntingZoneGuardInfo: the Land of Trials guard was talked to
        public Task HandleHuntZoneGuardInfoAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 20, "hunting zone guard info")) return Task.CompletedTask;
            var s = packet.Span;
            var access = (HuntZoneAccess)s[4];
            bool isPublic = s[5] != 0;
            uint fee = BinaryPrimitives.ReadUInt32LittleEndian(s[8..]);
            uint maxFee = BinaryPrimitives.ReadUInt32LittleEndian(s[12..]);
            uint step = BinaryPrimitives.ReadUInt32LittleEndian(s[16..]);
            Run(() =>
            {
                _siege.SetHuntZoneInfo(access, isPublic, fee, maxFee, step);
                string? closed = access == HuntZoneAccess.Failed ? UiLanguage.T("The Land of Trials is closed: the castle has no owner.", "Vùng Đất Thử Thách đã đóng: lâu đài chưa có chủ.")
                    : access == HuntZoneAccess.Guest && !isPublic ? UiLanguage.T("The castle owner has closed the Land of Trials to the public.", "Chủ thành đã đóng Vùng Đất Thử Thách với công chúng.")
                    : null;
                if (closed != null)
                {
                    CloseNpc();
                    RequestDialog.ShowInfo(closed);
                    return;
                }

                // ponytail: the owner's guild master only gets the entry dialog; public access / fee setting needs a window.
                string text = access switch
                {
                    HuntZoneAccess.OwnerAllianceMember => UiLanguage.T("Enter the Land of Trials? The castle owner's alliance enters for free.", "Vào Vùng Đất Thử Thách? Liên minh của chủ thành vào miễn phí."),
                    HuntZoneAccess.OwnerGuildMaster => UiLanguage.T($"Land of Trials: {(isPublic ? "open" : "closed")} to the public, entrance fee {fee:N0} Zen. Enter?", $"Vùng Đất Thử Thách: {(isPublic ? "mở" : "đóng")} với công chúng, phí vào cửa {fee:N0} Zen. Vào?"),
                    _ => fee > 0 ? UiLanguage.T($"Enter the Land of Trials for {fee:N0} Zen?", $"Vào Vùng Đất Thử Thách với {fee:N0} Zen?") : UiLanguage.T("Enter the Land of Trials?", "Vào Vùng Đất Thử Thách?"),
                };
                uint charged = access == HuntZoneAccess.Guest ? fee : 0;
                RequestDialog.Show(text,
                    onAccept: () => _ = MuGame.Network?.GetCastleSiegeService()?.SendHuntZoneEnterAsync(charged),
                    onReject: CloseNpc,
                    acceptText: UiLanguage.T("Enter", "Vào"),
                    rejectText: UiLanguage.T("Cancel", "Hủy"));
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB9, 0x05)] // CastleSiegeHuntingZoneEnterResponse: on success the server warps
        public Task HandleHuntZoneEnterAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 5, "hunting zone enter")) return Task.CompletedTask;
            bool ok = packet.Span[4] == 1;
            Run(() =>
            {
                // The server already dropped the guard dialog on success; closing also clears the client's NPC flag.
                CloseNpc();
                // Missing Zen / level is explained by the server's own blue message.
                Chat(ok ? UiLanguage.T("You entered the Land of Trials.", "Bạn đã vào Vùng Đất Thử Thách.") : UiLanguage.T("You could not enter the Land of Trials.", "Bạn không thể vào Vùng Đất Thử Thách."));
            });
            return Task.CompletedTask;
        }

        [PacketHandler(0xB2, 0x1F)] // CastleSiegeHuntingZoneEntranceSettingResponse: IsPublic is the current setting
        public Task HandleHuntZoneEntranceSettingAsync(Memory<byte> packet)
        {
            if (!HasLength(packet, 6, "hunting zone entrance setting")) return Task.CompletedTask;
            byte result = packet.Span[4];
            bool isPublic = packet.Span[5] != 0;
            Run(() =>
            {
                _siege.SetHuntZonePublic(isPublic);
                if (result == 1) Chat(isPublic ? UiLanguage.T("The Land of Trials is now open to the public.", "Vùng Đất Thử Thách hiện mở cho công chúng.") : UiLanguage.T("The Land of Trials is now closed to the public.", "Vùng Đất Thử Thách hiện đã đóng với công chúng."));
                else RequestDialog.ShowInfo(result == 2
                    ? UiLanguage.T("Only the castle owner's guild master can change the Land of Trials access.", "Chỉ bang chủ của bang hội chủ thành mới có thể đổi quyền vào Vùng Đất Thử Thách.")
                    : UiLanguage.T("The Land of Trials access cannot be changed during the battle.", "Không thể đổi quyền vào Vùng Đất Thử Thách trong trận chiến."));
            });
            return Task.CompletedTask;
        }

        // ─────────────────────────────── Helpers ───────────────────────────────

        private static string DefenseName(uint number) => number == 283 ? UiLanguage.T("Guardian Statue", "Tượng Hộ Vệ") : UiLanguage.T("Gate", "Cổng");

        /// <summary>Re-reads the Senior's gate (277) or statue (283) list after a change the response does not carry.</summary>
        private static void RefreshDefenseList(uint number)
            => _ = MuGame.Network?.GetCastleSiegeService()?.SendDefenseListRequestAsync(number == 283);

        private bool HasLength(Memory<byte> packet, int length, string name)
        {
            if (packet.Length >= length) return true;
            _logger.LogWarning("Castle Siege {Name} packet too short: {Length}", name, packet.Length);
            return false;
        }

        /// <summary>C2 list packets: Result@4, count (uint LE)@8, entries@12.</summary>
        private bool TryGetEntries(Memory<byte> packet, int entrySize, out int count, string name)
        {
            count = 0;
            if (!HasLength(packet, 12, name)) return false;
            uint announced = BinaryPrimitives.ReadUInt32LittleEndian(packet.Span[8..]);
            count = (int)Math.Min(announced, (uint)(packet.Length - 12) / (uint)entrySize);
            return true;
        }

        private static string ReadString(ReadOnlySpan<byte> field) => PlayerShopListParser.ReadString(field);

        /// <summary>Wire date: year (ushort BE), month, day, hour, minute; zeros when the server has none.</summary>
        private static DateTime ReadDate(ReadOnlySpan<byte> s)
        {
            int year = BinaryPrimitives.ReadUInt16BigEndian(s);
            if (year is < 1 or > 9999 || s[2] is < 1 or > 12 || s[3] < 1 || s[3] > DateTime.DaysInMonth(year, s[2]) || s[4] > 23 || s[5] > 59)
                return DateTime.MinValue;
            return new DateTime(year, s[2], s[3], s[4], s[5], 0);
        }

        private static void Run(Action action) => MuGame.ScheduleOnMainThread(action);

        private static void Chat(string text)
            => (MuGame.Instance?.ActiveScene as GameScene)?.ChatLog?.AddMessage("System", text, MessageType.System);

        private static void CloseNpc() => _ = MuGame.Network?.GetCharacterService()?.SendCloseNpcRequestAsync();
    }
}

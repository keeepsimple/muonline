using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Threading.Tasks;
using Client.Data.ATT;
using Client.Main.Controllers;
using Client.Main.Controls;
using Client.Main.Controls.UI;
using Client.Main.Controls.UI.Game;
using Client.Main.Core.Client;
using Client.Main.Networking.Services;
using Client.Main.Scenes;
using Client.Main.Core.Utilities;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Network.Packets.ServerToClient;

namespace Client.Main.Networking.PacketHandling.Handlers
{
    /// <summary>
    /// Handles packets shared by the mini game events (Blood Castle, Chaos Castle, Devil Square, ...).
    /// </summary>
    public class MiniGameHandler : IGamePacketHandler
    {
        private readonly ILogger<MiniGameHandler> _logger;
        private readonly CharacterState _characterState;
        private readonly CharacterService _characterService;

        public MiniGameHandler(ILoggerFactory loggerFactory, CharacterState characterState, CharacterService characterService)
        {
            _logger = loggerFactory.CreateLogger<MiniGameHandler>();
            _characterState = characterState;
            _characterService = characterService;
        }

        private static string GetMiniGameName(byte type) => type switch
        {
            1 => UiLanguage.T("Devil Square", "Quảng Trường Quỷ"),
            2 => UiLanguage.T("Blood Castle", "Huyết Lâu"),
            3 => UiLanguage.T("Cursed Temple", "Đền Nguyền Rủa"),
            4 => UiLanguage.T("Chaos Castle", "Hỗn Nguyên Lâu"),
            5 => UiLanguage.T("Illusion Temple", "Đền Ảo Ảnh"),
            6 => "Doppelganger",
            _ => UiLanguage.T("The event", "Sự kiện"),
        };

        /// <summary>
        /// MiniGameOpeningState (0x91): answer to MiniGameOpeningStateRequest, e.g. after using an event ticket.
        /// Chaos Castle carries the minutes in two bytes and, when open, asks to enter with the pending ticket
        /// (WSclient.cpp ReceiveMatchTimer-like handling of 0x91, CChaosCastleTimeCheckMsgBoxLayout).
        /// </summary>
        [PacketHandler(0x91, PacketRouter.NoSubCode)]
        public Task HandleMiniGameOpeningStateAsync(Memory<byte> packet)
        {
            var span = packet.Span;
            if (span.Length < 7) return Task.CompletedTask;

            byte type = span[3];
            byte users = span[5];
            int minutes = type == 4 ? (span[4] << 8) | span[6] : span[4];
            string name = GetMiniGameName(type);
            var ticket = _characterState.PendingEventTicket;
            _characterState.PendingEventTicket = null;

            MuGame.ScheduleOnMainThread(() =>
            {
                _characterState.RaiseMiniGameOpeningState(type, minutes, users);
                if (minutes == 0xFFFF || (type != 4 && minutes == 0xFF))
                {
                    RequestDialog.ShowInfo(UiLanguage.T($"{name} is not scheduled on this server.", $"{name} không có lịch trên máy chủ này."));
                    return;
                }

                // Original (CChaosCastleTimeCheckMsgBoxLayout): with a ticket pending the box always has
                // OK / Cancel, also while the timer is still running; OK sends the enter request and the
                // server answers "not open" when it is too early.
                if (type == 4 && ticket is { Type: 4 } cc)
                {
                    string prompt = minutes > 0
                        ? (minutes >= 60
                            ? UiLanguage.T($"{name} opens in {minutes / 60} hour(s) {minutes % 60} minute(s).", $"{name} mở sau {minutes / 60} giờ {minutes % 60} phút.")
                            : UiLanguage.T($"{name} opens in {minutes} minute(s).", $"{name} mở sau {minutes} phút.")) + UiLanguage.T(" Try to enter anyway?", " Vẫn thử vào?")
                        : UiLanguage.T($"Chaos Castle is open ({users}/100 participants). Do you want to enter?", $"Hỗn Nguyên Lâu đang mở ({users}/100 người tham gia). Bạn có muốn vào không?");
                    RequestDialog.Show(
                        prompt,
                        onAccept: () => _ = _characterService.SendChaosCastleEnterRequestAsync(cc.Level, cc.Slot));
                    return;
                }

                if (minutes > 0)
                {
                    RequestDialog.ShowInfo(minutes >= 60
                        ? UiLanguage.T($"{name} opens in {minutes / 60} hour(s) {minutes % 60} minute(s).", $"{name} mở sau {minutes / 60} giờ {minutes % 60} phút.")
                        : UiLanguage.T($"{name} opens in {minutes} minute(s).", $"{name} mở sau {minutes} phút."));
                    return;
                }

                RequestDialog.ShowInfo(UiLanguage.T($"{name} is open now.", $"{name} đang mở."));
            });
            return Task.CompletedTask;
        }

        /// <summary>ChaosCastleEnterResult (0xAF/0x01).</summary>
        [PacketHandler(0xAF, 0x01)]
        public Task HandleChaosCastleEnterResultAsync(Memory<byte> packet)
        {
            if (packet.Length < 5) return Task.CompletedTask;
            byte result = packet.Span[4];
            if (result == 0) return Task.CompletedTask; // the server warps the player
            string text = result switch
            {
                1 => UiLanguage.T("You can't enter Chaos Castle: check the ticket and your level.", "Bạn không thể vào Hỗn Nguyên Lâu: hãy kiểm tra vé và cấp của bạn."),
                2 => UiLanguage.T("Chaos Castle is not open.", "Hỗn Nguyên Lâu chưa mở."),
                5 => UiLanguage.T("Chaos Castle is full.", "Hỗn Nguyên Lâu đã đầy."),
                7 => UiLanguage.T("You don't have enough Zen for the entrance fee.", "Bạn không đủ Zen để trả phí vào cửa."),
                8 => UiLanguage.T("Player killers can't enter Chaos Castle.", "Người chơi PK không thể vào Hỗn Nguyên Lâu."),
                _ => UiLanguage.T($"Entering Chaos Castle failed ({result}).", $"Vào Hỗn Nguyên Lâu thất bại ({result})."),
            };
            MuGame.ScheduleOnMainThread(() => RequestDialog.ShowInfo(text));
            return Task.CompletedTask;
        }

        /// <summary>
        /// 0x93: BloodCastleScore (Type 0xFF, 29 bytes), ChaosCastleScore (Type 0xFE, 29 bytes) or MiniGameScoreTable (Devil Square ranking).
        /// </summary>
        [PacketHandler(0x93, PacketRouter.NoSubCode)]
        public Task HandleScoreAsync(Memory<byte> packet)
        {
            var span = packet.Span;
            if (span.Length < 5) return Task.CompletedTask;

            if (span[4] == 0xFF && span.Length >= 29)
            {
                bool success = span[3] != 0;
                uint score = BinaryPrimitives.ReadUInt32LittleEndian(span[17..]);
                uint exp = BinaryPrimitives.ReadUInt32LittleEndian(span[21..]);
                uint zen = BinaryPrimitives.ReadUInt32LittleEndian(span[25..]);
                _logger.LogInformation("Event score (0x93): success {Success}, score {Score}, exp {Exp}, zen {Zen}.", success, score, exp, zen);
                MuGame.ScheduleOnMainThread(() =>
                {
                    BloodCastleResultControl.Instance?.ShowResult(success, exp, (int)zen, (int)score);
                    // One-shot result track; the castle maps have no map music, the warp out restores the next map's.
                    SoundController.Instance.PlayBackgroundMusic(success ? "Music/victory.mp3" : "Music/lose.mp3", loop: false);
                });
                return Task.CompletedTask;
            }

            if (span[4] == 0xFE && span.Length >= 29)
            {
                bool success = span[3] != 0;
                uint monsterKills = BinaryPrimitives.ReadUInt32LittleEndian(span[17..]);
                uint exp = BinaryPrimitives.ReadUInt32LittleEndian(span[21..]);
                uint playerKills = BinaryPrimitives.ReadUInt32LittleEndian(span[25..]);
                _logger.LogInformation("Chaos Castle score (0x93): success {Success}, monsters {Monsters}, players {Players}, exp {Exp}.", success, monsterKills, playerKills, exp);
                MuGame.ScheduleOnMainThread(() =>
                {
                    BloodCastleResultControl.Instance?.ShowChaosCastleResult(success, exp, (int)monsterKills, (int)playerKills);
                    SoundController.Instance.PlayBackgroundMusic(success ? "Music/victory.mp3" : "Music/lose.mp3", loop: false);
                });
                return Task.CompletedTask;
            }

            int rank = span[3];
            int count = span[4];
            var entries = new List<MiniGameScoreWindow.Entry>(count);
            for (int i = 0; i < count && 5 + (i + 1) * 24 <= span.Length; i++)
            {
                var item = span.Slice(5 + i * 24, 24);
                int end = item[..10].IndexOf((byte)0);
                string name = System.Text.Encoding.UTF8.GetString(end < 0 ? item[..10] : item[..end]);
                entries.Add(new MiniGameScoreWindow.Entry(name,
                    BinaryPrimitives.ReadUInt32LittleEndian(item[12..]),
                    BinaryPrimitives.ReadUInt32LittleEndian(item[16..]),
                    BinaryPrimitives.ReadUInt32LittleEndian(item[20..])));
            }

            _logger.LogInformation("Mini game score table (0x93): rank {Rank}, {Count} entries.", rank, entries.Count);
            ushort map = _characterState.MapId;
            string title = map is >= 18 and <= 23 or 53 ? UiLanguage.T("CHAOS CASTLE", "HỖN NGUYÊN LÂU") : map is 9 or 32 ? UiLanguage.T("DEVIL SQUARE", "QUẢNG TRƯỜNG QUỶ") : UiLanguage.T("EVENT RESULT", "KẾT QUẢ SỰ KIỆN");
            MuGame.ScheduleOnMainThread(() =>
            {
                (MuGame.Instance?.ActiveScene as GameScene)?.MiniGameScore?.ShowResults(title, rank, entries);
                if (map is 9 or 32 && _characterState.MapId == map)
                    SoundController.Instance.PlayBackgroundMusic("Music/devil_square_outro.mp3", loop: false);
            });
            return Task.CompletedTask;
        }

        /// <summary>
        /// Handles ChangeTerrainAttributes (0x46): the server sets or clears a terrain attribute
        /// on rectangular areas, e.g. opening the Blood Castle gates or collapsing the Chaos Castle floor.
        /// </summary>
        [PacketHandler(0x46, PacketRouter.NoSubCode)]
        public Task HandleChangeTerrainAttributesAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < 7)
                {
                    _logger.LogWarning("ChangeTerrainAttributes packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var message = new ChangeTerrainAttributes(packet);
                int areaCount = Math.Min((int)message.AreaCount, (packet.Length - 7) / ChangeTerrainAttributes.TerrainArea.Length);
                if (areaCount < message.AreaCount)
                {
                    _logger.LogWarning("ChangeTerrainAttributes announces {Announced} areas but carries only {Actual}.", message.AreaCount, areaCount);
                }

                var areas = new List<(int, int, int, int)>(areaCount);
                for (int i = 0; i < areaCount; i++)
                {
                    ChangeTerrainAttributes.TerrainArea area = message[i];
                    areas.Add((area.StartX, area.StartY, area.EndX, area.EndY));
                }

                // Server attribute values (1, 2, 4, 8, 16) are the low bits of TWFlags.
                var flag = (TWFlags)(byte)message.Attribute;
                bool remove = message.RemoveAttribute;

                MuGame.ScheduleOnMainThread(() =>
                {
                    if (MuGame.Instance?.ActiveScene?.World is not WorldControl world || world.Terrain == null)
                    {
                        _logger.LogDebug("ChangeTerrainAttributes ignored: no active world.");
                        return;
                    }

                    int changed = world.Terrain.ApplyAttributeChange(flag, remove, areas);
                    _logger.LogInformation(
                        "Terrain attribute {Flag} {Action} on {Areas} area(s), {Changed} tile(s) changed.",
                        flag, remove ? "removed" : "added", areas.Count, changed);
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling ChangeTerrainAttributes packet.");
            }

            return Task.CompletedTask;
        }
    }
}

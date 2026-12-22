using System;
using System.Buffers.Binary;
using System.Threading.Tasks;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Network.Packets.ClientToServer;

namespace Client.Main.Networking.PacketHandling.Handlers
{
    /// <summary>
    /// Handles the Gens packets of OpenMU (group 0xF8) and the gens NPC dialog (0xF9 01). These are not part of
    /// the NuGet packet library (0.9.8), so they are parsed by hand; layouts follow ServerToClientPackets.xml.
    /// </summary>
    public class GensHandler : IGamePacketHandler
    {
        private const ushort DuprianNpcNumber = 543;
        private const ushort VanertNpcNumber = 544;

        private readonly ILogger<GensHandler> _logger;
        private readonly NetworkManager _networkManager;

        public GensHandler(ILoggerFactory loggerFactory, NetworkManager networkManager)
        {
            _logger = loggerFactory.CreateLogger<GensHandler>();
            _networkManager = networkManager;
        }

        private GensManager Gens => _networkManager.GetGensManager();

        /// <summary>OpenNpcDialog (0xF9 01): NpcNumber @4 (LE short), gens contribution @8 (LE int).</summary>
        [PacketHandler(0xF9, 0x01)]
        public Task HandleOpenNpcDialogAsync(Memory<byte> packet)
        {
            if (packet.Length < 8)
                return Task.CompletedTask;

            ushort npc = (ushort)(packet.Span[4] | (packet.Span[5] << 8));
            GensType gens = npc switch
            {
                DuprianNpcNumber => GensType.Duprian,
                VanertNpcNumber => GensType.Vanert,
                _ => GensType.Undefined,
            };
            if (gens != GensType.Undefined)
                MuGame.ScheduleOnMainThread(() => Gens.RaiseNpcDialog(gens));
            else // Any other NpcDialog NPC is a quest NPC: OpenMU answers F6 30 with the available quests (F6 0A).
                _ = _networkManager.GetCharacterService().SendAvailableQuestsRequestAsync();
            return Task.CompletedTask;
        }

        /// <summary>GensJoinResponse (0xF8 02): result @4, gens @5.</summary>
        [PacketHandler(0xF8, 0x02)]
        public Task HandleJoinResponseAsync(Memory<byte> packet)
        {
            if (packet.Length < 6)
                return Task.CompletedTask;

            string text = packet.Span[4] switch
            {
                0 => UiLanguage.T("You have joined the gens.", "Bạn đã gia nhập Gens."),
                1 => UiLanguage.T("You are already a member of a gens.", "Bạn đã là thành viên của một Gens."),
                2 => UiLanguage.T("You left a gens recently. Try again later.", "Bạn vừa rời một Gens. Hãy thử lại sau."),
                3 => UiLanguage.T("Your level is too low to join a gens.", "Cấp của bạn quá thấp để gia nhập Gens."),
                4 => UiLanguage.T("Your guild belongs to a different gens.", "Bang hội của bạn thuộc một Gens khác."),
                5 => UiLanguage.T("Your guild master is not a member of the gens.", "Bang chủ của bạn không phải thành viên của Gens."),
                6 => UiLanguage.T("You can't join a gens while in a party.", "Bạn không thể gia nhập Gens khi đang trong nhóm."),
                7 => UiLanguage.T("Members of a guild alliance can't join a gens.", "Thành viên của liên minh bang hội không thể gia nhập Gens."),
                var r => UiLanguage.T($"Joining the gens failed ({r}).", $"Gia nhập Gens thất bại ({r})."),
            };
            MuGame.ScheduleOnMainThread(() => Gens.RaiseResult(text));
            return Task.CompletedTask;
        }

        /// <summary>GensLeaveResponse (0xF8 04): result @4.</summary>
        [PacketHandler(0xF8, 0x04)]
        public Task HandleLeaveResponseAsync(Memory<byte> packet)
        {
            if (packet.Length < 5)
                return Task.CompletedTask;

            string text = packet.Span[4] switch
            {
                0 => UiLanguage.T("You have left the gens.", "Bạn đã rời Gens."),
                1 => UiLanguage.T("You are not a member of a gens.", "Bạn không phải thành viên của Gens nào."),
                2 => UiLanguage.T("A guild master can't leave the gens.", "Bang chủ không thể rời Gens."),
                3 => UiLanguage.T("You are a member of a different gens than this NPC.", "Bạn thuộc một Gens khác với NPC này."),
                var r => UiLanguage.T($"Leaving the gens failed ({r}).", $"Rời Gens thất bại ({r})."),
            };
            MuGame.ScheduleOnMainThread(() => Gens.RaiseResult(text));
            return Task.CompletedTask;
        }

        /// <summary>GensRewardResponse (0xF8 0A): result @4.</summary>
        [PacketHandler(0xF8, 0x0A)]
        public Task HandleRewardResponseAsync(Memory<byte> packet)
        {
            if (packet.Length < 5)
                return Task.CompletedTask;

            string text = packet.Span[4] switch
            {
                0 => UiLanguage.T("You received the gens reward.", "Bạn đã nhận phần thưởng Gens."),
                1 => UiLanguage.T("Rewards are only given out during the reward period.", "Phần thưởng chỉ được phát trong thời gian nhận thưởng."),
                2 => UiLanguage.T("You are not eligible for a reward.", "Bạn không đủ điều kiện nhận thưởng."),
                3 => UiLanguage.T("Your inventory has not enough space for the reward.", "Túi đồ của bạn không đủ chỗ cho phần thưởng."),
                4 => UiLanguage.T("You already received the reward.", "Bạn đã nhận phần thưởng rồi."),
                5 => UiLanguage.T("You are a member of a different gens than this NPC.", "Bạn thuộc một Gens khác với NPC này."),
                6 => UiLanguage.T("You are not a member of a gens.", "Bạn không phải thành viên của Gens nào."),
                var r => UiLanguage.T($"Gens reward failed ({r}).", $"Nhận thưởng Gens thất bại ({r})."),
            };
            MuGame.ScheduleOnMainThread(() => Gens.RaiseResult(text));
            return Task.CompletedTask;
        }

        /// <summary>AssignCharactersToGens (C2 0xF8 05): PlayerCount @5, then 16 byte entries from @6: gens @0,
        /// player id @1 (BE), ranking position @4, rank @8, contribution @12 (LE ints).</summary>
        [PacketHandler(0xF8, 0x05)]
        public Task HandleAssignCharactersToGensAsync(Memory<byte> packet)
        {
            var span = packet.Span;
            if (span.Length < 6)
                return Task.CompletedTask;

            int count = Math.Min(span[5], (span.Length - 6) / 16);
            for (int i = 0; i < count; i++)
            {
                var entry = span.Slice(6 + i * 16, 16);
                ushort playerId = (ushort)(BinaryPrimitives.ReadUInt16BigEndian(entry[1..]) & 0x7FFF);
                Gens.AssignPlayer(playerId, (GensType)entry[0], BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]));
            }
            return Task.CompletedTask;
        }

        /// <summary>GensInfo (0xF8 07): gens @4, ranking position @8, rank @12, contribution @16, missing points for next rank @20 (LE ints).</summary>
        [PacketHandler(0xF8, 0x07)]
        public Task HandleGensInfoAsync(Memory<byte> packet)
        {
            if (packet.Length < 24)
            {
                _logger.LogWarning("GensInfo packet too short: {Length}", packet.Length);
                return Task.CompletedTask;
            }

            var span = packet.Span;
            var gens = (GensType)span[4];
            uint position = BitConverter.ToUInt32(span.Slice(8, 4));
            uint rank = BitConverter.ToUInt32(span.Slice(12, 4));
            uint contribution = BitConverter.ToUInt32(span.Slice(16, 4));
            uint next = BitConverter.ToUInt32(span.Slice(20, 4));
            MuGame.ScheduleOnMainThread(() => Gens.SetInfo(gens, position, rank, contribution, next));
            return Task.CompletedTask;
        }
    }
}

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Text;

namespace Client.Main.Networking.PacketHandling
{
    /// <summary>
    /// Hand-written parsers for the custom World Boss Raid packets (0xBF/0x60 state and 0xBF/0x61 result).
    /// Layouts follow the OpenMU ServerToClientPackets.xml definitions; spans include the 4-byte C1 header
    /// with sub-code.
    /// </summary>
    public static class WorldBossRaidPackets
    {
        public const byte StateSubCode = 0x60;
        public const byte ResultSubCode = 0x61;

        public const byte PhaseInactive = 0;
        public const byte PhaseCountdown = 1;
        public const byte PhaseActive = 2;

        public const byte OutcomeDefeated = 0;
        public const byte OutcomeEscaped = 1;

        public readonly record struct LeaderboardEntry(string Name, uint Damage, bool IsBot, bool IsSelf);

        public readonly record struct RaidState(
            byte Phase,
            ushort BossMonsterNumber,
            ushort MapNumber,
            byte PosX,
            byte PosY,
            uint CurrentHealth,
            uint MaxHealth,
            ushort RemainingSeconds,
            ushort ParticipantCount,
            ushort OwnRank,
            uint OwnDamage,
            string BossName,
            IReadOnlyList<LeaderboardEntry> TopEntries)
        {
            public bool IsHudVisible => Phase == WorldBossRaidPackets.PhaseCountdown || Phase == WorldBossRaidPackets.PhaseActive;

            public float HealthFraction => MaxHealth > 0
                ? Math.Clamp(CurrentHealth / (float)MaxHealth, 0f, 1f)
                : 0f;
        }

        public readonly record struct RaidResult(
            byte Outcome,
            ushort MapNumber,
            ushort DurationSeconds,
            ushort OwnRank,
            uint OwnDamage,
            uint RewardZen,
            uint RewardExperience,
            string BossName,
            string KillerName,
            IReadOnlyList<LeaderboardEntry> TopEntries)
        {
            public bool Defeated => Outcome == WorldBossRaidPackets.OutcomeDefeated;
        }

        private const int StateFixedLength = 54;
        private const int ResultFixedLength = 58;
        private const int EntryLength = 15;
        private const int MaxTopEntries = 5;

        /// <summary>0xBF/0x60 WorldBossRaidState.</summary>
        public static bool TryParseState(ReadOnlySpan<byte> p, out RaidState state)
        {
            state = default;
            if (p.Length < StateFixedLength)
                return false;

            var entries = ReadEntries(p, StateFixedLength, p[53]);
            state = new RaidState(
                p[4],
                BinaryPrimitives.ReadUInt16LittleEndian(p[5..]),
                BinaryPrimitives.ReadUInt16LittleEndian(p[7..]),
                p[9],
                p[10],
                BinaryPrimitives.ReadUInt32LittleEndian(p[11..]),
                BinaryPrimitives.ReadUInt32LittleEndian(p[15..]),
                BinaryPrimitives.ReadUInt16LittleEndian(p[19..]),
                BinaryPrimitives.ReadUInt16LittleEndian(p[21..]),
                BinaryPrimitives.ReadUInt16LittleEndian(p[23..]),
                BinaryPrimitives.ReadUInt32LittleEndian(p[25..]),
                ReadName(p.Slice(29, 24)),
                entries);
            return true;
        }

        /// <summary>0xBF/0x61 WorldBossRaidResult.</summary>
        public static bool TryParseResult(ReadOnlySpan<byte> p, out RaidResult result)
        {
            result = default;
            if (p.Length < ResultFixedLength)
                return false;

            var entries = ReadEntries(p, ResultFixedLength, p[57]);
            result = new RaidResult(
                p[4],
                BinaryPrimitives.ReadUInt16LittleEndian(p[5..]),
                BinaryPrimitives.ReadUInt16LittleEndian(p[7..]),
                BinaryPrimitives.ReadUInt16LittleEndian(p[9..]),
                BinaryPrimitives.ReadUInt32LittleEndian(p[11..]),
                BinaryPrimitives.ReadUInt32LittleEndian(p[15..]),
                BinaryPrimitives.ReadUInt32LittleEndian(p[19..]),
                ReadName(p.Slice(23, 24)),
                ReadName(p.Slice(47, 10)),
                entries);
            return true;
        }

        private static IReadOnlyList<LeaderboardEntry> ReadEntries(ReadOnlySpan<byte> p, int offset, byte declaredCount)
        {
            int available = (p.Length - offset) / EntryLength;
            int count = Math.Min(Math.Min((int)declaredCount, MaxTopEntries), Math.Max(0, available));
            if (count == 0)
                return Array.Empty<LeaderboardEntry>();

            var entries = new List<LeaderboardEntry>(count);
            for (int i = 0; i < count; i++)
            {
                var entry = p.Slice(offset + i * EntryLength, EntryLength);
                byte flags = entry[14];
                entries.Add(new LeaderboardEntry(
                    ReadName(entry[..10]),
                    BinaryPrimitives.ReadUInt32LittleEndian(entry[10..]),
                    (flags & 0x01) != 0,
                    (flags & 0x02) != 0));
            }

            return entries;
        }

        private static string ReadName(ReadOnlySpan<byte> field)
        {
            int end = field.IndexOf((byte)0);
            return Encoding.UTF8.GetString(end < 0 ? field : field[..end]);
        }
    }
}

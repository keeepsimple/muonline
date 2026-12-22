using System;
using System.Buffers.Binary;

namespace Client.Main.Networking.PacketHandling
{
    /// <summary>Custom wing/pet shown on a player. Null numbers mean "none" (wire value 0xFFFF).</summary>
    public readonly record struct CustomAppearanceState(ushort PlayerId, short? WingNumber, byte WingLevel, short? PetNumber);

    /// <summary>Parser for the custom 0xBF/0x62 appearance packet (C1, length 11, little-endian).</summary>
    public static class CustomAppearancePacket
    {
        public const byte SubCode = 0x62;
        private const int Length = 11;

        public static bool TryParse(ReadOnlySpan<byte> packet, out CustomAppearanceState state)
        {
            state = default;
            if (packet.Length < Length)
                return false;

            state = new CustomAppearanceState(
                BinaryPrimitives.ReadUInt16LittleEndian(packet[4..]),
                ReadNumber(packet[6..]),
                packet[8],
                ReadNumber(packet[9..]));
            return true;
        }

        private static short? ReadNumber(ReadOnlySpan<byte> p)
        {
            ushort v = BinaryPrimitives.ReadUInt16LittleEndian(p);
            return v == 0xFFFF || v > short.MaxValue ? null : (short)v;
        }
    }
}

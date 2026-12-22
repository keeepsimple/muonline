using System;
using System.Threading.Tasks;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;

namespace Client.Main.Networking.PacketHandling.Handlers
{
    /// <summary>Handles 0xBF/0x62: custom wing/pet of a player in view. Applied on the main thread.</summary>
    public class CustomAppearanceHandler : IGamePacketHandler
    {
        private readonly CustomAppearanceManager _manager;

        public CustomAppearanceHandler(CustomAppearanceManager manager)
        {
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        }

        [PacketHandler(0xBF, CustomAppearancePacket.SubCode)]
        public Task HandleAsync(Memory<byte> packet)
        {
            if (!CustomAppearancePacket.TryParse(packet.Span, out var state))
                return Task.CompletedTask;

            // Same masked id the scope/appearance handlers use.
            state = state with { PlayerId = (ushort)(state.PlayerId & 0x7FFF) };
            MuGame.ScheduleOnMainThread(() => _manager.Set(state));
            return Task.CompletedTask;
        }
    }
}

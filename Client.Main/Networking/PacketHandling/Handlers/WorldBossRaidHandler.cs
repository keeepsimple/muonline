using System;
using System.Threading.Tasks;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;

namespace Client.Main.Networking.PacketHandling.Handlers
{
    /// <summary>
    /// Handles the custom World Boss Raid packets: 0xBF/0x60 (state, sent periodically and on phase changes)
    /// and 0xBF/0x61 (result summary). Updates the <see cref="WorldBossRaidManager"/> on the main thread.
    /// </summary>
    public class WorldBossRaidHandler : IGamePacketHandler
    {
        private readonly WorldBossRaidManager _manager;

        public WorldBossRaidHandler(WorldBossRaidManager manager)
        {
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        }

        [PacketHandler(0xBF, WorldBossRaidPackets.StateSubCode)]
        public Task HandleStateAsync(Memory<byte> packet)
        {
            if (!WorldBossRaidPackets.TryParseState(packet.Span, out var state))
                return Task.CompletedTask;

            MuGame.ScheduleOnMainThread(() => _manager.ApplyState(state));
            return Task.CompletedTask;
        }

        [PacketHandler(0xBF, WorldBossRaidPackets.ResultSubCode)]
        public Task HandleResultAsync(Memory<byte> packet)
        {
            if (!WorldBossRaidPackets.TryParseResult(packet.Span, out var result))
                return Task.CompletedTask;

            MuGame.ScheduleOnMainThread(() => _manager.ApplyResult(result));
            return Task.CompletedTask;
        }

        /// <summary>Clears the raid state on disconnect, so the HUD and result window disappear.</summary>
        public void Reset() => _manager.Reset();
    }
}

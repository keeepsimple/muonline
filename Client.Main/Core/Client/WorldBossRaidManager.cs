using System;
using Client.Main.Networking.PacketHandling;

namespace Client.Main.Core.Client
{
    /// <summary>
    /// Stores the latest World Boss Raid state (0xBF/0x60) and result summary (0xBF/0x61) received from the
    /// server. Updated on the main thread by <c>WorldBossRaidHandler</c>; read by the raid HUD and result window.
    /// </summary>
    public sealed class WorldBossRaidManager
    {
        private WorldBossRaidPackets.RaidState? _state;
        private WorldBossRaidPackets.RaidResult? _result;

        /// <summary>Current visible raid state (countdown or active), or null when the HUD is hidden.</summary>
        public WorldBossRaidPackets.RaidState? State => _state;

        /// <summary>Latest raid result summary, or null when no result window should be shown.</summary>
        public WorldBossRaidPackets.RaidResult? Result => _result;

        /// <summary>Current protocol phase; 0 (inactive) when no raid state is visible.</summary>
        public byte Phase => _state?.Phase ?? WorldBossRaidPackets.PhaseInactive;

        public bool HasActiveRaid => _state is { Phase: WorldBossRaidPackets.PhaseCountdown or WorldBossRaidPackets.PhaseActive };

        public bool IsHudVisible => HasActiveRaid;

        public bool IsResultVisible => _result is not null;

        public void ApplyState(WorldBossRaidPackets.RaidState state)
        {
            _state = state.IsHudVisible ? state : null;
        }

        public void ApplyResult(WorldBossRaidPackets.RaidResult result)
        {
            _result = result;
            _state = null;
        }

        public void DismissResult()
        {
            _result = null;
        }

        /// <summary>Clears all raid state, e.g. when the connection is dropped or the session is reset.</summary>
        public void Reset()
        {
            _state = null;
            _result = null;
        }
    }
}

using System;
using System.Collections.Generic;
using Client.Main.Networking.PacketHandling;

namespace Client.Main.Core.Client
{
    /// <summary>
    /// Custom wing/pet state (0xBF/0x62) of players in view, keyed by masked player id. Main-thread only.
    /// <see cref="Changed"/> fires for every Set/Remove so the matching PlayerObject can re-apply it.
    /// </summary>
    public sealed class CustomAppearanceManager
    {
        private readonly Dictionary<ushort, CustomAppearanceState> _states = new();

        public event Action<ushort> Changed;

        public CustomAppearanceState? Get(ushort playerId) =>
            _states.TryGetValue(playerId, out var s) ? s : null;

        public void Set(CustomAppearanceState state)
        {
            if (state.WingNumber is null && state.PetNumber is null)
                _states.Remove(state.PlayerId);
            else
                _states[state.PlayerId] = state;
            Changed?.Invoke(state.PlayerId);
        }

        public void Remove(ushort playerId)
        {
            if (_states.Remove(playerId))
                Changed?.Invoke(playerId);
        }

        public void Reset() => _states.Clear();
    }
}

#nullable enable
using Client.Main.Networking.PacketHandling;

namespace Client.Main.Objects.Player
{
    /// <summary>
    /// Remembers the last standard (0x25 / appearance) wing and pet of a player even while a custom
    /// 0xBF/0x62 state hides them, so clearing the custom state restores what is really worn.
    /// </summary>
    internal sealed class AppearanceTracker
    {
        private short? _stdWing;
        private byte _stdWingLevel;
        private short? _stdPet;
        private CustomAppearanceState? _custom;

        public short? DisplayedWing => _custom?.WingNumber ?? _stdWing;
        public byte DisplayedWingLevel => _custom?.WingNumber != null ? _custom.Value.WingLevel : _stdWingLevel;
        public short? DisplayedPet => _custom?.PetNumber ?? _stdPet;
        public bool IsCustomWing => _custom?.WingNumber != null;
        public bool IsCustomPet => _custom?.PetNumber != null;

        public void OnStandardWingChanged(short? number, byte level) { _stdWing = number; _stdWingLevel = level; }
        public void OnStandardWingRemoved() { _stdWing = null; _stdWingLevel = 0; }
        public void OnStandardPetChanged(short? number) => _stdPet = number;
        public void OnStandardPetRemoved() => _stdPet = null;
        public void OnCustom(CustomAppearanceState? state) => _custom = state;
    }
}

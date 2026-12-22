#nullable enable
using System.Collections.Generic;
using Client.Main.Core.Utilities;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// Doppelganger entry dialog of Lugard (NpcWindowResponse LugardDoppelgangerEntry; the byte after the window is the
    /// minutes until the entrance opens). Enter sends DoppelgangerEnterRequest (0xBF/0x0E); a failed DoppelgangerEnterResult
    /// locks the button, EntranceAvailable (4) unlocks it.
    /// </summary>
    public sealed class DoppelgangerEnterControl : NpcDialogWindowBase
    {
        private static DoppelgangerEnterControl? _instance;
        private byte _minutes;

        private DoppelgangerEnterControl() : base(110, 1)
        {
            AddButton(0, 0, 2, () => UiLanguage.T("ENTER", "VÀO"), () => !EnterLocked,
                () => _ = MuGame.Network?.GetCharacterService()?.SendDoppelgangerEnterRequestAsync());
            AddCloseButton(0, 1, 2);
        }

        public static DoppelgangerEnterControl Instance => _instance ??= new DoppelgangerEnterControl();

        protected override string Title => "DOPPELGANGER"; // event name, kept in both languages
        protected override string? Subtitle => "Lugard";

        public bool EnterLocked { get; private set; }

        public override IReadOnlyList<string> BodyLines =>
        [
            _minutes == 0 ? UiLanguage.T("You may now enter.", "Bạn có thể vào ngay.")
                : UiLanguage.Vietnamese ? $"Cổng vào mở sau {_minutes} phút." : $"The entrance opens in {_minutes} minute(s).",
            UiLanguage.Vietnamese ? "Vé: Gương Không Gian hoặc Vé Miễn Phí Doppelganger." : "Ticket: Mirror of Dimensions or Doppelganger Free Ticket.",
            UiLanguage.T("Stop the monsters before they reach the magic circle.", "Ngăn quái vật trước khi chúng tới vòng tròn ma thuật."),
        ];

        public void ShowEntry(byte minutesUntilOpen)
        {
            _minutes = minutesUntilOpen;
            EnterLocked = minutesUntilOpen > 0;
            Show();
        }

        /// <summary>BF/0E: 0 entered (the server warps the player), 4 the entrance is available, others lock the button.</summary>
        public void ApplyEnterResult(byte result)
        {
            if (result == 0) Hide();
            else if (result == 4) { _minutes = 0; EnterLocked = false; }
            else EnterLocked = true;
        }
    }
}

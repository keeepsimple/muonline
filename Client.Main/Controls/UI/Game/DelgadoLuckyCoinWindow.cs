#nullable enable
using System.Collections.Generic;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// Lucky Coin dialog of Delgado (NpcWindowResponse DelgadoLuckyCoinRegistration). Opening asks for the registered
    /// count (0xBF/0x0B); Register sends 0xBF/0x0C, the exchange buttons 0xBF/0x0D with the coin tiers of OpenMU.
    /// </summary>
    public sealed class DelgadoLuckyCoinWindow : NpcDialogWindowBase
    {
        public static readonly uint[] ExchangeTiers = [10, 20, 30];

        private static DelgadoLuckyCoinWindow? _instance;

        private DelgadoLuckyCoinWindow() : base(110, 2)
        {
            AddButton(0, 0, 2, () => UiLanguage.T("REGISTER", "ĐĂNG KÝ"), () => true,
                () => _ = MuGame.Network?.GetCharacterService()?.SendLuckyCoinRegistrationRequestAsync());
            AddCloseButton(0, 1, 2);
            for (int i = 0; i < ExchangeTiers.Length; i++)
            {
                uint coins = ExchangeTiers[i];
                AddButton(1, i, ExchangeTiers.Length, () => UiLanguage.Vietnamese ? $"ĐỔI {coins}" : $"EXCHANGE {coins}", () => true,
                    () => _ = MuGame.Network?.GetCharacterService()?.SendLuckyCoinExchangeRequestAsync(coins));
            }
        }

        public static DelgadoLuckyCoinWindow Instance => _instance ??= new DelgadoLuckyCoinWindow();

        protected override string Title => UiLanguage.T("LUCKY COIN", "ĐỒNG XU MAY MẮN");
        protected override string? Subtitle => "Delgado";

        public override IReadOnlyList<string> BodyLines =>
        [
            UiLanguage.Vietnamese ? $"Đồng Xu May Mắn đã đăng ký: {EventItemState.LuckyCoinsRegistered}" : $"Registered Lucky Coins: {EventItemState.LuckyCoinsRegistered}",
            UiLanguage.T("Register adds one Lucky Coin of your inventory.", "Đăng ký sẽ thêm một Đồng Xu May Mắn trong túi đồ của bạn."),
            UiLanguage.T("Exchange trades 10, 20 or 30 Lucky Coins of your inventory for a reward.", "Đổi 10, 20 hoặc 30 Đồng Xu May Mắn trong túi đồ lấy phần thưởng."),
        ];

        public void Open()
        {
            StatusText = null;
            Show();
            _ = MuGame.Network?.GetCharacterService()?.SendLuckyCoinCountRequestAsync();
        }
    }
}

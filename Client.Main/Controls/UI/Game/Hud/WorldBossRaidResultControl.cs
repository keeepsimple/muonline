#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Common;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Controls.UI.Game.Friends;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Client.Main.Networking.PacketHandling;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game.Hud
{
    /// <summary>One leaderboard row of the world boss result summary.</summary>
    public readonly record struct WorldBossRaidResultRow(
        int Rank,
        string Name,
        string DisplayName,
        uint Damage,
        string DamageText,
        bool IsBot,
        bool IsSelf);

    /// <summary>Testable snapshot of the world boss raid result summary.</summary>
    public sealed record WorldBossRaidResultViewModel(
        bool Defeated,
        string Headline,
        string Subtitle,
        string BossName,
        string KillerName,
        string KillerText,
        ushort DurationSeconds,
        string DurationText,
        ushort OwnRank,
        string OwnRankText,
        uint OwnDamage,
        string OwnDamageText,
        uint RewardZen,
        uint RewardExperience,
        string RewardText,
        IReadOnlyList<WorldBossRaidResultRow> TopRows);

    /// <summary>
    /// Result window shown after a world boss raid ends (boss defeated or time ran out): outcome headline,
    /// boss/killer, own rank and damage, zen/experience rewards and the top 5 damage leaderboard.
    /// Driven by <see cref="WorldBossRaidManager.Result"/>.
    /// </summary>
    public sealed class WorldBossRaidResultControl : MessengerWindowBase
    {
        private const int WIDTH = 480;
        private const int ROW_HEIGHT = 20;
        private const int LINE_HEIGHT = 18;
        private const int BUTTON_HEIGHT = 32;
        private const int MAX_TOP_ROWS = 5;

        private readonly WorldBossRaidManager _manager;
        private WorldBossRaidPackets.RaidResult? _shownResult;
        private WorldBossRaidResultViewModel? _viewModel;
        private bool _closeHovered;

        public WorldBossRaidResultControl(WorldBossRaidManager manager)
            : base(WIDTH, 250)
        {
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
            Align = ControlAlign.HorizontalCenter | ControlAlign.VerticalCenter;
        }

        public WorldBossRaidResultViewModel? ViewModel => _viewModel;

        protected override string Title => "WORLD BOSS RAID";

        protected override string? Subtitle => _viewModel?.Headline;

        /// <summary>Builds the result view model, or null when no result should be shown.</summary>
        public static WorldBossRaidResultViewModel? BuildViewModel(WorldBossRaidManager? manager)
        {
            var result = manager?.Result;
            if (result is not { } raid)
                return null;

            bool defeated = raid.Defeated;
            var rows = new List<WorldBossRaidResultRow>(Math.Min(raid.TopEntries.Count, MAX_TOP_ROWS));
            int count = Math.Min(raid.TopEntries.Count, MAX_TOP_ROWS);
            for (int i = 0; i < count; i++)
            {
                var entry = raid.TopEntries[i];
                string display = entry.IsBot ? $"[BOT] {entry.Name}" : entry.Name;
                rows.Add(new WorldBossRaidResultRow(
                    i + 1,
                    entry.Name,
                    display,
                    entry.Damage,
                    entry.Damage.ToString("N0", CultureInfo.InvariantCulture),
                    entry.IsBot,
                    entry.IsSelf));
            }

            string headline = defeated ? UiLanguage.T("VICTORY", "CHIẾN THẮNG") : UiLanguage.T("TIME UP", "HẾT GIỜ");
            string subtitle = defeated
                ? UiLanguage.T("The world boss was defeated!", "World Boss đã bị đánh bại!")
                : UiLanguage.T("The world boss escaped before time ran out.", "World Boss đã trốn thoát trước khi hết giờ.");
            string killerText = defeated && !string.IsNullOrWhiteSpace(raid.KillerName)
                ? $"{UiLanguage.T("Killing blow", "Đòn kết liễu")}: {raid.KillerName}"
                : subtitle;
            string durationText = $"{raid.DurationSeconds / 60}:{raid.DurationSeconds % 60:00}";
            string rewardText = $"{UiLanguage.T("Rewards", "Phần thưởng")}: {raid.RewardZen.ToString("N0", CultureInfo.InvariantCulture)} Zen  +  {raid.RewardExperience.ToString("N0", CultureInfo.InvariantCulture)} EXP";
            return new WorldBossRaidResultViewModel(
                defeated,
                headline,
                subtitle,
                raid.BossName,
                raid.KillerName,
                killerText,
                raid.DurationSeconds,
                durationText,
                raid.OwnRank,
                raid.OwnRank > 0 ? $"{UiLanguage.T("Rank", "Hạng")} #{raid.OwnRank}" : UiLanguage.T("Rank -", "Hạng -"),
                raid.OwnDamage,
                $"{UiLanguage.T("Damage", "Sát thương")} {raid.OwnDamage.ToString("N0", CultureInfo.InvariantCulture)}",
                raid.RewardZen,
                raid.RewardExperience,
                rewardText,
                rows);
        }

        public override void Update(GameTime gameTime)
        {
            var result = _manager.Result;
            if (result is null)
            {
                if (Visible)
                    Hide();
                _shownResult = null;
                _viewModel = null;
                base.Update(gameTime);
                return;
            }

            if (_shownResult != result)
            {
                _shownResult = result;
                _viewModel = BuildViewModel(_manager);
                if (_viewModel is not null)
                {
                    Resize(_viewModel);
                    Show();
                }
            }

            base.Update(gameTime);
        }

        public override void Hide()
        {
            base.Hide();
            _manager.DismissResult();
            _shownResult = null;
            _viewModel = null;
        }

        private void Resize(WorldBossRaidResultViewModel vm)
        {
            int details = 4;
            int rows = vm.TopRows.Count;
            int height = HeaderHeight + 14 + 24 + 2 * LINE_HEIGHT + details * LINE_HEIGHT
                         + (rows > 0 ? 10 + ROW_HEIGHT + rows * ROW_HEIGHT : 0)
                         + 14 + BUTTON_HEIGHT + Pad;
            ControlSize = ViewSize = new Point(WIDTH, height);
        }

        private Rectangle CloseButtonLocal => new(WIDTH / 2 - 60, WindowHeight - Pad - BUTTON_HEIGHT, 120, BUTTON_HEIGHT);

        protected override void UpdateContent(GameTime gameTime, bool mouseInside, int wheel)
            => _closeHovered = Translate(CloseButtonLocal).Contains(MousePosition);

        protected override bool HandleClick()
        {
            if (!_closeHovered)
                return false;
            Hide();
            return true;
        }

        protected override void DrawContent(SpriteBatch sb, GameTime gameTime)
        {
            if (_viewModel is not { } vm)
                return;

            var pixel = GraphicsManager.Instance.Pixel;
            int y = HeaderHeight + 14;
            Color headlineColor = vm.Defeated ? ModernHudTheme.Success : ModernHudTheme.Danger;

            PlayerShopUi.DrawTextCentered(sb, vm.BossName, Translate(new Rectangle(0, y, WIDTH, 24)), ModernHudTheme.TextGold, 16f, Alpha);
            y += 24;
            PlayerShopUi.DrawTextCentered(sb, vm.Subtitle, Translate(new Rectangle(0, y, WIDTH, LINE_HEIGHT)), headlineColor, 12f, Alpha);
            y += LINE_HEIGHT;
            PlayerShopUi.DrawTextCentered(sb, vm.KillerText, Translate(new Rectangle(0, y, WIDTH, LINE_HEIGHT)), ModernHudTheme.TextWhite, 12f, Alpha);
            y += 6;

            PlayerShopUi.DrawTextCentered(sb, $"{vm.OwnRankText}   {vm.OwnDamageText}   {UiLanguage.T("Time", "Thời gian")}: {vm.DurationText}", Translate(new Rectangle(0, y, WIDTH, LINE_HEIGHT)), ModernHudTheme.TextWhite, 12f, Alpha);
            y += LINE_HEIGHT;
            PlayerShopUi.DrawTextCentered(sb, vm.RewardText, Translate(new Rectangle(0, y, WIDTH, LINE_HEIGHT)), ModernHudTheme.TextGold, 12f, Alpha);
            y += LINE_HEIGHT;

            if (vm.TopRows.Count > 0)
            {
                y += 10;
                var table = Translate(new Rectangle(Pad, y, WIDTH - Pad * 2, ROW_HEIGHT + vm.TopRows.Count * ROW_HEIGHT));
                PlayerShopUi.DrawPanel(sb, table, ModernHudTheme.BgDarkest, Alpha);
                int rankX = table.X + 8, nameX = table.X + 34, damageX = table.X + 300;
                sb.Draw(pixel, new Rectangle(table.X + 1, table.Y + 1, table.Width - 2, ROW_HEIGHT - 2), ModernHudTheme.BgMid * Alpha);
                PlayerShopUi.DrawText(sb, "#", new Vector2(rankX, table.Y + 3), ModernHudTheme.TextGold, 11f, Alpha);
                PlayerShopUi.DrawText(sb, UiLanguage.T("Name", "Tên"), new Vector2(nameX, table.Y + 3), ModernHudTheme.TextGold, 11f, Alpha);
                PlayerShopUi.DrawText(sb, UiLanguage.T("Damage", "Sát thương"), new Vector2(damageX, table.Y + 3), ModernHudTheme.TextGold, 11f, Alpha);

                for (int i = 0; i < vm.TopRows.Count; i++)
                {
                    var row = vm.TopRows[i];
                    int rowY = table.Y + ROW_HEIGHT + i * ROW_HEIGHT;
                    if (row.IsSelf)
                        sb.Draw(pixel, new Rectangle(table.X + 1, rowY, table.Width - 2, ROW_HEIGHT), ModernHudTheme.Accent * 0.35f * Alpha);
                    else if (i % 2 == 1)
                        sb.Draw(pixel, new Rectangle(table.X + 1, rowY, table.Width - 2, ROW_HEIGHT), Color.White * 0.025f * Alpha);

                    Color color = row.IsSelf ? new Color(200, 255, 0) : row.IsBot ? ModernHudTheme.TextGray : ModernHudTheme.TextWhite;
                    PlayerShopUi.DrawText(sb, row.Rank.ToString(CultureInfo.InvariantCulture), new Vector2(rankX, rowY + 3), ModernHudTheme.TextGold, 12f, Alpha);
                    PlayerShopUi.DrawText(sb, PlayerShopUi.Ellipsize(row.DisplayName, 12f, damageX - nameX - 8), new Vector2(nameX, rowY + 3), color, 12f, Alpha);
                    PlayerShopUi.DrawText(sb, row.DamageText, new Vector2(damageX, rowY + 3), ModernHudTheme.Success, 12f, Alpha);
                }
            }

            PlayerShopUi.DrawButton(sb, Translate(CloseButtonLocal), UiLanguage.T("CLOSE", "ĐÓNG"), _closeHovered, true, ModernHudTheme.Accent, Alpha, 13f);
        }
    }
}

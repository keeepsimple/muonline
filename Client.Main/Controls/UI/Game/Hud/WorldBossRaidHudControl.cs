#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Common;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Client.Main.Networking.PacketHandling;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game.Hud
{
    /// <summary>One leaderboard row of the world boss HUD.</summary>
    public readonly record struct WorldBossRaidHudRow(
        int Rank,
        string Name,
        string DisplayName,
        uint Damage,
        string DamageText,
        bool IsBot,
        bool IsSelf);

    /// <summary>Testable snapshot of the world boss HUD, built from the <see cref="WorldBossRaidManager"/>.</summary>
    public sealed record WorldBossRaidHudViewModel(
        byte Phase,
        string PhaseLabel,
        string BossName,
        string MapText,
        string CoordinatesText,
        uint CurrentHealth,
        uint MaxHealth,
        float HealthFraction,
        string HealthText,
        ushort RemainingSeconds,
        string TimerText,
        ushort ParticipantCount,
        ushort OwnRank,
        string OwnRankText,
        uint OwnDamage,
        string OwnDamageText,
        IReadOnlyList<WorldBossRaidHudRow> TopRows);

    /// <summary>
    /// Modern world boss HUD: shared boss health bar, countdown timer, map/coordinates, own rank and damage,
    /// and the top 5 realtime damage leaderboard with a [BOT] tag for bots and the own player highlighted.
    /// It polls <see cref="WorldBossRaidManager"/> and is hidden when no countdown/active state is present.
    /// </summary>
    public sealed class WorldBossRaidHudControl : UIControl
    {
        private const int WIDTH = 340;
        private const int HEIGHT = 226;
        private const int ROW_HEIGHT = 15;
        private const int MAX_TOP_ROWS = 5;

        private readonly WorldBossRaidManager _manager;

        public WorldBossRaidHudControl(WorldBossRaidManager manager)
        {
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
            // Top-right column, so the HUD stays clear of the centered duel/guild-war HUDs and the top-left party panel.
            Align = ControlAlign.Top | ControlAlign.Right;
            Margin = new Margin { Top = 10, Right = 10 };
            AutoViewSize = false;
            ViewSize = ControlSize = new Point(WIDTH, HEIGHT);
            Interactive = false;
            BackgroundColor = Color.Transparent;
            BorderColor = Color.Transparent;
            Visible = false;
        }

        public WorldBossRaidHudViewModel? ViewModel => BuildViewModel(_manager);

        /// <summary>Builds the HUD view model, or null when the HUD should be hidden.</summary>
        public static WorldBossRaidHudViewModel? BuildViewModel(WorldBossRaidManager? manager)
        {
            var state = manager?.State;
            if (state is not { } raid || !raid.IsHudVisible)
                return null;

            float fraction = raid.HealthFraction;
            int percent = (int)Math.Round(fraction * 100f);
            var rows = new List<WorldBossRaidHudRow>(Math.Min(raid.TopEntries.Count, MAX_TOP_ROWS));
            int count = Math.Min(raid.TopEntries.Count, MAX_TOP_ROWS);
            for (int i = 0; i < count; i++)
            {
                var entry = raid.TopEntries[i];
                string display = entry.IsBot ? $"[BOT] {entry.Name}" : entry.Name;
                rows.Add(new WorldBossRaidHudRow(
                    i + 1,
                    entry.Name,
                    display,
                    entry.Damage,
                    entry.Damage.ToString("N0", CultureInfo.InvariantCulture),
                    entry.IsBot,
                    entry.IsSelf));
            }

            string phaseLabel = raid.Phase == WorldBossRaidPackets.PhaseCountdown ? UiLanguage.T("PREPARING", "CHUẨN BỊ") : "WORLD BOSS RAID";
            string timer = $"{raid.RemainingSeconds / 60}:{raid.RemainingSeconds % 60:00}";
            return new WorldBossRaidHudViewModel(
                raid.Phase,
                phaseLabel,
                raid.BossName,
                $"{UiLanguage.T("Map", "Bản đồ")} {raid.MapNumber}",
                $"({raid.PosX}, {raid.PosY})",
                raid.CurrentHealth,
                raid.MaxHealth,
                fraction,
                $"{raid.CurrentHealth.ToString("N0", CultureInfo.InvariantCulture)} / {raid.MaxHealth.ToString("N0", CultureInfo.InvariantCulture)} ({percent}%)",
                raid.RemainingSeconds,
                timer,
                raid.ParticipantCount,
                raid.OwnRank,
                raid.OwnRank > 0 ? $"{UiLanguage.T("Rank", "Hạng")} #{raid.OwnRank}" : UiLanguage.T("Rank -", "Hạng -"),
                raid.OwnDamage,
                $"{UiLanguage.T("Damage", "Sát thương")} {raid.OwnDamage.ToString("N0", CultureInfo.InvariantCulture)}",
                rows);
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            Visible = BuildViewModel(_manager) is not null;
        }

        public override void Draw(GameTime gameTime)
        {
            if (!Visible || Status != GameControlStatus.Ready)
                return;

            var vm = BuildViewModel(_manager);
            var sb = GraphicsManager.Instance?.Sprite;
            var pixel = GraphicsManager.Instance?.Pixel;
            if (vm is null || sb == null || pixel == null)
                return;

            var scope = PlayerShopUi.BeginUiBatch();
            try
            {
                var rect = new Rectangle(DisplayRectangle.X, DisplayRectangle.Y, WIDTH, HEIGHT);
                sb.Draw(pixel, rect, ModernHudTheme.BorderOuter * Alpha);
                var inner = new Rectangle(rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4);
                UiDrawHelper.DrawVerticalGradient(sb, inner, ModernHudTheme.BgDark * Alpha, ModernHudTheme.BgDarkest * Alpha);
                UiDrawHelper.DrawCornerAccents(sb, rect, ModernHudTheme.Accent * 0.35f * Alpha, size: 10, thickness: 2);

                int x = rect.X + 12;
                int y = rect.Y + 8;
                int width = WIDTH - 24;

                var header = new Rectangle(x, y, width, 24);
                UiDrawHelper.DrawPanel(sb, header, ModernHudTheme.BgMid, ModernHudTheme.BorderInner * 0.8f, ModernHudTheme.BorderOuter,
                    ModernHudTheme.BorderHighlight * 0.25f, true, ModernHudTheme.AccentGlow * 0.55f);
                PlayerShopUi.DrawTextCentered(sb, vm.PhaseLabel, header, ModernHudTheme.TextGold, 12f, Alpha);
                y = header.Bottom + 4;

                string bossLine = PlayerShopUi.Ellipsize(vm.BossName, 13f, width - 72);
                PlayerShopUi.DrawText(sb, bossLine, new Vector2(x, y), ModernHudTheme.TextWhite, 13f, Alpha);
                string timerText = $"{UiLanguage.T("TIME", "CÒN")} {vm.TimerText}";
                PlayerShopUi.DrawText(sb, timerText, new Vector2(x + width - PlayerShopUi.Measure(timerText, 12f).X, y + 1),
                    vm.RemainingSeconds <= 10 ? ModernHudTheme.Danger : ModernHudTheme.Warning, 12f, Alpha);
                y += 17;

                var bar = new Rectangle(x, y, width, 10);
                sb.Draw(pixel, bar, ModernHudTheme.BgDarkest * Alpha);
                UiDrawHelper.DrawBorder(sb, bar, ModernHudTheme.BorderInner * 0.9f * Alpha);
                int fillWidth = (int)Math.Round((bar.Width - 2) * vm.HealthFraction);
                if (fillWidth > 0)
                {
                    Color fill = vm.Phase == WorldBossRaidPackets.PhaseCountdown
                        ? ModernHudTheme.Warning
                        : vm.HealthFraction <= 0.25f ? ModernHudTheme.Danger : ModernHudTheme.Success;
                    sb.Draw(pixel, new Rectangle(bar.X + 1, bar.Y + 1, fillWidth, bar.Height - 2), fill * Alpha);
                }
                y += 12;

                PlayerShopUi.DrawText(sb, $"HP {vm.HealthText}   {vm.MapText} {vm.CoordinatesText}",
                    new Vector2(x, y), ModernHudTheme.TextGray, 10.5f, Alpha);
                y += 14;
                PlayerShopUi.DrawText(sb, $"{vm.OwnRankText}   {vm.OwnDamageText}   {UiLanguage.T("Players", "Người chơi")} {vm.ParticipantCount}",
                    new Vector2(x, y), ModernHudTheme.TextWhite, 11f, Alpha);
                y += 16;

                PlayerShopUi.DrawText(sb, UiLanguage.T("TOP DAMAGE", "TOP SÁT THƯƠNG"), new Vector2(x, y), ModernHudTheme.TextGold, 10.5f, Alpha);
                y += 13;

                for (int i = 0; i < vm.TopRows.Count; i++)
                {
                    var row = vm.TopRows[i];
                    var rowRect = new Rectangle(x, y - 1, width, ROW_HEIGHT);
                    if (row.IsSelf)
                        sb.Draw(pixel, rowRect, ModernHudTheme.Accent * 0.35f * Alpha);
                    else if (i % 2 == 1)
                        sb.Draw(pixel, rowRect, Color.White * 0.03f * Alpha);

                    Color color = row.IsSelf ? new Color(200, 255, 0) : row.IsBot ? ModernHudTheme.TextGray : ModernHudTheme.TextWhite;
                    PlayerShopUi.DrawText(sb, $"{row.Rank}.", new Vector2(x + 2, y), ModernHudTheme.TextGold, 10.5f, Alpha);
                    PlayerShopUi.DrawText(sb, PlayerShopUi.Ellipsize(row.DisplayName, 10.5f, width - 100),
                        new Vector2(x + 18, y), color, 10.5f, Alpha);
                    PlayerShopUi.DrawText(sb, row.DamageText,
                        new Vector2(x + width - PlayerShopUi.Measure(row.DamageText, 10.5f).X - 2, y), ModernHudTheme.Success, 10.5f, Alpha);
                    y += ROW_HEIGHT;
                }
            }
            finally
            {
                scope?.Dispose();
            }
        }
    }
}

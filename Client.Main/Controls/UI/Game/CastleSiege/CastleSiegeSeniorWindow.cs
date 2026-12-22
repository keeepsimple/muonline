#nullable enable
using System;
using Client.Main.Controls.UI.Common;
using Client.Main.Controls.UI.Game.Friends;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using static Client.Main.Core.Client.CastleSiegeManager;

namespace Client.Main.Controls.UI.Game.CastleSiege
{
    /// <summary>
    /// Castle management window of the Senior NPC (NpcWindow 12, castle owner's guild master): Chaos Machine and
    /// store tax rates, treasury withdrawal, the gate / Guardian Statue list with repair, buy and upgrade, and the
    /// Land of Trials public access and entrance fee.
    /// </summary>
    public sealed class CastleSiegeSeniorWindow : MessengerWindowBase
    {
        private enum Tab { Taxes, Gates, Statues, Trials }

        private const int Width = 380;
        private const int TabY = HeaderHeight + 8;
        private const int TabHeight = 24;
        private const int BodyY = TabY + TabHeight + 8;
        private const int RowHeight = 20;
        private const int VisibleRows = 9;
        private const int BodyHeight = 22 + RowHeight * VisibleRows;
        private const int ButtonY = BodyY + BodyHeight + 12;
        private const int Height = ButtonY + 32 + Pad;
        private const int BodyWidth = Width - Pad * 2;

        // OpenMU CastleSiegeTaxProvider.MaximumPercentageTax.
        private const int MaxTaxRate = 3;

        private const int TabCount = 4;
        private static string TabName(int index) => index switch
        {
            0 => UiLanguage.T("TAXES", "THUẾ"),
            1 => UiLanguage.T("GATES", "CỔNG"),
            2 => UiLanguage.T("STATUES", "TƯỢNG"),
            _ => UiLanguage.T("TRIALS", "THỬ THÁCH"),
        };

        // GuildPosition.AssistantMaster (G_SUB_MASTER); not in the OpenMU 0.9.8 packet enum.
        private const GuildMemberRole AssistantMaster = (GuildMemberRole)64;

        private static readonly UpgradeType[] UpgradeButtons = { UpgradeType.Defense, UpgradeType.Regeneration, UpgradeType.Life };

        private static CastleSiegeSeniorWindow? _instance;
        public static CastleSiegeSeniorWindow Instance => _instance ??= new CastleSiegeSeniorWindow();
        public override bool NonDisposable => true;

        /// <summary>Zen to withdraw (taxes tab) or the entrance fee (Land of Trials tab).</summary>
        private readonly TextFieldControl _amountField;
        private Tab _tab = Tab.Taxes;
        private int _selected = -1;
        private int _hoveredTab = -1;
        private int _hoveredRow = -1;
        private int _hoveredTaxButton = -1;
        private int _hoveredAction = -1;

        private CastleSiegeSeniorWindow() : base(Width, Height)
        {
            Align = ControlAlign.HorizontalCenter | ControlAlign.VerticalCenter;
            _amountField = AddField(Pad + 10, BodyY + 110, 180, 10);
        }

        private static CastleSiegeManager? Siege => MuGame.Network?.GetCastleSiegeManager();

        protected override string Title => UiLanguage.T("CASTLE MANAGEMENT", "QUẢN LÝ THÀNH");
        protected override string? Subtitle => Siege is { OwnerGuild.Length: > 0 } s ? s.OwnerGuild : null;

        public override void Show()
        {
            _tab = Tab.Taxes;
            _selected = -1;
            _amountField.Value = string.Empty;
            base.Show();
            RequestData();
        }

        public override void Hide()
        {
            base.Hide();
            var service = MuGame.Network?.GetCharacterService();
            if (service?.IsNpcDialogOpen == true) _ = service.SendCloseNpcRequestAsync();
        }

        private void RequestData()
        {
            var service = MuGame.Network?.GetCastleSiegeService();
            if (service == null) return;
            if (_tab == Tab.Taxes)
            {
                _ = service.SendStatusRequestAsync();
                _ = service.SendOwnerLogoRequestAsync();
                _ = service.SendTaxInfoRequestAsync();
            }
            else if (IsDefenseTab)
            {
                _ = service.SendDefenseListRequestAsync(_tab == Tab.Statues);
            }
        }

        private static Rectangle TabLocal(int index)
        {
            int width = (BodyWidth - 12) / 4;
            return new Rectangle(Pad + index * (width + 4), TabY, width, TabHeight);
        }

        private static Rectangle RowLocal(int index) => new(Pad + 1, BodyY + 22 + index * RowHeight, BodyWidth - 2, RowHeight);

        /// <summary>Tax +/- buttons: 0/1 Chaos Machine, 2/3 store.</summary>
        private static Rectangle TaxButtonLocal(int index)
            => new(Pad + BodyWidth - 80 + (index % 2) * 36, BodyY + 12 + (index / 2) * 32, 30, 24);

        /// <summary>Land of Trials OPEN / CLOSE buttons.</summary>
        private static Rectangle TrialsButtonLocal(int index) => new(Pad + BodyWidth - 146 + index * 72, BodyY + 10, 66, 24);

        private static readonly Rectangle ActionLocal = new(Pad, ButtonY, BodyWidth, 32);

        /// <summary>Defense tabs: 0 buy/repair, 1-3 the upgrade types.</summary>
        private static Rectangle DefenseActionLocal(int index)
        {
            int width = (BodyWidth - 12) / 4;
            return new Rectangle(Pad + index * (width + 4), ButtonY, width, 32);
        }

        private bool IsDefenseTab => _tab is Tab.Gates or Tab.Statues;

        private CastleSiegeManager.DefenseNpc? SelectedNpc
            => Siege is { } siege && _selected >= 0 && _selected < siege.DefenseNpcs.Count ? siege.DefenseNpcs[_selected] : null;

        /// <summary>The player's guild/role for the server's owner checks; the guild name falls back to the owner master's name.</summary>
        private static bool CanManage(bool masterOnly)
        {
            var network = MuGame.Network;
            if (network == null || Siege is not { } siege) return false;
            var guilds = network.GetGuildManager();
            string? ownGuild = guilds.OwnGuild?.Name
                ?? (guilds.HasGuild && network.GetCharacterState().Name == siege.OwnerGuildMaster ? siege.OwnerGuild : null);
            return IsOwnerOfficer(ownGuild, guilds.OwnRole, siege.OwnerGuild, masterOnly);
        }

        // ─────────────────────────────── Update ───────────────────────────────

        public override void Update(GameTime gameTime)
        {
            if (Visible && MuGame.Network?.GetCharacterService()?.IsNpcDialogOpen == false)
            {
                Hide();
                return;
            }

            _amountField.Visible = _tab is Tab.Taxes or Tab.Trials;
            base.Update(gameTime);
        }

        protected override void UpdateContent(GameTime gameTime, bool mouseInside, int wheel)
        {
            _hoveredTab = -1;
            for (int i = 0; i < TabCount; i++)
                if (Translate(TabLocal(i)).Contains(MousePosition)) _hoveredTab = i;

            _hoveredTaxButton = -1;
            _hoveredRow = -1;
            _hoveredAction = -1;
            if (_tab == Tab.Taxes)
            {
                for (int i = 0; i < 4; i++)
                    if (Translate(TaxButtonLocal(i)).Contains(MousePosition)) _hoveredTaxButton = i;
            }
            else if (_tab == Tab.Trials)
            {
                for (int i = 0; i < 2; i++)
                    if (Translate(TrialsButtonLocal(i)).Contains(MousePosition)) _hoveredTaxButton = i;
            }
            else
            {
                int count = Siege?.DefenseNpcs.Count ?? 0;
                for (int i = 0; i < VisibleRows && i < count; i++)
                    if (Translate(RowLocal(i)).Contains(MousePosition)) _hoveredRow = i;
                for (int i = 0; i < 4; i++)
                    if (Translate(DefenseActionLocal(i)).Contains(MousePosition)) _hoveredAction = i;
            }

            if (!IsDefenseTab && Translate(ActionLocal).Contains(MousePosition)) _hoveredAction = 0;
        }

        protected override bool HandleClick()
        {
            var siege = Siege;
            var service = MuGame.Network?.GetCastleSiegeService();
            if (siege == null || service == null) return false;

            if (_hoveredTab >= 0)
            {
                if ((Tab)_hoveredTab != _tab)
                {
                    _tab = (Tab)_hoveredTab;
                    _selected = -1;
                    _amountField.Value = string.Empty;
                    siege.SetDefenseNpcs(Array.Empty<CastleSiegeManager.DefenseNpc>());
                    RequestData();
                }
                return true;
            }

            if (_hoveredTaxButton >= 0 && _tab == Tab.Trials)
            {
                if (CanManage(masterOnly: true)) _ = service.SendHuntZoneEntranceSettingAsync(_hoveredTaxButton == 0);
                return true;
            }

            if (_hoveredTaxButton >= 0)
            {
                bool chaos = _hoveredTaxButton < 2;
                int current = chaos ? siege.ChaosTaxRate : siege.StoreTaxRate;
                int next = Math.Clamp(current + (_hoveredTaxButton % 2 == 0 ? -1 : 1), 0, MaxTaxRate);
                if (next != current) _ = service.SendTaxChangeAsync(chaos ? (byte)1 : (byte)2, (uint)next);
                return true;
            }

            if (_hoveredRow >= 0)
            {
                _selected = _hoveredRow;
                return true;
            }

            if (_hoveredAction < 0) return false;
            if (_tab == Tab.Trials)
            {
                if (!CanManage(masterOnly: true)) return true;
                if (PlayerShopUi.TryParseZen(_amountField.Value, out uint fee) && fee <= MaxHuntZoneFee)
                {
                    _ = service.SendTaxChangeAsync(3, fee);
                    _amountField.Value = string.Empty;
                }
                else RequestDialog.ShowInfo(UiLanguage.T($"Enter an entrance fee of 0 to {MaxHuntZoneFee:N0} Zen.", $"Nhập phí vào cổng từ 0 đến {MaxHuntZoneFee:N0} Zen."));
            }
            else if (_tab == Tab.Taxes)
            {
                if (PlayerShopUi.TryParseZen(_amountField.Value, out uint amount) && amount > 0)
                {
                    _ = service.SendTributeWithdrawAsync(amount);
                    _amountField.Value = string.Empty;
                }
                else RequestDialog.ShowInfo(UiLanguage.T("Enter the amount of Zen to withdraw.", "Nhập số Zen cần rút."));
            }
            else if (SelectedNpc is { } npc)
            {
                if (_hoveredAction == 0 && npc.IsAlive)
                {
                    RequestDialog.Show(UiLanguage.T($"Repair {NpcName(npc)} #{npc.Index}?", $"Sửa {NpcName(npc)} #{npc.Index}?"),
                        onAccept: () => _ = service.SendDefenseRepairAsync(npc.Number, npc.Index));
                }
                else if (_hoveredAction == 0)
                {
                    if (CanManage(masterOnly: false))
                        RequestDialog.Show(BuyPrompt(npc), onAccept: () => _ = service.SendDefenseBuyAsync(npc.Number, npc.Index));
                }
                else
                {
                    var type = UpgradeButtons[_hoveredAction - 1];
                    if (CanManage(masterOnly: false) && GetNextUpgrade(npc, type) is { } upgrade && UpgradePrompt(npc, type) is { } prompt)
                        RequestDialog.Show(prompt,
                            onAccept: () => _ = service.SendDefenseUpgradeAsync(npc.Number, npc.Index, (uint)type, upgrade.Level));
                }
            }
            return true;
        }

        // ─────────────────────────────── Draw ───────────────────────────────

        protected override void DrawContent(SpriteBatch sb, GameTime gameTime)
        {
            var siege = Siege;
            if (siege == null) return;

            CastleSiegeWindow.DrawOwnerMark(sb, Translate(CastleSiegeWindow.OwnerMarkLocal), Alpha);
            for (int i = 0; i < TabCount; i++)
            {
                bool active = (int)_tab == i;
                PlayerShopUi.DrawButton(sb, Translate(TabLocal(i)), TabName(i), _hoveredTab == i || active, true,
                    active ? ModernHudTheme.AccentBright : ModernHudTheme.Accent, Alpha, 12f);
            }

            var body = Translate(new Rectangle(Pad, BodyY, BodyWidth, BodyHeight));
            PlayerShopUi.DrawPanel(sb, body, ModernHudTheme.BgDarkest, Alpha);
            if (_tab == Tab.Taxes)
            {
                DrawTaxes(sb, body, siege);
                PlayerShopUi.DrawButton(sb, Translate(ActionLocal), UiLanguage.T("WITHDRAW", "RÚT ZEN"), _hoveredAction == 0, true, ModernHudTheme.Accent, Alpha, 13f);
            }
            else if (_tab == Tab.Trials)
            {
                bool canManage = CanManage(masterOnly: true);
                DrawTrials(sb, body, siege, canManage);
                PlayerShopUi.DrawButton(sb, Translate(ActionLocal), UiLanguage.T("SET ENTRANCE FEE", "ĐẶT PHÍ VÀO CỔNG"), _hoveredAction == 0 && canManage, canManage, ModernHudTheme.Accent, Alpha, 13f);
            }
            else
            {
                DrawDefenses(sb, body, siege);
                var npc = SelectedNpc;
                bool canManage = npc != null && CanManage(masterOnly: false);
                bool primaryEnabled = npc is { IsAlive: true } || (npc != null && canManage);
                PlayerShopUi.DrawButton(sb, Translate(DefenseActionLocal(0)), npc is { } n ? PrimaryActionLabel(n) : UiLanguage.T("REPAIR", "SỬA"),
                    _hoveredAction == 0 && primaryEnabled, primaryEnabled, ModernHudTheme.Accent, Alpha, 13f);
                for (int i = 0; i < UpgradeButtons.Length; i++)
                {
                    var type = UpgradeButtons[i];
                    bool enabled = canManage && GetNextUpgrade(npc!.Value, type) != null;
                    string label = npc is { } selected ? UpgradeLabel(selected, type) : UpgradeLabel(type);
                    PlayerShopUi.DrawButton(sb, Translate(DefenseActionLocal(i + 1)), label, _hoveredAction == i + 1 && enabled, enabled,
                        ModernHudTheme.Accent, Alpha, 12f);
                }
            }
        }

        private void DrawTrials(SpriteBatch sb, Rectangle body, CastleSiegeManager siege, bool canManage)
        {
            PlayerShopUi.DrawText(sb, UiLanguage.T("Public entry", "Mở công khai"), new Vector2(body.X + 10, body.Y + 15), ModernHudTheme.TextGray, 12f, Alpha);
            PlayerShopUi.DrawText(sb, HuntZoneAccessText(siege), new Vector2(body.X + 110, body.Y + 15), ModernHudTheme.TextWhite, 12f, Alpha);
            for (int i = 0; i < 2; i++)
                PlayerShopUi.DrawButton(sb, Translate(TrialsButtonLocal(i)), i == 0 ? UiLanguage.T("OPEN", "MỞ") : UiLanguage.T("CLOSE", "ĐÓNG"), _hoveredTaxButton == i && canManage, canManage,
                    ModernHudTheme.Accent, Alpha, 12f);
            PlayerShopUi.DrawText(sb, UiLanguage.T("Entrance fee", "Phí vào cổng"), new Vector2(body.X + 10, body.Y + 47), ModernHudTheme.TextGray, 12f, Alpha);
            PlayerShopUi.DrawText(sb, HuntZoneFeeText(siege), new Vector2(body.X + 110, body.Y + 47), ModernHudTheme.TextGold, 12f, Alpha);
            PlayerShopUi.DrawText(sb, UiLanguage.Vietnamese ? $"Phí 0 - {MaxHuntZoneFee:N0} Zen; liên minh chủ thành vào miễn phí." : $"Fee 0 - {MaxHuntZoneFee:N0} Zen; the owner's alliance enters free.", new Vector2(body.X + 10, body.Y + 80),
                ModernHudTheme.TextGray, 11f, Alpha);
            PlayerShopUi.DrawText(sb, UiLanguage.T("Only the castle owner's guild master can change these.", "Chỉ Bang chủ của bang hội chủ thành mới đổi được."), new Vector2(body.X + 10, body.Bottom - 44), ModernHudTheme.TextGray, 11f, Alpha);
            PlayerShopUi.DrawText(sb, UiLanguage.T("\"-\": unknown until changed here or asked at the guard.", "\"-\": chưa rõ, đổi tại đây hoặc hỏi lính gác để biết."), new Vector2(body.X + 10, body.Bottom - 28), ModernHudTheme.TextGray, 11f, Alpha);
        }

        private void DrawTaxes(SpriteBatch sb, Rectangle body, CastleSiegeManager siege)
        {
            DrawTaxRow(sb, body, 0, UiLanguage.T("Chaos Machine tax", "Thuế Máy Hỗn Nguyên"), siege.HasTaxInfo ? $"{siege.ChaosTaxRate} %" : "-");
            DrawTaxRow(sb, body, 1, UiLanguage.T("Store tax", "Thuế cửa hàng"), siege.HasTaxInfo ? $"{siege.StoreTaxRate} %" : "-");
            PlayerShopUi.DrawText(sb, UiLanguage.T("Treasury", "Ngân khố"), new Vector2(body.X + 10, body.Y + 80), ModernHudTheme.TextGray, 12f, Alpha);
            string treasury = siege.HasTaxInfo ? $"{siege.Treasury:N0} Zen" : "-";
            var size = PlayerShopUi.Measure(treasury, 12f);
            PlayerShopUi.DrawText(sb, treasury, new Vector2(body.Right - 10 - size.X, body.Y + 80), ModernHudTheme.TextGold, 12f, Alpha);
            PlayerShopUi.DrawText(sb, UiLanguage.T("Only the castle owner's guild master can change taxes", "Chỉ Bang chủ của bang hội chủ thành mới đổi thuế"), new Vector2(body.X + 10, body.Bottom - 44), ModernHudTheme.TextGray, 11f, Alpha);
            PlayerShopUi.DrawText(sb, UiLanguage.T("or withdraw Zen; taxes cannot change during the battle.", "hoặc rút Zen; không đổi thuế được trong trận chiến."), new Vector2(body.X + 10, body.Bottom - 28), ModernHudTheme.TextGray, 11f, Alpha);
        }

        private void DrawTaxRow(SpriteBatch sb, Rectangle body, int row, string label, string value)
        {
            float y = body.Y + 15 + row * 32;
            PlayerShopUi.DrawText(sb, label, new Vector2(body.X + 10, y), ModernHudTheme.TextGray, 12f, Alpha);
            PlayerShopUi.DrawText(sb, value, new Vector2(body.Right - 130, y), ModernHudTheme.TextWhite, 12f, Alpha);
            for (int i = 0; i < 2; i++)
            {
                int index = row * 2 + i;
                PlayerShopUi.DrawButton(sb, Translate(TaxButtonLocal(index)), i == 0 ? "-" : "+", _hoveredTaxButton == index, true, ModernHudTheme.Accent, Alpha, 13f);
            }
        }

        protected override void DrawOverlay(SpriteBatch sb, GameTime gameTime)
        {
            if (_tab == Tab.Taxes) DrawPlaceholder(sb, _amountField, UiLanguage.T("Zen to withdraw", "Zen cần rút"));
            else if (_tab == Tab.Trials) DrawPlaceholder(sb, _amountField, UiLanguage.T("Entrance fee (Zen)", "Phí vào cổng (Zen)"));
        }

        private void DrawDefenses(SpriteBatch sb, Rectangle body, CastleSiegeManager siege)
        {
            var pixel = GraphicsManager.Instance.Pixel;
            var header = new Rectangle(body.X + 1, body.Y + 1, body.Width - 2, 20);
            sb.Draw(pixel, header, ModernHudTheme.BgMid * Alpha);
            int nameX = body.X + 8, posX = body.X + 110, hpX = body.X + 175, levelX = body.Right - 70;
            PlayerShopUi.DrawText(sb, UiLanguage.T("Structure", "Công trình"), new Vector2(nameX, header.Y + 3), ModernHudTheme.TextGold, 11f, Alpha);
            PlayerShopUi.DrawText(sb, UiLanguage.T("Pos", "Vị trí"), new Vector2(posX, header.Y + 3), ModernHudTheme.TextGold, 11f, Alpha);
            PlayerShopUi.DrawText(sb, "HP", new Vector2(hpX, header.Y + 3), ModernHudTheme.TextGold, 11f, Alpha);
            PlayerShopUi.DrawText(sb, UiLanguage.T("Def/Reg", "Thủ/Hồi"), new Vector2(levelX, header.Y + 3), ModernHudTheme.TextGold, 11f, Alpha);

            var npcs = siege.DefenseNpcs;
            if (npcs.Count == 0)
            {
                PlayerShopUi.DrawTextCentered(sb, UiLanguage.T("No data (castle owner's guild master only).", "Không có dữ liệu (chỉ Bang chủ của bang hội chủ thành)."), new Rectangle(body.X, body.Y + body.Height / 2 - 8, body.Width, 16),
                    ModernHudTheme.TextGray, 12f, Alpha);
                return;
            }

            for (int i = 0; i < VisibleRows && i < npcs.Count; i++)
            {
                var npc = npcs[i];
                var row = Translate(RowLocal(i));
                if (i == _selected) sb.Draw(pixel, row, ModernHudTheme.Accent * 0.35f * Alpha);
                else if (i == _hoveredRow) sb.Draw(pixel, row, Color.White * 0.06f * Alpha);
                Color color = npc.IsAlive ? ModernHudTheme.TextWhite : ModernHudTheme.Danger;
                PlayerShopUi.DrawText(sb, $"{NpcName(npc)} #{npc.Index}", new Vector2(nameX, row.Y + 3), color, 12f, Alpha);
                PlayerShopUi.DrawText(sb, $"{npc.X},{npc.Y}", new Vector2(posX, row.Y + 3), ModernHudTheme.TextGray, 12f, Alpha);
                string hp = npc.IsAlive ? $"{npc.CurrentHp:N0}/{npc.MaxHp:N0}" : UiLanguage.T("Destroyed", "Bị phá");
                PlayerShopUi.DrawText(sb, PlayerShopUi.Ellipsize(hp, 12f, levelX - hpX - 4), new Vector2(hpX, row.Y + 3), color, 12f, Alpha);
                PlayerShopUi.DrawText(sb, $"{npc.DefenseLevel}/{npc.RegenerationLevel}", new Vector2(levelX, row.Y + 3), ModernHudTheme.TextGray, 12f, Alpha);
            }
        }

        private static string NpcName(CastleSiegeManager.DefenseNpc npc) => npc.Number == GateNumber ? UiLanguage.T("Gate", "Cổng Thành") : UiLanguage.T("Statue", "Tượng Hộ Vệ");

        // ─────────────────────────────── View model (testable) ───────────────────────────────

        /// <summary>
        /// OpenMU's owner checks: buy/upgrade take the guild master or assistant (CastleSiegeNpcAuthorization), taxes and the
        /// Land of Trials only the guild master (CastleSiegeTaxProvider.GetPersistentGuildMasterIdAsync) of the owner guild.
        /// </summary>
        public static bool IsOwnerOfficer(string? ownGuild, GuildMemberRole role, string ownerGuild, bool masterOnly)
            => ownerGuild.Length > 0 && ownGuild == ownerGuild
               && (role == GuildMemberRole.GuildMaster || (!masterOnly && role == AssistantMaster));

        public static string PrimaryActionLabel(CastleSiegeManager.DefenseNpc npc) => npc.IsAlive ? UiLanguage.T("REPAIR", "SỬA") : UiLanguage.T("BUY", "XÂY");

        private static string ShortName(UpgradeType type) => type switch
        {
            UpgradeType.Defense => UiLanguage.T("DEF", "THỦ"),
            UpgradeType.Regeneration => UiLanguage.T("REGEN", "HỒI"),
            _ => UiLanguage.T("MAX HP", "HP"),
        };

        /// <summary>Button caption without a selection.</summary>
        public static string UpgradeLabel(UpgradeType type) => ShortName(type);

        /// <summary>"DEF Lv2" for the next level, "DEF MAX" when maxed, "REGEN -" when the structure cannot take it.</summary>
        public static string UpgradeLabel(CastleSiegeManager.DefenseNpc npc, UpgradeType type)
        {
            if (GetNextUpgrade(npc, type) is { } next) return UiLanguage.Vietnamese ? $"{ShortName(type)} Cấp {next.Level}" : $"{ShortName(type)} Lv{next.Level}";
            return $"{ShortName(type)} {(npc.IsAlive && GetUpgrades(npc.Number, type) != null ? UiLanguage.T("MAX", "TỐI ĐA") : "-")}";
        }

        public static string BuyPrompt(CastleSiegeManager.DefenseNpc npc)
            => UiLanguage.Vietnamese ? $"Xây {NpcName(npc)} #{npc.Index} với giá {GetBuyPrice(npc.Number):N0} Zen?" : $"Build {NpcName(npc)} #{npc.Index} for {GetBuyPrice(npc.Number):N0} Zen?";

        public static string? UpgradePrompt(CastleSiegeManager.DefenseNpc npc, UpgradeType type)
        {
            if (GetNextUpgrade(npc, type) is not { } next) return null;
            string effect = type switch
            {
                UpgradeType.Defense => UiLanguage.Vietnamese ? $"phòng thủ {next.Value}" : $"defense {next.Value}",
                UpgradeType.Regeneration => UiLanguage.Vietnamese ? $"hồi phục {next.Value}" : $"regeneration {next.Value}",
                _ => UiLanguage.Vietnamese ? $"HP tối đa {next.Value:N0}" : $"max HP {next.Value:N0}",
            };
            if (UiLanguage.Vietnamese)
                return $"Nâng cấp {NpcName(npc)} #{npc.Index} lên cấp {next.Level} ({effect}) với {next.Zen:N0} Zen và {next.Jewels} Ngọc Hộ Vệ?";
            return $"Upgrade {NpcName(npc)} #{npc.Index} to level {next.Level} ({effect}) for {next.Zen:N0} Zen and {next.Jewels} Jewel(s) of Guardian?";
        }

        public static string HuntZoneAccessText(CastleSiegeManager siege)
            => !siege.HuntZonePublicKnown ? "-" : siege.IsHuntZonePublic ? UiLanguage.T("Open", "Mở") : UiLanguage.T("Closed", "Đóng");

        public static string HuntZoneFeeText(CastleSiegeManager siege) => siege.HuntZoneFeeKnown ? $"{siege.HuntZoneFee:N0} Zen" : "-";
    }
}

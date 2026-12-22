using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Client.Main;
using Client.Main.Controls.UI;
using Client.Main.Controls.UI.Game.Quest;
using Client.Main.Controllers;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Client.Main.Networking.Services;
using Client.Main.Scenes;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Network.Packets;
using MUnique.OpenMU.Network.Packets.ServerToClient;

namespace Client.Main.Networking.PacketHandling.Handlers
{
    /// <summary>
    /// Handles legacy quest packets (A1/A2/A3/A4) which include classic class-change quests (Sebina/Marlon/Devin).
    /// </summary>
    public class LegacyQuestHandler : IGamePacketHandler
    {
        private readonly ILogger<LegacyQuestHandler> _logger;
        private readonly CharacterState _characterState;
        private readonly CharacterService _characterService;

        public LegacyQuestHandler(
            ILoggerFactory loggerFactory,
            CharacterState characterState,
            CharacterService characterService)
        {
            _logger = loggerFactory.CreateLogger<LegacyQuestHandler>();
            _characterState = characterState;
            _characterService = characterService;
        }

        [PacketHandler(0xA1, PacketRouter.NoSubCode)] // LegacyQuestStateDialog
        public Task HandleLegacyQuestStateDialogAsync(Memory<byte> packet)
        {
            try
            {
                var dialog = new LegacyQuestStateDialog(packet);
                byte questIndex = dialog.QuestIndex;

                int group = questIndex / 4;
                if (group is >= 0 and < 2)
                {
                    _characterState.UpdateLegacyQuestStateGroup(questIndex, dialog.State);
                }

                var state = _characterState.GetLegacyQuestState(questIndex);
                bool canProceed = state != LegacyQuestState.Complete && state != LegacyQuestState.Undefined;
                bool meetsRequirements = CheckAllRequirements(questIndex, _characterState, out var blockReason);

                var questData = BuildQuestData(questIndex, state, _characterState, blockReason);

                MuGame.ScheduleOnMainThread(() =>
                {
                    bool shouldSendCloseNpc = true;
                    var questDialog = QuestDialogControl.Instance;

                    // Always show two buttons for legacy quests (Continue/Close)
                    // Only show single OK for completed quests
                    bool isCompleted = state == LegacyQuestState.Complete;

                    _logger.LogInformation("Quest dialog: questIndex={QuestIndex}, state={State}, isCompleted={IsCompleted}",
                        questIndex, state, isCompleted);

                    questDialog.ShowQuest(
                        questData,
                        canProceed: !isCompleted, // Two buttons unless completed
                        onAccept: () =>
                        {
                            _logger.LogInformation("onAccept callback invoked! isCompleted={IsCompleted}", isCompleted);

                            try
                            {
                                if (!isCompleted)
                                {
                                    // SourceMain behavior: don't send proceed when requirements are missing.
                                    // This prevents the NPC dialog from getting stuck "open" on the server.
                                    if (!CheckAllRequirements(questIndex, _characterState, out var requirementError))
                                    {
                                        shouldSendCloseNpc = true;
                                        if (!string.IsNullOrWhiteSpace(requirementError))
                                        {
                                            MuGame.ScheduleOnMainThread(() => RequestDialog.ShowInfo(requirementError));
                                        }
                                        return;
                                    }

                                    // Requirements met -> proceed (keep NPC dialog open until server responds).
                                    shouldSendCloseNpc = false;
                                    _logger.LogInformation("Sending LegacyQuestProceedRequest for questIndex={QuestIndex}", questIndex);
                                    Task.Run(async () =>
                                    {
                                        try
                                        {
                                            await _characterService.SendLegacyQuestProceedRequestAsync(questIndex);
                                            _logger.LogInformation("LegacyQuestProceedRequest sent successfully");
                                        }
                                        catch (Exception ex)
                                        {
                                            _logger.LogError(ex, "Error in SendLegacyQuestProceedRequestAsync");
                                        }
                                    });
                                }
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Error in onAccept callback");
                            }
                        },
                        onReject: null);

                    AttachNpcCloseOnQuestDialogClosed(questDialog, () => shouldSendCloseNpc);
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing LegacyQuestStateDialog packet.");
            }

            return Task.CompletedTask;
        }

        [PacketHandler(0xA2, PacketRouter.NoSubCode)] // LegacySetQuestStateResponse
        public Task HandleLegacySetQuestStateResponseAsync(Memory<byte> packet)
        {
            try
            {
                var res = new LegacySetQuestStateResponse(packet);
                _characterState.UpdateLegacyQuestStateGroup(res.QuestIndex, res.NewState);

                if (res.Result == 0)
                {
                    var state = _characterState.GetLegacyQuestState(res.QuestIndex);
                    var questData = BuildQuestData(res.QuestIndex, state, _characterState, null);

                    MuGame.ScheduleOnMainThread(() =>
                    {
                        var scene = MuGame.Instance?.ActiveScene as GameScene;
                        scene?.ChatLog?.AddMessage("System", UiLanguage.T("Quest: progress updated.", "Nhiệm vụ: tiến độ đã được cập nhật."), MessageType.System);

                        var questDialog = QuestDialogControl.Instance;
                        questDialog.ShowInfo(questData);
                        AttachNpcCloseOnQuestDialogClosed(questDialog, shouldSendCloseNpc: null);
                    });
                }
                else
                {
                    MuGame.ScheduleOnMainThread(() =>
                    {
                        var errorData = new QuestDialogControl.QuestData
                        {
                            QuestIndex = res.QuestIndex,
                            Title = GetQuestTitle(res.QuestIndex),
                            NpcName = GetNpcName(res.QuestIndex),
                            Description = UiLanguage.T($"Quest action failed (code {res.Result}).\\nPlease check requirements (Zen/items/level).", $"Thao tác nhiệm vụ thất bại (mã {res.Result}).\\nHãy kiểm tra điều kiện (Zen/vật phẩm/cấp)."),
                            StateText = UiLanguage.T("Failed", "Thất bại"),
                            State = LegacyQuestState.Undefined,
                            CanProceed = false
                        };
                        var questDialog = QuestDialogControl.Instance;
                        questDialog.ShowInfo(errorData);
                        AttachNpcCloseOnQuestDialogClosed(questDialog, shouldSendCloseNpc: null);
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing LegacySetQuestStateResponse packet.");
            }

            return Task.CompletedTask;
        }

        [PacketHandler(0xA3, PacketRouter.NoSubCode)] // LegacyQuestReward
        public Task HandleLegacyQuestRewardAsync(Memory<byte> packet)
        {
            try
            {
                var reward = new LegacyQuestReward(packet);
                ushort maskedId = (ushort)(reward.PlayerId & 0x7FFF);

                if (maskedId != (_characterState.Id & 0x7FFF))
                {
                    return Task.CompletedTask;
                }

                string msg = reward.Reward switch
                {
                    LegacyQuestReward.QuestRewardType.LevelUpPoints => UiLanguage.T($"Quest reward: +{reward.Count} stat points.", $"Phần thưởng nhiệm vụ: +{reward.Count} điểm chỉ số."),
                    LegacyQuestReward.QuestRewardType.CharacterEvolutionFirstToSecond => UiLanguage.T("Quest reward: class change (1st → 2nd).", "Phần thưởng nhiệm vụ: chuyển nghề (cấp 1 → cấp 2)."),
                    LegacyQuestReward.QuestRewardType.LevelUpPointsPerLevelIncrease => UiLanguage.T($"Quest reward: bonus points per level (value={reward.Count}).", $"Phần thưởng nhiệm vụ: điểm cộng thêm mỗi cấp (giá trị={reward.Count})."),
                    LegacyQuestReward.QuestRewardType.ComboSkill => UiLanguage.T("Quest reward: combo skill unlocked.", "Phần thưởng nhiệm vụ: mở khóa kỹ năng combo."),
                    LegacyQuestReward.QuestRewardType.CharacterEvolutionSecondToThird => UiLanguage.T("Quest reward: class change (2nd → 3rd).", "Phần thưởng nhiệm vụ: chuyển nghề (cấp 2 → cấp 3)."),
                    _ => UiLanguage.T($"Quest reward: {reward.Reward} (value={reward.Count}).", $"Phần thưởng nhiệm vụ: {reward.Reward} (giá trị={reward.Count}).")
                };
                bool playRewardSound = reward.Reward is
                    LegacyQuestReward.QuestRewardType.LevelUpPoints or
                    LegacyQuestReward.QuestRewardType.CharacterEvolutionFirstToSecond or
                    LegacyQuestReward.QuestRewardType.LevelUpPointsPerLevelIncrease or
                    LegacyQuestReward.QuestRewardType.ComboSkill or
                    LegacyQuestReward.QuestRewardType.CharacterEvolutionSecondToThird;

                MuGame.ScheduleOnMainThread(() =>
                {
                    var scene = MuGame.Instance?.ActiveScene as GameScene;
                    scene?.ChatLog?.AddMessage("System", msg, MessageType.System);
                    if (scene?.Hero != null && playRewardSound)
                        SoundController.Instance.PlayBuffer("Sound/nMalonSkillMaster.wav");
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing LegacyQuestReward packet.");
            }

            return Task.CompletedTask;
        }

        [PacketHandler(0xA4, 0x00)] // LegacyQuestMonsterKillInfo
        public Task HandleLegacyQuestMonsterKillInfoAsync(Memory<byte> packet)
        {
            try
            {
                var info = new LegacyQuestMonsterKillInfo(packet);
                _logger.LogInformation("LegacyQuestMonsterKillInfo: Result={Result}, QuestIndex={QuestIndex}", info.Result, info.QuestIndex);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing LegacyQuestMonsterKillInfo packet.");
            }

            return Task.CompletedTask;
        }

        private static QuestDialogControl.QuestData BuildQuestData(byte questIndex, LegacyQuestState state, CharacterState characterState, string blockReason)
        {
            var requirements = new List<QuestDialogControl.QuestRequirement>();
            var requiredItems = new List<QuestDialogControl.QuestItem>();

            if (TryGetRequirements(questIndex, out var minLevel, out var minZen, out var prerequisiteQuestIndex, out var prerequisiteState))
            {
                // Level requirement
                if (minLevel > 0)
                {
                    requirements.Add(new QuestDialogControl.QuestRequirement
                    {
                        Label = UiLanguage.T("Level", "Cấp"),
                        CurrentValue = characterState.Level.ToString(),
                        RequiredValue = minLevel.ToString(),
                        IsMet = characterState.Level >= minLevel
                    });
                }

                // Zen requirement
                if (minZen > 0)
                {
                    requirements.Add(new QuestDialogControl.QuestRequirement
                    {
                        Label = "Zen",
                        CurrentValue = FormatZen((uint)characterState.InventoryZen),
                        RequiredValue = FormatZen(minZen),
                        IsMet = characterState.InventoryZen >= minZen
                    });
                }

                // Prerequisite quest requirement
                if (prerequisiteQuestIndex.HasValue)
                {
                    var prereqState = characterState.GetLegacyQuestState(prerequisiteQuestIndex.Value);
                    requirements.Add(new QuestDialogControl.QuestRequirement
                    {
                        Label = UiLanguage.T($"Quest: {GetQuestTitle(prerequisiteQuestIndex.Value)}", $"Nhiệm vụ: {GetQuestTitle(prerequisiteQuestIndex.Value)}"),
                        CurrentValue = FormatState(prereqState),
                        RequiredValue = FormatState(prerequisiteState),
                        IsMet = prereqState == prerequisiteState
                    });
                }
            }

            // Get required items for this quest and check inventory
            var questItems = GetQuestItems(questIndex, characterState);
            foreach (var item in questItems)
            {
                item.CurrentCount = CountItemsInInventory(characterState, item.Group, item.Id);
                requiredItems.Add(item);
            }

            return new QuestDialogControl.QuestData
            {
                QuestIndex = questIndex,
                Title = GetQuestTitle(questIndex),
                NpcName = GetNpcName(questIndex),
                Description = GetQuestDescription(questIndex),
                StateText = FormatState(state),
                State = state,
                Requirements = requirements,
                RequiredItems = requiredItems,
                CanProceed = state != LegacyQuestState.Complete && state != LegacyQuestState.Undefined,
                BlockReason = blockReason
            };
        }

        private static string GetQuestTitle(byte questIndex) => questIndex switch
        {
            0 => UiLanguage.T("Sebina: Scroll of Emperor", "Sevina: Cuộn Giấy Hoàng Đế"),
            1 => UiLanguage.T("Sebina: Three Treasures of Mu", "Sevina: Ba Kho Báu của MU"),
            2 => UiLanguage.T("Marlon: Ring of Glory", "Marlon: Nhẫn Vinh Quang"),
            3 => UiLanguage.T("Marlon: Dark Stone", "Marlon: Đá Bóng Tối"),
            4 => UiLanguage.T("Devin: Certificate of Strength", "Devin: Chứng Nhận Sức Mạnh"),
            5 => UiLanguage.T("Devin: Infiltration of Barracks of Balgass", "Devin: Xâm Nhập Doanh Trại Balgass"),
            6 => UiLanguage.T("Devin: Into The Darkness (Balgass Refuge)", "Devin: Vào Bóng Tối (Hang Ổ Balgass)"),
            _ => UiLanguage.T($"Legacy Quest #{questIndex}", $"Nhiệm vụ cũ #{questIndex}")
        };

        private static string GetQuestDescription(byte questIndex) => questIndex switch
        {
            0 =>
                UiLanguage.T("Pay Zen to hear the story, then hunt and find the Scroll of Emperor.\\n", "Trả Zen để nghe câu chuyện, sau đó đi săn và tìm Cuộn Giấy Hoàng Đế.\\n") +
                UiLanguage.T("Bring it back to Sebina to proceed.", "Mang nó về cho Sevina để tiếp tục."),
            1 =>
                UiLanguage.T("Pay Zen to receive the task.\\n", "Trả Zen để nhận nhiệm vụ.\\n") +
                UiLanguage.T("Find the appropriate treasure for your class and return to Sebina.\\n", "Tìm kho báu phù hợp với nghề của bạn rồi quay lại gặp Sevina.\\n") +
                UiLanguage.T("Reward: class change (1st -> 2nd).", "Phần thưởng: chuyển nghề (cấp 1 -> cấp 2)."),
            2 =>
                UiLanguage.T("Pay Zen to accept the quest.\\n", "Trả Zen để nhận nhiệm vụ.\\n") +
                UiLanguage.T("Find the Ring of Glory and return to Marlon.", "Tìm Nhẫn Vinh Quang rồi quay lại gặp Marlon."),
            3 =>
                UiLanguage.T("After completing the Ring of Glory quest, find the Dark Stone and return to Marlon.\\n", "Sau khi hoàn thành nhiệm vụ Nhẫn Vinh Quang, hãy tìm Đá Bóng Tối rồi quay lại gặp Marlon.\\n") +
                UiLanguage.T("Reward: combo skill (for eligible classes).", "Phần thưởng: kỹ năng combo (cho các nghề đủ điều kiện)."),
            4 =>
                UiLanguage.T("Bring the required items to Priest Devin and pay Zen to proceed.", "Mang vật phẩm yêu cầu đến Tu Sĩ Devin và trả Zen để tiếp tục."),
            5 =>
                UiLanguage.T("Enter the Barracks of Balgass and defeat the required monsters.\\n", "Vào Doanh Trại Balgass và tiêu diệt số quái yêu cầu.\\n") +
                UiLanguage.T("Reward: additional stat points.", "Phần thưởng: thêm điểm chỉ số."),
            6 =>
                UiLanguage.T("Enter the Refuge of Balgass and defeat the Dark Elf (Hero).\\n", "Vào Hang Ổ Balgass và đánh bại Tiên Hắc Ám (Anh Hùng).\\n") +
                UiLanguage.T("Reward: class change (2nd -> 3rd) + additional stat points.", "Phần thưởng: chuyển nghề (cấp 2 -> cấp 3) + thêm điểm chỉ số."),
            _ => UiLanguage.T("No description for this quest in this client.", "Client này không có mô tả cho nhiệm vụ này.")
        };

        private static string GetNpcName(byte questIndex) => questIndex switch
        {
            0 or 1 => "Priestess Sevina",
            2 or 3 => "Marlon",
            4 or 5 or 6 => "Priest Devin",
            _ => UiLanguage.T("Unknown NPC", "NPC không rõ")
        };

        /// <summary>
        /// Gets the required quest items for a specific quest, based on character class.
        /// These are classic MU Season 6 quest items.
        /// </summary>
        private static List<QuestDialogControl.QuestItem> GetQuestItems(byte questIndex, CharacterState characterState)
        {
            var items = new List<QuestDialogControl.QuestItem>();

            // Quest item group is 14 for most quest items
            const byte questItemGroup = 14;

            switch (questIndex)
            {
                case 0: // Sebina - Scroll of Emperor
                    items.Add(CreateQuestItem(
                        requiredCount: 1,
                        fallbackGroup: questItemGroup,
                        fallbackId: 19,
                        "Scroll of the Emperor",
                        "Scroll of Emperor"));
                    break;

                case 1: // Sebina - Three Treasures (class-specific)
                    // Get class-specific treasure item
                    var classItem = GetClassSpecificTreasure(characterState);
                    if (classItem != null)
                    {
                        items.Add(classItem);
                    }
                    break;

                case 2: // Marlon - Ring of Glory
                    items.Add(CreateQuestItem(
                        requiredCount: 1,
                        fallbackGroup: 13,
                        fallbackId: 20,
                        "Ring of Glory",
                        "Ring of Honor"));
                    break;

                case 3: // Marlon - Dark Stone
                    items.Add(CreateQuestItem(
                        requiredCount: 1,
                        fallbackGroup: questItemGroup,
                        fallbackId: 31,
                        "Dark Stone"));
                    break;

                case 4: // Devin - Certificate of Strength (items vary by server)
                    // Common items: Flame of Death Beam Knight or similar
                    items.Add(CreateQuestItem(
                        requiredCount: 1,
                        fallbackGroup: questItemGroup,
                        fallbackId: 20,
                        "Flame of Death Beam Knight",
                        "Death-beam Knight Flame",
                        "Death Beam Knight Flame"));
                    items.Add(CreateQuestItem(
                        requiredCount: 1,
                        fallbackGroup: questItemGroup,
                        fallbackId: 21,
                        "Horn of Hell Maine",
                        "Hell-Miner Horn"));
                    items.Add(CreateQuestItem(
                        requiredCount: 1,
                        fallbackGroup: questItemGroup,
                        fallbackId: 22,
                        "Feather of Dark Phoenix",
                        "Dark Phoenix Feather"));
                    break;

                // Quests 5 and 6 are monster-kill quests, no items required
            }

            return items;
        }

        private static QuestDialogControl.QuestItem CreateQuestItem(int requiredCount, byte fallbackGroup, short fallbackId, params string[] candidateNames)
        {
            if (candidateNames != null)
            {
                foreach (string name in candidateNames)
                {
                    if (ItemDatabase.TryGetItemDefinitionByName(name, out var def) && def != null)
                    {
                        return new QuestDialogControl.QuestItem
                        {
                            Name = def.Name,
                            Group = (byte)def.Group,
                            Id = (short)def.Id,
                            RequiredCount = requiredCount
                        };
                    }
                }
            }

            return new QuestDialogControl.QuestItem
            {
                Name = candidateNames?.FirstOrDefault() ?? UiLanguage.T("Unknown Item", "Vật phẩm không rõ"),
                Group = fallbackGroup,
                Id = fallbackId,
                RequiredCount = requiredCount
            };
        }

        /// <summary>
        /// Gets the class-specific treasure item for the Sebina quest (quest 1).
        /// </summary>
        private static QuestDialogControl.QuestItem GetClassSpecificTreasure(CharacterState characterState)
        {
            const byte questItemGroup = 14;

            // CharacterClassNumber values are not grouped by 0x10 (e.g. DarkKnight=4, BladeKnight=6, ...).
            // Use the enum directly to avoid mis-detecting class tribe (DK showing wizard items etc).
            return characterState.Class switch
            {
                CharacterClassNumber.DarkWizard or
                CharacterClassNumber.SoulMaster or
                CharacterClassNumber.GrandMaster
                    => CreateQuestItem(1, questItemGroup, 18,
                        "Soul of Wizard",
                        "Soul Shard of Wizard",
                        "Soul of the Wizard",
                        "Soul Shard of the Wizard"),

                CharacterClassNumber.DarkKnight or
                CharacterClassNumber.BladeKnight or
                CharacterClassNumber.BladeMaster
                    => CreateQuestItem(1, questItemGroup, 17, "Broken Sword"),

                CharacterClassNumber.FairyElf or
                CharacterClassNumber.MuseElf or
                CharacterClassNumber.HighElf
                    => CreateQuestItem(1, questItemGroup, 16, "Tear of Elf", "Tear of the Elf"),

                CharacterClassNumber.Summoner or
                CharacterClassNumber.BloodySummoner or
                CharacterClassNumber.DimensionMaster
                    => CreateQuestItem(1, questItemGroup, 68, "Abyssal Eye", "Eye of Abyssal"),

                _ => null
            };
        }

        /// <summary>
        /// Counts how many items of a specific type are in the character's inventory.
        /// </summary>
        private static int CountItemsInInventory(CharacterState characterState, byte group, short id)
        {
            var inventory = characterState.GetInventoryItems();
            int count = 0;

            foreach (var kv in inventory)
            {
                var itemData = kv.Value;
                if (itemData == null || itemData.Length < 3)
                    continue;

                if (ItemDatabase.TryGetItemGroupAndNumber(itemData, out var itemGroup, out var itemId)
                    && itemGroup == group
                    && itemId == id)
                {
                    // For stackable items, durability represents count
                    byte durability = ItemDatabase.GetItemDurability(itemData);
                    count += durability > 0 ? durability : 1;
                }
            }

            return count;
        }

        /// <summary>
        /// Checks all requirements including level, zen, prerequisite quest, and required items (only for Active quests).
        /// For Inactive quests, only check prerequisites (level/zen/prerequisite quest), not items.
        /// For Active quests, also check required items.
        /// </summary>
        private static bool CheckAllRequirements(byte questIndex, CharacterState characterState, out string blockReason)
        {
            blockReason = null;

            // Check basic requirements (level, zen, prerequisite)
            if (!CheckRequirements(questIndex, characterState, out var basicError))
            {
                blockReason = basicError;
                return false;
            }

            // Only check required items for Active quests (already accepted, need to complete)
            // For Inactive quests (not yet accepted), don't check items
            var state = characterState.GetLegacyQuestState(questIndex);
            if (state == LegacyQuestState.Active)
            {
                var requiredItems = GetQuestItems(questIndex, characterState);
                foreach (var item in requiredItems)
                {
                    int count = CountItemsInInventory(characterState, item.Group, item.Id);
                    if (count < item.RequiredCount)
                    {
                        blockReason = UiLanguage.T($"Missing item: {UiLanguage.Name(item.Name)}", $"Thiếu vật phẩm: {UiLanguage.Name(item.Name)}");
                        return false;
                    }
                }
            }

            return true;
        }

        private static string FormatState(LegacyQuestState state) => state switch
        {
            LegacyQuestState.Inactive => UiLanguage.T("Inactive", "Chưa nhận"),
            LegacyQuestState.Active => UiLanguage.T("In progress", "Đang thực hiện"),
            LegacyQuestState.Complete => UiLanguage.T("Completed", "Đã hoàn thành"),
            LegacyQuestState.Undefined => UiLanguage.T("Unavailable", "Không khả dụng"),
            _ => state.ToString()
        };

        private static bool CheckRequirements(byte questIndex, CharacterState characterState, out string error)
        {
            error = string.Empty;
            if (!TryGetRequirements(questIndex, out var minLevel, out var minZen, out var prerequisiteQuestIndex, out var prerequisiteState))
            {
                return true;
            }

            if (minLevel > 0 && characterState.Level < minLevel)
            {
                error = UiLanguage.T($"Requirement not met: Level {minLevel}+ required.", $"Chưa đủ điều kiện: cần Cấp {minLevel} trở lên.");
                return false;
            }

            if (minZen > 0 && characterState.InventoryZen < minZen)
            {
                error = UiLanguage.T($"Requirement not met: {FormatZen(minZen)} Zen required.", $"Chưa đủ điều kiện: cần {FormatZen(minZen)} Zen.");
                return false;
            }

            if (prerequisiteQuestIndex.HasValue)
            {
                var st = characterState.GetLegacyQuestState(prerequisiteQuestIndex.Value);
                if (st != prerequisiteState)
                {
                    error = UiLanguage.T($"Requirement not met: {GetQuestTitle(prerequisiteQuestIndex.Value)} must be {FormatState(prerequisiteState)}.", $"Chưa đủ điều kiện: {GetQuestTitle(prerequisiteQuestIndex.Value)} phải ở trạng thái {FormatState(prerequisiteState)}.");
                    return false;
                }
            }

            return true;
        }

        private static bool TryGetRequirements(
            byte questIndex,
            out ushort minLevel,
            out uint minZen,
            out byte? prerequisiteQuestIndex,
            out LegacyQuestState prerequisiteState)
        {
            minLevel = 0;
            minZen = 0;
            prerequisiteQuestIndex = null;
            prerequisiteState = LegacyQuestState.Complete;

            // These are the classic values used by the original client for the legacy class change quests.
            // Servers can vary, but client-side checks should match the common S6 flow.
            switch (questIndex)
            {
                case 0: // Sebina - story token
                    minLevel = 150;
                    minZen = 1_000_000;
                    return true;
                case 1: // Sebina - treasures
                    minLevel = 150;
                    minZen = 2_000_000;
                    prerequisiteQuestIndex = 0;
                    prerequisiteState = LegacyQuestState.Complete;
                    return true;
                case 2: // Marlon - ring
                    minZen = 3_000_000;
                    return true;
                case 3: // Marlon - dark stone / combo
                    minZen = 3_000_000;
                    prerequisiteQuestIndex = 2;
                    prerequisiteState = LegacyQuestState.Complete;
                    return true;
                case 4: // Devin part 1
                    minLevel = 380;
                    minZen = 5_000_000;
                    return true;
                case 5: // Devin part 2
                    minLevel = 400;
                    minZen = 7_000_000;
                    prerequisiteQuestIndex = 4;
                    prerequisiteState = LegacyQuestState.Complete;
                    return true;
                case 6: // Devin part 3
                    minLevel = 400;
                    minZen = 10_000_000;
                    prerequisiteQuestIndex = 5;
                    prerequisiteState = LegacyQuestState.Complete;
                    return true;
                default:
                    return false;
            }
        }

        private static string FormatZen(uint zen)
        {
            if (zen >= 1_000_000_000) return $"{zen / 1_000_000_000d:0.##}B";
            if (zen >= 1_000_000) return $"{zen / 1_000_000d:0.##}M";
            if (zen >= 1_000) return $"{zen / 1_000d:0.##}K";
            return zen.ToString();
        }

        private void AttachNpcCloseOnQuestDialogClosed(QuestDialogControl dialog, Func<bool> shouldSendCloseNpc)
        {
            if (dialog == null)
            {
                return;
            }

            // This dialog exists because the server opened an NPC dialog (F9) and sent a legacy quest dialog (A1).
            // Ensure we always inform the server when the user closes our UI.
            void OnDialogClosed()
            {
                dialog.DialogClosed -= OnDialogClosed;

                if (shouldSendCloseNpc?.Invoke() == false)
                {
                    return;
                }

                _ = _characterService.SendCloseNpcRequestAsync();
            }

            dialog.DialogClosed += OnDialogClosed;
        }
    }
}

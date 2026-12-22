using Client.Main.Content;
using Client.Main.Controls.UI;
using Client.Main.Core.Client;
using Client.Main.Networking;
using MUnique.OpenMU.Network.Packets;
using System.Threading.Tasks;
using Client.Main.Core.Utilities;

namespace Client.Main.Objects.NPCS
{
    [NpcInfo(407, "Werewolf Quarrel")]
    public class WerewolfQuarrel : NPCObject
    {
        public override async Task Load()
        {
            Model = await BMDLoader.Instance.Prepare($"NPC/Npc_Quarrel.bmd");
            await base.Load();
        }
        protected override void HandleClick()
        {
            var svc = MuGame.Network?.GetCharacterService();
            var state = MuGame.Network?.GetCharacterState();
            if (svc == null)
            {
                return;
            }

            if (state == null)
            {
                RequestDialog.ShowInfo(UiLanguage.T("Character state is not available.", "Trạng thái nhân vật không khả dụng."));
                return;
            }

            // Devin Part 2 (quest index 5)
            var questState = state.GetLegacyQuestState(5);
            if (questState != LegacyQuestState.Active)
            {
                string msg = questState == LegacyQuestState.Complete
                    ? UiLanguage.T("You have already completed this step.", "Bạn đã hoàn thành bước này rồi.")
                    : UiLanguage.T("You are not on the Barracks of Balgass quest step.", "Bạn chưa ở bước nhiệm vụ Doanh Trại Balgass.");
                RequestDialog.ShowInfo(msg);
                return;
            }

            if (state.Level < 400)
            {
                RequestDialog.ShowInfo(UiLanguage.T("Level 400+ is required.", "Cần Cấp 400 trở lên."));
                return;
            }

            if (state.InventoryZen < 7_000_000)
            {
                RequestDialog.ShowInfo(UiLanguage.T("7,000,000 Zen is required.", "Cần 7,000,000 Zen."));
                return;
            }

            RequestDialog.Show(
                UiLanguage.T("Enter Barracks of Balgass?\n(Requires Devin's 3rd class quest - Part 2 active)", "Vào Doanh Trại Balgass?\n(Cần nhiệm vụ chuyển nghề cấp 3 của Devin - Phần 2 đang thực hiện)"),
                onAccept: () => _ = svc.SendEnterOnWerewolfRequestAsync(),
                onReject: () => { },
                acceptText: UiLanguage.T("Enter", "Vào"),
                rejectText: UiLanguage.T("Cancel", "Hủy"));
        }
    }
}

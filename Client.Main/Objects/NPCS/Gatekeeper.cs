using Client.Main.Content;
using Client.Main.Controls.UI;
using Client.Main.Core.Client;
using Client.Main.Networking;
using MUnique.OpenMU.Network.Packets;
using System.Threading.Tasks;
using Client.Main.Core.Utilities;

namespace Client.Main.Objects.NPCS
{
    [NpcInfo(408, "Gatekeeper")]
    public class Gatekeeper : NPCObject
    {
        public override async Task Load()
        {
            Model = await BMDLoader.Instance.Prepare($"NPC/Npc_Castel_Gate.bmd");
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

            // Devin Part 3 (quest index 6)
            var questState = state.GetLegacyQuestState(6);
            if (questState != LegacyQuestState.Active)
            {
                string msg = questState == LegacyQuestState.Complete
                    ? UiLanguage.T("You have already completed this step.", "Bạn đã hoàn thành bước này rồi.")
                    : UiLanguage.T("You are not on the Refuge of Balgass quest step.", "Bạn chưa ở bước nhiệm vụ Hang Ổ Balgass.");
                RequestDialog.ShowInfo(msg);
                return;
            }

            if (state.Level < 400)
            {
                RequestDialog.ShowInfo(UiLanguage.T("Level 400+ is required.", "Cần Cấp 400 trở lên."));
                return;
            }

            if (state.InventoryZen < 10_000_000)
            {
                RequestDialog.ShowInfo(UiLanguage.T("10,000,000 Zen is required.", "Cần 10,000,000 Zen."));
                return;
            }

            RequestDialog.Show(
                UiLanguage.T("Enter Refuge of Balgass?\n(Requires Devin's 3rd class quest - Part 3 active)", "Vào Hang Ổ Balgass?\n(Cần nhiệm vụ chuyển nghề cấp 3 của Devin - Phần 3 đang thực hiện)"),
                onAccept: () => _ = svc.SendEnterOnGatekeeperRequestAsync(),
                onReject: () => { },
                acceptText: UiLanguage.T("Enter", "Vào"),
                rejectText: UiLanguage.T("Cancel", "Hủy"));
        }
    }
}

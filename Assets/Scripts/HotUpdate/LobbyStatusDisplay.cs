namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        private static void SetLobbyStatus(FPS.Contracts.DisplayLabels labels)
        {
            labels.InviteBusy = "正在处理邀请…";
            labels.InviteHint = "关闭后仍可在私聊中处理";
            labels.Creating = "正在创建队伍…";
            labels.PartyBusy = "正在处理队伍请求…";
            labels.Syncing = "正在同步账号…";
            labels.ExitGame = "确认退出游戏？";
        }
    }
}

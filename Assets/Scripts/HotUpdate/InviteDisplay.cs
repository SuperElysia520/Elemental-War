namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        public string InviteTitle(bool room) => room ? "自定义房间邀请" : "组队邀请";
        public string InviteBody(bool room) => room ? "邀请你加入自定义房间" : "邀请你加入队伍";
        public string InviteAction(bool accept) => accept ? "接受邀请" : "拒绝";
    }
}

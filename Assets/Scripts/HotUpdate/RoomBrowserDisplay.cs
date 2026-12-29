namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        private static void SetRoomBrowser(FPS.Contracts.DisplayLabels labels)
        {
            labels.EmptyRooms = "暂无公开或密码房间，创建一个邀请好友吧";
            labels.NoResults = "没有找到匹配的房间";
            labels.Playing = "比赛中";
            labels.Full = "已满员";
            labels.JoinRoom = "加入房间";
            labels.Instructions = "公开房间可直接加入，可在好友页或私聊中接受邀请。";
            labels.Unavailable = "没有可用的专用服，请稍后刷新。";
            labels.Gone = "未找到邀请的房间，房间可能已解散。";
            labels.Password = "请输入房间密码";
            labels.Transfer = "将房主转让给 {0}？";
            labels.Kick = "将 {0} 移出房间？";
        }
    }
}

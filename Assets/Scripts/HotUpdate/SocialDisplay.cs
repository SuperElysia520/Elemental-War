namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        public string FriendState(string presence) => presence switch
        {
            "online" => _display.Online,
            "party" => "在线 · 组队中",
            "playing" => "游戏中 · 团队对抗",
            _ => _display.Offline
        };

        public string FriendSummary(string relation, string presence, string preview)
        {
            if (!string.IsNullOrEmpty(preview)) return preview;
            return relation switch
            {
                "incoming" => "请求添加你为好友",
                "outgoing" => _display.Outgoing,
                "blocked" => "已屏蔽",
                _ => FriendState(presence)
            };
        }
    }
}

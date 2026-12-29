namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        public string RoomHeading() => "自定义房间";
        public string TeamAction(bool mine, bool full, bool unassigned, bool red)
        {
            if (mine) return full ? "当前阵营 · 已满员" : "当前阵营";
            if (full) return "已满员 · 点选对手交换";
            if (unassigned) return red ? "加入红队" : "加入蓝队";
            return red ? "切换至红队" : "切换至蓝队";
        }
    }
}

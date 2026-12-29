namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        private static void SetScoreboard(FPS.Contracts.DisplayLabels labels)
        {
            labels.ScoreTitle = "战术计分板 · 团队歼灭 (目标 ";
            labels.Remaining = "剩余时间 ";
            labels.BlueOwn = "蓝队 (己方) · ";
            labels.RedOwn = "红队 (己方) · ";
            labels.BlueOther = "蓝队 (敌方) · ";
            labels.RedOther = "红队 (敌方) · ";
            labels.Self = " (我)";
            labels.Dead = " · 阵亡";
        }
    }
}

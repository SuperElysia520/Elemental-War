namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        private static void SetSessionText(FPS.Contracts.DisplayLabels labels)
        {
            labels.RoomCopied = "房间号已复制。";
            labels.ShuffleRoom = "随机分配所有玩家的阵营？";
            labels.DissolveRoom = "确定解散房间并移出所有玩家？";
            labels.PracticeSuffix = "的练习房";
            labels.SwapOffer = " 想与你交换阵营，是否同意？";
            labels.CapturePrompt = "请按键…";
            labels.ToggleOn = "开启";
            labels.ToggleOff = "关闭";
            labels.BindingReserved = "ESC 为系统唯一返回战斗保留键，请按其他键位";
            labels.BindingSaved = "已实时绑定：";
            labels.MuteAll = "一键全员禁麦";
            labels.RestoreAll = "已全员禁麦（点击恢复）";
            labels.KeepDisplay = "保留新的显示设置？";
            labels.ApplyDisplay = "保留并应用";
            labels.LeaveRound = "离开当前对局？";
            labels.ExitDesktop = "退出至桌面？";
            labels.ConflictTitle = "按键已被占用";
            labels.SwapKeys = "交换按键";
            labels.Swapped = "已完成冲突键位交换并立即生效";
            labels.BlueWin = "蓝队获胜";
            labels.RedWin = "红队获胜";
            labels.ReturnFailure = "无法返回大厅，请检查 GameLobby 场景配置。";
            labels.ReturnCountdown = " 秒后全员返回大厅（保留原房间）";
            labels.Returning = "正在返回房间大厅…";
            labels.EnemyAgent = "敌方干员";
            labels.DefeatedBy = "已被击败 · 击败者：";
            labels.HeadshotTag = " · 爆头";
            labels.IronSight = "机瞄";
            labels.QuietSight = "机瞄 · 消音";
            labels.Question = "操作确认";
            labels.NoticeTitle = "系统提示";
            labels.ConfirmAction = "确认";
            labels.CancelAction = "取消";
            labels.ImageFailure = "图片加载失败，请重新打开页面。";
            labels.ConnectionFailure = "连接专用服务器失败。";
        }
    }
}

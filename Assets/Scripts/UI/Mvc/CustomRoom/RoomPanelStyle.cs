using UnityEngine;

namespace FPS.UI
{
    // 只包含运行时会切换的文案、颜色和标签对齐尺寸，静态样式由预制体保存。
    internal static class RoomPanelStyle
    {
        internal static readonly Color Ink = RoomListThemePalette.NavyInk, Gold = RoomListThemePalette.PrimaryYellow;
        internal static readonly Color Blue = new Color32(0, 111, 221, 255), Red = new Color32(236, 65, 79, 255);
        internal static readonly Color Paper = new Color32(251, 253, 255, 252), Pale = new Color32(226, 236, 249, 255);
        internal static readonly Color Muted = new Color32(79, 106, 143, 255), Green = new Color32(22, 169, 72, 255);

        internal static readonly Color Disabled = new Color32(183, 202, 224, 255);
        internal static readonly Color Warning = new Color32(247, 167, 0, 255);
        internal const int JOIN_WIDTH = 650, JOIN_HEIGHT = 84, ICON_GAP = 64, JOIN_MARGIN = 10, MIN_MARGIN = 16, JOIN_ICON_Y = -15;
        internal const int START_X = 117, HOST_Y = -20, GUEST_Y = -6, HOST_TEXT = 52, GUEST_TEXT = 39;
        internal const float ACTIVE_TINT = .74f;
        internal const string CODE_FORMAT = "房间号  {0}", TEAM_COUNT = "{0}/5";
        internal const string SEPARATOR = "  ·  ", DURATION = "分钟  ·  ", GOAL = "击杀";
        internal const string PENDING_HINT = "还有 {0} 人未选择阵营", FULL = "已满员 · 点选对手交换";
        internal const string JOIN_RED = "加入红队", JOIN_BLUE = "加入蓝队", SWITCH_RED = "切换至红队", SWITCH_BLUE = "切换至蓝队";
        internal const string MISSING_RED = "红队还差 1 人", MISSING_BLUE = "蓝队还差 1 人";
        internal const string SYNCING = "正在同步对局信息", READY = "双方均有玩家，可以开始";
        internal const string ROOM_TITLE = "自定义房间";
        internal const string PENDING_COUNT = "待选阵营  {0} 人";
        internal const string MY_TEAM_FULL = "当前阵营 · 已满员";
        internal const string MY_TEAM = "当前阵营";
        internal const string REMATCH = "再来一局";
        internal const string START = "开始比赛";
        internal const string PICK_TEAM = "请选择阵营";
        internal const string WAIT_HOST = "等待房主开始";
        internal const string FREE_SWITCH = "开赛前可自由换边";
    }
}

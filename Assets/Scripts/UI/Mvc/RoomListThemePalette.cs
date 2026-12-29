using UnityEngine;

namespace FPS.UI
{
    /// <summary>方案 C 房间列表（蓝白金二次元战术画廊风）共享语义调色板，集中定义所有色彩令牌。</summary>
    public static class RoomListThemePalette
    {
        public static readonly Color HeaderStart = new Color32(22, 87, 157, 255);
        public static readonly Color HeaderEnd = new Color32(43, 134, 220, 255);
        public static readonly Color BackdropTop = new Color32(216, 233, 250, 255);
        public static readonly Color BackdropBottom = new Color32(236, 245, 253, 255);
        public static readonly Color BackdropGrid = new Color32(175, 206, 238, 88);

        public static readonly Color PrimaryYellow = new Color32(255, 227, 76, 255);
        public static readonly Color PrimaryBlue = new Color32(22, 111, 203, 255);
        public static readonly Color NavyInk = new Color32(25, 59, 105, 255);
        public static readonly Color MutedSlate = new Color32(100, 126, 156, 255);
        public static readonly Color PureWhite = new Color32(255, 255, 255, 255);
        public static readonly Color CardSurface = new Color32(250, 253, 255, 248);
        public static readonly Color CardBorder = new Color32(168, 202, 236, 255);
        public static readonly Color CardAccentBorder = new Color32(40, 124, 210, 255);

        public static readonly Color EmptySlotSurface = new Color32(228, 237, 248, 255);
        public static readonly Color EmptySlotPlus = new Color32(118, 142, 174, 255);
        public static readonly Color DisabledButtonFill = new Color32(204, 215, 228, 255);
        public static readonly Color DisabledButtonText = new Color32(51, 74, 102, 255);

        public static readonly Color StateWaitingFill = new Color32(43, 174, 104, 255);
        public static readonly Color StateMatchingFill = new Color32(255, 224, 84, 255);
        public static readonly Color StateFullFill = new Color32(198, 211, 226, 255);

        public static readonly Color DarkOverlayBadge = new Color32(13, 37, 66, 198);
        public static readonly Color ModalDimmer = new Color32(11, 34, 62, 165);
        public static readonly Color InputSurface = new Color32(243, 248, 254, 255);
        public static readonly Color ErrorRed = new Color32(224, 67, 82, 255);

        public static readonly Color PingGood = new Color32(92, 230, 105, 255);
        public static readonly Color PingModerate = new Color32(255, 217, 74, 255);
        public static readonly Color PingHigh = new Color32(242, 92, 105, 255);
        public static readonly Color PingUnknown = new Color32(154, 180, 206, 255);

        /// <summary>按状态枚举返回房间卡片右上角状态胶囊底色，由卡片绑定逻辑调用，无副作用。</summary>
        public static Color GetStatePillFill(RoomCardStateKind stateKind)
        {
            if (stateKind == RoomCardStateKind.Matching) return StateMatchingFill;
            if (stateKind == RoomCardStateKind.Full) return StateFullFill;
            return StateWaitingFill;
        }

        /// <summary>按状态枚举返回房间卡片右上角状态胶囊文字颜色，由卡片绑定逻辑调用，无副作用。</summary>
        public static Color GetStatePillTextColor(RoomCardStateKind stateKind)
        {
            if (stateKind == RoomCardStateKind.Matching) return NavyInk;
            if (stateKind == RoomCardStateKind.Full) return DisabledButtonText;
            return PureWhite;
        }

        /// <summary>按延迟分级返回网络状态圆点颜色，由顶栏与卡片延迟指示器调用，无副作用。</summary>
        public static Color GetPingDotColor(PingQualityLevel quality)
        {
            if (quality == PingQualityLevel.Good) return PingGood;
            if (quality == PingQualityLevel.Moderate) return PingModerate;
            if (quality == PingQualityLevel.High) return PingHigh;
            return PingUnknown;
        }
    }
}

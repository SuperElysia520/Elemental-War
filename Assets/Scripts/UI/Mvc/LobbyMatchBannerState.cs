namespace FPS.UI
{
    /// <summary>大厅顶部匹配状态栏共享常量与纯值类型数据契约（Data 层）。</summary>
    public static class LobbyMatchBannerConstants
    {
        public const string STATE_MATCHING = "Matching";
        public const string STATE_MATCHED = "Matched";
        public const string MATCHING_PREFIX = "匹配中: ";
        public const string ESTIMATED_PREFIX = "预计匹配时间: ";
        public const string MATCHED_TITLE = "匹配成功";
        public const string MATCHED_SUBTITLE = "正在进入对局…";
        public const int DEFAULT_ESTIMATED_SECONDS = 45;
        public const int MAX_DISPLAY_SECONDS = 5999;
        public const int TIME_BUFFER_CAPACITY = 32;
        public const float DRIFT_RESYNC_THRESHOLD_SECONDS = 2f;
    }

    /// <summary>由控制器/服务汇总传入 Logic 层的单次评估快照。</summary>
    public struct LobbyMatchBannerInput
    {
        public string PartyId;
        public string PartyState;
        public long QueuedAtUnixSeconds;
        public long ServerUnixSeconds;
        public int EstimatedWaitSeconds;
        public float SyncedUnscaledTime;
        public float CurrentUnscaledTime;
        public bool IsOnHomePage;
        public bool IsSocialOpen;
        public bool IsPartyBusy;
        public bool IsModalOpen;
    }

    /// <summary>由 Logic 层计算输出给 View 层的纯展示状态。</summary>
    public struct LobbyMatchBannerPresentation
    {
        public bool IsVisible;
        public bool IsMatched;
        public bool IsCancelVisible;
        public bool CanNavigateHome;
        public bool CanCancel;
        public int ElapsedSeconds;
        public int EstimatedWaitSeconds;
    }
}

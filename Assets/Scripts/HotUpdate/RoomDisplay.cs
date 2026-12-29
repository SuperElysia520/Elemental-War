namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        public string Title(string owner, string fallback) =>
            string.IsNullOrEmpty(owner) ? fallback : owner + "的战术小队";

        public string State(bool matching, bool full, int count, int capacity) =>
            (matching ? "匹配中 " : full ? "已满 " : "等待中 ") + count + "/" + capacity;

        public string Join(bool matching, bool full) =>
            matching ? "匹配中" : full ? "已满" : "加入";

        public string Ping(int milliseconds) =>
            milliseconds <= 0 ? "-- ms" : milliseconds + "ms";

        public bool Visible(bool waitingOnly, bool joinableOnly, bool waiting, bool joinable) =>
            (!waitingOnly || waiting) && (!joinableOnly || joinable);

        public bool Matches(string value, string keyword) =>
            !string.IsNullOrEmpty(value) && value.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }
}

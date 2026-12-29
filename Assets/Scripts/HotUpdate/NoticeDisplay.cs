namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        public string Notice(string text, bool confirm)
        {
            if (string.IsNullOrWhiteSpace(text)) return confirm ? "确定继续吗？" : "请稍后重试。";
            return text;
        }
    }
}

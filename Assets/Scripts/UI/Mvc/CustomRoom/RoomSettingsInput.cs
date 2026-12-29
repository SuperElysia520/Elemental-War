namespace FPS.UI
{
    internal struct RoomSettingsInput
    {
        private const string MISSING_TITLE = "请输入房间名称";
        private const string INVALID_LIMITS = "时长应为 1 至 60 分钟，目标应为 1 至 100 击杀";
        private const string MISSING_PASSWORD = "请先设置房间密码";

        internal string Title;
        internal string Password;
        internal CustomRoomRules Rules;
        internal bool CanKeepPassword;

        internal string Validate(string minutes, string target)
        {
            Title = Title.Trim();
            if (Title.Length == 0) return MISSING_TITLE;
            if (!byte.TryParse(minutes, out Rules.minutes) || !byte.TryParse(target, out Rules.target) || !Rules.Valid)
                return INVALID_LIMITS;
            if (Rules.privacy != RoomPrivacy.Password) Password = string.Empty;
            else if (!CanKeepPassword && Password.Length == 0) return MISSING_PASSWORD;
            return string.Empty;
        }
    }
}

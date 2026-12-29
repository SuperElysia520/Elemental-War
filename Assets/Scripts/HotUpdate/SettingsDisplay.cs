namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        private static readonly string[] Titles = { "画面设置", "音频设置", "操作设置", "按键设置", "准心设置", "隐私与账号" };

        public string SettingsTitle(int tab, string fallback) => (uint)tab < Titles.Length ? (tab == 0 ? _display.DisplayTab : Titles[tab]) : fallback;

        public string SettingDescription(string key, string fallback) => key switch
        {
            "saved" => _display.ConfigSaved,
            "saveTime" => _display.SaveTime,
            _ => fallback
        };
    }
}

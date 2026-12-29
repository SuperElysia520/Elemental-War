namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        private static void SetCombatHud(FPS.Contracts.DisplayLabels labels)
        {
            labels.Reload = "换弹中";
            labels.Bolt = "栓动单发";
            labels.Semi = "半自动点射";
            labels.NoRail = " 无下挂";
            labels.LaserOn = " 激光开启";
            labels.LaserOff = " 激光关闭";
            labels.Suppressed = " · 消音";
            labels.Target = "目标 ";
            labels.Kills = " 杀";
        }

        private FPS.Contracts.DisplayLabels _display = new FPS.Contracts.DisplayLabels();

        public FPS.Contracts.DisplayLabels CreateLabels()
        {
            var labels = new FPS.Contracts.DisplayLabels();
            SetSessionText(labels);
            SetCombatHud(labels);
            SetScoreboard(labels);
            SetTelemetry(labels);
            SetTraining(labels);
            SetTrainingArmory(labels);
            SetRoomBrowser(labels);
            SetLobbyStatus(labels);
            _display = labels;
            return labels;
        }
    }
}

namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        private static void SetTelemetry(FPS.Contracts.DisplayLabels labels)
        {
            labels.Fps = " FPS · ";
            labels.Ms = "ms";
            labels.Loss = "% 丢包";
        }
    }
}

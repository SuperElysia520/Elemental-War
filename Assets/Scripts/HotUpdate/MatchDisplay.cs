namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        public string MatchLabel(bool entering) => entering ? _display.Entering : _display.MatchSuccess;
        public string EstimatePrefix() => _display.Estimate;
    }
}

namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        public string ProfileId(string id) => string.IsNullOrEmpty(id) ? "" : _display.UidPrefix + id;
        public string CareerRate(float value, bool percentage) =>
            percentage ? value.ToString("0.0") + "%" : value.ToString("0.00");
    }
}

namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        public string WeaponBadge(bool selected, bool saved) =>
            selected ? (saved ? _display.Equipped : _display.Fitting) : _display.Replaceable;

        public string AttachmentBadge(bool selected, bool equipped, bool standard) =>
            equipped ? "已装配" : selected ? _display.Fitting : standard ? "默认" : string.Empty;

        public string Zoom(byte sight) =>
            sight == 5 ? "8.0X" : sight == 4 ? "1.25X" : sight == 0 ? "1.0X" : "1.15X";

        public string Drag(bool firstPerson, bool bench) =>
            firstPerson ? "拖动查看视角" : bench ? "拖动检视枪械" : "拖动旋转";

        public string StatTitle(int stat, string original) =>
            original;

        public string StatValue(int stat, string number, string unit) =>
            number + unit;
    }
}

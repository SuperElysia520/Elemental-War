namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        public string Category(int slot, string original) =>
            original;

        public string Item(int slot, int id, string original) =>
            original;

        public string ClothingBadge(bool trying, bool equipped) =>
            trying ? _display.Trying : equipped ? _display.Worn : string.Empty;

        public string EmptyLayer(bool jacket) =>
            jacket ? "无外套" : "未穿戴";

        public string Dye(int index, bool selected) =>
            selected ? _display.SelectedDye : "配色 " + (index + 1);

        public string PaletteTitle(string item) =>
            item + "  /  配色";
    }
}

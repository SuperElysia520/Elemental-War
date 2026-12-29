namespace FPS.Contracts
{
    /// <summary>仅接收展示数据。编号、可加入权限和战斗数值由母包确定。</summary>
    public interface ILobbyPresentation : IRoomCaption, IPanelPresentation, IClientRules
    {
        DisplayLabels CreateLabels();
        string Title(string owner, string fallback);
        string State(bool matching, bool full, int count, int capacity);
        string Join(bool matching, bool full);
        string Ping(int milliseconds);
        bool Visible(bool waitingOnly, bool joinableOnly, bool waiting, bool joinable);
        bool Matches(string value, string keyword);
        string Category(int slot, string original);
        string Item(int slot, int id, string original);
        string ClothingBadge(bool trying, bool equipped);
        string EmptyLayer(bool jacket);
        string Dye(int index, bool selected);
        string PaletteTitle(string item);
        string WeaponBadge(bool selected, bool saved);
        string AttachmentBadge(bool selected, bool equipped, bool standard);
        string Zoom(byte sight);
        string Drag(bool firstPerson, bool bench);
        string StatTitle(int stat, string original);
        string StatValue(int stat, string number, string unit);
    }
}

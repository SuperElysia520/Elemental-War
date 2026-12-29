namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        public string PartyMember(bool captain, bool ready) => captain ? "队长" : ready ? "已准备" : "未准备";
        public string PartyExit(bool owner) => owner ? "解散队伍" : "离开队伍";
    }
}

using System.Collections.Generic;

namespace FPS.UI
{
    // 纯显示数据，编辑器预览与大厅共用同一份阵营、延迟及比赛信息。
    public struct RoomDisplay
    {
        public string Title, Message;
        public int Code;
        public CustomRoomRules Rules;
        public List<LobbyPlayerData> Players;
        public ulong Local, Owner;
        public bool IsLocked, HasResult;
        public Dictionary<ulong, ushort> Pings;
        public PlayerAvatarCatalog Avatars;
        internal bool IsOwner => Local == Owner;
        internal bool CanInvite
        {
            get
            {
                if (IsLocked || Code == 0 || Players.Count >= LobbyState.PvpTeamCapacity * 2) return false;
                foreach (var player in Players)
                    if (player.ClientId == Local) return true;
                return false;
            }
        }
    }
}

using FPS.Contracts;

namespace FPS.HotUpdate
{
    /// <summary>由客户端在登录前实例化。保持类型名和无参构造函数兼容。</summary>
    public sealed partial class RoomCaption : ILobbyPresentation
    {
        public string Format(string mode, int capacity, bool locked)
        {
            return mode + " · " + capacity + (locked ? "人加密小队" : "人公开小队");
        }
    }
}

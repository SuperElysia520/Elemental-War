namespace FPS.Contracts
{
    /// <summary>仅负责房间卡片的展示文本，不能修改入场条件或服务端数据。</summary>
    public interface IRoomCaption
    {
        string Format(string mode, int capacity, bool locked);
    }
}

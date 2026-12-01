using System.Collections.Generic;
using Unity.Netcode;

/// <summary>维护当前对局已生成的 PVP 玩家组件实例表，替代全场景 FindObjectsOfType 扫描。</summary>
public sealed class PvpPlayerRegistry
{
    private readonly List<PvpPlayerCombat> _players = new List<PvpPlayerCombat>(16);

    public IReadOnlyList<PvpPlayerCombat> Players => _players;

    /// <summary>登记已生成的 PVP 玩家实例，由玩家生成流程或网络出生回调调用。</summary>
    public void Register(PvpPlayerCombat player)
    {
        PruneInactive();
        if (player == null || !player.IsSpawned || _players.Contains(player))
            return;
        _players.Add(player);
    }

    /// <summary>移除反生成或销毁的 PVP 玩家实例，由网络反生成回调调用。</summary>
    public void Unregister(PvpPlayerCombat player)
    {
        if (player == null)
            return;
        _players.Remove(player);
    }

    /// <summary>清空全部登记的玩家引用，由会话断开或返回大厅时调用。</summary>
    public void Clear()
    {
        _players.Clear();
    }

    /// <summary>从 NGO SpawnManager 补齐尚未登记的玩家对象并剔除失效引用，供 HUD/计分板低频刷新调用。</summary>
    public void SyncWithNetwork(NetworkManager networkManager)
    {
        PruneInactive();
        if (networkManager == null || !networkManager.IsListening || networkManager.SpawnManager == null)
            return;

        foreach (NetworkObject spawned in networkManager.SpawnManager.SpawnedObjectsList)
        {
            if (spawned == null || !spawned.IsSpawned || !spawned.IsPlayerObject)
                continue;
            if (spawned.TryGetComponent(out PvpPlayerCombat combat) && !_players.Contains(combat))
                _players.Add(combat);
        }
    }

    /// <summary>查询当前客户端拥有的已生成 PVP 玩家实例，供 HUD 与计分板调用。</summary>
    public bool TryGetLocalPlayer(out PvpPlayerCombat localPlayer)
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager != null && networkManager.LocalClient != null)
        {
            NetworkObject playerObject = networkManager.LocalClient.PlayerObject;
            if (playerObject != null && playerObject.IsSpawned &&
                playerObject.TryGetComponent(out localPlayer))
            {
                Register(localPlayer);
                return true;
            }
        }

        for (int i = _players.Count - 1; i >= 0; i--)
        {
            PvpPlayerCombat candidate = _players[i];
            if (candidate == null || !candidate.IsSpawned)
            {
                _players.RemoveAt(i);
                continue;
            }
            if (candidate.IsOwner)
            {
                localPlayer = candidate;
                return true;
            }
        }

        localPlayer = null;
        return false;
    }

    private void PruneInactive()
    {
        for (int i = _players.Count - 1; i >= 0; i--)
        {
            if (_players[i] == null || !_players[i].IsSpawned)
                _players.RemoveAt(i);
        }
    }
}

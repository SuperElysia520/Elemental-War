using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>基于 Scene 根对象递归遍历的层级节点查找工具，替代全局 GameObject.Find。</summary>
internal static class SceneHierarchyLookup
{
    public static GameObject FindInActiveScene(string targetName) =>
        FindInScene(SceneManager.GetActiveScene(), targetName);

    public static GameObject FindInScene(Scene scene, string targetName)
    {
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(targetName))
            return null;
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            Transform found = FindTransformRecursive(roots[i].transform, targetName);
            if (found != null) return found.gameObject;
        }
        return null;
    }

    private static Transform FindTransformRecursive(Transform current, string targetName)
    {
        if (current.name == targetName) return current;
        int childCount = current.childCount;
        for (int i = 0; i < childCount; i++)
        {
            Transform found = FindTransformRecursive(current.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
    }
}

/// <summary>红蓝基地场景节点缓存与队内槽位水平偏移出生点解算器。</summary>
internal sealed class PvpBaseSpawnResolver
{
    private static readonly Vector3 BLUE_FALLBACK_BASE = new Vector3(3.43f, 0.103f, 15.93f);
    private static readonly Vector3 RED_FALLBACK_BASE = new Vector3(4.05f, 0.103f, -21.24f);

    private int _cachedSceneHandle = -1;
    private Transform _cachedRedBase;
    private Transform _cachedBlueBase;

    public void ResolveSpawn(
        LobbyManager owner, LobbySessionStateStore state, LobbyTeam team, int teamSlot,
        out Vector3 position, out Quaternion rotation)
    {
        int teamCount = state.CurrentLobby != null
            ? Mathf.Clamp(state.CurrentLobby.GetTeamCount(team), 1, LobbyState.PvpTeamCapacity)
            : 1;
        float centeredSlot = teamSlot - (teamCount - 1) * 0.5f;
        Transform baseTransform = ResolveTeamBaseTransform(owner, team, out string baseName);
        if (baseTransform != null)
        {
            Vector3 localSpawn = owner.PvpBaseLocalSpawnCenter + Vector3.right * (centeredSlot * owner.PvpSpawnSpacing);
            position = baseTransform.TransformPoint(localSpawn);
            rotation = Quaternion.LookRotation(baseTransform.forward, Vector3.up);
            return;
        }

        bool isBlue = team == LobbyTeam.Blue;
        Vector3 fallbackBase = isBlue ? BLUE_FALLBACK_BASE : RED_FALLBACK_BASE;
        Vector3 lateral = (isBlue ? Vector3.left : Vector3.right) * (centeredSlot * owner.PvpSpawnSpacing);
        position = fallbackBase + lateral;
        rotation = Quaternion.Euler(0f, isBlue ? 180f : 0f, 0f);
        Debug.LogWarning("[Lobby] 未找到 PVP 基地对象 " + baseName + "，已使用回退出生点");
    }

    private Transform ResolveTeamBaseTransform(LobbyManager owner, LobbyTeam team, out string baseName)
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (_cachedSceneHandle != activeScene.handle)
        {
            _cachedSceneHandle = activeScene.handle;
            _cachedRedBase = null;
            _cachedBlueBase = null;
        }
        bool isBlue = team == LobbyTeam.Blue;
        baseName = isBlue ? owner.BlueBaseObjectName : owner.RedBaseObjectName;
        Transform cached = isBlue ? _cachedBlueBase : _cachedRedBase;
        if (cached != null && cached.name == baseName) return cached;

        GameObject found = SceneHierarchyLookup.FindInScene(activeScene, baseName);
        Transform resolved = found != null ? found.transform : null;
        if (isBlue) _cachedBlueBase = resolved;
        else _cachedRedBase = resolved;
        return resolved;
    }
}

/// <summary>PVP 对局服务端切场景、超时清理与网络角色预制体生成服务。</summary>
internal sealed class PvpMatchSceneAndSpawnService
{
    private const string PLAYER_PREFAB_PATH = "Players/PVP/RifleGirl_PVP_Net";
    private readonly PvpBaseSpawnResolver _spawnResolver = new PvpBaseSpawnResolver();

    public bool TryStartGameOnServer(
        LobbyManager owner, LobbySessionStateStore state, bool localProfileSyncing, bool preparationComplete, out string message)
    {
        message = string.Empty;
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null || !networkManager.IsServer)
        {
            message = "只有服务器可以执行场景切换";
            return false;
        }
        int optionCount = owner.PvpPlayerPrefabResourcePaths != null ? owner.PvpPlayerPrefabResourcePaths.Count : 0;
        if (!LobbyProtocolHelper.ValidateStartConditions(state, optionCount, localProfileSyncing, preparationComplete, out message))
            return false;
        if (networkManager.SceneManager == null) { message = "网络场景管理器未就绪"; return false; }
        if (!GameFlowScenes.TryValidateSceneAvailable(GameFlowScenes.PvpMatch, out message)) return false;

        state.IsPvpMatchLoading = true;
        SceneEventProgressStatus status = networkManager.SceneManager.LoadScene(GameFlowScenes.PvpMatch, LoadSceneMode.Single);
        if (status != SceneEventProgressStatus.Started)
        {
            state.IsPvpMatchLoading = false;
            message = "场景切换失败：" + status;
            return false;
        }
        state.CurrentLobby.SetStarted(true);
        message = "正在进入 " + GameFlowScenes.PvpMatch + "...";
        Debug.Log("[Lobby] 房主开始游戏，场景切换请求状态: " + status);
        return true;
    }

    public bool HandleServerLoadCompleted(
        LobbyManager owner, LobbySessionStateStore state, PvpCareerSettlementService career,
        string sceneName, List<ulong> clientsTimedOut)
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null || !networkManager.IsServer) return false;

        if (state.IsDedicatedPvpServer && sceneName == GameFlowScenes.MultiplayerLobby)
        {
            DisconnectPvpLoadTimeouts(networkManager, clientsTimedOut);
            return true;
        }
        if (sceneName != GameFlowScenes.PvpMatch) return false;

        state.IsPvpMatchLoading = false;
        if (state.IsDedicatedPvpServer) DisconnectPvpLoadTimeouts(networkManager, clientsTimedOut);
        if (state.IsDedicatedRoomResetting || state.CurrentLobby == null) return false;
        if (clientsTimedOut != null && clientsTimedOut.Count > 0)
            Debug.LogWarning("[Lobby] 部分玩家加载场景超时，数量: " + clientsTimedOut.Count);

        career.BeginMatchTracking(state.CurrentLobby);
        state.CurrentLobby.StartPvpMatchTimerServer();
        for (int i = 0; i < state.JoinOrder.Count; i++)
        {
            ulong clientId = state.JoinOrder[i];
            if (networkManager.ConnectedClients.ContainsKey(clientId))
                SpawnPlayerFor(owner, state, clientId);
        }
        Debug.Log("[Lobby] 全员进入 " + sceneName + "，已按房间分队生成玩家角色");
        return false;
    }

    public bool TryGetPvpSpawnForClient(
        LobbyManager owner, LobbySessionStateStore state, ulong clientId, LobbyTeam assignedTeam,
        out Vector3 position, out Quaternion rotation)
    {
        if (state.CurrentLobby == null || state.CurrentLobby.GameMode != LobbyGameMode.PVP ||
            (assignedTeam != LobbyTeam.Red && assignedTeam != LobbyTeam.Blue))
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            return false;
        }
        int teamSlot = state.GetTeamSlotIndex(clientId, assignedTeam);
        _spawnResolver.ResolveSpawn(owner, state, assignedTeam, teamSlot, out position, out rotation);
        return true;
    }

    public static void DespawnPvpMatchPlayers(NetworkManager networkManager)
    {
        if (networkManager.SpawnManager == null) return;
        List<NetworkObject> spawnedObjects = new List<NetworkObject>(networkManager.SpawnManager.SpawnedObjectsList);
        for (int i = 0; i < spawnedObjects.Count; i++)
        {
            NetworkObject netObj = spawnedObjects[i];
            if (netObj != null && netObj.IsSpawned && (netObj.IsPlayerObject || netObj.TryGetComponent<PvpPlayerCombat>(out _)))
                netObj.Despawn(true);
        }
    }

    private void SpawnPlayerFor(LobbyManager owner, LobbySessionStateStore state, ulong clientId)
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null || !networkManager.IsServer ||
            !networkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) ||
            (client.PlayerObject != null && client.PlayerObject.IsSpawned))
            return;

        int optionCount = owner.PvpPlayerPrefabResourcePaths != null ? owner.PvpPlayerPrefabResourcePaths.Count : 0;
        int prefabIndex = state.CurrentLobby != null ? state.CurrentLobby.GetPlayerCharacterIndex(clientId) : -1;
        if (!state.JoinOrder.Contains(clientId) || optionCount == 0 || prefabIndex < 0 || prefabIndex >= optionCount)
        {
            Debug.LogWarning("[Lobby] PVP 玩家 " + clientId + " 没有可分配的角色（index=" + prefabIndex + "）");
            return;
        }
        GameObject prefab = Resources.Load<GameObject>(PLAYER_PREFAB_PATH);
        if (prefab == null) { Debug.LogError("[Lobby] 加载玩家预制体失败: " + PLAYER_PREFAB_PATH); return; }

        LobbyTeam assignedTeam = state.CurrentLobby.GetPlayerTeam(clientId);
        int teamSlot = state.GetTeamSlotIndex(clientId, assignedTeam);
        if (!TryGetPvpSpawnForClient(owner, state, clientId, assignedTeam, out Vector3 position, out Quaternion rotation))
        {
            Debug.LogError("[PVP] 无法解析玩家队伍或基地出生点: client=" + clientId + ", team=" + assignedTeam);
            return;
        }
        InstantiateAndSpawnPlayer(state, prefab, clientId, assignedTeam, teamSlot, prefabIndex, position, rotation);
    }

    private static void InstantiateAndSpawnPlayer(
        LobbySessionStateStore state, GameObject prefab, ulong clientId, LobbyTeam team,
        int teamSlot, int prefabIndex, Vector3 position, Quaternion rotation)
    {
        GameObject instance = Object.Instantiate(prefab, position, rotation);
        if (!instance.TryGetComponent(out NetworkObject netObj) || !instance.TryGetComponent(out PvpPlayerCombat combat))
        {
            Debug.LogError("[PVP] 专用玩家预制体缺少 NetworkObject 或 PvpPlayerCombat: " + prefab.name);
            Object.Destroy(instance);
            return;
        }
        string displayName = state.ClientNames.TryGetValue(clientId, out string knownName) ? knownName : "玩家";
        combat.ConfigureBeforeSpawn(team, teamSlot + 1, displayName);
        if (instance.TryGetComponent(out PvpCharacterProfile profile) &&
            state.ClientProfiles.TryGetValue(clientId, out PlayerProfileData savedProfile))
            profile.ConfigureBeforeSpawn(savedProfile);

        netObj.SpawnAsPlayerObject(clientId);
        state.Players.Register(combat);
        combat.PlaceAtSpawnServer(position, rotation);
        Debug.Log("[PVP] 玩家生成完成 client=" + clientId + ", team=" + team + ", character=" + prefabIndex + ", position=" + position);
    }

    private static void DisconnectPvpLoadTimeouts(NetworkManager networkManager, List<ulong> clientsTimedOut)
    {
        if (clientsTimedOut == null || clientsTimedOut.Count == 0) return;
        List<ulong> snapshot = new List<ulong>(clientsTimedOut);
        for (int i = 0; i < snapshot.Count; i++)
        {
            ulong clientId = snapshot[i];
            if (clientId == NetworkManager.ServerClientId || !networkManager.ConnectedClients.ContainsKey(clientId)) continue;
            Debug.LogWarning("[Dedicated PVP] 玩家场景加载超时，断开 client=" + clientId);
            networkManager.DisconnectClient(clientId, "场景加载超时，请返回大厅后重新加入房间。");
        }
    }
}

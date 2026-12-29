using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace FPS.Training
{
    /// <summary>靶场单机本地回环 Host 会话与传输层状态快照管理器（由 TrainingRangeBootstrap 组合根持有）。</summary>
    internal sealed class TrainingHostSessionHelper
    {
        private GameObject _ownedNetworkRoot;
        private LobbyState _trainingLobbyState;
        private PvpPlayerCombat _localCombat;
        private PvpFullBodyController _localBody;
        private PvpLoadoutCombat _localLoadout;
        private PvpCharacterProfile _localProfile;
        private string _savedTransportAddress;
        private ushort _savedTransportPort;
        private bool _savedConnectionApproval;
        private bool _savedSceneManagement;
        private bool _hasSavedTransportSnapshot;

        public PvpPlayerCombat LocalCombat => _localCombat;
        public PvpFullBodyController LocalBody => _localBody;
        public PvpLoadoutCombat LocalLoadout => _localLoadout;
        public PvpCharacterProfile LocalProfile => _localProfile;

        public bool StartLoopbackHost(NetworkPrefabsList fallbackPrefabs, GameObject fallbackLobbyStatePrefab)
        {
            NetworkManager net = EnsureNetworkAndLobbyManagers(fallbackPrefabs, fallbackLobbyStatePrefab, out LobbyManager lobbyMgr);
            if (net == null || lobbyMgr == null || lobbyMgr.LobbyStatePrefab == null)
            {
                Debug.LogError("[TrainingRange] 无法初始化单机回环 NetworkManager 或 LobbyStatePrefab。");
                return false;
            }

            ConfigureLoopbackTransport(net);
            if (!net.IsListening && !net.StartHost())
            {
                Debug.LogError("[TrainingRange] 启动本地单人回环 Host 失败。");
                return false;
            }

            SpawnLocalTrainingLobbyState(lobbyMgr);
            return true;
        }

        public bool SpawnLocalPlayer(Transform playerSpawnPoint, PlayerProfileData profileData)
        {
            bool ok = TrainingActorSpawnFactory.SpawnLocalPlayer(playerSpawnPoint, profileData, out TrainingLocalPlayerRefs refs);
            _localCombat = refs.Combat;
            _localBody = refs.Body;
            _localLoadout = refs.Loadout;
            _localProfile = refs.Profile;
            return ok;
        }

        public void SpawnTrainingBots(
            IReadOnlyList<TrainingBotSpawnPoint> points, float initialSpeedMps, List<TrainingBotActorView> outputActors)
        {
            TrainingActorSpawnFactory.SpawnTrainingBots(points, initialSpeedMps, outputActors);
        }

        public void ApplyRuntimeLoadoutToPlayer(PvpLoadoutData updatedLoadout, byte preferredSlot)
        {
            if (_localProfile == null || _localBody == null || _localLoadout == null) return;
            PvpLoadoutData sanitized = updatedLoadout.Sanitized();
            _localProfile.ApplyServerLoadoutOverride(sanitized);
            _localBody.ReconfigureRuntimeLoadout(sanitized);
            _localLoadout.ReapplyServerLoadout(preferredSlot);
        }

        public void BeginShutdown()
        {
            if (LobbyManager.Instance != null)
            {
                if (LobbyManager.Instance.IsInLobby || LobbyManager.Instance.CurrentLobby != null)
                {
                    LobbyManager.Instance.LeaveRoom();
                }
                else
                {
                    LobbyManager.Instance.Players.Clear();
                    LobbyManager.Instance.UnbindCurrentLobbyReference();
                }
            }

            NetworkManager net = NetworkManager.Singleton;
            if (net != null && net.IsListening)
                net.Shutdown();
        }

        public void CompleteCleanupAndRestoreTransport()
        {
            NetworkManager net = NetworkManager.Singleton;
            if (net != null && _hasSavedTransportSnapshot && _ownedNetworkRoot == null)
            {
                if (net.TryGetComponent(out UnityTransport transport))
                    transport.SetConnectionData(_savedTransportAddress, _savedTransportPort);
                net.NetworkConfig.ConnectionApproval = _savedConnectionApproval;
                net.NetworkConfig.EnableSceneManagement = _savedSceneManagement;
                _hasSavedTransportSnapshot = false;
            }

            if (_ownedNetworkRoot == null) return;
            Object.Destroy(_ownedNetworkRoot);
            _ownedNetworkRoot = null;
        }

        private NetworkManager EnsureNetworkAndLobbyManagers(
            NetworkPrefabsList fallbackPrefabs, GameObject fallbackLobbyStatePrefab, out LobbyManager lobbyMgr)
        {
            NetworkManager existingNet = NetworkManager.Singleton;
            if (existingNet != null && LobbyManager.Instance != null)
            {
                if (existingNet.IsListening) existingNet.Shutdown();
                lobbyMgr = LobbyManager.Instance;
                return existingNet;
            }

            _ownedNetworkRoot = new GameObject("TrainingRangeLoopbackNetRoot");
            UnityTransport transport = _ownedNetworkRoot.AddComponent<UnityTransport>();
            NetworkManager net = _ownedNetworkRoot.AddComponent<NetworkManager>();
            net.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = false };
            RegisterFallbackPrefabs(net, fallbackPrefabs);

            lobbyMgr = _ownedNetworkRoot.AddComponent<LobbyManager>();
            lobbyMgr.BindCoreComponents(transport, fallbackLobbyStatePrefab);
            return net;
        }

        private static void RegisterFallbackPrefabs(NetworkManager net, NetworkPrefabsList prefabList)
        {
            if (prefabList == null) return;
            IReadOnlyList<NetworkPrefab> list = prefabList.PrefabList;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].Prefab != null)
                    net.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = list[i].Prefab });
            }
        }

        private void ConfigureLoopbackTransport(NetworkManager net)
        {
            if (net.TryGetComponent(out UnityTransport transport))
            {
                if (!_hasSavedTransportSnapshot)
                {
                    _savedTransportAddress = transport.ConnectionData.Address;
                    _savedTransportPort = transport.ConnectionData.Port;
                    _savedConnectionApproval = net.NetworkConfig.ConnectionApproval;
                    _savedSceneManagement = net.NetworkConfig.EnableSceneManagement;
                    _hasSavedTransportSnapshot = true;
                }
                ushort loopbackPort = (ushort)(TrainingRangeConfig.LOCAL_LOOPBACK_BASE_PORT + Random.Range(0, 400));
                transport.SetConnectionData("127.0.0.1", loopbackPort);
            }
            net.NetworkConfig.ConnectionApproval = false;
            net.NetworkConfig.EnableSceneManagement = false;
        }

        private void SpawnLocalTrainingLobbyState(LobbyManager lobbyMgr)
        {
            GameObject stateObj = Object.Instantiate(lobbyMgr.LobbyStatePrefab);
            stateObj.TryGetComponent(out _trainingLobbyState);
            stateObj.GetComponent<NetworkObject>().Spawn();
            _trainingLobbyState.Initialize("TrainingRange", LobbyGameMode.PVP);
            _trainingLobbyState.IsStarted.Value = true;
            lobbyMgr.RegisterLobby(_trainingLobbyState);
        }
    }
}

using System.IO;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// 阶段0网络验证：自动识别原工程（Host 房主）与 ParrelSync 克隆（Client 客机）并拉起连接。
/// </summary>
public class NetTestManager : MonoBehaviour
{
    public enum RoleMode
    {
        Auto,   // 检测 .clone 文件：克隆=Client，原工程=Host
        Host,
        Client,
    }

    private static readonly Rect STATUS_LABEL_RECT = new Rect(10f, 10f, 300f, 30f);

    [Tooltip("网络角色：Auto 自动识别（推荐）")]
    public RoleMode roleMode = RoleMode.Auto;

    [Tooltip("验证用方块预制体（Assets/Resource/NetTest/NetTestCube.prefab）")]
    public GameObject cubePrefab;

    private NetworkManager _boundNetworkManager;
    private bool _isHost;
    private bool _hasStarted;

    private void Awake()
    {
        _isHost = ResolveIsHost();
    }

    private void OnEnable()
    {
        if (_hasStarted)
            BindNetworkCallbacks(NetworkManager.Singleton);
    }

    private void Start()
    {
        _isHost = ResolveIsHost();
        _hasStarted = true;
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null)
        {
            Debug.LogError("[NetTest] 未找到 NetworkManager.Singleton。", this);
            return;
        }

        BindNetworkCallbacks(networkManager);
        if (_isHost)
            networkManager.StartHost();
        else
            networkManager.StartClient();
    }

    private void OnDisable()
    {
        UnbindNetworkCallbacks();
    }

    private void OnDestroy()
    {
        UnbindNetworkCallbacks();
    }

    private bool ResolveIsHost()
    {
        switch (roleMode)
        {
            case RoleMode.Host:
                return true;
            case RoleMode.Client:
                return false;
            case RoleMode.Auto:
            default:
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                bool isClone = File.Exists(Path.Combine(projectRoot, ".clone"));
                return !isClone;
        }
    }

    private void BindNetworkCallbacks(NetworkManager networkManager)
    {
        if (networkManager == null)
            return;
        UnbindNetworkCallbacks();
        _boundNetworkManager = networkManager;
        if (_isHost)
            networkManager.OnServerStarted += HandleServerStarted;
        else
            networkManager.OnClientConnectedCallback += HandleClientConnected;
    }

    private void UnbindNetworkCallbacks()
    {
        if (ReferenceEquals(_boundNetworkManager, null))
            return;
        _boundNetworkManager.OnServerStarted -= HandleServerStarted;
        _boundNetworkManager.OnClientConnectedCallback -= HandleClientConnected;
        _boundNetworkManager = null;
    }

    private void HandleServerStarted()
    {
        GameObject cube = Instantiate(cubePrefab, Vector3.zero, Quaternion.identity);
        if (cube.TryGetComponent(out NetworkObject networkObject))
            networkObject.Spawn();
        Debug.Log("[NetTest] Host 启动，同步方块已生成");
    }

    private void HandleClientConnected(ulong clientId)
    {
        Debug.Log("[NetTest] Client 已连接，ClientId=" + clientId);
    }

    private void OnGUI()
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        if (networkManager == null)
            return;
        GUI.Label(STATUS_LABEL_RECT, GetRoleLabel(networkManager));
    }

    private static string GetRoleLabel(NetworkManager networkManager)
    {
        if (networkManager.IsHost)
            return "网络角色: Host(房主)";
        if (networkManager.IsClient)
            return "网络角色: Client(客机)";
        return "网络角色: 未连接";
    }
}

using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

/// <summary>旧版单机角色联机同步壳：仅负责旧版状态机动画参数镜像与兼容射线/换弹 RPC 转发。</summary>
public class PlayerNetworkSync : NetworkBehaviour
{
    private static readonly int MoveBlendHash = Animator.StringToHash("MoveBlend");
    private static readonly int AimingXHash = Animator.StringToHash("AimingX");
    private static readonly int AimingYHash = Animator.StringToHash("AimingY");

    [Tooltip("同物体上的 PlayerModel（自动获取）")]
    public PlayerModel playerModel;

    private readonly NetworkVariable<int> state = new NetworkVariable<int>(writePerm: NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<float> moveBlend = new NetworkVariable<float>(writePerm: NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<float> aimingX = new NetworkVariable<float>(writePerm: NetworkVariableWritePermission.Owner);
    private readonly NetworkVariable<float> aimingY = new NetworkVariable<float>(writePerm: NetworkVariableWritePermission.Owner);

    private Animator _animator;
    private CharacterController _characterController;
    private NavMeshAgent _navMeshAgent;
    private PlayerWeapon _subscribedWeapon;
    private PlayerState _lastRemoteState = PlayerState.Idle;
    private double _lastAcceptedServerShotTime = -999d;
    private bool _hasFullBody;
    private bool _hasLoadoutCombat;
    private bool _hasPvpCombat;

    private void Awake()
    {
        CacheComponents();
    }

    private void CacheComponents()
    {
        if (playerModel == null) TryGetComponent(out playerModel);
        _hasFullBody = TryGetComponent<PvpFullBodyController>(out _);
        _hasLoadoutCombat = TryGetComponent<PvpLoadoutCombat>(out _);
        _hasPvpCombat = TryGetComponent<PvpPlayerCombat>(out _);
        TryGetComponent(out _characterController);
        TryGetComponent(out _navMeshAgent);
    }

    /// <summary>网络生成时按是否挂载全身控制器切换兼容驱动或绑定旧版武器事件，由 NGO 调用。</summary>
    public override void OnNetworkSpawn()
    {
        CacheComponents();
        UnbindWeaponEvents();
        if (_hasFullBody)
        {
            if (playerModel != null) playerModel.Stop();
            return;
        }
        _animator = playerModel != null && playerModel.animator != null ? playerModel.animator : GetComponent<Animator>();
        if (IsOwner)
        {
            EnsureLocalControl();
            if (playerModel != null && playerModel.weapon != null)
            {
                _subscribedWeapon = playerModel.weapon;
                _subscribedWeapon.onFire += OnLocalFire;
                _subscribedWeapon.onReloadStarted += OnLocalReload;
            }
            return;
        }
        DisableLocalLogic();
    }

    /// <summary>网络反生成时退订已缓存的旧版武器事件，由 NGO 调用。</summary>
    public override void OnNetworkDespawn() => UnbindWeaponEvents();

    /// <summary>销毁时兜底退订武器事件并释放基类网络资源，由 Unity 生命周期调用。</summary>
    public override void OnDestroy()
    {
        UnbindWeaponEvents();
        base.OnDestroy();
    }

    private void UnbindWeaponEvents()
    {
        if (ReferenceEquals(_subscribedWeapon, null)) return;
        _subscribedWeapon.onFire -= OnLocalFire;
        _subscribedWeapon.onReloadStarted -= OnLocalReload;
        _subscribedWeapon = null;
    }

    private void Update()
    {
        if (_hasFullBody || _animator == null || !IsSpawned) return;
        if (IsOwner) PublishLocalState();
        else ApplyRemoteState();
    }

    private void EnsureLocalControl()
    {
        PlayerController controller = PlayerController.instance;
        if (controller == null || playerModel == null) return;
        controller.disableModelSwitching = true;
        controller.currentPlayerModel = playerModel;
        playerModel.Enter();
        controller.ResetCameraTarget();
        playerModel.BindAimTargetToConstraints(controller.AimTarget);
    }

    private void PublishLocalState()
    {
        state.Value = playerModel != null ? (int)playerModel.CurrentState : state.Value;
        moveBlend.Value = _animator.GetFloat(MoveBlendHash);
        aimingX.Value = _animator.GetFloat(AimingXHash);
        aimingY.Value = _animator.GetFloat(AimingYHash);
    }

    private void DisableLocalLogic()
    {
        if (playerModel != null) { playerModel.Stop(); playerModel.enabled = false; }
        if (_characterController != null && !_hasPvpCombat) _characterController.enabled = false;
        if (_navMeshAgent != null) _navMeshAgent.enabled = false;
        if (_animator != null) _animator.applyRootMotion = false;
    }

    private void ApplyRemoteState()
    {
        PlayerState current = (PlayerState)state.Value;
        if (current != _lastRemoteState)
        {
            _lastRemoteState = current;
            _animator.CrossFadeInFixedTime(ResolveRemoteClipName(current), 0.1f, 0);
        }
        _animator.SetFloat(MoveBlendHash, moveBlend.Value);
        _animator.SetFloat(AimingXHash, aimingX.Value);
        _animator.SetFloat(AimingYHash, aimingY.Value);
    }

    private static string ResolveRemoteClipName(PlayerState targetState)
    {
        if (targetState == PlayerState.Move) return "Move";
        if (targetState == PlayerState.Hover) return "Hover";
        return targetState == PlayerState.Aiming ? "Aiming" : "Idle";
    }

    private void OnLocalFire(Vector3 spawnPos, Vector3 direction)
    {
        PlayerWeapon weapon = playerModel != null ? playerModel.weapon : null;
        Vector3 shotOrigin = weapon != null ? weapon.LastShotOrigin : spawnPos;
        Vector3 visualTarget = weapon != null ? weapon.LastShotVisualTarget : shotOrigin + direction.normalized * 250f;
        FireServerRpc(spawnPos, shotOrigin, direction, visualTarget);
    }

    [ServerRpc]
    private void FireServerRpc(Vector3 visualSpawnPos, Vector3 shotOrigin, Vector3 direction, Vector3 visualTarget, ServerRpcParams rpcParams = default)
    {
        if (_hasLoadoutCombat) return;
        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        if (lobby != null && lobby.GameMode == LobbyGameMode.PVP)
        {
            if (lobby.IsPvpMatchOver || playerModel == null || playerModel.weapon == null) return;
            double now = NetworkManager.Singleton.ServerTime.Time;
            if (now - _lastAcceptedServerShotTime < playerModel.weapon.bulletInterval * 0.8f) return;
            _lastAcceptedServerShotTime = now;
            PvpLegacyHitscanValidator.ProcessServerShot(this, shotOrigin, direction, playerModel.weapon);
        }
        float visualRange = playerModel != null && playerModel.weapon != null ? Mathf.Max(1f, playerModel.weapon.range) : 250f;
        Vector3 sanitizedTarget = SanitizeVisualTarget(shotOrigin, direction, visualTarget, visualRange);
        FireClientRpc(visualSpawnPos, direction, sanitizedTarget, lobby != null && lobby.GameMode == LobbyGameMode.PVP);
    }

    [ClientRpc]
    private void FireClientRpc(Vector3 spawnPos, Vector3 direction, Vector3 visualTarget, bool convergeToTarget, ClientRpcParams rpcParams = default)
    {
        if (IsOwner || playerModel == null || playerModel.weapon == null) return;
        PlayerWeapon weapon = playerModel.weapon;
        Vector3 muzzlePos = weapon.bulletSpawnPoint != null ? weapon.bulletSpawnPoint.position : spawnPos;
        Vector3 visualDir = direction;
        if (convergeToTarget && (visualTarget - muzzlePos).sqrMagnitude > 0.000001f)
            visualDir = (visualTarget - muzzlePos).normalized;
        weapon.PlayRemoteShotSound();
        weapon.SpawnVisual(muzzlePos, visualDir.normalized);
    }

    private void OnLocalReload(bool emptyMagazine) => ReloadServerRpc(emptyMagazine);
    [ServerRpc] private void ReloadServerRpc(bool emptyMagazine) => ReloadClientRpc(emptyMagazine);

    [ClientRpc]
    private void ReloadClientRpc(bool emptyMagazine)
    {
        if (!IsOwner && playerModel != null && playerModel.weapon != null)
            playerModel.weapon.PlayRemoteReloadSound(emptyMagazine);
    }

    private Vector3 SanitizeVisualTarget(Vector3 shotOrigin, Vector3 direction, Vector3 visualTarget, float visualRange)
    {
        Vector3 offset = visualTarget - shotOrigin;
        bool valid = IsFinite(visualTarget) && offset.sqrMagnitude <= visualRange * visualRange * 1.01f && Vector3.Dot(offset, direction) > 0f;
        if (valid) return visualTarget;
        Vector3 safeDir = direction.sqrMagnitude > 0.000001f ? direction.normalized : transform.forward;
        return shotOrigin + safeDir * visualRange;
    }

    private static bool IsFinite(Vector3 vec) =>
        !float.IsNaN(vec.x) && !float.IsInfinity(vec.x) &&
        !float.IsNaN(vec.y) && !float.IsInfinity(vec.y) &&
        !float.IsNaN(vec.z) && !float.IsInfinity(vec.z);
}

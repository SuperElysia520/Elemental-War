using System;
using UnityEngine;

/// <summary>
/// Golden Sample 表现与输入视图层（View 层：只负责输入采样、非分配射线采样与视听反馈，不承载业务规则）。
/// </summary>
[DisallowMultipleComponent]
public sealed class XxxView : MonoBehaviour
{
    private const int MAX_RAYCAST_HITS = 8;

    [SerializeField] private XxxData _config;
    [SerializeField] private Transform _muzzleTransform;
    [SerializeField] private AudioClip _fireClip;
    [SerializeField] private LayerMask _hitLayerMask = Physics.DefaultRaycastLayers;

    private readonly RaycastHit[] _hitBuffer = new RaycastHit[MAX_RAYCAST_HITS];

    private AudioSource _audioSource;
    private XxxLogic _logic;
    private Action<XxxStateSnapshot> _stateChangedHandler;
    private XxxStateSnapshot _latestSnapshot;
    private float _scanTimerSeconds;
    private bool _isSubscribed;

    public XxxData Config => _config;
    public XxxStateSnapshot LatestSnapshot => _latestSnapshot;

    /// <summary>
    /// 注入纯逻辑层实例并同步初始状态；由场景组合根或生成器在实例化后调用。
    /// </summary>
    public void BindLogic(XxxLogic logic)
    {
        if (logic == null)
            throw new ArgumentNullException(nameof(logic));

        UnsubscribeLogic();
        _logic = logic;
        if (isActiveAndEnabled)
            SubscribeLogic();
    }

    private void Awake()
    {
        TryGetComponent(out _audioSource);
        _stateChangedHandler = HandleStateChanged;
    }

    private void OnEnable()
    {
        _scanTimerSeconds = 0f;
        SubscribeLogic();
    }

    private void OnDisable()
    {
        UnsubscribeLogic();
        _logic?.ClearCache();
        Array.Clear(_hitBuffer, 0, _hitBuffer.Length);
        _scanTimerSeconds = 0f;
    }

    private void Update()
    {
        if (_logic == null || _config == null)
            return;

        float deltaTime = Time.deltaTime;
        _logic.TickCooldown(deltaTime);
        TickLowFrequencyScan(deltaTime);

        if (Input.GetKeyDown(KeyCode.R))
        {
            _logic.Reload();
            return;
        }

        if (Input.GetMouseButtonDown(0))
            TryProcessFireInput();
    }

    private void SubscribeLogic()
    {
        if (_logic == null || _isSubscribed)
            return;

        _logic.StateChanged += _stateChangedHandler;
        _isSubscribed = true;
        _latestSnapshot = _logic.GetSnapshot();
    }

    private void UnsubscribeLogic()
    {
        if (_logic == null || !_isSubscribed)
            return;

        _logic.StateChanged -= _stateChangedHandler;
        _isSubscribed = false;
    }

    private void TryProcessFireInput()
    {
        int targetInstanceId = SampleForwardTargetId();
        if (!_logic.TryConsumeShot(targetInstanceId))
            return;

        PlayFireAudio();
    }

    private int SampleForwardTargetId()
    {
        Transform originTransform = _muzzleTransform != null ? _muzzleTransform : transform;
        Ray shotRay = new Ray(originTransform.position, originTransform.forward);
        int hitCount = Physics.RaycastNonAlloc(shotRay, _hitBuffer, _config.MaxRangeMeters, _hitLayerMask);
        if (hitCount <= 0)
            return 0;

        Collider closestCollider = FindClosestHitCollider(hitCount);
        if (closestCollider == null)
            return 0;

        if (closestCollider.TryGetComponent(out Rigidbody targetBody))
            return targetBody.GetInstanceID();

        return closestCollider.GetInstanceID();
    }

    private Collider FindClosestHitCollider(int hitCount)
    {
        Collider bestCollider = null;
        float minDistance = float.MaxValue;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit candidateHit = _hitBuffer[i];
            if (candidateHit.collider == null || candidateHit.distance >= minDistance)
                continue;

            minDistance = candidateHit.distance;
            bestCollider = candidateHit.collider;
        }

        return bestCollider;
    }

    private void TickLowFrequencyScan(float deltaTime)
    {
        _scanTimerSeconds += deltaTime;
        if (_scanTimerSeconds < XxxData.DEFAULT_SCAN_INTERVAL_SECONDS)
            return;

        _scanTimerSeconds = 0f;
        _latestSnapshot = _logic.GetSnapshot();
    }

    private void HandleStateChanged(XxxStateSnapshot snapshot)
    {
        _latestSnapshot = snapshot;
    }

    private void PlayFireAudio()
    {
        if (_audioSource == null || _fireClip == null)
            return;

        _audioSource.PlayOneShot(_fireClip);
    }
}

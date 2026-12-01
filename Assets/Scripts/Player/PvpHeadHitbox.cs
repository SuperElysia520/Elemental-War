using UnityEngine;

/// <summary>PVP 头部受击盒叶子节点：跟随角色头部骨骼，向武器射线直接暴露宿主战斗组件。</summary>
[DisallowMultipleComponent]
public sealed class PvpHeadHitbox : MonoBehaviour
{
    private PvpPlayerCombat _owner;
    private Transform _headBone;
    private SphereCollider _sphereCollider;
    private float _verticalOffset;

    public PvpPlayerCombat Owner => _owner;

    /// <summary>绑定宿主战斗组件与头部骨骼并配置球形触发碰撞体，由宿主在网络出生时调用。</summary>
    public void Initialize(PvpPlayerCombat owner, Transform headBone, float radius, float verticalOffset)
    {
        if (owner == null || headBone == null)
        {
            Debug.LogError("[PVP] PvpHeadHitbox 初始化失败：宿主战斗组件或头部骨骼为空。");
            enabled = false;
            return;
        }

        _owner = owner;
        _headBone = headBone;
        _verticalOffset = verticalOffset;
        transform.SetParent(owner.transform, false);
        transform.localScale = Vector3.one;

        if (!TryGetComponent(out _sphereCollider))
            _sphereCollider = gameObject.AddComponent<SphereCollider>();
        _sphereCollider.isTrigger = true;
        _sphereCollider.radius = Mathf.Max(0.01f, radius);
        _sphereCollider.center = Vector3.zero;
        enabled = true;

        FollowHeadBone();
    }

    private void LateUpdate()
    {
        FollowHeadBone();
    }

    private void FollowHeadBone()
    {
        if (_headBone == null)
            return;

        transform.SetPositionAndRotation(
            _headBone.position + Vector3.up * _verticalOffset,
            _headBone.rotation);
    }
}

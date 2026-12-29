using System;
using UnityEngine;

/// <summary>权威弹道命中非玩家表面靶标时的只读参数快照（Data 传输结构）。</summary>
public readonly struct BallisticSurfaceHit
{
    public Vector3 HitPoint { get; }
    public Vector3 HitNormal { get; }
    public Vector3 ShotDirection { get; }
    public float Damage { get; }
    public byte WeaponId { get; }

    public BallisticSurfaceHit(in RaycastHit rayHit, Vector3 shotDirection, float damage, byte weaponId)
    {
        HitPoint = rayHit.point;
        HitNormal = rayHit.normal;
        ShotDirection = shotDirection;
        Damage = damage;
        WeaponId = weaponId;
    }
}

/// <summary>非玩家表面弹道分发请求参数包（控制单方法参数不超过 4 个）。</summary>
internal readonly struct BallisticSurfaceDispatchArgs
{
    public PvpWeaponDefinition Definition { get; }
    public Vector3 ShotDirection { get; }
    public float TravelDistance { get; }

    public BallisticSurfaceDispatchArgs(PvpWeaponDefinition definition, Vector3 shotDirection, float travelDistance)
    {
        Definition = definition;
        ShotDirection = shotDirection;
        TravelDistance = travelDistance;
    }
}

/// <summary>非玩家战术靶标受击接口（存在机械翻转靶与压枪弹道网格墙两个具体实现）。</summary>
public interface IBallisticTarget
{
    /// <summary>权威弹道命中靶标碰撞体时触发，返回该次命中是否计入有效靶标命中统计。</summary>
    bool OnBallisticHit(in BallisticSurfaceHit hit);
}

/// <summary>权威开火与靶标命中零 GC 事件通道，供靶场练枪数据统计模块成对订阅与退订。</summary>
public static class BallisticShotTelemetryBus
{
    public static event Action<PvpPlayerCombat, byte> ServerShotFired;
    public static event Action<PvpPlayerCombat, float, bool> ServerTargetHit;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticEvents()
    {
        ServerShotFired = null;
        ServerTargetHit = null;
    }

    /// <summary>广播一次通过服务端校验的有效开火事件，由 PvpLoadoutCombat 权威开火时调用。</summary>
    public static void PublishShotFired(PvpPlayerCombat attacker, byte weaponId)
    {
        ServerShotFired?.Invoke(attacker, weaponId);
    }

    /// <summary>广播一次有效敌人或机械靶标命中伤害事件，由角色受击或弹道靶标结算调用。</summary>
    public static void PublishTargetHit(PvpPlayerCombat attacker, float damage, bool isHeadshot)
    {
        ServerTargetHit?.Invoke(attacker, damage, isHeadshot);
    }
}

/// <summary>非玩家表面弹道命中分发器：解析碰撞体上的 IBallisticTarget 并回退常规环境弹孔回调。</summary>
internal static class BallisticTargetHitDispatcher
{
    public static void Dispatch(
        PvpPlayerCombat attacker, in RaycastHit hit, in BallisticSurfaceDispatchArgs args, Action<Vector3, Vector3> onEnvImpact)
    {
        onEnvImpact?.Invoke(hit.point, hit.normal);
        if (hit.collider == null || args.Definition == null) return;
        if (!TryResolveTarget(hit.collider, out IBallisticTarget target)) return;

        float range = Mathf.Max(1f, args.Definition.range);
        float normalizedDist = Mathf.Clamp01(args.TravelDistance / range);
        float falloff = args.Definition.damageOverRange != null ? args.Definition.damageOverRange.Evaluate(normalizedDist) : 1f;
        float damage = args.Definition.damage * Mathf.Max(0f, falloff);
        BallisticSurfaceHit payload = new BallisticSurfaceHit(in hit, args.ShotDirection, damage, args.Definition.weaponId);
        if (target.OnBallisticHit(in payload))
            BallisticShotTelemetryBus.PublishTargetHit(attacker, damage, false);
    }

    private static bool TryResolveTarget(Collider col, out IBallisticTarget target)
    {
        if (col.TryGetComponent(out target)) return true;
        target = col.GetComponentInParent<IBallisticTarget>();
        return target != null;
    }
}

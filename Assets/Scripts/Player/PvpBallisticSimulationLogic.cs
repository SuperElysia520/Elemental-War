using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>武器连射散布幅度与移动/跳跃动态弹道序列累积器（纯 C# Logic 层），支持服务端与本地预测双实例独立运行。</summary>
public sealed class PvpSprayAccumulator
{
    private const float MIN_DELTA_TIME = 0.001f;
    private Vector3 _previousPosition;
    private float _hipMagnitude;
    private float _aimMagnitude;
    private int _burstIndex;
    private bool _hasMobilitySpread;

    /// <summary>切枪、出生或复活时按武器默认散布系数重置弹道序列，由战斗组件调用。</summary>
    public void Reset(PvpWeaponDefinition definition, Vector3 currentPosition)
    {
        _previousPosition = currentPosition;
        _burstIndex = 0;
        _hasMobilitySpread = false;
        _hipMagnitude = definition != null && definition.hipSpray != null ? definition.hipSpray.passiveMultiplier : 0f;
        _aimMagnitude = definition != null && definition.aimSpray != null ? definition.aimSpray.passiveMultiplier : 0f;
    }

    /// <summary>仅同步出生位置基准，由宿主在 OnNetworkSpawn 调用。</summary>
    public void SetPositionBaseline(Vector3 position) => _previousPosition = position;

    /// <summary>每帧推进腰射/瞄准连发扩张、移动跳跃动态放大与静止恢复，由战斗组件 Update 调用。</summary>
    public void Tick(in PvpSprayStepInput step)
    {
        float safeDelta = Mathf.Max(MIN_DELTA_TIME, step.DeltaTime);
        Vector2 currentPlanar = new Vector2(step.CurrentPosition.x, step.CurrentPosition.z);
        Vector2 prevPlanar = new Vector2(_previousPosition.x, _previousPosition.z);
        float horizontalSpeed = Vector2.Distance(currentPlanar, prevPlanar) / safeDelta;
        _previousPosition = step.CurrentPosition;
        if (step.Definition == null) return;

        _hasMobilitySpread = !step.IsGrounded || horizontalSpeed > PvpCloseQuartersBallisticLogic.STATIONARY_SPEED_THRESHOLD;
        PvpSprayDefinition hip = step.Definition.hipSpray;
        PvpSprayDefinition aim = step.Definition.aimSpray;
        if (hip != null)
        {
            float hipFloor = PvpCloseQuartersBallisticLogic.ComputeStanceSpreadFloor(hip.passiveMultiplier, in step, horizontalSpeed, false);
            _hipMagnitude = StepChannelMagnitude(hip, new Vector2(_hipMagnitude, hipFloor), step.IsTriggerHeld, safeDelta);
        }
        if (aim != null)
        {
            float aimFloor = PvpCloseQuartersBallisticLogic.ComputeStanceSpreadFloor(aim.passiveMultiplier, in step, horizontalSpeed, true);
            _aimMagnitude = StepChannelMagnitude(aim, new Vector2(_aimMagnitude, aimFloor), step.IsTriggerHeld, safeDelta);
        }
        SyncStationaryBurstRecovery(hip, step.IsTriggerHeld);
    }

    /// <summary>按当前瞄准、移动状态与配件倍率采样单发偏移方向并推进连发序号，由开火逻辑调用。</summary>
    public Vector3 SampleDirection(Vector3 baseDirection, PvpWeaponDefinition definition, bool isAiming, float spreadScale)
    {
        PvpSprayDefinition spray = isAiming ? definition.aimSpray : definition.hipSpray;
        float magnitude = (isAiming ? _aimMagnitude : _hipMagnitude) * spreadScale;
        int shotIndex = PvpCloseQuartersBallisticLogic.ResolveSprayShotIndex(ref _burstIndex, spray, !isAiming && _hasMobilitySpread);
        if (spray == null || spray.points == null || spray.points.Length == 0) return baseDirection;
        Quaternion rotation = Quaternion.LookRotation(baseDirection);
        return PvpBallistics.ApplySpray(baseDirection, rotation * Vector3.right, rotation * Vector3.up, spray, shotIndex, magnitude);
    }

    private static float StepChannelMagnitude(PvpSprayDefinition spray, Vector2 currentAndFloor, bool isTriggerHeld, float safeDelta)
    {
        float currentMag = currentAndFloor.x;
        float stanceFloor = currentAndFloor.y;
        if (isTriggerHeld)
            return Mathf.Max(stanceFloor, Mathf.MoveTowards(currentMag, 1f, safeDelta / Mathf.Max(MIN_DELTA_TIME, spray.rampUpTime)));
        float recoverSpeed = currentMag < stanceFloor
            ? safeDelta / Mathf.Max(MIN_DELTA_TIME, spray.rampUpTime * 0.35f)
            : safeDelta / Mathf.Max(MIN_DELTA_TIME, spray.recoveryTime);
        return Mathf.MoveTowards(currentMag, stanceFloor, recoverSpeed);
    }

    private void SyncStationaryBurstRecovery(PvpSprayDefinition hip, bool isTriggerHeld)
    {
        if (isTriggerHeld || _hasMobilitySpread || hip == null || hip.points == null || hip.points.Length == 0) return;
        if (hip.passiveMultiplier >= 1f) { _burstIndex = 0; return; }
        float normalized = Mathf.InverseLerp(hip.passiveMultiplier, 1f, _hipMagnitude);
        _burstIndex = Mathf.RoundToInt(normalized * (hip.points.Length - 1));
    }
}

/// <summary>服务端权威飞行弹丸运行态快照。</summary>
internal struct PvpServerFlight
{
    public Vector3 Origin, Direction, Position;
    public float Age, Distance;
    public int BornFrame;
    public byte MuzzleId;
    public PvpWeaponDefinition Definition;
}

/// <summary>弹道碰撞查询过滤器：封装发射者层级排除与爆头触发器升级判定。</summary>
internal static class PvpBallisticHitFilter
{
    public static int FindNearestValidHit(Transform shooterRoot, RaycastHit[] hits, int count)
    {
        int nearest = -1;
        float nearestDist = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider col = hits[i].collider;
            if (col == null || col.transform == shooterRoot || col.transform.IsChildOf(shooterRoot)) continue;
            if (col.isTrigger && !col.TryGetComponent(out PvpHeadHitbox _)) continue;
            if (hits[i].distance < nearestDist) { nearest = i; nearestDist = hits[i].distance; }
        }
        return nearest;
    }

    public static void UpgradeToHeadHitIfOverlapped(RaycastHit[] hits, int count, PvpPlayerCombat victim, ref RaycastHit bestHit, ref bool isHead)
    {
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider != null && hits[i].collider.TryGetComponent(out PvpHeadHitbox headBox) && headBox.Owner == victim)
            {
                isHead = true; bestHit = hits[i]; return;
            }
        }
    }
}

/// <summary>服务端权威飞行弹丸与近距准心汇聚/掩体阻挡分段碰撞解算器。</summary>
internal sealed class PvpServerBallisticSimulator
{
    private readonly List<PvpServerFlight> _flights = new List<PvpServerFlight>(16);
    internal readonly RaycastHit[] Hits = new RaycastHit[64];
    internal readonly Collider[] Overlaps = new Collider[32];
    private double _nextServerShot;
    private int _serverSequence;

    public void ClearFlights() => _flights.Clear();
    public void ResetSchedule(double nextAllowedTime) => _nextServerShot = nextAllowedTime;

    public bool ValidateShotRequest(int sequenceId, double now, double interval, bool canFight, bool serverBusy, int ammo, Vector3 requestedDir, out int acknowledgedSeq)
    {
        double scheduledAt = Math.Max(_nextServerShot, now - interval * 2d);
        double jitterAllowance = Math.Max(0.065d, interval * 0.5d);
        bool valid = sequenceId > _serverSequence && canFight && !serverBusy && now + jitterAllowance >= scheduledAt &&
                     ammo > 0 && IsFiniteUnitVector(requestedDir);
        _serverSequence = Mathf.Max(_serverSequence, sequenceId);
        acknowledgedSeq = _serverSequence;
        if (valid) _nextServerShot = scheduledAt + interval;
        return valid;
    }

    public PvpResolvedShotRay ResolveShotRay(Transform shooterRoot, PvpWeaponDefinition definition, Ray aimRay, Vector3 muzzlePos)
    {
        float weaponRange = definition != null ? definition.range : 200f;
        float hitRadius = definition != null ? definition.hitRadius : 0.01f;
        int hitCount = Physics.RaycastNonAlloc(aimRay.origin, aimRay.direction, Hits, weaponRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        int nearestIdx = PvpBallisticHitFilter.FindNearestValidHit(shooterRoot, Hits, hitCount);
        float eyeHitDist = nearestIdx >= 0 ? Hits[nearestIdx].distance : float.PositiveInfinity;
        bool hasCoverBlock = HasSolidBarrelCoverBlock(shooterRoot, aimRay, muzzlePos, new Vector2(hitRadius, eyeHitDist));
        PvpShotConvergenceInput convInput = new PvpShotConvergenceInput(aimRay, muzzlePos, eyeHitDist, hasCoverBlock);
        return PvpCloseQuartersBallisticLogic.ResolveShotRay(in convInput, weaponRange);
    }

    public void LaunchServerFlight(
        Transform shooterRoot, PvpPlayerCombat attacker, Vector3 eyePos, Vector3 origin, Vector3 direction,
        PvpWeaponDefinition definition, byte muzzleId, float catchUpSeconds, Action<Vector3, Vector3> onEnvImpact)
    {
        PvpServerFlight shot = new PvpServerFlight
        {
            Origin = origin, Direction = direction, Position = origin,
            BornFrame = Time.frameCount, MuzzleId = muzzleId, Definition = definition
        };
        if (CheckBarrelObstruction(shooterRoot, attacker, eyePos, in shot, onEnvImpact)) return;
        if (CheckOriginOverlap(shooterRoot, attacker, in shot)) return;
        if (!AdvanceSubsteps(shooterRoot, attacker, ref shot, catchUpSeconds, onEnvImpact))
            _flights.Add(shot);
    }

    public void TickFlights(Transform shooterRoot, PvpPlayerCombat attacker, float deltaTime, Action<Vector3, Vector3> onEnvImpact)
    {
        if (_flights.Count == 0) return;
        Physics.SyncTransforms();
        int currentFrame = Time.frameCount;
        for (int i = _flights.Count - 1; i >= 0; i--)
        {
            PvpServerFlight shot = _flights[i];
            if (shot.BornFrame == currentFrame) continue;
            if (AdvanceSubsteps(shooterRoot, attacker, ref shot, deltaTime, onEnvImpact))
                _flights.RemoveAt(i);
            else
                _flights[i] = shot;
        }
    }

    public bool CastCombatSegment(Transform shooterRoot, Vector3 from, Vector3 to, float radius, out RaycastHit bestHit, out PvpPlayerCombat victim, out bool head)
    {
        bestHit = default; victim = null; head = false;
        Vector3 step = to - from;
        float dist = step.magnitude;
        if (dist <= 0.0001f) return false;
        int count = Physics.SphereCastNonAlloc(from, Mathf.Max(0.001f, radius), step / dist, Hits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        int nearestIdx = PvpBallisticHitFilter.FindNearestValidHit(shooterRoot, Hits, count);
        if (nearestIdx < 0) return false;
        bestHit = Hits[nearestIdx];
        if (bestHit.collider.TryGetComponent(out PvpHeadHitbox directHead))
        {
            head = true; victim = directHead.Owner; return true;
        }
        if (!bestHit.collider.TryGetComponent(out victim))
            victim = bestHit.collider.GetComponentInParent<PvpPlayerCombat>();
        if (victim != null) PvpBallisticHitFilter.UpgradeToHeadHitIfOverlapped(Hits, count, victim, ref bestHit, ref head);
        return true;
    }

    public bool TryResolvePointBlankOverlap(Transform shooterRoot, Vector3 center, float radius, out PvpPlayerCombat victim, out bool head)
    {
        victim = null; head = false;
        bool hitSolid = false;
        int count = Physics.OverlapSphereNonAlloc(center, Mathf.Max(0.005f, radius), Overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            Collider col = Overlaps[i];
            if (col == null || col.transform == shooterRoot || col.transform.IsChildOf(shooterRoot)) continue;
            if (col.isTrigger)
            {
                if (col.TryGetComponent(out PvpHeadHitbox headBox) && headBox.Owner != null) { victim = headBox.Owner; head = true; return true; }
                continue;
            }
            hitSolid = true;
            if (victim == null && !col.TryGetComponent(out victim)) victim = col.GetComponentInParent<PvpPlayerCombat>();
        }
        return hitSolid || victim != null;
    }

    public static Vector3 EvaluatePosition(Vector3 origin, Vector3 direction, PvpWeaponDefinition definition, byte muzzleId, float age)
    {
        float speed = WeaponLoadoutRules.EffectiveMuzzleVelocity(definition, muzzleId);
        return PvpBallistics.GetPositionAtTime(origin, direction * speed, age, definition.gravity, definition.drag);
    }

    private bool HasSolidBarrelCoverBlock(Transform shooterRoot, Ray aimRay, Vector3 muzzlePos, Vector2 radiusAndEyeDist)
    {
        if (!CastCombatSegment(shooterRoot, aimRay.origin, muzzlePos, radiusAndEyeDist.x, out RaycastHit hit, out PvpPlayerCombat victim, out _))
            return false;
        if (victim != null || hit.collider == null || hit.collider.isTrigger) return false;
        float forwardDepth = Vector3.Dot(hit.point - aimRay.origin, aimRay.direction);
        return float.IsInfinity(radiusAndEyeDist.y) || forwardDepth < radiusAndEyeDist.y - PvpCloseQuartersBallisticLogic.COVER_BLOCK_SEPARATION;
    }

    private bool CheckBarrelObstruction(Transform root, PvpPlayerCombat attacker, Vector3 eyePos, in PvpServerFlight shot, Action<Vector3, Vector3> onEnvImpact)
    {
        if ((shot.Origin - eyePos).sqrMagnitude < 0.0001f) return false;
        if (!CastCombatSegment(root, eyePos, shot.Origin, shot.Definition.hitRadius, out RaycastHit hit, out PvpPlayerCombat victim, out bool head))
            return false;
        if (victim != null) ApplyServerDamage(attacker, victim, head, hit.point, in shot, 0f);
        else BallisticTargetHitDispatcher.Dispatch(attacker, in hit, new BallisticSurfaceDispatchArgs(shot.Definition, shot.Direction, 0f), onEnvImpact);
        return true;
    }

    private bool CheckOriginOverlap(Transform root, PvpPlayerCombat attacker, in PvpServerFlight shot)
    {
        if (!TryResolvePointBlankOverlap(root, shot.Origin, shot.Definition.hitRadius, out PvpPlayerCombat victim, out bool head))
            return false;
        if (victim != null) ApplyServerDamage(attacker, victim, head, shot.Origin, in shot, 0f);
        return true;
    }

    private bool AdvanceSubsteps(Transform root, PvpPlayerCombat attacker, ref PvpServerFlight shot, float totalDeltaTime, Action<Vector3, Vector3> onEnvImpact)
    {
        float remaining = Mathf.Max(0f, totalDeltaTime);
        while (remaining > 0.0001f)
        {
            float stepDt = Mathf.Min(remaining, 0.025f);
            remaining -= stepDt;
            shot.Age += stepDt;
            Vector3 nextPos = EvaluatePosition(shot.Origin, shot.Direction, shot.Definition, shot.MuzzleId, shot.Age);
            bool hitAny = CastCombatSegment(root, shot.Position, nextPos, shot.Definition.hitRadius, out RaycastHit hit, out PvpPlayerCombat victim, out bool head);
            if (hitAny)
            {
                if (victim != null) ApplyServerDamage(attacker, victim, head, hit.point, in shot, shot.Distance + hit.distance);
                else BallisticTargetHitDispatcher.Dispatch(attacker, in hit, new BallisticSurfaceDispatchArgs(shot.Definition, shot.Direction, shot.Distance + hit.distance), onEnvImpact);
            }
            shot.Distance += Vector3.Distance(shot.Position, nextPos);
            if (hitAny || shot.Age >= shot.Definition.projectileLifetime || shot.Distance >= shot.Definition.range) return true;
            shot.Position = nextPos;
        }
        return false;
    }

    private static void ApplyServerDamage(PvpPlayerCombat attacker, PvpPlayerCombat victim, bool head, Vector3 point, in PvpServerFlight shot, float distance)
    {
        float falloff = shot.Definition.damageOverRange != null ? shot.Definition.damageOverRange.Evaluate(Mathf.Clamp01(distance / shot.Definition.range)) : 1f;
        float damage = shot.Definition.damage * Mathf.Max(0f, falloff) * (head ? shot.Definition.headDamageMultiplier : 1f);
        victim.ApplyServerBallisticHit(attacker, new PvpServerHitPayload(damage, shot.Definition.weaponId, head, point, shot.Direction));
    }

    private static bool IsFiniteUnitVector(Vector3 vec) =>
        !float.IsNaN(vec.x) && !float.IsInfinity(vec.x) &&
        !float.IsNaN(vec.y) && !float.IsInfinity(vec.y) &&
        !float.IsNaN(vec.z) && !float.IsInfinity(vec.z) &&
        vec.sqrMagnitude > 0.5f && vec.sqrMagnitude < 1.5f;
}

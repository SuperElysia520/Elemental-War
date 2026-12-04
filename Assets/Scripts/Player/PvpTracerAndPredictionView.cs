using System.Collections.Generic;
using UnityEngine;

/// <summary>武器曳光弹 LineRenderer 栈式复用池，消除高射速连发时的 GameObject 频繁创建销毁。</summary>
internal sealed class PvpTracerLinePool
{
    private const int MAX_POOLED_TRACERS = 48;
    private static Material _sharedMaterial;
    private readonly Stack<LineRenderer> _pool = new Stack<LineRenderer>(32);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticMaterial() => _sharedMaterial = null;

    public LineRenderer Acquire()
    {
        if (_sharedMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _sharedMaterial = new Material(shader) { color = new Color(1f, 0.75f, 0.35f) };
        }
        while (_pool.Count > 0)
        {
            LineRenderer reusable = _pool.Pop();
            if (reusable != null) { reusable.gameObject.SetActive(true); return reusable; }
        }
        LineRenderer created = new GameObject("PVP projectile trace").AddComponent<LineRenderer>();
        created.sharedMaterial = _sharedMaterial;
        created.positionCount = 2;
        created.startWidth = 0.012f;
        created.endWidth = 0.003f;
        return created;
    }

    public void Release(LineRenderer line)
    {
        if (line == null) return;
        if (_pool.Count >= MAX_POOLED_TRACERS) { Object.Destroy(line.gameObject); return; }
        line.gameObject.SetActive(false);
        _pool.Push(line);
    }

    public void DestroyAll()
    {
        while (_pool.Count > 0)
        {
            LineRenderer pooled = _pool.Pop();
            if (pooled != null) Object.Destroy(pooled.gameObject);
        }
    }
}

/// <summary>本地开火预测与曳光弹生成上下文参数包。</summary>
internal readonly struct PvpLocalShotContext
{
    public Transform OwnerRoot { get; }
    public PvpPlayerCombat Attacker { get; }
    public PvpWeaponDefinition Definition { get; }
    public byte MuzzleId { get; }
    public bool CanFight { get; }

    public PvpLocalShotContext(Transform ownerRoot, PvpPlayerCombat attacker, PvpWeaponDefinition definition, ushort muzzleAndFight)
    {
        OwnerRoot = ownerRoot;
        Attacker = attacker;
        Definition = definition;
        MuzzleId = (byte)(muzzleAndFight & 0xFF);
        CanFight = (muzzleAndFight & 0x100) != 0;
    }

    public static ushort PackFlags(byte muzzleId, bool canFight) =>
        (ushort)(muzzleId | (canFight ? 0x100 : 0));
}

/// <summary>本地开火眼点、枪口点与采样方向向量组。</summary>
internal readonly struct PvpLocalShotVectors
{
    public Vector3 EyePosition { get; }
    public Vector3 MuzzlePosition { get; }
    public Vector3 SampledDirection { get; }

    public PvpLocalShotVectors(Vector3 eyePosition, Vector3 muzzlePosition, Vector3 sampledDirection)
    {
        EyePosition = eyePosition;
        MuzzlePosition = muzzlePosition;
        SampledDirection = sampledDirection;
    }
}

/// <summary>客户端曳光弹视觉飞行帧状态。</summary>
internal struct PvpVisualFlight
{
    public Vector3 Origin, Direction, Tip;
    public float Age;
    public int BornFrame;
    public byte MuzzleId;
    public bool TerminalHit, PredictImpact;
    public PvpWeaponDefinition Definition;
    public LineRenderer Line;
}

/// <summary>武器客户端曳光弹道轨迹渲染与零延迟命中预测反馈视图，由 PvpLoadoutCombat 持有驱动。</summary>
internal sealed class PvpTracerAndPredictionView
{
    private readonly PvpTracerLinePool _pool = new PvpTracerLinePool();
    private readonly List<PvpVisualFlight> _visuals = new List<PvpVisualFlight>(16);

    public int ActiveTracerCount => _visuals.Count;
    public Vector3 LastSpawnedTracerOrigin { get; private set; }
    public Vector3 LastSpawnedTracerEnd { get; private set; }
    public int LocalPredictedImpactCount { get; private set; }
    public int TotalSpawnedTracerCount { get; private set; }
    public int RemoteImpactEffectCount { get; private set; }

    public void ReleaseActiveTracers()
    {
        for (int i = 0; i < _visuals.Count; i++) _pool.Release(_visuals[i].Line);
        _visuals.Clear();
    }

    public void Dispose() { ReleaseActiveTracers(); _pool.DestroyAll(); }

    public void SpawnLocalShotAndPredict(in PvpLocalShotContext ctx, PvpServerBallisticSimulator sim, in PvpResolvedShotRay shotRay, in PvpLocalShotVectors vectors)
    {
        Vector3 eyePos = vectors.EyePosition, muzzlePos = vectors.MuzzlePosition;
        Vector3 normDir = vectors.SampledDirection.sqrMagnitude > 0.0001f ? vectors.SampledDirection.normalized : ctx.OwnerRoot.forward;
        if (!shotRay.IsPointBlankEyeOrigin && TryPredictBarrelBlock(in ctx, sim, eyePos, muzzlePos, normDir)) return;
        if (sim.TryResolvePointBlankOverlap(ctx.OwnerRoot, shotRay.Origin, ctx.Definition.hitRadius, out PvpPlayerCombat overlapVictim, out bool overlapHead))
        {
            TriggerPredictedImpact(ctx.Attacker, ctx.CanFight, ctx.Definition, overlapVictim, overlapHead, shotRay.Origin, -normDir, normDir, 0f);
            return;
        }
        if (TraceImmediateBallisticHit(ctx.OwnerRoot, sim, shotRay.Origin, normDir, ctx.Definition, ctx.MuzzleId, 0.14f, out RaycastHit hit, out PvpPlayerCombat victim, out bool head, out float hitDist, out float hitTime))
        {
            TriggerPredictedImpact(ctx.Attacker, ctx.CanFight, ctx.Definition, victim, head, hit.point, hit.normal, normDir, hitDist);
            if (shotRay.IsPointBlankEyeOrigin && hitDist < PvpCloseQuartersBallisticLogic.POINT_BLANK_TRACER_HIDE_DIST) return;
            float speed = WeaponLoadoutRules.EffectiveMuzzleVelocity(ctx.Definition, ctx.MuzzleId);
            float initialAge = Mathf.Clamp(8f / Mathf.Max(1f, speed), 0.010f, 0.032f);
            Vector3 tracerStart = shotRay.IsPointBlankEyeOrigin ? muzzlePos : shotRay.Origin;
            Vector3 initialTip = hitTime <= initialAge ? hit.point : PvpServerBallisticSimulator.EvaluatePosition(tracerStart, normDir, ctx.Definition, ctx.MuzzleId, initialAge);
            SpawnTracerClamped(ctx.Definition, ctx.MuzzleId, tracerStart, normDir, initialTip, hitTime <= initialAge, false, initialAge);
            return;
        }
        SpawnStandardTracer(ctx.OwnerRoot, ctx.Attacker, ctx.CanFight, sim, ctx.Definition, ctx.MuzzleId, muzzlePos, normDir, true);
    }

    private bool TryPredictBarrelBlock(in PvpLocalShotContext ctx, PvpServerBallisticSimulator sim, Vector3 eyePos, Vector3 muzzlePos, Vector3 normDir)
    {
        if ((muzzlePos - eyePos).sqrMagnitude <= 0.0001f) return false;
        if (!sim.CastCombatSegment(ctx.OwnerRoot, eyePos, muzzlePos, ctx.Definition.hitRadius, out RaycastHit hit, out PvpPlayerCombat victim, out bool head)) return false;
        TriggerPredictedImpact(ctx.Attacker, ctx.CanFight, ctx.Definition, victim, head, hit.point, hit.normal, normDir, 0f);
        SpawnTracerClamped(ctx.Definition, ctx.MuzzleId, eyePos, normDir, hit.point, true, false, 0.012f);
        return true;
    }

    public void SpawnRemoteShotTracer(Transform ownerRoot, PvpWeaponRig rig, PvpServerBallisticSimulator sim, PvpWeaponDefinition definition, byte muzzleId, Vector3 serverOrigin, Vector3 serverDir)
    {
        ResolveRemoteTracerRay(ownerRoot, rig, sim, serverOrigin, serverDir, definition, out Vector3 visualOrigin, out Vector3 visualDir);
        SpawnStandardTracer(ownerRoot, null, false, sim, definition, muzzleId, visualOrigin, visualDir, false);
    }

    public void HandleRemoteEnvironmentImpact(Vector3 point, Vector3 normal)
    {
        PvpImpactEffects.Play(point, normal, false);
        RemoteImpactEffectCount++;
    }

    public void TickVisuals(Transform ownerRoot, PvpPlayerCombat attacker, bool canFight, PvpServerBallisticSimulator sim, float deltaTime)
    {
        int currentFrame = Time.frameCount;
        for (int i = _visuals.Count - 1; i >= 0; i--)
        {
            PvpVisualFlight visual = _visuals[i];
            if (visual.BornFrame == currentFrame) continue;
            if (visual.TerminalHit) { _pool.Release(visual.Line); _visuals.RemoveAt(i); continue; }
            visual.Age += deltaTime;
            Vector3 point = PvpServerBallisticSimulator.EvaluatePosition(visual.Origin, visual.Direction, visual.Definition, visual.MuzzleId, visual.Age);
            Vector3 prior = PvpServerBallisticSimulator.EvaluatePosition(visual.Origin, visual.Direction, visual.Definition, visual.MuzzleId, Mathf.Max(0f, visual.Age - 0.014f));
            if (sim.CastCombatSegment(ownerRoot, visual.Tip, point, visual.Definition.hitRadius, out RaycastHit hit, out PvpPlayerCombat victim, out bool head))
            {
                point = hit.point;
                if (Vector3.Dot(point - visual.Origin, point - prior) < 0f) prior = visual.Tip;
                visual.Line.SetPosition(0, prior); visual.Line.SetPosition(1, point);
                visual.Tip = point; visual.TerminalHit = true;
                if (visual.PredictImpact) { TriggerPredictedImpact(attacker, canFight, visual.Definition, victim, head, hit.point, hit.normal, visual.Direction, Vector3.Distance(visual.Origin, hit.point)); visual.PredictImpact = false; }
                _visuals[i] = visual; continue;
            }
            if (visual.Age >= visual.Definition.projectileLifetime || Vector3.Distance(visual.Origin, point) >= visual.Definition.range) { _pool.Release(visual.Line); _visuals.RemoveAt(i); continue; }
            visual.Tip = point; visual.Line.SetPosition(0, prior); visual.Line.SetPosition(1, point); _visuals[i] = visual;
        }
    }

    private void SpawnStandardTracer(Transform ownerRoot, PvpPlayerCombat attacker, bool canFight, PvpServerBallisticSimulator sim, PvpWeaponDefinition definition, byte muzzleId, Vector3 origin, Vector3 normDir, bool predict)
    {
        float speed = WeaponLoadoutRules.EffectiveMuzzleVelocity(definition, muzzleId);
        float initialAge = Mathf.Clamp(8f / Mathf.Max(1f, speed), 0.010f, 0.032f);
        Vector3 initialEnd = PvpServerBallisticSimulator.EvaluatePosition(origin, normDir, definition, muzzleId, initialAge);
        bool hitOnSpawn = sim.CastCombatSegment(ownerRoot, origin, initialEnd, definition.hitRadius, out RaycastHit hit, out PvpPlayerCombat victim, out bool head);
        if (hitOnSpawn)
        {
            initialEnd = hit.point;
            if (predict) TriggerPredictedImpact(attacker, canFight, definition, victim, head, hit.point, hit.normal, normDir, hit.distance);
        }
        SpawnTracerClamped(definition, muzzleId, origin, normDir, initialEnd, hitOnSpawn, predict && !hitOnSpawn, initialAge);
    }

    private void SpawnTracerClamped(PvpWeaponDefinition definition, byte muzzleId, Vector3 origin, Vector3 direction, Vector3 initialTip, bool terminalHit, bool predictFuture, float initialAge)
    {
        LineRenderer line = _pool.Acquire();
        line.SetPosition(0, origin);
        line.SetPosition(1, initialTip);
        _visuals.Add(new PvpVisualFlight
        {
            Origin = origin, Direction = direction, Tip = initialTip, Age = initialAge,
            BornFrame = Time.frameCount, MuzzleId = muzzleId, TerminalHit = terminalHit,
            PredictImpact = predictFuture, Definition = definition, Line = line
        });
        LastSpawnedTracerOrigin = origin;
        LastSpawnedTracerEnd = initialTip;
        TotalSpawnedTracerCount++;
    }

    private void TriggerPredictedImpact(PvpPlayerCombat attacker, bool canFight, PvpWeaponDefinition def, PvpPlayerCombat victim, bool head, Vector3 point, Vector3 normal, Vector3 dir, float distance)
    {
        if (Application.isBatchMode) return;
        if (victim == null)
        {
            PvpImpactEffects.Play(point, normal, false);
            LocalPredictedImpactCount++;
            return;
        }
        if (!canFight || attacker == null || victim == attacker || attacker.Team == LobbyTeam.None || victim.Team == LobbyTeam.None || victim.Team == attacker.Team || victim.IsDead.Value)
            return;
        float falloff = def != null && def.damageOverRange != null ? def.damageOverRange.Evaluate(Mathf.Clamp01(distance / Mathf.Max(1f, def.range))) : 1f;
        float predictedDamage = def != null ? def.damage * Mathf.Max(0f, falloff) * (head ? def.headDamageMultiplier : 1f) : 0f;
        if (predictedDamage <= 0f) return;
        victim.ShowPredictedHitFeedback(point, dir, head, predictedDamage);
        LocalPredictedImpactCount++;
    }

    private static bool TraceImmediateBallisticHit(
        Transform root, PvpServerBallisticSimulator sim, Vector3 origin, Vector3 direction, PvpWeaponDefinition def,
        byte muzzleId, float maxTime, out RaycastHit hit, out PvpPlayerCombat victim, out bool head, out float hitDist, out float hitTime)
    {
        hit = default; victim = null; head = false; hitDist = hitTime = 0f;
        Vector3 prev = origin;
        float traveled = 0f, stepDt = maxTime / 5f;
        for (int i = 1; i <= 5; i++)
        {
            float sampleTime = stepDt * i;
            Vector3 next = PvpServerBallisticSimulator.EvaluatePosition(origin, direction, def, muzzleId, sampleTime);
            float segLen = Vector3.Distance(prev, next);
            if (sim.CastCombatSegment(root, prev, next, def.hitRadius, out hit, out victim, out head))
            {
                hitDist = traveled + hit.distance;
                hitTime = segLen > 0.0001f ? (sampleTime - stepDt) + stepDt * Mathf.Clamp01(hit.distance / segLen) : sampleTime;
                return true;
            }
            traveled += segLen;
            if (traveled >= def.range) break;
            prev = next;
        }
        return false;
    }

    private static void ResolveRemoteTracerRay(Transform root, PvpWeaponRig rig, PvpServerBallisticSimulator sim, Vector3 serverOrigin, Vector3 serverDir, PvpWeaponDefinition def, out Vector3 visualOrigin, out Vector3 visualDir)
    {
        visualOrigin = serverOrigin;
        visualDir = serverDir.sqrMagnitude > 0.0001f ? serverDir.normalized : root.forward;
        if (rig == null || rig.Muzzle == null || Vector3.Distance(rig.Muzzle.position, serverOrigin) > 4f) return;
        visualOrigin = rig.Muzzle.position;
        float probeRange = Mathf.Min(def != null ? def.range : 60f, 35f);
        Vector3 targetPoint = serverOrigin + visualDir * probeRange;
        int count = Physics.RaycastNonAlloc(serverOrigin, visualDir, sim.Hits, probeRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Collider col = sim.Hits[i].collider;
            if (col == null || col.transform == root || col.transform.IsChildOf(root) || sim.Hits[i].distance >= nearest) continue;
            nearest = sim.Hits[i].distance;
            targetPoint = sim.Hits[i].point;
        }
        Vector3 toTarget = targetPoint - visualOrigin;
        if (toTarget.sqrMagnitude > 0.25f) visualDir = toTarget.normalized;
    }
}

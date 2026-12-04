using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>双武器配装表现与本地预测协调器：封装本地开火预测、动态散布驱动、换弹进度对齐与槽位切换。</summary>
internal sealed class PvpLoadoutPresentationCoordinator
{
    private const float DEFAULT_SPRINT_SPEED_REF = 6.5f;

    internal readonly Queue<int> PredictedShots = new Queue<int>();
    internal readonly PvpSprayAccumulator ServerSpray = new PvpSprayAccumulator();
    internal readonly PvpSprayAccumulator LocalSpray = new PvpSprayAccumulator();
    internal readonly PvpServerBallisticSimulator Ballistics = new PvpServerBallisticSimulator();
    internal readonly PvpTracerAndPredictionView TracerView = new PvpTracerAndPredictionView();

    internal PvpWeaponRig Rig;
    internal PvpFullBodyController Body;
    internal PvpPlayerCombat Health;
    internal PvpCharacterProfile Profile;
    internal double PresentationReloadEnd;
    internal float NextLocalShot;
    internal int Sequence;
    internal int RemoteShotPresentationCount;

    public void InitializeComponents(GameObject host)
    {
        host.TryGetComponent(out Rig);
        host.TryGetComponent(out Body);
        host.TryGetComponent(out Profile);
        host.TryGetComponent(out Health);
    }

    public int ComputeCurrentAmmo(byte activeSlot, int primaryAmmo, int secondaryAmmo, int ackSeq, bool isLocalOwner)
    {
        while (PredictedShots.Count > 0 && PredictedShots.Peek() <= ackSeq)
            PredictedShots.Dequeue();
        int authoritative = activeSlot == 0 ? primaryAmmo : secondaryAmmo;
        return Mathf.Max(0, authoritative - (isLocalOwner ? PredictedShots.Count : 0));
    }

    public void TickLocalSpray(PvpWeaponDefinition activeDef, Vector3 currentPos, bool isTriggerHeld, float deltaTime) =>
        LocalSpray.Tick(BuildSprayStep(activeDef, currentPos, isTriggerHeld, deltaTime));

    public void TickServerSpray(PvpWeaponDefinition activeDef, Vector3 currentPos, bool isTriggerHeld, float deltaTime) =>
        ServerSpray.Tick(BuildSprayStep(activeDef, currentPos, isTriggerHeld, deltaTime));

    public bool TryExecuteLocalFire(PvpLoadoutCombat owner, PvpWeaponDefinition def, bool aiming, Vector3 direction, double now, out int firedSeq, out Vector3 normDir)
    {
        firedSeq = 0;
        normDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : owner.transform.forward;
        if (Time.time < NextLocalShot) return false;

        FinishElapsedReload(now);
        NextLocalShot = Time.time + def.ShotInterval;
        firedSeq = ++Sequence;
        PredictedShots.Enqueue(firedSeq);

        Vector3 eyePos = Body.EyePosition;
        Vector3 muzzlePos = Rig.Muzzle != null && Vector3.Distance(Rig.Muzzle.position, eyePos) <= 1.5f
            ? Rig.Muzzle.position
            : eyePos + normDir * 0.4f;
        Rig.PlayShot(true);
        Body.PlayFireAnimation(aiming, def.ShotInterval);
        Body.AddShotRecoil(def);
        if (!Application.isBatchMode)
        {
            Physics.SyncTransforms();
            PvpResolvedShotRay shotRay = Ballistics.ResolveShotRay(owner.transform, def, new Ray(eyePos, normDir), muzzlePos);
            float spreadScale = aiming ? 1f : WeaponLoadoutRules.EffectiveHipSpreadMultiplier(owner.ActiveUnderbarrelId, Body == null || Body.IsLaserEnabled);
            Vector3 predictedDir = LocalSpray.SampleDirection(shotRay.Direction, def, aiming, spreadScale);
            PvpLocalShotContext shotCtx = new PvpLocalShotContext(owner.transform, Health, def, PvpLocalShotContext.PackFlags(owner.ActiveMuzzleId, owner.CanFightNow()));
            TracerView.SpawnLocalShotAndPredict(in shotCtx, Ballistics, in shotRay, new PvpLocalShotVectors(eyePos, muzzlePos, predictedDir));
        }
        return true;
    }

    public void HandleRemoteShot(Transform ownerRoot, bool isLocalOwner, byte weaponId, byte muzzleId, Vector3 origin, Vector3 direction, double now)
    {
        FinishElapsedReload(now);
        if (isLocalOwner) return;
        PvpWeaponDefinition def = PvpWeaponCatalog.Get(weaponId);
        if (Rig.ActiveWeaponId == weaponId)
        {
            Rig.PlayShot(false);
            Body.PlayFireAnimation(Body.IsAiming, def != null ? def.ShotInterval : 0.12f);
            RemoteShotPresentationCount++;
        }
        if (!Application.isBatchMode && def != null)
            TracerView.SpawnRemoteShotTracer(ownerRoot, Rig, Ballistics, def, muzzleId, origin, direction);
    }

    public void BeginReload(byte activeSlot, byte reloadSlot, double completedAt, double now, float duration, bool empty)
    {
        if (reloadSlot != activeSlot || Health == null || Health.IsDead.Value || completedAt <= now) return;
        PresentationReloadEnd = completedAt;
        float elapsed = duration - Mathf.Clamp((float)(completedAt - now), 0.001f, duration);
        Rig.BeginReload(duration, empty, elapsed);
        Body.PlayReloadAnimation(duration, elapsed);
    }

    public void FinishElapsedReload(double now)
    {
        if (PresentationReloadEnd <= 0d || now < PresentationReloadEnd) return;
        PresentationReloadEnd = 0d;
        Rig.CancelReload();
        Body.CancelActionAnimation();
    }

    public void OnSlotChanged(byte activeSlot, PvpWeaponDefinition activeDef, Vector3 currentPos)
    {
        PredictedShots.Clear();
        PresentationReloadEnd = 0d;
        Rig.CancelReload();
        Body.CancelActionAnimation();
        if (activeDef != null) LocalSpray.Reset(activeDef, currentPos);
        ApplySlot(activeSlot, activeDef);
    }

    public void OnDeadChanged(bool dead, PvpWeaponDefinition activeDef, Vector3 currentPos)
    {
        Rig.SetVisible(!dead);
        PredictedShots.Clear();
        PresentationReloadEnd = 0d;
        Rig.CancelReload();
        Body.CancelActionAnimation();
        if (dead) return;
        if (activeDef != null) LocalSpray.Reset(activeDef, currentPos);
        Profile?.ApplyAppearance();
    }

    public void ApplySlot(byte activeSlot, PvpWeaponDefinition def)
    {
        Rig.SelectSlot(activeSlot);
        if (def != null) Body.PlayEquipAnimation(def.equipDuration);
    }

    public void ClearRuntimeState()
    {
        TracerView.ReleaseActiveTracers();
        Ballistics.ClearFlights();
        PresentationReloadEnd = 0d;
    }

    public byte ResolveSlotWeaponId(byte targetSlot)
    {
        if (targetSlot != 0) return 1;
        return Profile != null ? Profile.Loadout.Value.primaryWeaponId : (byte)0;
    }

    public int ResolveSlotAmmo(byte targetSlot, byte activeSlot, int currentAmmo, int primaryAmmo, int secondaryAmmo)
    {
        if (targetSlot == activeSlot) return currentAmmo;
        return Mathf.Max(0, targetSlot == 0 ? primaryAmmo : secondaryAmmo);
    }

    public static float ComputeCatchUpSeconds(bool isOwner, NetworkManager netManager, ulong ownerClientId)
    {
        if (isOwner) return Mathf.Clamp(Mathf.Max(Time.deltaTime, 0.03f), 0.02f, 0.05f);
        ulong rttMs = netManager != null && netManager.NetworkConfig?.NetworkTransport != null
            ? netManager.NetworkConfig.NetworkTransport.GetCurrentRtt(ownerClientId)
            : 0UL;
        return Mathf.Clamp((rttMs > 0 ? rttMs * 0.0005f : 0.035f) + Mathf.Max(Time.deltaTime, 0.02f), 0.04f, 0.095f);
    }

    private PvpSprayStepInput BuildSprayStep(PvpWeaponDefinition activeDef, Vector3 currentPos, bool isTriggerHeld, float deltaTime)
    {
        float sprintSpeed = Body != null ? Body.SprintSpeed : DEFAULT_SPRINT_SPEED_REF;
        bool isGrounded = Body == null || Body.IsGrounded;
        return new PvpSprayStepInput(activeDef, currentPos, sprintSpeed, deltaTime).WithStance(isTriggerHeld, isGrounded);
    }
}

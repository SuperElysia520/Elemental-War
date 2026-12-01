using UnityEngine;

/// <summary>旧版单机兼容武器在 PVP 房间内的服务端权威即时射线命中判定器。</summary>
internal static class PvpLegacyHitscanValidator
{
    private const float SHOT_ORIGIN_PROBE_RADIUS = 0.02f;
    private static readonly Collider[] OriginOverlapBuffer = new Collider[32];
    private static readonly RaycastHit[] RaycastHitBuffer = new RaycastHit[64];

    public static void ProcessServerShot(PlayerNetworkSync shooter, Vector3 requestedOrigin, Vector3 requestedDirection, PlayerWeapon weapon)
    {
        if (!TryValidateShooter(shooter, weapon, out PvpPlayerCombat shooterCombat)) return;
        Vector3 safeOrigin = SanitizeShotOrigin(shooter.transform, requestedOrigin);
        Vector3 direction = requestedDirection.sqrMagnitude > 0.000001f ? requestedDirection.normalized : shooter.transform.forward;

        Physics.SyncTransforms();
        FindOriginOverlaps(shooter.transform, safeOrigin, weapon.hitMask, out Collider originSolid, out Vector3 originPoint, out PvpHeadHitbox originHead);
        int hitCount = Physics.RaycastNonAlloc(safeOrigin, direction, RaycastHitBuffer, weapon.range, weapon.hitMask, QueryTriggerInteraction.Collide);

        ScanNearestHits(
            shooter.transform, hitCount, weapon.range, originSolid, originPoint, originHead, safeOrigin,
            out Collider nearestSolid, out float nearestSolidDist, out Vector3 nearestSolidPt,
            out PvpHeadHitbox nearestHead, out float nearestHeadDist, out Vector3 nearestHeadPt);

        if (!TryResolveVictim(shooter.transform, hitCount, originHead, safeOrigin, nearestSolid, nearestSolidDist, nearestSolidPt, nearestHead, nearestHeadDist, nearestHeadPt, out PvpPlayerCombat victim, out bool isHeadshot, out Vector3 hitPoint))
            return;
        if (victim == shooterCombat) return;

        float multiplier = isHeadshot ? weapon.headDamageMultiplier : CalculateBodyHitMultiplier(nearestSolid, nearestSolidPt, weapon);
        victim.ApplyProjectileDamage(shooterCombat, weapon.damage * multiplier, isHeadshot, hitPoint, direction);
    }

    private static bool TryValidateShooter(PlayerNetworkSync shooter, PlayerWeapon weapon, out PvpPlayerCombat shooterCombat)
    {
        shooterCombat = null;
        if (shooter == null || weapon == null || !shooter.IsServer || shooter.TryGetComponent(out PvpLoadoutCombat _))
            return false;
        LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
        if (lobby == null || lobby.GameMode != LobbyGameMode.PVP || lobby.IsPvpMatchOver)
            return false;
        if (!shooter.TryGetComponent(out shooterCombat) || shooterCombat.IsDead.Value)
            return false;
        return shooterCombat.Team == LobbyTeam.Red || shooterCombat.Team == LobbyTeam.Blue;
    }

    private static Vector3 SanitizeShotOrigin(Transform shooterTransform, Vector3 requestedOrigin)
    {
        Vector3 expectedCenter = shooterTransform.position + Vector3.up * 1.2f;
        return (requestedOrigin - expectedCenter).sqrMagnitude > 36f ? expectedCenter : requestedOrigin;
    }

    private static void ScanNearestHits(
        Transform shooterRoot, int hitCount, float maxRange, Collider originSolid, Vector3 originPoint, PvpHeadHitbox originHead, Vector3 safeOrigin,
        out Collider nearestSolid, out float nearestSolidDist, out Vector3 nearestSolidPt,
        out PvpHeadHitbox nearestHead, out float nearestHeadDist, out Vector3 nearestHeadPt)
    {
        nearestSolid = originSolid;
        nearestSolidDist = originSolid != null ? 0f : maxRange;
        nearestSolidPt = originPoint;
        nearestHead = originHead;
        nearestHeadDist = originHead != null ? 0f : maxRange;
        nearestHeadPt = safeOrigin;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = RaycastHitBuffer[i];
            if (hit.collider == null || hit.collider.transform == shooterRoot || hit.collider.transform.IsChildOf(shooterRoot)) continue;
            if (hit.collider.isTrigger)
            {
                if (hit.collider.TryGetComponent(out PvpHeadHitbox headBox) && hit.distance < nearestHeadDist)
                { nearestHead = headBox; nearestHeadDist = hit.distance; nearestHeadPt = hit.point; }
                continue;
            }
            if (hit.distance < nearestSolidDist)
            { nearestSolid = hit.collider; nearestSolidDist = hit.distance; nearestSolidPt = hit.point; }
        }
    }

    private static bool TryResolveVictim(
        Transform shooterRoot, int hitCount, PvpHeadHitbox originHead, Vector3 safeOrigin,
        Collider nearestSolid, float nearestSolidDist, Vector3 nearestSolidPt,
        PvpHeadHitbox nearestHead, float nearestHeadDist, Vector3 nearestHeadPt,
        out PvpPlayerCombat victim, out bool isHeadshot, out Vector3 hitPoint)
    {
        victim = null;
        isHeadshot = false;
        hitPoint = nearestSolid != null ? nearestSolidPt : nearestHeadPt;
        if (nearestSolid != null && !nearestSolid.TryGetComponent(out victim))
            victim = nearestSolid.GetComponentInParent<PvpPlayerCombat>();

        if (victim != null)
        {
            if (originHead != null && originHead.Owner == victim) { isHeadshot = true; hitPoint = safeOrigin; return true; }
            if (TryGetHeadHitForVictim(shooterRoot, hitCount, victim, out Vector3 headPt)) { isHeadshot = true; hitPoint = headPt; }
            return true;
        }
        if (nearestHead == null || nearestHeadDist >= nearestSolidDist) return false;
        victim = nearestHead.Owner;
        isHeadshot = true;
        hitPoint = nearestHeadPt;
        return victim != null;
    }

    private static void FindOriginOverlaps(Transform shooterRoot, Vector3 origin, LayerMask hitMask, out Collider nearestSolid, out Vector3 nearestSolidPt, out PvpHeadHitbox headHitbox)
    {
        nearestSolid = null; nearestSolidPt = origin; headHitbox = null;
        float bestSolidSqr = float.MaxValue, bestHeadSqr = float.MaxValue;
        int count = Physics.OverlapSphereNonAlloc(origin, SHOT_ORIGIN_PROBE_RADIUS, OriginOverlapBuffer, hitMask, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            Collider candidate = OriginOverlapBuffer[i];
            if (candidate == null || candidate.transform == shooterRoot || candidate.transform.IsChildOf(shooterRoot)) continue;
            Vector3 closest = candidate.ClosestPoint(origin);
            float sqrDist = (closest - origin).sqrMagnitude;
            if (candidate.isTrigger)
            {
                if (candidate.TryGetComponent(out PvpHeadHitbox candidateHead) && sqrDist < bestHeadSqr) { headHitbox = candidateHead; bestHeadSqr = sqrDist; }
                continue;
            }
            if (sqrDist < bestSolidSqr) { nearestSolid = candidate; nearestSolidPt = closest; bestSolidSqr = sqrDist; }
        }
    }

    private static bool TryGetHeadHitForVictim(Transform shooterRoot, int hitCount, PvpPlayerCombat victim, out Vector3 headHitPoint)
    {
        headHitPoint = default;
        float nearestDist = float.MaxValue;
        bool found = false;
        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = RaycastHitBuffer[i];
            if (hit.collider == null || hit.collider.transform == shooterRoot || hit.collider.transform.IsChildOf(shooterRoot)) continue;
            if (hit.collider.TryGetComponent(out PvpHeadHitbox headBox) && headBox.Owner == victim && hit.distance < nearestDist)
            { nearestDist = hit.distance; headHitPoint = hit.point; found = true; }
        }
        return found;
    }

    private static float CalculateBodyHitMultiplier(Collider collider, Vector3 hitPoint, PlayerWeapon weapon)
    {
        if (collider == null || collider.bounds.size.y <= 0.0001f) return 1f;
        Bounds bounds = collider.bounds;
        float normalizedHeight = Mathf.InverseLerp(bounds.min.y, bounds.max.y, hitPoint.y);
        return normalizedHeight <= weapon.fallbackLimbHeight ? weapon.limbDamageMultiplier : 1f;
    }
}

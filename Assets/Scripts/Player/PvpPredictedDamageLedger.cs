using System.Collections.Generic;
using UnityEngine;

/// <summary>客户端射手侧预测命中时间窗记录项。</summary>
internal struct PvpPredictedImpactEntry
{
    public ulong TargetNetworkObjectId;
    public float ExpiresAt;
}

/// <summary>受击角色待对账预测伤害条目。</summary>
internal struct PvpPendingPredictedDamage
{
    public float Amount;
    public float ExpiresAt;
}

/// <summary>客户端预测命中 FIFO 去重与致死倒地预演对账器（纯 C# Logic 层）。</summary>
public sealed class PvpPredictedDamageLedger
{
    private const float PREDICTED_IMPACT_LIFETIME = 3.5f;
    private const float PENDING_DAMAGE_LIFETIME = 2.5f;

    private static readonly List<PvpPredictedImpactEntry> PredictedImpacts = new List<PvpPredictedImpactEntry>(16);
    private readonly List<PvpPendingPredictedDamage> _pendingDamages = new List<PvpPendingPredictedDamage>(8);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticLedger() => PredictedImpacts.Clear();

    public bool IsPredictedDeadVisual { get; private set; }

    /// <summary>清空本角色挂起的待对账预测伤害与预演死亡标记，由宿主反生成或权威死亡变更时调用。</summary>
    public void ClearInstance()
    {
        _pendingDamages.Clear();
        IsPredictedDeadVisual = false;
    }

    /// <summary>登记一次针对指定网络对象的本地预测受击表现，供后续服务器回包去重消费。</summary>
    public void RecordPredictedImpact(ulong targetNetworkObjectId, float unscaledTime)
    {
        CleanupExpiredImpacts(unscaledTime);
        PredictedImpacts.Add(new PvpPredictedImpactEntry
        {
            TargetNetworkObjectId = targetNetworkObjectId,
            ExpiresAt = unscaledTime + PREDICTED_IMPACT_LIFETIME
        });
    }

    /// <summary>在收到服务器受击 RPC 时按 FIFO 消费最早一条同目标预测记录，返回是否已在本地提前播放过。</summary>
    public bool ConsumePredictedImpact(ulong targetNetworkObjectId, float unscaledTime)
    {
        int oldestIndex = -1;
        for (int i = PredictedImpacts.Count - 1; i >= 0; i--)
        {
            PvpPredictedImpactEntry entry = PredictedImpacts[i];
            if (entry.ExpiresAt < unscaledTime)
            {
                PredictedImpacts.RemoveAt(i);
                if (oldestIndex > i) oldestIndex--;
                continue;
            }
            if (entry.TargetNetworkObjectId == targetNetworkObjectId)
                oldestIndex = i;
        }
        if (oldestIndex < 0 || oldestIndex >= PredictedImpacts.Count) return false;
        PredictedImpacts.RemoveAt(oldestIndex);
        return true;
    }

    /// <summary>累加预测伤害并判断是否已跨过致死阈值进入帧零预演倒地，返回是否触发预演倒地。</summary>
    public bool RecordDamageAndCheckLethal(float currentAuthoritativeHealth, float predictedDamage, float unscaledTime)
    {
        if (predictedDamage <= 0f) return false;
        _pendingDamages.Add(new PvpPendingPredictedDamage
        {
            Amount = predictedDamage,
            ExpiresAt = unscaledTime + PENDING_DAMAGE_LIFETIME
        });
        if (currentAuthoritativeHealth - GetTotalPendingDamage(unscaledTime) > 0.01f) return false;
        IsPredictedDeadVisual = true;
        return true;
    }

    /// <summary>每帧检查预演倒地是否因超时未获服务器确认而需要回滚恢复，返回是否应恢复存活表现。</summary>
    public bool ShouldRollbackPredictedDeath(bool authoritativeIsDead, float unscaledTime)
    {
        if (!IsPredictedDeadVisual || authoritativeIsDead) return false;
        if (GetTotalPendingDamage(unscaledTime) > 0f) return false;
        IsPredictedDeadVisual = false;
        return true;
    }

    /// <summary>响应权威血量变化以核销已确认的预测扣血，返回是否因回血需要立即退出预演倒地。</summary>
    public bool ReconcileHealthChange(float previousHealth, float newHealth, bool authoritativeIsDead)
    {
        if (newHealth > previousHealth)
        {
            _pendingDamages.Clear();
            if (!IsPredictedDeadVisual || authoritativeIsDead) return false;
            IsPredictedDeadVisual = false;
            return true;
        }
        float acknowledgedDrop = previousHealth - newHealth;
        for (int i = 0; i < _pendingDamages.Count && acknowledgedDrop > 0.001f;)
        {
            PvpPendingPredictedDamage entry = _pendingDamages[i];
            if (entry.Amount <= acknowledgedDrop + 0.01f)
            {
                acknowledgedDrop -= entry.Amount;
                _pendingDamages.RemoveAt(i);
            }
            else
            {
                entry.Amount -= acknowledgedDrop;
                _pendingDamages[i] = entry;
                break;
            }
        }
        return false;
    }

    private float GetTotalPendingDamage(float unscaledTime)
    {
        float sum = 0f;
        for (int i = _pendingDamages.Count - 1; i >= 0; i--)
        {
            if (_pendingDamages[i].ExpiresAt < unscaledTime) { _pendingDamages.RemoveAt(i); continue; }
            sum += _pendingDamages[i].Amount;
        }
        return sum;
    }

    private static void CleanupExpiredImpacts(float unscaledTime)
    {
        for (int i = PredictedImpacts.Count - 1; i >= 0; i--)
        {
            if (PredictedImpacts[i].ExpiresAt < unscaledTime)
                PredictedImpacts.RemoveAt(i);
        }
    }
}

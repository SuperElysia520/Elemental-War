using UnityEngine;

namespace FPS.Training
{
    /// <summary>靶场练枪射击命中率、爆头率与环形缓冲滑动窗口 DPS 统计器（Logic 层纯 C#，热路径零 GC）。</summary>
    public sealed class TrainingShotStatsLogic
    {
        private readonly float[] _hitTimestamps = new float[TrainingRangeConfig.SHOT_HISTORY_CAPACITY];
        private readonly float[] _hitDamages = new float[TrainingRangeConfig.SHOT_HISTORY_CAPACITY];

        private int _totalShots;
        private int _totalHits;
        private int _headshotHits;
        private float _lastDamage;
        private bool _isLastHeadshot;
        private int _ringWriteIndex;
        private int _ringCount;

        /// <summary>记录一次本地玩家有效开火，由靶场组合根收到权威开火事件时调用。</summary>
        public void RecordShot()
        {
            _totalShots++;
        }

        /// <summary>记录一次有效目标命中与伤害值并写入环形时间窗，由靶场组合根收到靶标受击事件时调用。</summary>
        public void RecordHit(float damage, bool isHeadshot, float currentTime)
        {
            if (damage <= 0f) return;
            _totalHits++;
            if (isHeadshot) _headshotHits++;
            _lastDamage = damage;
            _isLastHeadshot = isHeadshot;

            _hitTimestamps[_ringWriteIndex] = currentTime;
            _hitDamages[_ringWriteIndex] = damage;
            _ringWriteIndex = (_ringWriteIndex + 1) % TrainingRangeConfig.SHOT_HISTORY_CAPACITY;
            if (_ringCount < TrainingRangeConfig.SHOT_HISTORY_CAPACITY)
                _ringCount++;
        }

        /// <summary>清空全部累计射击、命中、爆头与滑动窗口 DPS 记录，由玩家按下清零快捷键时调用。</summary>
        public void Clear()
        {
            _totalShots = 0;
            _totalHits = 0;
            _headshotHits = 0;
            _lastDamage = 0f;
            _isLastHeadshot = false;
            _ringWriteIndex = 0;
            _ringCount = 0;
        }

        /// <summary>按当前非缩放时间计算实时命中率、爆头率与滑动窗口 DPS 并输出只读快照，零堆分配。</summary>
        public TrainingStatsSnapshot BuildSnapshot(float currentTime, int speedPresetIndex, bool isNearArmory)
        {
            float accuracy = _totalShots > 0 ? Mathf.Clamp01((float)_totalHits / _totalShots) * 100f : 0f;
            float headshotRate = _totalHits > 0 ? Mathf.Clamp01((float)_headshotHits / _totalHits) * 100f : 0f;
            float dps = EvaluateWindowDps(currentTime);
            int flags = TrainingStatsSnapshot.PackFlags(speedPresetIndex, _isLastHeadshot, isNearArmory);
            return new TrainingStatsSnapshot(
                new Vector3Int(_totalShots, _totalHits, _headshotHits),
                new Vector2(accuracy, headshotRate),
                new Vector2(_lastDamage, dps),
                flags);
        }

        private float EvaluateWindowDps(float currentTime)
        {
            if (_ringCount == 0) return 0f;
            float cutoff = currentTime - TrainingRangeConfig.DPS_WINDOW_SECONDS;
            float windowDamage = 0f;
            float earliestInWindow = currentTime;
            int validHits = 0;

            for (int i = 0; i < _ringCount; i++)
            {
                int slot = (_ringWriteIndex - 1 - i + TrainingRangeConfig.SHOT_HISTORY_CAPACITY) % TrainingRangeConfig.SHOT_HISTORY_CAPACITY;
                float hitTime = _hitTimestamps[slot];
                if (hitTime < cutoff) break;
                windowDamage += _hitDamages[slot];
                if (hitTime < earliestInWindow) earliestInWindow = hitTime;
                validHits++;
            }

            if (validHits == 0) return 0f;
            float activeSpan = Mathf.Clamp(currentTime - earliestInWindow, TrainingRangeConfig.MIN_DPS_SPAN_SECONDS, TrainingRangeConfig.DPS_WINDOW_SECONDS);
            return windowDamage / activeSpan;
        }
    }
}

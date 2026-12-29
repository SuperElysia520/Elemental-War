using System.Text;
using TMPro;
using UnityEngine;

namespace FPS.Training
{
    /// <summary>靶场统计卡按数值变化刷新命中率、爆头率、单发伤害与 DPS。</summary>
    [DisallowMultipleComponent]
    public sealed class TrainingStatsCardView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _cardCanvasGroup;
        [SerializeField] private TMP_Text _speedBadgeText;
        [SerializeField] private TMP_Text _accuracyValueText;
        [SerializeField] private TMP_Text _headshotRateText;
        [SerializeField] private TMP_Text _dpsValueText;
        [SerializeField] private TMP_Text _shotsSummaryText;
        [SerializeField] private TMP_Text _lastDamageText;
        [SerializeField] private TMP_Text _shortcutHintText;

        [Header("统计与提示状态")]
        [SerializeField] private Color _pausedColor = PvpDarkGlassTheme.AccentAmber;
        [SerializeField] private Color _movingColor = PvpDarkGlassTheme.AccentCyan;
        [SerializeField] private Color _emptyDamageColor = PvpDarkGlassTheme.TextMuted;
        [SerializeField] private Color _bodyColor = PvpDarkGlassTheme.TextPrimary;
        [SerializeField] private Color _headshotColor = PvpDarkGlassTheme.AccentGold;
        [SerializeField] private Color _nearArmoryColor = PvpDarkGlassTheme.AccentGold;
        [SerializeField] private string _nearArmoryHint = "[H] 靠近武器整备台 · 按 H 自由切换枪械与配件";

        private const int TEXT_CAPACITY = 64;
        private readonly StringBuilder _builder = new StringBuilder(TEXT_CAPACITY);
        private string _defaultHint;
        private Color _defaultHintColor;
        private int _cachedAcc = -1;
        private int _cachedHsRate = -1;
        private int _cachedDps = -1;
        private int _cachedShotsHash = int.MinValue;
        private int _cachedLastDmgHash = int.MinValue;
        private int _cachedSpeedIdx = -1;
        private int _cachedNearArmory = -1;

        private FPS.Contracts.DisplayLabels _labels;

        private void Awake()
        {
            _labels = ClientContentEvents.Labels;
            bool hasValues = _accuracyValueText != null && _headshotRateText != null && _dpsValueText != null;
            bool hasDetails = _shotsSummaryText != null && _lastDamageText != null && _speedBadgeText != null;
            if (!hasValues || !hasDetails || _cardCanvasGroup == null || _shortcutHintText == null)
            {
                Debug.LogError($"[{name}] 检查统计卡 _cardCanvasGroup、_accuracyValueText、_headshotRateText、" +
                    "_dpsValueText、_shotsSummaryText、_lastDamageText、_speedBadgeText 和 _shortcutHintText 引用。", this);
                enabled = false;
                return;
            }
            _defaultHint = _shortcutHintText.text;
            _defaultHintColor = _shortcutHintText.color;
        }

        /// <summary>切换全屏设置或换枪面板展开时的左上角数据卡片隐藏压制状态，由靶场组合根每帧同步。</summary>
        public void SetOverlaySuppressed(bool isSuppressed)
        {
            float targetAlpha = isSuppressed ? 0f : 1f;
            if (!Mathf.Approximately(_cardCanvasGroup.alpha, targetAlpha))
                _cardCanvasGroup.alpha = targetAlpha;
        }

        /// <summary>根据最新统计快照增量更新变化文本字段，数值未变时零字符串分配，由靶场组合根调用。</summary>
        public void Refresh(in TrainingStatsSnapshot snapshot)
        {
            UpdateKpiNumbers(in snapshot);
            UpdateShotsAndLastHit(in snapshot);
            UpdateSpeedAndHint(in snapshot);
        }

        private void UpdateKpiNumbers(in TrainingStatsSnapshot snapshot)
        {
            int roundedAcc = Mathf.RoundToInt(snapshot.AccuracyPercent);
            if (roundedAcc != _cachedAcc)
            {
                _cachedAcc = roundedAcc;
                _accuracyValueText.SetText(TrainingHudTextFormatter.FormatPercent(_builder, roundedAcc));
            }

            int roundedHs = Mathf.RoundToInt(snapshot.HeadshotPercent);
            if (roundedHs != _cachedHsRate)
            {
                _cachedHsRate = roundedHs;
                _headshotRateText.SetText(TrainingHudTextFormatter.FormatPercent(_builder, roundedHs));
            }

            int roundedDps = Mathf.RoundToInt(snapshot.CurrentDps);
            if (roundedDps != _cachedDps)
            {
                _cachedDps = roundedDps;
                _dpsValueText.SetText(TrainingHudTextFormatter.FormatInt(_builder, roundedDps));
            }
        }

        private void UpdateShotsAndLastHit(in TrainingStatsSnapshot snapshot)
        {
            int shotsHash = (snapshot.TotalShots * 397) ^ (snapshot.TotalHits * 31) ^ snapshot.HeadshotHits;
            if (shotsHash != _cachedShotsHash)
            {
                _cachedShotsHash = shotsHash;
                _shotsSummaryText.SetText(TrainingHudTextFormatter.FormatShotsSummary(
                    _builder, snapshot.TotalHits, snapshot.TotalShots, snapshot.HeadshotHits, _labels));
            }

            int roundedDmg = Mathf.RoundToInt(snapshot.LastDamage);
            int dmgHash = (roundedDmg << 1) | (snapshot.IsLastHeadshot ? 1 : 0);
            if (dmgHash != _cachedLastDmgHash)
            {
                _cachedLastDmgHash = dmgHash;
                _lastDamageText.SetText(TrainingHudTextFormatter.FormatLastDamage(_builder, roundedDmg, snapshot.IsLastHeadshot, _labels));
                _lastDamageText.color = roundedDmg <= 0 ? _emptyDamageColor : snapshot.IsLastHeadshot ? _headshotColor : _bodyColor;
            }
        }

        private void UpdateSpeedAndHint(in TrainingStatsSnapshot snapshot)
        {
            if (snapshot.SpeedPresetIndex != _cachedSpeedIdx)
            {
                _cachedSpeedIdx = snapshot.SpeedPresetIndex;
                _speedBadgeText.SetText(TrainingHudTextFormatter.FormatSpeedBadge(_builder, snapshot.SpeedPresetIndex, _labels));
                _speedBadgeText.color = snapshot.SpeedPresetIndex == 0 ? _pausedColor : _movingColor;
            }

            int nearFlag = snapshot.IsNearArmory ? 1 : 0;
            if (nearFlag == _cachedNearArmory) return;
            _cachedNearArmory = nearFlag;
            _shortcutHintText.text = snapshot.IsNearArmory ? _nearArmoryHint : _defaultHint;
            _shortcutHintText.color = snapshot.IsNearArmory ? _nearArmoryColor : _defaultHintColor;
        }
    }
}

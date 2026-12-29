using System;
using System.Text;
using FPS.Settings;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>单条右上角击杀播报行 UI 节点序列化绑定结构（Data引用包）。</summary>
[Serializable]
public struct PvpKillFeedRowRefs
{
    public GameObject Root;
    public CanvasGroup Group;
    public UnityEngine.UI.Image RightAccentBar;
    public TMP_Text KillerNameText;
    public TMP_Text WeaponTagText;
    public TMP_Text VictimNameText;
}

/// <summary>右上角深色毛玻璃击杀播报视图（View层）：对象池复用最多5条击杀记录，4.5秒常亮后平滑渐隐。</summary>
[DisallowMultipleComponent]
public sealed class PvpKillFeedHudView : MonoBehaviour
{
    private const float DISPLAY_DURATION_SECONDS = 4.5f;
    private const float FADE_DURATION_SECONDS = 0.5f;

    [SerializeField] private PvpKillFeedRowRefs[] _rows = Array.Empty<PvpKillFeedRowRefs>();

    private readonly StringBuilder _tagBuilder = new StringBuilder(32);
    private float[] _spawnTimes = Array.Empty<float>();
    private bool[] _slotActive = Array.Empty<bool>();
    private int _nextSlotIndex;

    private void Awake()
    {
        if (_rows == null || _rows.Length == 0)
        {
            Debug.LogError("[PvpHud] PvpKillFeedHudView 未绑定任何击杀播报槽位: " + name, this);
            return;
        }
        _spawnTimes = new float[_rows.Length];
        _slotActive = new bool[_rows.Length];
        ClearAllRows();
    }

    private void OnEnable()
    {
        PvpMatchEventBus.KillFeedReceived += HandleKillFeedReceived;
    }

    private void OnDisable()
    {
        PvpMatchEventBus.KillFeedReceived -= HandleKillFeedReceived;
        ClearAllRows();
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        for (int i = 0; i < _rows.Length; i++)
        {
            if (!_slotActive[i]) continue;
            StepRowLifetime(i, now);
        }
    }

    private void StepRowLifetime(int index, float now)
    {
        float elapsed = now - _spawnTimes[index];
        float totalLife = DISPLAY_DURATION_SECONDS + FADE_DURATION_SECONDS;
        if (elapsed >= totalLife)
        {
            _slotActive[index] = false;
            if (_rows[index].Root != null) _rows[index].Root.SetActive(false);
            return;
        }
        float alpha = elapsed <= DISPLAY_DURATION_SECONDS
            ? 1f
            : Mathf.Clamp01(1f - (elapsed - DISPLAY_DURATION_SECONDS) / FADE_DURATION_SECONDS);
        if (_rows[index].Group != null && !Mathf.Approximately(_rows[index].Group.alpha, alpha))
            _rows[index].Group.alpha = alpha;
    }

    private void HandleKillFeedReceived(PvpKillFeedEvent evt)
    {
        if (_rows == null || _rows.Length == 0) return;
        int slot = _nextSlotIndex;
        _nextSlotIndex = (_nextSlotIndex + 1) % _rows.Length;

        ulong localId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : ulong.MaxValue;
        bool anonSelf = GameSettingsService.Current != null && GameSettingsService.Current.priv_anonSelf;
        PopulateRow(ref _rows[slot], in evt, localId, anonSelf);

        _spawnTimes[slot] = Time.unscaledTime;
        _slotActive[slot] = true;
        if (_rows[slot].Group != null) _rows[slot].Group.alpha = 1f;
        if (_rows[slot].Root != null)
        {
            _rows[slot].Root.SetActive(true);
            _rows[slot].Root.transform.SetAsLastSibling();
        }
    }

    private void PopulateRow(ref PvpKillFeedRowRefs row, in PvpKillFeedEvent evt, ulong localId, bool anonSelf)
    {
        bool killerIsSelf = evt.KillerClientId == localId;
        bool victimIsSelf = evt.VictimClientId == localId;
        LobbyTeam killerTeam = (LobbyTeam)evt.KillerTeam;
        LobbyTeam victimTeam = (LobbyTeam)evt.VictimTeam;

        if (row.KillerNameText != null)
        {
            row.KillerNameText.text = PvpHudFormattingLogic.ResolveDisplayName(evt.KillerClientId, evt.KillerName.ToString(), killerIsSelf, anonSelf);
            row.KillerNameText.color = killerTeam == LobbyTeam.Blue ? PvpDarkGlassTheme.TextBlueTeam : PvpDarkGlassTheme.TextRedTeam;
        }
        if (row.VictimNameText != null)
        {
            row.VictimNameText.text = PvpHudFormattingLogic.ResolveDisplayName(evt.VictimClientId, evt.VictimName.ToString(), victimIsSelf, anonSelf);
            row.VictimNameText.color = victimTeam == LobbyTeam.Blue ? PvpDarkGlassTheme.TextBlueTeam : PvpDarkGlassTheme.TextRedTeam;
        }
        if (row.WeaponTagText != null)
        {
            _tagBuilder.Clear().Append(WeaponLoadoutRules.WeaponName(evt.WeaponId));
            if (evt.IsHeadshot) _tagBuilder.Append(ClientContentEvents.Labels.HeadshotTag);
            row.WeaponTagText.text = _tagBuilder.ToString();
            row.WeaponTagText.color = evt.IsHeadshot ? PvpDarkGlassTheme.AccentGold : PvpDarkGlassTheme.TextPrimary;
        }
        if (row.RightAccentBar != null)
        {
            row.RightAccentBar.color = (killerIsSelf || victimIsSelf)
                ? PvpDarkGlassTheme.AccentGold
                : (killerTeam == LobbyTeam.Blue ? PvpDarkGlassTheme.AccentCyan : PvpDarkGlassTheme.AccentRed);
        }
    }

    private void ClearAllRows()
    {
        if (_rows == null) return;
        for (int i = 0; i < _rows.Length; i++)
        {
            if (i < _slotActive.Length) _slotActive[i] = false;
            if (_rows[i].Root != null) _rows[i].Root.SetActive(false);
        }
    }
}

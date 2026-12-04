using System.Collections.Generic;
using FPS.Settings;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>局内聊天消息对象池与触发键采样辅助器，隔离滚动列表行复用与 InputAction 重绑细节。</summary>
internal sealed class PvpChatLinePoolAndInputHelper
{
    private readonly InputAction _openChatAction = new InputAction("HudOpenChat", InputActionType.Button);
    private readonly List<TMP_Text> _activeLines = new List<TMP_Text>(PvpMatchChatLogic.MAX_HISTORY_COUNT);
    private string _boundChatPath = "<Keyboard>/enter";
    private int _nextPoolIndex;

    public string BoundChatPath => _boundChatPath;

    public PvpChatLinePoolAndInputHelper()
    {
        _openChatAction.AddBinding("<Keyboard>/enter");
    }

    public void SetEnabled(bool isEnabled)
    {
        if (isEnabled) _openChatAction.Enable();
        else _openChatAction.Disable();
    }

    public void Dispose() => _openChatAction.Dispose();

    public void ApplyBinding(string path)
    {
        _boundChatPath = string.IsNullOrEmpty(path) ? "<Keyboard>/enter" : path;
        string overridePath = SettingsBindingRules.IsScrollBinding(_boundChatPath) ? string.Empty : _boundChatPath;
        _openChatAction.ApplyBindingOverride(0, overridePath);
    }

    public bool WasOpenTriggeredThisFrame()
    {
        if (SettingsBindingRules.IsScrollBinding(_boundChatPath))
            return Mouse.current != null && SettingsBindingRules.IsScrollTriggered(_boundChatPath, Mouse.current.scroll.ReadValue().y);
        if (_openChatAction.WasPressedThisFrame())
            return true;
        return _boundChatPath == "<Keyboard>/enter" && Keyboard.current != null && Keyboard.current.numpadEnterKey.wasPressedThisFrame;
    }

    public void AppendToPool(string formattedLine, TMP_Text[] pool, RectTransform contentRect, ScrollRect scrollRect)
    {
        if (string.IsNullOrEmpty(formattedLine) || pool == null || pool.Length == 0) return;
        TMP_Text item = AcquireSlot(pool);
        item.text = formattedLine;
        if (!item.gameObject.activeSelf) item.gameObject.SetActive(true);
        item.transform.SetAsLastSibling();
        if (contentRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        if (scrollRect != null) scrollRect.verticalNormalizedPosition = 0f;
    }

    public static PvpChatFilterContext ResolveLocalContext(PvpPlayerRegistry registry)
    {
        ulong localId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0UL;
        LobbyTeam localTeam = LobbyTeam.Blue;
        PvpPlayerRegistry reg = registry ?? (LobbyManager.Instance != null ? LobbyManager.Instance.Players : null);
        if (reg != null && reg.TryGetLocalPlayer(out PvpPlayerCombat localCombat) && localCombat != null)
            localTeam = localCombat.Team;
        else if (LobbyManager.Instance?.CurrentLobby != null)
            localTeam = LobbyManager.Instance.CurrentLobby.GetPlayerTeam(localId);
        return new PvpChatFilterContext(localId, localTeam, GameSettingsService.Current);
    }

    private TMP_Text AcquireSlot(TMP_Text[] pool)
    {
        if (_activeLines.Count < pool.Length)
        {
            TMP_Text fresh = pool[_activeLines.Count];
            _activeLines.Add(fresh);
            return fresh;
        }
        TMP_Text recycled = pool[_nextPoolIndex];
        _nextPoolIndex = (_nextPoolIndex + 1) % pool.Length;
        return recycled;
    }
}

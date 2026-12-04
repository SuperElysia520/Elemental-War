using System;
using FPS.Settings;
using UnityEngine;

namespace FPS.UI
{
    /// <summary>封装大厅向设置会话桥接器注入的依赖与回调（满足规则 §2 参数数量约束）。</summary>
    internal struct LobbySettingsSessionContext
    {
        public LobbyUIRoot view;
        public AccountClient account;
        public PartyLobbyClient party;
        public LobbyManager lobby;
        public Action beginReturnToLogin;
        public Action closeSettingsPage;
    }

    /// <summary>桥接设置面板“隐私与账号”页发起的注销切换账号、退出游戏与黑名单跳转请求。</summary>
    internal sealed class LobbySettingsSessionBridge : IDisposable
    {
        private readonly LobbySettingsSessionContext _ctx;

        public LobbySettingsSessionBridge(LobbySettingsSessionContext context)
        {
            _ctx = context;
            BindAll(true);
        }

        public void Dispose() => BindAll(false);

        private void BindAll(bool shouldSubscribe)
        {
            if (_ctx.view == null || _ctx.view.pages == null) return;
            for (int i = 0; i < _ctx.view.pages.Length; i++)
            {
                if (!(_ctx.view.pages[i] is SettingsPanelView settings)) continue;
                if (shouldSubscribe)
                {
                    settings.SwitchAccountRequested += HandleSwitchAccount;
                    settings.QuitGameRequested += HandleQuitGame;
                    settings.OpenBlockedListRequested += HandleOpenBlockedList;
                }
                else
                {
                    settings.SwitchAccountRequested -= HandleSwitchAccount;
                    settings.QuitGameRequested -= HandleQuitGame;
                    settings.OpenBlockedListRequested -= HandleOpenBlockedList;
                }
            }
        }

        private void HandleSwitchAccount()
        {
            _ctx.beginReturnToLogin?.Invoke();
            if (_ctx.party != null && _ctx.party.Party != null) _ctx.party.Leave(null);
            _ctx.lobby?.LeaveRoom();
            if (_ctx.account == null)
            {
                LoginSceneBootstrap.ReturnToLogin("已退出当前账号，请登录其他账号。");
                return;
            }
            _ctx.account.Logout((_, __) => LoginSceneBootstrap.ReturnToLogin("已退出当前账号，请登录其他账号。"));
        }

        private void HandleQuitGame()
        {
            if (_ctx.party != null && _ctx.party.Party != null) _ctx.party.Leave(null);
            _ctx.lobby?.LeaveRoom();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void HandleOpenBlockedList()
        {
            _ctx.closeSettingsPage?.Invoke();
            _ctx.view?.Social?.OpenBlocked();
        }
    }
}

using System;
using UnityEngine;

namespace FPS.UI
{
    /// <summary>大厅匹配状态栏协调器：由组合根注入依赖，连接队伍服务、大厅导航与状态栏 View/Logic。</summary>
    public sealed class LobbyMatchBannerCoordinator : IDisposable
    {
        private readonly LobbyMatchBannerView _bannerView;
        private readonly LobbyMatchBannerLogic _logic;
        private readonly PartyLobbyClient _partyClient;
        private readonly LobbyController _lobbyController;
        private readonly Func<float, int> _cachedElapsedSampler;
        private Func<bool> _socialOpenReader;
        private bool _isSocialOpen;
        private bool _isDisposed;

        /// <summary>在组合根 LobbyUIRoot 初始化阶段构造协调器并注入全部依赖（参数 ≤ 4 个）。</summary>
        public LobbyMatchBannerCoordinator(
            LobbyMatchBannerView bannerView,
            LobbyMatchBannerLogic logic,
            PartyLobbyClient partyClient,
            LobbyController lobbyController)
        {
            _bannerView = bannerView ?? throw new ArgumentNullException(nameof(bannerView));
            _logic = logic ?? throw new ArgumentNullException(nameof(logic));
            _partyClient = partyClient ?? throw new ArgumentNullException(nameof(partyClient));
            _lobbyController = lobbyController ?? throw new ArgumentNullException(nameof(lobbyController));
            _cachedElapsedSampler = _logic.SampleElapsedSeconds;
        }

        /// <summary>绑定队伍、导航与按钮事件并立即完成首次渲染，由组合根在控制器就绪后调用。</summary>
        public void Initialize(Func<bool> socialOpenReader)
        {
            if (_isDisposed) return;
            _socialOpenReader = socialOpenReader;
            _isSocialOpen = _socialOpenReader != null && _socialOpenReader();
            _bannerView.BindElapsedSampler(_cachedElapsedSampler);
            _bannerView.HomeRequested += HandleHomeRequested;
            _bannerView.CancelRequested += HandleCancelRequested;
            _partyClient.Changed += HandleStateChanged;
            _lobbyController.Model.Changed += HandleStateChanged;
            Refresh();
        }

        /// <summary>同步好友/聊天悬浮层开关状态并刷新左侧主页按钮可点击态，由组合根在可见性变化时调用。</summary>
        public void NotifySocialVisibility(bool isSocialOpen)
        {
            if (_isDisposed || _isSocialOpen == isSocialOpen) return;
            _isSocialOpen = isSocialOpen;
            Refresh();
        }

        /// <summary>重新采集当前队伍排队快照与页面状态并推送给顶栏视图，由事件监听或外部刷新调用。</summary>
        public void Refresh()
        {
            if (_isDisposed) return;
            if (_socialOpenReader != null)
            {
                _isSocialOpen = _socialOpenReader();
            }
            PartyData party = _partyClient.Party;
            LobbyMatchBannerInput input = new LobbyMatchBannerInput
            {
                PartyId = party != null ? party.id : null,
                PartyState = party != null ? party.state : null,
                QueuedAtUnixSeconds = party != null ? party.queuedAtUnixSeconds : 0,
                ServerUnixSeconds = _partyClient.LastServerUnixSeconds,
                EstimatedWaitSeconds = party != null ? party.estimatedWaitSeconds : 0,
                SyncedUnscaledTime = _partyClient.LastStateSyncedUnscaledTime,
                CurrentUnscaledTime = Time.unscaledTime,
                IsOnHomePage = _lobbyController.Model.Page == LobbyPage.Home,
                IsSocialOpen = _isSocialOpen,
                IsPartyBusy = _partyClient.IsBusy,
                IsModalOpen = _lobbyController.IsModalOpen
            };

            LobbyMatchBannerPresentation presentation = _logic.Evaluate(in input);
            _bannerView.Render(in presentation);
        }

        /// <summary>成对解绑全部事件订阅并重置计时锚点，由组合根在销毁时调用。</summary>
        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _bannerView.HomeRequested -= HandleHomeRequested;
            _bannerView.CancelRequested -= HandleCancelRequested;
            _bannerView.BindElapsedSampler(null);
            _partyClient.Changed -= HandleStateChanged;
            _lobbyController.Model.Changed -= HandleStateChanged;
            _socialOpenReader = null;
            _logic.ResetQueueAnchor();
        }

        private void HandleStateChanged()
        {
            Refresh();
        }

        private void HandleHomeRequested()
        {
            if (_isDisposed || _lobbyController.IsModalOpen) return;
            _lobbyController.NavigateHomeFromBanner();
            Refresh();
        }

        private void HandleCancelRequested()
        {
            if (_isDisposed || _partyClient.IsBusy || _lobbyController.IsModalOpen) return;
            PartyData party = _partyClient.Party;
            if (party == null || party.state != LobbyMatchBannerConstants.STATE_MATCHING) return;

            if (_partyClient.IsOwner)
            {
                _partyClient.CancelMatching();
                return;
            }

            _partyClient.CancelReady();
        }
    }
}

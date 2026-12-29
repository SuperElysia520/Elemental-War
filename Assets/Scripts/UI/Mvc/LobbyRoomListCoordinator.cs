using System;

namespace FPS.UI
{
    /// <summary>房间列表协调器上下文参数封装，保证构造函数参数不超过 4 个。</summary>
    internal struct LobbyRoomListContext
    {
        public LobbyUIRoot RootView;
        public AccountClient Account;
        public PartyLobbyClient PartyClient;
        public LobbyModel Model;
        public Func<bool> IsModalOpen;
        public Action RefreshLobby;
        public Action<string> ShowModalMessage;
    }

    /// <summary>房间列表页与队伍网络客户端之间的交互协调器：处理公开加入、密码校验加入、参数建房与延迟快照投递。</summary>
    internal sealed class LobbyRoomListCoordinator : IDisposable
    {
        private readonly LobbyRoomListContext _context;
        private bool _isDisposed;

        private RoomListView View => _context.RootView != null ? _context.RootView.roomsView : null;

        public LobbyRoomListCoordinator(in LobbyRoomListContext context)
        {
            _context = context;
        }

        /// <summary>订阅房间列表视图的加房、密码加房、建房与提示事件，由 LobbyController 初始化时调用。</summary>
        public void Initialize()
        {
            if (View == null) return;
            View.JoinRequested += HandlePublicJoinRequested;
            View.PasswordJoinRequested += HandlePasswordJoinRequested;
            View.CreateRoomRequested += HandleCreateRoomRequested;
            View.FeedbackMessageRequested += HandleFeedbackMessageRequested;
        }

        /// <summary>退订房间列表视图全部事件，由 LobbyController 销毁时调用。</summary>
        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            if (View == null) return;
            View.JoinRequested -= HandlePublicJoinRequested;
            View.PasswordJoinRequested -= HandlePasswordJoinRequested;
            View.CreateRoomRequested -= HandleCreateRoomRequested;
            View.FeedbackMessageRequested -= HandleFeedbackMessageRequested;
        }

        /// <summary>处理房间列表页下的 Esc 返回动作，若子弹窗处于打开状态则优先收起弹窗。</summary>
        public bool TryHandleBack() => View != null && View.TryCloseActiveModal();

        /// <summary>向房间列表视图推送最新房间数组、头像目录、可加入状态与实测延迟快照，由大厅刷新流程调用。</summary>
        public void Render(bool isInteractionBlocked)
        {
            if (_isDisposed || View == null) return;
            PlayerProfileData profile = _context.Account != null ? _context.Account.Profile : null;
            var snapshot = new RoomListRenderSnapshot
            {
                Rooms = _context.PartyClient != null ? _context.PartyClient.Rooms : new PartyData[0],
                AvatarCatalog = _context.RootView.avatars,
                CanJoinRooms = !isInteractionBlocked && _context.PartyClient != null && _context.PartyClient.Party == null,
                PingMilliseconds = _context.PartyClient != null ? _context.PartyClient.LastPingMilliseconds : 0,
                DefaultOwnerName = profile != null ? profile.DisplayName : string.Empty
            };
            View.RenderRoomSnapshot(in snapshot);
        }

        private bool CanExecuteRoomRequest()
        {
            if (_isDisposed || _context.Model.Page != LobbyPage.Rooms) return false;
            if (_context.IsModalOpen != null && _context.IsModalOpen()) return false;
            if (_context.Account.IsBusy || _context.PartyClient.IsBusy || _context.Model.IsBusy) return false;
            return _context.PartyClient.Party == null;
        }

        private void HandlePublicJoinRequested(string partyId)
        {
            if (!CanExecuteRoomRequest() || string.IsNullOrEmpty(partyId)) return;
            _context.PartyClient.Join(partyId);
        }

        private void HandlePasswordJoinRequested(PartyRoomJoinIntent intent)
        {
            if (!CanExecuteRoomRequest() || string.IsNullOrEmpty(intent.PartyId)) return;
            _context.PartyClient.Join(intent.PartyId, intent.Password, isSuccess =>
            {
                if (_isDisposed) return;
                if (isSuccess) View?.CloseModals();
                else View?.ShowModalServerError(_context.PartyClient.Status);
                _context.RefreshLobby?.Invoke();
            });
        }

        private void HandleCreateRoomRequested(PartyRoomCreateOptions options)
        {
            if (!CanExecuteRoomRequest()) return;
            LobbyManager lobby = LobbyManager.Instance;
            if (lobby != null && (lobby.IsInLobby || lobby.IsConnecting))
            {
                View?.ShowModalServerError("请先离开当前自定义房间。");
                return;
            }
            _context.PartyClient.Create(options, isSuccess =>
            {
                if (_isDisposed) return;
                if (isSuccess && _context.PartyClient.Party != null)
                {
                    View?.CloseModals();
                    _context.Model.Reset(LobbyPage.Home);
                }
                else
                {
                    View?.ShowModalServerError(_context.PartyClient.Status);
                }
                _context.RefreshLobby?.Invoke();
            });
        }

        private void HandleFeedbackMessageRequested(string message)
        {
            if (_isDisposed || string.IsNullOrEmpty(message)) return;
            _context.ShowModalMessage?.Invoke(message);
        }
    }
}

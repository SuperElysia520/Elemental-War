using System;
using UnityEngine;

namespace FPS.UI
{
    internal sealed class CustomRoomController : IDisposable
    {
        private const float NOTICE_SECONDS = 4f;
        private readonly LobbyUIRoot _host;
        private readonly LobbyManager _lobby;
        private readonly LobbyModel _model;
        private CustomRoomView View => _host.customRoomView;
        private LobbyState _room;
        private bool _isVisible, _isDisposed;
        private string _lastStatus;
        private float _noticeUntil;
        private AccountClient _account;
        private readonly RoomPanelBindings _panels;
        private ulong Local => _room.NetworkManager.LocalClientId;
        private readonly RoomBrowserController _browser;

        internal CustomRoomController(LobbyUIRoot view, LobbyManager lobby, LobbyModel model, RoomBrowserController browser)
        {
            _host = view;
            _panels = view.customRoomView.Panels;
            _lobby = lobby;
            _model = model;
            _browser = browser;
        }

        internal void Initialize(AccountClient account)
        {
            _account = account;
            View.transform.SetParent(_host.transform, false);
            _lobby.Discovery.OnRoomsChanged += Render;
            View.ToolSelected += HandleTool;
            View.SeatSelected += ShowMember;
        }

        private void HandleTool(RoomTool tool)
        {
            switch (tool)
            {
                case RoomTool.Search: Render(); break;
                case RoomTool.Copy:
                    GUIUtility.systemCopyBuffer = _room.RoomCode.Value.ToString();
                    _lobby.DisplayServerStartGameResult(ClientContentEvents.Labels.RoomCopied);
                    break;
                case RoomTool.Invite:
                    var social = _host.Social;
                    _panels.Invite.Show(social.RoomInvites, _host.avatars, social.SendRoomInvite);
                    social.RefreshFriends();
                    break;
                case RoomTool.Shuffle: _panels.Confirm.Show(ClientContentEvents.Labels.ShuffleRoom, Shuffle); break;
                case RoomTool.Settings: _panels.Settings.Show(_room.GetRoomName(), _room.Rules.Value, SaveRules, ConfirmDissolve); break;
                case RoomTool.Waiting:
                    _panels.Waiting.Show(_room.GetPlayers(), _room.IsRoomOwner(Local) ? Local : (ulong?)null, _host.avatars, ShowMember);
                    break;
            }
        }

        private void Shuffle() => _room.ShuffleTeamsServerRpc();
        private void ConfirmDissolve() => _panels.Confirm.Show(ClientContentEvents.Labels.DissolveRoom, Dissolve);
        private void Dissolve() => _room.DissolveRoomServerRpc();

        private void ShowMember(ulong other)
        {
            int index = LobbyRosterQueries.FindPlayerIndex(_room.PvpPlayers, other);
            if (index < 0) return;
            var target = _room.PvpPlayers[index];
            var mine = _room.GetPlayerTeam(Local);
            bool canManage = _room.IsRoomOwner(Local);
            bool canSwap = mine != LobbyTeam.None && target.Team != LobbyTeam.None && mine != target.Team;
            if (!canSwap && !canManage) return;
            string nickname = target.PlayerName.ToString();
            _panels.Member.Show(nickname, canSwap, canManage, Select);
            void Select(RoomMemberAction action)
            {
                if (action == RoomMemberAction.Swap) { Send(); return; }
                string question = string.Format(action == RoomMemberAction.Transfer ? ClientContentEvents.Labels.Transfer : ClientContentEvents.Labels.Kick, nickname);
                _panels.Confirm.Show(question, Send);
                void Send() => _room.MemberActionServerRpc(action, other);
            }
        }

        internal void Open()
        {
            _model.Status = "";
            View.Filter.SetTextWithoutNotify("");
        }

        internal void SetVisible(bool value)
        {
            if (_isVisible == value) return;
            _isVisible = value;
            if (!value) _lobby.StopDedicatedPvpRoomDiscovery();
            else if (!_lobby.IsInLobby && !_lobby.IsConnecting) _browser.RefreshRooms();
        }

        internal void Execute(LobbyAction action)
        {
            if (!_isVisible || _isDisposed || _model.IsBusy) return;
            switch (action)
            {
                case LobbyAction.RefreshCustomRooms: _browser.RefreshRooms(); break;
                case LobbyAction.CreateRoom:
                    if (!_lobby.IsInLobby && !_lobby.IsConnecting)
                        _panels.Settings.Show(_account.Profile.DisplayName + ClientContentEvents.Labels.PracticeSuffix, CustomRoomRules.Default, _browser.CreateRoom);
                    break;
                case LobbyAction.StartRoom:
                    if (!_lobby.TryStartGame(out string reason)) _lobby.DisplayServerStartGameResult(reason);
                    break;
                case LobbyAction.LeaveRoom: _lobby.LeaveRoom(); break;
                case LobbyAction.SelectRed: _lobby.SelectTeam(LobbyTeam.Red); break;
                case LobbyAction.SelectBlue: _lobby.SelectTeam(LobbyTeam.Blue); break;
            }
        }

        private void SaveRules(RoomSettingsInput form)
        {
            if (string.IsNullOrEmpty(form.Password)) { _room.SaveRoomServerRpc(form.Title, form.Rules, ""); return; }
            var request = new RoomTicketRequest { code = _room.RoomCode.Value, password = form.Password };
            _account.RequestRoomTicket(request, UpdatePassword);
            void UpdatePassword(string ticket, string error)
            {
                if (_isDisposed || _room == null) return;
                if (string.IsNullOrEmpty(ticket)) _lobby.DisplayServerStartGameResult(error);
                else _room.SaveRoomServerRpc(form.Title, form.Rules, ticket);
            }
        }

        private void OnSwapOffer(ulong sender, string name)
        {
            if (!_isVisible || _host.Social.IsOpen || _host.Controller.IsModalOpen || View.HasPopup)
            { _room.MemberActionServerRpc(RoomMemberAction.Decline, sender); return; }
            _panels.Confirm.Show(name + ClientContentEvents.Labels.SwapOffer, Accept, Decline);
            void Accept() => _room.MemberActionServerRpc(RoomMemberAction.Accept, sender);
            void Decline() => _room.MemberActionServerRpc(RoomMemberAction.Decline, sender);
        }

        private void UpdateRoom()
        {
            if (_room != null) _room.SwapOffered -= OnSwapOffer;
            PvpMatchEventBus.ChatMessageReceived -= _panels.ReceiveChat;
            _panels.ResetRoom();
            _host.Social.RoomInvites.SetRoom(0, null, false);
            _room = _lobby.CurrentLobby;
            _lastStatus = _lobby.ConnectionStatus;
            _noticeUntil = 0;
            if (_room != null)
            {
                _room.SwapOffered += OnSwapOffer;
                PvpMatchEventBus.ChatMessageReceived += _panels.ReceiveChat;
            }
        }

        internal void Render()
        {
            if (_isDisposed || !_isVisible) return;
            if (!ReferenceEquals(_room, _lobby.CurrentLobby)) UpdateRoom();
            if (_room == null) { _browser.ShowList(); return; }
            _browser.IsConnecting = true;
            if (_lastStatus != _lobby.ConnectionStatus)
            {
                _lastStatus = _lobby.ConnectionStatus;
                _noticeUntil = Time.unscaledTime + NOTICE_SECONDS;
            }
            var display = new RoomDisplay
            {
                Title = _room.GetRoomName(), Code = _room.RoomCode.Value, Rules = _room.Rules.Value,
                Players = _room.GetPlayers(), Local = Local, Owner = _room.RoomOwnerClientId.Value,
                IsLocked = !_room.RoomOpen || _lobby.IsLocalPvpProfileSyncInProgress, HasResult = _room.HasResult.Value,
                Message = Time.unscaledTime < _noticeUntil ? _lastStatus : "", Pings = _room.RoomPings, Avatars = _host.avatars
            };
            _host.Social.RoomInvites.SetRoom(display.Code, display.Players, display.CanInvite);
            View.RenderRoom(display);
        }

        internal void JoinByCode(int code, string inviter) => _browser.JoinByCode(code, inviter);
        internal void Close()
        {
            if (_lobby.IsInLobby || _lobby.IsConnecting) _lobby.LeaveRoom();
            SetVisible(false);
        }

        /// <summary>大厅销毁时由大厅控制器释放房间订阅并停止发现。</summary>
        public void Dispose()
        {
            _isDisposed = true;
            View.ToolSelected -= HandleTool;
            View.SeatSelected -= ShowMember;
            _lobby.Discovery.OnRoomsChanged -= Render;
            if (_room != null) _room.SwapOffered -= OnSwapOffer;
            PvpMatchEventBus.ChatMessageReceived -= _panels.ReceiveChat;
            if (_lobby != null && _isVisible) _lobby.StopDedicatedPvpRoomDiscovery();
        }
    }
}

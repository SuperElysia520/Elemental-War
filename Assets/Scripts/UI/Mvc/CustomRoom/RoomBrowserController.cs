using System;
using System.Collections;
using UnityEngine;

namespace FPS.UI
{
    // 大厅展示层负责房间发现、列表选择和连接期间的状态反馈。
    internal sealed class RoomBrowserController
    {
        private const float DISCOVERY_SECONDS = 2f;
        private readonly LobbyUIRoot _host;
        private readonly LobbyManager _lobby;
        private readonly LobbyModel _model;
        private readonly Action _refresh;
        private readonly Action<LanDiscovery.RoomEntry> _join;
        private CustomRoomView View => _host.customRoomView;
        internal bool IsConnecting { get; set; }

        internal RoomBrowserController(LobbyUIRoot host, LobbyManager lobby, LobbyModel model, Action refresh)
        {
            _host = host;
            _lobby = lobby;
            _model = model;
            _refresh = refresh;
            _join = Join;
        }

        internal void RefreshRooms()
        {
            _model.Status = _lobby.StartDedicatedPvpRoomDiscovery(out string message) ? ClientContentEvents.Labels.Instructions : message;
        }

        internal void ShowList()
        {
            if (IsConnecting && !_lobby.IsConnecting && !_lobby.IsInLobby)
            {
                IsConnecting = false;
                RefreshRooms();
                _model.Status = _lobby.ConnectionStatus;
            }
            IsConnecting = _lobby.IsConnecting || _lobby.IsInLobby;
            View.ShowBrowser(IsConnecting ? _lobby.ConnectionStatus : _model.Status);
            View.Panels.List.Show(_lobby.Discovery.Rooms, View.Filter.text.Trim(), _join);
            if (IsConnecting) View.SetInputEnabled(false);
        }

        internal void CreateRoom(RoomSettingsInput form) => _host.StartCoroutine(FindServer(0, null, form));

        internal void JoinByCode(int code, string inviter) =>
            _host.StartCoroutine(FindServer(code, inviter, default));

        private IEnumerator FindServer(int code, string inviter, RoomSettingsInput form)
        {
            _model.IsBusy = true;
            _lobby.RefreshDedicatedPvpRoomDiscovery();
            _refresh();
            float deadline = Time.unscaledTime + DISCOVERY_SECONDS;
            LanDiscovery.RoomEntry server = null;
            while (server == null && Time.unscaledTime < deadline)
            {
                if (code == 0) _lobby.Discovery.TryGetIdleDedicatedPvpServer(out server);
                else server = FindRoom(code);
                if (server == null) yield return null;
            }
            _model.IsBusy = false;
            if (server == null)
                _model.Status = code == 0 ? ClientContentEvents.Labels.Unavailable : ClientContentEvents.Labels.Gone;
            else
            {
                string message;
                if (code == 0) _lobby.TryCreateDedicatedPvpRoom(form.Title, server, out message, form.Rules, form.Password);
                else _lobby.TryJoinDedicatedPvpRoom(server, out message, inviter: inviter);
                _model.Status = message;
            }
            _refresh();
        }

        private LanDiscovery.RoomEntry FindRoom(int code)
        {
            var rooms = _lobby.Discovery.Rooms;
            for (int i = 0; i < rooms.Count; i++)
                if (rooms[i].code == code) return rooms[i];
            return null;
        }

        private void Join(LanDiscovery.RoomEntry entry)
        {
            if (entry.rules.privacy == RoomPrivacy.Password) View.Panels.Password.Show(entry.code, Connect);
            else Connect(null);
            void Connect(string password)
            {
                _lobby.TryJoinDedicatedPvpRoom(entry, out string message, password);
                _model.Status = message;
                _refresh();
            }
        }
    }
}

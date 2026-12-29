using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>服务端连接握手审批管线：覆盖账号票据核验、专用服槽位预留与本地房主审批。</summary>
internal sealed class LobbyConnectionApprovalService
{
    public void HandleApprovalCheck(
        LobbyManager owner, LobbySessionStateStore state, Action refreshServerStatus,
        NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        if (request.ClientNetworkId == NetworkManager.ServerClientId)
        {
            response.Approved = true;
            response.CreatePlayerObject = false;
            return;
        }
        LobbyConnectionPayload payload = LobbyProtocolHelper.DecodePayload(request.Payload);
        if (state.IsDedicatedPvpServer)
        {
            BeginDedicatedTicketApproval(owner, state, refreshServerStatus, request.ClientNetworkId, payload, response);
            return;
        }
        LobbyConnectionApprovalRules.ApproveHostModeRequest(owner, state, request.ClientNetworkId, payload, response);
    }

    private void BeginDedicatedTicketApproval(
        LobbyManager owner, LobbySessionStateStore state, Action refreshServerStatus,
        ulong clientId, LobbyConnectionPayload payload, NetworkManager.ConnectionApprovalResponse response)
    {
        if (payload.protocolVersion != LanDiscovery.AccountProtocolVersion || string.IsNullOrEmpty(payload.gameTicket))
        {
            LobbyProtocolHelper.RejectConnection(response, "请使用支持 RifleGirl 账号系统的新版客户端并登录。");
            return;
        }
        response.Pending = true;
        state.AuthenticatingClients[clientId] = response;
        owner.StartCoroutine(AccountClient.RedeemServerTicket(payload.gameTicket, (profile, error) =>
            OnTicketRedeemed(owner, state, refreshServerStatus, clientId, payload, response, profile, error)));
    }

    private void OnTicketRedeemed(
        LobbyManager owner, LobbySessionStateStore state, Action refreshServerStatus,
        ulong clientId, LobbyConnectionPayload payload, NetworkManager.ConnectionApprovalResponse response,
        PlayerProfileData profile, string error)
    {
        if (owner == null || !state.AuthenticatingClients.ContainsKey(clientId)) return;
        if (profile == null || LobbyConnectionApprovalRules.IsAccountAlreadyConnected(state, profile.accountId))
        {
            string reason = ResolveProfileRejectionReason(profile, error);
            LobbyProtocolHelper.RejectConnection(response, reason);
            state.AuthenticatingClients.Remove(clientId);
            response.Pending = false;
            return;
        }
        payload.playerName = profile.DisplayName;
        payload.gameTicket = null;
        owner.StartCoroutine(ApproveDedicatedReservation(owner, state, refreshServerStatus, clientId, payload, response, profile));
    }

    private static string ResolveProfileRejectionReason(PlayerProfileData profile, string error)
    {
        if (profile != null) return "此账号已在当前房间中。";
        return string.IsNullOrEmpty(error) ? "账号验证失败，请重新登录。" : error;
    }

    private static IEnumerator ApproveDedicatedReservation(
        LobbyManager owner, LobbySessionStateStore state, Action refreshServerStatus,
        ulong clientId, LobbyConnectionPayload payload, NetworkManager.ConnectionApprovalResponse response,
        PlayerProfileData profile)
    {
        string reservation = null, error = null;
        yield return AccountClient.ReadSlotReservation(owner.GetGamePort(), (id, message) => { reservation = id; error = message; });
        if (!state.AuthenticatingClients.Remove(clientId)) yield break;

        bool matched = (LobbyConnectionOperation)payload.operation == LobbyConnectionOperation.JoinMatchedPvp;
        if (!string.IsNullOrEmpty(error))
            LobbyProtocolHelper.RejectConnection(response, error);
        else if (matched)
            LobbyConnectionApprovalRules.ApproveMatchedRequest(owner, state, refreshServerStatus, clientId, payload, response, profile, reservation);
        else if (!string.IsNullOrEmpty(reservation) || (state.CurrentLobby != null && state.CurrentLobby.IsMatchmaking))
            LobbyProtocolHelper.RejectConnection(response, "此服务器已分配给匹配对局，请选择其他空闲房间。");
        else
            LobbyConnectionApprovalRules.ApprovePublicDedicatedRequest(owner, state, refreshServerStatus, clientId, payload, response, profile.roomAccess);

        if (response.Approved)
        {
            if (LobbyConnectionApprovalRules.IsAccountAlreadyConnected(state, profile.accountId))
            {
                LobbyProtocolHelper.RejectConnection(response, "此账号已在当前房间中。");
                state.PendingConnections.Remove(clientId);
            }
            else state.ClientProfiles[clientId] = profile;
        }
        response.Pending = false;
    }
}

/// <summary>服务端公开房、组队匹配名单与本地房主连接准入校验规则集。</summary>
internal static class LobbyConnectionApprovalRules
{
    private const string ROOM_CHANGED = "房间已变更，请刷新列表。";
    private const string INVITER_LEFT = "邀请人已离开房间，邀请已失效。";
    private const string INVITE_REQUIRED = "该房间仅限受邀好友加入。";
    private const string WRONG_PASSWORD = "房间密码错误。";

    /// <summary>专用服在账号验票后审批自定义房间请求，成功时预留席位，失败时写入拒绝原因。</summary>
    public static void ApprovePublicDedicatedRequest(
        LobbyManager owner, LobbySessionStateStore state, Action refreshServerStatus,
        ulong clientId, LobbyConnectionPayload payload, NetworkManager.ConnectionApprovalResponse response, RoomAccessData access)
    {
        if (state.IsDedicatedRoomResetting || SceneManager.GetActiveScene().name != GameFlowScenes.MultiplayerLobby)
        { LobbyProtocolHelper.RejectConnection(response, "服务器正在切换场景，请稍后重试"); return; }
        if (!string.Equals(payload.clientVersion, Application.version, StringComparison.Ordinal))
        {
            string clientVer = string.IsNullOrWhiteSpace(payload.clientVersion) ? "未知/旧版" : payload.clientVersion;
            LobbyProtocolHelper.RejectConnection(response, "PVP版本不一致：客户端 " + clientVer + "，服务器 " + Application.version);
            return;
        }
        if ((LobbyGameMode)payload.gameMode != LobbyGameMode.PVP)
        { LobbyProtocolHelper.RejectConnection(response, "该服务器仅提供 PVP 房间"); return; }
        if (access == null)
        { LobbyProtocolHelper.RejectConnection(response, "缺少自定义房间凭证，请重新加入。"); return; }
        if ((LobbyConnectionOperation)payload.operation == LobbyConnectionOperation.CreateDedicatedPvp)
        {
            if (!payload.rules.Valid || (payload.rules.privacy == RoomPrivacy.Password && string.IsNullOrEmpty(access.passwordKey)))
            { LobbyProtocolHelper.RejectConnection(response, "请检查房间设置和密码。"); return; }
        }
        else if (state.CurrentLobby != null && !CanEnterRoom(state, access, out string reason))
        { LobbyProtocolHelper.RejectConnection(response, reason); return; }
        if (!ValidateDedicatedOperation(owner, state, refreshServerStatus, clientId, (LobbyConnectionOperation)payload.operation, response))
            return;

        response.Approved = true;
        response.CreatePlayerObject = false;
        state.PendingConnections[clientId] = payload;
    }

    private static bool CanEnterRoom(LobbySessionStateStore state, RoomAccessData access, out string reason)
    {
        var room = state.CurrentLobby;
        reason = null;
        if (access.code != room.RoomCode.Value)
            reason = ROOM_CHANGED;
        else if (!string.IsNullOrEmpty(access.inviter))
        {
            // 账号服已验证接受记录，专用服只认可此刻仍在本房间名单内的邀请人（含待选阵营）。
            foreach (var player in room.PvpPlayers)
                if (state.ClientProfiles.TryGetValue(player.ClientId, out var profile) && profile.accountId == access.inviter)
                    return true;
            reason = INVITER_LEFT;
        }
        else if (room.Rules.Value.privacy == RoomPrivacy.InviteOnly)
            reason = INVITE_REQUIRED;
        else if (room.Rules.Value.privacy == RoomPrivacy.Password && access.passwordKey != room.PasswordKey)
            reason = WRONG_PASSWORD;
        return reason == null;
    }

    public static void ApproveMatchedRequest(
        LobbyManager owner, LobbySessionStateStore state, Action refreshServerStatus,
        ulong clientId, LobbyConnectionPayload payload, NetworkManager.ConnectionApprovalResponse response,
        PlayerProfileData profile, string reservation)
    {
        MatchAdmissionData admission = profile.match;
        bool validHeader = !state.IsDedicatedRoomResetting && SceneManager.GetActiveScene().name == GameFlowScenes.MultiplayerLobby &&
                           string.Equals(payload.clientVersion, Application.version, StringComparison.Ordinal) &&
                           admission != null && admission.serverPort == owner.GetGamePort() && admission.matchId == reservation &&
                           admission.roster != null && admission.roster.Length >= 2 && admission.roster.Length <= 10 &&
                           !string.IsNullOrEmpty(reservation);
        if (!validHeader) { LobbyProtocolHelper.RejectConnection(response, "匹配凭证无效或对局已取消，请重新匹配。"); return; }

        bool conflict = (state.CurrentLobby != null && (!state.CurrentLobby.IsMatchmaking || state.CurrentLobby.IsStarted.Value || state.CurrentLobby.PvpIsPreparingMatch.Value)) ||
                        state.PendingDedicatedCreatorClientId != LobbyState.NoRoomOwner ||
                        (state.MatchedAdmission != null && state.MatchedAdmission.matchId != admission.matchId);
        if (conflict) { LobbyProtocolHelper.RejectConnection(response, "服务器已有其他对局，请重新匹配。"); return; }
        if (!ValidateMatchedRoster(admission, profile.accountId, out string rosterError))
        { LobbyProtocolHelper.RejectConnection(response, rosterError); return; }

        state.MatchedAdmission = admission;
        response.Approved = true;
        response.CreatePlayerObject = false;
        state.PendingConnections[clientId] = payload;
        refreshServerStatus?.Invoke();
    }

    public static void ApproveHostModeRequest(
        LobbyManager owner, LobbySessionStateStore state,
        ulong clientId, LobbyConnectionPayload payload, NetworkManager.ConnectionApprovalResponse response)
    {
        if ((LobbyGameMode)payload.gameMode != LobbyGameMode.PVP)
        { response.Approved = false; response.Reason = "房间模式不匹配"; return; }
        if (NetworkManager.Singleton.ConnectedClientsIds.Count >= Mathf.Max(2, owner.PvpMaxPlayers))
        { response.Approved = false; response.Reason = "房间已满"; return; }
        if (state.CurrentLobby != null && state.CurrentLobby.IsStarted.Value)
        { response.Approved = false; response.Reason = "对局进行中"; return; }

        response.Approved = true;
        response.CreatePlayerObject = false;
        state.PendingConnections[clientId] = payload;
    }

    public static bool IsAccountAlreadyConnected(LobbySessionStateStore state, string accountId)
    {
        foreach (PlayerProfileData existing in state.ClientProfiles.Values)
            if (existing.accountId == accountId) return true;
        return false;
    }

    private static bool ValidateDedicatedOperation(
        LobbyManager owner, LobbySessionStateStore state, Action refreshServerStatus,
        ulong clientId, LobbyConnectionOperation operation, NetworkManager.ConnectionApprovalResponse response)
    {
        if (operation == LobbyConnectionOperation.CreateDedicatedPvp)
        {
            if (state.CurrentLobby != null || state.PendingDedicatedCreatorClientId != LobbyState.NoRoomOwner)
            { LobbyProtocolHelper.RejectConnection(response, "公开 PVP 房间已经存在，请点击加入房间"); return false; }
            state.PendingDedicatedCreatorClientId = clientId;
            refreshServerStatus?.Invoke();
            return true;
        }
        if (operation != LobbyConnectionOperation.JoinDedicatedPvp)
        { LobbyProtocolHelper.RejectConnection(response, "无效的 PVP 房间操作"); return false; }
        if (state.CurrentLobby == null)
        { LobbyProtocolHelper.RejectConnection(response, "当前还没有 PVP 房间，请先创建房间"); return false; }
        if (state.CurrentLobby.IsStarted.Value || state.CurrentLobby.PvpIsPreparingMatch.Value)
        { LobbyProtocolHelper.RejectConnection(response, "对局已开始或全员配装正在验证，请稍后加入"); return false; }
        if (state.CurrentLobby.PlayerCount + state.PendingConnections.Count >= Mathf.Max(2, owner.PvpMaxPlayers))
        { LobbyProtocolHelper.RejectConnection(response, "房间已满"); return false; }
        return true;
    }

    private static bool ValidateMatchedRoster(MatchAdmissionData admission, string targetAccountId, out string error)
    {
        error = string.Empty;
        HashSet<string> accounts = new HashSet<string>();
        bool foundSelf = false;
        int redCount = 0, blueCount = 0;
        for (int i = 0; i < admission.roster.Length; i++)
        {
            MatchRosterMemberData member = admission.roster[i];
            if (member == null || string.IsNullOrEmpty(member.accountId) || !accounts.Add(member.accountId))
            { error = "匹配名单无效。"; return false; }
            if (member.team == (byte)LobbyTeam.Red) redCount++;
            else if (member.team == (byte)LobbyTeam.Blue) blueCount++;
            else { error = "匹配阵营无效。"; return false; }
            if (member.accountId == targetAccountId) foundSelf = true;
        }
        if (!foundSelf || redCount < 1 || blueCount < 1 || redCount > 5 || blueCount > 5)
        { error = "账号不在有效匹配名单中。"; return false; }
        return true;
    }
}

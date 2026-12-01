using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>专用服 PVP 对局战绩采集、生涯上报队列与赛末倒计时结算服务。</summary>
internal sealed class PvpCareerSettlementService
{
    private readonly Dictionary<ulong, CareerPlayerResultData> _careerPlayers = new Dictionary<ulong, CareerPlayerResultData>();
    private PvpCareerReporter _careerReporter;
    private string _careerMatchId;
    private bool _careerQueued;

    public void InitializeDedicatedProcessReporter(GameObject host, int serverPort)
    {
        if (!DedicatedServerBootstrap.IsDedicatedServerProcess) return;
        EnsureReporter(host, serverPort);
    }

    public void BeginMatchTracking(LobbyState lobby)
    {
        _careerPlayers.Clear();
        _careerQueued = false;
        _careerMatchId = lobby != null && lobby.IsMatchmaking
            ? lobby.MatchedSessionId.Value.ToString()
            : Guid.NewGuid().ToString("N");
    }

    public void CaptureCareerPlayer(LobbySessionStateStore state, PvpPlayerCombat player)
    {
        if (!state.IsDedicatedPvpServer || player == null || !player.IsServer || string.IsNullOrEmpty(_careerMatchId))
            return;
        if (!_careerPlayers.TryGetValue(player.OwnerClientId, out CareerPlayerResultData record))
        {
            if (!state.ClientProfiles.TryGetValue(player.OwnerClientId, out PlayerProfileData profile))
                return;
            record = new CareerPlayerResultData
            {
                accountId = profile.accountId,
                team = (byte)player.Team,
            };
            _careerPlayers.Add(player.OwnerClientId, record);
        }
        record.kills = player.Kills.Value;
        record.deaths = player.Deaths.Value;
        record.headshotKills = player.HeadshotKills.Value;
    }

    public bool TickServerSettlement(
        LobbySessionStateStore state, GameObject host, int serverPort, float configuredSettlementDuration)
    {
        NetworkManager networkManager = NetworkManager.Singleton;
        LobbyState lobby = state.CurrentLobby;
        if (!state.IsDedicatedPvpServer || networkManager == null || !networkManager.IsServer ||
            lobby == null || !lobby.IsSpawned || !lobby.IsPvpMatchOver || state.IsDedicatedRoomResetting ||
            SceneManager.GetActiveScene().name != GameFlowScenes.PvpMatch)
        {
            return false;
        }

        QueueCareerResultIfReady(host, serverPort, lobby);
        double now = networkManager.ServerTime.Time;
        if (lobby.PvpReturnToLobbyAtServerTime.Value == 0d)
        {
            float duration = float.IsNaN(configuredSettlementDuration) || float.IsInfinity(configuredSettlementDuration)
                ? 8f
                : Mathf.Max(1f, configuredSettlementDuration);
            lobby.BeginPvpSettlement(now + duration);
        }
        if (!lobby.HasPvpSettlementCountdown || now < lobby.PvpReturnToLobbyAtServerTime.Value)
            return false;

        state.IsPvpMatchReturning = true;
        return true;
    }

    private void QueueCareerResultIfReady(GameObject host, int serverPort, LobbyState lobby)
    {
        if (_careerQueued || string.IsNullOrEmpty(_careerMatchId) || _careerPlayers.Count < 2)
            return;
        EnsureReporter(host, serverPort);
        _careerReporter.Queue(new CareerMatchResultData
        {
            matchId = _careerMatchId,
            serverPort = serverPort,
            winnerTeam = (byte)lobby.WinnerTeam,
            players = new List<CareerPlayerResultData>(_careerPlayers.Values).ToArray(),
        });
        _careerQueued = true;
    }

    private void EnsureReporter(GameObject host, int serverPort)
    {
        if (_careerReporter != null) return;
        _careerReporter = host.AddComponent<PvpCareerReporter>();
        _careerReporter.Initialize(serverPort);
    }
}

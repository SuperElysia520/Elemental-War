using System;
using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using UnityEngine;

namespace FPS.Settings
{
    /// <summary>局内设置小队成员名册同步与实时网络Ping/比分采样协调器（热路径零GC）。</summary>
    public sealed class InMatchSquadAndTelemetryBinder
    {
        private static readonly Comparison<PvpPlayerCombat> SlotComparison = CompareByTeamNumber;
        private readonly List<PvpPlayerCombat> _teammatesBuffer = new List<PvpPlayerCombat>(LobbyState.PvpTeamCapacity);
        private readonly List<SquadMemberDescriptor> _overrideMembers = new List<SquadMemberDescriptor>(4);
        private PvpPlayerRegistry _playerRegistry;

        /// <summary>绑定对局玩家注册表引用，由组合根在挂载局内设置时注入。</summary>
        public void SetPlayerRegistry(PvpPlayerRegistry registry)
        {
            _playerRegistry = registry;
        }

        /// <summary>设置离线或验证环境下的模拟队友列表（空集合则恢复真实网络名册），供预览或测试调用。</summary>
        public void SetSimulatedTeammates(IReadOnlyList<SquadMemberDescriptor> members)
        {
            _overrideMembers.Clear();
            if (members == null) return;
            for (int i = 0; i < members.Count; i++)
                _overrideMembers.Add(members[i]);
        }

        /// <summary>采集当前平滑帧率与本地客户端网络往返延迟快照，供遥测条与设置顶栏展示，无副作用。</summary>
        public static MatchTelemetrySnapshot SampleTelemetry(int smoothedFps)
        {
            int pingMs = SampleNetworkPingMs();
            return new MatchTelemetrySnapshot(smoothedFps, pingMs, 0);
        }

        /// <summary>读取当前对局蓝红比分并格式化为顶栏胶囊富文本，无联机房间时回退0比0，零GC。</summary>
        public static string BuildMatchScoreText(StringBuilder builder)
        {
            LobbyState lobby = LobbyManager.Instance != null ? LobbyManager.Instance.CurrentLobby : null;
            int blueKills = lobby != null && lobby.GameMode == LobbyGameMode.PVP ? lobby.BlueKills.Value : 0;
            int redKills = lobby != null && lobby.GameMode == LobbyGameMode.PVP ? lobby.RedKills.Value : 0;
            return MatchTelemetryFormatter.FormatScoreCapsule(builder, blueKills, redKills, LobbyState.PvpKillTarget);
        }

        /// <summary>收集最多4名同队队友状态并刷新小队卡片与全队静音按钮表现，零GC。</summary>
        public void RefreshSquadCards(InMatchSquadRowView[] squadRows, StringBuilder builder)
        {
            if (squadRows == null || squadRows.Length == 0) return;
            bool isAllMuted = SquadCommsService.IsAllVoiceMuted;
            if (_overrideMembers.Count > 0)
            {
                RenderDescriptorList(squadRows, _overrideMembers, isAllMuted, builder);
                return;
            }
            CollectLiveTeammates();
            for (int i = 0; i < squadRows.Length; i++)
            {
                if (squadRows[i] == null) continue;
                SquadMemberDescriptor desc = BuildDescriptorAt(i);
                SquadMemberCommsState state = desc.IsPresent
                    ? SquadCommsService.GetMemberState(desc.ClientId)
                    : SquadMemberCommsState.CreateDefault();
                squadRows[i].RenderSquadSlot(in desc, in state, isAllMuted, builder);
            }
        }

        private static void RenderDescriptorList(InMatchSquadRowView[] rows, List<SquadMemberDescriptor> list,
            bool isAllMuted, StringBuilder builder)
        {
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null) continue;
                SquadMemberDescriptor desc = i < list.Count
                    ? list[i]
                    : new SquadMemberDescriptor(0UL, i + 1, string.Empty, false);
                SquadMemberCommsState state = desc.IsPresent
                    ? SquadCommsService.GetMemberState(desc.ClientId)
                    : SquadMemberCommsState.CreateDefault();
                rows[i].RenderSquadSlot(in desc, in state, isAllMuted, builder);
            }
        }

        private SquadMemberDescriptor BuildDescriptorAt(int index)
        {
            if (index >= _teammatesBuffer.Count || _teammatesBuffer[index] == null)
                return new SquadMemberDescriptor(0UL, index + 2, string.Empty, false);
            PvpPlayerCombat player = _teammatesBuffer[index];
            string nameText = string.IsNullOrWhiteSpace(player.DisplayName) ? "小队干员" : player.DisplayName;
            return new SquadMemberDescriptor(player.OwnerClientId, player.TeamNumber, nameText, true);
        }

        private void CollectLiveTeammates()
        {
            _teammatesBuffer.Clear();
            PvpPlayerRegistry registry = _playerRegistry ?? (LobbyManager.Instance != null ? LobbyManager.Instance.Players : null);
            if (registry == null) return;
            registry.SyncWithNetwork(NetworkManager.Singleton);
            if (!registry.TryGetLocalPlayer(out PvpPlayerCombat localPlayer) || localPlayer == null) return;

            IReadOnlyList<PvpPlayerCombat> allPlayers = registry.Players;
            for (int i = 0; i < allPlayers.Count; i++)
            {
                PvpPlayerCombat candidate = allPlayers[i];
                bool isTeammate = candidate != null && candidate.IsSpawned && !candidate.IsOwner &&
                                  candidate.Team == localPlayer.Team;
                if (isTeammate) _teammatesBuffer.Add(candidate);
            }
            _teammatesBuffer.Sort(SlotComparison);
        }

        private static int SampleNetworkPingMs()
        {
            NetworkManager net = NetworkManager.Singleton;
            if (net == null || !net.IsListening || net.NetworkConfig?.NetworkTransport == null)
                return 0;
            if (net.IsServer) return 1;
            ulong rtt = net.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId);
            return Mathf.Clamp((int)rtt, 0, 999);
        }

        private static int CompareByTeamNumber(PvpPlayerCombat left, PvpPlayerCombat right)
        {
            return left.TeamNumber.CompareTo(right.TeamNumber);
        }
    }
}

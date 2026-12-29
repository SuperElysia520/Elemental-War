using System;
using System.Collections.Generic;

namespace FPS.UI
{
    /// <summary>房间列表纯 C# 过滤与择优逻辑层：负责页签过滤、关键词匹配、快速加入择优与延迟质量分级。</summary>
    public sealed class RoomListFilterLogic
    {
        internal FPS.Contracts.ILobbyPresentation Rules { get; set; }

        /// <summary>按页签、仅看可加入开关与搜索词过滤房间数组并写入复用列表，由视图层刷新时调用，会清空并填充结果列表。</summary>
        public void FilterRooms(PartyData[] sourceRooms, PartyRoomFilterQuery query, List<PartyData> resultBuffer)
        {
            if (resultBuffer == null) return;
            resultBuffer.Clear();
            if (sourceRooms == null || sourceRooms.Length == 0) return;

            string trimmedKeyword = string.IsNullOrWhiteSpace(query.SearchKeyword)
                ? string.Empty
                : query.SearchKeyword.Trim();

            for (int i = 0; i < sourceRooms.Length; i++)
            {
                PartyData room = sourceRooms[i];
                if (!IsValidRoomRecord(room)) continue;
                if (!MatchesFilterFlags(room, query.Tab, query.IsOnlyJoinable)) continue;
                if (trimmedKeyword.Length > 0 && !MatchesKeyword(room, trimmedKeyword)) continue;
                resultBuffer.Add(room);
            }
        }

        /// <summary>从当前公开免密、等待中且未满员的房间里挑选人数最多的最优房间，由快速加入按钮触发调用，无副作用。</summary>
        public bool TryPickQuickJoinRoom(PartyData[] sourceRooms, out PartyData bestRoom, out string failReason)
        {
            bestRoom = null;
            failReason = "当前没有可直接快速加入的公开空闲房间。";
            if (sourceRooms == null || sourceRooms.Length == 0)
            {
                failReason = "当前暂无已创建的房间，请先刷新或创建一个房间。";
                return false;
            }

            bool hasLockedJoinable = false;
            int bestPriority = int.MinValue;
            for (int i = 0; i < sourceRooms.Length; i++)
            {
                PartyData room = sourceRooms[i];
                if (!IsValidRoomRecord(room) || !IsRoomJoinable(room)) continue;
                if (room.hasPassword)
                {
                    hasLockedJoinable = true;
                    continue;
                }
                int occupied = GetMemberCount(room);
                int priority = Rules?.QuickJoinPriority(occupied, ResolveMaxMembers(room)) ?? occupied;
                if (priority > bestPriority)
                {
                    bestPriority = priority;
                    bestRoom = room;
                }
            }

            if (bestRoom != null)
            {
                failReason = string.Empty;
                return true;
            }
            if (hasLockedJoinable) failReason = "当前空闲房间均设置了密码，请点击对应卡片输入密码加入。";
            return false;
        }

        /// <summary>根据毫秒延迟评估网络信号质量等级，供顶栏与卡片信号点着色调用，无副作用。</summary>
        public static PingQualityLevel EvaluatePingQuality(int pingMilliseconds)
        {
            if (pingMilliseconds <= 0) return PingQualityLevel.Unknown;
            if (pingMilliseconds <= RoomListConstants.GOOD_PING_THRESHOLD_MS) return PingQualityLevel.Good;
            if (pingMilliseconds <= RoomListConstants.MODERATE_PING_THRESHOLD_MS) return PingQualityLevel.Moderate;
            return PingQualityLevel.High;
        }

        /// <summary>计算有效队伍容量上限（兼容未返回 maxMembers 的旧服务端默认 5 人），由过滤与卡片格式化调用，无副作用。</summary>
        public static int ResolveMaxMembers(PartyData room)
        {
            if (room == null) return RoomListConstants.MAX_PARTY_CAPACITY;
            if (room.maxMembers >= RoomListConstants.MIN_PARTY_CAPACITY &&
                room.maxMembers <= RoomListConstants.MAX_PARTY_CAPACITY)
            {
                return room.maxMembers;
            }
            return RoomListConstants.MAX_PARTY_CAPACITY;
        }

        /// <summary>提取队长显示昵称，供默认房间名拼接与关键词检索调用，无副作用。</summary>
        public static string ResolveOwnerDisplayName(PartyData room)
        {
            if (room == null || room.members == null || room.members.Length == 0) return string.Empty;
            for (int i = 0; i < room.members.Length; i++)
            {
                PartyMemberData member = room.members[i];
                if (member?.profile != null && member.profile.accountId == room.ownerAccountId)
                    return member.profile.DisplayName;
            }
            PlayerProfileData firstProfile = room.members[0]?.profile;
            return firstProfile != null ? firstProfile.DisplayName : string.Empty;
        }

        private static bool IsValidRoomRecord(PartyData room) =>
            room != null && !string.IsNullOrEmpty(room.id);

        private static int GetMemberCount(PartyData room) =>
            room != null && room.members != null ? room.members.Length : 0;

        private static bool IsRoomJoinable(PartyData room) =>
            room.state == RoomListConstants.STATE_WAITING && GetMemberCount(room) < ResolveMaxMembers(room);

        private bool MatchesFilterFlags(PartyData room, RoomFilterTab tab, bool isOnlyJoinable)
        {
            if (Rules != null) return Rules.Visible(tab == RoomFilterTab.WaitingOnly, isOnlyJoinable,
                room.state == RoomListConstants.STATE_WAITING, IsRoomJoinable(room));
            if (tab == RoomFilterTab.WaitingOnly && room.state != RoomListConstants.STATE_WAITING) return false;
            if (isOnlyJoinable && !IsRoomJoinable(room)) return false;
            return true;
        }

        private bool MatchesKeyword(PartyData room, string keyword)
        {
            if (ContainsIgnoreCase(room.name, keyword)) return true;
            if (ContainsIgnoreCase(room.mapName, keyword)) return true;
            if (ContainsIgnoreCase(room.id, keyword)) return true;
            string ownerName = ResolveOwnerDisplayName(room);
            if (!string.IsNullOrEmpty(ownerName) && ContainsIgnoreCase(Rules?.Title(ownerName, string.Empty) ?? ownerName + "的战术小队", keyword)) return true;
            if (room.members == null) return false;

            for (int i = 0; i < room.members.Length; i++)
            {
                PlayerProfileData profile = room.members[i]?.profile;
                if (profile != null && ContainsIgnoreCase(profile.DisplayName, keyword)) return true;
            }
            return false;
        }

        private bool ContainsIgnoreCase(string source, string target) =>
            Rules != null ? Rules.Matches(source, target) :
            !string.IsNullOrEmpty(source) && source.IndexOf(target, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}

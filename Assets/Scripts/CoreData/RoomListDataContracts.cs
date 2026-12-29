using System;
using System.Collections.Generic;

namespace FPS.UI
{
    /// <summary>房间列表顶部筛选页签枚举。</summary>
    public enum RoomFilterTab
    {
        All = 0,
        WaitingOnly = 1
    }

    /// <summary>房间卡片网络延迟质量分级。</summary>
    public enum PingQualityLevel
    {
        Unknown = 0,
        Good = 1,
        Moderate = 2,
        High = 3
    }

    /// <summary>房间卡片可加入与状态胶囊展示分类。</summary>
    public enum RoomCardStateKind
    {
        Joinable = 0,
        Full = 1,
        Matching = 2
    }

    /// <summary>房间列表筛选与搜索条件值对象。</summary>
    public struct PartyRoomFilterQuery
    {
        public RoomFilterTab Tab;
        public bool IsOnlyJoinable;
        public string SearchKeyword;
    }

    /// <summary>创建房间弹窗提交的参数值对象。</summary>
    [Serializable]
    public struct PartyRoomCreateOptions
    {
        public string RoomName;
        public string MapName;
        public int MaxMembers;
        public string Password;
    }

    /// <summary>玩家请求加入指定房间的值对象（含密码房标识）。</summary>
    public struct PartyRoomJoinIntent
    {
        public string PartyId;
        public string RoomDisplayName;
        public bool HasPassword;
        public string Password;
    }

    /// <summary>单张房间大卡片的纯展示数据快照。</summary>
    public struct RoomCardDisplayModel
    {
        public string PartyId;
        public string DisplayTitle;
        public string ModeBadgeText;
        public string MapName;
        public string SubCaptionText;
        public string StateBadgeText;
        public string JoinButtonText;
        public string PingLabelText;
        public RoomCardStateKind StateKind;
        public PingQualityLevel PingQuality;
        public bool HasPassword;
        public bool CanClickJoin;
        public int OccupiedCount;
        public int MaxMembers;
    }

    /// <summary>房间列表整页渲染输入快照，控制方法参数不超过 4 个。</summary>
    public struct RoomListRenderSnapshot
    {
        public PartyData[] Rooms;
        public PlayerAvatarCatalog AvatarCatalog;
        public bool CanJoinRooms;
        public int PingMilliseconds;
        public string DefaultOwnerName;
    }

    /// <summary>房间列表共享常量与可用地图配置表，集中消除魔法数字与魔法字符串。</summary>
    public static class RoomListConstants
    {
        public const int MIN_PARTY_CAPACITY = 2;
        public const int MAX_PARTY_CAPACITY = 5;
        public const int AVATAR_SLOT_COUNT = 5;
        public const int MAX_ROOM_NAME_LENGTH = 24;
        public const int MAX_PASSWORD_LENGTH = 16;
        public const int GOOD_PING_THRESHOLD_MS = 65;
        public const int MODERATE_PING_THRESHOLD_MS = 130;
        public const byte EMPTY_AVATAR_ID = 255;

        public const string DEFAULT_MODE_NAME = "团队对抗";
        public const string DEFAULT_MODE_BADGE = "5V5";
        public const string DEFAULT_MAP_NAME = "测试地图1";
        public const string STATE_WAITING = "Waiting";
        public const string STATE_MATCHING = "Matching";
        public const string STATE_MATCHED = "Matched";

        private static readonly string[] AVAILABLE_MAPS = { DEFAULT_MAP_NAME };

        /// <summary>返回当前建房下拉框可选的开放地图列表，由建房弹窗初始化时调用，无副作用。</summary>
        public static IReadOnlyList<string> GetAvailableMaps() => AVAILABLE_MAPS;
    }
}

using System.Text;

namespace FPS.UI
{
    /// <summary>房间卡片纯展示数据组装与建房/密码表单校验器（纯 C# Logic 层）。</summary>
    public sealed class RoomListCardAndInputFormatter
    {
        private readonly StringBuilder _textBuilder = new StringBuilder(64);
        private FPS.Contracts.IRoomCaption _caption;

        private FPS.Contracts.ILobbyPresentation Rules => _caption as FPS.Contracts.ILobbyPresentation;

        public void BindCaption(FPS.Contracts.IRoomCaption caption) => _caption = caption;

        /// <summary>将服务端房间数据与实测延迟转换为卡片纯展示模型，由房间卡片渲染流程调用，无外部副作用。</summary>
        public RoomCardDisplayModel BuildCardModel(PartyData room, bool canUserJoin, int pingMilliseconds)
        {
            int occupied = room != null && room.members != null ? room.members.Length : 0;
            int maxMembers = RoomListFilterLogic.ResolveMaxMembers(room);
            RoomCardStateKind stateKind = ResolveStateKind(room, occupied, maxMembers);
            bool isRoomOpen = stateKind == RoomCardStateKind.Joinable;

            return new RoomCardDisplayModel
            {
                PartyId = room != null ? room.id : string.Empty,
                DisplayTitle = ResolveDisplayTitle(room),
                ModeBadgeText = RoomListConstants.DEFAULT_MODE_BADGE,
                MapName = room != null && !string.IsNullOrWhiteSpace(room.mapName)
                    ? room.mapName
                    : RoomListConstants.DEFAULT_MAP_NAME,
                SubCaptionText = FormatSubCaptionText(maxMembers, room != null && room.hasPassword),
                StateBadgeText = FormatStateBadgeText(stateKind, occupied, maxMembers),
                JoinButtonText = FormatJoinButtonText(stateKind),
                PingLabelText = FormatPingText(pingMilliseconds),
                StateKind = stateKind,
                PingQuality = RoomListFilterLogic.EvaluatePingQuality(pingMilliseconds),
                HasPassword = room != null && room.hasPassword,
                CanClickJoin = canUserJoin && isRoomOpen,
                OccupiedCount = occupied,
                MaxMembers = maxMembers
            };
        }

        /// <summary>校验并标准化建房弹窗输入参数，由建房弹窗确认动作调用，无副作用。</summary>
        public static bool TryValidateCreateOptions(
            PartyRoomCreateOptions rawOptions,
            string defaultOwnerName,
            out PartyRoomCreateOptions sanitized,
            out string errorMessage)
        {
            sanitized = rawOptions;
            errorMessage = string.Empty;

            string fallbackOwner = string.IsNullOrWhiteSpace(defaultOwnerName) ? "旅行者" : defaultOwnerName.Trim();
            string roomName = string.IsNullOrWhiteSpace(rawOptions.RoomName)
                ? fallbackOwner + "的战术小队"
                : rawOptions.RoomName.Trim();
            if (roomName.Length > RoomListConstants.MAX_ROOM_NAME_LENGTH || ContainsForbiddenChar(roomName))
            {
                errorMessage = "房间名称需在 1~24 字以内，且不能包含特殊控制字符或尖括号。";
                return false;
            }

            string password = string.IsNullOrWhiteSpace(rawOptions.Password) ? string.Empty : rawOptions.Password.Trim();
            if (password.Length > 0 && !IsValidAsciiAlphaNumericPassword(password))
            {
                errorMessage = "房间密码需为 1~16 位字母或数字（留空则为公开房间）。";
                return false;
            }

            string mapName = string.IsNullOrWhiteSpace(rawOptions.MapName)
                ? RoomListConstants.DEFAULT_MAP_NAME
                : rawOptions.MapName.Trim();
            int capacity = rawOptions.MaxMembers < RoomListConstants.MIN_PARTY_CAPACITY ||
                           rawOptions.MaxMembers > RoomListConstants.MAX_PARTY_CAPACITY
                ? RoomListConstants.MAX_PARTY_CAPACITY
                : rawOptions.MaxMembers;

            sanitized = new PartyRoomCreateOptions
            {
                RoomName = roomName,
                MapName = mapName,
                MaxMembers = capacity,
                Password = password
            };
            return true;
        }

        /// <summary>校验密码房加入弹窗输入的密码格式，由密码弹窗确认动作调用，无副作用。</summary>
        public static bool TryValidateJoinPassword(string rawPassword, out string sanitizedPassword, out string errorMessage)
        {
            sanitizedPassword = string.IsNullOrWhiteSpace(rawPassword) ? string.Empty : rawPassword.Trim();
            if (sanitizedPassword.Length == 0)
            {
                errorMessage = "请输入房间密码。";
                return false;
            }
            if (!IsValidAsciiAlphaNumericPassword(sanitizedPassword))
            {
                errorMessage = "密码格式不正确，请输入 1~16 位字母或数字。";
                return false;
            }
            errorMessage = string.Empty;
            return true;
        }

        private string ResolveDisplayTitle(PartyData room)
        {
            if (room == null) return RoomListConstants.DEFAULT_MODE_NAME;
            if (!string.IsNullOrWhiteSpace(room.name) && room.name != RoomListConstants.DEFAULT_MODE_NAME)
                return room.name;

            string ownerName = RoomListFilterLogic.ResolveOwnerDisplayName(room);
            if (Rules != null) return Rules.Title(ownerName, RoomListConstants.DEFAULT_MODE_NAME);
            if (!string.IsNullOrEmpty(ownerName))
                return _textBuilder.Clear().Append(ownerName).Append("的战术小队").ToString();
            return RoomListConstants.DEFAULT_MODE_NAME;
        }

        private static RoomCardStateKind ResolveStateKind(PartyData room, int occupied, int maxMembers)
        {
            if (room != null && (room.state == RoomListConstants.STATE_MATCHING || room.state == RoomListConstants.STATE_MATCHED))
                return RoomCardStateKind.Matching;
            if (occupied >= maxMembers) return RoomCardStateKind.Full;
            return RoomCardStateKind.Joinable;
        }

        private string FormatStateBadgeText(RoomCardStateKind stateKind, int occupied, int maxMembers)
        {
            if (Rules != null) return Rules.State(stateKind == RoomCardStateKind.Matching, stateKind == RoomCardStateKind.Full, occupied, maxMembers);
            _textBuilder.Clear();
            if (stateKind == RoomCardStateKind.Matching) _textBuilder.Append("匹配中 ");
            else if (stateKind == RoomCardStateKind.Full) _textBuilder.Append("已满 ");
            else _textBuilder.Append("等待中 ");
            return _textBuilder.Append(occupied).Append('/').Append(maxMembers).ToString();
        }

        private string FormatJoinButtonText(RoomCardStateKind stateKind)
        {
            if (Rules != null) return Rules.Join(stateKind == RoomCardStateKind.Matching, stateKind == RoomCardStateKind.Full);
            if (stateKind == RoomCardStateKind.Matching) return "匹配中";
            if (stateKind == RoomCardStateKind.Full) return "已满";
            return "加入";
        }

        private string FormatPingText(int pingMilliseconds)
        {
            if (Rules != null) return Rules.Ping(pingMilliseconds);
            if (pingMilliseconds <= 0) return "-- ms";
            return _textBuilder.Clear().Append(pingMilliseconds).Append("ms").ToString();
        }

        private string FormatSubCaptionText(int maxMembers, bool hasPassword)
        {
            if (_caption != null)
                return _caption.Format(RoomListConstants.DEFAULT_MODE_NAME, maxMembers, hasPassword);
            return _textBuilder.Clear()
                .Append(RoomListConstants.DEFAULT_MODE_NAME)
                .Append(" · ")
                .Append(maxMembers)
                .Append(hasPassword ? "人加密小队" : "人公开小队")
                .ToString();
        }

        private static bool ContainsForbiddenChar(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                if (char.IsControl(ch) || ch == '<' || ch == '>') return true;
            }
            return false;
        }

        private static bool IsValidAsciiAlphaNumericPassword(string value)
        {
            if (value.Length == 0 || value.Length > RoomListConstants.MAX_PASSWORD_LENGTH) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                bool isDigit = ch >= '0' && ch <= '9';
                bool isUpper = ch >= 'A' && ch <= 'Z';
                bool isLower = ch >= 'a' && ch <= 'z';
                if (!isDigit && !isUpper && !isLower) return false;
            }
            return true;
        }
    }
}

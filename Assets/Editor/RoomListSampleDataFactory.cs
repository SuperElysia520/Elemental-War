using FPS.UI;

/// <summary>房间列表编辑器校验与视觉回归截图用测试房间样本工厂。</summary>
internal static class RoomListSampleDataFactory
{
    internal struct SampleRoomSpec
    {
        public string Id;
        public string RoomName;
        public string State;
        public int MaxMembers;
        public bool HasPassword;
        public (string Name, byte Avatar)[] Members;
    }

    public static PartyData[] CreateSampleRooms() => new[]
    {
        MakeParty(new SampleRoomSpec
        {
            Id = "room-1", RoomName = "星野的战术车队", State = "Waiting", MaxMembers = 5, HasPassword = false,
            Members = new (string, byte)[] { ("星野", 23), ("小雨", 6), ("白露", 9) }
        }),
        MakeParty(new SampleRoomSpec
        {
            Id = "room-2", RoomName = "训练基地5V5内战", State = "Waiting", MaxMembers = 4, HasPassword = true,
            Members = new (string, byte)[] { ("千夏", 12), ("凌风", 3) }
        }),
        MakeParty(new SampleRoomSpec
        {
            Id = "room-3", RoomName = "晚间娱乐对抗房", State = "Matching", MaxMembers = 5, HasPassword = true,
            Members = new (string, byte)[] { ("苍蓝猎手", 1), ("柚子", 15), ("夜枭", 7), ("花火", 19), ("可可", 4) }
        }),
        MakeParty(new SampleRoomSpec
        {
            Id = "room-4", RoomName = "狙击切磋专场", State = "Waiting", MaxMembers = 5, HasPassword = false,
            Members = new (string, byte)[] { ("白银之翼", 11), ("琉璃", 8) }
        }),
        MakeParty(new SampleRoomSpec
        {
            Id = "room-5", RoomName = "萌新开黑冲分队", State = "Waiting", MaxMembers = 5, HasPassword = false,
            Members = new (string, byte)[] { ("初始旅行者", 0), ("夏目", 5), ("知更鸟", 14), ("流萤", 20) }
        }),
        MakeParty(new SampleRoomSpec
        {
            Id = "room-6", RoomName = "双排默契特训", State = "Waiting", MaxMembers = 2, HasPassword = false,
            Members = new (string, byte)[] { ("阿尼亚", 2), ("约尔", 17) }
        })
    };

    private static PartyData MakeParty(SampleRoomSpec spec)
    {
        var members = new PartyMemberData[spec.Members.Length];
        for (int i = 0; i < spec.Members.Length; i++)
        {
            members[i] = new PartyMemberData
            {
                ready = true,
                profile = new PlayerProfileData
                {
                    accountId = spec.Id + "-m" + i,
                    username = "user" + i,
                    avatarId = spec.Members[i].Avatar,
                    personal = new PersonalProfileData { displayName = spec.Members[i].Name }
                }
            };
        }
        return new PartyData
        {
            id = spec.Id,
            name = spec.RoomName,
            mapName = RoomListConstants.DEFAULT_MAP_NAME,
            ownerAccountId = members.Length > 0 ? members[0].profile.accountId : "owner",
            state = spec.State,
            maxMembers = spec.MaxMembers,
            hasPassword = spec.HasPassword,
            members = members
        };
    }
}

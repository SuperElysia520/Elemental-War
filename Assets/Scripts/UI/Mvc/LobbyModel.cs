using System;
using System.Collections.Generic;

namespace FPS.UI
{
    // 页面和按钮的编号已写入预制体，保留已下线入口的编号空位。
    public enum LobbyPage { Home = 1, Rooms = 3, CustomRoom = 4, Profile = 6, Settings = 7, Wardrobe = 8, Arsenal = 9 }
    public enum LobbyAction
    {
        Back = 0, Multiplayer = 1, CustomPvp = 3, Clothes = 5, Loadout, Profile,
        CreateParty, Rooms, RefreshRooms, Primary, LeaveParty, Exit, Placeholder,
        SaveProfile, CreateRoom = 17, JoinRoom, RefreshCustomRooms, StartRoom, LeaveRoom,
        SelectRed, SelectBlue, SelectCharacter, ProfileOverview, ProfileInformation, Avatar, CloseAvatarPicker, Settings,
        Training, Friends, Chat
    }

    /// <summary>Scene-local navigation state. Account and party data remain owned by their services.</summary>
    public sealed class LobbyModel
    {
        internal FPS.Contracts.IClientRules Rules { get; set; }
        private readonly Stack<LobbyPage> history = new Stack<LobbyPage>();
        public LobbyPage Page { get; private set; } = LobbyPage.Home;
        public string Status { get; set; } = "";
        public bool IsBusy { get; set; }
        public bool ShowProfileInformation { get; set; }
        public bool ShowAvatarPicker { get; set; }
        public LanDiscovery.RoomEntry SelectedRoom { get; set; }
        public event Action Changed;

        public void Navigate(LobbyPage page)
        {
            if (Page == page) return;
            if (Rules == null || Rules.RememberPage((int)Page, (int)page)) history.Push(Page);
            Page = page;
            Changed?.Invoke();
        }
        public void Reset(LobbyPage page)
        {
            history.Clear(); Page = page; Changed?.Invoke();
        }
        public void Back()
        {
            Page = history.Count > 0 ? history.Pop() : LobbyPage.Home;
            Changed?.Invoke();
        }
    }

    public sealed class CustomizationModel
    {
        public CharacterAppearanceData Appearance { get; private set; } = CharacterAppearanceData.Default;
        public PvpLoadoutData Loadout { get; private set; } = PvpLoadoutData.Default;
        private CharacterAppearanceData savedAppearance;
        private PvpLoadoutData savedLoadout;
        public CharacterAppearanceData SavedAppearance => savedAppearance;
        public PvpLoadoutData SavedLoadout => savedLoadout;
        public void Dress(CharacterAppearanceData appearance) => Appearance = WardrobeItems.SameClothing(appearance,savedAppearance) ? savedAppearance : appearance.Sanitized();
        public void Arm(PvpLoadoutData loadout) => Loadout = loadout.Sanitized();
        public bool IsDirty => !Appearance.Equals(savedAppearance) || !Loadout.Equals(savedLoadout);
        public void Load(PlayerProfileData profile)
        {
            Appearance = (profile != null ? profile.appearance : CharacterAppearanceData.Default).Sanitized();
            Loadout = (profile != null ? profile.loadout : PvpLoadoutData.Default).Sanitized();
            savedAppearance = Appearance; savedLoadout = Loadout;
        }
    }
}

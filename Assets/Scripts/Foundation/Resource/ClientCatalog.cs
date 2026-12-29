using System.Collections.Generic;

namespace FPS.Resource
{
    public static partial class PanelCatalog
    {
        public const string Crosshair = UI + "ConfiguredCrosshairCanvas.prefab";
        public const string InitialName = UI + "Prefab/Mvc/InitialNamePanel.prefab";
        public const string TrainingHud = UI + "TrainingRange/TrainingRangeHudCanvas.prefab";
        public static readonly (string Name, string Path)[] Screens =
        {
            ("UnifiedHome", UI + "UnifiedLobby/UnifiedHome.prefab"),
            ("LobbyMatchBanner", UI + "UnifiedLobby/LobbyMatchBanner.prefab"),
            ("UnifiedTrainingStation", UI + "UnifiedLobby/TrainingStation.prefab"),
            ("ExitMenu", UI + "Prefab/Mvc/ConfirmDialog.prefab"),
            ("TipMenu", UI + "Prefab/Mvc/MessageDialog.prefab"),
            ("LobbyMenu", UI + "Prefab/Mvc/CustomRoomPanel.prefab"),
            ("RoomPanel", UI + "Prefab/Mvc/RoomsPanel.prefab"),
            ("InitialNamePanel", UI + "Prefab/Mvc/InitialNamePanel.prefab"),
            ("UID", UI + "Prefab/Mvc/LobbyIdentity.prefab"),
            ("PersonalHomepage", UI + "Prefab/Mvc/ProfilePanel.prefab"),
            ("SettingsPanel", UI + "Setting/SettingsPanel.prefab"),
            ("Wardrobe", UI + "Wardrobe.prefab"),
            ("WeaponArsenal", UI + "WeaponArsenal.prefab"),
            ("TrainingRangeHudCanvas", UI + "TrainingRange/TrainingRangeHudCanvas.prefab"),
            ("ConfiguredCrosshairCanvas", UI + "ConfiguredCrosshairCanvas.prefab"),
        };

        public static readonly string[] WeaponClips =
        {
            "Assets/PvpWeapons/Source/Art/Audio/Weapons/Assult Rifle_1/Assault Rifle_1 Fire.wav",
            "Assets/PvpWeapons/Source/Art/Audio/Weapons/Sniper_1/Sniper_1 Mag Out.wav",
            "Assets/PvpWeapons/Source/Art/Audio/Weapons/Sniper_1/Sniper_1 Mag In.wav",
            "Assets/PvpWeapons/Source/Art/Audio/Weapons/Assult Rifle_1/Assault Rifle_1  Equip.wav",
            "Assets/PvpWeapons/Source/Art/Audio/Weapons/Pistol_1/Pistol_1 Fire.wav",
            "Assets/PvpWeapons/Source/Art/Audio/Weapons/Pistol_1/Pistol_1 Mag In.wav",
            "Assets/PvpWeapons/Source/Art/Audio/Weapons/Pistol_1/Pistol_1 Mag Out.wav",
            "Assets/PvpWeapons/Source/Art/Audio/Weapons/Pistol_1/Pistol_1 Equip.wav",
            "Assets/PvpWeapons/Source/Art/Audio/Weapons/Sniper_1/Sniper_1 Fire.wav",
            "Assets/PvpWeapons/Source/Art/Audio/Weapons/Sniper_1/Sniper_1 Bolt Pull.wav",
            "Assets/PvpWeapons/Source/Art/Audio/Weapons/Sniper_1/Sniper_1 Bolt Push.wav",
            "Assets/PvpWeapons/Source/Art/Audio/Weapons/Sniper_1/Sniper_1 Equip.wav",
        };

        public static readonly string[] Casings =
        {
            "Assets/PvpWeapons/Source/Prefabs/Weapons/Casing/5mm Casing.prefab",
            "Assets/PvpWeapons/Source/Prefabs/Weapons/Casing/9mm Casing.prefab",
            "Assets/PvpWeapons/Source/Prefabs/Weapons/Casing/7.62mm Casing.prefab",
        };

        private static IEnumerable<(string Group, string Path, ContentKind Kind)> ClientEntries()
        {
            yield return ("DisplayText", UI + "SocialText.json", ContentKind.Text);
            yield return ("DisplayText", UI + "ProfileText.json", ContentKind.Text);
            yield return ("DisplayText", UI + "WardrobeText.json", ContentKind.Text);
            yield return ("DisplayText", UI + "ArsenalText.json", ContentKind.Text);
            yield return ("DisplayText", UI + "TrainingText.json", ContentKind.Text);
            yield return ("DisplayText", UI + "MatchmakingText.json", ContentKind.Text);
            yield return ("DisplayText", UI + "NetworkText.json", ContentKind.Text);
            yield return ("DisplayText", UI + "SettingsDisplay.json", ContentKind.Text);
            yield return ("DisplayText", UI + "UITheme.json", ContentKind.Text);
            yield return ("DisplayText", UI + "UpdatePresentation.json", ContentKind.Text);
            yield return ("ClientIndex", ClientIndex.Path, ContentKind.Index);
            foreach (var screen in Screens) yield return ("Screen" + screen.Name, screen.Path, ContentKind.Page);
            foreach (var clip in WeaponClips) yield return ("WeaponAudio", clip, ContentKind.Audio);
            foreach (var casing in Casings) yield return ("WeaponCasings", casing, ContentKind.Casing);
        }
    }
}

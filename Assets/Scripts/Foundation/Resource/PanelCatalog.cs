using System.Collections.Generic;

namespace FPS.Resource
{
    public enum ContentKind { Sprite, Texture, Prefab, Text, Audio, Hud, Page, Casing, Index }

    /// <summary>白名单限定可发布资源。索引沿用既有外观与配件编号。</summary>
    public static partial class PanelCatalog
    {
        public const string UI = "Assets/Resource/UI/";
        public static string Clothing(string slot, int id) => UI + "Wardrobe/" + slot + "-" + id + ".png";
        public const string PALETTE = UI + "Wardrobe/ItemPalette.png";
        public static string Arsenal(string group, int id) => UI + "Arsenal/" + group + "-" + id + ".png";

        public const int AvatarCount = 30;
        public const string Male = UI + "Profile/Boy.png";
        public const string Female = UI + "Profile/Girl.png";

        /// <summary>账号使用从 0 开始的编号，文件序号从 1 开始，不能按文件名字典序重排。</summary>
        public static string Avatar(int id)
        {
            int number = id + 1;
            bool png = number == 8 || number == 9 || number == 15 || number == 16 || number == 29 || number == 30;
            return UI + "ProfilePicture/pic" + number + (png ? ".png" : ".jpg");
        }

        public const string Board = UI + "PvpDarkScoreboard.prefab";
        public const string Telemetry = UI + "PvpMatchTelemetryHud.prefab";
        public const string WeaponHud = UI + "PvpTacticalWeaponHud.prefab";
        public const string MainHud = UI + "PvpDarkTacticalHud.prefab";
        public const string Settings = UI + "PvpInMatchSettingsPanel.prefab";
        public const string Stone = "Assets/Resource/StoneImpact.prefab";
        public const string Metal = "Assets/Resource/MetalImpact.prefab";
        public const string Wood = "Assets/Resource/WoodImpact.prefab";
        public const string Blood = "Assets/Resource/BloodImpact.prefab";
        public const string Headshot = "Assets/Resource/Audio/爆头击杀.mp3";
        public const string Click = "Assets/Resource/Audio/点按按钮.mp3";
        public const string Armory = UI + "TrainingRange/TrainingArmoryIcons.png";
        public const string LobbyText = UI + "LobbyText.json";
        public const string CombatText = UI + "CombatHudText.json";
        public const string RoomText = UI + "RoomText.json";
        public const string SettingsText = UI + "SettingsText.json";
        public const string MatchResultText = UI + "MatchResultText.json";
        public const string CommonDialogText = UI + "CommonDialogText.json";
        public const int WeaponCount = 3;
        public static string Silhouette(int index) => UI + "TacticalHud/HudWeapon-" + index + ".png";

        public static IEnumerable<(string Group, string Path, ContentKind Kind)> Entries()
        {
            foreach (var entry in ClientEntries()) yield return entry;
            yield return ("CombatHud", UI + "TacticalHud/HudGlowDot.png", ContentKind.Sprite);
            yield return ("CombatHud", UI + "TacticalHud/HudReloadRing.png", ContentKind.Sprite);
            yield return ("CombatHud", UI + "TacticalHud/HudRoundedPill.png", ContentKind.Sprite);
            yield return ("CombatHud", UI + "TacticalHud/HudSlantedBorder.png", ContentKind.Sprite);
            yield return ("CombatHud", UI + "TacticalHud/HudSolid.png", ContentKind.Sprite);
            for (int i = 0; i < WeaponCount; i++)
                yield return ("CombatWeapons", Silhouette(i), ContentKind.Texture);
            yield return ("Training", Armory, ContentKind.Texture);
            yield return ("MenuArt", UI + "Back.png", ContentKind.Sprite);
            yield return ("MenuArt", UI + "MainMenu/bg-mask.png", ContentKind.Sprite);
            yield return ("MenuArt", UI + "Arsenal/SolidWhite.png", ContentKind.Sprite);
            yield return ("InitialName", UI + "InitialName/ButtonBc.png", ContentKind.Sprite);
            yield return ("InitialName", UI + "InitialName/InputBc.png", ContentKind.Sprite);
            yield return ("InitialName", UI + "InitialName/NameBc.png", ContentKind.Sprite);
            yield return ("InitialName", UI + "Login/bc.png", ContentKind.Sprite);
            yield return ("HudBoard", Board, ContentKind.Hud);
            yield return ("HudTelemetry", Telemetry, ContentKind.Hud);
            yield return ("HudWeaponHud", WeaponHud, ContentKind.Hud);
            yield return ("HudMainHud", MainHud, ContentKind.Hud);
            yield return ("HudSettings", Settings, ContentKind.Hud);
            yield return ("RoomText", RoomText, ContentKind.Text);
            yield return ("SettingsText", SettingsText, ContentKind.Text);
            yield return ("MatchResultText", MatchResultText, ContentKind.Text);
            yield return ("CommonDialogText", CommonDialogText, ContentKind.Text);
            yield return ("StoneFx", Stone, ContentKind.Prefab);
            yield return ("ImpactFx", Metal, ContentKind.Prefab);
            yield return ("ImpactFx", Wood, ContentKind.Prefab);
            yield return ("ImpactFx", Blood, ContentKind.Prefab);
            yield return ("ShortSounds", Headshot, ContentKind.Audio);
            yield return ("ShortSounds", Click, ContentKind.Audio);
            yield return ("DisplayText", LobbyText, ContentKind.Text);
            yield return ("DisplayText", CombatText, ContentKind.Text);
            for (int id = 0; id < AvatarCount; id++)
                yield return ("PlayerAvatar" + id / 5, Avatar(id), ContentKind.Sprite);
            yield return ("ArsenalExtra", UI + "Arsenal/UI_Battery_White_512.png", ContentKind.Sprite);
            yield return ("ArsenalExtra", UI + "Arsenal/UI_Crosshair_White_512.png", ContentKind.Sprite);
            yield return ("ArsenalExtra", UI + "Arsenal/UI_Key_White_512.png", ContentKind.Sprite);
            yield return ("ArsenalExtra", UI + "Arsenal/UI_Pencil_White_512.png", ContentKind.Sprite);
            yield return ("ArsenalExtra", UI + "Arsenal/UI_Pistol_White_512.png", ContentKind.Sprite);
            yield return ("ArsenalExtra", UI + "Arsenal/UI_Rifle_White_512.png", ContentKind.Sprite);
            yield return ("SharedUI", UI + "Chat/ChatIcon.png", ContentKind.Sprite);
            yield return ("Profile", UI + "Profile/Boy.png", ContentKind.Sprite);
            yield return ("Profile", UI + "Profile/Girl.png", ContentKind.Sprite);
            yield return ("Profile", UI + "Profile/ProfilePaper.png", ContentKind.Sprite);
            yield return ("Profile", UI + "Profile/ProfileTab.png", ContentKind.Sprite);
            yield return ("Profile", UI + "Profile/Signature.png", ContentKind.Sprite);
            yield return ("Settings", UI + "Setting/CrosshairIcon.png", ContentKind.Sprite);
            yield return ("Settings", UI + "Setting/KeybordIcon.png", ContentKind.Sprite);
            yield return ("Settings", UI + "Setting/OperationIcon.png", ContentKind.Sprite);
            yield return ("Settings", UI + "Setting/PictureIcon.png", ContentKind.Sprite);
            yield return ("Settings", UI + "Setting/PrivacyIcon.png", ContentKind.Sprite);
            yield return ("Settings", UI + "Setting/VoiceIcon.png", ContentKind.Sprite);
            yield return ("CustomRoom", UI + "TrainingRange/Copy.png", ContentKind.Sprite);
            yield return ("CustomRoom", UI + "TrainingRange/Invite.png", ContentKind.Sprite);
            yield return ("CustomRoom", UI + "TrainingRange/Swap.png", ContentKind.Sprite);
            yield return ("CustomRoom", UI + "TrainingRange/desert-eagle.png", ContentKind.Sprite);
            yield return ("CustomRoom", UI + "TrainingRange/logout.png", ContentKind.Sprite);
            yield return ("SharedUI", UI + "UI/home-icon.png", ContentKind.Sprite);
            yield return ("SharedUI", UI + "UnifiedLobby/FriendIcon.png", ContentKind.Sprite);
            yield return ("SharedUI", UI + "UnifiedLobby/SettingIcon.png", ContentKind.Sprite);
            yield return ("SharedUI", UI + "UnifiedLobby/chevron_left.png", ContentKind.Sprite);
            yield return ("WardrobeExtra", UI + "Wardrobe/exec-35d900bd-2049-4792-8310-16199bbca8a8.png", ContentKind.Sprite);
            yield return ("WardrobeExtra", UI + "Wardrobe/exec-3e565a64-746e-4fcc-8675-1731f427fd69.png", ContentKind.Sprite);
            yield return ("WardrobeExtra", UI + "Wardrobe/exec-5b4ed225-daaa-43b1-946f-4f1860ba3de1.png", ContentKind.Sprite);
            yield return ("WardrobeExtra", UI + "Wardrobe/exec-6a3348e4-725d-45ad-9e97-4a1e5c2a93f4.png", ContentKind.Sprite);
            yield return ("WardrobeExtra", UI + "Wardrobe/exec-913957b6-fa1b-4385-a4c9-dbb3ea63f3bc.png", ContentKind.Sprite);
            yield return ("WardrobeExtra", UI + "Wardrobe/exec-de7c7a44-c346-45db-9937-2e6607b74924.png", ContentKind.Sprite);
            yield return ("WardrobeExtra", UI + "Wardrobe/exec-f0ab083b-1137-4fcc-a92b-e31fc64d5b2a.png", ContentKind.Sprite);
            yield return ("WardrobeExtra", UI + "Wardrobe/exec-f272c483-0524-4e77-8f61-8e7c11c4e426.png", ContentKind.Sprite);
            yield return ("Lobby", UI + "UnifiedLobby/MapPreview.png", ContentKind.Texture);
            yield return ("Lobby", UI + "UnifiedLobby/desert-eagle.png", ContentKind.Sprite);
            yield return ("Lobby", UI + "UnifiedLobby/EmailIcon.png", ContentKind.Sprite);
            yield return ("Lobby", UI + "UnifiedLobby/List.png", ContentKind.Sprite);
            yield return ("RoomList", UI + "UnifiedLobby/clockwise-rotation.png", ContentKind.Sprite);
            yield return ("RoomList", UI + "UnifiedLobby/Lightning.png", ContentKind.Sprite);
            yield return ("RoomList", UI + "UnifiedLobby/Plus.png", ContentKind.Sprite);
            yield return ("Wardrobe", UI + "Wardrobe/Accessory-1.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Bottom-0.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Bottom-1.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Gloves-1.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Hair-0.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Hair-1.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Hat-1.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/ItemPalette.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Jacket-1.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Jacket-2.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Jacket-3.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Shoes-0.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Shoes-1.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Top-0.png", ContentKind.Texture);
            yield return ("Wardrobe", UI + "Wardrobe/Top-1.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Muzzle-0.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Muzzle-1.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Sight-0.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Sight-1.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Sight-2.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Sight-3.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Sight-4.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Sight-5.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Underbarrel-0.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Underbarrel-1.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Weapon-0.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Weapon-1.png", ContentKind.Texture);
            yield return ("Arsenal", UI + "Arsenal/Weapon-2.png", ContentKind.Texture);
        }
    }
}

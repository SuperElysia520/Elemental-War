using System;
using System.IO;
using FPS.Settings;
using FPS.Training;
using FPS.UI;
using UnityEngine;

/// <summary>在确认新版本前核对场景必须绑定的视图。不会实例化面板或触发账号请求。</summary>
internal static class ScreenContract
{
    internal static void Validate(string name, GameObject prefab)
    {
        bool ready = name switch
        {
            "UnifiedHome" => Has<UnifiedLobbyView>(prefab),
            "RoomPanel" => Has<RoomListView>(prefab),
            "LobbyMenu" => Has<CustomRoomView>(prefab),
            "PersonalHomepage" => Has<ProfilePanelView>(prefab),
            "SettingsPanel" => Has<SettingsPanelView>(prefab),
            "Wardrobe" => Has<WardrobeView>(prefab),
            "WeaponArsenal" => Has<WeaponArsenalView>(prefab),
            "TipMenu" or "ExitMenu" => Has<LobbyDialogView>(prefab),
            "UID" => Has<LobbyIdentityView>(prefab),
            "LobbyMatchBanner" => Has<LobbyMatchBannerView>(prefab),
            "UnifiedTrainingStation" => Has<UnifiedLobbyWeaponPose>(prefab),
            "InitialNamePanel" => Has<InitialNamePanelView>(prefab),
            "TrainingRangeHudCanvas" => Has<TrainingStatsCardView>(prefab) && Has<TrainingArmoryOverlayView>(prefab),
            "ConfiguredCrosshairCanvas" => Has<SettingsGameplayCrosshair>(prefab),
            _ => false
        };
        if (!ready) throw new InvalidDataException("热更界面缺少绑定 " + name);
    }

    private static bool Has<T>(GameObject root) where T : Component =>
        root.GetComponentInChildren<T>(true) != null;
}

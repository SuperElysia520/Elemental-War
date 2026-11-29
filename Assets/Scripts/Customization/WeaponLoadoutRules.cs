using System;
using UnityEngine;

public enum WeaponArsenalTab { Primary, Secondary, Optic, Muzzle, Underbarrel, Ballistics }

[Serializable]
public struct WeaponPresetEntry : IEquatable<WeaponPresetEntry>
{
    public byte primaryWeaponId;
    public byte primarySightId;
    public byte primaryMuzzleId;
    public byte primaryUnderbarrelId;
    public byte sidearmSightId;
    public byte sidearmMuzzleId;
    public byte sidearmUnderbarrelId;

    public bool Equals(WeaponPresetEntry other) =>
        primaryWeaponId == other.primaryWeaponId &&
        primarySightId == other.primarySightId &&
        primaryMuzzleId == other.primaryMuzzleId &&
        primaryUnderbarrelId == other.primaryUnderbarrelId &&
        sidearmSightId == other.sidearmSightId &&
        sidearmMuzzleId == other.sidearmMuzzleId &&
        sidearmUnderbarrelId == other.sidearmUnderbarrelId;

    public override bool Equals(object obj) => obj is WeaponPresetEntry other && Equals(other);
    public override int GetHashCode() =>
        primaryWeaponId | (primarySightId << 2) | (primaryMuzzleId << 5) | (primaryUnderbarrelId << 6) |
        (sidearmSightId << 7) | (sidearmMuzzleId << 10) | (sidearmUnderbarrelId << 11);
}

public static class WeaponLoadoutRules
{
    public const int Marker = 1 << 16;
    public const int PresetCount = 3;

    public static readonly string[] Tabs = { "主武器", "副武器", "光学瞄具", "枪口装置", "战术下挂", "弹道特性" };
    public static readonly string[] PresetNames = { "预设 01", "预设 02", "预设 03" };
    public static readonly string[] SightNames = { "机械瞄具", "红点瞄具 1", "红点瞄具 2", "红点瞄具 3", "全息瞄具", "8 倍狙击镜" };
    public static readonly string[] SightShortNames = { "机瞄", "红点 1", "红点 2", "红点 3", "全息瞄具", "8 倍镜" };
    public static readonly string[] MuzzleNames = { "标准制退器", "战术消音器" };
    public static readonly string[] MuzzleShortNames = { "标准枪口", "战术消音器" };
    public static readonly string[] UnderbarrelNames = { "无下挂", "激光指示器" };
    public static readonly string[] UnderbarrelShortNames = { "无下挂", "激光指示器" };

    public static string WeaponName(byte weaponId) => weaponId == 2 ? "狙击步枪" : weaponId == 1 ? "制式手枪" : "突击步枪";

    public static byte[] SupportedSights(byte weaponId) =>
        weaponId == 1 ? new byte[] { 0, 3 } : new byte[] { 0, 1, 2, 3, 4, 5 };

    public static int ActivePreset(PvpLoadoutData data) =>
        data.weaponMods != 0 ? (data.weaponMods >> 4) & 3 : 0;

    public static byte PrimaryMuzzle(PvpLoadoutData data) =>
        data.weaponMods != 0 ? (byte)(data.weaponMods & 1) : (byte)0;

    public static byte PrimaryUnderbarrel(PvpLoadoutData data) =>
        data.weaponMods != 0 ? (byte)((data.weaponMods >> 1) & 1) : (byte)0;

    public static byte SidearmMuzzle(PvpLoadoutData data) =>
        data.weaponMods != 0 ? (byte)((data.weaponMods >> 2) & 1) : (byte)0;

    public static byte SidearmUnderbarrel(PvpLoadoutData data) =>
        data.weaponMods != 0 ? (byte)((data.weaponMods >> 3) & 1) : (byte)0;

    public static byte WeaponIdForSlot(PvpLoadoutData data, byte slot) =>
        slot == 1 ? (byte)1 : (data.primaryWeaponId == 2 ? (byte)2 : (byte)0);

    public static byte SightForSlot(PvpLoadoutData data, byte slot) =>
        slot == 1 ? (data.sidearmSightId == 3 ? (byte)3 : (byte)0) : (data.primarySightId <= 5 ? data.primarySightId : (byte)0);

    public static byte MuzzleForSlot(PvpLoadoutData data, byte slot) =>
        slot == 1 ? SidearmMuzzle(data) : PrimaryMuzzle(data);

    public static byte UnderbarrelForSlot(PvpLoadoutData data, byte slot) =>
        slot == 1 ? SidearmUnderbarrel(data) : PrimaryUnderbarrel(data);

    public static WeaponPresetEntry DefaultPresetTemplate(PvpLoadoutData baseData, int index)
    {
        if (index == 1)
        {
            return new WeaponPresetEntry
            {
                primaryWeaponId = 2,
                primarySightId = 5,
                primaryMuzzleId = 1,
                primaryUnderbarrelId = 0,
                sidearmSightId = 3,
                sidearmMuzzleId = 0,
                sidearmUnderbarrelId = 1
            };
        }
        if (index == 2)
        {
            return new WeaponPresetEntry
            {
                primaryWeaponId = 0,
                primarySightId = 4,
                primaryMuzzleId = 0,
                primaryUnderbarrelId = 1,
                sidearmSightId = 0,
                sidearmMuzzleId = 1,
                sidearmUnderbarrelId = 0
            };
        }
        return new WeaponPresetEntry
        {
            primaryWeaponId = baseData.primaryWeaponId == 2 ? (byte)2 : (byte)0,
            primarySightId = baseData.primarySightId <= 5 ? baseData.primarySightId : (byte)0,
            primaryMuzzleId = PrimaryMuzzle(baseData),
            primaryUnderbarrelId = PrimaryUnderbarrel(baseData),
            sidearmSightId = baseData.sidearmSightId == 3 ? (byte)3 : (byte)0,
            sidearmMuzzleId = SidearmMuzzle(baseData),
            sidearmUnderbarrelId = SidearmUnderbarrel(baseData)
        };
    }

    public static int PackEntry(WeaponPresetEntry entry)
    {
        int primarySniper = entry.primaryWeaponId == 2 ? 1 : 0;
        int primarySight = Mathf.Clamp(entry.primarySightId, 0, 5);
        int pMuzzle = entry.primaryMuzzleId != 0 ? 1 : 0;
        int pUnder = entry.primaryUnderbarrelId != 0 ? 1 : 0;
        int sideRedDot = entry.sidearmSightId == 3 ? 1 : 0;
        int sMuzzle = entry.sidearmMuzzleId != 0 ? 1 : 0;
        int sUnder = entry.sidearmUnderbarrelId != 0 ? 1 : 0;
        return primarySniper | (primarySight << 1) | (pMuzzle << 4) | (pUnder << 5) |
               (sideRedDot << 6) | (sMuzzle << 7) | (sUnder << 8);
    }

    public static WeaponPresetEntry UnpackEntry(int packed)
    {
        int sight = (packed >> 1) & 7;
        if (sight > 5) sight = 0;
        return new WeaponPresetEntry
        {
            primaryWeaponId = (packed & 1) != 0 ? (byte)2 : (byte)0,
            primarySightId = (byte)sight,
            primaryMuzzleId = (byte)((packed >> 4) & 1),
            primaryUnderbarrelId = (byte)((packed >> 5) & 1),
            sidearmSightId = ((packed >> 6) & 1) != 0 ? (byte)3 : (byte)0,
            sidearmMuzzleId = (byte)((packed >> 7) & 1),
            sidearmUnderbarrelId = (byte)((packed >> 8) & 1)
        };
    }

    public static WeaponPresetEntry GetPreset(PvpLoadoutData data, int presetIndex)
    {
        presetIndex = Mathf.Clamp(presetIndex, 0, PresetCount - 1);
        if (data.weaponMods == 0)
            return DefaultPresetTemplate(data, presetIndex);
        return UnpackEntry((data.weaponPresets >> (9 * presetIndex)) & 0x1FF);
    }

    public static bool Valid(byte primaryWeaponId, byte primarySightId, byte sidearmSightId, int weaponMods, int weaponPresets)
    {
        if (primaryWeaponId != 0 && primaryWeaponId != 2) return false;
        if (primarySightId > 5) return false;
        if (sidearmSightId != 0 && sidearmSightId != 3) return false;
        if (weaponMods == 0) return weaponPresets == 0;
        if ((weaponMods >> 16) != 1 || (weaponMods & 0xFFC0) != 0) return false;
        int active = (weaponMods >> 4) & 3;
        if (active >= PresetCount) return false;
        if (weaponPresets < 0 || (weaponPresets >> 27) != 0) return false;
        for (int p = 0; p < PresetCount; p++)
        {
            int slotBits = (weaponPresets >> (9 * p)) & 0x1FF;
            int sight = (slotBits >> 1) & 7;
            if (sight > 5) return false;
        }
        WeaponPresetEntry current = UnpackEntry((weaponPresets >> (9 * active)) & 0x1FF);
        return current.primaryWeaponId == primaryWeaponId &&
               current.primarySightId == primarySightId &&
               current.sidearmSightId == sidearmSightId &&
               current.primaryMuzzleId == (weaponMods & 1) &&
               current.primaryUnderbarrelId == ((weaponMods >> 1) & 1) &&
               current.sidearmMuzzleId == ((weaponMods >> 2) & 1) &&
               current.sidearmUnderbarrelId == ((weaponMods >> 3) & 1);
    }

    private static PvpLoadoutData EnsureExtended(PvpLoadoutData data)
    {
        if (data.weaponMods != 0 && Valid(data.primaryWeaponId, data.primarySightId, data.sidearmSightId, data.weaponMods, data.weaponPresets))
            return data;

        data = data.Sanitized();
        int presets = 0;
        for (int p = 0; p < PresetCount; p++)
            presets |= PackEntry(DefaultPresetTemplate(data, p)) << (9 * p);
        data.weaponPresets = presets;
        data.weaponMods = Marker;
        return ApplyEntryToActive(data, 0, DefaultPresetTemplate(data, 0));
    }

    private static PvpLoadoutData ApplyEntryToActive(PvpLoadoutData data, int activePreset, WeaponPresetEntry entry)
    {
        activePreset = Mathf.Clamp(activePreset, 0, PresetCount - 1);
        int packed = PackEntry(entry);
        int presets = data.weaponPresets & ~(0x1FF << (9 * activePreset));
        presets |= packed << (9 * activePreset);

        data.primaryWeaponId = entry.primaryWeaponId == 2 ? (byte)2 : (byte)0;
        data.primarySightId = entry.primarySightId <= 5 ? entry.primarySightId : (byte)0;
        data.sidearmSightId = entry.sidearmSightId == 3 ? (byte)3 : (byte)0;
        data.weaponPresets = presets;
        data.weaponMods = Marker |
                          (entry.primaryMuzzleId != 0 ? 1 : 0) |
                          ((entry.primaryUnderbarrelId != 0 ? 1 : 0) << 1) |
                          ((entry.sidearmMuzzleId != 0 ? 1 : 0) << 2) |
                          ((entry.sidearmUnderbarrelId != 0 ? 1 : 0) << 3) |
                          (activePreset << 4);
        return data;
    }

    public static PvpLoadoutData SelectPreset(PvpLoadoutData data, int presetIndex)
    {
        presetIndex = Mathf.Clamp(presetIndex, 0, PresetCount - 1);
        var extended = EnsureExtended(data);
        var target = GetPreset(extended, presetIndex);
        return ApplyEntryToActive(extended, presetIndex, target);
    }

    public static PvpLoadoutData SetPrimaryWeapon(PvpLoadoutData data, byte primaryWeaponId)
    {
        if (primaryWeaponId != 0 && primaryWeaponId != 2) return data;
        if (data.weaponMods == 0)
        {
            data.primaryWeaponId = primaryWeaponId;
            return data.Sanitized();
        }
        var extended = EnsureExtended(data);
        int active = ActivePreset(extended);
        var entry = GetPreset(extended, active);
        entry.primaryWeaponId = primaryWeaponId;
        return ApplyEntryToActive(extended, active, entry);
    }

    public static PvpLoadoutData SetSight(PvpLoadoutData data, byte weaponSlot, byte sightId)
    {
        if (weaponSlot == 1 && sightId != 0 && sightId != 3) return data;
        if (weaponSlot != 1 && sightId > 5) return data;
        if (data.weaponMods == 0)
        {
            if (weaponSlot == 1) data.sidearmSightId = sightId;
            else data.primarySightId = sightId;
            return data.Sanitized();
        }
        var extended = EnsureExtended(data);
        int active = ActivePreset(extended);
        var entry = GetPreset(extended, active);
        if (weaponSlot == 1) entry.sidearmSightId = sightId;
        else entry.primarySightId = sightId;
        return ApplyEntryToActive(extended, active, entry);
    }

    public static PvpLoadoutData SetMuzzle(PvpLoadoutData data, byte weaponSlot, byte muzzleId)
    {
        muzzleId = muzzleId != 0 ? (byte)1 : (byte)0;
        if (data.weaponMods == 0 && muzzleId == 0) return data;
        var extended = EnsureExtended(data);
        int active = ActivePreset(extended);
        var entry = GetPreset(extended, active);
        if (weaponSlot == 1) entry.sidearmMuzzleId = muzzleId;
        else entry.primaryMuzzleId = muzzleId;
        return ApplyEntryToActive(extended, active, entry);
    }

    public static PvpLoadoutData SetUnderbarrel(PvpLoadoutData data, byte weaponSlot, byte underbarrelId)
    {
        underbarrelId = underbarrelId != 0 ? (byte)1 : (byte)0;
        if (data.weaponMods == 0 && underbarrelId == 0) return data;
        var extended = EnsureExtended(data);
        int active = ActivePreset(extended);
        var entry = GetPreset(extended, active);
        if (weaponSlot == 1) entry.sidearmUnderbarrelId = underbarrelId;
        else entry.primaryUnderbarrelId = underbarrelId;
        return ApplyEntryToActive(extended, active, entry);
    }

    public static float EffectiveAimDuration(PvpWeaponDefinition def, byte muzzleId) =>
        (def != null ? def.aimDuration : 0.2f) + (muzzleId == 1 ? 0.02f : 0f);

    public static float EffectiveMuzzleVelocity(PvpWeaponDefinition def, byte muzzleId) =>
        (def != null ? def.muzzleVelocity : 550f) * (muzzleId == 1 ? 1.05f : 1f);

    public static float EffectiveRecoilMultiplier(byte muzzleId) =>
        muzzleId == 1 ? 0.90f : 1f;

    public static float EffectiveHipSpreadMultiplier(byte underbarrelId, bool laserActive) =>
        underbarrelId == 1 && laserActive ? 0.75f : 1f;

    public static float EffectiveAudioDistanceMultiplier(byte muzzleId) =>
        muzzleId == 1 ? 0.55f : 1f;
}

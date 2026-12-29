using UnityEngine;

public static class PvpWeaponCatalog
{
    private static readonly string[] Names = { "AssaultRifle", "Pistol", "Sniper" };
    private static readonly PvpWeaponDefinition[] Cache = new PvpWeaponDefinition[3];

    private static GameObject[] _casings;

    internal static void Install(PvpWeaponDefinition[] definitions, GameObject[] casings)
    {
        _casings = casings;
        definitions.CopyTo(Cache, 0);
    }

    internal static GameObject Casing(byte id) => _casings != null ? _casings[id] : null;

    public static PvpWeaponDefinition Get(byte weaponId)
    {
        int index = weaponId < Names.Length ? weaponId : 0;
        if (Cache[index] == null)
            Cache[index] = Resources.Load<PvpWeaponDefinition>("PvpWeapons/Definitions/" + Names[index]);
        return Cache[index];
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        _casings = null;
        for (int i = 0; i < Cache.Length; i++) Cache[i] = null;
#if UNITY_EDITOR
        WeaponMedia.ConfigurePreview();
#endif
    }
}

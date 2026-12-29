using System.Threading.Tasks;
using FPS.Resource;
using UnityEngine;

/// <summary>在创建枪械之前绑定音效和弹壳。战斗参数、音效时间轴和子弹判定仍取自原定义。</summary>
internal static class WeaponMedia
{
    internal static async Task PrepareAsync(GameResources assets)
    {
        var clips = new AudioClip[PanelCatalog.WeaponClips.Length];
        var definitions = new PvpWeaponDefinition[PanelCatalog.WeaponCount];
        var casings = new GameObject[definitions.Length];
        for (int i = 0; i < clips.Length; i++)
            clips[i] = await assets.LoadAsync<AudioClip>(PanelCatalog.WeaponClips[i]);
        for (byte i = 0; i < definitions.Length; i++)
        {
            casings[i] = await assets.LoadAsync<GameObject>(PanelCatalog.Casings[i]);
            if (!casings[i].TryGetComponent<Rigidbody>(out _))
                throw new System.IO.InvalidDataException("弹壳缺少刚体 " + PanelCatalog.Casings[i]);
            definitions[i] = Object.Instantiate(PvpWeaponCatalog.Get(i));
        }
        BindSounds(definitions, clips);
        PvpWeaponCatalog.Install(definitions, casings);
    }

#if UNITY_EDITOR
    internal static void ConfigurePreview()
    {
        var definitions = new PvpWeaponDefinition[PanelCatalog.WeaponCount];
        var casings = new GameObject[definitions.Length];
        for (int i = 0; i < definitions.Length; i++)
        {
            definitions[i] = Object.Instantiate(PvpWeaponCatalog.Get((byte)i));
            casings[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PanelCatalog.Casings[i]);
        }
        var clips = System.Array.ConvertAll(PanelCatalog.WeaponClips,
            path => UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path));
        BindSounds(definitions, clips);
        PvpWeaponCatalog.Install(definitions, casings);
    }
#endif
    private static void BindSounds(PvpWeaponDefinition[] definitions, AudioClip[] clips)
    {
        definitions[0].fireClip = clips[0];
        definitions[0].reloadCues[0].clip = clips[1];
        definitions[0].reloadCues[1].clip = clips[2];
        definitions[0].emptyReloadCues[0].clip = clips[1];
        definitions[0].emptyReloadCues[1].clip = clips[2];
        definitions[0].equipCues[0].clip = clips[3];
        definitions[1].fireClip = clips[4];
        definitions[1].reloadCues[0].clip = clips[5];
        definitions[1].reloadCues[1].clip = clips[6];
        definitions[1].emptyReloadCues[0].clip = clips[5];
        definitions[1].emptyReloadCues[1].clip = clips[6];
        definitions[1].equipCues[0].clip = clips[7];
        definitions[2].fireClip = clips[8];
        definitions[2].fireCues[0].clip = clips[9];
        definitions[2].fireCues[1].clip = clips[10];
        definitions[2].reloadCues[0].clip = clips[1];
        definitions[2].reloadCues[1].clip = clips[2];
        definitions[2].emptyReloadCues[0].clip = clips[1];
        definitions[2].emptyReloadCues[1].clip = clips[2];
        definitions[2].equipCues[0].clip = clips[11];
    }
}

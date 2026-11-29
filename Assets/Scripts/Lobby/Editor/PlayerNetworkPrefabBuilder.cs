using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一键从现有角色预制体生成 PVP 网络玩家预制体（含 PvpPlayerCombat），
/// 并注册进 DefaultNetworkPrefabs.asset。
/// 菜单: 联机 > 生成联机玩家预制体
/// 说明：原预制体不动；静态展示实例照旧用原预制体。
/// </summary>
public static class PlayerNetworkPrefabBuilder
{
    private const string SourceDir = "Assets/Prefabs";
    // 必须是 Assets/Resources/（复数），否则 Resources.Load 找不到
    private const string PvpOutDir = "Assets/Resources/Players/PVP";
    private const string DefaultPrefabsPath = "Assets/DefaultNetworkPrefabs.asset";
    private const string DemoBloodImpactPath =
        "Assets/Resources/PvpWeapons/Effects/BloodImpact.prefab";
    private const string HeadshotReceivedSoundPath =
        "Assets/Resource/Audio/爆头 击中头盔 钢盔命中 射击反馈.mp3";

    private static readonly string[] Names = { "Lumine", "Furina", "Aether" };

    [MenuItem("联机/生成联机玩家预制体")]
    public static void Build()
    {
        Directory.CreateDirectory(PvpOutDir);
        var list = LoadOrCreateList();

        foreach (var name in Names)
        {
            string srcPath = $"{SourceDir}/{name}.prefab";
            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(srcPath);
            if (src == null)
            {
                Debug.LogError("[联机] 找不到源预制体: " + srcPath);
                continue;
            }

            // 1. 给源预制体加 HideInMultiplayer：联机时隐藏场景里固定摆放的角色实例，
            //    无网络时是空操作。网络副本因带 NetworkObject 会被组件内部跳过。
            GameObject srcInst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            if (srcInst.GetComponent<HideInMultiplayer>() == null)
                srcInst.AddComponent<HideInMultiplayer>();
            PrefabUtility.SaveAsPrefabAsset(srcInst, srcPath);
            Object.DestroyImmediate(srcInst);
            src = AssetDatabase.LoadAssetAtPath<GameObject>(srcPath);

            // 2. 从源角色生成 PVP 网络玩家副本。
            GameObject pvpInst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            pvpInst.name = name + "_PVP_Net";
            ConfigureNetworkPlayer(pvpInst);
            PvpPlayerCombat pvpCombat = pvpInst.GetComponent<PvpPlayerCombat>();
            if (pvpCombat == null)
                pvpCombat = pvpInst.AddComponent<PvpPlayerCombat>();
            ConfigurePvpHitFeedback(pvpCombat);

            string pvpOutPath = $"{PvpOutDir}/{name}_PVP_Net.prefab";
            PrefabUtility.SaveAsPrefabAsset(pvpInst, pvpOutPath);
            Object.DestroyImmediate(pvpInst);

            GameObject pvpOutPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(pvpOutPath);
            AddToList(list, pvpOutPrefab);
        }

        EditorUtility.SetDirty(list);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[联机] PVP 玩家网络预制体已生成并注册。\n（源预制体已加 HideInMultiplayer，联机时会自动隐藏场景角色实例）");
    }

    private static void ConfigureNetworkPlayer(GameObject instance)
    {
        if (instance.GetComponent<NetworkObject>() == null)
            instance.AddComponent<NetworkObject>();
        if (instance.GetComponent<OwnerNetworkTransform>() == null)
            instance.AddComponent<OwnerNetworkTransform>();

        PlayerNetworkSync sync = instance.GetComponent<PlayerNetworkSync>();
        if (sync == null)
            sync = instance.AddComponent<PlayerNetworkSync>();
        sync.playerModel = instance.GetComponent<PlayerModel>();
    }

    private static void ConfigurePvpHitFeedback(PvpPlayerCombat combat)
    {
        if (combat == null)
            return;

        GameObject demoBlood = AssetDatabase.LoadAssetAtPath<GameObject>(DemoBloodImpactPath);
        combat.bodyBloodImpactPrefab = demoBlood;
        combat.headBloodImpactPrefab = demoBlood;
        combat.bodyBloodScale = 1f;
        combat.headshotBloodScale = 1.65f;
        combat.headshotReceivedSound = AssetDatabase.LoadAssetAtPath<AudioClip>(HeadshotReceivedSoundPath);
        combat.bloodImpactLifetime = 3f;
        combat.headshotReceivedVolume = 1f;
    }

    private static NetworkPrefabsList LoadOrCreateList()
    {
        var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(DefaultPrefabsPath);
        if (list == null)
        {
            list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            AssetDatabase.CreateAsset(list, DefaultPrefabsPath);
        }
        return list;
    }

    private static void AddToList(NetworkPrefabsList list, GameObject prefab)
    {
        if (prefab == null)
            return;
        if (!list.Contains(prefab))
            list.Add(new NetworkPrefab { Prefab = prefab, Override = NetworkPrefabOverride.None });
    }
}

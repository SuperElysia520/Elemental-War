using System.Collections.Generic;
using FPS.Training;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using ArenaMaterialKit = TrainingRangeArenaPrimitives.ArenaMaterialKit;
using BoxBuildSpec = TrainingRangeArenaPrimitives.BoxBuildSpec;

/// <summary>靶场四大练枪训练区（压枪弹道墙、机械翻转靶、静态假人区、往返移动假人区）组装器。</summary>
internal static class TrainingRangeArenaGeometryBuilder
{
    private const string FLIP_TARGET_PREFAB_PATH = "Assets/Plugins/Low Poly FPS Pack/Demo_Scenes/Prefabs/Target.prefab";
    private const string WOOD_BOX_PREFAB_PATH = "Assets/Plugins/Low Poly FPS Pack/Demo_Scenes/Prefabs/Wood Box.prefab";
    private const string SAND_BAG_PREFAB_PATH = "Assets/Plugins/Low Poly FPS Pack/Demo_Scenes/Prefabs/Sand Bag.prefab";

    internal struct BuiltArenaNodes
    {
        public Transform PlayerSpawn;
        public Transform ArmoryAnchor;
        public TrainingBotSpawnPoint[] BotPoints;
        public TrainingFlipTargetView[] FlipTargets;
        public TrainingRecoilWallView[] RecoilWalls;
    }

    private readonly struct BotMarkerSpec
    {
        public string NodeName { get; }
        public string DisplayLabel { get; }
        public Vector3 Position { get; }
        public Vector3 PatrolOffset { get; }

        public BotMarkerSpec(string nodeName, string displayLabel, Vector3 position, Vector3 patrolOffset)
        {
            NodeName = nodeName;
            DisplayLabel = displayLabel;
            Position = position;
            PatrolOffset = patrolOffset;
        }
    }

    public static BuiltArenaNodes BuildArena(Scene targetScene, TMP_FontAsset font)
    {
        ArenaMaterialKit kit = TrainingRangeArenaPrimitives.CreateMaterialKit(font);

        GameObject arenaRoot = new GameObject("TrainingRangeArena");
        SceneManager.MoveGameObjectToScene(arenaRoot, targetScene);
        Transform root = arenaRoot.transform;

        TrainingRangeArenaPrimitives.BuildFloorAndPerimeter(root, in kit);
        TrainingRangeArenaPrimitives.BuildDistanceMarkers(root, in kit);
        Transform playerSpawn = TrainingRangeArenaPrimitives.CreateMarker(root, "PlayerSpawnPoint", new Vector3(0f, 0.16f, -3.6f), Quaternion.identity);
        Transform armoryAnchor = TrainingRangeArenaPrimitives.BuildArmoryStation(root, in kit);

        List<TrainingRecoilWallView> recoilWalls = BuildRecoilGridWalls(root, in kit);
        List<TrainingFlipTargetView> flipTargets = BuildFlipTargetLane(root, in kit);
        List<TrainingBotSpawnPoint> botPoints = new List<TrainingBotSpawnPoint>(12);
        BuildStaticBotZone(root, in kit, botPoints);
        BuildMovingBotZone(root, in kit, botPoints);

        return new BuiltArenaNodes
        {
            PlayerSpawn = playerSpawn,
            ArmoryAnchor = armoryAnchor,
            BotPoints = botPoints.ToArray(),
            FlipTargets = flipTargets.ToArray(),
            RecoilWalls = recoilWalls.ToArray()
        };
    }

    private static List<TrainingRecoilWallView> BuildRecoilGridWalls(Transform root, in ArenaMaterialKit kit)
    {
        Transform folder = new GameObject("RecoilSprayWalls").transform;
        folder.SetParent(root, false);
        return new List<TrainingRecoilWallView>(2)
        {
            BuildSingleRecoilWall(folder, in kit, new Vector3(-14.5f, 0f, 10f), "10M 压枪弹道墙"),
            BuildSingleRecoilWall(folder, in kit, new Vector3(-20.5f, 0f, 20f), "20M 压枪弹道墙")
        };
    }

    private static TrainingRecoilWallView BuildSingleRecoilWall(Transform parent, in ArenaMaterialKit kit, Vector3 basePos, string label)
    {
        BoxBuildSpec boardSpec = new BoxBuildSpec("RecoilWall_" + label, basePos + new Vector3(0f, 1.85f, 0f), new Vector3(3.8f, 3.6f, 0.18f));
        GameObject board = TrainingRangeArenaPrimitives.CreateBox(parent, in boardSpec, kit.RecoilBoard);
        TrainingRecoilWallView wallView = board.AddComponent<TrainingRecoilWallView>();
        for (int i = -3; i <= 3; i++)
        {
            BoxBuildSpec vSpec = new BoxBuildSpec("VGrid", basePos + new Vector3(i * 0.5f, 1.85f, -0.095f), new Vector3(0.015f, 3.4f, 0.01f), false);
            BoxBuildSpec hSpec = new BoxBuildSpec("HGrid", basePos + new Vector3(0f, 1.85f + i * 0.5f, -0.095f), new Vector3(3.6f, 0.015f, 0.01f), false);
            TrainingRangeArenaPrimitives.CreateBox(parent, in vSpec, kit.CyanLine);
            TrainingRangeArenaPrimitives.CreateBox(parent, in hSpec, kit.CyanLine);
        }
        BoxBuildSpec headSpec = new BoxBuildSpec("HeadLevelLine", basePos + new Vector3(0f, 1.48f, -0.10f), new Vector3(3.7f, 0.03f, 0.01f), false);
        TrainingRangeArenaPrimitives.CreateBox(parent, in headSpec, kit.GoldLine);
        TrainingRangeArenaPrimitives.CreateWorldText(parent, kit.Font, label, new Vector4(basePos.x, basePos.y + 3.95f, basePos.z, 3.0f));
        return wallView;
    }

    private static List<TrainingFlipTargetView> BuildFlipTargetLane(Transform root, in ArenaMaterialKit kit)
    {
        Transform folder = new GameObject("MechanicalFlipTargets").transform;
        folder.SetParent(root, false);
        GameObject targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FLIP_TARGET_PREFAB_PATH);
        Vector3[] spots =
        {
            new Vector3(-9.5f, 0f, 8f), new Vector3(-7.8f, 0f, 10f),
            new Vector3(-10.5f, 0f, 14f), new Vector3(-8.2f, 0f, 16f), new Vector3(-9.4f, 0f, 22f)
        };

        List<TrainingFlipTargetView> views = new List<TrainingFlipTargetView>(spots.Length);
        for (int i = 0; i < spots.Length; i++)
        {
            GameObject instance = SpawnOrCreateFlipTarget(folder, targetPrefab, spots[i], in kit);
            instance.name = $"FlipTarget_{i + 1}";
            if (!instance.TryGetComponent(out TrainingFlipTargetView flipView))
                flipView = instance.AddComponent<TrainingFlipTargetView>();
            views.Add(flipView);
        }
        return views;
    }

    private static GameObject SpawnOrCreateFlipTarget(Transform parent, GameObject prefab, Vector3 pos, in ArenaMaterialKit kit)
    {
        if (prefab != null)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 180f, 0f));
            TrainingRangeArenaPrimitives.UpgradeLegacyRenderersToUrp(inst, kit.LowPolyProps);
            return inst;
        }
        GameObject fallback = TrainingRangeArenaPrimitives.CreateBox(
            parent, new BoxBuildSpec("FallbackTarget", pos + new Vector3(0f, 0.85f, 0f), new Vector3(0.7f, 1.3f, 0.08f)), kit.Cover);
        TrainingRangeArenaPrimitives.CreateBox(
            fallback.transform, new BoxBuildSpec("Bullseye", new Vector3(0f, 0.25f, -0.05f), new Vector3(0.32f, 0.32f, 0.02f), false), kit.GoldLine);
        return fallback;
    }

    private static void BuildStaticBotZone(Transform root, in ArenaMaterialKit kit, List<TrainingBotSpawnPoint> collector)
    {
        Transform folder = new GameObject("StaticEnemyZone").transform;
        folder.SetParent(root, false);

        collector.Add(CreateBotPoint(folder, new BotMarkerSpec("StaticBot_8m_Close", "近距静态靶", new Vector3(-2.6f, 0.02f, 8f), Vector3.zero)));
        collector.Add(CreateBotPoint(folder, new BotMarkerSpec("StaticBot_15m_Mid", "中距静态靶", new Vector3(1.4f, 0.02f, 15f), Vector3.zero)));

        TrainingRangeArenaPrimitives.TrySpawnDecorPrefab(WOOD_BOX_PREFAB_PATH, folder, new Vector4(4.8f, 0f, 16.9f, 0f), kit.LowPolyProps);
        TrainingRangeArenaPrimitives.CreateBox(folder, new BoxBuildSpec("HeadglitchCover_18m", new Vector3(4.8f, 0.56f, 16.9f), new Vector3(1.55f, 1.12f, 0.68f)), kit.Cover);
        collector.Add(CreateBotPoint(folder, new BotMarkerSpec("StaticBot_18m_Headglitch", "掩体头皮靶", new Vector3(4.8f, 0.02f, 18f), Vector3.zero)));

        TrainingRangeArenaPrimitives.CreateBox(folder, new BoxBuildSpec("LeanPillar_25m", new Vector3(-2.1f, 1.1f, 24.2f), new Vector3(0.85f, 2.2f, 0.85f)), kit.Cover);
        collector.Add(CreateBotPoint(folder, new BotMarkerSpec("StaticBot_25m_Pillar", "侧探静态靶", new Vector3(-1.35f, 0.02f, 25.2f), Vector3.zero)));

        TrainingRangeArenaPrimitives.CreateBox(folder, new BoxBuildSpec("HighPlatform_40m", new Vector3(2.5f, 1.1f, 40f), new Vector3(4.6f, 2.2f, 3.6f)), kit.Cover);
        collector.Add(CreateBotPoint(folder, new BotMarkerSpec("StaticBot_40m_HighGround", "高台远距靶", new Vector3(2.5f, 2.22f, 39.5f), Vector3.zero)));
    }

    private static void BuildMovingBotZone(Transform root, in ArenaMaterialKit kit, List<TrainingBotSpawnPoint> collector)
    {
        Transform folder = new GameObject("MovingEnemyZone").transform;
        folder.SetParent(root, false);

        AddPatrolTrackVisual(folder, new Vector3(8.0f, 0.01f, 11f), 6.0f, in kit);
        collector.Add(CreateBotPoint(folder, new BotMarkerSpec("MovingBot_11m_CloseStrafe", "近距横移靶", new Vector3(8.0f, 0.02f, 11f), new Vector3(-6.0f, 0f, 0f))));

        AddPatrolTrackVisual(folder, new Vector3(9.0f, 0.01f, 19f), 9.0f, in kit);
        collector.Add(CreateBotPoint(folder, new BotMarkerSpec("MovingBot_19m_MidTrack", "中距跟枪靶", new Vector3(9.0f, 0.02f, 19f), new Vector3(-9.0f, 0f, 0f))));

        TrainingRangeArenaPrimitives.CreateBox(folder, new BoxBuildSpec("MidCrossOcclusionPillar", new Vector3(14.0f, 1.1f, 26.8f), new Vector3(1.2f, 2.2f, 0.8f)), kit.Cover);
        AddPatrolTrackVisual(folder, new Vector3(8.5f, 0.01f, 28f), 11.0f, in kit);
        collector.Add(CreateBotPoint(folder, new BotMarkerSpec("MovingBot_28m_CoverCross", "过掩体移动靶", new Vector3(8.5f, 0.02f, 28f), new Vector3(-11.0f, 0f, 0f))));

        AddPatrolTrackVisual(folder, new Vector3(8.0f, 0.01f, 38f), 14.0f, in kit);
        collector.Add(CreateBotPoint(folder, new BotMarkerSpec("MovingBot_38m_LongLead", "远距提前量靶", new Vector3(8.0f, 0.02f, 38f), new Vector3(-14.0f, 0f, 0f))));
    }

    private static void AddPatrolTrackVisual(Transform parent, Vector3 startWorld, float widthX, in ArenaMaterialKit kit)
    {
        BoxBuildSpec railSpec = new BoxBuildSpec("PatrolRail", startWorld + new Vector3(widthX * 0.5f, 0f, 0f), new Vector3(widthX, 0.02f, 0.14f), false);
        TrainingRangeArenaPrimitives.CreateBox(parent, in railSpec, kit.CyanLine);
        TrainingRangeArenaPrimitives.TrySpawnDecorPrefab(SAND_BAG_PREFAB_PATH, parent, new Vector4(startWorld.x - 0.4f, startWorld.y, startWorld.z, 0f), kit.LowPolyProps);
    }

    private static TrainingBotSpawnPoint CreateBotPoint(Transform parent, in BotMarkerSpec spec)
    {
        Quaternion facePlayer = Quaternion.Euler(0f, 180f, 0f);
        Transform marker = TrainingRangeArenaPrimitives.CreateMarker(parent, spec.NodeName, spec.Position, facePlayer);
        TrainingBotSpawnPoint point = marker.gameObject.AddComponent<TrainingBotSpawnPoint>();
        bool isMoving = spec.PatrolOffset.sqrMagnitude > 0.01f;
        point.ConfigureForEditor(isMoving, spec.PatrolOffset, 0.22f, spec.DisplayLabel);
        return point;
    }
}

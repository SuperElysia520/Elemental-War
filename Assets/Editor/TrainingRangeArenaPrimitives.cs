using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>靶场编辑器材质资产与基础空间图元（地面、围墙、距离线、整备台、3D 标牌）构建辅助类。</summary>
internal static class TrainingRangeArenaPrimitives
{
    public const string MAT_FOLDER = "Assets/Resource/TrainingRange/Materials";
    public const string AMMO_BOX_PREFAB_PATH = "Assets/Plugins/Low Poly FPS Pack/Demo_Scenes/Prefabs/Ammo Box.prefab";
    private const string LOW_POLY_PROP_TEX_GUID = "51db2eaa32eff334a9a463b185f054bc";

    internal struct ArenaMaterialKit
    {
        public Material Floor;
        public Material Deck;
        public Material Wall;
        public Material Cover;
        public Material CyanLine;
        public Material GoldLine;
        public Material RecoilBoard;
        public Material LowPolyProps;
        public TMP_FontAsset Font;
    }

    internal readonly struct BoxBuildSpec
    {
        public string Name { get; }
        public Vector3 LocalPosition { get; }
        public Vector3 LocalScale { get; }
        public bool HasCollider { get; }

        public BoxBuildSpec(string name, Vector3 localPosition, Vector3 localScale, bool hasCollider = true)
        {
            Name = name;
            LocalPosition = localPosition;
            LocalScale = localScale;
            HasCollider = hasCollider;
        }
    }

    public static ArenaMaterialKit CreateMaterialKit(TMP_FontAsset font)
    {
        Directory.CreateDirectory(MAT_FOLDER);
        return new ArenaMaterialKit
        {
            Floor = EnsureMaterial("RangeSlateFloor.mat", new Color(0.16f, 0.19f, 0.24f), false),
            Deck = EnsureMaterial("RangeBoothDeck.mat", new Color(0.22f, 0.26f, 0.32f), false),
            Wall = EnsureMaterial("RangePerimeterWall.mat", new Color(0.25f, 0.29f, 0.35f), false),
            Cover = EnsureMaterial("RangeTacticalCover.mat", new Color(0.32f, 0.37f, 0.44f), false),
            CyanLine = EnsureMaterial("RangeCyanLine.mat", new Color(0.20f, 0.85f, 0.98f), true),
            GoldLine = EnsureMaterial("RangeGoldLine.mat", new Color(0.98f, 0.80f, 0.24f), true),
            RecoilBoard = EnsureMaterial("RangeRecoilBoard.mat", new Color(0.09f, 0.12f, 0.17f), false),
            LowPolyProps = EnsureLowPolyPropMaterial("RangeLowPolyPropsUrp.mat"),
            Font = font
        };
    }

    public static void BuildFloorAndPerimeter(Transform root, in ArenaMaterialKit kit)
    {
        CreateBox(root, new BoxBuildSpec("MainFloor", new Vector3(0f, -0.25f, 20f), new Vector3(56f, 0.5f, 62f)), kit.Floor);
        CreateBox(root, new BoxBuildSpec("ShootingBoothDeck", new Vector3(0f, 0.06f, -4.5f), new Vector3(20f, 0.12f, 9f)), kit.Deck);
        CreateBox(root, new BoxBuildSpec("FiringLineCurb", new Vector3(0f, 0.14f, 0f), new Vector3(20f, 0.06f, 0.22f), false), kit.GoldLine);

        CreateBox(root, new BoxBuildSpec("BackstopWall", new Vector3(0f, 4.5f, 49f), new Vector3(56f, 9.5f, 1f)), kit.Wall);
        CreateBox(root, new BoxBuildSpec("RearWall", new Vector3(0f, 3.5f, -9.5f), new Vector3(56f, 7.5f, 1f)), kit.Wall);
        CreateBox(root, new BoxBuildSpec("LeftPerimeterWall", new Vector3(-27.5f, 4.5f, 20f), new Vector3(1f, 9.5f, 60f)), kit.Wall);
        CreateBox(root, new BoxBuildSpec("RightPerimeterWall", new Vector3(27.5f, 4.5f, 20f), new Vector3(1f, 9.5f, 60f)), kit.Wall);
    }

    public static void BuildDistanceMarkers(Transform root, in ArenaMaterialKit kit)
    {
        Transform folder = new GameObject("DistanceMarkers").transform;
        folder.SetParent(root, false);
        int[] distances = { 5, 10, 15, 25, 40 };
        for (int i = 0; i < distances.Length; i++)
        {
            float z = distances[i];
            CreateBox(folder, new BoxBuildSpec($"Line_{distances[i]}m", new Vector3(0f, 0.008f, z), new Vector3(48f, 0.015f, 0.09f), false), kit.CyanLine);
            CreateWorldText(folder, kit.Font, $"{distances[i]}M", new Vector4(-6.8f, 0.45f, z, 4.2f));
            CreateWorldText(folder, kit.Font, $"{distances[i]}M", new Vector4(6.8f, 0.45f, z, 4.2f));
        }
    }

    public static Transform BuildArmoryStation(Transform root, in ArenaMaterialKit kit)
    {
        Transform station = CreateMarker(root, "ArmoryWeaponStation", new Vector3(-4.8f, 0.12f, -1.4f), Quaternion.Euler(0f, -55f, 0f));
        CreateBox(station, new BoxBuildSpec("ArmoryBench", new Vector3(0f, 0.48f, 0f), new Vector3(2.4f, 0.96f, 1.0f)), kit.Cover);
        CreateBox(station, new BoxBuildSpec("BenchTopAccent", new Vector3(0f, 0.97f, -0.46f), new Vector3(2.4f, 0.03f, 0.06f), false), kit.CyanLine);
        TrySpawnDecorPrefab(AMMO_BOX_PREFAB_PATH, station, new Vector4(-0.65f, 0.98f, 0f, 15f), kit.LowPolyProps);
        TrySpawnDecorPrefab(AMMO_BOX_PREFAB_PATH, station, new Vector4(0.55f, 0.98f, 0.05f, -20f), kit.LowPolyProps);
        TextMeshPro sign = CreateWorldText(station, kit.Font, "武器整备台 [H]\n自由换枪与配件", new Vector4(0f, 1.62f, 0f, 2.5f));
        sign.color = PvpDarkGlassTheme.AccentGold;
        return station;
    }

    public static Transform CreateMarker(Transform parent, string name, Vector3 pos, Quaternion rot)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);
        return go.transform;
    }

    public static GameObject CreateBox(Transform parent, in BoxBuildSpec spec, Material mat)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = spec.Name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = spec.LocalPosition;
        cube.transform.localScale = spec.LocalScale;
        if (!spec.HasCollider && cube.TryGetComponent(out Collider col))
            Object.DestroyImmediate(col);
        if (mat != null && cube.TryGetComponent(out MeshRenderer mr))
            mr.sharedMaterial = mat;
        return cube;
    }

    public static TextMeshPro CreateWorldText(Transform parent, TMP_FontAsset font, string text, Vector4 posAndFontSize)
    {
        GameObject go = new GameObject("Sign_" + text.Replace('\n', '_'));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(posAndFontSize.x, posAndFontSize.y, posAndFontSize.z);
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = posAndFontSize.w;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = PvpDarkGlassTheme.AccentCyan;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        return tmp;
    }

    public static bool TrySpawnDecorPrefab(string path, Transform parent, Vector4 localPosAndYaw, Material urpPropFallback)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) return false;
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        Vector3 localPos = new Vector3(localPosAndYaw.x, localPosAndYaw.y, localPosAndYaw.z);
        inst.transform.SetLocalPositionAndRotation(localPos, Quaternion.Euler(0f, localPosAndYaw.w, 0f));
        UpgradeLegacyRenderersToUrp(inst, urpPropFallback);
        return true;
    }

    public static void UpgradeLegacyRenderersToUrp(GameObject instance, Material urpPropMaterial)
    {
        if (instance == null || urpPropMaterial == null) return;
        MeshRenderer[] renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material current = renderers[i].sharedMaterial;
            bool isUrp = current != null && current.shader != null &&
                         current.shader.name.StartsWith("Universal Render Pipeline");
            if (!isUrp)
                renderers[i].sharedMaterial = urpPropMaterial;
        }
    }

    private static Material EnsureMaterial(string fileName, Color color, bool isUnlit)
    {
        string path = MAT_FOLDER + "/" + fileName;
        Shader shader = isUnlit
            ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"))
            : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew) mat = new Material(shader);
        else mat.shader = shader;
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (!isUnlit && mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.22f);
        if (isNew) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material EnsureLowPolyPropMaterial(string fileName)
    {
        Material mat = EnsureMaterial(fileName, Color.white, false);
        string texPath = AssetDatabase.GUIDToAssetPath(LOW_POLY_PROP_TEX_GUID);
        Texture2D paletteTex = string.IsNullOrEmpty(texPath) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (paletteTex != null)
        {
            mat.mainTexture = paletteTex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", paletteTex);
        }
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}

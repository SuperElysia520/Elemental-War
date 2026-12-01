using System;
using System.IO;
using System.Linq;
using FPS.Settings;
using FPS.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class WeaponArsenalBuilder
{
    private const string UiFolder = "Assets/Resource/UI/Arsenal";
    private const string OutputPrefab = "Assets/Resources/Customization/WeaponArsenal.prefab";
    private static TMP_FontAsset font;
    private static Sprite solidSprite;

    private static readonly Color Ink = WeaponArsenalView.Ink;
    private static readonly Color Blue = WeaponArsenalView.Blue;
    private static readonly Color Paper = WeaponArsenalView.Paper;
    private static readonly Color Yellow = WeaponArsenalView.Yellow;

    [MenuItem("Tools/FPS/Lobby/Build Weapon Arsenal")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先退出运行模式。");

        PvpWeaponAssetBuilder.Build();

        Directory.CreateDirectory(UiFolder);
        AssetDatabase.Refresh();

        EnsureSolidSprite();
        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resource/UI/UnifiedLobby/Fonts/UnifiedLobbyBody.asset");
        if (font == null) throw new InvalidOperationException("缺少大厅主字体 UnifiedLobbyBody.asset。");
        font.TryAddCharacters(
            "武器配装预设主副光学瞄具枪口装置战术下挂弹道特性突击步狙制式手机械红点全息倍镜标准退器消音无激光指示已装备可切换试装中默认性能伤害射速有效程开速度后坐控制机动膛内留单发栓动半连配件改装宽幅视野目标捕获耗时分划预览恢复重置更改保存撤销角色持枪台检视第一人称看拖动旋转视角当前散布腰精度弹匣容量射击模式子弹初暴露距离无惩罚零可见束轻便快速反射远高基线原厂均衡隐蔽焰降噪近强化自由开关0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz /:·+%°›‹[]-#.()",
            out _);
        EditorUtility.SetDirty(font);

        var weaponThumbs = RenderWeaponThumbnails();
        var sightThumbs = RenderSightThumbnails();
        var muzzleThumbs = RenderMuzzleThumbnails();
        var underThumbs = RenderUnderbarrelThumbnails();
        var railIcons = BuildRailIcons();

        GameObject canvas = null;
        try
        {
            canvas = new GameObject("WeaponArsenal", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            var c = canvas.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 150;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var view = canvas.AddComponent<WeaponArsenalView>();
            view.page = LobbyPage.Arsenal;
            view.weaponThumbs = weaponThumbs;
            view.sightThumbs = sightThumbs;
            view.muzzleThumbs = muzzleThumbs;
            view.underbarrelThumbs = underThumbs;

            Design(view, railIcons);
            canvas.SetActive(false);

            Directory.CreateDirectory("Assets/Resources/Customization");
            if (!PrefabUtility.SaveAsPrefabAsset(canvas, OutputPrefab))
                throw new IOException("无法保存 WeaponArsenal.prefab。");

            AssetDatabase.SaveAssets();
            AttachPage();
        }
        finally
        {
            if (canvas != null) Object.DestroyImmediate(canvas);
        }
    }

    private static void EnsureSolidSprite()
    {
        string path = UiFolder + "/SolidWhite.png";
        if (AssetDatabase.LoadAssetAtPath<Sprite>(path) == null)
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var cols = Enumerable.Repeat(new Color32(255, 255, 255, 255), 16).ToArray();
            tex.SetPixels32(cols);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
        }
        solidSprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Texture2D[] RenderWeaponThumbnails()
    {
        string[] names = { "AssaultRifle", "Pistol", "Sniper" };
        var result = new Texture2D[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PvpWeapons/Models/" + names[i] + ".prefab");
            var instance = Object.Instantiate(prefab);
            try
            {
                var model = instance.GetComponent<PvpWeaponModel>();
                if (model.idleAnimation != null) model.idleAnimation.SampleAnimation(instance, 0f);
                model.SelectAttachments(i == 2 ? (byte)5 : i == 0 ? (byte)1 : (byte)0, 0, 0);
                string path = UiFolder + "/Weapon-" + i + ".png";
                result[i] = SaveUrpCameraCutout(instance, path, 420, 236, new Vector3(-2.8f, 0.34f, -0.35f), 1.12f);
            }
            finally { Object.DestroyImmediate(instance); }
        }
        return result;
    }

    private static Texture2D SaveUrpCameraCutout(GameObject root, string path, int width, int height, Vector3 viewDir, float padding)
    {
        const int thumbLayer = 31;
        root.transform.SetPositionAndRotation(new Vector3(0f, -600f, 0f), Quaternion.identity);
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = thumbLayer;
        Physics.SyncTransforms();

        var renderers = root.GetComponentsInChildren<MeshRenderer>(false)
            .Where(r => r.enabled && r.GetComponent<MeshFilter>()?.sharedMesh != null)
            .ToArray();
        Bounds bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);

        var camGo = new GameObject("ThumbCamera", typeof(Camera));
        var keyGo = new GameObject("ThumbKeyLight", typeof(Light));
        var fillGo = new GameObject("ThumbFillLight", typeof(Light));
        var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        var prevActive = RenderTexture.active;
        Texture2D captured = null;
        try
        {
            var cam = camGo.GetComponent<Camera>();
            Color bgCol = new Color(0.886f, 0.929f, 0.984f, 1f);
            cam.cullingMask = 1 << thumbLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bgCol;
            cam.orthographic = true;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 20f;
            cam.aspect = width / (float)height;
            cam.transform.position = bounds.center + viewDir.normalized * 4f;
            cam.transform.LookAt(bounds.center);

            float maxRight = 0.02f, maxUp = 0.02f;
            foreach (var r in renderers)
            {
                Bounds rb = r.bounds;
                Vector3 min = rb.min, max = rb.max;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = new Vector3((c & 1) == 0 ? min.x : max.x, (c & 2) == 0 ? min.y : max.y, (c & 4) == 0 ? min.z : max.z);
                    Vector3 rel = corner - bounds.center;
                    maxRight = Mathf.Max(maxRight, Mathf.Abs(Vector3.Dot(rel, cam.transform.right)));
                    maxUp = Mathf.Max(maxUp, Mathf.Abs(Vector3.Dot(rel, cam.transform.up)));
                }
            }
            cam.orthographicSize = Mathf.Max(maxUp, maxRight / cam.aspect) * padding;

            var key = keyGo.GetComponent<Light>();
            key.type = LightType.Directional;
            key.cullingMask = 1 << thumbLayer;
            key.intensity = 1.45f;
            key.color = Color.white;
            keyGo.transform.rotation = Quaternion.Euler(36f, 130f, 0f);

            var fill = fillGo.GetComponent<Light>();
            fill.type = LightType.Directional;
            fill.cullingMask = 1 << thumbLayer;
            fill.intensity = 0.75f;
            fill.color = new Color(0.85f, 0.92f, 1f, 1f);
            fillGo.transform.rotation = Quaternion.Euler(-20f, 55f, 0f);

            cam.targetTexture = rt;
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
            {
                var req = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt };
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, req);
            }
            else cam.Render();

            RenderTexture.active = rt;
            captured = new Texture2D(width, height, TextureFormat.RGBA32, false);
            captured.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            captured.Apply();

            var pixels = captured.GetPixels32();
            Color32 keyPx = pixels[0];
            for (int i = 0; i < pixels.Length; i++)
            {
                var px = pixels[i];
                if (Mathf.Abs(px.r - keyPx.r) + Mathf.Abs(px.g - keyPx.g) + Mathf.Abs(px.b - keyPx.b) < 10)
                    px.a = 0;
                pixels[i] = px;
            }
            captured.SetPixels32(pixels);
            captured.Apply();
            File.WriteAllBytes(path, captured.EncodeToPNG());
            ImportUiTexture(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        finally
        {
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);
            if (captured != null) Object.DestroyImmediate(captured);
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(keyGo);
            Object.DestroyImmediate(fillGo);
        }
    }

    private static Texture2D[] RenderSightThumbnails()
    {
        var riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PvpWeapons/Models/AssaultRifle.prefab");
        var result = new Texture2D[6];
        for (int s = 0; s < 6; s++)
        {
            var instance = Object.Instantiate(riflePrefab);
            try
            {
                var model = instance.GetComponent<PvpWeaponModel>();
                GameObject sightRoot = model.sights.First(x => x.sightId == s).visual;
                foreach (var r in instance.GetComponentsInChildren<MeshRenderer>(true))
                    r.enabled = r.transform.IsChildOf(sightRoot.transform);
                sightRoot.SetActive(true);
                string path = UiFolder + "/Sight-" + s + ".png";
                result[s] = SaveRenderedCutout(sightRoot, path, 256, 256, new Vector3(-1.9f, 1.05f, -1.75f), 1.28f);
            }
            finally { Object.DestroyImmediate(instance); }
        }
        return result;
    }

    private static Texture2D[] RenderMuzzleThumbnails()
    {
        var riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PvpWeapons/Models/AssaultRifle.prefab");
        var result = new Texture2D[2];
        for (int m = 0; m < 2; m++)
        {
            var instance = Object.Instantiate(riflePrefab);
            try
            {
                var model = instance.GetComponent<PvpWeaponModel>();
                GameObject target = m == 1 ? model.suppressorVisual : (model.standardMuzzleVisual != null ? model.standardMuzzleVisual : model.suppressorVisual);
                foreach (var r in instance.GetComponentsInChildren<MeshRenderer>(true))
                    r.enabled = target != null && r.transform.IsChildOf(target.transform);
                if (target != null) target.SetActive(true);
                string path = UiFolder + "/Muzzle-" + m + ".png";
                result[m] = SaveRenderedCutout(target, path, 256, 256, new Vector3(-2.1f, 0.85f, -1.55f), m == 0 ? 1.45f : 1.22f);
            }
            finally { Object.DestroyImmediate(instance); }
        }
        return result;
    }

    private static Texture2D[] RenderUnderbarrelThumbnails()
    {
        var result = new Texture2D[2];
        result[0] = SaveProceduralIcon(UiFolder + "/Underbarrel-0.png", 256, 5);

        var riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PvpWeapons/Models/AssaultRifle.prefab");
        var instance = Object.Instantiate(riflePrefab);
        try
        {
            var model = instance.GetComponent<PvpWeaponModel>();
            GameObject target = model.laserVisual;
            foreach (var r in instance.GetComponentsInChildren<MeshRenderer>(true))
                r.enabled = target != null && r.transform.IsChildOf(target.transform);
            if (target != null) target.SetActive(true);
            result[1] = SaveRenderedCutout(target, UiFolder + "/Underbarrel-1.png", 256, 256, new Vector3(-2.0f, 0.95f, -1.65f), 1.32f);
        }
        finally { Object.DestroyImmediate(instance); }
        return result;
    }

    private static Texture2D[] BuildRailIcons()
    {
        var icons = new Texture2D[6];
        for (int i = 0; i < 6; i++)
            icons[i] = SaveProceduralIcon(UiFolder + "/RailIcon-" + i + ".png", 96, i);
        return icons;
    }

    private static Texture2D SaveProceduralIcon(string path, int size, int kind)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var p = new Color32[size * size];
        Color32 white = kind == 5 && size > 128 ? new Color32(72, 98, 138, 255) : new Color32(255, 255, 255, 255);

        void RectFill(float nx, float ny, float nw, float nh)
        {
            int x0 = Mathf.RoundToInt(nx * size), y0 = Mathf.RoundToInt(ny * size);
            int x1 = Mathf.RoundToInt((nx + nw) * size), y1 = Mathf.RoundToInt((ny + nh) * size);
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(size, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(size, x1); x++)
                    p[y * size + x] = white;
        }
        void Ring(float cx, float cy, float r, float t)
        {
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x / (float)size) - cx, dy = (y / (float)size) - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (Mathf.Abs(d - r) <= t) p[y * size + x] = white;
                }
        }

        if (kind == 0)
        {
            RectFill(0.10f, 0.48f, 0.78f, 0.12f);
            RectFill(0.10f, 0.34f, 0.16f, 0.16f);
            RectFill(0.42f, 0.26f, 0.10f, 0.22f);
            RectFill(0.32f, 0.32f, 0.08f, 0.16f);
            RectFill(0.38f, 0.60f, 0.18f, 0.08f);
        }
        else if (kind == 1)
        {
            RectFill(0.22f, 0.50f, 0.56f, 0.16f);
            RectFill(0.24f, 0.24f, 0.16f, 0.28f);
            RectFill(0.40f, 0.40f, 0.12f, 0.10f);
        }
        else if (kind == 2)
        {
            Ring(0.5f, 0.5f, 0.30f, 0.045f);
            RectFill(0.47f, 0.12f, 0.06f, 0.20f);
            RectFill(0.47f, 0.68f, 0.06f, 0.20f);
            RectFill(0.12f, 0.47f, 0.20f, 0.06f);
            RectFill(0.68f, 0.47f, 0.20f, 0.06f);
            Ring(0.5f, 0.5f, 0.04f, 0.04f);
        }
        else if (kind == 3)
        {
            RectFill(0.14f, 0.43f, 0.18f, 0.14f);
            RectFill(0.32f, 0.36f, 0.54f, 0.28f);
        }
        else if (kind == 4)
        {
            RectFill(0.20f, 0.58f, 0.60f, 0.10f);
            RectFill(0.30f, 0.34f, 0.42f, 0.22f);
            RectFill(0.74f, 0.42f, 0.14f, 0.06f);
        }
        else
        {
            if (size > 128)
            {
                RectFill(0.18f, 0.47f, 0.64f, 0.06f);
                RectFill(0.26f, 0.55f, 0.08f, 0.05f);
                RectFill(0.46f, 0.55f, 0.08f, 0.05f);
                RectFill(0.66f, 0.55f, 0.08f, 0.05f);
            }
            else
            {
                Ring(0.5f, 0.5f, 0.32f, 0.04f);
                Ring(0.5f, 0.5f, 0.14f, 0.04f);
            }
        }

        tex.SetPixels32(p);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        ImportUiTexture(path);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Texture2D SaveRenderedCutout(GameObject root, string path, int width, int height, Vector3 viewDir, float padding)
    {
        var renderers = root.GetComponentsInChildren<MeshRenderer>(false)
            .Where(r => r.enabled && r.GetComponent<MeshFilter>()?.sharedMesh != null)
            .ToArray();
        var preview = new PreviewRenderUtility();
        var tempMats = new System.Collections.Generic.List<Material>();
        Texture2D raw = null;
        try
        {
            Bounds bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);

            var cam = preview.camera;
            Color bgCol = new Color(0.87f, 0.92f, 0.985f, 1f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bgCol;
            cam.orthographic = true;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 25f;
            cam.transform.position = bounds.center + viewDir.normalized * 4f;
            cam.transform.LookAt(bounds.center);

            float maxRight = 0.02f, maxUp = 0.02f;
            foreach (var r in renderers)
            {
                Bounds rb = r.bounds;
                Vector3 min = rb.min, max = rb.max;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = new Vector3((c & 1) == 0 ? min.x : max.x, (c & 2) == 0 ? min.y : max.y, (c & 4) == 0 ? min.z : max.z);
                    Vector3 rel = corner - bounds.center;
                    maxRight = Mathf.Max(maxRight, Mathf.Abs(Vector3.Dot(rel, cam.transform.right)));
                    maxUp = Mathf.Max(maxUp, Mathf.Abs(Vector3.Dot(rel, cam.transform.up)));
                }
            }
            float aspect = width / (float)height;
            cam.orthographicSize = Mathf.Max(maxUp, maxRight / aspect) * padding;

            preview.ambientColor = new Color(0.45f, 0.48f, 0.54f, 1f);
            preview.lights[0].intensity = 1.35f;
            preview.lights[0].transform.rotation = Quaternion.Euler(34f, 145f, 0f);
            preview.lights[1].intensity = 0.85f;
            preview.lights[1].transform.rotation = Quaternion.Euler(42f, -45f, 0f);

            Shader stdShader = Shader.Find("Standard");
            preview.BeginStaticPreview(new Rect(0, 0, width, height));
            foreach (var r in renderers)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var shared = r.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    Material src = shared.Length > 0 ? shared[Mathf.Min(s, shared.Length - 1)] : null;
                    if (src != null && (src.shader.name == "Lens" || src.name == "PvpOpticGlass")) continue;
                    var std = new Material(stdShader);
                    tempMats.Add(std);
                    Texture mainTex = src != null ? (src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.mainTexture) : null;
                    Color baseCol = src != null ? (src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.HasProperty("_Color") ? src.GetColor("_Color") : new Color(0.22f, 0.24f, 0.28f)) : new Color(0.22f, 0.24f, 0.28f);
                    std.mainTexture = mainTex;
                    std.color = mainTex != null ? Color.white : baseCol;
                    std.SetFloat("_Metallic", 0.38f);
                    std.SetFloat("_Glossiness", 0.52f);
                    preview.DrawMesh(mesh, r.transform.localToWorldMatrix, std, s);
                }
            }
            preview.Render();
            raw = preview.EndStaticPreview();

            var pixels = raw.GetPixels32();
            Color32 key = pixels[0];
            for (int i = 0; i < pixels.Length; i++)
            {
                var px = pixels[i];
                if (Mathf.Abs(px.r - key.r) + Mathf.Abs(px.g - key.g) + Mathf.Abs(px.b - key.b) < 12)
                    px.a = 0;
                pixels[i] = px;
            }
            var cutout = new Texture2D(raw.width, raw.height, TextureFormat.RGBA32, false);
            cutout.SetPixels32(pixels);
            cutout.Apply();
            File.WriteAllBytes(path, cutout.EncodeToPNG());
            Object.DestroyImmediate(cutout);
            ImportUiTexture(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        finally
        {
            preview.Cleanup();
            foreach (var m in tempMats) if (m != null) Object.DestroyImmediate(m);
            if (raw != null) Object.DestroyImmediate(raw);
        }
    }

    private static void ImportUiTexture(string path)
    {
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
    }

    private static void Design(WeaponArsenalView v, Texture2D[] railIcons)
    {
        var bg = Panel(v.transform, "Backdrop", 0, 0, 1, 1, new Color32(207, 224, 245, 255));
        bg.rectTransform.anchorMin = Vector2.zero;
        bg.rectTransform.anchorMax = Vector2.one;
        bg.rectTransform.offsetMin = bg.rectTransform.offsetMax = Vector2.zero;

        var stage = Rect(v.transform, "Stage", 0, 0, 1920, 1080);
        stage.anchorMin = stage.anchorMax = stage.pivot = new Vector2(0.5f, 0.5f);
        stage.anchoredPosition = Vector2.zero;
        v.gameObject.AddComponent<UnifiedLobbyLayout>().stage = stage;

        var previewRect = Rect(stage, "Preview", 1030, 76, 890, 1004);
        var raw = previewRect.gameObject.AddComponent<RawImage>();
        v.preview = raw.gameObject.AddComponent<WeaponArsenalPreview>();
        v.preview.image = raw;
        v.preview.idle = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Resource/UI/UnifiedLobby/HomepageIdle.controller");
        v.preview.weaponPrefabs = new[]
        {
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PvpWeapons/Models/AssaultRifle.prefab"),
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PvpWeapons/Models/Pistol.prefab"),
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PvpWeapons/Models/Sniper.prefab")
        };
        var pvp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Players/PVP/RifleGirl_PVP_Net.prefab").GetComponent<PvpFullBodyController>();
        v.preview.eyeHeight = pvp.EyeHeight;
        v.preview.fieldOfView = pvp.FieldOfView;

        // Top Header
        Panel(stage, "Header", 0, 0, 1920, 76, new Color32(24, 69, 153, 255));
        var stripe = Panel(stage, "HeaderStripe", 1800, -24, 22, 130, new Color32(54, 112, 198, 255));
        stripe.rectTransform.localRotation = Quaternion.Euler(0, 0, -26);
        var end = Panel(stage, "SignalStripe", 1877, -24, 30, 130, Yellow);
        end.rectTransform.localRotation = Quaternion.Euler(0, 0, -26);

        var back = Button(stage, "Back", "‹", 14, 9, 78, 58, Blue, Color.white, 45);
        Panel(stage, "TitleAccent", 116, 19, 6, 39, Yellow);
        v.headerTitle = Label(stage, "Title", "武器配装", 140, 0, 620, 76, 44, Color.white);

        v.presetButtons = new Button[3];
        for (int i = 0; i < 3; i++)
            v.presetButtons[i] = Button(stage, "Preset" + i, WeaponLoadoutRules.PresetNames[i], 1172 + i * 176, 14, 162, 48, new Color32(34, 86, 178, 255), Color.white, 23);

        // Left Rail & Inventory Surface
        Panel(stage, "Rail", 0, 76, 224, 1004, new Color32(25, 62, 136, 255));
        Panel(stage, "Inventory", 224, 76, 806, 1004, Paper);

        v.railButtons = new Button[6];
        for (int i = 0; i < 6; i++)
        {
            var b = Button(stage, "RailTab" + i, WeaponLoadoutRules.Tabs[i], 8, 104 + i * 110, 208, 92, Blue, Color.white, 30);
            var txt = b.GetComponentInChildren<TMP_Text>();
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.rectTransform.anchoredPosition = new Vector2(68, 0);
            txt.rectTransform.sizeDelta = new Vector2(132, 92);
            var icon = Rect(b.transform, "Icon", 14, 24, 44, 44).gameObject.AddComponent<RawImage>();
            icon.texture = railIcons[i];
            icon.raycastTarget = false;
            Panel(b.transform, "Selected", 0, 0, 6, 92, Yellow);
            v.railButtons[i] = b;
        }

        // Section Heading
        Panel(stage, "SectionAccent", 256, 108, 7, 38, Yellow);
        v.sectionHeading = Label(stage, "SectionHeading", "主武器", 278, 88, 420, 76, 42, Ink);
        Panel(stage, "SectionRule", 256, 168, 742, 2, new Color32(188, 208, 238, 255));

        // 1. Weapon SubPanel
        var weaponRoot = Rect(stage, "WeaponSubPanel", 0, 0, 1920, 1080);
        v.weaponSubPanel = weaponRoot.gameObject;
        v.weaponCards = new WeaponArsenalView.ItemCard[2];
        for (int i = 0; i < 2; i++)
        {
            float x = 256 + i * 380;
            v.weaponCards[i] = CreateCard(weaponRoot, "WeaponCard" + i, x, 188, 362, 304, 316, 186, 27);
        }

        Panel(weaponRoot, "StatsCardBorder", 256, 514, 742, 376, new Color32(198, 215, 240, 255));
        Panel(weaponRoot, "StatsCard", 258, 516, 738, 372, Color.white);
        Label(weaponRoot, "StatsHeading", "武器性能 // STATS", 282, 528, 420, 42, 27, Ink);

        v.statBars = new WeaponArsenalView.StatBar[6];
        for (int i = 0; i < 6; i++)
        {
            int col = i % 2, row = i / 2;
            float bx = 282 + col * 354, by = 582 + row * 72;
            var lbl = Label(weaponRoot, "StatLabel" + i, "", bx, by, 180, 32, 23, Ink);
            var val = Label(weaponRoot, "StatVal" + i, "", bx + 180, by, 146, 32, 24, Ink);
            val.alignment = TextAlignmentOptions.MidlineRight;
            Panel(weaponRoot, "StatTrack" + i, bx, by + 38, 326, 10, new Color32(219, 231, 248, 255));
            var fill = Panel(weaponRoot, "StatFill" + i, bx, by + 38, 326, 10, Blue);
            fill.sprite = solidSprite;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0.7f;
            v.statBars[i] = new WeaponArsenalView.StatBar { label = lbl, value = val, fill = fill };
        }

        Panel(weaponRoot, "StatsDivider", 282, 804, 690, 2, new Color32(226, 236, 248, 255));
        var fmBg = Panel(weaponRoot, "FireModePill", 282, 820, 178, 48, new Color32(229, 238, 251, 255));
        v.fireModeTag = Label(fmBg.transform, "Text", "全自动 / 单发", 0, 0, 178, 48, 21, Ink, true);
        var chBg = Panel(weaponRoot, "ChamberPill", 472, 820, 192, 48, new Color32(229, 238, 251, 255));
        v.chamberTag = Label(chBg.transform, "Text", "30+1 膛内留弹", 0, 0, 192, 48, 21, Ink, true);
        v.openGunsmithButton = Button(weaponRoot, "OpenGunsmith", "配件改装 ›", 796, 818, 176, 52, Blue, Color.white, 23);

        // 2. Attachment SubPanel
        var attachRoot = Rect(stage, "AttachmentSubPanel", 0, 0, 1920, 1080);
        v.attachmentSubPanel = attachRoot.gameObject;
        v.editPrimarySlotButton = Button(attachRoot, "EditPrimarySlot", "[1] 主武器", 714, 104, 138, 46, Blue, Color.white, 21);
        v.editSidearmSlotButton = Button(attachRoot, "EditSidearmSlot", "[2] 副武器", 860, 104, 138, 46, Color.white, Ink, 21);

        v.attachmentCards = new WeaponArsenalView.ItemCard[6];
        for (int i = 0; i < 6; i++)
        {
            int col = i % 3, row = i / 3;
            float cx = 256 + col * 252, cy = 188 + row * 284;
            v.attachmentCards[i] = CreateCard(attachRoot, "AttachmentCard" + i, cx, cy, 238, 266, 176, 162, 23);
        }

        Panel(attachRoot, "ModSummaryBorder", 256, 772, 742, 152, new Color32(198, 215, 240, 255));
        Panel(attachRoot, "ModSummaryCard", 258, 774, 738, 148, Color.white);
        v.modSummaryTitle = Label(attachRoot, "ModSummaryTitle", "", 282, 788, 680, 44, 28, Ink);
        var pillA = Panel(attachRoot, "ModPillA", 282, 850, 218, 48, new Color32(220, 233, 250, 255));
        v.modPillA = Label(pillA.transform, "Text", "", 0, 0, 218, 48, 21, Blue, true);
        v.modPillBBg = Panel(attachRoot, "ModPillB", 514, 850, 244, 48, new Color32(210, 242, 224, 255));
        v.modPillB = Label(v.modPillBBg.transform, "Text", "", 0, 0, 244, 48, 21, new Color32(18, 128, 72, 255), true);
        var pillC = Panel(attachRoot, "ModPillC", 772, 850, 200, 48, new Color32(236, 242, 251, 255));
        v.modPillC = Label(pillC.transform, "Text", "", 0, 0, 200, 48, 21, Ink, true);

        // 3. Ballistics SubPanel
        var ballRoot = Rect(stage, "BallisticsSubPanel", 0, 0, 1920, 1080);
        v.ballisticsSubPanel = ballRoot.gameObject;

        Panel(ballRoot, "PrimarySummaryBorder", 256, 188, 448, 212, new Color32(168, 198, 236, 255));
        Panel(ballRoot, "PrimarySummary", 258, 190, 444, 208, Color.white);
        v.summaryPrimaryTitle = Label(ballRoot, "SummaryPrimaryTitle", "[1] 突击步枪", 278, 198, 360, 38, 26, Ink);
        v.summaryPrimaryIcon = Rect(ballRoot, "SummaryPrimaryIcon", 312, 236, 320, 104).gameObject.AddComponent<RawImage>();
        v.summaryPrimaryIcon.raycastTarget = false;
        var pModBg = Panel(ballRoot, "PrimaryModStrip", 274, 346, 412, 38, new Color32(226, 237, 252, 255));
        v.summaryPrimaryMods = Label(pModBg.transform, "Text", "", 0, 0, 412, 38, 19, Ink, true);

        Panel(ballRoot, "SidearmSummaryBorder", 718, 188, 280, 212, new Color32(198, 215, 240, 255));
        Panel(ballRoot, "SidearmSummary", 720, 190, 276, 208, Color.white);
        v.summarySidearmTitle = Label(ballRoot, "SummarySidearmTitle", "[2] 制式手枪", 738, 198, 240, 38, 26, Ink);
        v.summarySidearmIcon = Rect(ballRoot, "SummarySidearmIcon", 764, 236, 188, 104).gameObject.AddComponent<RawImage>();
        v.summarySidearmIcon.raycastTarget = false;
        var sModBg = Panel(ballRoot, "SidearmModStrip", 734, 346, 248, 38, new Color32(226, 237, 252, 255));
        v.summarySidearmMods = Label(sModBg.transform, "Text", "", 0, 0, 248, 38, 19, Ink, true);

        Panel(ballRoot, "RecoilCardBorder", 256, 416, 742, 356, new Color32(198, 215, 240, 255));
        Panel(ballRoot, "RecoilCard", 258, 418, 738, 352, Color.white);
        Label(ballRoot, "RecoilHeading", "弹道与散布 // RECOIL", 280, 428, 420, 40, 27, Ink);
        v.recoilGraphImage = Rect(ballRoot, "RecoilGraph", 280, 474, 694, 226).gameObject.AddComponent<RawImage>();
        v.recoilGraphImage.raycastTarget = false;
        Label(ballRoot, "Shot1", "#1", 434, 660, 60, 28, 18, Ink);
        Label(ballRoot, "Shot15", "#15", 442, 566, 60, 28, 18, Ink);
        Label(ballRoot, "Shot30", "#30", 488, 480, 60, 28, 18, Ink);
        Label(ballRoot, "HipCap", "腰射散布", 650, 698, 140, 30, 21, Ink, true);
        v.hipSpreadStat = Label(ballRoot, "HipVal", "-25%", 650, 728, 140, 34, 26, Blue, true);
        Label(ballRoot, "AdsCap", "开镜精度", 808, 698, 140, 30, 21, Ink, true);
        v.adsAccuracyStat = Label(ballRoot, "AdsVal", "99%", 808, 728, 140, 34, 26, Blue, true);

        Panel(ballRoot, "CoreStripBorder", 256, 788, 742, 136, new Color32(198, 215, 240, 255));
        Panel(ballRoot, "CoreStrip", 258, 790, 738, 132, Color.white);
        Label(ballRoot, "CapHead", "弹匣容量", 276, 808, 224, 36, 23, Ink, true);
        v.capacityStat = Label(ballRoot, "CapVal", "30+1 / 200", 276, 852, 224, 46, 30, Ink, true);
        Panel(ballRoot, "CoreDiv1", 506, 810, 2, 92, new Color32(222, 234, 248, 255));
        Label(ballRoot, "ModeHead", "射击模式", 516, 808, 224, 36, 23, Ink, true);
        v.modeStat = Label(ballRoot, "ModeVal", "全自动 / 单发", 516, 852, 224, 46, 28, Ink, true);
        Panel(ballRoot, "CoreDiv2", 746, 810, 2, 92, new Color32(222, 234, 248, 255));
        Label(ballRoot, "VelHead", "子弹初速", 756, 808, 224, 36, 23, Ink, true);
        v.velocityStat = Label(ballRoot, "VelVal", "550 m/s", 756, 852, 224, 46, 30, Ink, true);

        // Right 3D Stage Overlays
        v.characterModeButton = Button(stage, "ModeCharacter", "角色持枪", 1056, 98, 134, 52, Blue, Color.white, 23);
        v.benchModeButton = Button(stage, "ModeBench", "枪台检视", 1194, 98, 134, 52, Paper, Ink, 23);
        v.firstPersonModeButton = Button(stage, "ModeFirstPerson", "第一人称", 1332, 98, 134, 52, Paper, Ink, 23);

        var fpBar = Rect(stage, "FpSubBar", 1608, 98, 276, 52);
        v.fpSubBar = fpBar.gameObject;
        v.fpInspectButton = Button(fpBar, "FpInspect", "持枪检视", 0, 0, 134, 52, Blue, Color.white, 22);
        v.fpAdsButton = Button(fpBar, "FpAds", "开镜视野", 140, 0, 134, 52, Paper, Ink, 22);

        // Reticle Preview Inset
        var retCard = Panel(stage, "ReticleInset", 1644, 168, 246, 236, new Color32(241, 247, 255, 242));
        v.reticleInset = retCard.gameObject;
        Label(retCard.transform, "ReticleHeading", "分划预览 // RETICLE", 12, 6, 224, 32, 18, Ink);
        v.reticleImage = Rect(retCard.transform, "ReticleWindow", 15, 42, 216, 178).gameObject.AddComponent<RawImage>();
        v.reticleImage.raycastTarget = false;
        var zoomPill = Panel(retCard.transform, "ZoomBadge", 75, 188, 96, 26, new Color32(20, 32, 52, 235));
        v.reticleZoomText = Label(zoomPill.transform, "Text", "1.25X", 0, 0, 96, 26, 17, Color.white, true);

        // GunBench Callouts
        var callouts = Rect(previewRect, "BenchCallouts", 0, 0, 890, 1004);
        v.benchCalloutsRoot = callouts.gameObject;
        v.calloutOpticDot = CreateGlowDot(callouts, "OpticDot", Yellow);
        v.calloutMuzzleDot = CreateGlowDot(callouts, "MuzzleDot", new Color32(110, 214, 255, 255));
        v.calloutUnderDot = CreateGlowDot(callouts, "UnderDot", Yellow);

        v.calloutOpticButton = Button(callouts, "CalloutOptic", "", 274, 252, 268, 46, new Color32(21, 46, 88, 232), Yellow, 21);
        v.calloutOpticLabel = v.calloutOpticButton.GetComponentInChildren<TMP_Text>();
        v.calloutMuzzleButton = Button(callouts, "CalloutMuzzle", "", 48, 520, 236, 46, new Color32(21, 46, 88, 232), Color.white, 21);
        v.calloutMuzzleLabel = v.calloutMuzzleButton.GetComponentInChildren<TMP_Text>();
        v.calloutUnderButton = Button(callouts, "CalloutUnder", "", 534, 622, 252, 46, new Color32(21, 46, 88, 232), Color.white, 21);
        v.calloutUnderLabel = v.calloutUnderButton.GetComponentInChildren<TMP_Text>();

        // Bottom Controls
        v.feedback = Label(stage, "Feedback", "", 1055, 892, 815, 60, 23, Ink);
        v.dragHint = Label(stage, "DragHint", "拖动旋转", 1062, 980, 240, 57, 24, Ink);
        v.undoButton = Button(stage, "Undo", "重置更改", 1391, 978, 204, 68, Paper, Ink, 28);
        v.saveButton = Button(stage, "Save", "保存配装", 1615, 978, 269, 68, Yellow, Ink, 32);
        var bevel = Rect(v.saveButton.transform, "ActionFace", 0, 0, 269, 68).gameObject.AddComponent<SettingsShape>();
        bevel.bevel = 13;
        bevel.color = Yellow;
        bevel.raycastTarget = true;
        bevel.transform.SetAsFirstSibling();
        v.saveButton.image.color = Color.clear;
        v.saveButton.targetGraphic = bevel;

        v.buttons = new[]
        {
            new LobbyButtonBinding { button = back, action = LobbyAction.Back },
            new LobbyButtonBinding { button = v.saveButton, action = LobbyAction.SaveProfile }
        };
    }

    private static RectTransform CreateGlowDot(Transform parent, string name, Color color)
    {
        var r = Rect(parent, name, 400, 400, 18, 18);
        r.pivot = new Vector2(0.5f, 0.5f);
        var outer = r.gameObject.AddComponent<Image>();
        outer.color = new Color(color.r, color.g, color.b, 0.35f);
        outer.raycastTarget = false;
        var inner = Panel(r, "Core", 4, 4, 10, 10, color);
        inner.raycastTarget = false;
        return r;
    }

    private static WeaponArsenalView.ItemCard CreateCard(Transform parent, string name, float x, float y, float w, float h, float iconW, float iconH, int fontSize)
    {
        var b = Button(parent, name, "", x, y, w, h, new Color32(195, 213, 238, 255), Ink, fontSize);
        var border = b.image;
        var surface = Panel(b.transform, "Surface", 3, 3, w - 6, h - 6, new Color32(226, 237, 251, 255));
        float iconX = (w - 6 - iconW) * 0.5f;
        float iconY = (h - 6 - 58 - iconH) * 0.5f + 8f;
        var icon = Rect(surface.transform, "Thumb", iconX, iconY, iconW, iconH).gameObject.AddComponent<RawImage>();
        icon.raycastTarget = false;
        Panel(surface.transform, "CaptionStrip", 0, h - 6 - 58, w - 6, 58, new Color32(246, 250, 255, 255));
        var title = Label(surface.transform, "Title", "", 6, h - 6 - 58, w - 18, 58, fontSize, Ink, true);
        var badgeBg = Panel(surface.transform, "Badge", w - 6 - 108, 10, 98, 30, Blue);
        var badgeTxt = Label(badgeBg.transform, "BadgeText", "", 0, 0, 98, 30, 18, Color.white, true);
        return new WeaponArsenalView.ItemCard
        {
            button = b,
            border = border,
            icon = icon,
            title = title,
            badge = badgeTxt,
            badgeBackground = badgeBg
        };
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
        r.gameObject.layer = 5;
        return r;
    }

    private static Image Panel(Transform p, string n, float x, float y, float w, float h, Color c)
    {
        var g = Rect(p, n, x, y, w, h).gameObject.AddComponent<Image>();
        g.color = c;
        g.raycastTarget = false;
        return g;
    }

    private static TMP_Text Label(Transform p, string n, string s, float x, float y, float w, float h, int size, Color color, bool center = false)
    {
        var t = Rect(p, n, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font;
        t.text = s;
        t.fontSize = size;
        t.color = color;
        t.enableWordWrapping = false;
        t.raycastTarget = false;
        t.alignment = center ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
        return t;
    }

    private static Button Button(Transform p, string n, string s, float x, float y, float w, float h, Color fill, Color ink, int size)
    {
        var face = Panel(p, n, x, y, w, h, fill);
        face.raycastTarget = true;
        var b = face.gameObject.AddComponent<Button>();
        b.targetGraphic = face;
        var state = b.colors;
        state.highlightedColor = new Color(0.92f, 0.95f, 1f);
        state.disabledColor = new Color(0.83f, 0.85f, 0.88f, 0.85f);
        b.colors = state;
        if (s.Length > 0 || n.StartsWith("Callout")) Label(face.transform, "Label", s, 0, 0, w, h, size, ink, true);
        return b;
    }

    [MenuItem("Tools/FPS/Lobby/Attach Weapon Arsenal to GameLobby")]
    public static void AttachPage()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != "Assets/Scenes/GameLobby.unity" &&
            !UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/GameLobby.unity");
        }
        var root = Object.FindObjectOfType<LobbyUIRoot>(true);
        if (!root || root.gameObject.scene.path != "Assets/Scenes/GameLobby.unity")
            throw new InvalidOperationException("请先打开 GameLobby 场景。");

        var scene = root.gameObject.scene;
        Directory.CreateDirectory("tmp/WeaponArsenal20261128/before");
        string backup = Path.GetFullPath("tmp/WeaponArsenal20261128/before/GameLobby-before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity");
        if (!EditorSceneManager.SaveScene(scene, backup, true))
            throw new IOException("无法备份打开的 GameLobby 场景。");

        var existing = root.pages.Where(p => p is WeaponArsenalView).ToArray();
        if (existing.Length > 0)
        {
            var kept = root.pages.Where(p => !(p is WeaponArsenalView)).ToList();
            foreach (var old in existing)
                if (old != null) Object.DestroyImmediate(old.gameObject);
            root.pages = kept.ToArray();
        }

        Transform parent = root.customizationView != null ? root.customizationView.transform.parent : root.transform;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutputPrefab);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        var arsenalView = instance.GetComponent<WeaponArsenalView>();

        var pages = root.pages.Where(p => p != null).ToList();
        pages.Add(arsenalView);
        root.pages = pages.ToArray();

        if (root.homeCharacter != null)
        {
            var pose = root.homeCharacter.GetComponent<UnifiedLobbyWeaponPose>();
            var riflePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PvpWeapons/Models/AssaultRifle.prefab");
            var sniperPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PvpWeapons/Models/Sniper.prefab");
            if (pose != null && riflePrefab != null)
            {
                pose.riflePrefab = riflePrefab;
                pose.sniperPrefab = sniperPrefab;
                var oldLobbyWeapon = root.homeCharacter.transform.Find("LobbyWeapon");
                if (oldLobbyWeapon != null) Object.DestroyImmediate(oldLobbyWeapon.gameObject);
                var freshWeapon = (GameObject)PrefabUtility.InstantiatePrefab(riflePrefab, root.homeCharacter.transform);
                freshWeapon.name = "LobbyWeapon";
                foreach (var t in freshWeapon.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.homeCharacter.layer;
                pose.weapon = freshWeapon.GetComponent<PvpWeaponModel>();
                pose.displayedWeapon = 0;
                pose.weapon.SelectAttachments(0, 0, 0);
                EditorUtility.SetDirty(pose);
            }
        }

        EditorUtility.SetDirty(root);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new IOException("无法保存武器界面的场景接线。");
    }
}

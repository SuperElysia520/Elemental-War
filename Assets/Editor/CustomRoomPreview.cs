using System;
using System.Collections.Generic;
using System.IO;
using FPS.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class CustomRoomPreview
{
    private const string PREFAB = "Assets/Resource/UI/Prefab/Mvc/CustomRoomPanel.prefab";
    private const string OUTPUT = "output/ui-references/custom-room-20261222/";
    private const string HOST = "unity-01-host", GUEST = "unity-02-guest", WAITING = "unity-03-waiting";
    private const int WIDTH = 1920, HEIGHT = 1080, DEPTH = 24, UI_LAYER = 5;
    private const float SCENE_OFFSET = 500f;

    /// <summary>策划在大厅编辑模式下调用此菜单，输出三张房间截图，保留当前场景和预制体。</summary>
    [MenuItem("Tools/FPS/Lobby/Capture Custom Room")]
    public static void Capture()
    {
        var root = Object.FindObjectOfType<LobbyUIRoot>(true);
        if (root == null || EditorApplication.isPlaying) throw new InvalidOperationException("请在 GameLobby 编辑模式下预览。");
        Directory.CreateDirectory(OUTPUT);
        var environment = Object.Instantiate(root.unifiedEnvironment);
        var view = Object.Instantiate(AssetDatabase.LoadAssetAtPath<CustomRoomView>(PREFAB));
        var target = RenderTexture.GetTemporary(WIDTH, HEIGHT, DEPTH, RenderTextureFormat.ARGB32);
        var image = new Texture2D(WIDTH, HEIGHT, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            var camera = ConfigureCamera(environment, root, view, target);
            CaptureTeams(view, root.avatars, camera, image);
        }
        finally
        {
            Object.DestroyImmediate(view.gameObject);
            Object.DestroyImmediate(environment);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(image);
        }
    }

    private static Camera ConfigureCamera(GameObject environment, LobbyUIRoot root, CustomRoomView view, RenderTexture target)
    {
        foreach (var item in environment.GetComponentsInChildren<Transform>(true))
            if (item.name == root.homeCharacter.name) item.gameObject.SetActive(false);
        environment.transform.position += Vector3.right * SCENE_OFFSET;
        if (root.unifiedEnvironment.activeInHierarchy)
            foreach (var light in environment.GetComponentsInChildren<Light>(true)) light.enabled = false;
        environment.SetActive(true);
        var camera = environment.GetComponentInChildren<Camera>(true);
        camera.enabled = false;
        camera.cullingMask |= 1 << UI_LAYER;
        camera.targetTexture = target;
        camera.aspect = (float)WIDTH / HEIGHT;
        var canvas = view.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1;
        view.gameObject.SetActive(true);
        return camera;
    }

    private static void CaptureTeams(CustomRoomView view, PlayerAvatarCatalog avatars, Camera camera, Texture2D image)
    {
        var room = new RoomDisplay
        {
            Title = "星野的练习房", Code = 628415, Rules = CustomRoomRules.Default, Players = new List<LobbyPlayerData>(),
            Local = 1, Owner = 1, Message = "", Pings = new Dictionary<ulong, ushort>(), Avatars = avatars
        };
        string[] names = { "星野", "小雨", "柚子", "白夜", "月见" };
        for (int i = 0; i < names.Length; i++)
        {
            ulong id = (ulong)i + 1;
            room.Players.Add(new LobbyPlayerData(id, names[i], i < 3 ? LobbyTeam.Red : LobbyTeam.Blue) { AvatarId = (byte)i });
            room.Pings[id] = (ushort)(18 + 5 * i);
        }
        view.RenderRoom(room);
        SaveFrame(view, camera, image, HOST);
        room.Local = 6;
        view.RenderRoom(room);
        SaveFrame(view, camera, image, GUEST);
        for (int i = 3; i < names.Length; i++)
        {
            var player = room.Players[i];
            player.Team = LobbyTeam.Red;
            room.Players[i] = player;
        }
        room.Local = room.Owner;
        view.RenderRoom(room);
        SaveFrame(view, camera, image, WAITING);
    }

    private static void SaveFrame(CustomRoomView view, Camera camera, Texture2D image, string file)
    {
        Canvas.ForceUpdateCanvases();
        view.GetComponent<UnifiedLobbyLayout>().BindCamera(camera);
        foreach (var graphic in view.GetComponentsInChildren<Graphic>()) graphic.SetAllDirty();
        Canvas.ForceUpdateCanvases();
        if (view.CanStart != (file == HOST) || view.SeatCount != 10) throw new InvalidOperationException(file);
        var target = camera.targetTexture;
        if (GraphicsSettings.currentRenderPipeline != null)
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
        else camera.Render();
        RenderTexture.active = target;
        image.ReadPixels(new Rect(0, 0, WIDTH, HEIGHT), 0, 0);
        image.Apply();
        File.WriteAllBytes(OUTPUT + file + ".png", image.EncodeToPNG());
    }
}

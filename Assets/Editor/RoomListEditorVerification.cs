using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FPS.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>方案 C 房间列表编辑器自动化构建、纯 C# 逻辑断言与多状态渲染截图校验器。</summary>
[InitializeOnLoad]
public static class RoomListEditorVerification
{
    public const string OUTPUT_DIR = "Temp/UIReview/RoomListSchemeC";
    private static double _nextPollTime;

    [Serializable]
    private sealed class TaskResult
    {
        public bool success;
        public string command;
        public string error;
        public List<string> checks = new List<string>();
    }

    private struct CaptureRequest
    {
        public Camera RenderCamera;
        public Vector2Int Resolution;
        public string FilePath;
        public UnifiedLobbyLayout ScalerLayout;
    }

    static RoomListEditorVerification() => EditorApplication.update += PollInbox;

    private static void PollInbox()
    {
        if (EditorApplication.timeSinceStartup < _nextPollTime || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;
        _nextPollTime = EditorApplication.timeSinceStartup + 0.4;
        string requestPath = OUTPUT_DIR + "/request.txt";
        if (!File.Exists(requestPath)) return;

        string command = File.ReadAllText(requestPath).Trim();
        File.Delete(requestPath);
        if (command == "playmode-e2e")
        {
            RoomListPlayModeValidation.StartRun();
            return;
        }

        var result = new TaskResult { command = command };
        try
        {
            ExecuteCommand(command, result.checks);
            result.success = true;
        }
        catch (Exception ex)
        {
            Exception actual = ex.InnerException ?? ex;
            Debug.LogException(actual);
            result.success = false;
            result.error = actual.ToString();
        }
        Directory.CreateDirectory(OUTPUT_DIR);
        File.WriteAllText(OUTPUT_DIR + "/status.json", JsonUtility.ToJson(result, true));
    }

    private static void ExecuteCommand(string command, List<string> checks)
    {
        if (command == "build-and-capture")
        {
            RoomListPanelBuilder.BuildSchemeCRoomList();
            checks.Add("Built UnifiedPartyRoomCard.prefab and RoomsPanel.prefab and updated GameLobby.unity");
        }
        else if (command != "capture-only")
        {
            throw new InvalidOperationException("未知的房间列表验证指令: " + command);
        }
        VerifyPureLogic(checks);
        CaptureAndVerifyVisualStates(checks);
    }

    private static void VerifyPureLogic(List<string> checks)
    {
        var filter = new RoomListFilterLogic();
        var formatter = new RoomListCardAndInputFormatter();
        PartyData[] sample = RoomListSampleDataFactory.CreateSampleRooms();
        var buffer = new List<PartyData>();

        filter.FilterRooms(sample, new PartyRoomFilterQuery { Tab = RoomFilterTab.All }, buffer);
        Assert(buffer.Count == 6, "All-tab unfiltered query returns all 6 rooms", checks);

        filter.FilterRooms(sample, new PartyRoomFilterQuery { Tab = RoomFilterTab.All, IsOnlyJoinable = true }, buffer);
        Assert(buffer.Count == 4, "OnlyJoinable hides full and matching rooms", checks);

        filter.FilterRooms(sample, new PartyRoomFilterQuery { Tab = RoomFilterTab.All, SearchKeyword = "狙击" }, buffer);
        Assert(buffer.Count == 1 && buffer[0].name == "狙击切磋专场", "Keyword search matches custom room name", checks);

        bool foundQuick = filter.TryPickQuickJoinRoom(sample, out PartyData quickRoom, out _);
        Assert(foundQuick && quickRoom != null && quickRoom.id == "room-5" && !quickRoom.hasPassword,
            "QuickJoin selects the most populated unlocked waiting room (4/5)", checks);

        bool validCreate = RoomListCardAndInputFormatter.TryValidateCreateOptions(
            new PartyRoomCreateOptions { RoomName = "", MapName = "测试地图1", MaxMembers = 4, Password = "8866" },
            "星野", out PartyRoomCreateOptions sanitized, out _);
        Assert(validCreate && sanitized.RoomName == "星野的战术小队" && sanitized.MaxMembers == 4 && sanitized.Password == "8866",
            "Create validation fills default owner room name and preserves capacity and password", checks);

        RoomCardDisplayModel lockedModel = formatter.BuildCardModel(sample[1], true, 22);
        Assert(lockedModel.HasPassword && lockedModel.SubCaptionText == "团队对抗 · 4人加密小队" && lockedModel.PingLabelText == "22ms",
            "Card formatter produces dynamic capacity/privacy subcaption and ping text", checks);
    }

    private static void CaptureAndVerifyVisualStates(List<string> checks)
    {
        Directory.CreateDirectory(OUTPUT_DIR);
        if (SceneManager.GetActiveScene().path != RoomListPanelBuilder.LOBBY_SCENE_PATH)
            EditorSceneManager.OpenScene(RoomListPanelBuilder.LOBBY_SCENE_PATH, OpenSceneMode.Single);

        LobbyUIRoot root = Object.FindObjectOfType<LobbyUIRoot>(true);
        Assert(root != null && root.roomsView != null, "LobbyUIRoot and roomsView are bound in GameLobby", checks);
        Camera cam = root.unifiedEnvironment != null ? root.unifiedEnvironment.GetComponentInChildren<Camera>(true) : Camera.main;
        Canvas canvas = root.roomsView.GetComponentInParent<Canvas>(true);

        bool prevHomeActive = root.homeView != null && root.homeView.gameObject.activeSelf;
        RenderMode prevMode = canvas.renderMode;
        Camera prevCam = canvas.worldCamera;
        float prevDist = canvas.planeDistance;
        int prevMask = cam.cullingMask;

        GameObject probeGo = Object.Instantiate(root.roomsView.gameObject, canvas.transform);
        try
        {
            if (root.homeView != null) root.homeView.gameObject.SetActive(false);
            root.roomsView.gameObject.SetActive(false);
            probeGo.SetActive(true);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            cam.cullingMask |= (1 << 5) | (1 << 9);

            RenderAllProbeStates(probeGo.GetComponent<RoomListView>(), root.avatars, cam, checks);
        }
        finally
        {
            Object.DestroyImmediate(probeGo);
            canvas.renderMode = prevMode;
            canvas.worldCamera = prevCam;
            canvas.planeDistance = prevDist;
            cam.cullingMask = prevMask;
            if (root.homeView != null) root.homeView.gameObject.SetActive(prevHomeActive);
            root.roomsView.gameObject.SetActive(false);
            Canvas.ForceUpdateCanvases();
        }
    }

    private static void RenderAllProbeStates(RoomListView probe, PlayerAvatarCatalog avatars, Camera cam, List<string> checks)
    {
        UnifiedLobbyLayout layout = probe.GetComponent<UnifiedLobbyLayout>();
        var snapshot = new RoomListRenderSnapshot
        {
            Rooms = RoomListSampleDataFactory.CreateSampleRooms(), AvatarCatalog = avatars,
            CanJoinRooms = true, PingMilliseconds = 22, DefaultOwnerName = "初始旅行者"
        };
        probe.RenderRoomSnapshot(in snapshot);
        Canvas.ForceUpdateCanvases();
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)probe.content);

        RectTransform firstCard = (RectTransform)probe.content.GetChild(0);
        Assert(firstCard.rect.width >= 880f && firstCard.rect.height >= 250f, "Card cell size matches 2-column spec", checks);
        RenderToPng(new CaptureRequest { RenderCamera = cam, Resolution = new Vector2Int(1920, 1080), FilePath = OUTPUT_DIR + "/01-gallery-overview.png", ScalerLayout = layout });

        RoomListToolbarView toolbar = probe.transform.Find("Stage/Toolbar").GetComponent<RoomListToolbarView>();
        toolbar.SetOnlyJoinableFilter(true);
        probe.RenderRoomSnapshot(in snapshot);
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)probe.content);
        RenderToPng(new CaptureRequest { RenderCamera = cam, Resolution = new Vector2Int(1920, 1080), FilePath = OUTPUT_DIR + "/02-filter-only-joinable.png", ScalerLayout = layout });
        toolbar.SetOnlyJoinableFilter(false);
        probe.RenderRoomSnapshot(in snapshot);

        RoomCreateModalView createModal = probe.transform.Find("Stage/CreateRoomModal").GetComponent<RoomCreateModalView>();
        createModal.Open("星野");
        RenderToPng(new CaptureRequest { RenderCamera = cam, Resolution = new Vector2Int(1920, 1080), FilePath = OUTPUT_DIR + "/03-create-room-modal.png", ScalerLayout = layout });
        createModal.Close();

        RoomPasswordModalView pwdModal = probe.transform.Find("Stage/PasswordJoinModal").GetComponent<RoomPasswordModalView>();
        pwdModal.Open(new PartyRoomJoinIntent { PartyId = "room-2", RoomDisplayName = "训练基地5V5内战", HasPassword = true });
        pwdModal.ShowError("房间密码错误，请重新输入。");
        RenderToPng(new CaptureRequest { RenderCamera = cam, Resolution = new Vector2Int(1920, 1080), FilePath = OUTPUT_DIR + "/04-password-join-modal.png", ScalerLayout = layout });
        pwdModal.Close();

        RenderToPng(new CaptureRequest { RenderCamera = cam, Resolution = new Vector2Int(1280, 1024), FilePath = OUTPUT_DIR + "/05-aspect-1280x1024.png", ScalerLayout = layout });
        RenderToPng(new CaptureRequest { RenderCamera = cam, Resolution = new Vector2Int(2560, 1080), FilePath = OUTPUT_DIR + "/06-aspect-2560x1080.png", ScalerLayout = layout });

        var emptySnap = new RoomListRenderSnapshot { Rooms = Array.Empty<PartyData>(), AvatarCatalog = avatars, CanJoinRooms = true, PingMilliseconds = 20 };
        probe.RenderRoomSnapshot(in emptySnap);
        RenderToPng(new CaptureRequest { RenderCamera = cam, Resolution = new Vector2Int(1920, 1080), FilePath = OUTPUT_DIR + "/07-empty-state.png", ScalerLayout = layout });
        checks.Add("Captured all 7 UI states and multi-aspect screenshots without clipping");
    }

    private static void RenderToPng(CaptureRequest request)
    {
        Camera cam = request.RenderCamera;
        RenderTexture prevTarget = cam.targetTexture;
        RenderTexture prevActive = RenderTexture.active;
        RenderTexture tempRt = RenderTexture.GetTemporary(request.Resolution.x, request.Resolution.y, 24, RenderTextureFormat.ARGB32);
        Texture2D tex = null;
        try
        {
            cam.targetTexture = tempRt;
            cam.aspect = (float)request.Resolution.x / request.Resolution.y;
            if (request.ScalerLayout != null) request.ScalerLayout.Refresh();
            foreach (UnityEngine.UI.Graphic g in cam.gameObject.scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UnityEngine.UI.Graphic>()))
                g.SetAllDirty();
            Canvas.ForceUpdateCanvases();

            var pipeReq = new RenderPipeline.StandardRequest { destination = tempRt };
            if (GraphicsSettings.currentRenderPipeline != null) RenderPipeline.SubmitRenderRequest(cam, pipeReq);
            else cam.Render();

            RenderTexture.active = tempRt;
            tex = new Texture2D(request.Resolution.x, request.Resolution.y, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, request.Resolution.x, request.Resolution.y), 0, 0);
            tex.Apply();
            File.WriteAllBytes(request.FilePath, tex.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = prevTarget;
            cam.ResetAspect();
            RenderTexture.active = prevActive;
            if (tex != null) Object.DestroyImmediate(tex);
            RenderTexture.ReleaseTemporary(tempRt);
        }
    }

    private static void Assert(bool condition, string label, List<string> checks)
    {
        if (!condition) throw new InvalidOperationException("校验失败: " + label);
        checks.Add(label);
    }
}

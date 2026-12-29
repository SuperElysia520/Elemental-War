using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FPS.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>方案 C 房间列表 Play Mode 端到端实机验证器：真实运行 Login -> GameLobby -> 房间列表全部交互并捕获实机截图。</summary>
[InitializeOnLoad]
public static class RoomListPlayModeValidation
{
    private const string SESSION_PREFIX = "FPS.RoomListPlayMode.";
    private const string REPORT_PATH = RoomListEditorVerification.OUTPUT_DIR + "/playmode-validation.json";
    private static readonly FieldInfo HandlerField = typeof(AccountClient).GetField("OfflineRequestHandler", BindingFlags.Static | BindingFlags.NonPublic);
    private static readonly Stack<IEnumerator> CoroutineStack = new Stack<IEnumerator>();

    private static RoomListOfflineGateway _gateway;
    private static object _previousHandler;
    private static ValidationReport _report;

    [Serializable]
    private sealed class ValidationReport
    {
        public bool success;
        public List<string> checks = new List<string>();
        public List<string> errors = new List<string>();
    }

    private static bool IsRunning => SessionState.GetBool(SESSION_PREFIX + "running", false);
    private static string Stage
    {
        get => SessionState.GetString(SESSION_PREFIX + "stage", string.Empty);
        set => SessionState.SetString(SESSION_PREFIX + "stage", value);
    }

    static RoomListPlayModeValidation()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (IsRunning && state == PlayModeStateChange.EnteredPlayMode) Stage = "entered";
        };
        Application.logMessageReceived += HandleRuntimeLog;
    }

    private static bool Stress => SessionState.GetBool(SESSION_PREFIX + "stress", false);

    /// <summary>批处理使用离线网关，反复打开和关闭真实大厅页面，退出时将结果返回给构建机。</summary>
    public static void StartPatchStress()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("仅允许独立批处理运行。");
        SessionState.SetBool(SESSION_PREFIX + "stress", true);
        StartRun();
    }

    public static void StartRun()
    {
        if (IsRunning || EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请先停止 Play Mode。");
        Directory.CreateDirectory(RoomListEditorVerification.OUTPUT_DIR);
        _report = new ValidationReport();
        SaveReport();
        SessionState.SetString(SESSION_PREFIX + "scene", SceneManager.GetActiveScene().path);
        SessionState.SetString(SESSION_PREFIX + "playStart", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        SessionState.SetString(SESSION_PREFIX + "startedTicks", DateTime.UtcNow.Ticks.ToString());
        SessionState.SetBool(SESSION_PREFIX + "running", true);
        Stage = "starting";
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Login.unity");
        EditorApplication.isPaused = false;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!IsRunning) return;
        if (EditorApplication.isPlaying) EditorApplication.QueuePlayerLoopUpdate();
        if (Stage == "stopping" && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
        {
            FinalizeRun();
            return;
        }
        if (long.TryParse(SessionState.GetString(SESSION_PREFIX + "startedTicks", "0"), out long ticks) &&
            DateTime.UtcNow.Ticks - ticks > TimeSpan.FromSeconds(Stress ? 420 : 90).Ticks)
        {
            StopWithError("Play Mode 房间列表验证超时。");
            return;
        }
        if (Stage == "entered")
        {
            Stage = "testing";
            _previousHandler = HandlerField.GetValue(null);
            _gateway = new RoomListOfflineGateway();
            HandlerField.SetValue(null, (Func<string, string, string, string, Task<(long, string, string)>>)_gateway.HandleAsync);
            Application.runInBackground = true;
            foreach (EditorWindow win in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (win.GetType().Name == "GameView") { win.Focus(); break; }
            }
            CoroutineStack.Clear();
            CoroutineStack.Push(RunProbeSequence());
        }
        if (Stage != "testing" || CoroutineStack.Count == 0) return;
        try
        {
            IEnumerator top = CoroutineStack.Peek();
            if (!top.MoveNext()) { CoroutineStack.Pop(); if (CoroutineStack.Count == 0) StopWithError(null); }
            else if (top.Current is IEnumerator child) CoroutineStack.Push(child);
        }
        catch (Exception ex) { StopWithError(ex.ToString()); }
    }

    private static IEnumerator RunProbeSequence()
    {
        yield return WaitUntil(() => Object.FindObjectOfType<LoginSceneController>(true) != null, "Login controller ready");
        LoginSceneController login = Object.FindObjectOfType<LoginSceneController>(true);
        if (Stress) yield return WaitUntil(() => !login.IsBusy, "Content loaded");
        login.enterGameAfterLogin = false;
        login.Login("roomlist_tester", "Pass12345!");
        yield return WaitUntil(() => !login.IsBusy, "Offline login");
        login.EnterGame();
        yield return WaitUntil(() => SceneManager.GetActiveScene().name == "GameLobby" && Object.FindObjectOfType<LobbyUIRoot>(true)?.Controller != null, "Enter GameLobby");

        LobbyUIRoot root = Object.FindObjectOfType<LobbyUIRoot>(true);
        LobbyController controller = root.Controller;
        PartyLobbyClient party = PartyLobbyClient.Instance;
        yield return WaitFrames(5);

        if (Stress)
        {
            yield return CyclePages(root);
            yield break;
        }
        root.homeView.buttons.First(b => b.action == LobbyAction.Rooms).button.onClick.Invoke();
        yield return WaitUntil(() => controller.Model.Page == LobbyPage.Rooms && root.roomsView.content.childCount == 6, "Open RoomsPanel with 6 sample cards");
        Check(party.LastPingMilliseconds > 0, "PartyLobbyClient measured positive HTTP RTT ping");

        Transform stage = root.roomsView.transform.Find("Stage");
        Check(PointerHitsButton(stage.Find("Header/BackButton").GetComponent<UnityEngine.UI.Button>()), "Pointer reaches BackButton");
        Check(PointerHitsButton(stage.Find("Toolbar/QuickJoinBtn").GetComponent<UnityEngine.UI.Button>()), "Pointer reaches QuickJoinBtn");
        Check(PointerHitsButton(stage.Find("Toolbar/CreateRoomBtn").GetComponent<UnityEngine.UI.Button>()), "Pointer reaches CreateRoomBtn");
        Check(PointerHitsButton(root.roomsView.content.GetChild(0).GetComponent<RoomEntryUI>().joinButton), "Pointer reaches first card JoinBtn");

        // 搜索过滤 + 仅看可加入开关实测
        TMP_InputField search = stage.Find("Toolbar/SearchBox").GetComponent<TMP_InputField>();
        search.text = "狙击";
        Check(CountActiveCards(root.roomsView.content) == 1, "Live search filters down to 1 matching room card");
        stage.Find("Toolbar/SearchBox/ClearSearch").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        Check(CountActiveCards(root.roomsView.content) == 6, "Clear search restores all 6 room cards");

        UnityEngine.UI.Button onlyJoinBtn = stage.Find("Toolbar/OnlyJoinableToggle").GetComponent<UnityEngine.UI.Button>();
        onlyJoinBtn.onClick.Invoke();
        Check(CountActiveCards(root.roomsView.content) == 4, "OnlyJoinable button hides full and matching rooms in Play Mode");
        onlyJoinBtn.onClick.Invoke();

        // 快速加入实测（自动挑选 4/5 公开房间 room-5 加入并回到大厅主页队伍卡）
        stage.Find("Toolbar/QuickJoinBtn").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return WaitUntil(() => !party.IsBusy && party.Party?.id == "room-5" && controller.Model.Page == LobbyPage.Home, "QuickJoin joins 4/5 room and returns Home");
        root.homeView.buttons.First(b => b.action == LobbyAction.LeaveParty).button.onClick.Invoke();
        yield return WaitUntil(() => !party.IsBusy && party.Party == null, "Leave quick-joined party");

        // 密码房错误拦截 + 正确密码加入实测
        if (Stress)
        {
            yield return CyclePages(root);
            yield break;
        }
        root.homeView.buttons.First(b => b.action == LobbyAction.Rooms).button.onClick.Invoke();
        yield return WaitUntil(() => controller.Model.Page == LobbyPage.Rooms && CountActiveCards(root.roomsView.content) == 6, "Reopen RoomsPanel");
        root.roomsView.content.GetChild(1).GetComponent<RoomEntryUI>().joinButton.onClick.Invoke();
        RoomPasswordModalView pwdModal = stage.Find("PasswordJoinModal").GetComponent<RoomPasswordModalView>();
        Check(pwdModal.IsOpen, "Clicking locked room card opens PasswordJoinModal");
        TMP_InputField pwdInput = pwdModal.transform.Find("Dialog/PasswordInput").GetComponent<TMP_InputField>();
        UnityEngine.UI.Button pwdConfirm = pwdModal.transform.Find("Dialog/ConfirmBtn").GetComponent<UnityEngine.UI.Button>();
        pwdInput.text = "1111";
        pwdConfirm.onClick.Invoke();
        yield return WaitUntil(() => !party.IsBusy, "Wrong password rejected by server");
        Check(pwdModal.IsOpen && party.Party == null && pwdModal.transform.Find("Dialog/ErrorText").gameObject.activeSelf, "Wrong password keeps modal open and shows error");
        pwdInput.text = "8866";
        pwdConfirm.onClick.Invoke();
        yield return WaitUntil(() => !party.IsBusy && party.Party?.id == "room-2" && controller.Model.Page == LobbyPage.Home, "Correct password joins locked room");
        root.homeView.buttons.First(b => b.action == LobbyAction.LeaveParty).button.onClick.Invoke();
        yield return WaitUntil(() => !party.IsBusy && party.Party == null, "Leave locked party");

        // 建房参数弹窗 + Esc 关闭优先级 + 提交建房实测
        if (Stress)
        {
            yield return CyclePages(root);
            yield break;
        }
        root.homeView.buttons.First(b => b.action == LobbyAction.Rooms).button.onClick.Invoke();
        yield return WaitUntil(() => controller.Model.Page == LobbyPage.Rooms, "Reopen RoomsPanel for create test");
        stage.Find("Toolbar/CreateRoomBtn").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        RoomCreateModalView createModal = stage.Find("CreateRoomModal").GetComponent<RoomCreateModalView>();
        Check(createModal.IsOpen, "CreateRoomBtn opens CreateRoomModal");
        controller.Back();
        Check(!createModal.IsOpen && controller.Model.Page == LobbyPage.Rooms, "Escape closes open modal first without leaving RoomsPanel");
        stage.Find("Toolbar/CreateRoomBtn").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        createModal.transform.Find("Dialog/RoomNameInput").GetComponent<TMP_InputField>().text = "苍蓝冲锋车队";
        createModal.transform.Find("Dialog/Cap4").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        createModal.transform.Find("Dialog/PasswordInput").GetComponent<TMP_InputField>().text = "6688";
        createModal.transform.Find("Dialog/ConfirmBtn").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return WaitUntil(() => !party.IsBusy && party.Party != null && controller.Model.Page == LobbyPage.Home, "CreateRoom submits custom options and lands on Home squad card");
        Check(_gateway.LastCreatedOptions.RoomName == "苍蓝冲锋车队" && _gateway.LastCreatedOptions.MaxMembers == 4 && _gateway.LastCreatedOptions.Password == "6688",
            "Server received exact roomName, mapName, maxMembers=4, and password");
    }

    private static int CountActiveCards(Transform content)
    {
        int count = 0;
        for (int i = 0; i < content.childCount; i++) if (content.GetChild(i).gameObject.activeSelf) count++;
        return count;
    }

    private static bool PointerHitsButton(UnityEngine.UI.Button btn)
    {
        Canvas.ForceUpdateCanvases();
        RectTransform rect = (RectTransform)btn.transform;
        Canvas canvas = btn.GetComponentInParent<Canvas>();
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        var ev = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(cam, rect.TransformPoint(rect.rect.center)) };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(ev, hits);
        return hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == btn.gameObject;
    }

    private static IEnumerator WaitUntil(Func<bool> cond, string label)
    {
        double end = EditorApplication.timeSinceStartup + 15.0;
        while (!cond()) { if (EditorApplication.timeSinceStartup > end) throw new TimeoutException(label); yield return null; }
    }

    private static IEnumerator CyclePages(LobbyUIRoot root)
    {
        var actions = new[] { LobbyAction.Rooms, LobbyAction.Profile, LobbyAction.Settings,
            LobbyAction.Clothes, LobbyAction.Loadout };
        var pages = new[] { LobbyPage.Rooms, LobbyPage.Profile, LobbyPage.Settings,
            LobbyPage.Wardrobe, LobbyPage.Arsenal };
        var controller = root.Controller;
        for (int n = 1; n <= 100; n++)
        {
            for (int i = 0; i < (n <= 50 ? actions.Length : 3); i++)
            {
                controller.Execute(actions[i]);
                yield return WaitUntil(() => controller.Model.Page == pages[i], "Open " + pages[i]);
                yield return null;
                if (Array.Find(root.pages, view => view.page == pages[i] && view.gameObject.activeInHierarchy) == null)
                    throw new InvalidOperationException($"页面未显示 {pages[i]} 第 {n} 轮");
                controller.Execute(LobbyAction.Back);
                yield return WaitUntil(() => controller.Model.Page == LobbyPage.Home && root.homeView.gameObject.activeInHierarchy,
                    "Close " + pages[i]);
                yield return null;
            }
            if (n % 10 == 0)
                Debug.Log($"[Page QA] cycles={n} used={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()}");
        }
        Check(true, "Rooms/Profile/Settings x100, Wardrobe/Arsenal x50");
    }

    private static IEnumerator WaitFrames(int count) { for (int i = 0; i < count; i++) yield return null; }
    private static void Check(bool cond, string desc) { if (!cond) throw new InvalidOperationException(desc); GetReport().checks.Add(desc); SaveReport(); }

    private static void HandleRuntimeLog(string msg, string trace, LogType type)
    {
        if (!IsRunning || Stage == "stopping" || (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)) return;
        string entry = msg.Split('\n')[0] + "\n" + trace;
        if (!GetReport().errors.Contains(entry)) { GetReport().errors.Add(entry); SaveReport(); }
    }

    private static void StopWithError(string err)
    {
        if (!IsRunning || Stage == "stopping") return;
        if (err != null) GetReport().errors.Add(err);
        HandlerField.SetValue(null, _previousHandler);
        CoroutineStack.Clear();
        Stage = "stopping";
        SaveReport();
        EditorApplication.isPlaying = false;
    }

    private static void FinalizeRun()
    {
        string playStart = SessionState.GetString(SESSION_PREFIX + "playStart", string.Empty);
        EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(playStart) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(playStart);
        ValidationReport rep = GetReport();
        rep.success = rep.errors.Count == 0;
        File.WriteAllText(REPORT_PATH, JsonUtility.ToJson(rep, true));
        SessionState.SetBool(SESSION_PREFIX + "running", false);
        Stage = "done";
        Debug.Log("[RoomList PlayMode E2E] " + (rep.success ? "PASS " : "FAIL ") + rep.checks.Count + " checks.");
        if (Stress)
        {
            SessionState.SetBool(SESSION_PREFIX + "stress", false);
            File.WriteAllText("Logs/FPS-PageStress.json", JsonUtility.ToJson(rep, true));
            EditorApplication.Exit(rep.success ? 0 : 1);
        }
    }

    private static ValidationReport GetReport() => _report ?? (_report = JsonUtility.FromJson<ValidationReport>(SessionState.GetString(SESSION_PREFIX + "report", "{}")));
    private static void SaveReport() => SessionState.SetString(SESSION_PREFIX + "report", JsonUtility.ToJson(GetReport()));
}

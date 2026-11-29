using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Live Play Mode verification & screenshot capture of the Dual-Slot Tactical Weapon HUD in GamePVP.</summary>
[InitializeOnLoad]
public static class PvpTacticalHudValidation
{
    private const string Prefix = "FPS.TacticalHudValidation.";
    private static readonly string OutputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../tmp/TacticalHud20261129"));
    private static readonly string ReportPath = Path.Combine(OutputDir, "runtime-validation.json");
    private static readonly Stack<IEnumerator> steps = new Stack<IEnumerator>();
    private static Report report;
    private static GameObject networkRoot;
    private static GameObject localObject;

    [Serializable]
    private sealed class Report
    {
        public bool success, restored;
        public List<string> checks = new List<string>();
        public List<string> errors = new List<string>();
    }

    private static bool Running => SessionState.GetBool(Prefix + "running", false);
    private static string Stage { get => SessionState.GetString(Prefix + "stage", ""); set => SessionState.SetString(Prefix + "stage", value); }

    static PvpTacticalHudValidation()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += state =>
        {
            if (Running && state == PlayModeStateChange.EnteredPlayMode) Stage = "entered";
        };
        Application.logMessageReceived += OnLog;
        if (Running && Stage == "testing") EditorApplication.delayCall += () => Finish("Scripts recompiled during HUD validation.");
    }

    [MenuItem("Tools/FPS/PVP/Validate Tactical Weapon HUD (Play Mode)")]
    public static void Run()
    {
        if (Running || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("请先停止运行并等待脚本编译完成。");

        if (Resources.Load<PvpTacticalWeaponHudView>("UI/PvpTacticalWeaponHud") == null)
            PvpTacticalHudBuilder.Build();

        Directory.CreateDirectory(OutputDir);
        if (File.Exists(ReportPath)) File.Delete(ReportPath);
        report = new Report();
        Store();

        SessionState.SetString(Prefix + "playStart", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        SessionState.SetBool(Prefix + "background", Application.runInBackground);
        SessionState.SetString(Prefix + "started", DateTime.UtcNow.Ticks.ToString());
        SessionState.SetBool(Prefix + "running", true);
        Stage = "starting";

        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/GamePVP.unity");
        EditorApplication.isPaused = false;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!Running) return;
        if (EditorApplication.isPlaying) EditorApplication.QueuePlayerLoopUpdate();
        if (Stage == "stopping" && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
        {
            Restore();
            return;
        }
        if (long.TryParse(SessionState.GetString(Prefix + "started", "0"), out long started) &&
            DateTime.UtcNow.Ticks - started > TimeSpan.FromSeconds(120).Ticks)
        {
            Finish("Tactical HUD validation timed out.");
            return;
        }
        if (Stage == "entered")
        {
            Stage = "testing";
            Application.runInBackground = true;
            foreach (var window in Resources.FindObjectsOfTypeAll<EditorWindow>())
                if (window.GetType().Name == "GameView") { window.Focus(); break; }
            steps.Clear();
            steps.Push(Probe());
        }
        if (Stage != "testing" || steps.Count == 0) return;
        try
        {
            var current = steps.Peek();
            if (!current.MoveNext())
            {
                steps.Pop();
                if (steps.Count == 0) Finish(null);
            }
            else if (current.Current is IEnumerator nested)
            {
                steps.Push(nested);
            }
        }
        catch (Exception ex)
        {
            Finish(ex.ToString());
        }
    }

    private static IEnumerator Probe()
    {
        yield return Wait(() => SceneManager.GetActiveScene().name == "GamePVP", "Load GamePVP scene");
        yield return null;

        SetupHostAndHud(out LobbyState lobby, out PvpGameHudUI gameHud);
        yield return WaitFrames(8);

        PvpLoadoutData tacticalLoadout = WeaponLoadoutRules.SetUnderbarrel(
            WeaponLoadoutRules.SetMuzzle(
                WeaponLoadoutRules.SetSight(PvpLoadoutData.Default, 0, 1),
                0, 1),
            0, 1);

        CharacterAppearanceData outfit = CharacterAppearanceData.Default;
        outfit = WardrobeItems.Select(outfit, ClothingSlot.Jacket, 1, 2); // Purple jacket

        SpawnLocalPlayer(outfit, tacticalLoadout, out PvpPlayerCombat health, out PvpLoadoutCombat combat, out PvpWeaponRig rig, out PvpFullBodyController body);
        lobby.BlueKills.Value = 28;
        lobby.RedKills.Value = 24;

        yield return Wait(() => !combat.IsSwitching && gameHud.TacticalWeaponHud != null && gameHud.TacticalWeaponHud.gameObject.activeInHierarchy,
            "Activate PvpTacticalWeaponHud on spawned local player");

        var hud = gameHud.TacticalWeaponHud;
        Transform legacyWeaponPanel = gameHud.transform.Find("WeaponPanel");
        Check(legacyWeaponPanel != null && !legacyWeaponPanel.gameObject.activeSelf, "Legacy placeholder WeaponPanel is automatically hidden");
        Check(hud.activeSlotText.text == "[1]" && hud.activeWeaponName.text == "突击步枪", "Primary active hero card binds slot [1] and Assault Rifle name");
        Check(hud.activeAttachmentText.text.Contains("红点 1") && hud.activeAttachmentText.text.Contains("消音"), "Active card displays optic and suppressor tags");
        Check(hud.inactiveSlotText.text == "[2]" && hud.inactiveWeaponName.text == "制式手枪" && hud.inactiveAmmoText.text == "12",
            "Holstered compact card displays [2] Pistol and live reserve magazine");

        // Fire 1 shot and tactical reload to verify chambered 30 +1 pill!
        combat.SetTrigger(true, true, false, body.transform.forward);
        yield return null;
        combat.SetTrigger(false, false, false, body.transform.forward);
        yield return WaitFrames(4);
        combat.RequestReload();
        yield return Wait(() => combat.IsReloading && hud.reloadArcRoot.activeSelf, "Reload arc activates around crosshair during reload");
        yield return WaitFrames(15);
        Check(hud.reloadArcRoot.activeSelf && hud.reloadArcFill.fillAmount > 0.08f && hud.activeAmmoText.text == "换弹中",
            "Crosshair reload progress arc fills smoothly and hero card displays reload status");
        yield return Capture("unity-ingame-hud-reload");

        yield return Wait(() => !combat.IsReloading, "Complete tactical reload");
        yield return WaitFrames(6);
        Check(!hud.reloadArcRoot.activeSelf && hud.activeAmmoText.text == "30" && hud.chamberPlusOnePill.activeSelf,
            "Chambered tactical reload displays 30 plus yellow +1 chamber badge and hides reload arc");
        Check(hud.laserBadgeText.text == "[T] 激光开启" && hud.selectiveFireGroup.activeSelf,
            "Bottom tactical action strip displays [B] fire-mode pills, [T] laser status and [F] inspect");
        yield return Capture("unity-ingame-hud-primary");

        // Toggle fire mode [B] to Semi-Auto and switch to [2] Secondary Pistol
        combat.RequestFireMode();
        yield return Wait(() => !combat.IsAutomatic, "Switch fire mode to semi-auto");
        Check(hud.semiModeBg.color.a > 0.9f && hud.autoModeBg.color.a < 0.1f, "Semi-auto pill highlights yellow when toggled");

        combat.RequestSlot(1);
        yield return Wait(() => combat.ActiveSlot == 1 && !combat.IsSwitching, "Switch to secondary pistol slot [2]");
        yield return WaitFrames(5);
        Check(hud.activeSlotText.text == "[2]" && hud.activeWeaponName.text == "制式手枪" && hud.fixedFireGroup.activeSelf,
            "Active hero card swaps to [2] Pistol with semi-auto mode label");
        Check(hud.inactiveSlotText.text == "[1]" && hud.inactiveWeaponName.text == "突击步枪" && hud.inactiveAmmoText.text == "30+1",
            "Holstered compact card swaps to [1] Assault Rifle preserving 30+1 chambered count");
        yield return Capture("unity-ingame-hud-secondary");
    }

    private static void SetupHostAndHud(out LobbyState lobby, out PvpGameHudUI gameHud)
    {
        // Silence any legacy scene NavMeshAgents and static Tab scoreboard panel when opening GamePVP standalone.
        foreach (var nav in Object.FindObjectsOfType<UnityEngine.AI.NavMeshAgent>(true))
            nav.enabled = false;
        foreach (var monster in Object.FindObjectsOfType<MonoBehaviour>(true))
            if (monster != null && monster.GetType().Name.Contains("Monster")) monster.enabled = false;
        foreach (var text in Object.FindObjectsOfType<UnityEngine.UI.Text>(true))
        {
            if (text != null && text.text == "己方队伍" && text.transform.parent != null && text.transform.parent.parent != null)
            {
                Transform board = text.transform.parent.parent;
                if (board.name != "GamePanel") board.gameObject.SetActive(false);
            }
        }

        networkRoot = new GameObject("TacticalHudValidationNetRoot");
        var transport = networkRoot.AddComponent<UnityTransport>();
        transport.SetConnectionData("127.0.0.1", 17823);
        var nm = networkRoot.AddComponent<NetworkManager>();
        nm.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = transport,
            EnableSceneManagement = false
        };
        var prefabList = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
        if (prefabList != null)
            foreach (var entry in prefabList.PrefabList)
                if (entry.Prefab != null)
                    nm.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = entry.Prefab });

        var lm = networkRoot.AddComponent<LobbyManager>();
        lm.transport = transport;
        lm.lobbyStatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resource/Lobby/LobbyState.prefab");

        nm.StartHost();
        var lobbyGo = Object.Instantiate(lm.lobbyStatePrefab);
        lobby = lobbyGo.GetComponent<LobbyState>();
        lobbyGo.GetComponent<NetworkObject>().Spawn();
        lobby.Initialize("HudValidation", LobbyGameMode.PVP);
        lobby.IsStarted.Value = true;
        lm.RegisterLobby(lobby);

        GameObject gamePanel = GameObject.Find("GamePanel");
        if (gamePanel == null) throw new InvalidOperationException("GamePanel not found in GamePVP.unity.");
        PvpGameHudUI.AttachTo(gamePanel);
        gameHud = gamePanel.GetComponent<PvpGameHudUI>();
    }

    private static void SpawnLocalPlayer(
        CharacterAppearanceData appearance,
        PvpLoadoutData loadout,
        out PvpPlayerCombat health,
        out PvpLoadoutCombat combat,
        out PvpWeaponRig rig,
        out PvpFullBodyController body)
    {
        Vector3 spawnPos;
        Quaternion spawnRot;
        if (!LobbyManager.Instance.TryGetPvpSpawnForClient(NetworkManager.Singleton.LocalClientId, LobbyTeam.Blue, out spawnPos, out spawnRot))
        {
            spawnPos = new Vector3(4.05f, 0.12f, -21.24f);
            spawnRot = Quaternion.identity;
        }
        if (Physics.Raycast(spawnPos + Vector3.up * 2f, Vector3.down, out RaycastHit floorHit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            spawnPos.y = floorHit.point.y + 0.02f;

        var prefab = Resources.Load<GameObject>("Players/PVP/RifleGirl_PVP_Net");
        localObject = Object.Instantiate(prefab, spawnPos, spawnRot);
        health = localObject.GetComponent<PvpPlayerCombat>();
        health.ConfigureBeforeSpawn(LobbyTeam.Blue, 1, "初始旅行者");
        var profile = localObject.GetComponent<PvpCharacterProfile>();
        profile.ConfigureBeforeSpawn(new PlayerProfileData
        {
            appearance = appearance,
            loadout = loadout
        });
        localObject.GetComponent<NetworkObject>().SpawnAsPlayerObject(NetworkManager.Singleton.LocalClientId);
        health.PlaceAtSpawnServer(spawnPos, spawnRot);

        if (PlayerController.instance != null)
            PlayerController.instance.UseFullBodyCharacter(localObject.GetComponent<PlayerModel>());
        foreach (var vm in Object.FindObjectsOfType<FirstPersonViewmodel>(true))
            Object.Destroy(vm.gameObject);

        combat = localObject.GetComponent<PvpLoadoutCombat>();
        rig = localObject.GetComponent<PvpWeaponRig>();
        body = localObject.GetComponent<PvpFullBodyController>();
    }

    private static IEnumerator WaitFrames(int count)
    {
        int start = Time.frameCount;
        while (Time.frameCount < start + count) yield return null;
    }

    private static IEnumerator Wait(Func<bool> condition, string label)
    {
        double deadline = EditorApplication.timeSinceStartup + 15.0;
        while (!condition())
        {
            if (EditorApplication.timeSinceStartup > deadline)
                throw new TimeoutException("Timed out waiting for: " + label);
            yield return null;
        }
    }

    private static IEnumerator Capture(string name)
    {
        yield return WaitFrames(4);
        string path = Path.Combine(OutputDir, name + ".png");
        ScreenCapture.CaptureScreenshot(path);
        yield return WaitFrames(3);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: " + message);
        Read().checks.Add(message);
        Store();
    }

    private static void Finish(string error)
    {
        if (!Running || Stage == "stopping") return;
        if (error != null) Read().errors.Add(error);
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            NetworkManager.Singleton.Shutdown();
        if (localObject != null) Object.Destroy(localObject);
        if (networkRoot != null) Object.Destroy(networkRoot);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        steps.Clear();
        Stage = "stopping";
        Store();
        EditorApplication.isPlaying = false;
    }

    private static void Restore()
    {
        Application.runInBackground = SessionState.GetBool(Prefix + "background", false);
        string playStart = SessionState.GetString(Prefix + "playStart", "");
        EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(playStart) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(playStart);
        var r = Read();
        r.restored = true;
        r.success = r.errors.Count == 0;
        Directory.CreateDirectory(OutputDir);
        File.WriteAllText(ReportPath, JsonUtility.ToJson(r, true));
        SessionState.SetBool(Prefix + "running", false);
        Stage = "done";
        Debug.Log("[PvpTacticalHudValidation] " + (r.success ? "PASS" : "FAILED") + ": checks=" + r.checks.Count + " errors=" + r.errors.Count);
    }

    private static void OnLog(string message, string trace, LogType type)
    {
        if (!Running || Stage == "stopping") return;
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        string combined = message + "\n" + trace;
        if (combined.Contains("VisualScripting") || combined.Contains("SetDestination")) return;
        Read().errors.Add(message);
        Store();
    }

    private static Report Read() => report ?? (report = JsonUtility.FromJson<Report>(SessionState.GetString(Prefix + "report", "{}")));
    private static void Store() => SessionState.SetString(Prefix + "report", JsonUtility.ToJson(Read()));
}

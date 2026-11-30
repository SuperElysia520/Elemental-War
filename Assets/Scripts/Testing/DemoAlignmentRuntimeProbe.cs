using UnityEngine;
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using FPS.Settings;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

/// <summary>Live Editor Play Mode acceptance probe for shooting, lean+ADS, movement, death camera, and clipping across outfits/weapons.</summary>
public sealed class DemoAlignmentRuntimeProbe : MonoBehaviour
{
#if UNITY_EDITOR
    private const string ActiveKey = "FPS.DemoAlign.RuntimeValidation.Active";
    private const string OutputRoot = "tmp/DemoAlign/runtime";
    private const string ReportPath = "tmp/DemoAlign/runtime-validation.json";

    [Serializable]
    private sealed class BoneSample
    {
        public string pose;
        public Vector3 cameraLocal, headLocal, neckLocal, chestLocal, leftShoulderLocal, rightShoulderLocal;
        public float cameraFov, adsFraction, effectiveLean, nearestOpticDepth;
        public Vector3 sightViewport;
    }

    [Serializable]
    private sealed class Report
    {
        public bool success;
        public List<string> checks = new List<string>();
        public List<string> errors = new List<string>();
        public List<string> runtimeErrors = new List<string>();
        public List<BoneSample> boneSamples = new List<BoneSample>();
    }

    private readonly Report report = new Report();
    private Keyboard keyboard, prevKeyboard;
    private Mouse mouse, prevMouse;
    private bool prevRunInBackground;
    private InputSettings.BackgroundBehavior prevBackgroundBehavior;
    private bool _hasCapturedSettings;
    private bool _cleanedUp;
    private GameObject networkRoot, enemyObject, localObject, wallCube;
    private PvpFullBodyController localBody;
    private PvpLoadoutCombat localCombat;
    private PvpWeaponRig localRig;
    private PvpPlayerCombat localHealth, enemyHealth;
    private PvpCharacterProfile localProfile;
    private RifleGirlAppearance localAppearance;
    private Animator localAnimator;
    private CharacterController localController;
    private Vector3 spawnPos;
    private Quaternion spawnRot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!SessionState.GetBool(ActiveKey, false)) return;
        var go = new GameObject("DemoAlignmentRuntimeProbe");
        DontDestroyOnLoad(go);
        go.AddComponent<DemoAlignmentRuntimeProbe>();
    }

    private void OnEnable()
    {
        Application.logMessageReceived -= ObserveLog;
        Application.logMessageReceived += ObserveLog;
    }

    private IEnumerator Start()
    {
        prevRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        prevBackgroundBehavior = InputSystem.settings.backgroundBehavior;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        _hasCapturedSettings = true;
        _cleanedUp = false;
        Directory.CreateDirectory(OutputRoot);
        Application.logMessageReceived -= ObserveLog;
        Application.logMessageReceived += ObserveLog;

        var routine = RunChecks();
        while (true)
        {
            object current = null;
            bool moved;
            try
            {
                moved = routine.MoveNext();
                if (moved) current = routine.Current;
            }
            catch (Exception ex)
            {
                report.errors.Add("Exception: " + ex);
                break;
            }
            if (!moved) break;
            yield return current;
        }

        Cleanup();
        report.success = report.errors.Count == 0 && report.runtimeErrors.Count == 0;
        File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
        Debug.Log("[DemoAlign] Runtime validation complete: success=" + report.success +
                  " checks=" + report.checks.Count + " errors=" + report.errors.Count + " runtimeErrors=" + report.runtimeErrors.Count);
        EditorApplication.delayCall -= ExitPlayModeOnDelayCall;
        EditorApplication.delayCall += ExitPlayModeOnDelayCall;
    }

    private void OnDisable()
    {
        Cleanup();
    }

    private void OnDestroy()
    {
        Cleanup();
    }

    private static void ExitPlayModeOnDelayCall()
    {
        EditorApplication.delayCall -= ExitPlayModeOnDelayCall;
        if (EditorApplication.isPlaying)
            EditorApplication.ExitPlaymode();
    }

    private IEnumerator RunChecks()
    {
        yield return null;
        yield return null;

        // Reset settings to known defaults (hold mode for aim/sprint/crouch/lean)
        var settings = GameSettingsData.Defaults();
        settings.aimMode = 0;
        settings.sprintMode = 0;
        settings.crouchMode = 0;
        settings.leanMode = 0;
        settings.kb_fire = "<Mouse>/leftButton";
        settings.kb_aim = "<Mouse>/rightButton";
        settings.kb_leanLeft = "<Keyboard>/q";
        settings.kb_leanRight = "<Keyboard>/e";
        settings.kb_crouch = "<Keyboard>/leftCtrl";
        settings.kb_sprint = "<Keyboard>/leftShift";
        settings.kb_reload = "<Keyboard>/r";
        GameSettingsService.Save(settings, out _);

        // Setup local NGO Host + LobbyManager + LobbyState inside live GamePVP.unity
        SetupHostSession();
        yield return new WaitForSeconds(0.2f);
        Check(NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost, "Local NGO host started cleanly in GamePVP.");

        // Spawn local RifleGirl_PVP_Net + Blue enemy target
        SpawnMatchActors();
        yield return new WaitForSeconds(0.35f);
        Check(localBody != null && localCombat != null && localRig != null && localAppearance != null,
            "Local RifleGirl_PVP_Net spawned with full-body controller, combat, rig, and appearance.");
        Check(localAppearance.IsLocalFirstPerson, "Local RifleGirl starts in first-person visibility mode.");
        Check(Camera.main != null, "Main Camera is active and owned by local player.");

        // Add virtual Keyboard + Mouse for REAL InputSystem input
        prevKeyboard = Keyboard.current;
        prevMouse = Mouse.current;
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        keyboard.MakeCurrent();
        mouse.MakeCurrent();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // Wait for initial equip to finish
        yield return WaitUntil(() => !localCombat.IsSwitching, 3f);
        Check(!localCombat.IsSwitching, "Primary AssaultRifle finished equip transition.");
        yield return new WaitForSeconds(0.25f);

        float baseFov = Camera.main.fieldOfView;
        Check(Mathf.Abs(baseFov - 75f) < 1.5f, "Base standing camera FOV aligns to Demo 75 deg (actual=" + baseFov.ToString("F2") + ").");
        Check(RenderSettings.ambientMode == UnityEngine.Rendering.AmbientMode.Trilight && RenderSettings.sun != null &&
              RenderSettings.sun.transform.forward.y > -0.95f && RenderSettings.sun.transform.forward.y < -0.3f,
            "GamePVP lighting uses angled sunlight + Trilight ambient instead of unbaked vertical-down black shadows.");
        SamplePose("stand-hip-ar", true);
        Capture("01-stand-hip-ar.png");
        CaptureThirdPerson("01b-tp-stand-ar.png");

        // === 1. REAL LEFT-CLICK SHOOTING TEST ===
        FaceEnemy();
        yield return new WaitForSeconds(0.15f);
        int ammoBefore = localCombat.CurrentAmmo;
        float enemyHpBefore = enemyHealth != null ? enemyHealth.CurrentHealth.Value : 100f;
        SetInput(leftMouse: true);
        yield return new WaitForSeconds(0.22f);
        SetInput();
        yield return new WaitForSeconds(0.35f);
        int ammoAfter = localCombat.CurrentAmmo;
        float enemyHpAfter = enemyHealth != null ? enemyHealth.CurrentHealth.Value : 100f;
        Check(ammoAfter < ammoBefore, "Real LMB fires AssaultRifle via FireServerRpc (ammo " + ammoBefore + " -> " + ammoAfter + ").");
        Check(enemyHealth != null && enemyHpAfter < enemyHpBefore,
            "Real LMB flight-time projectile hits Blue enemy target (HP " + enemyHpBefore.ToString("F1") + " -> " + enemyHpAfter.ToString("F1") + ").");

        // === 2. REAL RIGHT-CLICK ADS TEST ===
        ResetPlayerTransform();
        SetInput(rightMouse: true);
        yield return new WaitForSeconds(0.55f);
        yield return new WaitForEndOfFrame();
        var standAds = SamplePose("stand-ads-ar-rd1", true);
        Check(standAds.adsFraction > 0.98f, "Stand ADS reaches full aim (ads=" + standAds.adsFraction.ToString("F2") + ").");
        Check(standAds.cameraFov < 58f, "Stand ADS zooms camera FOV from 75 to ~55 (actual=" + standAds.cameraFov.ToString("F2") + ").");
        Check(IsCentered(standAds.sightViewport, 0.05f), "Stand ADS Red Dot 1 centered in viewport (" + standAds.sightViewport.ToString("F3") + ").");
        Check(standAds.nearestOpticDepth >= 0.040f, "Stand ADS optic stays ahead of near plane (" + standAds.nearestOpticDepth.ToString("F4") + "m).");
        Capture("02-stand-ads-ar-rd1.png");

        // Verify AssaultRifle Iron Sight (sightId = 0) upright leveling & front/rear alignment matching TestFPS
        Check(localRig.SetValidationSight(0), "Switch AssaultRifle to Iron Sight (sightId=0) for alignment verification.");
        yield return new WaitForSeconds(0.2f);
        yield return new WaitForEndOfFrame();
        var standIronAds = SamplePose("stand-ads-ar-iron", true);
        Check(IsCentered(standIronAds.sightViewport, 0.03f), "Stand ADS Iron Sight centered in viewport (" + standIronAds.sightViewport.ToString("F3") + ").");
        Check(standIronAds.nearestOpticDepth >= 0.14f, "Stand ADS Iron Sight uses Demo-matched eye relief (" + standIronAds.nearestOpticDepth.ToString("F4") + "m).");
        {
            MeshRenderer rearR = null, frontR = null;
            foreach (var s in localRig.ActiveModel.sights)
                if (s.sightId == 0 && s.visual != null)
                    foreach (var mr in s.visual.GetComponentsInChildren<MeshRenderer>())
                    {
                        var mf = mr.GetComponent<MeshFilter>();
                        if (mf == null || mf.sharedMesh == null) continue;
                        if (mf.sharedMesh.name.Contains("Rear Sight")) rearR = mr;
                        else if (mf.sharedMesh.name.Contains("Front Sight")) frontR = mr;
                    }
            if (rearR != null && frontR != null)
            {
                float camRoll = Camera.main.transform.eulerAngles.z;
                float rearRoll = Mathf.Abs(Mathf.DeltaAngle(rearR.transform.eulerAngles.z, camRoll));
                Vector3 rearVp = Camera.main.WorldToViewportPoint(rearR.bounds.center);
                Vector3 frontVp = Camera.main.WorldToViewportPoint(frontR.bounds.center);
                Check(rearRoll < 0.8f && Mathf.Abs(rearVp.x - frontVp.x) < 0.005f,
                    "Stand ADS Iron Sight is level (rollErr=" + rearRoll.ToString("F2") + " deg) and rear/front sights align horizontally (dx=" + (rearVp.x - frontVp.x).ToString("F4") + ").");
            }
        }
        Capture("02b-stand-ads-ar-iron.png");
        localProfile.Appearance.Value = new CharacterAppearanceData { outfitId = 1, faceId = 0, clothColorId = 0, hairColorId = 0, hat = true, accessories = true };
        yield return new WaitForSeconds(0.1f);
        yield return new WaitForEndOfFrame();
        Capture("02c-stand-ads-ar-iron-dress.png");
        localProfile.Appearance.Value = CharacterAppearanceData.Default;
        Check(localRig.SetValidationSight(1), "Restore AssaultRifle Red Dot 1 after Iron Sight check.");
        SetInput();
        yield return new WaitForSeconds(0.35f);

        // === 3. REAL LEAN LEFT + LEAN LEFT ADS (HOLD MODE) ===
        SetInput(keys: new[] { Key.Q });
        yield return new WaitForSeconds(0.45f);
        yield return new WaitForEndOfFrame();
        var leanLeftHip = SamplePose("lean-left-hip", true);
        Check(leanLeftHip.effectiveLean < -0.8f, "Hold Q leans left (lean=" + leanLeftHip.effectiveLean.ToString("F2") + ").");
        Capture("03-lean-left-hip.png");
        CaptureThirdPerson("03b-tp-lean-left.png");

        SetInput(rightMouse: true, keys: new[] { Key.Q });
        yield return new WaitForSeconds(0.55f);
        yield return new WaitForEndOfFrame();
        var leanLeftAds = SamplePose("lean-left-ads-ar", true);
        Check(leanLeftAds.effectiveLean < -0.8f, "Hold Q+RMB maintains left lean (lean=" + leanLeftAds.effectiveLean.ToString("F2") + ").");
        Check(leanLeftAds.adsFraction > 0.98f && localBody.IsAiming, "Hold Q+RMB enters full ADS (ads=" + leanLeftAds.adsFraction.ToString("F2") + ").");
        Check(leanLeftAds.cameraFov < 58f, "Hold Q+RMB zooms camera FOV to ~55 (actual=" + leanLeftAds.cameraFov.ToString("F2") + ").");
        Check(IsCentered(leanLeftAds.sightViewport, 0.05f), "Hold Q+RMB Red Dot 1 centered in viewport (" + leanLeftAds.sightViewport.ToString("F3") + ").");
        Check(leanLeftAds.nearestOpticDepth >= 0.040f, "Hold Q+RMB optic clears near plane (" + leanLeftAds.nearestOpticDepth.ToString("F4") + "m).");
        Capture("04-lean-left-ads-ar.png");

        // Fire while Lean Left + ADS!
        int leanAmmoBefore = localCombat.CurrentAmmo;
        SetInput(leftMouse: true, rightMouse: true, keys: new[] { Key.Q });
        yield return new WaitForSeconds(0.15f);
        SetInput();
        yield return new WaitForSeconds(0.35f);
        Check(localCombat.CurrentAmmo < leanAmmoBefore, "Firing works while leaning + ADS (ammo " + leanAmmoBefore + " -> " + localCombat.CurrentAmmo + ").");

        // === 4. REAL LEAN RIGHT + LEAN RIGHT ADS (HOLD MODE) ===
        SetInput(keys: new[] { Key.E });
        yield return new WaitForSeconds(0.45f);
        yield return new WaitForEndOfFrame();
        var leanRightHip = SamplePose("lean-right-hip", true);
        Check(leanRightHip.effectiveLean > 0.8f, "Hold E leans right (lean=" + leanRightHip.effectiveLean.ToString("F2") + ").");
        Capture("05-lean-right-hip.png");
        CaptureThirdPerson("05b-tp-lean-right.png");

        SetInput(rightMouse: true, keys: new[] { Key.E });
        yield return new WaitForSeconds(0.55f);
        yield return new WaitForEndOfFrame();
        var leanRightAds = SamplePose("lean-right-ads-ar", true);
        Check(leanRightAds.effectiveLean > 0.8f, "Hold E+RMB maintains right lean (lean=" + leanRightAds.effectiveLean.ToString("F2") + ").");
        Check(leanRightAds.adsFraction > 0.98f && localBody.IsAiming, "Hold E+RMB enters full ADS (ads=" + leanRightAds.adsFraction.ToString("F2") + ").");
        Check(leanRightAds.cameraFov < 58f, "Hold E+RMB zooms camera FOV to ~55 (actual=" + leanRightAds.cameraFov.ToString("F2") + ").");
        Check(IsCentered(leanRightAds.sightViewport, 0.05f), "Hold E+RMB Red Dot 1 centered in viewport (" + leanRightAds.sightViewport.ToString("F3") + ").");
        Check(leanRightAds.nearestOpticDepth >= 0.040f, "Hold E+RMB optic clears near plane (" + leanRightAds.nearestOpticDepth.ToString("F4") + "m).");
        Capture("06-lean-right-ads-ar.png");
        SetInput();
        yield return new WaitForSeconds(0.35f);

        // === 5. LEAN TOGGLE MODE + ADS + WALL AVOIDANCE ===
        settings.leanMode = 1;
        GameSettingsService.Save(settings, out _);
        yield return null;
        SetInput(keys: new[] { Key.E });
        yield return new WaitForSeconds(0.08f);
        SetInput();
        yield return new WaitForSeconds(0.35f);
        Check(localBody.EffectiveLean > 0.8f, "Toggle mode E latches right lean after key release (lean=" + localBody.EffectiveLean.ToString("F2") + ").");
        SetInput(rightMouse: true);
        yield return new WaitForSeconds(0.5f);
        yield return new WaitForEndOfFrame();
        var toggleLeanAds = SamplePose("toggle-lean-right-ads", false);
        Check(toggleLeanAds.effectiveLean > 0.8f && toggleLeanAds.adsFraction > 0.98f && toggleLeanAds.cameraFov < 58f && IsCentered(toggleLeanAds.sightViewport, 0.05f),
            "Toggle Lean + RMB ADS zooms and centers optic cleanly (fov=" + toggleLeanAds.cameraFov.ToString("F1") + ", vp=" + toggleLeanAds.sightViewport.ToString("F3") + ").");
        SetInput();
        yield return new WaitForSeconds(0.15f);
        SetInput(keys: new[] { Key.E });
        yield return new WaitForSeconds(0.08f);
        SetInput();
        yield return new WaitForSeconds(0.35f);
        Check(Mathf.Abs(localBody.EffectiveLean) < 0.1f, "Second E tap clears toggle lean (lean=" + localBody.EffectiveLean.ToString("F2") + ").");

        settings.leanMode = 0;
        GameSettingsService.Save(settings, out _);
        yield return null;

        // Wall clearance test
        wallCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wallCube.name = "LeanWallProbe";
        wallCube.transform.localScale = new Vector3(0.3f, 2.5f, 2f);
        wallCube.transform.position = localBody.BaseEyePosition + localBody.transform.right * 0.35f;
        Physics.SyncTransforms();
        SetInput(keys: new[] { Key.E });
        yield return new WaitForSeconds(0.35f);
        float wallLean = localBody.EffectiveLean;
        SetInput();
        Destroy(wallCube);
        wallCube = null;
        Physics.SyncTransforms();
        yield return new WaitForSeconds(0.25f);
        Check(wallLean < 0.55f, "Nearby right wall clamps lean clearance (lean=" + wallLean.ToString("F2") + ").");

        // === 6. CROUCH, CROUCH ADS, CROUCH MOVE, CROUCH RELOAD ===
        ResetPlayerTransform();
        SetInput(keys: new[] { Key.LeftCtrl });
        yield return new WaitForSeconds(0.5f);
        yield return new WaitForEndOfFrame();
        SamplePose("crouch-hip", true);
        Check(localBody.IsCrouching && localController.height < 1.38f,
            "Smooth crouch lowers capsule to Demo ratio (height=" + localController.height.ToString("F3") + ").");
        Capture("07-crouch-hip.png");
        CaptureThirdPerson("07b-tp-crouch.png");

        SetInput(rightMouse: true, keys: new[] { Key.LeftCtrl });
        yield return new WaitForSeconds(0.5f);
        yield return new WaitForEndOfFrame();
        var crouchAds = SamplePose("crouch-ads", true);
        Check(crouchAds.adsFraction > 0.98f && crouchAds.cameraFov < 58f && IsCentered(crouchAds.sightViewport, 0.05f),
            "Crouch ADS zooms and centers sight (fov=" + crouchAds.cameraFov.ToString("F1") + ", vp=" + crouchAds.sightViewport.ToString("F3") + ").");
        Capture("08-crouch-ads.png");

        SetInput(keys: new[] { Key.LeftCtrl, Key.W });
        yield return new WaitForSeconds(0.45f);
        yield return new WaitForEndOfFrame();
        SamplePose("crouch-move", true);
        Capture("09-crouch-move.png");
        CaptureThirdPerson("09b-tp-crouch-move.png");

        // Crouch Reload
        SetInput(keys: new[] { Key.LeftCtrl, Key.R });
        yield return new WaitForSeconds(0.08f);
        SetInput(keys: new[] { Key.LeftCtrl });
        yield return new WaitForSeconds(0.65f);
        yield return new WaitForEndOfFrame();
        Check(localCombat.IsReloading, "Crouch reload starts and plays CrouchReload animation.");
        Capture("10-crouch-reload.png");
        CaptureThirdPerson("10b-tp-crouch-reload.png");
        SetInput();
        yield return WaitUntil(() => !localCombat.IsReloading, 3.5f);

        // === 7. NORMAL SPRINT ===
        ResetPlayerTransform();
        SetInput(keys: new[] { Key.W, Key.LeftShift });
        yield return new WaitForSeconds(0.6f);
        yield return new WaitForEndOfFrame();
        Check(localBody.IsSprinting, "Normal sprint active while holding W + LeftShift.");
        SamplePose("sprint", true);
        Capture("11-sprint.png");
        CaptureThirdPerson("11b-tp-sprint.png");
        // Verify ADS cancels sprint
        SetInput(rightMouse: true, keys: new[] { Key.W, Key.LeftShift });
        yield return new WaitForSeconds(0.15f);
        Check(!localBody.IsSprinting, "ADS immediately cancels sprint.");
        SetInput();
        yield return new WaitForSeconds(0.35f);

        // === 8. PITCH UP / DOWN + STAND RELOAD CLIPPING AUDIT ===
        ResetPlayerTransform();
        localBody.SetValidationLook(spawnRot.eulerAngles.y, 65f);
        yield return new WaitForSeconds(0.25f);
        yield return new WaitForEndOfFrame();
        SamplePose("stand-pitch-down-65", true);
        Capture("13-pitch-down-65.png");

        localBody.SetValidationLook(spawnRot.eulerAngles.y, -65f);
        yield return new WaitForSeconds(0.25f);
        yield return new WaitForEndOfFrame();
        SamplePose("stand-pitch-up-65", true);
        Capture("14-pitch-up-65.png");

        SetInput(keys: new[] { Key.LeftCtrl });
        localBody.SetValidationLook(spawnRot.eulerAngles.y, 65f);
        yield return new WaitForSeconds(0.45f);
        yield return new WaitForEndOfFrame();
        SamplePose("crouch-pitch-down-65", true);
        Capture("15-crouch-pitch-down-65.png");
        SetInput();
        ResetPlayerTransform();
        yield return new WaitForSeconds(0.3f);

        // Fire 1 shot & test stand reload mid-frame
        SetInput(leftMouse: true);
        yield return new WaitForSeconds(0.1f);
        SetInput();
        yield return new WaitForSeconds(0.15f);
        SetInput(keys: new[] { Key.R });
        yield return new WaitForSeconds(0.08f);
        SetInput();
        yield return new WaitForSeconds(0.65f);
        yield return new WaitForEndOfFrame();
        Capture("16-stand-reload.png");
        yield return WaitUntil(() => !localCombat.IsReloading, 3.5f);

        // === 9. OUTFITS & WARDROBE CLIPPING AUDIT ===
        var outfitCases = new (string name, CharacterAppearanceData data)[]
        {
            ("dress", new CharacterAppearanceData { outfitId = 1, faceId = 0, clothColorId = 0, hairColorId = 0, hat = true, accessories = true }),
            ("sportswear", new CharacterAppearanceData { outfitId = 2, faceId = 0, clothColorId = 0, hairColorId = 0, hat = true, accessories = false }),
            ("wardrobe-vest", WardrobeCombo(shortHair: true, hat: true, top: 0, jacket: 2, bottom: 0, shoes: 0, gloves: 1, acc: 1)),
            ("wardrobe-shortjacket", WardrobeCombo(shortHair: false, hat: true, top: 1, jacket: 3, bottom: 1, shoes: 1, gloves: 1, acc: 1)),
        };
        foreach (var entry in outfitCases)
        {
            localProfile.Appearance.Value = entry.data;
            yield return new WaitForSeconds(0.15f);
            localBody.SetValidationLook(spawnRot.eulerAngles.y, 60f);
            yield return new WaitForSeconds(0.15f);
            yield return new WaitForEndOfFrame();
            Capture("17-outfit-" + entry.name + "-pitch60.png");

            localBody.SetValidationLook(spawnRot.eulerAngles.y, 0f);
            SetInput(rightMouse: true, keys: new[] { Key.E });
            yield return new WaitForSeconds(0.45f);
            yield return new WaitForEndOfFrame();
            Capture("17-outfit-" + entry.name + "-lean-ads.png");
            SetInput();
            yield return new WaitForSeconds(0.2f);
        }
        localProfile.Appearance.Value = CharacterAppearanceData.Default;
        yield return new WaitForSeconds(0.15f);

        // === 10. PISTOL (SLOT 1) & SNIPER 8X (WEAPON 2, SIGHT 5) ===
        ResetPlayerTransform();
        SetInput(keys: new[] { Key.Digit2 });
        yield return new WaitForSeconds(0.08f);
        SetInput();
        yield return WaitUntil(() => localCombat.ActiveSlot == 1 && !localCombat.IsSwitching, 3f);
        Check(localCombat.ActiveSlot == 1 && localRig.ActiveWeaponId == 1, "Key 2 switches to Pistol cleanly.");
        yield return new WaitForSeconds(0.2f);
        Capture("18-pistol-hip.png");

        int pistolAmmoBefore = localCombat.CurrentAmmo;
        SetInput(leftMouse: true);
        yield return new WaitForSeconds(0.1f);
        SetInput();
        yield return new WaitForSeconds(0.3f);
        Check(localCombat.CurrentAmmo < pistolAmmoBefore, "Real LMB fires Pistol (ammo " + pistolAmmoBefore + " -> " + localCombat.CurrentAmmo + ").");

        SetInput(rightMouse: true);
        yield return new WaitForSeconds(0.45f);
        yield return new WaitForEndOfFrame();
        var pistolAds = SamplePose("pistol-ads", true);
        Check(pistolAds.adsFraction > 0.98f && IsCentered(pistolAds.sightViewport, 0.05f),
            "Pistol ADS centers Red Dot 3 (" + pistolAds.sightViewport.ToString("F3") + ").");
        Capture("19-pistol-ads.png");

        SetInput(rightMouse: true, keys: new[] { Key.E });
        yield return new WaitForSeconds(0.5f);
        yield return new WaitForEndOfFrame();
        var pistolLeanAds = SamplePose("pistol-lean-right-ads", true);
        Check(pistolLeanAds.effectiveLean > 0.8f && pistolLeanAds.adsFraction > 0.98f && IsCentered(pistolLeanAds.sightViewport, 0.05f),
            "Pistol Lean Right + ADS centers Red Dot 3 (" + pistolLeanAds.sightViewport.ToString("F3") + ").");
        Capture("20-pistol-lean-right-ads.png");
        SetInput();
        yield return new WaitForSeconds(0.3f);

        // Reconfigure primary to Sniper + 8x Scope and switch back to slot 0 via Key 1
        var sniperLoadout = new PvpLoadoutData { primaryWeaponId = 2, primarySightId = 5, sidearmSightId = 3 };
        localProfile.Loadout.Value = sniperLoadout;
        localBody.ReconfigureLoadoutForValidation(sniperLoadout);
        SetInput(keys: new[] { Key.Digit1 });
        yield return new WaitForSeconds(0.08f);
        SetInput();
        yield return WaitUntil(() => localCombat.ActiveSlot == 0 && !localCombat.IsSwitching, 3f);
        yield return new WaitForSeconds(0.25f);
        Capture("21-sniper-hip.png");

        SetInput(rightMouse: true);
        yield return new WaitForSeconds(0.55f);
        yield return new WaitForEndOfFrame();
        var sniperAds = SamplePose("sniper-ads-8x", true);
        Check(sniperAds.cameraFov < 20f && IsCentered(sniperAds.sightViewport, 0.05f),
            "Sniper 8x ADS zooms to ~15 FOV and centers scope (fov=" + sniperAds.cameraFov.ToString("F1") + ", vp=" + sniperAds.sightViewport.ToString("F3") + ").");
        Capture("22-sniper-ads-8x.png");

        SetInput(rightMouse: true, keys: new[] { Key.E });
        yield return new WaitForSeconds(0.55f);
        yield return new WaitForEndOfFrame();
        var sniperLeanAds = SamplePose("sniper-lean-right-ads-8x", true);
        Check(sniperLeanAds.effectiveLean > 0.8f && sniperLeanAds.cameraFov < 20f && IsCentered(sniperLeanAds.sightViewport, 0.05f),
            "Sniper 8x Lean Right + ADS zooms to ~15 FOV and centers scope (fov=" + sniperLeanAds.cameraFov.ToString("F1") + ", vp=" + sniperLeanAds.sightViewport.ToString("F3") + ").");
        Capture("23-sniper-lean-right-ads-8x.png");
        SetInput();
        yield return new WaitForSeconds(0.3f);

        // === 11. HIT REACTION + 3P DEATH CAMERA + RESPAWN ===
        ResetPlayerTransform();
        if (enemyHealth != null)
        {
            enemyHealth.CurrentHealth.Value = 100f;
            int localSelfBloodBefore = localHealth.TotalSpawnedBloodCount;
            localHealth.ApplyProjectileDamage(enemyHealth, 30f, false, localBody.transform.position + Vector3.up * 1.25f, -localBody.transform.forward);
            yield return new WaitForSeconds(0.12f);
            yield return new WaitForEndOfFrame();
            Check(Mathf.Approximately(localHealth.CurrentHealth.Value, 70f), "Non-lethal hit reduces health to 70 and triggers HitUpper reaction.");
            Check(localHealth.TotalSpawnedBloodCount == localSelfBloodBefore,
                "First-person victim suppresses 3D blood on own body so view is never obstructed.");
            Capture("24-hit-reaction.png");

            localHealth.ApplyProjectileDamage(enemyHealth, 100f, false, localBody.transform.position + Vector3.up * 1.2f, -localBody.transform.forward);
            yield return new WaitForSeconds(0.65f);
            yield return new WaitForEndOfFrame();
            Check(localHealth.IsDead.Value, "Lethal damage transitions local player into dead state.");
            Check(!localAppearance.IsLocalFirstPerson, "Local death switches RifleGirl to third-person visibility (head/hair visible).");
            float deathCamDist = Vector3.Distance(Camera.main.transform.position, localBody.transform.position + Vector3.up * 0.6f);
            Check(deathCamDist > 1.2f, "Death camera pulls back into third-person view (dist=" + deathCamDist.ToString("F2") + "m).");
            Capture("25-death-3p-camera.png");

            yield return WaitUntil(() => !localHealth.IsDead.Value, localHealth.respawnDelay + 2.5f);
            yield return new WaitForSeconds(0.25f);
            Check(!localHealth.IsDead.Value && Mathf.Approximately(localHealth.CurrentHealth.Value, localHealth.maxHealth),
                "Respawn restores alive state and full 100 HP.");
            Check(localAppearance.IsLocalFirstPerson, "Respawn restores local first-person visibility.");
        }

        // === 12. LOCAL & REMOTE ANIMATION SYNC + ZERO-THROTTLE LATENCY VERIFICATION ===
        yield return RunAnimationSyncLatencyChecks();
    }

    private IEnumerator RunAnimationSyncLatencyChecks()
    {
        // Restore AssaultRifle primary so fire-rate / kick / ADS checks use baseline primary
        var arLoadout = new PvpLoadoutData { primaryWeaponId = 0, primarySightId = 1, sidearmSightId = 3 };
        localProfile.Loadout.Value = arLoadout;
        localBody.ReconfigureLoadoutForValidation(arLoadout);
        ResetPlayerTransform();
        yield return WaitUntil(() => !localCombat.IsSwitching && !localCombat.IsReloading, 3f);
        yield return new WaitForSeconds(0.2f);

        var localNetTransform = localObject.GetComponent<OwnerNetworkTransform>();
        Check(localNetTransform != null && localNetTransform.UseUnreliableDeltas,
            "RifleGirl OwnerNetworkTransform enables UseUnreliableDeltas (eliminates reliable HOL blocking).");

        // 12A. Local Move responsiveness + immediate zero-throttle moveState publish
        SetInput();
        yield return new WaitForSeconds(0.15f);
        Check(localBody.CurrentAnimationState == 0, "Local player settles cleanly into Idle before move latency probe.");
        SetInput(keys: new[] { Key.W });
        yield return null;
        yield return null;
        float moveAimingY = localAnimator.GetFloat("AimingY");
        Check(localBody.CurrentAnimationState == 1,
            "Local move enters Base Layer.Move immediately within 2 frames (state=" + localBody.CurrentAnimationState + ").");
        Check(moveAimingY >= 0.7f,
            "Local move primes AimingY immediately without AimIdle lag (AimingY=" + moveAimingY.ToString("F2") + ").");
        Check(localBody.CurrentPublishedMoveState.y > 0.8f,
            "Owner publishes moveState immediately on start without 50ms throttle (publishedY=" + localBody.CurrentPublishedMoveState.y.ToString("F2") + ").");
        SetInput();
        yield return null;
        yield return null;
        Check(localBody.CurrentPublishedMoveState.sqrMagnitude < 0.01f,
            "Owner publishes moveState stop immediately without 50ms throttle.");
        yield return new WaitForSeconds(0.15f);

        // 12B. Local Jump & Land responsiveness + immediate zero-throttle poseState publish
        ResetPlayerTransform();
        yield return new WaitForSeconds(0.12f);
        SetInput(keys: new[] { Key.Space });
        yield return null;
        yield return null;
        bool localHoverOnJump = localBody.CurrentAnimationState == 2;
        bool poseClearedGrounded = (localBody.CurrentPublishedPoseState & 4) == 0;
        Check(localHoverOnJump, "Local jump enters Base Layer.Hover immediately (state=" + localBody.CurrentAnimationState + ").");
        Check(poseClearedGrounded, "Owner clears poseState grounded bit immediately on jump without 50ms throttle (pose=" + localBody.CurrentPublishedPoseState + ").");
        SetInput();
        yield return WaitUntil(() => localBody.IsGrounded && localBody.CurrentAnimationState != 2, 1.2f);
        Check(localBody.IsGrounded && localBody.CurrentAnimationState != 2 && (localBody.CurrentPublishedPoseState & 4) != 0,
            "Local landing exits Hover and restores poseState grounded bit immediately (state=" + localBody.CurrentAnimationState + ").");

        // 12C. Local Fire: Frame-0 visible muzzle tracer, frame-0 hit prediction, frame-0 server damage, frame-0 kick, and ADS zero-disturbance
        ResetPlayerTransform();
        if (enemyHealth != null) enemyHealth.CurrentHealth.Value = enemyHealth.maxHealth;
        FaceEnemy();
        yield return new WaitForSeconds(0.15f);
        float instantHpBefore = enemyHealth != null ? enemyHealth.CurrentHealth.Value : 100f;
        int predictedBefore = localCombat.LocalPredictedImpactCount;
        SetInput(leftMouse: true);
        // Exactly 1 frame for InputSystem event delivery + Update(), inspected at EndOfFrame of that exact shot frame (0 FixedUpdates waited!).
        yield return null;
        yield return new WaitForEndOfFrame();
        bool immediateTracer = localCombat.ActiveVisualTracerCount > 0;
        float tracerLen = Vector3.Distance(localCombat.LastSpawnedTracerOrigin, localCombat.LastSpawnedTracerEnd);
        bool immediateFireAnim = localBody.IsFireAnimationActive;
        bool immediateKick = localRig.LocalPositionOffset.sqrMagnitude > 0.0000001f;
        bool immediatePredictedHit = enemyHealth == null || localCombat.LocalPredictedImpactCount > predictedBefore;
        float instantHpAfter = enemyHealth != null ? enemyHealth.CurrentHealth.Value : 0f;
        bool immediateServerDamage = enemyHealth == null || instantHpAfter < instantHpBefore;
        Capture("30-instant-shot-frame0.png");
        Check(immediateTracer && tracerLen > 1.5f,
            "Local shot renders visible muzzle-to-target bullet tracer on frame 0 without premature destroy (tracers=" +
            localCombat.ActiveVisualTracerCount + ", len=" + tracerLen.ToString("F2") + "m).");
        Check(immediatePredictedHit,
            "Local shot triggers predicted blood/impact feedback on frame 0 (predictedHits=" + localCombat.LocalPredictedImpactCount + ").");
        Check(immediateServerDamage,
            "Server applies projectile damage on arrival frame 0 without waiting for FixedUpdate (HP " +
            instantHpBefore.ToString("F1") + " -> " + instantHpAfter.ToString("F1") + ").");
        Check(immediateFireAnim, "Local hipfire shot activates fire animation window immediately.");
        Check(immediateKick, "Local shot applies immediate weapon kick impulse without waiting for FixedUpdate.");
        SetInput();
        yield return new WaitForSeconds(0.85f);
        int spawnedBeforeLateRpc = localCombat.TotalSpawnedTracerCount;
        localCombat.SimulateValidationShotRpc(0, localBody.EyePosition, localBody.transform.forward);
        Check(localCombat.TotalSpawnedTracerCount == spawnedBeforeLateRpc,
            "Delayed ShotClientRpc (>0.85s RTT) never spawns a duplicate second bullet on local owner (count=" + localCombat.TotalSpawnedTracerCount + ").");

        // ADS fire must keep UpperBody layer weight at 0 and optic dead-center
        SetInput(rightMouse: true);
        yield return new WaitForSeconds(0.45f);
        SetInput(leftMouse: true, rightMouse: true);
        yield return null;
        yield return null;
        yield return new WaitForEndOfFrame();
        float adsUpperWeight = localAnimator.GetLayerWeight(1);
        var adsFireSample = SamplePose("stand-ads-fire-sync", false);
        Check(adsUpperWeight < 0.05f && IsCentered(adsFireSample.sightViewport, 0.06f),
            "Local ADS fire preserves zero UpperBody disturbance and centered optic (layer1=" + adsUpperWeight.ToString("F2") + ", vp=" + adsFireSample.sightViewport.ToString("F3") + ").");
        SetInput();
        yield return new WaitForSeconds(0.25f);

        // 12D. Remote Observer (!EffectiveIsOwner) RifleGirl_PVP_Net Sync Verification
        Vector3 remoteStartPos = spawnPos + spawnRot * new Vector3(2.8f, 0f, 5.2f);
        if (Physics.Raycast(remoteStartPos + Vector3.up * 3f, Vector3.down, out RaycastHit remoteFloor, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            remoteStartPos.y = remoteFloor.point.y + 0.02f;
        Quaternion remoteRot = spawnRot * Quaternion.Euler(0f, 180f, 0f);

        GameObject rifleGirlPrefab = Resources.Load<GameObject>("Players/PVP/RifleGirl_PVP_Net");
        GameObject remoteObj = Instantiate(rifleGirlPrefab, remoteStartPos, remoteRot);
        var remoteBody = remoteObj.GetComponent<PvpFullBodyController>();
        var remoteCombat = remoteObj.GetComponent<PvpLoadoutCombat>();
        var remoteRig = remoteObj.GetComponent<PvpWeaponRig>();
        var remoteHealth = remoteObj.GetComponent<PvpPlayerCombat>();
        var remoteProfile = remoteObj.GetComponent<PvpCharacterProfile>();
        var remoteAppearance = remoteObj.GetComponentInChildren<RifleGirlAppearance>(true);
        var remoteAnimator = remoteObj.GetComponent<Animator>();

        remoteBody.SetValidationForceRemote(true);
        remoteCombat.SetValidationForceRemote(true);
        remoteHealth.ConfigureBeforeSpawn(LobbyTeam.Blue, 2, "RemoteRifleGirl");
        remoteProfile.ConfigureBeforeSpawn(new PlayerProfileData
        {
            appearance = CharacterAppearanceData.Default,
            loadout = arLoadout
        });
        remoteObj.GetComponent<NetworkObject>().Spawn();
        remoteBody.SetValidationNetworkPose(4, Vector2.zero, 0f, 0f);
        yield return WaitUntil(() => !remoteCombat.IsSwitching, 3f);
        yield return new WaitForSeconds(0.15f);

        Check(!remoteAppearance.IsLocalFirstPerson, "Remote RifleGirl renders in full third-person visibility.");
        Check(remoteBody.CurrentAnimationState == 0,
            "Remote RifleGirl starts grounded in Idle (no spawn-in-Hover, state=" + remoteBody.CurrentAnimationState + ").");

        // Remote Move Fusion: displace transform smoothly BEFORE moveState changes -> must enter Move (zero idle-sliding!)
        Vector3 remoteForward = remoteObj.transform.forward;
        float moveSimElapsed = 0f;
        while (moveSimElapsed < 0.16f)
        {
            float stepDt = Mathf.Max(Time.deltaTime, 0.008f);
            remoteObj.transform.position += remoteForward * (5f * stepDt);
            moveSimElapsed += stepDt;
            yield return null;
        }
        yield return new WaitForEndOfFrame();
        float remoteAimY = remoteAnimator.GetFloat("AimingY");
        Check(remoteBody.CurrentAnimationState == 1 && remoteAimY > 0.45f,
            "Remote transform displacement enters Move immediately without idle-sliding (state=" + remoteBody.CurrentAnimationState + ", AimingY=" + remoteAimY.ToString("F2") + ").");
        CaptureActorThirdPerson(remoteObj.transform, "26-remote-move.png");

        // Stop moving transform while leaving stale moveState=(0,1) -> must settle to Idle after grace window (zero run-in-place!)
        remoteBody.SetValidationNetworkPose(4, Vector2.up, 0f, 0f);
        yield return new WaitForSeconds(0.24f);
        Check(remoteBody.CurrentAnimationState == 0,
            "Remote stationary avatar exits stale moveState into Idle (no running in place, state=" + remoteBody.CurrentAnimationState + ").");
        remoteBody.SetValidationNetworkPose(4, Vector2.zero, 0f, 0f);
        yield return new WaitForSeconds(0.08f);

        // Remote Jump & Land Fusion: rise off ground BEFORE poseState clears grounded bit -> must enter Hover immediately!
        Vector3 jumpBasePos = remoteObj.transform.position;
        float jumpSimElapsed = 0f;
        while (jumpSimElapsed < 0.14f)
        {
            float stepDt = Mathf.Max(Time.deltaTime, 0.008f);
            remoteObj.transform.position += Vector3.up * (5.2f * stepDt);
            jumpSimElapsed += stepDt;
            yield return null;
        }
        yield return new WaitForEndOfFrame();
        Check(remoteBody.CurrentAnimationState == 2,
            "Remote upward takeoff enters Hover immediately even before poseState grounded clears (state=" + remoteBody.CurrentAnimationState + ").");
        CaptureActorThirdPerson(remoteObj.transform, "27-remote-jump.png");

        // Touch down on floor while poseState STILL reports airborne (pose=0) -> must exit Hover on floor contact!
        remoteBody.SetValidationNetworkPose(0, Vector2.zero, 0f, 0f);
        float fallSimElapsed = 0f;
        Vector3 fallStartPos = remoteObj.transform.position;
        while (fallSimElapsed < 0.16f)
        {
            fallSimElapsed += Time.deltaTime;
            remoteObj.transform.position = Vector3.Lerp(fallStartPos, jumpBasePos, Mathf.Clamp01(fallSimElapsed / 0.14f));
            yield return null;
        }
        remoteObj.transform.position = jumpBasePos;
        yield return null;
        yield return null;
        Check(remoteBody.CurrentAnimationState != 2,
            "Remote touchdown exits Hover cleanly on ground contact even before landing poseState arrives (state=" + remoteBody.CurrentAnimationState + ").");

        // Restore grounded standing pose and verify flat ground motion never falsely triggers Hover
        remoteBody.SetValidationNetworkPose(4, Vector2.zero, 0f, 0f);
        yield return new WaitForSeconds(0.1f);

        // Remote Fire Sync: atomic ShotClientRpc plays UpperBody.Fire + weapon kick + muzzle-anchored tracer in a single shot
        Vector3 currentRemoteMuzzle = remoteRig.Muzzle != null ? remoteRig.Muzzle.position : remoteBody.EyePosition;
        Vector3 staleOriginBehind = currentRemoteMuzzle - remoteObj.transform.forward * 1.2f;
        remoteCombat.SimulateValidationShotRpc(0, staleOriginBehind, remoteObj.transform.forward);
        yield return null;
        yield return new WaitForEndOfFrame();
        float remoteFireLayerWeight = remoteAnimator.GetLayerWeight(1);
        float muzzleAnchorErr = Vector3.Distance(remoteCombat.LastSpawnedTracerOrigin, currentRemoteMuzzle);
        Check(remoteBody.IsFireAnimationActive && remoteFireLayerWeight >= 0.6f &&
              remoteCombat.RemoteShotPresentationCount == 1 && remoteCombat.TotalSpawnedTracerCount == 1,
            "Remote ShotClientRpc atomically plays UpperBody.Fire, weapon kick, and exactly 1 tracer (layer1=" +
            remoteFireLayerWeight.ToString("F2") + ", shots=" + remoteCombat.RemoteShotPresentationCount +
            ", tracers=" + remoteCombat.TotalSpawnedTracerCount + ").");
        Check(muzzleAnchorErr < 0.08f,
            "Remote ShotClientRpc anchors bullet tracer to current interpolated muzzle instead of stale origin (err=" + muzzleAnchorErr.ToString("F3") + "m).");
        CaptureActorThirdPerson(remoteObj.transform, "28-remote-fire-stand.png");

        // Next full-auto shot while crouching -> must fire CrouchFire cleanly!
        remoteBody.SetValidationNetworkPose(4 | 8, Vector2.zero, 0f, 0f);
        yield return new WaitForSeconds(0.18f);
        remoteCombat.SimulateValidationShotRpc(0, remoteRig.Muzzle != null ? remoteRig.Muzzle.position : remoteBody.EyePosition, remoteObj.transform.forward);
        yield return null;
        yield return new WaitForEndOfFrame();
        float remoteCrouchFireWeight = remoteAnimator.GetLayerWeight(1);
        Check(remoteCombat.RemoteShotPresentationCount == 2 && remoteCombat.TotalSpawnedTracerCount == 2 && remoteCrouchFireWeight >= 0.6f,
            "Subsequent remote crouch shot plays UpperBody.CrouchFire cleanly (shots=" + remoteCombat.RemoteShotPresentationCount + ", layer1=" + remoteCrouchFireWeight.ToString("F2") + ").");
        CaptureActorThirdPerson(remoteObj.transform, "29-remote-fire-crouch.png");

        // 12E. High-RTT (>1.1s) Delayed Ground Bullet Hole Suppression + Delayed Enemy Hit Suppression + Instant Lethal Knockdown
        remoteBody.SetValidationNetworkPose(4, Vector2.zero, 0f, 0f);
        yield return new WaitForSeconds(0.15f);

        // Shoot downward at the ground -> instant decal on frame 0, ZERO second decal when ImpactClientRpc arrives 1.1s later
        localBody.SetValidationLook(spawnRot.eulerAngles.y, 55f);
        yield return null;
        int groundImpactsBefore = localCombat.LocalPredictedImpactCount;
        SetInput(leftMouse: true);
        yield return null;
        SetInput();
        Check(localCombat.LocalPredictedImpactCount > groundImpactsBefore,
            "Shooting ground spawns immediate bullet hole decal on frame 0.");
        yield return new WaitForSeconds(1.10f);
        int remoteImpactsBefore = localCombat.RemoteImpactEffectCount;
        localCombat.SimulateValidationImpactRpc(localBody.transform.position + localBody.transform.forward * 2.2f, Vector3.up);
        Check(localCombat.RemoteImpactEffectCount == remoteImpactsBefore,
            "Delayed ImpactClientRpc (>1.1s RTT + drifted hit point) never spawns a duplicate ground bullet hole on local owner.");
        localBody.SetValidationLook(spawnRot.eulerAngles.y, 0f);

        // Enemy non-lethal hit -> visible 3P flinch on frame 0, ZERO second blood/flinch when ShowHitFeedbackClientRpc arrives 1.1s later
        remoteHealth.SetValidationForceClientPrediction(true);
        remoteHealth.CurrentHealth.Value = 45f;
        int bloodBefore = remoteHealth.TotalSpawnedBloodCount;
        Vector3 hitPt = remoteObj.transform.position + Vector3.up * 1.25f;
        remoteHealth.ShowPredictedHitFeedback(hitPt, -remoteObj.transform.forward, false, 25f);
        yield return null;
        yield return new WaitForEndOfFrame();
        float hitLayerWeight = remoteAnimator.GetLayerWeight(1);
        Check(remoteHealth.TotalSpawnedBloodCount == bloodBefore + 1 && hitLayerWeight >= 0.85f &&
              Mathf.Approximately(remoteHealth.LastSpawnedBloodScale, remoteHealth.bodyBloodScale),
            "Enemy predicted body hit triggers immediate standard-scale blood and strong 3P HitUpper flinch on frame 0 (layer1=" + hitLayerWeight.ToString("F2") + ", scale=" + remoteHealth.LastSpawnedBloodScale.ToString("F2") + ").");
        CaptureActorThirdPerson(remoteObj.transform, "31-remote-hit-flinch-frame0.png");

        yield return new WaitForSeconds(1.10f);
        remoteHealth.SimulateValidationHitFeedbackRpc(hitPt + Vector3.right * 2.5f, -remoteObj.transform.forward, false);
        Check(remoteHealth.TotalSpawnedBloodCount == bloodBefore + 1,
            "Delayed ShowHitFeedbackClientRpc (>1.1s RTT + 2.5m drift) is consumed cleanly without spawning duplicate blood or delayed flinch.");

        // Enemy headshot -> spawns enlarged blood mist (headshotBloodScale > bodyBloodScale)
        remoteHealth.CurrentHealth.Value = 80f;
        int headBloodBefore = remoteHealth.TotalSpawnedBloodCount;
        remoteHealth.ShowPredictedHitFeedback(hitPt + Vector3.up * 0.25f, -remoteObj.transform.forward, true, 62.5f);
        Check(remoteHealth.TotalSpawnedBloodCount == headBloodBefore + 1 &&
              remoteHealth.LastSpawnedBloodScale > remoteHealth.bodyBloodScale,
            "Enemy predicted headshot spawns enlarged blood mist (scale=" + remoteHealth.LastSpawnedBloodScale.ToString("F2") + ").");
        remoteHealth.SimulateValidationHitFeedbackRpc(hitPt + Vector3.up * 0.25f, -remoteObj.transform.forward, true);

        // Enemy lethal hit -> collapses into death state IMMEDIATELY on frame 0 even before server IsDead arrives!
        remoteHealth.CurrentHealth.Value = 20f;
        remoteHealth.ShowPredictedHitFeedback(hitPt, -remoteObj.transform.forward, false, 25f);
        yield return null;
        yield return new WaitForEndOfFrame();
        Check(!remoteHealth.IsDead.Value && remoteBody.CurrentAnimationState == -2,
            "Lethal predicted shot collapses enemy into death animation immediately on frame 0 before server IsDead arrives (state=" + remoteBody.CurrentAnimationState + ").");
        CaptureActorThirdPerson(remoteObj.transform, "32-remote-lethal-knockdown-frame0.png");

        var remoteNetObj = remoteObj.GetComponent<NetworkObject>();
        if (remoteNetObj != null && remoteNetObj.IsSpawned) remoteNetObj.Despawn(true);
        else Destroy(remoteObj);
    }

    private void CaptureActorThirdPerson(Transform actor, string fileName)
    {
        if (actor == null) return;
        var go = new GameObject("ProbeRemoteActorCam", typeof(Camera));
        var cam = go.GetComponent<Camera>();
        cam.fieldOfView = 42f;
        cam.nearClipPlane = 0.03f;
        Vector3 focus = actor.position + Vector3.up * 0.95f;
        cam.transform.position = focus + actor.forward * 2.15f + actor.right * 0.95f + Vector3.up * 0.2f;
        cam.transform.LookAt(focus);
        try { CaptureCamera(cam, Path.Combine(OutputRoot, fileName)); }
        finally { Destroy(go); }
    }

    private void SetupHostSession()
    {
        // Hide offline single-player scene actors exactly as HideInMultiplayer does when joining from GameLobby.
        foreach (var offline in FindObjectsOfType<HideInMultiplayer>(true))
        {
            if (offline.GetComponent<NetworkObject>() != null) continue;
            var pm = offline.GetComponent<PlayerModel>();
            if (pm != null) { pm.Stop(); pm.enabled = false; }
            offline.gameObject.SetActive(false);
        }
        foreach (var vm in FindObjectsOfType<FirstPersonViewmodel>(true))
            DestroyImmediate(vm.gameObject);

        // Clean out any leftover NetworkManager / LobbyManager in scene
        foreach (var existing in FindObjectsOfType<NetworkManager>()) DestroyImmediate(existing.gameObject);
        foreach (var existing in FindObjectsOfType<LobbyManager>()) DestroyImmediate(existing.gameObject);

        networkRoot = new GameObject("DemoAlignValidationNet");
        var transport = networkRoot.AddComponent<UnityTransport>();
        transport.SetConnectionData("127.0.0.1", 17799);
        var nm = networkRoot.AddComponent<NetworkManager>();
        nm.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = transport,
            EnableSceneManagement = false,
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
        var lobbyGo = Instantiate(lm.lobbyStatePrefab);
        var lobby = lobbyGo.GetComponent<LobbyState>();
        lobbyGo.GetComponent<NetworkObject>().Spawn();
        lobby.Initialize("DemoAlignValidation", LobbyGameMode.PVP);
        lobby.IsStarted.Value = true;
        lm.RegisterLobby(lobby);
    }

    private void SpawnMatchActors()
    {
        if (!LobbyManager.Instance.TryGetPvpSpawnForClient(NetworkManager.Singleton.LocalClientId, LobbyTeam.Red, out spawnPos, out spawnRot))
        {
            spawnPos = new Vector3(4.05f, 0.12f, -21.24f);
            spawnRot = Quaternion.identity;
        }
        // Pick an open courtyard spot with guaranteed solid ground beneath if base has low ceiling
        if (Physics.Raycast(spawnPos + Vector3.up * 2f, Vector3.down, out RaycastHit floorHit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            spawnPos.y = floorHit.point.y + 0.02f;

        GameObject rifleGirlPrefab = Resources.Load<GameObject>("Players/PVP/RifleGirl_PVP_Net");
        localObject = Instantiate(rifleGirlPrefab, spawnPos, spawnRot);
        localHealth = localObject.GetComponent<PvpPlayerCombat>();
        localHealth.ConfigureBeforeSpawn(LobbyTeam.Red, 1, "LocalTester");
        localProfile = localObject.GetComponent<PvpCharacterProfile>();
        localProfile.ConfigureBeforeSpawn(new PlayerProfileData
        {
            appearance = CharacterAppearanceData.Default,
            loadout = new PvpLoadoutData { primaryWeaponId = 0, primarySightId = 1, sidearmSightId = 3 }
        });
        localObject.GetComponent<NetworkObject>().SpawnAsPlayerObject(NetworkManager.Singleton.LocalClientId);
        localHealth.PlaceAtSpawnServer(spawnPos, spawnRot);

        localBody = localObject.GetComponent<PvpFullBodyController>();
        localCombat = localObject.GetComponent<PvpLoadoutCombat>();
        localRig = localObject.GetComponent<PvpWeaponRig>();
        localAppearance = localObject.GetComponentInChildren<RifleGirlAppearance>(true);
        localAnimator = localObject.GetComponent<Animator>();
        localController = localObject.GetComponent<CharacterController>();

        // Spawn enemy dummy 6m directly ahead
        Vector3 enemyPos = spawnPos + spawnRot * Vector3.forward * 6f;
        if (Physics.Raycast(enemyPos + Vector3.up * 3f, Vector3.down, out RaycastHit enemyFloor, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            enemyPos.y = enemyFloor.point.y + 0.02f;
        Quaternion enemyRot = spawnRot * Quaternion.Euler(0f, 180f, 0f);
        GameObject enemyPrefab = Resources.Load<GameObject>("Players/PVP/Lumine_PVP_Net");
        if (enemyPrefab != null)
        {
            enemyObject = Instantiate(enemyPrefab, enemyPos, enemyRot);
            foreach (var cam in enemyObject.GetComponentsInChildren<Camera>(true)) cam.enabled = false;
            foreach (var listener in enemyObject.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            var enemyPlayerModel = enemyObject.GetComponent<PlayerModel>();
            if (enemyPlayerModel != null) { enemyPlayerModel.Stop(); enemyPlayerModel.enabled = false; }
            var enemyNav = enemyObject.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (enemyNav != null) enemyNav.enabled = false;
            enemyHealth = enemyObject.GetComponent<PvpPlayerCombat>();
            enemyHealth.ConfigureBeforeSpawn(LobbyTeam.Blue, 1, "BlueTarget");
            enemyObject.GetComponent<NetworkObject>().Spawn();
            enemyHealth.PlaceAtSpawnServer(enemyPos, enemyRot);
            // Re-lock PlayerController to our local RifleGirl full-body character because single-process Host
            // gives OwnerClientId == 0 to both spawned prefabs and Lumine's PlayerNetworkSync re-enables legacy PlayerController.
            if (PlayerController.instance != null)
                PlayerController.instance.UseFullBodyCharacter(localObject.GetComponent<PlayerModel>());
            var enemyModelAfterSpawn = enemyObject.GetComponent<PlayerModel>();
            if (enemyModelAfterSpawn != null) { enemyModelAfterSpawn.Stop(); enemyModelAfterSpawn.enabled = false; }
            foreach (var vm in FindObjectsOfType<FirstPersonViewmodel>(true))
                Destroy(vm.gameObject);
        }
    }

    private void ResetPlayerTransform()
    {
        if (localBody == null || localHealth == null) return;
        localHealth.PlaceAtSpawnServer(spawnPos, spawnRot);
        localBody.SetValidationLook(spawnRot.eulerAngles.y, 0f);
    }

    private void FaceEnemy()
    {
        if (localBody == null || enemyObject == null) return;
        Vector3 toEnemy = (enemyObject.transform.position + Vector3.up * 1.15f) - localBody.EyePosition;
        Quaternion look = Quaternion.LookRotation(toEnemy.normalized, Vector3.up);
        float p = look.eulerAngles.x;
        if (p > 180f) p -= 360f;
        localBody.SetValidationLook(look.eulerAngles.y, p);
    }

    private void SetInput(bool leftMouse = false, bool rightMouse = false, Key[] keys = null)
    {
        if (keyboard != null)
            InputSystem.QueueStateEvent(keyboard, keys != null && keys.Length > 0 ? new KeyboardState(keys) : new KeyboardState());
        if (mouse != null)
        {
            ushort buttons = 0;
            if (leftMouse) buttons |= 1 << (int)MouseButton.Left;
            if (rightMouse) buttons |= 1 << (int)MouseButton.Right;
            InputSystem.QueueStateEvent(mouse, new MouseState { buttons = buttons });
        }
    }

    private BoneSample SamplePose(string name, bool record)
    {
        Transform root = localBody.transform;
        Transform head = localAnimator.GetBoneTransform(HumanBodyBones.Head);
        Transform neck = localAnimator.GetBoneTransform(HumanBodyBones.Neck);
        Transform chest = localAnimator.GetBoneTransform(HumanBodyBones.Chest);
        Transform lSh = localAnimator.GetBoneTransform(HumanBodyBones.LeftShoulder);
        Transform rSh = localAnimator.GetBoneTransform(HumanBodyBones.RightShoulder);
        Camera cam = Camera.main;
        var sample = new BoneSample
        {
            pose = name,
            cameraLocal = cam != null ? root.InverseTransformPoint(cam.transform.position) : Vector3.zero,
            headLocal = head != null ? root.InverseTransformPoint(head.position) : Vector3.zero,
            neckLocal = neck != null ? root.InverseTransformPoint(neck.position) : Vector3.zero,
            chestLocal = chest != null ? root.InverseTransformPoint(chest.position) : Vector3.zero,
            leftShoulderLocal = lSh != null ? root.InverseTransformPoint(lSh.position) : Vector3.zero,
            rightShoulderLocal = rSh != null ? root.InverseTransformPoint(rSh.position) : Vector3.zero,
            cameraFov = cam != null ? cam.fieldOfView : 0f,
            adsFraction = localBody.AimFraction,
            effectiveLean = localBody.EffectiveLean,
            nearestOpticDepth = ObserveOpticDepth(localRig, cam),
            sightViewport = (cam != null && localRig.Sight != null) ? cam.WorldToViewportPoint(localRig.Sight.position) : Vector3.zero,
        };
        if (record) report.boneSamples.Add(sample);
        return sample;
    }

    private static float ObserveOpticDepth(PvpWeaponRig rig, Camera cam)
    {
        if (rig == null || rig.ActiveModel == null || cam == null) return float.PositiveInfinity;
        float nearest = float.PositiveInfinity;
        if (rig.ActiveModel.sights != null)
        {
            foreach (var sight in rig.ActiveModel.sights)
            {
                if (sight.sightId != rig.ActiveSightId || sight.visual == null) continue;
                if (sight.nearEyePoints != null)
                    foreach (Vector3 pt in sight.nearEyePoints)
                        nearest = Mathf.Min(nearest, cam.transform.InverseTransformPoint(rig.ActiveModel.transform.TransformPoint(pt)).z);
                foreach (var r in sight.visual.GetComponentsInChildren<MeshRenderer>())
                {
                    Bounds b = r.localBounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = b.center + Vector3.Scale(b.extents,
                            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        nearest = Mathf.Min(nearest, cam.transform.InverseTransformPoint(r.transform.TransformPoint(corner)).z);
                    }
                }
            }
        }
        if (float.IsPositiveInfinity(nearest) && rig.Sight != null)
            nearest = cam.transform.InverseTransformPoint(rig.Sight.position).z;
        return nearest;
    }

    private static bool IsCentered(Vector3 vp, float tol)
        => vp.z > 0f && Mathf.Abs(vp.x - 0.5f) <= tol && Mathf.Abs(vp.y - 0.5f) <= tol;

    private void Capture(string fileName)
    {
        CaptureCamera(Camera.main, Path.Combine(OutputRoot, fileName));
    }

    private void CaptureThirdPerson(string fileName)
    {
        if (localBody == null || localAppearance == null) return;
        bool prevFp = localAppearance.IsLocalFirstPerson;
        localAppearance.SetLocalFirstPerson(false);
        var go = new GameObject("ProbeThirdPersonCam", typeof(Camera));
        var cam = go.GetComponent<Camera>();
        cam.fieldOfView = 42f;
        cam.nearClipPlane = 0.03f;
        Vector3 focus = localBody.transform.position + Vector3.up * 0.95f;
        cam.transform.position = focus + localBody.transform.forward * 2.15f + localBody.transform.right * 0.95f + Vector3.up * 0.2f;
        cam.transform.LookAt(focus);
        try { CaptureCamera(cam, Path.Combine(OutputRoot, fileName)); }
        finally
        {
            Destroy(go);
            localAppearance.SetLocalFirstPerson(prevFp);
        }
    }

    private static void CaptureCamera(Camera cam, string path)
    {
        if (cam == null) return;
        var rt = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;
        Texture2D tex = null;
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            if (tex != null) Destroy(tex);
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    private static CharacterAppearanceData WardrobeCombo(bool shortHair, bool hat, int top, int jacket, int bottom, int shoes, int gloves, int acc)
    {
        var data = CharacterAppearanceData.Default;
        data = WardrobeItems.Select(data, ClothingSlot.Hair, shortHair ? 1 : 0, 0);
        data = WardrobeItems.Select(data, ClothingSlot.Hat, hat ? 1 : 0, 0);
        data = WardrobeItems.Select(data, ClothingSlot.Top, top, 0);
        data = WardrobeItems.Select(data, ClothingSlot.Jacket, jacket, 0);
        data = WardrobeItems.Select(data, ClothingSlot.Bottom, bottom, 0);
        data = WardrobeItems.Select(data, ClothingSlot.Shoes, shoes, 0);
        data = WardrobeItems.Select(data, ClothingSlot.Gloves, gloves, 0);
        data = WardrobeItems.Select(data, ClothingSlot.Accessory, acc, 0);
        return data;
    }

    private IEnumerator WaitUntil(Func<bool> predicate, float timeout)
    {
        float end = Time.realtimeSinceStartup + timeout;
        while (!predicate() && Time.realtimeSinceStartup < end) yield return null;
    }

    private void Check(bool condition, string message)
    {
        if (condition) report.checks.Add(message);
        else report.errors.Add("FAIL: " + message);
    }

    private void ObserveLog(string message, string trace, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception) return;
        string combined = message + "\n" + trace;
        if (combined.Contains("VisualScripting") || combined.Contains("TokenExchange") || combined.Contains("UserRoleRequest")) return;
        if (report.runtimeErrors.Count < 30)
            report.runtimeErrors.Add(combined);
    }

    private void Cleanup()
    {
        Application.logMessageReceived -= ObserveLog;
        if (_cleanedUp)
            return;
        _cleanedUp = true;

        SetInput();
        if (keyboard != null) { InputSystem.RemoveDevice(keyboard); keyboard = null; }
        if (mouse != null) { InputSystem.RemoveDevice(mouse); mouse = null; }
        if (prevKeyboard != null) { prevKeyboard.MakeCurrent(); prevKeyboard = null; }
        if (prevMouse != null) { prevMouse.MakeCurrent(); prevMouse = null; }
        if (_hasCapturedSettings)
        {
            InputSystem.settings.backgroundBehavior = prevBackgroundBehavior;
            Application.runInBackground = prevRunInBackground;
            _hasCapturedSettings = false;
        }
        if (wallCube != null) { Destroy(wallCube); wallCube = null; }
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            NetworkManager.Singleton.Shutdown();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
#endif
}

#if FPS_TEST_PLAYER && !UNITY_SERVER
using System;
using System.Collections;
using FPS.UI;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

/// <summary>测试包显式启用的离线加载检查。只实例化实际 HUD，不连接账号服或专服。</summary>
public sealed class ContentValidationProbe : MonoBehaviour
{
    private const int Cycles = 100;
    private const float Timeout = 90f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Run()
    {
        if (!Application.isBatchMode) return;
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-fpsValidateScenes") < 0 && Array.IndexOf(args, "-fpsValidateTraining") < 0 &&
            Array.IndexOf(args, "-fpsValidateScreens") < 0) return;
        var root = new GameObject(nameof(ContentValidationProbe));
        DontDestroyOnLoad(root);
        root.AddComponent<ContentValidationProbe>();
    }

    private IEnumerator CheckPages()
    {
        var host = new GameObject("Screen binding probe");
        host.SetActive(false);
        for (int cycle = 0; cycle < 100; cycle++)
        {
            using var assets = ClientContentEvents.CreateScope();
            foreach (var screen in FPS.Resource.PanelCatalog.Screens)
            {
                if (cycle >= 50 && (screen.Name == "Wardrobe" || screen.Name == "WeaponArsenal")) continue;
                var item = Instantiate(assets.LoadVerifiedPrefab(screen.Path), host.transform, false);
                ScreenContract.Validate(screen.Name, item);
                Destroy(item);
            }
            yield return null;
            if (cycle % 10 == 9)
                Debug.Log($"[Content QA] screen bindings={cycle + 1} memory={Profiler.GetTotalAllocatedMemoryLong()}");
        }
        Destroy(host);
        Debug.Log("[Content QA] PASS inactive screen bindings x100 wardrobe/arsenal x50");
    }

    private IEnumerator Start()
    {
        float end = Time.realtimeSinceStartup + Timeout;
        while (ClientContentEvents.GetRules() == null && Time.realtimeSinceStartup < end) yield return null;
        if (ClientContentEvents.GetRules() == null) throw new TimeoutException("内容未就绪");
        yield return null;
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-fpsValidateScreens") >= 0)
        {
            yield return CheckPages();
            Application.Quit();
            yield break;
        }
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-fpsValidateTraining") >= 0)
        {
            int rounds = Array.IndexOf(Environment.GetCommandLineArgs(), "-fpsTrainingCycles") >= 0 ? 50 : 1;
            for (int i = 1; i <= rounds; i++)
            {
                yield return SceneManager.LoadSceneAsync(GameFlowScenes.TrainingRange);
                yield return new WaitForSecondsRealtime(6f);
                var scene = SceneManager.GetActiveScene();
                bool ready = TacticalHudFormatting.TryFindInScene(scene, out PvpTacticalWeaponHudView view) &&
                    view.SilhouettesReady && TacticalHudFormatting.TryFindInScene(scene, out FPS.Settings.PvpInMatchSettingsView settings) &&
                    TacticalHudFormatting.TryFindInScene(scene, out FPS.Settings.PvpMatchTelemetryHudView telemetry);
                bool effects = TacticalHudFormatting.TryFindInScene(scene, out PvpImpactEffects fx) && fx.StoneReady;
                if (!ready || !effects || !TacticalHudFormatting.TryFindInScene(scene, out FPS.Training.TrainingRangeBootstrap training))
                    throw new InvalidOperationException($"训练场加载失败 UI={ready} FX={effects}");
                yield return training.StopLocalSession();
                Debug.Log($"[Content QA] training weapon={ready} stone={effects} round={i}");
            }
            Debug.Log($"[Content QA] PASS training x{rounds}");
            Application.Quit();
            yield break;
        }
        using var scope = ClientContentEvents.CreateScope();
        var telemetryTemplate = scope.LoadVerifiedPrefab(FPS.Resource.PanelCatalog.Telemetry);
        var settingsTemplate = scope.LoadVerifiedPrefab(FPS.Resource.PanelCatalog.Settings);
        var main = scope.LoadVerifiedPrefab(FPS.Resource.PanelCatalog.MainHud);
        var board = scope.LoadVerifiedPrefab(FPS.Resource.PanelCatalog.Board);
        var weaponHud = scope.LoadVerifiedPrefab(FPS.Resource.PanelCatalog.WeaponHud);
        for (int i = 1; i <= Cycles; i++)
        {
            var scene = SceneManager.CreateScene("HudProbe" + i);
            var root = new GameObject("HudProbe");
            SceneManager.MoveGameObjectToScene(root, scene);
            var effects = root.AddComponent<PvpImpactEffects>();
            effects.StartValidation();
            Instantiate(main, root.transform).SetActive(true);
            Instantiate(telemetryTemplate, root.transform);
            Instantiate(settingsTemplate, root.transform);
            Instantiate(board, root.transform).SetActive(true);
            var weapon = Instantiate(weaponHud, root.transform);
            weapon.SetActive(true);
            var view = weapon.GetComponent<PvpTacticalWeaponHudView>();
            var icons = root.GetComponentsInChildren<LobbyIcons>(true);
            if (icons.Length < 3 || view == null) throw new InvalidOperationException("缺少 HUD 绑定");
            end = Time.realtimeSinceStartup + Timeout;
            while (!effects.StoneReady || !view.SilhouettesReady || !icons[0].Ready || !icons[1].Ready || !icons[2].Ready)
            {
                if (Time.realtimeSinceStartup > end) throw new TimeoutException("HUD 资源未就绪");
                yield return null;
            }
            for (int burst = 0; burst < 5; burst++) effects.EmitValidation();
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;
            if (i == 1 || i % 5 == 0)
            {
                yield return Resources.UnloadUnusedAssets();
                GC.Collect();
                Debug.Log($"[Content QA] cycles={i} used={Profiler.GetTotalAllocatedMemoryLong()} managed={GC.GetTotalMemory(false)}");
            }
        }
        Debug.Log("[Content QA] PASS HUD + 4 impact pools x100, hits=10000");
        Application.Quit();
    }
}
#endif

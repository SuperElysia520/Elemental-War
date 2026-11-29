using System;
using FPS.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Launches live Play Mode verification of GamePVP movement, shooting, lean+ADS, death camera, and clipping without mutating scenes.</summary>
public static class DemoAlignmentRuntimeValidation
{
    private const string Prefix = "FPS.DemoAlign.RuntimeValidation.";
    public const string ActiveKey = Prefix + "Active";

    [InitializeOnLoadMethod]
    private static void RegisterPlayModeHook()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem("Tools/FPS/Validate Demo Alignment Runtime (Play Mode)")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before starting Demo Alignment runtime validation.");
        if (SessionState.GetBool(ActiveKey, false))
            throw new InvalidOperationException("Demo Alignment runtime validation is already active.");
        Scene current = SceneManager.GetActiveScene();
        if (current.isDirty)
            throw new InvalidOperationException("Save the open scene before starting Demo Alignment runtime validation.");

        SessionState.SetString(Prefix + "Scene", current.path);
        SessionState.SetString(Prefix + "Settings", PlayerPrefs.GetString(GameSettingsService.PreferenceKey, ""));
        SessionState.SetString(Prefix + "SettingsTime", PlayerPrefs.GetString(GameSettingsService.PreferenceKey + ".time", ""));
        SessionState.SetBool(ActiveKey, true);

        EditorSceneManager.OpenScene("Assets/Scenes/GamePVP.unity", OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(ActiveKey, false))
            return;

        string saved = SessionState.GetString(Prefix + "Settings", "");
        string savedTime = SessionState.GetString(Prefix + "SettingsTime", "");
        if (saved.Length > 0) PlayerPrefs.SetString(GameSettingsService.PreferenceKey, saved);
        else PlayerPrefs.DeleteKey(GameSettingsService.PreferenceKey);
        if (savedTime.Length > 0) PlayerPrefs.SetString(GameSettingsService.PreferenceKey + ".time", savedTime);
        else PlayerPrefs.DeleteKey(GameSettingsService.PreferenceKey + ".time");
        PlayerPrefs.Save();

        string originalScene = SessionState.GetString(Prefix + "Scene", "");
        SessionState.SetBool(ActiveKey, false);
        if (!string.IsNullOrEmpty(originalScene))
            EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
        Debug.Log("[DemoAlign] Play Mode runtime validation finished; original scene and PlayerPrefs restored.");
    }
}

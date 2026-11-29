using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Fixes GamePVP directional sunlight angle, gradient ambient lighting, and skybox reflection probe.</summary>
public static class PvpSceneLightingSetup
{
    public const string ScenePath = "Assets/Scenes/GamePVP.unity";

    [MenuItem("Tools/FPS/Fix GamePVP Lighting")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before updating GamePVP lighting.");

        Scene activeBefore = SceneManager.GetActiveScene();
        string restorePath = activeBefore.path;
        bool reopenOriginal = !string.IsNullOrEmpty(restorePath) && restorePath != ScenePath;
        if (reopenOriginal && activeBefore.isDirty)
            throw new InvalidOperationException("Save the open scene before modifying GamePVP lighting.");

        Scene scene = restorePath == ScenePath
            ? activeBefore
            : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        try
        {
            Light directional = FindDirectionalLight(scene);
            if (directional == null)
                throw new InvalidOperationException("Directional Light not found in " + ScenePath);

            // Replace straight-down (90, 0, 0) rotation so vertical walls, containers, bases, and weapons receive directional shading.
            directional.transform.localRotation = Quaternion.Euler(50f, -35f, 0f);
            directional.color = Color.white;
            directional.useColorTemperature = false;
            directional.intensity = 1.25f;
            directional.shadows = LightShadows.Soft;
            directional.shadowStrength = 0.75f;
            EditorUtility.SetDirty(directional);
            EditorUtility.SetDirty(directional.transform);

            Material skybox = RenderSettings.skybox;
            if (skybox == null)
                skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.skybox = skybox;
            RenderSettings.sun = directional;

            // Use analytical Trilight ambient so indoor spawn rooms, vertical walls, and shadowed gun surfaces
            // remain properly lit in both Editor Play Mode and Standalone builds without requiring baked lightmaps.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.74f, 0.84f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.55f, 0.60f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.38f, 0.40f, 1f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1f;

            if (Lightmapping.lightingSettings != null)
            {
                Lightmapping.lightingSettings.autoGenerate = false;
                Lightmapping.lightingSettings.bakedGI = false;
                Lightmapping.lightingSettings.realtimeGI = false;
                EditorUtility.SetDirty(Lightmapping.lightingSettings);
            }

            ReflectionProbe probe = EnsureEnvironmentReflectionProbe(scene);
            EditorUtility.SetDirty(probe);
            EditorUtility.SetDirty(probe.transform);

            DynamicGI.UpdateEnvironment();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Failed to save " + ScenePath);

            Debug.Log("[PVP Lighting] Updated GamePVP directional light (50, -35, 0), Trilight ambient, sun binding, and skybox reflection probe.");
        }
        finally
        {
            if (reopenOriginal)
                EditorSceneManager.OpenScene(restorePath, OpenSceneMode.Single);
        }
    }

    private static Light FindDirectionalLight(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (Light light in root.GetComponentsInChildren<Light>(true))
            if (light.type == LightType.Directional) return light;
        return null;
    }

    private static ReflectionProbe EnsureEnvironmentReflectionProbe(Scene scene)
    {
        Transform parent = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "Game") parent = root.transform;
            foreach (ReflectionProbe existing in root.GetComponentsInChildren<ReflectionProbe>(true))
            {
                if (existing.gameObject.name == "EnvironmentReflectionProbe")
                {
                    ConfigureProbe(existing);
                    return existing;
                }
            }
        }

        var go = new GameObject("EnvironmentReflectionProbe");
        SceneManager.MoveGameObjectToScene(go, scene);
        if (parent != null) go.transform.SetParent(parent, false);
        var probe = go.AddComponent<ReflectionProbe>();
        ConfigureProbe(probe);
        return probe;
    }

    private static void ConfigureProbe(ReflectionProbe probe)
    {
        probe.transform.localPosition = new Vector3(0f, 10f, 0f);
        probe.transform.localRotation = Quaternion.identity;
        probe.transform.localScale = Vector3.one;
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        probe.clearFlags = ReflectionProbeClearFlags.Skybox;
        probe.cullingMask = 0;
        probe.hdr = true;
        probe.resolution = 128;
        probe.intensity = 1f;
        probe.boxProjection = false;
        probe.size = new Vector3(2000f, 1000f, 2000f);
    }
}

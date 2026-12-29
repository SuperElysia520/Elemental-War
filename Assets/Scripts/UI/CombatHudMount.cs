using System;
using FPS.Resource;
using FPS.Settings;
using UnityEngine;

/// <summary>由构建步骤替换客户端场景中的 HUD 实例。模板只从已验证的本地包加载，句柄跟随场景。</summary>
[DefaultExecutionOrder(-31000)]
public sealed class CombatHudMount : MonoBehaviour
{
    [SerializeField] private string _path;
    [SerializeField] private bool _visible;
    [SerializeField] private string _instanceName;
    private GameResources _scope;
    private GameObject _instance;

#if UNITY_EDITOR
    public void Configure(string path, GameObject source)
    {
        _path = path;
        _visible = source.activeSelf;
        _instanceName = source.name;
    }
#endif

    public static Component Validate(string path, GameObject template)
    {
        Component view = path switch
        {
            PanelCatalog.MainHud => template.GetComponent<PvpDarkMainHudView>(),
            PanelCatalog.Board => template.GetComponent<PvpDarkScoreboardView>(),
            PanelCatalog.WeaponHud => template.GetComponent<PvpTacticalWeaponHudView>(),
            PanelCatalog.Telemetry => template.GetComponent<PvpMatchTelemetryHudView>(),
            PanelCatalog.Settings => template.GetComponent<PvpInMatchSettingsView>(),
            _ => null
        };
        if (view == null || !(template.transform is RectTransform) || template.GetComponentInChildren<Canvas>(true) == null)
            throw new InvalidOperationException("战斗界面缺少根视图或 Canvas " + path);
        return view;
    }

    private void Awake()
    {
#if !UNITY_SERVER
        if (!DedicatedServerBootstrap.IsDedicatedServerProcess) EnsureInstance();
#endif
    }

    public T Resolve<T>() where T : Component
    {
        EnsureInstance();
        return _instance.GetComponent<T>();
    }

    private void EnsureInstance()
    {
        if (_instance != null) return;
        _scope = ClientContentEvents.CreateScope();
        var template = _scope.LoadVerifiedPrefab(_path);
        Validate(_path, template);
        // 先在非激活节点下创建，避免原先隐藏的武器栏提前触发 OnEnable。
        gameObject.SetActive(false);
        _instance = Instantiate(template, transform, false);
        _instance.name = _instanceName;
        _instance.SetActive(false);
        var rect = (RectTransform)_instance.transform;
        var target = (RectTransform)transform;
        rect.SetParent(target.parent, false);
        rect.SetSiblingIndex(target.GetSiblingIndex());
        rect.anchorMin = target.anchorMin;
        rect.anchorMax = target.anchorMax;
        rect.pivot = target.pivot;
        rect.sizeDelta = target.sizeDelta;
        rect.anchoredPosition3D = target.anchoredPosition3D;
        rect.localRotation = target.localRotation;
        rect.localScale = target.localScale;
        _instance.SetActive(_visible);
        gameObject.SetActive(true);
    }

    private void OnDestroy() => _scope?.Dispose();

    // 单独打开美术预览场景时仍可直接使用资产。构建版场景缺节点时明确报错。
    public static T EditorFallback<T>(string path) where T : Component
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<T>();
#else
        if (!DedicatedServerBootstrap.IsDedicatedServerProcess)
            Debug.LogError("客户端场景未挂载界面 " + path);
        return null;
#endif
    }
}

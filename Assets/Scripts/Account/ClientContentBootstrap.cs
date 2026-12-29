using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FPS.Contracts;
using FPS.Update;
using FPS.Resource;
using UnityEngine;

/// <summary>仅在客户端启动时注册，已有登录及大厅视图通过事件获取本次启动的展示数据。</summary>
public sealed class ClientContentBootstrap : MonoBehaviour
{
    private PatchSession _session;
    private CancellationTokenSource _shutdown;
    private Task _startup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        ClientContentEvents.Reset();
#if !UNITY_EDITOR && !UNITY_SERVER
        if (DedicatedServerBootstrap.IsDedicatedServerProcess) return;
        var root = new GameObject(nameof(ClientContentBootstrap));
        DontDestroyOnLoad(root);
        root.AddComponent<ClientContentBootstrap>();
#endif
    }

    private void Awake()
    {
        _session = new PatchSession { ValidateScreen = ScreenContract.Validate, PrepareMedia = WeaponMedia.PrepareAsync, ValidateHud = (path, prefab) => CombatHudMount.Validate(path, prefab) };
        _shutdown = new CancellationTokenSource();
    }

    private void OnEnable()
    {
        ClientContentEvents.StartRequested += StartSession;
        ClientContentEvents.ClickRequested += ReadClick;
        ClientContentEvents.ScopeRequested += _session.CreateScope;
        ClientContentEvents.PresentationRequested += SendPresentation;
        ClientContentEvents.LabelsRequested += ReadLabels;
        ClientContentEvents.RulesRequested += ReadRules;
    }

    private void OnDisable()
    {
        ClientContentEvents.StartRequested -= StartSession;
        ClientContentEvents.ClickRequested -= ReadClick;
        ClientContentEvents.ScopeRequested -= _session.CreateScope;
        ClientContentEvents.PresentationRequested -= SendPresentation;
        ClientContentEvents.LabelsRequested -= ReadLabels;
        ClientContentEvents.RulesRequested -= ReadRules;
    }

    private void OnDestroy()
    {
        _shutdown.Cancel();
        _shutdown.Dispose();
        _session.Dispose();
    }

    private Task StartSession(Action<float, string> report)
    {
        return _startup ??= InitializeAsync(report);
    }

    private async Task InitializeAsync(Action<float, string> report)
    {
        await _session.StartAsync(Path.Combine(Application.streamingAssetsPath, PatchBootstrap.FOLDER),
            Path.Combine(Application.persistentDataPath, PatchBootstrap.FOLDER), report, _shutdown.Token, ClientContentEvents.AskRetryAsync, ClientContentEvents.AskPolicyAsync);
        ClientContentEvents.NotifyReady(_session.VideoFile);
    }

    private AudioClip ReadClick() => _session.Click;
    private DisplayLabels ReadLabels() => _session.Labels;
    private ILobbyPresentation ReadRules() => _session.Release > 0 ? _session.Caption : null;

    private void SendPresentation(Action<IRoomCaption, Texture2D> receive) => receive(_session.Caption, _session.Preview);
}

/// <summary>启动和展示请求通道，由客户端组合根响应，不持有场景对象或资源句柄。</summary>
internal static class ClientContentEvents
{
    internal static event Action<Action<IRoomCaption, Texture2D>> PresentationRequested;
    internal static event Func<Action<float, string>, Task> StartRequested;

    internal static event Action Ready;
    internal static string LoginVideo { get; private set; }
    internal static void NotifyReady(string video)
    {
        LoginVideo = video;
        Ready?.Invoke();
    }
    internal static event Func<AudioClip> ClickRequested;
    internal static AudioClip Click => ClickRequested?.Invoke();
    internal static event Func<GameResources> ScopeRequested;
    internal static GameResources CreateScope() => ScopeRequested?.Invoke();

    internal static void Reset()
    {
        LoginVideo = null;
        Ready = null;
        PolicyRequested = null;
        RetryRequested = null;
        PresentationRequested = null;
        LabelsRequested = null;
        RulesRequested = null;
        ScopeRequested = null;
        ClickRequested = null;
        StartRequested = null;
    }

    public static Task PrepareAsync(Action<float, string> report)
    {
#if UNITY_EDITOR
        return StartRequested?.Invoke(report) ?? Task.CompletedTask;
#else
        return StartRequested?.Invoke(report) ?? throw new InvalidOperationException("客户端更新引导尚未初始化。");
#endif
    }

    internal static event Func<PatchPolicy, Task<bool>> PolicyRequested;
    internal static Task<bool> AskPolicyAsync(PatchPolicy policy) =>
        PolicyRequested?.Invoke(policy) ?? Task.FromResult(false);
    internal static event Func<Task<bool>> RetryRequested;
    internal static Task<bool> AskRetryAsync() => RetryRequested?.Invoke() ?? Task.FromResult(false);

    private static readonly DisplayLabels EditorLabels = new DisplayLabels();
    internal static event Func<DisplayLabels> LabelsRequested;
    internal static DisplayLabels Labels => LabelsRequested?.Invoke() ?? EditorLabels;

    internal static event Func<ILobbyPresentation> RulesRequested;
    public static ILobbyPresentation GetRules() => RulesRequested?.Invoke();

    public static void RequestPresentation(Action<IRoomCaption, Texture2D> receive)
    {
        PresentationRequested?.Invoke(receive);
    }
}

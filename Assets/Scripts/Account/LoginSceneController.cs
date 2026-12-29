using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public enum LoginViewState { Login, Registration, Ready, Loading, InitialName }

[Serializable] public sealed class AccountStringEvent : UnityEvent<string> { }
[Serializable] public sealed class AccountBoolEvent : UnityEvent<bool> { }
[Serializable] public sealed class AccountProfileEvent : UnityEvent<PlayerProfileData> { }

/// <summary>Login scene flow only. UI can bind LoginUI or these methods/events without a generated panel.</summary>
[DisallowMultipleComponent]
public sealed class LoginSceneController : MonoBehaviour
{
    [Tooltip("登录成功后自动读取用户数据并进入 GameLobby；关闭后等待点击进入游戏。")]
    public bool enterGameAfterLogin = true;
    [Header("状态通知（显示/动画用；登录、注册等按钮请绑定 Button.onClick）")]
    public UnityEvent onShowLogin = new UnityEvent();
    public UnityEvent onShowRegistration = new UnityEvent();
    public UnityEvent onShowReady = new UnityEvent();
    public AccountStringEvent onMessageChanged = new AccountStringEvent();
    public AccountBoolEvent onBusyChanged = new AccountBoolEvent();
    public AccountStringEvent onRegistrationRequired = new AccountStringEvent();
    public AccountStringEvent onLoginSucceeded = new AccountStringEvent();

    public LoginViewState ViewState { get; private set; }
    public string Message { get; private set; } = "";
    public string SuggestedUsername { get; private set; } = "";
    public string AccountId => account != null && account.HasSession ? account.AccountId : "";
    public string Uid => account != null ? account.DisplayUid : "";
    public string Username => account != null && account.HasSession ? account.Username : "";
    public bool IsBusy => processing || (account != null && account.IsBusy);
    public float LoadingProgress { get; private set; }
    private bool RequiresInitialName => account.IsAuthenticated && string.IsNullOrWhiteSpace(account.Profile.personal?.displayName);
    public event Action Changed;
    public event Action<float> LoadingProgressChanged;
    private AccountClient account;
    private AsyncOperation sceneLoadOperation;
    private bool processing;
    private bool notifyingView;
    private bool viewInitialized;

    private void Awake() => account = AccountClient.EnsureInstance();
    private void OnEnable() => account.StateChanged += Publish;
    private void OnDisable() => account.StateChanged -= Publish;
    private void OnDestroy()
    {
        // An interrupted owner must not leave Unity's async-operation queue blocked.
        if (sceneLoadOperation != null && !sceneLoadOperation.isDone)
            sceneLoadOperation.allowSceneActivation = true;
    }
    private async void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (string.IsNullOrEmpty(SuggestedUsername))
            SuggestedUsername = FPS.Settings.GameSettingsService.GetRememberedUsername();
        processing = true;
        try
        {
            var startup = ClientContentEvents.PrepareAsync(ReportUpdate);
            if (!startup.IsCompleted) ReportUpdate(0f, "正在检查客户端更新…");
            await startup;
        }
        catch (Exception error)
        {
            if (this == null) return;
            Debug.LogException(error, this);
            SetView(LoginViewState.Login, "客户端内容加载失败，请重启游戏以恢复上一版本。");
            return;
        }
        if (this == null) return;
        processing = false;
        SetView(account.HasSession ? LoginViewState.Ready : LoginViewState.Login,
            LoginSceneBootstrap.TakeMessage());
    }

    private void ReportUpdate(float progress, string message)
    {
        if (this == null || !processing) return;
        SetLoadingProgress(progress);
        SetView(LoginViewState.Loading, message);
    }

    public void ShowLogin()
    {
        if (IsBusy || notifyingView) return;
        SetView(account.HasSession ? LoginViewState.Ready : LoginViewState.Login, "");
    }

    public void ShowRegistration()
    {
        if (IsBusy || notifyingView || account.HasSession) return;
        SetView(LoginViewState.Registration, "请先注册账号，再登录游戏。");
    }

    public void Login(string username, string password)
    {
        if (!CanSubmit()) return;
        username = (username ?? "").Trim();
        if (!ValidateUsername(username))
        { SetView(LoginViewState.Login, "用户名需为 3–24 位字母、数字或下划线。"); return; }
        if (string.IsNullOrEmpty(password))
        { SetView(LoginViewState.Login, "请输入密码。"); return; }
        if (password.Length > 128)
        { SetView(LoginViewState.Login, "密码不能超过 128 位。"); return; }
        SuggestedUsername = username;
        processing = true;
        SetView(LoginViewState.Login, "正在检查账号注册状态…");
        account.CheckRegistration(username, (ok, registered, error) =>
        {
            if (this == null) return;
            if (!ok) { processing = false; SetView(LoginViewState.Login, error); return; }
            if (!registered)
            {
                processing = false;
                SetView(LoginViewState.Registration, "该账号尚未注册，请先注册，再进行登录。");
                onRegistrationRequired.Invoke(username);
                return;
            }
            SubmitLogin(username, password);
        });
    }

    private void SubmitLogin(string username, string password)
    {
        SetView(LoginViewState.Login, "正在登录…");
        account.LoginSession(username, password, (success, message) =>
        {
            if (this == null) return;
            processing = false;
            if (!success) { SetView(LoginViewState.Login, message); return; }
            FPS.Settings.GameSettingsService.SaveRememberedUsername(username);
            SetView(LoginViewState.Ready, "登录成功。");
            onLoginSucceeded.Invoke(AccountId);
            if (this != null && enterGameAfterLogin) EnterGame();
        });
    }

    public void Register(string username, string password, string confirmation)
    {
        if (!CanSubmit()) return;
        username = (username ?? "").Trim();
        if (!ValidateUsername(username))
        { SetView(LoginViewState.Registration, "用户名需为 3–24 位字母、数字或下划线。"); return; }
        if (password == null || password.Length < 10 || password.Length > 128)
        { SetView(LoginViewState.Registration, "密码需为 10–128 个字符。"); return; }
        if (password != confirmation)
        { SetView(LoginViewState.Registration, "两次输入的密码不一致。"); return; }
        SuggestedUsername = username;
        processing = true;
        SetView(LoginViewState.Registration, "正在注册…");
        account.RegisterAccount(username, password, (ok, error) =>
        {
            if (this == null) return;
            processing = false;
            SetView(ok ? LoginViewState.Login : LoginViewState.Registration,
                ok ? "注册成功，请输入密码进行登录。" : error);
        });
    }

    public void EnterGame()
    {
        if (IsBusy || notifyingView || !IsLoginScene()) return;
        if (!account.HasSession) { SetView(LoginViewState.Login, "请先登录账号。"); return; }
        if (ViewState == LoginViewState.InitialName && RequiresInitialName) return;
        if (!GameFlowScenes.TryValidateSceneAvailable(GameFlowScenes.MultiplayerLobby, out string error))
        { SetView(LoginViewState.Ready, error); return; }
        processing = true;
        SetLoadingProgress(0f);
        SetView(LoginViewState.Loading, "正在读取用户数据…");
        StartCoroutine(LoadGameScene());
    }

    private IEnumerator LoadGameScene()
    {
        // Keep both cloud loading and scene loading inside the authored Login panel.
        yield return null;
        bool profileCompleted = false, profileSucceeded = false;
        string profileError = "";
        account.RefreshProfile((ok, error) =>
        {
            if (this == null) return;
            profileSucceeded = ok;
            profileError = error;
            profileCompleted = true;
        });
        while (!profileCompleted) yield return null;
        if (!profileSucceeded || !account.IsAuthenticated)
        {
            processing = false;
            SetLoadingProgress(0f);
            SetView(account.HasSession ? LoginViewState.Ready : LoginViewState.Login,
                string.IsNullOrEmpty(profileError) ? "用户数据读取失败，请重新登录后重试。" : "用户数据读取失败：" + profileError);
            yield break;
        }

        if (RequiresInitialName)
        {
            processing = false;
            SetView(LoginViewState.InitialName, DisplayNameRules.Hint);
            yield break;
        }
        yield return LoadLobbyScene();
    }

    public void ConfirmInitialName(string name)
    {
        if (IsBusy || notifyingView || !IsLoginScene() || ViewState != LoginViewState.InitialName) return;
        if (!account.IsAuthenticated) { SetView(LoginViewState.Login, "登录已失效，请重新登录。"); return; }
        name = (name ?? "").Trim();
        var value = new PersonalProfileData
        { displayName = name, gender = account.Profile.personal?.gender ?? 0, signature = account.Profile.personal?.signature ?? "" };
        if (!DisplayNameRules.IsValid(name) || !PersonalProfileData.IsValid(value))
        { SetView(LoginViewState.InitialName, DisplayNameRules.Error); return; }
        processing = true;
        SetView(LoginViewState.InitialName, "正在保存名称…");
        account.SavePersonalProfile(value, (ok, error) =>
        {
            if (this == null) return;
            if (!ok || RequiresInitialName || !account.IsAuthenticated)
            {
                processing = false;
                SetView(account.HasSession ? LoginViewState.InitialName : LoginViewState.Login,
                    string.IsNullOrEmpty(error) ? "名称未能保存，请重试。" : error);
                return;
            }
            StartCoroutine(LoadLobbyScene());
        });
    }

    private IEnumerator LoadLobbyScene()
    {
        SetView(LoginViewState.Loading, "用户数据读取完成，正在加载大厅…");
        yield return null;
        try
        {
            sceneLoadOperation = SceneManager.LoadSceneAsync(GameFlowScenes.MultiplayerLobby, LoadSceneMode.Single);
            if (sceneLoadOperation == null) throw new InvalidOperationException("未能创建场景加载任务。");
            sceneLoadOperation.allowSceneActivation = false;
        }
        catch (Exception exception)
        {
            processing = false;
            SetLoadingProgress(0f);
            SetView(LoginViewState.Ready, "进入游戏失败，请重试。" + exception.Message);
            yield break;
        }

        while (sceneLoadOperation.progress < 0.9f)
        {
            // Unity stops at 0.9 until activation is allowed; normalize to 0–100%.
            SetLoadingProgress(sceneLoadOperation.progress / 0.9f);
            yield return null;
        }

        SetLoadingProgress(1f);
        SetView(LoginViewState.Loading, "加载完成，正在进入大厅…");
        // Render 100% before activating GameLobby and destroying the Login scene.
        yield return null;
        sceneLoadOperation.allowSceneActivation = true;
        yield return sceneLoadOperation;
    }

    private void SetLoadingProgress(float progress)
    {
        progress = Mathf.Clamp01(progress);
        if (LoadingProgress == progress) return;
        LoadingProgress = progress;
        LoadingProgressChanged?.Invoke(progress);
    }

    public void SwitchAccount()
    {
        if (IsBusy || notifyingView || !IsLoginScene()) return;
        processing = true;
        SetLoadingProgress(0f);
        SetView(LoginViewState.Loading, "正在退出当前账号…");
        account.Logout((ok, error) =>
        {
            if (this == null) return;
            processing = false;
            SuggestedUsername = FPS.Settings.GameSettingsService.GetRememberedUsername();
            SetView(LoginViewState.Login, ok ? "请登录其他账号。" : "本地账号已退出。" + error);
        });
    }

    private bool CanSubmit()
    {
        if (IsBusy || notifyingView || !IsLoginScene()) return false;
        if (!account.HasSession) return true;
        SetView(LoginViewState.Ready, "请先切换账号，再登录或注册其他账号。");
        return false;
    }

    private bool IsLoginScene() => gameObject.scene.name == GameFlowScenes.Login &&
        SceneManager.GetActiveScene().name == GameFlowScenes.Login;

    private static bool ValidateUsername(string username)
    {
        if (username.Length < 3 || username.Length > 24) return false;
        foreach (char c in username)
            if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '_') return false;
        return true;
    }

    private void SetView(LoginViewState state, string message)
    {
        if (notifyingView) return;
        bool changed = !viewInitialized || ViewState != state;
        viewInitialized = true;
        ViewState = state;
        Message = message ?? "";
        notifyingView = true;
        try
        {
            PublishValues();
            if (!changed) return;
            if (state == LoginViewState.Login) onShowLogin.Invoke();
            else if (state == LoginViewState.Registration) onShowRegistration.Invoke();
            else if (state == LoginViewState.Ready) onShowReady.Invoke();
        }
        finally { notifyingView = false; }
    }

    private void Publish()
    {
        if (notifyingView) return;
        if (!processing && ViewState == LoginViewState.Ready && !account.HasSession)
        { SetView(LoginViewState.Login, account.LastError); return; }
        notifyingView = true;
        try { PublishValues(); }
        finally { notifyingView = false; }
    }

    private void PublishValues()
    {
        Changed?.Invoke();
        onMessageChanged.Invoke(Message);
        onBusyChanged.Invoke(IsBusy);
    }
}

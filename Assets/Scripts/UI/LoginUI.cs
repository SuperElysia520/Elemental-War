using UnityEngine;
using System.Threading.Tasks;
using FPS.Update;
using UnityEngine.UI;
using TMPro;

/// <summary>Optional bindings for hand-authored Login UI. All references may be left empty until the UI is ready.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(LoginSceneController))]
public sealed class LoginUI : MonoBehaviour
{
    [Header("面板（脚本挂在始终启用的独立对象上）")]
    public GameObject loginPanel;
    public GameObject registrationPanel;
    public GameObject readyPanel;
    public GameObject loadingPanel;
    public InitialNamePanelView initialNamePanel;
    [Header("场景加载进度")]
    public UnityEngine.UI.Image loadingProgressImage;
    public UnityEngine.UI.Text loadingProgressText;
    public TMPro.TMP_Text loadingProgressTmpText;
    [Header("加载状态")]
    public TMPro.TMP_Text loadingStatusText;
    [Header("登录输入")]
    public UnityEngine.UI.InputField loginUsername;
    public UnityEngine.UI.InputField loginPassword;
    [Header("注册输入")]
    public UnityEngine.UI.InputField registrationUsername;
    public UnityEngine.UI.InputField registrationPassword;
    public UnityEngine.UI.InputField confirmPassword;
    [Header("账号与提示")]
    public UnityEngine.UI.Text usernameText;
    public UnityEngine.UI.Text uidText;
    public UnityEngine.UI.Text messageText;
    [Tooltip("可选：多个面板各自的提示文字。")]
    public UnityEngine.UI.Text[] additionalMessageTexts;
    [Tooltip("提交类按钮；请求期间自动禁用。按钮 OnClick 手工绑定下方公开方法。")]
    public UnityEngine.UI.Button[] requestButtons;

    [SerializeField] private ScreenMount _nameMount;
    private FPS.Resource.GameResources _nameAssets;
#if UNITY_EDITOR
    public void SetNameMount(ScreenMount mount) => _nameMount = mount;
#endif
    private void OnDestroy() => _nameAssets?.Dispose();

    private LoginSceneController controller;
    private LoginViewState previousState;

    private void Awake()
    {
        controller = GetComponent<LoginSceneController>();
        if (loadingProgressImage != null)
        {
            if (loadingStatusText != null)
            {
                loadingStatusText.enableAutoSizing = true;
                loadingStatusText.fontSizeMin = 19f;
                loadingStatusText.fontSizeMax = loadingStatusText.fontSize;
            }
            loadingProgressImage.type = UnityEngine.UI.Image.Type.Filled;
            loadingProgressImage.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            loadingProgressImage.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
        }
        if (loginPassword != null) loginPassword.contentType = UnityEngine.UI.InputField.ContentType.Password;
        if (registrationPassword != null) registrationPassword.contentType = UnityEngine.UI.InputField.ContentType.Password;
        if (confirmPassword != null) confirmPassword.contentType = UnityEngine.UI.InputField.ContentType.Password;
    }
    private void OnEnable()
    {
        ClientContentEvents.PolicyRequested += AskPolicyAsync;
        ClientContentEvents.RetryRequested += AskRetryAsync;
        controller.Changed += Refresh;
        controller.LoadingProgressChanged += RefreshLoadingProgress;
        if (initialNamePanel != null) initialNamePanel.Confirmed += controller.ConfirmInitialName;
        Refresh();
    }
    private void OnDisable()
    {
        ClientContentEvents.PolicyRequested -= AskPolicyAsync;
        ClientContentEvents.RetryRequested -= AskRetryAsync;
        _decision?.TrySetResult(false);
        controller.Changed -= Refresh;
        controller.LoadingProgressChanged -= RefreshLoadingProgress;
        if (initialNamePanel != null) initialNamePanel.Confirmed -= controller.ConfirmInitialName;
        ClearPasswords();
    }

    private TaskCompletionSource<bool> _decision;

    private string _upgradeUrl;

    private void OpenUpgrade() => Application.OpenURL(_upgradeUrl);

    // 维护和强制升级只允许再检查。可选升级允许进入游戏，沿用加载页已有样式。
    private async Task<bool> AskPolicyAsync(PatchPolicy policy)
    {
        if (loadingStatusText == null || Application.isBatchMode) return false;
        _decision = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _upgradeUrl = policy.upgradeUrl;
        var action = CreateChoice(policy.Blocking ? "重新检查" : "稍后升级", policy.OffersDownload ? -155f : 0f);
        if (policy.Blocking) action.onClick.AddListener(Retry);
        else action.onClick.AddListener(UseLocal);
        var download = policy.OffersDownload ? CreateChoice("前往下载", 155f) : null;
        if (download != null) download.onClick.AddListener(OpenUpgrade);
        bool check = await _decision.Task;
        if (this == null) return false;
        if (policy.Blocking) action.onClick.RemoveListener(Retry);
        else action.onClick.RemoveListener(UseLocal);
        Destroy(action.gameObject);
        if (download != null)
        {
            download.onClick.RemoveListener(OpenUpgrade);
            Destroy(download.gameObject);
        }
        _decision = null;
        _upgradeUrl = null;
        return check;
    }

    private async Task<bool> AskRetryAsync()
    {
        if (loadingStatusText == null || Application.isBatchMode) return false;
        _decision = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var retry = CreateChoice("重新检查", -310f);
        var info = CreateChoice("查看日志", 0f);
        var quit = CreateChoice("退出游戏", 310f);
        var repair = CreateChoice("校验并修复", -155f);
        repair.GetComponent<RectTransform>().anchoredPosition = new Vector2(-155f, 184f);
        info.onClick.AddListener(OpenDiagnostics);
        quit.onClick.AddListener(ExitClient);
        repair.onClick.AddListener(Retry);
        var offline = CreateChoice("使用本地版本", 155f);
        offline.GetComponent<RectTransform>().anchoredPosition = new Vector2(155f, 184f);
        retry.onClick.AddListener(Retry);
        offline.onClick.AddListener(UseLocal);
        var choice = _decision.Task;
        await Task.WhenAny(choice, Task.Delay(6000));
        if (this == null) return false;
        retry.onClick.RemoveListener(Retry);
        offline.onClick.RemoveListener(UseLocal);
        info.onClick.RemoveListener(OpenDiagnostics);
        quit.onClick.RemoveListener(ExitClient);
        repair.onClick.RemoveListener(Retry);
        Destroy(info.gameObject);
        Destroy(quit.gameObject);
        Destroy(repair.gameObject);
        Destroy(retry.gameObject);
        Destroy(offline.gameObject);
        _decision = null;
        return choice.IsCompleted && choice.Result;
    }

    private static void OpenDiagnostics()
    {
        string path = System.IO.Path.GetDirectoryName(Application.consoleLogPath);
        if (!string.IsNullOrEmpty(path)) Application.OpenURL(new System.Uri(path).AbsoluteUri);
    }

    private static void ExitClient() => Application.Quit();
    private void Retry() => _decision?.TrySetResult(true);
    private void UseLocal() => _decision?.TrySetResult(false);

    private Button CreateChoice(string text, float x)
    {
        var root = new GameObject(text, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)root.transform;
        rect.SetParent(loadingStatusText.transform.parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(x, 270f);
        rect.sizeDelta = new Vector2(280f, 68f);
        var button = root.GetComponent<Button>();
        var background = root.GetComponent<Image>();
        background.color = new Color32(31, 103, 210, 255);
        button.targetGraphic = background;
        var label = Instantiate(loadingStatusText, rect);
        label.text = text;
        label.fontSize = 28f;
        label.alignment = TextAlignmentOptions.Center;
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.raycastTarget = false;
        return button;
    }

    public void Login()
    {
        controller.Login(Value(loginUsername), Value(loginPassword));
        ClearPasswords();
    }
    public void Register()
    {
        controller.Register(Value(registrationUsername), Value(registrationPassword), Value(confirmPassword));
        ClearPasswords();
    }
    public void EnterGame() => controller.EnterGame();
    public void SwitchAccount() { ClearPasswords(); controller.SwitchAccount(); }
    public void ShowLogin() => controller.ShowLogin();
    public void ShowRegistration() => controller.ShowRegistration();

    private void Refresh()
    {
        LoginViewState state = controller.ViewState;
        if (previousState != state)
        {
            ClearPasswords();
            if (state == LoginViewState.Registration && registrationUsername != null)
                registrationUsername.SetTextWithoutNotify(controller.SuggestedUsername);
            if (state == LoginViewState.Login && loginUsername != null)
                loginUsername.SetTextWithoutNotify(controller.SuggestedUsername);
        }
        previousState = state;
        SetPanel(loginPanel, state == LoginViewState.Login);
        SetPanel(registrationPanel, state == LoginViewState.Registration);
        SetPanel(readyPanel, state == LoginViewState.Ready);
        SetPanel(loadingPanel, state == LoginViewState.Loading);
        if (state == LoginViewState.InitialName && initialNamePanel == null && !string.IsNullOrEmpty(_nameMount?.Path))
        {
            _nameAssets = ClientContentEvents.CreateScope();
            initialNamePanel = _nameMount.Create(_nameAssets).GetComponentInChildren<InitialNamePanelView>(true);
            initialNamePanel.Confirmed += controller.ConfirmInitialName;
        }
        if (initialNamePanel != null) initialNamePanel.Present(state == LoginViewState.InitialName, controller.IsBusy);
        RefreshLoadingProgress(controller.LoadingProgress);
        if (loadingStatusText != null) loadingStatusText.text = controller.Message;
        if (usernameText != null) usernameText.text = controller.Username;
        if (uidText != null) uidText.text = controller.Uid == "" ? "" : "UID: " + controller.Uid;
        if (messageText != null) messageText.text = controller.Message;
        if (additionalMessageTexts != null)
            foreach (UnityEngine.UI.Text label in additionalMessageTexts) if (label != null) label.text = controller.Message;
        if (requestButtons != null)
            foreach (UnityEngine.UI.Button button in requestButtons) if (button != null) button.interactable = !controller.IsBusy;
    }

    private void RefreshLoadingProgress(float progress)
    {
        if (loadingProgressImage != null) loadingProgressImage.fillAmount = progress;
        if (loadingProgressText != null || loadingProgressTmpText != null)
        {
            string percentage = Mathf.FloorToInt(progress * 100f) + "%";
            if (loadingProgressText != null && loadingProgressText.text != percentage) loadingProgressText.text = percentage;
            if (loadingProgressTmpText != null && loadingProgressTmpText.text != percentage) loadingProgressTmpText.text = percentage;
        }
    }

    private void ClearPasswords()
    {
        if (loginPassword != null) loginPassword.SetTextWithoutNotify("");
        if (registrationPassword != null) registrationPassword.SetTextWithoutNotify("");
        if (confirmPassword != null) confirmPassword.SetTextWithoutNotify("");
    }
    private static string Value(UnityEngine.UI.InputField input) => input != null ? input.text : "";
    private void SetPanel(GameObject panel, bool visible)
    {
        // Never let a mistaken binding disable the controller and interrupt its own flow.
        if (panel != null && !transform.IsChildOf(panel.transform) && panel.activeSelf != visible) panel.SetActive(visible);
    }
}

using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Read-only UI audit for self-hosted login/registration input bindings; never stores credential values.</summary>
public static class LoginInputValidationAudit
{
    private const string UsernameHelp = "用户名需为 3–24 位字母、数字或下划线。";
    private const string PasswordHelp = "密码需为 10–128 个字符。";

    [Serializable] private sealed class Report
    {
        public bool playing, abcIsValid, registrationBindingsCorrect, errorTextClipped;
        public string scene, usernameInput, passwordInput, confirmationInput;
        public float messageWidth, messageHeight, parameterErrorPreferredHeight;
        public string verticalOverflow;
    }

    [MenuItem("Tools/FPS/Login/Check Input Bindings")]
    public static void Run()
    {
        var report = new Report
        {
            playing = Application.isPlaying,
            scene = SceneManager.GetActiveScene().path,
            abcIsValid = IsValidSelfHostedUsername("abc")
        };
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        foreach (LoginUI ui in root.GetComponentsInChildren<LoginUI>(true))
        {
            report.usernameInput = PathOf(ui.registrationUsername);
            report.passwordInput = PathOf(ui.registrationPassword);
            report.confirmationInput = PathOf(ui.confirmPassword);
            report.registrationBindingsCorrect = ui.registrationUsername != null && ui.registrationPassword != null &&
                ui.confirmPassword != null && ui.registrationUsername != ui.loginUsername &&
                ui.registrationUsername != ui.registrationPassword && ui.registrationPassword != ui.confirmPassword &&
                ui.registrationPanel != null && ui.registrationUsername.transform.IsChildOf(ui.registrationPanel.transform) &&
                ui.registrationPassword.transform.IsChildOf(ui.registrationPanel.transform) && ui.confirmPassword.transform.IsChildOf(ui.registrationPanel.transform);
            if (ui.messageText != null)
            {
                UnityEngine.UI.Text label = ui.messageText;
                Vector2 size = label.rectTransform.rect.size;
                report.messageWidth = size.x;
                report.messageHeight = size.y;
                report.verticalOverflow = label.verticalOverflow.ToString();
                using (var generator = new TextGenerator())
                {
                    report.parameterErrorPreferredHeight = generator.GetPreferredHeight(
                        UsernameHelp + PasswordHelp, label.GetGenerationSettings(size));
                    report.errorTextClipped = !label.resizeTextForBestFit && label.verticalOverflow == VerticalWrapMode.Truncate &&
                        report.parameterErrorPreferredHeight > size.y;
                }
            }
        }
        Directory.CreateDirectory("tmp/LoginFlow");
        File.WriteAllText("tmp/LoginFlow/login-input-audit.json", JsonUtility.ToJson(report, true));
    }

    private static bool IsValidSelfHostedUsername(string username)
    {
        if (string.IsNullOrEmpty(username) || username.Length < 3 || username.Length > 24) return false;
        foreach (char c in username)
            if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '_') return false;
        return true;
    }

    private static string PathOf(Component component)
    {
        if (component == null) return "MISSING";
        Transform item = component.transform;
        string path = item.name;
        while (item.parent != null) { item = item.parent; path = item.name + "/" + path; }
        return path;
    }
}

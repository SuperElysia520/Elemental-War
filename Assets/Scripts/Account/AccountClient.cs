using System;
using System.Collections;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Passwords are never persisted by the game; the self-hosted backend owns player profiles.</summary>
public sealed partial class AccountClient : MonoBehaviour
{
    internal static Func<string, string, string, string, Task<(long status, string response, string error)>> OfflineRequestHandler;

    public static AccountClient Instance { get; private set; }
    public bool HasSession => !string.IsNullOrEmpty(AccessToken) && DateTimeOffset.UtcNow.ToUnixTimeSeconds() < expiresAtUnixSeconds;
    public bool IsAuthenticated => HasSession && Profile != null;
    public string AccountId { get; private set; } = "";
    public int PublicUid => HasSession && Profile != null ? Profile.uid : 0;
    public string DisplayUid => HasSession ? AccountUid.Format(PublicUid, AccountId) : "";
    public string Username { get; private set; } = "";
    public bool IsBusy { get; private set; }
    public string AccessToken { get; private set; } = "";
    public string LastError { get; private set; } = "";
    public PlayerProfileData Profile { get; private set; }
    public event Action StateChanged;
    public event Action<PlayerProfileData> ProfileChanged;
    private long expiresAtUnixSeconds;

    [Serializable] private class Credentials { public string username; public string password; }
    [Serializable] private class RegistrationCheckRequest { public string username; }
    [Serializable] private class RegistrationCheckResponse { public bool registered; }
    [Serializable] private class RegistrationResponse { public string username; }
    [Serializable] private class AuthResponse { public string accessToken; public long expiresAtUnixSeconds; public PlayerProfileData profile; }
    [Serializable] private class ErrorResponse { public string code; public string message; }
    [Serializable] private class SaveRequest { public int revision; public CharacterAppearanceData appearance; public PvpLoadoutData loadout; }
    [Serializable] private class SavePersonalRequest { public int revision; public PersonalProfileData personal; }
    [Serializable] private class TicketResponse { public string ticket; public long expiresAtUnixSeconds; }
    [Serializable] private class TicketRequest { public string ticket; }
    [Serializable] private class AvatarRequest { public byte avatarId; }
    [Serializable] private class Reservation { public string matchId; }
    [Serializable] private class MatchEvent { public string matchId; public int serverPort; public string @event; }

    private sealed class PinnedCertificateHandler : CertificateHandler
    {
        private readonly string expectedSha256;
        public PinnedCertificateHandler(string expectedSha256) => this.expectedSha256 = expectedSha256;
        protected override bool ValidateCertificate(byte[] certificateData)
        {
            if (certificateData == null || certificateData.Length == 0 || string.IsNullOrEmpty(expectedSha256)) return false;
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(certificateData);
                if (hash.Length * 2 != expectedSha256.Length) return false;
                const string hex = "0123456789ABCDEF";
                for (int i = 0; i < hash.Length; i++)
                {
                    if (char.ToUpperInvariant(expectedSha256[i * 2]) != hex[hash[i] >> 4] ||
                        char.ToUpperInvariant(expectedSha256[i * 2 + 1]) != hex[hash[i] & 0xF])
                        return false;
                }
                return true;
            }
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; OfflineRequestHandler = null; }

    public static AccountClient EnsureInstance()
    {
        if (Instance == null)
        {
            Instance = FindObjectOfType<AccountClient>();
            if (Instance == null) Instance = new GameObject("AccountClient").AddComponent<AccountClient>();
        }
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        AccessToken = "";
        Profile = null;
    }

    public void Register(string username, string password, Action<bool, string> completed = null)
        => Authenticate("register", username, password, completed);

    public void Login(string username, string password, Action<bool, string> completed = null)
        => Authenticate("login", username, password, completed);

    /// <summary>Establish identity first; Login's loading panel then requests the profile before entering GameLobby.</summary>
    public void LoginSession(string username, string password, Action<bool, string> completed = null)
        => Authenticate("login", username, password, completed, false);

    public void CheckRegistration(string username, Action<bool, bool, string> completed)
    {
        if (!Begin((ok, error) => { if (!ok) completed?.Invoke(false, false, error); })) return;
        StartCoroutine(ClientRequest("POST", "/api/auth/check-registration",
            JsonUtility.ToJson(new RegistrationCheckRequest { username = username }), "", (body, status, error) =>
        {
            bool registered = false;
            if (error == "")
            {
                if (!TryParse(body, out RegistrationCheckResponse response) || !body.Contains("\"registered\""))
                    error = "账号服务返回的注册状态不完整。";
                else registered = response.registered;
            }
            Finish(error, null);
            completed?.Invoke(error == "", registered, error);
        }));
    }

    /// <summary>Registration alone never creates a client session or applies user data.</summary>
    public void RegisterAccount(string username, string password, Action<bool, string> completed = null)
    {
        if (!Begin(completed)) return;
        StartCoroutine(ClientRequest("POST", "/api/auth/register-account",
            JsonUtility.ToJson(new Credentials { username = username, password = password }), "", (body, status, error) =>
        {
            if (error == "" && (!TryParse(body, out RegistrationResponse response) || string.IsNullOrEmpty(response.username)))
                error = "账号服务返回的注册结果不完整。";
            Finish(error, completed);
        }));
    }

    private void Authenticate(string operation, string username, string password, Action<bool, string> completed, bool applyProfile = true)
    {
        if (!Begin(completed)) return;
        var payload = JsonUtility.ToJson(new Credentials { username = username, password = password });
        StartCoroutine(ClientRequest("POST", "/api/auth/" + operation, payload, "", (body, status, error) =>
        {
            if (error == "")
            {
                if (!TryParse(body, out AuthResponse response) || response.profile == null || string.IsNullOrEmpty(response.profile.accountId)
                    || string.IsNullOrEmpty(response.profile.username) || string.IsNullOrEmpty(response.accessToken)
                    || response.expiresAtUnixSeconds <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                    error = "账号服务返回的数据不完整。";
                else
                {
                    AccessToken = response.accessToken;
                    expiresAtUnixSeconds = response.expiresAtUnixSeconds;
                    AccountId = response.profile.accountId;
                    Username = response.profile.username;
                    Profile = applyProfile ? response.profile : null;
                    ProfileChanged?.Invoke(Profile);
                }
            }
            Finish(error, completed);
        }));
    }

    public void RefreshProfile(Action<bool, string> completed = null)
    {
        if (!HasSession) { RejectMissingSession(completed); return; }
        if (!Begin(completed)) return;
        StartCoroutine(ClientRequest("GET", "/api/profile", null, AccessToken, (body, status, error) =>
        {
            ApplyProfileResponse(body, status, ref error);
            Finish(error, completed);
        }));
    }

    public void SaveProfile(CharacterAppearanceData appearance, PvpLoadoutData loadout, Action<bool, string> completed = null)
    {
        if (!BeginAuthenticated(completed)) return;
        var payload = JsonUtility.ToJson(new SaveRequest { revision = Profile.revision, appearance = appearance.Sanitized(), loadout = loadout.Sanitized() });
        StartCoroutine(ClientRequest("PUT", "/api/profile", payload, AccessToken, (body, status, error) =>
        {
            ApplyProfileResponse(body, status, ref error);
            Finish(error, completed);
        }));
    }

    public void SavePersonalProfile(PersonalProfileData personal, Action<bool, string> completed = null)
    {
        if (!IsAuthenticated) { RejectMissingSession(completed); return; }
        if (!PersonalProfileData.IsValid(personal))
        {
            LastError = "个人资料无效，签名最多80字，请勿输入控制字符或尖括号。";
            StateChanged?.Invoke();
            completed?.Invoke(false, LastError);
            return;
        }
        if (personal.displayName != (Profile.personal?.displayName ?? "") && !DisplayNameRules.IsValid(personal.displayName))
        {
            LastError = DisplayNameRules.Error;
            StateChanged?.Invoke();
            completed?.Invoke(false, LastError);
            return;
        }
        if (!BeginAuthenticated(completed)) return;
        var snapshot = new PersonalProfileData { displayName = personal.displayName, gender = personal.gender, signature = personal.signature };
        var payload = JsonUtility.ToJson(new SavePersonalRequest { revision = Profile.personalRevision, personal = snapshot });
        StartCoroutine(ClientRequest("PUT", "/api/profile/personal", payload, AccessToken, (body, status, error) =>
        {
            ApplyProfileResponse(body, status, ref error);
            Finish(error, completed);
        }));
    }

    public void Logout(Action<bool, string> completed = null)
    {
        if (!Begin(completed)) return;
        var token = AccessToken;
        ClearSession();
        if (string.IsNullOrEmpty(token)) { Finish("", completed); return; }
        StartCoroutine(ClientRequest("POST", "/api/auth/logout", null, token, (body, status, error) =>
        {
            // A revoked/expired session is already logged out. Network failures remain visible.
            Finish(status == 401 ? "" : error, completed);
        }));
    }

    public void RequestGameTicket(Action<string, string> completed)
        => RequestGameTicketAt("/api/game-ticket", completed);

    public void RequestMatchedGameTicket(Action<string, string> completed)
        => RequestGameTicketAt("/api/party/ticket", completed);

    private void RequestGameTicketAt(string route, Action<string, string> completed)
    {
        if (!BeginAuthenticated((success, error) => { if (!success) completed?.Invoke(null, error); })) return;
        StartCoroutine(ClientRequest("POST", route, null, AccessToken, (body, status, error) =>
        {
            string ticket = null;
            if (error == "")
            {
                if (!TryParse(body, out TicketResponse response) || string.IsNullOrEmpty(response.ticket)) error = "无法获取入场凭证。";
                else ticket = response.ticket;
            }
            if (status == 401) ClearSession();
            Finish(error, null);
            completed?.Invoke(ticket, error);
        }));
    }

    public void SaveAvatar(byte avatarId, Action<bool, string> completed = null)
    {
        if (!BeginAuthenticated(completed)) return;
        StartCoroutine(ClientRequest("PUT", "/api/profile/avatar", JsonUtility.ToJson(new AvatarRequest { avatarId = avatarId }), AccessToken,
            (body, status, error) => { ApplyProfileResponse(body, status, ref error); Finish(error, completed); }));
    }

    /// <summary>Party polling uses the same validated endpoint and session without marking profile editing busy.</summary>
    public IEnumerator PartyRequest(string method, string route, string body, Action<string, long, string> completed)
    {
        if (!IsAuthenticated) { completed("", 401, "请先登录账号。"); yield break; }
        yield return ClientRequest(method, route, body, AccessToken, (response, status, error) =>
        { if (status == 401) ClearSession(); completed(response, status, error); });
    }

    public static IEnumerator ReadSlotReservation(int port, Action<string, string> completed)
    {
        if (!AccountServiceSettings.TryGetEndpoint(true, out var endpoint, out var timeout, out var configurationError))
        { completed(null, configurationError); yield break; }
        yield return Send(endpoint, timeout, "GET", "/api/matches/server/" + port, null, "", (body, status, error) =>
        {
            Reservation reservation = null;
            if (error == "" && !TryParse(body, out reservation)) error = "无法确认服务器预约状态。";
            completed(error == "" ? reservation.matchId : null, error);
        });
    }

    public static IEnumerator SendMatchServerEvent(string matchId, int port, string eventName, Action<string> completed)
    {
        if (!AccountServiceSettings.TryGetEndpoint(true, out var endpoint, out var timeout, out var configurationError))
        { completed(configurationError); yield break; }
        yield return Send(endpoint, timeout, "POST", "/api/matches/server",
            JsonUtility.ToJson(new MatchEvent { matchId = matchId, serverPort = port, @event = eventName }), "",
            (body, status, error) => completed(error));
    }

    public static IEnumerator SendCareerResult(CareerMatchResultData result, Action<string> completed)
    {
        if (!AccountServiceSettings.TryGetEndpoint(true, out var endpoint, out var timeout, out var error))
        { completed(error); yield break; }
        yield return Send(endpoint, timeout, "POST", "/api/matches/career", JsonUtility.ToJson(result), "",
            (body, status, failure) => completed(failure));
    }

    public static IEnumerator ValidateServerSession(string token, Action<PlayerProfileData, string> completed)
        => ServerRequest("/api/auth/validate", null, token, completed);

    public static IEnumerator RedeemServerTicket(string ticket, Action<PlayerProfileData, string> completed)
        => ServerRequest("/api/game-ticket/redeem", JsonUtility.ToJson(new TicketRequest { ticket = ticket }), "", completed);

    private static IEnumerator ServerRequest(string route, string body, string token, Action<PlayerProfileData, string> completed)
    {
        if (!AccountServiceSettings.TryGetEndpoint(true, out var endpoint, out var timeout, out var configurationError))
        { completed?.Invoke(null, configurationError); yield break; }
        yield return Send(endpoint, timeout, "POST", route, body, token, (response, status, error) =>
        {
            PlayerProfileData profile = null;
            if (error == "" && (!TryParse(response, out profile) || string.IsNullOrEmpty(profile.accountId)))
                error = "账号验证返回的数据不完整。";
            completed?.Invoke(error == "" ? profile : null, error);
        });
    }

    private IEnumerator ClientRequest(string method, string route, string body, string token, Action<string, long, string> completed)
    {
        if (OfflineRequestHandler != null)
        {
            Task<(long status, string response, string error)> task;
            try { task = OfflineRequestHandler(method, route, body, token); }
            catch (Exception ex) { completed("", 0, ex.Message); yield break; }
            while (!task.IsCompleted) yield return null;
            if (task.IsFaulted)
            {
                var ex = task.Exception?.InnerException ?? task.Exception;
                completed("", 0, ex != null ? ex.Message : "请求失败。");
                yield break;
            }
            var res = task.GetAwaiter().GetResult();
            completed(res.response ?? "", res.status, res.error ?? "");
            yield break;
        }
        if (!AccountServiceSettings.TryGetEndpoint(false, out var endpoint, out var timeout, out var error))
        { completed("", 0, error); yield break; }
        yield return Send(endpoint, timeout, method, route, body, token, completed);
    }

    private static IEnumerator Send(string endpoint, int timeout, string method, string route, string body, string token, Action<string, long, string> completed)
    {
        string pin = "";
        if (endpoint.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (!AccountServiceSettings.TryGetCertificatePin(out pin, out var pinError))
            { completed("", 0, pinError); yield break; }
        }
        using (var request = new UnityWebRequest(endpoint + route, method))
        {
            request.downloadHandler = new DownloadHandlerBuffer();
            request.timeout = timeout;
            request.redirectLimit = 0;
            if (!string.IsNullOrEmpty(pin))
            {
                request.certificateHandler = new PinnedCertificateHandler(pin);
                request.disposeCertificateHandlerOnDispose = true;
            }
            request.SetRequestHeader("Accept", "application/json");
            if (!string.IsNullOrEmpty(token)) request.SetRequestHeader("Authorization", "Bearer " + token);
            if (body != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            UnityWebRequestAsyncOperation operation = null;
            string startupError = null;
            try { operation = request.SendWebRequest(); }
            catch (InvalidOperationException)
            {
                startupError = "无法发起账号请求，请检查服务地址、HTTPS 证书和开发环境网络设置。";
            }
            if (startupError != null) { completed("", 0, startupError); yield break; }
            yield return operation;
            string error = "";
            string response = request.downloadHandler.text;
            if (request.result != UnityWebRequest.Result.Success)
            {
                if (TryParse(response, out ErrorResponse result) && !string.IsNullOrEmpty(result.message)) error = result.message;
                else error = request.responseCode == 0 ? "无法连接账号服务，请检查网络或服务地址。" : "账号请求失败（" + request.responseCode + "）。";
            }
            completed(response, request.responseCode, error);
        }
    }

    private bool Begin(Action<bool, string> completed)
    {
        if (IsBusy) { completed?.Invoke(false, "账号请求正在处理中，请稍候。"); return false; }
        IsBusy = true;
        LastError = "";
        StateChanged?.Invoke();
        return true;
    }

    private bool BeginAuthenticated(Action<bool, string> completed)
    {
        if (!IsAuthenticated)
        {
            RejectMissingSession(completed);
            return false;
        }
        return Begin(completed);
    }

    private void RejectMissingSession(Action<bool, string> completed)
    {
        LastError = "请先登录账号并载入用户数据。";
        StateChanged?.Invoke();
        completed?.Invoke(false, LastError);
    }

    private void ApplyProfileResponse(string body, long status, ref string error)
    {
        if (status == 401) ClearSession();
        if (error != "") return;
        if (!TryParse(body, out PlayerProfileData profile) || string.IsNullOrEmpty(profile.accountId))
        { error = "档案数据不完整，未应用更改。"; return; }
        if (profile.accountId != AccountId)
        { error = "档案与当前登录账号不一致，未应用更改。"; return; }
        Profile = profile;
        ProfileChanged?.Invoke(Profile);
    }

    private void ClearSession()
    {
        AccessToken = "";
        expiresAtUnixSeconds = 0;
        Profile = null;
        AccountId = Username = "";
        ProfileChanged?.Invoke(null);
    }

    private void Finish(string error, Action<bool, string> completed)
    {
        IsBusy = false;
        LastError = error;
        StateChanged?.Invoke();
        completed?.Invoke(string.IsNullOrEmpty(error), error);
    }

    private static bool TryParse<T>(string json, out T value) where T : class
    {
        value = null;
        if (string.IsNullOrEmpty(json)) return false;
        try { value = JsonUtility.FromJson<T>(json); return value != null; }
        catch (ArgumentException) { return false; }
    }
}

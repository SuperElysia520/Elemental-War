using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Fps.AccountService;

/// <summary>Single service process, durable atomic snapshots. The exclusive lock forbids two writers.</summary>
public sealed partial class AccountStore : IDisposable
{
    public const int FirstUid = 111100001;
    public const int LastUid = 999999999;
    private sealed record CareerReceipt(string Fingerprint, CareerMatchResult Result, DateTimeOffset RecordedAtUtc);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly object gate = new();
    private readonly string path;
    private readonly string careerDirectory;
    private readonly FileStream processLock;
    private readonly TimeSpan lifetime;
    private readonly PasswordHasher<string> passwords = new(Options.Create(new PasswordHasherOptions
    {
        CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
        IterationCount = 210_000
    }));
    private readonly string dummyHash;
    private Dictionary<string, Account> accounts;
    private int nextUid;
    private readonly Dictionary<string, (string SessionHash, DateTimeOffset Expires, MatchAdmission? Match, RoomAccess? RoomAccess)> tickets = new(StringComparer.Ordinal);

    public AccountStore(IConfiguration configuration, IWebHostEnvironment environment)
    {
        path = Path.GetFullPath(configuration["AccountStorePath"] ?? "data/accounts.json", environment.ContentRootPath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        careerDirectory = Path.Combine(Path.GetDirectoryName(path)!, "career-results-local");
        Directory.CreateDirectory(careerDirectory);
        processLock = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var minutes = configuration.GetValue("SessionLifetimeMinutes", 720d);
        if (minutes <= 0 || minutes > 10_080) throw new InvalidOperationException("SessionLifetimeMinutes must be in (0, 10080].");
        lifetime = TimeSpan.FromMinutes(minutes);
        dummyHash = passwords.HashPassword("dummy", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        if (File.Exists(path))
        {
            var data = JsonSerializer.Deserialize<Database>(File.ReadAllText(path), Json)
                ?? throw new InvalidDataException("Account database is empty; refusing to overwrite it.");
            if (data.FormatVersion != 1 || data.Accounts == null)
                throw new InvalidDataException("Unsupported account database format; refusing to overwrite it.");
            var nonZeroUids = data.Accounts.Where(a => a?.Profile != null && a.Profile.Uid != 0).Select(a => a.Profile.Uid).ToArray();
            if (nonZeroUids.Distinct().Count() != nonZeroUids.Length ||
                data.Accounts.Any(a => a == null || !Guid.TryParseExact(a.Id, "N", out _) || a.Username == null
                || !UsernamePattern().IsMatch(a.Username) || string.IsNullOrEmpty(a.PasswordHash)
                || a.Profile == null || a.Profile.AccountId != a.Id || a.Profile.Username != a.Username
                || (a.Profile.Uid != 0 && (a.Profile.Uid < FirstUid || a.Profile.Uid > LastUid))
                || a.Profile.Revision < 0 || a.Profile.PersonalRevision < 0
                || (a.Profile.Personal != null && !a.Profile.Personal.IsValid)
                || (a.Profile.Career != null && !a.Profile.Career.IsValid)
                || a.Profile.Appearance == null || !a.Profile.Appearance.IsValid
                || a.Profile.Loadout == null || !a.Profile.Loadout.IsValid || a.Sessions == null
                || a.Sessions.Any(s => s == null || s.TokenHash == null || s.TokenHash.Length != 64)))
                throw new InvalidDataException("Account database contains invalid records; refusing to overwrite it.");
            accounts = data.Accounts.ToDictionary(a => a.Username.ToUpperInvariant(), StringComparer.Ordinal);
            nextUid = nonZeroUids.Length == 0 ? FirstUid : checked(nonZeroUids.Max() + 1);
        }
        else
        {
            accounts = new(StringComparer.Ordinal);
            nextUid = FirstUid;
        }
    }

    public AuthResponse Register(Credentials credentials)
    {
        Account account = CreateRegistrationAccount(credentials, out string key);
        lock (gate)
        {
            if (accounts.ContainsKey(key)) throw new ApiException(409, "username_taken", "用户名已被使用。");
            int uid = AllocateUidLocked();
            account = account with { Profile = account.Profile with { Uid = uid, Career = new CareerSummary() } };
            return IssueSession(key, account);
        }
    }

    // Login scene registration creates an account without logging in or returning its profile.
    public RegistrationResponse RegisterAccount(Credentials credentials)
    {
        Account account = CreateRegistrationAccount(credentials, out string key);
        lock (gate)
        {
            if (accounts.ContainsKey(key)) throw new ApiException(409, "username_taken", "用户名已被使用。");
            int uid = AllocateUidLocked();
            account = account with { Profile = account.Profile with { Uid = uid, Career = new CareerSummary() } };
            Persist(key, account);
            return new RegistrationResponse(account.Username);
        }
    }

    private int AllocateUidLocked()
    {
        if (nextUid > LastUid) throw new ApiException(503, "uid_exhausted", "账号数字 UID 已分配完毕。");
        return nextUid++;
    }

    public RegistrationCheckResponse CheckRegistration(RegistrationCheckRequest request)
    {
        string username = request.Username?.Trim() ?? "";
        if (!UsernamePattern().IsMatch(username))
            throw new ApiException(400, "invalid_username", "用户名需为 3–24 位字母、数字或下划线。");
        lock (gate) return new RegistrationCheckResponse(accounts.ContainsKey(username.ToUpperInvariant()));
    }

    private Account CreateRegistrationAccount(Credentials credentials, out string key)
    {
        var (username, password) = ValidateCredentials(credentials, registering: true);
        key = username.ToUpperInvariant();
        // Expensive password hashing happens outside the shared storage lock.
        var hash = passwords.HashPassword(username, password);
        var id = Guid.NewGuid().ToString("N");
        return new Account(id, username, hash,
            new Profile(id, username, 0, new Appearance(), new Loadout()), []);
    }

    public AuthResponse Login(Credentials credentials)
    {
        var (username, password) = ValidateCredentials(credentials, registering: false);
        var key = username.ToUpperInvariant();
        Account? account;
        lock (gate) accounts.TryGetValue(key, out account);
        var result = passwords.VerifyHashedPassword(username, account?.PasswordHash ?? dummyHash, password);
        if (account == null || result == PasswordVerificationResult.Failed)
            throw new ApiException(401, "invalid_credentials", "用户名或密码不正确。");
        var rehashed = result == PasswordVerificationResult.SuccessRehashNeeded ? passwords.HashPassword(username, password) : null;
        lock (gate)
        {
            account = accounts[key];
            if (rehashed != null) account = account with { PasswordHash = rehashed };
            return IssueSession(key, account);
        }
    }

    public Profile GetProfile(string token)
    {
        lock (gate) return Resolve(token).account.Profile;
    }

    public Profile GetStoredProfile(string accountId)
    {
        lock (gate) return accounts.Values.Single(a => a.Id == accountId).Profile;
    }

    public Profile SaveProfile(string token, SaveProfileRequest request)
    {
        lock (gate)
        {
            var (key, account) = Resolve(token);
            if (request.Appearance == null || !request.Appearance.IsValid || request.Loadout == null || !request.Loadout.IsValid)
                throw new ApiException(400, "invalid_profile", "外观或枪械配装包含无效选项。");
            if (request.Revision != account.Profile.Revision)
                throw new ApiException(409, "profile_conflict", "档案已在其他设备更新，请重新加载后再保存。");
            var profile = account.Profile with
            {
                Revision = checked(account.Profile.Revision + 1), Appearance = request.Appearance, Loadout = request.Loadout
            };
            Persist(key, account with { Profile = profile });
            return profile;
        }
    }

    /// <summary>退出接口调用时撤销当前会话。最后一个有效会话退出后，返回需要下线的账号 ID。</summary>
    public string? Logout(string token)
    {
        lock (gate)
        {
            var (key, account) = Resolve(token);
            var hash = HashToken(token);
            var sessions = account.Sessions.Where(s => s.TokenHash != hash).ToList();
            Persist(key, account with { Sessions = sessions });
            return sessions.Any(s => s.ExpiresAt > DateTimeOffset.UtcNow) ? null : account.Id;
        }
    }

    public Profile SaveAvatar(string token, byte avatarId)
    {
        if (avatarId >= 32) throw new ApiException(400, "invalid_avatar", "头像选项无效。");
        lock (gate)
        {
            var (key, account) = Resolve(token);
            var profile = account.Profile with { AvatarId = avatarId, Revision = checked(account.Profile.Revision + 1) };
            Persist(key, account with { Profile = profile });
            return profile;
        }
    }

    public Profile SavePersonalProfile(string token, SavePersonalProfileRequest request)
    {
        if (request?.Personal == null || !request.Personal.IsValid)
            throw new ApiException(400, "invalid_personal_profile", "个人资料无效，签名最多80字，请勿输入控制字符或尖括号。");
        lock (gate)
        {
            var (key, account) = Resolve(token);
            string currentName = account.Profile.Personal?.DisplayName ?? "";
            if (request.Personal.DisplayName != currentName && !DisplayNameValidator.IsValid(request.Personal.DisplayName))
                throw new ApiException(400, "invalid_display_name", "请输入中文、英文字母或数字组成的名称；汉字计2，字母和数字计1，总计1–12。");
            if (request.Revision != account.Profile.PersonalRevision)
                throw new ApiException(409, "profile_conflict", "个人资料已在其他设备更新，请重新加载后再保存。");
            var profile = account.Profile with
            {
                Personal = request.Personal,
                PersonalRevision = checked(account.Profile.PersonalRevision + 1)
            };
            Persist(key, account with { Profile = profile });
            return profile;
        }
    }

    public void RecordCareerMatch(CareerMatchResult result, PartyStore parties)
    {
        if (result == null || !Guid.TryParseExact(result.MatchId, "N", out _) ||
            result.ServerPort < parties.StartPort || result.ServerPort >= parties.StartPort + parties.ServerCount ||
            result.WinnerTeam is not (1 or 2) || result.Players == null || result.Players.Length is < 2 or > 10 ||
            result.Players.Any(p => p == null || !Guid.TryParseExact(p.AccountId, "N", out _) || p.Team is not (1 or 2) ||
                p.Kills is < 0 or > 100000 || p.Deaths is < 0 or > 100000 || p.HeadshotKills < 0 || p.HeadshotKills > p.Kills) ||
            result.Players.Select(p => p.AccountId).Distinct(StringComparer.Ordinal).Count() != result.Players.Length ||
            result.Players.Count(p => p.Team == 1) is < 1 or > 5 || result.Players.Count(p => p.Team == 2) is < 1 or > 5 ||
            result.Players.Sum(p => p.Kills) != result.Players.Sum(p => p.Deaths))
            throw new ApiException(400, "invalid_result", "专服对局结算数据无效。");

        string fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(result, Json)));
        lock (gate)
        {
            string receiptPath = Path.Combine(careerDirectory, result.MatchId + ".json");
            if (File.Exists(receiptPath))
            {
                var existing = JsonSerializer.Deserialize<CareerReceipt>(File.ReadAllText(receiptPath), Json);
                if (existing?.Fingerprint != fingerprint)
                    throw new ApiException(409, "result_conflict", "该对局已提交不同的结算结果。");
                return;
            }

            var keyById = accounts.ToDictionary(kv => kv.Value.Id, kv => kv.Key, StringComparer.Ordinal);
            if (result.Players.Any(p => !keyById.ContainsKey(p.AccountId)))
                throw new ApiException(400, "unknown_account", "结算包含不存在的账号。");

            var next = new Dictionary<string, Account>(accounts, StringComparer.Ordinal);
            foreach (var player in result.Players)
            {
                string key = keyById[player.AccountId];
                Account acc = next[key];
                CareerSummary current = acc.Profile.Career ?? new CareerSummary();
                CareerSummary updated = new(
                    checked(current.Matches + 1),
                    checked(current.Wins + (player.Team == result.WinnerTeam ? 1 : 0)),
                    checked(current.Kills + player.Kills),
                    checked(current.Deaths + player.Deaths),
                    checked(current.HeadshotKills + player.HeadshotKills));
                next[key] = acc with { Profile = acc.Profile with { Career = updated } };
            }

            PersistAll(next);
            byte[] receiptBytes = JsonSerializer.SerializeToUtf8Bytes(new CareerReceipt(fingerprint, result, DateTimeOffset.UtcNow), Json);
            string pendingReceipt = receiptPath + ".pending";
            using (var stream = new FileStream(pendingReceipt, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(receiptBytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(pendingReceipt, receiptPath, overwrite: true);
        }
    }

    public GameTicketResponse CreateGameTicket(string token, MatchAdmission? match = null, RoomAccess? roomAccess = null)
    {
        lock (gate)
        {
            Resolve(token);
            var hash = HashToken(token);
            var now = DateTimeOffset.UtcNow;
            // Bound memory and revoke earlier join attempts for this login before creating a new one.
            foreach (var key in tickets.Where(t => t.Value.Expires <= now || t.Value.SessionHash == hash).Select(t => t.Key).ToArray())
                tickets.Remove(key);
            var ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var expires = now.AddSeconds(60);
            tickets.Add(HashToken(ticket), (hash, expires, match, roomAccess));
            return new GameTicketResponse(ticket, expires.ToUnixTimeSeconds());
        }
    }

    public Profile RedeemGameTicket(string? ticket)
    {
        lock (gate)
        {
            if (ticket == null || ticket.Length != 64 || !tickets.Remove(HashToken(ticket), out var entry)
                || entry.Expires <= DateTimeOffset.UtcNow)
                throw new ApiException(401, "invalid_ticket", "入场凭证已失效，请重新加入房间。");
            return ResolveHash(entry.SessionHash).account.Profile with { Match = entry.Match, RoomAccess = entry.RoomAccess };
        }
    }

    private AuthResponse IssueSession(string key, Account account)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var now = DateTimeOffset.UtcNow;
        var expires = now + lifetime;
        var sessions = account.Sessions.Where(s => s.ExpiresAt > now)
            .OrderByDescending(s => s.CreatedAt).Take(4).ToList();
        sessions.Add(new Session(HashToken(token), expires, now));
        Persist(key, account with { Sessions = sessions });
        return new AuthResponse(token, expires.ToUnixTimeSeconds(), account.Profile);
    }

    private (string key, Account account) Resolve(string token)
    {
        if (token.Length != 64 || token.Any(c => !Uri.IsHexDigit(c)))
            throw new ApiException(401, "session_expired", "登录已失效，请重新登录。");
        return ResolveHash(HashToken(token));
    }

    private (string key, Account account) ResolveHash(string hash)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var entry in accounts)
            if (entry.Value.Sessions.Any(s => s.ExpiresAt > now && s.TokenHash == hash))
                return (entry.Key, entry.Value);
        throw new ApiException(401, "session_expired", "登录已失效，请重新登录。");
    }

    private void Persist(string key, Account account) =>
        PersistAll(new Dictionary<string, Account>(accounts, StringComparer.Ordinal) { [key] = account });

    private void PersistAll(Dictionary<string, Account> next)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Database(1, next.Values.ToList()), Json);
        // Same-directory rename prevents partial snapshots. Memory changes only after successful disk replacement.
        var temporary = path + ".pending";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temporary, path, overwrite: true);
        accounts = next;
    }

    private static (string username, string password) ValidateCredentials(Credentials credentials, bool registering)
    {
        var username = credentials.Username?.Trim() ?? "";
        var password = credentials.Password ?? "";
        if (!UsernamePattern().IsMatch(username))
            throw new ApiException(400, "invalid_username", "用户名需为 3–24 位字母、数字或下划线。");
        if (password.Length < (registering ? 10 : 1) || password.Length > 128)
            throw new ApiException(400, "invalid_password", "密码需为 10–128 个字符。");
        return (username, password);
    }

    [GeneratedRegex("^[a-zA-Z0-9_]{3,24}$", RegexOptions.CultureInvariant)]
    private static partial Regex UsernamePattern();
    private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    public void Dispose() => processLock.Dispose();
}

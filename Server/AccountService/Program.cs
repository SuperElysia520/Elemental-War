using System.Net;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Fps.AccountService;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);
var pinnedHttps = builder.Configuration.GetSection("PinnedHttps").Get<PinnedHttpsOptions>() ?? new();
SelfHostedTls? selfHostedTls = null;
if (!string.IsNullOrWhiteSpace(pinnedHttps.PublicIp) || pinnedHttps.Port != 0)
{
    selfHostedTls = new SelfHostedTls(pinnedHttps, builder.Configuration, builder.Environment, TimeProvider.System);
    builder.Services.AddSingleton(selfHostedTls);
    builder.WebHost.ConfigureKestrel(k =>
    {
        k.Listen(IPAddress.Loopback, pinnedHttps.LoopbackPort);
        k.ListenAnyIP(selfHostedTls.Port, endpoint => endpoint.UseHttps(selfHostedTls.Certificate));
    });
}
// Console capture works under a low-privilege service account without Windows Event Log permissions.
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(options => options.SingleLine = true);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 8192);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
builder.Services.AddSingleton<AccountStore>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PartyStore>();
builder.Services.AddSingleton<SocialStore>();
builder.Services.AddHostedService<PartyMatchmaker>();

var trustedProxies = builder.Configuration.GetSection("TrustedProxyAddresses").Get<string[]>() ?? [];
if (trustedProxies.Length > 0)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        foreach (var address in trustedProxies) options.KnownProxies.Add(IPAddress.Parse(address));
    });
}
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new ApiError("rate_limited", "请求过于频繁，请稍后再试。"), token);
    };
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter($"{context.Connection.LocalPort}/{context.Connection.RemoteIpAddress}",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 180, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("credentials", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("registration-check", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var app = builder.Build();
// Fail startup if the durable store is corrupt or another process owns it.
_ = app.Services.GetRequiredService<AccountStore>();
if (trustedProxies.Length > 0) app.UseForwardedHeaders();
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    bool loopback = context.Connection.RemoteIpAddress != null && IPAddress.IsLoopback(context.Connection.RemoteIpAddress);
    bool serverEndpoint = context.Request.Path.StartsWithSegments("/api/matches");
    if (serverEndpoint && !loopback)
    {
        context.Response.StatusCode = 403;
        await context.Response.WriteAsJsonAsync(new ApiError("local_server_only", "此接口仅供同机游戏服务器使用。"));
        return;
    }
    bool localServerEndpoint = loopback && (context.Request.Path == "/api/game-ticket/redeem" || context.Request.Path == "/api/auth/validate" || serverEndpoint);
    bool localHealth = loopback && HttpMethods.IsGet(context.Request.Method) && context.Request.Path == "/health";
    if (!context.Request.IsHttps && !(app.Environment.IsDevelopment() && loopback) && !localServerEndpoint && !localHealth)
    {
        context.Response.StatusCode = 400;
        await context.Response.WriteAsJsonAsync(new ApiError("https_required", "账号服务要求 HTTPS 连接。"));
        return;
    }
    try { await next(context); }
    catch (ApiException exception)
    {
        context.Response.StatusCode = exception.StatusCode;
        await context.Response.WriteAsJsonAsync(new ApiError(exception.Code, exception.Message));
    }
    catch (BadHttpRequestException)
    {
        context.Response.StatusCode = 400;
        await context.Response.WriteAsJsonAsync(new ApiError("invalid_request", "请求格式不正确。"));
    }
    catch (Exception exception)
    {
        // Do not include request bodies, Authorization headers, or secrets in application logs.
        app.Logger.LogError("Account request failed: {ExceptionType}", exception.GetType().Name);
        context.Response.StatusCode = 500;
        await context.Response.WriteAsJsonAsync(new ApiError("server_error", "账号服务暂时无法保存或读取，请稍后重试。"));
    }
});
app.UseRateLimiter();
app.MapAccountHealthEndpoint();
app.MapPost("/api/social", (SocialRequest request, HttpContext context, AccountStore accounts, SocialStore social) =>
{
    var actor = accounts.GetProfile(ReadToken(context));
    string uid = actor.Uid > 0 ? actor.Uid.ToString("D9") : actor.AccountId;
    return social.Execute(actor, uid, request);
});
app.MapPost("/api/auth/register", (Credentials body, AccountStore store) => store.Register(body)).RequireRateLimiting("credentials");
app.MapPost("/api/auth/register-account", (Credentials body, AccountStore store) => store.RegisterAccount(body)).RequireRateLimiting("credentials");
app.MapPost("/api/auth/check-registration", (RegistrationCheckRequest body, AccountStore store) => store.CheckRegistration(body)).RequireRateLimiting("registration-check");
app.MapPost("/api/auth/login", (Credentials body, AccountStore store) => store.Login(body)).RequireRateLimiting("credentials");
app.MapPost("/api/auth/logout", (HttpContext context, AccountStore store, SocialStore social) =>
{
    string? offlineId = store.Logout(ReadToken(context));
    if (offlineId != null) social.MarkOffline(offlineId);
    return Results.NoContent();
});
app.MapPost("/api/auth/validate", (HttpContext context, AccountStore store) => store.GetProfile(ReadToken(context)));
app.MapPost("/api/game-ticket", (HttpContext context, AccountStore store) => store.CreateGameTicket(ReadToken(context)));
// Room passwords travel only through the account service, never through discovery or game RPCs.
app.MapPost("/api/custom-room/ticket", (RoomTicketRequest body, HttpContext context, AccountStore store, SocialStore social) =>
{
    string token = ReadToken(context);
    var actor = store.GetProfile(token);
    if (body.Code != 0 && body.Code is < 100000 or > 999999 ||
        body.Password is { Length: > 16 } || body.Password?.Any(c => !char.IsAsciiLetterOrDigit(c)) == true)
        throw new ApiException(400, "invalid_room", "请检查房间号及密码，密码仅支持 1 至 16 位字母或数字。");
    string? inviter = string.IsNullOrEmpty(body.Inviter) ? null : body.Inviter;
    if (inviter != null && !social.HasRoomInvitation(actor.AccountId, inviter, body.Code))
        throw new ApiException(409, "invite_expired", "自定义房间邀请已失效。");
    string? key = string.IsNullOrEmpty(body.Password) ? null :
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(body.Password)));
    return store.CreateGameTicket(token, roomAccess: new(body.Code, key, inviter));
});
app.MapPost("/api/game-ticket/redeem", (RedeemTicketRequest body, AccountStore store, PartyStore parties) =>
{
    Profile profile = store.RedeemGameTicket(body.Ticket);
    parties.ValidateAdmission(profile);
    return profile;
});
app.MapGet("/api/profile", (HttpContext context, AccountStore store) => store.GetProfile(ReadToken(context)));
app.MapPut("/api/profile", (SaveProfileRequest body, HttpContext context, AccountStore store) => store.SaveProfile(ReadToken(context), body));
app.MapPut("/api/profile/avatar", (SaveAvatarRequest body, HttpContext context, AccountStore store) => store.SaveAvatar(ReadToken(context), body.AvatarId));
app.MapPut("/api/profile/personal", (SavePersonalProfileRequest body, HttpContext context, AccountStore store) => store.SavePersonalProfile(ReadToken(context), body));
app.MapGet("/api/party", (HttpContext context, AccountStore accounts, PartyStore parties) => parties.Current(accounts.GetProfile(ReadToken(context))));
app.MapGet("/api/party/rooms", (HttpContext context, AccountStore accounts, PartyStore parties) => parties.List(accounts.GetProfile(ReadToken(context))));
app.MapPost("/api/party/create", async (HttpContext context, AccountStore accounts, PartyStore parties) =>
{
    Profile actor = accounts.GetProfile(ReadToken(context));
    CreatePartyRequest? options = null;
    if (context.Request.ContentLength is > 0 || context.Request.Headers.ContainsKey("Transfer-Encoding"))
    {
        using var reader = new StreamReader(context.Request.Body, System.Text.Encoding.UTF8, leaveOpen: true);
        string raw = await reader.ReadToEndAsync(context.RequestAborted);
        if (!string.IsNullOrWhiteSpace(raw))
        {
            try
            {
                options = System.Text.Json.JsonSerializer.Deserialize<CreatePartyRequest>(raw,
                    new System.Text.Json.JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true,
                        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
                    });
            }
            catch (System.Text.Json.JsonException) { throw new BadHttpRequestException("Invalid JSON."); }
        }
    }
    return parties.Create(actor, options);
});
app.MapPost("/api/party/join", (JoinPartyRequest body, HttpContext context, AccountStore accounts, PartyStore parties) => parties.Join(accounts.GetProfile(ReadToken(context)), body.PartyId, body.Password));
app.MapPost("/api/party/ready", (ReadyPartyRequest body, HttpContext context, AccountStore accounts, PartyStore parties) => parties.Ready(accounts.GetProfile(ReadToken(context)), body.Ready));
app.MapPost("/api/party/queue", (HttpContext context, AccountStore accounts, PartyStore parties) => parties.Queue(accounts.GetProfile(ReadToken(context))));
app.MapPost("/api/party/cancel", (HttpContext context, AccountStore accounts, PartyStore parties) => parties.CancelQueue(accounts.GetProfile(ReadToken(context))));
app.MapPost("/api/party/leave", (HttpContext context, AccountStore accounts, PartyStore parties) => parties.Leave(accounts.GetProfile(ReadToken(context))));
app.MapPost("/api/party/fail", (HttpContext context, AccountStore accounts, PartyStore parties) => parties.Fail(accounts.GetProfile(ReadToken(context))));
app.MapPost("/api/party/ticket", (HttpContext context, AccountStore accounts, PartyStore parties) =>
{
    string token = ReadToken(context);
    return accounts.CreateGameTicket(token, parties.Admission(accounts.GetProfile(token)));
});
app.MapGet("/api/matches/server/{port:int}", (int port, PartyStore parties) => parties.Reservation(port));
app.MapPost("/api/matches/server", (MatchServerEvent body, PartyStore parties) => { parties.ServerEvent(body); return Results.NoContent(); });
app.MapPost("/api/matches/career", (CareerMatchResult body, AccountStore accounts, PartyStore parties) => { accounts.RecordCareerMatch(body, parties); return Results.NoContent(); });
app.Run();

static string ReadToken(HttpContext context)
{
    var header = context.Request.Headers.Authorization.ToString();
    if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        throw new ApiException(401, "unauthorized", "请先登录账号。");
    return header[7..].Trim();
}

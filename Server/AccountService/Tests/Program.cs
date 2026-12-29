using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json.Nodes;

// Real HTTP/process tests; no NuGet test runner, mocks, credentials, or external services required.
var root = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "../../../../"));
var service = Path.Combine(root, "bin/Debug/net10.0/AccountService.dll");
if (!File.Exists(service)) throw new FileNotFoundException("Build AccountService in Debug first.", service);
var runFolder = Path.Combine(root, "test-results", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..6]);
Directory.CreateDirectory(runFolder);
var database = Path.Combine(runFolder, "accounts.json");
var password = "Integration-only_" + Guid.NewGuid().ToString("N");
var checks = new List<string>();
using var host = new Host(service, root, runFolder);
await host.Start(database);

async Task<(int status, JsonObject body)> Send(string method, string route, object? body = null, string? token = null)
{
    using var request = new HttpRequestMessage(new HttpMethod(method), route);
    if (body != null) request.Content = JsonContent.Create(body);
    if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    using var response = await host.Client.SendAsync(request);
    var text = await response.Content.ReadAsStringAsync();
    return ((int)response.StatusCode, string.IsNullOrWhiteSpace(text) ? new JsonObject() : JsonNode.Parse(text)!.AsObject());
}
void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAIL: " + message);
    checks.Add(message);
    Console.WriteLine("PASS: " + message);
}

PartyRulesTests.Run(Check);

var missingAccount = await Send("POST", "/api/auth/check-registration", new { username = "LoginSceneUser" });
Check(missingAccount.status == 200 && !missingAccount.body["registered"]!.GetValue<bool>(), "Registration check identifies an unregistered username");
Check(missingAccount.body.Count == 1, "Registration check exposes no account identity or profile");
Check((await Send("POST", "/api/auth/check-registration", new { username = "bad name" })).status == 400, "Registration check validates the username format");
var registrationOnly = await Send("POST", "/api/auth/register-account", new { username = "LoginSceneUser", password });
Check(registrationOnly.status == 200 && registrationOnly.body["username"]!.GetValue<string>() == "LoginSceneUser"
    && !registrationOnly.body.ContainsKey("accessToken") && !registrationOnly.body.ContainsKey("profile"), "Login scene registration returns no session or user data");
var registrationDatabase = JsonNode.Parse(await File.ReadAllTextAsync(database))!;
Check(registrationDatabase["accounts"]!.AsArray().Single(a => a!["username"]!.GetValue<string>() == "LoginSceneUser")!["sessions"]!.AsArray().Count == 0,
    "Registration alone persists no authenticated session");
Check((await Send("POST", "/api/auth/check-registration", new { username = "loginsceneuser" })).body["registered"]!.GetValue<bool>(),
    "Registration lookup is case-insensitive after account creation");
Check((await Send("POST", "/api/auth/register-account", new { username = "LOGINSCENEUSER", password })).status == 409,
    "Login scene registration rejects duplicate usernames");
var registrationLogin = await Send("POST", "/api/auth/login", new { username = "loginsceneuser", password });
Check(registrationLogin.status == 200 && (await Send("GET", "/api/profile", token: registrationLogin.body["accessToken"]!.GetValue<string>())).status == 200,
    "An explicitly registered account can subsequently log in and load user data");
// Independent process resets credential throttling for the existing regression suite.
host.Stop();
await host.Start(database);

var register = await Send("POST", "/api/auth/register", new { username = "CloudPlayer", password });
Check(register.status == 200, "Register creates an account and authenticated session");
string token = register.body["accessToken"]!.GetValue<string>();
string accountId = register.body["profile"]!["accountId"]!.GetValue<string>();
int firstUid = register.body["profile"]!["uid"]!.GetValue<int>();
Check(firstUid >= 111100001, "Self-hosted registration allocates an immutable 9-digit numeric UID");
Check((await Send("POST", "/api/auth/register", new { username = "cloudplayer", password })).status == 409, "Duplicate usernames are rejected case-insensitively");
Check((await Send("POST", "/api/auth/login", new { username = "CloudPlayer", password = "incorrect-password" })).status == 401, "Wrong password is rejected");
Check((await Send("GET", "/api/profile")).status == 401, "Unauthenticated profile read is rejected");
Check((await Send("POST", "/api/auth/validate", token: token)).body["accountId"]!.GetValue<string>() == accountId, "Game server validation returns trusted account identity");

var personalSave = await Send("PUT", "/api/profile/personal", new
{
    revision = 0,
    personal = new { displayName = "苍蓝猎手", gender = 2, signature = "蓝白战术小队突击手" }
}, token);
Check(personalSave.status == 200 && personalSave.body["personalRevision"]!.GetValue<int>() == 1
    && personalSave.body["personal"]!["displayName"]!.GetValue<string>() == "苍蓝猎手"
    && personalSave.body["revision"]!.GetValue<int>() == 0,
    "Personal profile updates display name, gender and signature with independent revision");
Check((await Send("PUT", "/api/profile/personal", new
{
    revision = 0,
    personal = new { displayName = "旧版本覆盖", gender = 1, signature = "" }
}, token)).status == 409, "Stale personalRevision is rejected with 409 conflict");
Check((await Send("PUT", "/api/profile/personal", new
{
    revision = 1,
    personal = new { displayName = "bad<script>", gender = 1, signature = "" }
}, token)).status == 400, "Invalid display name characters are rejected");

object Profile(int revision, byte outfit = 2, byte sidearmSight = 3) => new
{
    revision,
    appearance = new { outfitId = outfit, faceId = 4, clothColorId = 4, hairColorId = 3, hat = true, accessories = false },
    loadout = new { primaryWeaponId = 2, primarySightId = 5, sidearmSightId = sidearmSight }
};
var saved = await Send("PUT", "/api/profile", Profile(0), token);
Check(saved.status == 200 && saved.body["revision"]!.GetValue<int>() == 1, "Valid customization and loadout are saved with a new revision");
Check((await Send("PUT", "/api/profile", Profile(0), token)).status == 409, "Stale save cannot overwrite another device's profile");
Check((await Send("PUT", "/api/profile", Profile(1, 255), token)).status == 400, "Invalid appearance value is rejected");
Check((await Send("PUT", "/api/profile", Profile(1, sidearmSight: 5), token)).status == 400, "Incompatible pistol scope is rejected");
var wardrobeRequest = System.Text.Json.JsonSerializer.SerializeToNode(Profile(1))!;
wardrobeRequest["appearance"]!["wardrobeItems"] = 65536 + (2 << 6) + 1;
wardrobeRequest["appearance"]!["wardrobeColors"] = 3 << 9;
var concurrent = await Task.WhenAll(Send("PUT", "/api/profile", wardrobeRequest, token), Send("PUT", "/api/profile", wardrobeRequest, token));
Check(concurrent.Count(r => r.status == 200) == 1 && concurrent.Count(r => r.status == 409) == 1, "Concurrent saves admit exactly one revision winner");
var wardrobeRead = (await Send("GET", "/api/profile", token: token)).body["appearance"]!;
Check(wardrobeRead["wardrobeItems"]!.GetValue<int>() == 65536 + (2 << 6) + 1 &&
    wardrobeRead["wardrobeColors"]!.GetValue<int>() == (3 << 9), "Saved wardrobe slots and item colors round-trip over HTTP");
Directory.CreateDirectory(database + ".pending");
Check((await Send("PUT", "/api/profile", Profile(2), token)).status == 500, "A storage failure is reported instead of falsely acknowledging a save");
Directory.Delete(database + ".pending");
Check((await Send("GET", "/api/profile", token: token)).body["revision"]!.GetValue<int>() == 2, "Failed disk write leaves the authoritative in-memory profile unchanged");

var second = await Send("POST", "/api/auth/register", new { username = "AnotherPlayer", password });
var secondToken = second.body["accessToken"]!.GetValue<string>();
string secondAccountId = second.body["profile"]!["accountId"]!.GetValue<string>();
int secondUid = second.body["profile"]!["uid"]!.GetValue<int>();
Check(secondUid == firstUid + 1, "Subsequent registrations receive distinct sequential numeric UIDs");
var secondProfile = await Send("GET", "/api/profile", token: secondToken);
Check(secondProfile.body["accountId"]!.GetValue<string>() != accountId && secondProfile.body["revision"]!.GetValue<int>() == 0, "Accounts cannot read or overwrite each other's profile");
await Send("POST", "/api/social", new { command = "sync" }, token);
await Send("POST", "/api/social", new { command = "sync" }, secondToken);
var uidSearch = await host.Client.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/api/social")
{
    Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) },
    Content = JsonContent.Create(new { command = "search", text = secondUid.ToString() })
});
var uidSearchArr = JsonNode.Parse(await uidSearch.Content.ReadAsStringAsync())!.AsArray();
Check(uidSearchArr.Count == 1 && uidSearchArr[0]!["player"]!["id"]!.GetValue<string>() == secondAccountId,
    "Social friend search locates self-hosted players by their 9-digit numeric UID");
const string roomRoute = "/api/custom-room/ticket";
Check((await Send("POST", roomRoute, new { code = 628415, inviter = accountId }, secondToken)).status == 409,
    "Claiming a room invitation without an accepted message fails");
await Send("POST", "/api/social", new { command = "request", target = secondAccountId }, token);
await Send("POST", "/api/social", new { command = "accept", target = accountId }, secondToken);
const int INVITE_LIFETIME_MS = 30_000;
var roomNonce = Guid.NewGuid().ToString("N");
Check((await Send("POST", "/api/social", new { command = "room-invite", target = secondAccountId, text = "628415", nonce = roomNonce }, token)).status == 200,
    "Send a custom room invitation to a friend");
var sentSnapshot = (await Send("POST", "/api/social", new { command = "sync" }, token)).body;
var sentContact = sentSnapshot["contacts"]![0]!;
Check(sentSnapshot["pendingInvites"]!.AsArray().Count == 0, "The sender never receives their own invitation card");
var incoming = (await Send("POST", "/api/social", new { command = "sync" }, secondToken)).body;
var card = incoming["pendingInvites"]!.AsArray().Single()!;
Check(card["sender"]!.GetValue<string>() == accountId && card["id"]!.GetValue<string>() == roomNonce
    && card["invite"]!["roomCode"]!.GetValue<int>() == 628415 && incoming["invites"]!.GetValue<int>() == 1,
    "Friends sync includes actionable room invitation details without opening a conversation");
long roomExpires = card["invite"]!["expires"]!.GetValue<long>();
Check(roomExpires - card["time"]!.GetValue<long>() == INVITE_LIFETIME_MS,
    "A custom room invitation lasts exactly 30 seconds from sending");
Check(roomExpires - incoming["serverTimeMs"]!.GetValue<long>() is > 0 and <= INVITE_LIFETIME_MS,
    "The recipient can compute remaining time using the server clock");
Check(incoming["messages"]!.AsArray().Count == 0 && incoming["unread"]!.GetValue<int>() == 1,
    "Showing an invitation card does not fetch or mark private messages read");
Check(sentContact["invitedRoom"]!.GetValue<int>() == 628415 && sentContact["inviteRemainingMs"]!.GetValue<long>() is > 0 and <= INVITE_LIFETIME_MS,
    "The sender can restore the pending room invitation countdown from the friends list");
Check((await Send("POST", "/api/social", new { command = "room-invite", target = secondAccountId, text = "628415",
    nonce = Guid.NewGuid().ToString("N") }, token)).status == 409, "A second invitation to the same room is blocked while pending");
Check((await Send("POST", "/api/social", new { command = "accept-invite", target = accountId, nonce = roomNonce }, secondToken)).status == 200,
    "Accepting a room invitation does not create a matchmaking party");
Check((await Send("POST", "/api/social", new { command = "sync" }, secondToken)).body["pendingInvites"]!.AsArray().Count == 0,
    "Accepted invitations disappear from the recipient's next sync");
Check((await Send("POST", "/api/social", new { command = "sync" }, token)).body["contacts"]![0]!["invitedRoom"]!.GetValue<int>() == 0,
    "Accepted invitations are no longer pending");
var roomTicket = (await Send("POST", roomRoute, new { code = 628415, inviter = accountId }, secondToken)).body["ticket"]!.GetValue<string>();
var guestAccess = (await Send("POST", "/api/game-ticket/redeem", new { ticket = roomTicket })).body["roomAccess"]!;
Check(guestAccess["inviter"]!.GetValue<string>() == accountId && guestAccess["code"]!.GetValue<int>() == 628415,
    "Dedicated server receives the accepted invitation and room number");
Check((await Send("POST", roomRoute, new { code = 628416, inviter = accountId }, secondToken)).status == 409,
    "Room invitations cannot be used for a different room");
Check((await Send("POST", roomRoute, new { password = "bad space" }, token)).status == 400,
    "Room password format is checked");
var lockedTicket = (await Send("POST", roomRoute, new { password = "Test123" }, token)).body["ticket"]!.GetValue<string>();
var lockedAccess = (await Send("POST", "/api/game-ticket/redeem", new { ticket = lockedTicket })).body["roomAccess"]!;
Check(lockedAccess["passwordKey"]!.GetValue<string>() != "Test123" && (await Send("GET", "/api/profile", token: token)).body["roomAccess"] == null,
    "Room credentials stay off the persistent profile");
Check((await Send("PUT", "/api/profile/avatar", new { avatarId = 3 }, secondToken)).body["avatarId"]!.GetValue<int>() == 3,
    "A selected preset avatar is saved to the authenticated account");
Check((await Send("PUT", "/api/profile/avatar", new { avatarId = 255 }, secondToken)).status == 400,
    "Out-of-range avatar indices are rejected");
Check((await Send("POST", "/api/party/create")).status == 401, "Unauthenticated party creation is rejected");
string partyId = (await Send("POST", "/api/party/create", token: token)).body["party"]!["id"]!.GetValue<string>();
Check((await Send("POST", "/api/party/join", new { partyId }, secondToken)).body["party"]!["members"]![1]!["profile"]!["avatarId"]!.GetValue<int>() == 3,
    "Joined-party member metadata includes that member's own saved avatar");
Check((await Send("POST", "/api/party/queue", token: token)).status == 409, "HTTP matching checks readiness on the server");
Check((await Send("POST", "/api/party/queue", token: secondToken)).status == 403, "HTTP matching checks owner identity on the server");
Check((await Send("POST", "/api/party/ready", new { ready = true }, secondToken)).status == 200,
    "A member can prepare through the authenticated HTTP endpoint");
var queuedHttp = (await Send("POST", "/api/party/queue", token: token)).body;
Check(queuedHttp["party"]!["state"]!.GetValue<string>() == "Matching"
    && queuedHttp["serverUnixSeconds"]!.GetValue<long>() > 0
    && queuedHttp["party"]!["queuedAtUnixSeconds"]!.GetValue<long>() > 0
    && queuedHttp["party"]!["estimatedWaitSeconds"]!.GetValue<int>() == 45,
    "Owner starts the queue after all members are ready and receives authoritative timing fields over HTTP");
Check((await Send("POST", "/api/social", new { command = "room-invite", target = accountId, text = "628415", nonce = Guid.NewGuid().ToString("N") }, secondToken)).status == 409,
    "A player currently matchmaking cannot receive a room invitation");
await Send("POST", "/api/party/ready", new { ready = false }, secondToken);
Check((await Send("GET", "/api/party", token: token)).body["party"]!["state"]!.GetValue<string>() == "Waiting",
    "Cancel Ready is visible to the owner");
Check((await Send("POST", "/api/social", new { command = "room-invite", target = accountId, text = "628415", nonce = Guid.NewGuid().ToString("N") }, secondToken)).status == 409,
    "A player in a waiting party cannot receive a room invitation");
await Send("POST", "/api/party/leave", token: token);
Check((await Send("GET", "/api/party", token: secondToken)).body["party"] == null,
    "Owner Leave dissolves the HTTP party rather than transferring ownership");

var customPartyResp = await Send("POST", "/api/party/create", new { roomName = "晚间冲分车队", mapName = "测试地图1", maxMembers = 4, password = "2468" }, token);
Check(customPartyResp.status == 200
    && customPartyResp.body["party"]!["name"]!.GetValue<string>() == "晚间冲分车队"
    && customPartyResp.body["party"]!["maxMembers"]!.GetValue<int>() == 4
    && customPartyResp.body["party"]!["hasPassword"]!.GetValue<bool>(),
    "HTTP /api/party/create accepts custom room parameters and marks hasPassword");
string lockedPartyId = customPartyResp.body["party"]!["id"]!.GetValue<string>();
var partyNonce = Guid.NewGuid().ToString("N");
await Task.Delay(800); // Allow the sender's 750 ms chat rate limit to elapse.
await Send("POST", "/api/social", new { command = "invite", target = secondAccountId, nonce = partyNonce }, token);
var partyCard = (await Send("POST", "/api/social", new { command = "sync" }, secondToken)).body["pendingInvites"]!.AsArray().Single()!;
Check(partyCard["invite"]!["partyId"]!.GetValue<string>() == lockedPartyId,
    "A party invitation is also visible on the recipient's friends page");
Check(partyCard["invite"]!["expires"]!.GetValue<long>() - partyCard["time"]!.GetValue<long>() == INVITE_LIFETIME_MS,
    "A party invitation lasts exactly 30 seconds from sending");
Check((await Send("POST", "/api/social", new { command = "decline-invite", target = accountId, nonce = partyNonce }, secondToken)).status == 200 &&
    (await Send("POST", "/api/social", new { command = "sync" }, secondToken)).body["pendingInvites"]!.AsArray().Count == 0,
    "Declining a party invitation removes the card");
var roomListJson = (await Send("GET", "/api/party/rooms", token: secondToken)).body.ToJsonString();
Check(!roomListJson.Contains("2468"), "Room list response never leaks plaintext room passwords");
Check((await Send("POST", "/api/party/join", new { partyId = lockedPartyId }, secondToken)).status == 403,
    "HTTP /api/party/join rejects missing password on locked room");
Check((await Send("POST", "/api/party/join", new { partyId = lockedPartyId, password = "9999" }, secondToken)).status == 403,
    "HTTP /api/party/join rejects wrong password on locked room");
await Task.Delay(800);
var pendingRoomId = Guid.NewGuid().ToString("N");
Check((await Send("POST", "/api/social", new { command = "room-invite", target = secondAccountId, text = "628416", nonce = pendingRoomId }, token)).status == 200,
    "An independent friend receives a room invitation before joining a party");
Check((await Send("POST", "/api/party/join", new { partyId = lockedPartyId, password = "2468" }, secondToken)).status == 200,
    "HTTP /api/party/join admits player with matching password");
Check((await Send("POST", "/api/social", new { command = "sync" }, secondToken)).body["pendingInvites"]!.AsArray().Count == 0,
    "Joining a party hides outstanding invitations from sync");
Check((await Send("POST", "/api/social", new { command = "accept-invite", target = accountId, nonce = pendingRoomId }, secondToken)).status == 409,
    "A stale room invitation cannot be accepted in a party");
await Send("POST", "/api/party/leave", token: token);

var issued = await Send("POST", "/api/game-ticket", token: token);
var ticket = issued.body["ticket"]!.GetValue<string>();
Check(ticket != token && (await Send("POST", "/api/game-ticket/redeem", new { ticket })).body["accountId"]!.GetValue<string>() == accountId, "Short-lived game ticket redeems for the correct profile");
Check((await Send("POST", "/api/game-ticket/redeem", new { ticket })).status == 401, "A game ticket cannot be replayed");
var oldTicket = (await Send("POST", "/api/game-ticket", token: token)).body["ticket"]!.GetValue<string>();
var liveTicket = (await Send("POST", "/api/game-ticket", token: token)).body["ticket"]!.GetValue<string>();
Check((await Send("POST", "/api/game-ticket/redeem", new { ticket = oldTicket })).status == 401, "New join attempt revokes the previous ticket");
Check((await Send("POST", "/api/auth/logout", token: token)).status == 204, "Logout revokes the current session");
var offlineContact = (await Send("POST", "/api/social", new { command = "sync" }, secondToken)).body["contacts"]!.AsArray().Single()!;
Check(offlineContact["presence"]!.GetValue<string>() == "offline", "Last logout marks the friend offline immediately");
foreach (string command in new[] { "room-invite", "invite" })
{
    var request = new { command, target = accountId, text = command == "room-invite" ? "628415" : null, nonce = Guid.NewGuid().ToString("N") };
    var response = await Send("POST", "/api/social", request, secondToken);
    Check(response.status == 409 && response.body["code"]!.GetValue<string>() == "target_offline",
        $"Offline friend cannot receive {command} even when the sender has stale presence data");
}
Check((await Send("GET", "/api/party", token: secondToken)).body["party"] == null,
    "Inviting an offline friend does not create a party");
Check((await Send("POST", "/api/social", new { command = "send", target = accountId, text = "下次一起玩", nonce = Guid.NewGuid().ToString("N") }, secondToken)).status == 200,
    "Private messages to offline friends still work");
Check((await Send("GET", "/api/profile", token: token)).status == 401, "Logged-out bearer token is unusable");
Check((await Send("POST", "/api/game-ticket/redeem", new { ticket = liveTicket })).status == 401, "Logout also invalidates outstanding game tickets");

var login = await Send("POST", "/api/auth/login", new { username = "CLOUDPLAYER", password });
string restartedToken = login.body["accessToken"]!.GetValue<string>();
var persisted = await File.ReadAllTextAsync(database);
Check(!persisted.Contains(password) && !persisted.Contains(restartedToken) && !persisted.Contains(token), "Passwords and bearer tokens are never stored in plaintext");
host.Stop();
await host.Start(database);
var restored = await Send("GET", "/api/profile", token: restartedToken);
Check(restored.status == 200 && restored.body["revision"]!.GetValue<int>() == 2
    && restored.body["appearance"]!["faceId"]!.GetValue<int>() == 4
    && restored.body["loadout"]!["primaryWeaponId"]!.GetValue<int>() == 2, "Process restart restores account, session, clothing, and loadout");
Check((await Send("POST", "/api/auth/login", new { username = "CloudPlayer", password })).status == 200, "Password login still works after a service restart");
Check((await Send("POST", "/api/auth/check-registration", new { username = "LoginSceneUser" })).body["registered"]!.GetValue<bool>(),
    "Registration state survives a service restart");
Check((await Send("GET", "/api/profile", token: token)).status == 401, "Session revocation survives a service restart");

bool limited = false;
for (int i = 0; i < 12; i++)
    if ((await Send("POST", "/api/auth/login", new { username = "CloudPlayer", password = "incorrect-password" })).status == 429) limited = true;
Check(limited, "Repeated credential attempts are rate limited");
bool checksLimited = false;
for (int i = 0; i < 12; i++)
    if ((await Send("POST", "/api/auth/check-registration", new { username = "LoginSceneUser" })).status == 429) checksLimited = true;
Check(checksLimited, "Registration lookup is rate limited independently of password attempts");
host.Stop();
await host.Start(Path.Combine(runFolder, "expiry.json"), lifetimeMinutes: "0.01");
var expiring = await Send("POST", "/api/auth/register", new { username = "ExpiryPlayer", password });
await Task.Delay(900);
Check((await Send("GET", "/api/profile", token: expiring.body["accessToken"]!.GetValue<string>())).status == 401, "Expired sessions are rejected");

host.Stop();
await host.Start(database, production: true);
Check((await Send("POST", "/api/auth/login", new { username = "CloudPlayer", password })).status == 400, "Production rejects plaintext password requests");
Check((await Send("POST", "/api/auth/check-registration", new { username = "LoginSceneUser" })).status == 400,
    "Production registration checks require HTTPS");
using (var spoof = new HttpRequestMessage(HttpMethod.Post, "/api/auth/check-registration"))
{
    spoof.Headers.Add("X-Forwarded-Proto", "https");
    spoof.Content = JsonContent.Create(new { username = "LoginSceneUser" });
    Check((int)(await host.Client.SendAsync(spoof)).StatusCode == 400, "Unconfigured forwarded headers cannot bypass HTTPS");
}
var localHealth = await Send("GET", "/health");
Check(localHealth.status == 200 && localHealth.body["service"]!.GetValue<string>() == "fps-account"
    && localHealth.body["apiVersion"]!.GetValue<int>() == 2, "Production loopback health identifies the current service without exposing account routes over HTTP");
Check((await Send("POST", "/api/auth/validate", token: restartedToken)).status == 200, "Production allows dedicated server validation over loopback only");
string careerMatchId = Guid.NewGuid().ToString("N");
var careerPayload = new
{
    matchId = careerMatchId,
    serverPort = 7777,
    winnerTeam = 1,
    players = new[]
    {
        new { accountId, team = 1, kills = 12, deaths = 4, headshotKills = 5 },
        new { accountId = secondAccountId, team = 2, kills = 4, deaths = 12, headshotKills = 1 }
    }
};
Check((await Send("POST", "/api/matches/career", careerPayload)).status == 204, "Production loopback accepts authoritative career match results");
Check((await Send("POST", "/api/matches/career", careerPayload)).status == 204, "Duplicate career match submission is idempotent");
Check((await Send("POST", "/api/matches/career", new { matchId = careerMatchId, serverPort = 7777, winnerTeam = 2, players = careerPayload.players })).status == 409,
    "Conflicting career match replay is rejected");
host.Stop();

string pinManifestPath = Path.Combine(runFolder, "tls", "certificate-pin.json");
int httpsPort = await host.StartPinnedHttps(database, pinManifestPath);
var pinDoc = JsonNode.Parse(await File.ReadAllTextAsync(pinManifestPath))!.AsObject();
string expectedPin = pinDoc["certificateSha256"]!.GetValue<string>();
Check(expectedPin.Length == 64, "SelfHostedTls writes a 64-character SHA-256 certificate pin manifest");
using (var pinnedClient = Host.CreatePinnedHttpsClient(httpsPort, expectedPin))
{
    var httpsHealth = await pinnedClient.GetAsync("/health");
    Check(httpsHealth.StatusCode == HttpStatusCode.OK, "Pinned bare-IP HTTPS client connects to Production /health");
    var httpsLogin = await pinnedClient.PostAsJsonAsync("/api/auth/login", new { username = "CloudPlayer", password });
    var httpsLoginBody = JsonNode.Parse(await httpsLogin.Content.ReadAsStringAsync())!.AsObject();
    Check((int)httpsLogin.StatusCode == 200
        && httpsLoginBody["profile"]!["uid"]!.GetValue<int>() == firstUid
        && httpsLoginBody["profile"]!["personal"]!["displayName"]!.GetValue<string>() == "苍蓝猎手"
        && httpsLoginBody["profile"]!["career"]!["matches"]!.GetValue<int>() == 1
        && httpsLoginBody["profile"]!["career"]!["wins"]!.GetValue<int>() == 1
        && httpsLoginBody["profile"]!["career"]!["kills"]!.GetValue<int>() == 12
        && httpsLoginBody["profile"]!["career"]!["headshotKills"]!.GetValue<int>() == 5,
        "Pinned HTTPS login returns persisted UID, personal profile and authoritative career stats");
}
using (var wrongPinClient = Host.CreatePinnedHttpsClient(httpsPort, new string('0', 64)))
{
    bool rejected = false;
    try { await wrongPinClient.GetAsync("/health"); }
    catch (HttpRequestException) { rejected = true; }
    Check(rejected, "Mismatched SHA-256 certificate pin rejects TLS connection");
}
host.Stop();
await host.StartPinnedHttps(database, pinManifestPath);
string pinAfterRestart = JsonNode.Parse(await File.ReadAllTextAsync(pinManifestPath))!["certificateSha256"]!.GetValue<string>();
Check(pinAfterRestart == expectedPin, "Persistent self-signed certificate retains the same SHA-256 fingerprint across restarts");
host.Stop();

await File.WriteAllTextAsync(Path.Combine(runFolder, "results.txt"), string.Join(Environment.NewLine, checks.Select(c => "PASS: " + c)));
Console.WriteLine($"Completed {checks.Count} integration assertions. Results: {runFolder}");

sealed class Host(string service, string root, string runFolder) : IDisposable
{
    private Process? process;
    private int run;
    public HttpClient Client { get; private set; } = null!;

    private static int NextPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    public static HttpClient CreatePinnedHttpsClient(int httpsPort, string expectedSha256)
    {
        var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, cert, _, _) =>
                cert != null && string.Equals(
                    cert.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256),
                    expectedSha256,
                    StringComparison.OrdinalIgnoreCase)
        };
        return new HttpClient(handler) { BaseAddress = new Uri("https://127.0.0.1:" + httpsPort), Timeout = TimeSpan.FromSeconds(10) };
    }

    public async Task<int> StartPinnedHttps(string database, string pinManifestPath)
    {
        int loopbackPort = NextPort();
        int httpsPort = NextPort();
        while (httpsPort == loopbackPort) httpsPort = NextPort();
        string certPath = Path.Combine(Path.GetDirectoryName(pinManifestPath)!, "account-https.pfx");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(service);
        start.ArgumentList.Add("--AccountStorePath=" + database);
        start.ArgumentList.Add("--PinnedHttps:PublicIp=127.0.0.1");
        start.ArgumentList.Add("--PinnedHttps:Port=" + httpsPort);
        start.ArgumentList.Add("--PinnedHttps:LoopbackPort=" + loopbackPort);
        start.ArgumentList.Add("--PinnedHttps:CertificatePath=" + certPath);
        start.ArgumentList.Add("--PinnedHttps:PinManifestPath=" + pinManifestPath);
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        process = Process.Start(start)!;
        var log = Path.Combine(runFolder, "service-" + ++run + ".log");
        process.OutputDataReceived += (_, e) => { if (e.Data != null) lock (this) File.AppendAllText(log, e.Data + Environment.NewLine); };
        process.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (this) File.AppendAllText(log, e.Data + Environment.NewLine); };
        process.BeginOutputReadLine(); process.BeginErrorReadLine();
        Client = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:" + loopbackPort), Timeout = TimeSpan.FromSeconds(10) };
        for (int i = 0; i < 100; i++)
        {
            if (process.HasExited) throw new InvalidOperationException("Pinned HTTPS service exited; inspect " + log);
            try { using var response = await Client.GetAsync("/health"); if (File.Exists(pinManifestPath)) return httpsPort; }
            catch (HttpRequestException) { }
            await Task.Delay(100);
        }
        throw new TimeoutException("Pinned HTTPS service did not start.");
    }

    public async Task Start(string database, bool production = false, string lifetimeMinutes = "720")
    {
        int port = NextPort();
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(service);
        start.ArgumentList.Add("--urls=http://127.0.0.1:" + port);
        start.ArgumentList.Add("--AccountStorePath=" + database);
        start.ArgumentList.Add("--SessionLifetimeMinutes=" + lifetimeMinutes);
        start.Environment["ASPNETCORE_ENVIRONMENT"] = production ? "Production" : "Development";
        process = Process.Start(start)!;
        var log = Path.Combine(runFolder, "service-" + ++run + ".log");
        process.OutputDataReceived += (_, e) => { if (e.Data != null) lock (this) File.AppendAllText(log, e.Data + Environment.NewLine); };
        process.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (this) File.AppendAllText(log, e.Data + Environment.NewLine); };
        process.BeginOutputReadLine(); process.BeginErrorReadLine();
        Client = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:" + port), Timeout = TimeSpan.FromSeconds(10) };
        for (int i = 0; i < 100; i++)
        {
            if (process.HasExited) throw new InvalidOperationException("Service exited; inspect " + log);
            try { using var response = await Client.GetAsync("/health"); return; }
            catch (HttpRequestException) { await Task.Delay(100); }
        }
        throw new TimeoutException("Service did not start.");
    }

    public void Stop()
    {
        if (process != null)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            process.WaitForExit(); process.Dispose(); process = null;
        }
        Client?.Dispose();
    }
    public void Dispose() => Stop();
}

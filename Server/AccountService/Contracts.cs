using System.Text.Json.Serialization;

namespace Fps.AccountService;

// Keep these JSON fields compatible with Assets/Scripts/Customization/PlayerProfileData.cs.
public sealed record Appearance(byte OutfitId = 0, byte FaceId = 0,
    byte ClothColorId = 0, byte HairColorId = 0, bool Hat = true, bool Accessories = true,
    int WardrobeItems = 0, int WardrobeColors = 0)
{
    [JsonIgnore] public bool IsValid => OutfitId <= 2 && FaceId <= 4 && ClothColorId <= 4 && HairColorId <= 3 && (OutfitId != 2 || !Accessories) && ValidWardrobe();
    private bool ValidWardrobe()
    {
        if (WardrobeItems == 0) return WardrobeColors == 0;
        if ((WardrobeItems >> 16) != 1 || (WardrobeColors >> 24) != 0) return false;
        for (int i = 0; i < 8; i++)
            if (((WardrobeItems >> (2*i)) & 3) > (i == 3 ? 3 : 1) ||
                ((WardrobeColors >> (3*i)) & 7) > (i == 0 ? 3 : 4)) return false;
        return true;
    }
}

public sealed record Loadout(byte PrimaryWeaponId = 0, byte PrimarySightId = 0, byte SidearmSightId = 0,
    int WeaponMods = 0, int WeaponPresets = 0)
{
    [JsonIgnore] public bool IsValid => PrimaryWeaponId is 0 or 2 && PrimarySightId <= 5 && SidearmSightId is 0 or 3 && ValidWeaponMods();
    private bool ValidWeaponMods()
    {
        if (WeaponMods == 0) return WeaponPresets == 0;
        if ((WeaponMods >> 16) != 1 || (WeaponMods & 0xFFC0) != 0) return false;
        int active = (WeaponMods >> 4) & 3;
        if (active > 2 || WeaponPresets < 0 || (WeaponPresets >> 27) != 0) return false;
        for (int p = 0; p < 3; p++)
            if ((((WeaponPresets >> (9 * p)) & 0x1FF) >> 1 & 7) > 5) return false;
        int current = (WeaponPresets >> (9 * active)) & 0x1FF;
        byte expectedPrimary = (current & 1) != 0 ? (byte)2 : (byte)0;
        byte expectedSight = (byte)((current >> 1) & 7);
        byte expectedSideSight = ((current >> 6) & 1) != 0 ? (byte)3 : (byte)0;
        return expectedPrimary == PrimaryWeaponId && expectedSight == PrimarySightId && expectedSideSight == SidearmSightId &&
               ((current >> 4) & 1) == (WeaponMods & 1) &&
               ((current >> 5) & 1) == ((WeaponMods >> 1) & 1) &&
               ((current >> 7) & 1) == ((WeaponMods >> 2) & 1) &&
               ((current >> 8) & 1) == ((WeaponMods >> 3) & 1);
    }
}

public sealed record PersonalProfile(string DisplayName, byte Gender, string Signature)
{
    [JsonIgnore] public bool IsValid => DisplayName != null && Signature != null && DisplayName.Length <= 20 && DisplayName == DisplayName.Trim() &&
        Signature.Length <= 80 && Gender <= 2 && !(DisplayName + Signature).Any(c => char.IsControl(c) || c is '<' or '>');
}

public static class DisplayNameValidator
{
    public const int MaxWeightedLength = 12;
    public static bool IsValid(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        int length = 0;
        for (int i = 0; i < name.Length; i++)
        {
            int code = name[i];
            if (char.IsHighSurrogate(name[i]))
            {
                if (i + 1 >= name.Length || !char.IsLowSurrogate(name[i + 1])) return false;
                code = char.ConvertToUtf32(name[i], name[++i]);
            }
            if (code is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9')) length++;
            else if (code is (>= 0x3400 and <= 0x4DBF) or (>= 0x4E00 and <= 0x9FFF) or
                     (>= 0xF900 and <= 0xFAFF) or (>= 0x20000 and <= 0x2FFFF) or
                     (>= 0x30000 and <= 0x3FFFF)) length += 2;
            else return false;
        }
        return length is > 0 and <= MaxWeightedLength;
    }
}

public sealed record CareerSummary(int Matches = 0, int Wins = 0, int Kills = 0, int Deaths = 0, int HeadshotKills = 0)
{
    [JsonIgnore] public bool IsValid => Matches >= 0 && Wins >= 0 && Wins <= Matches && Kills >= 0 && Deaths >= 0 && HeadshotKills >= 0 && HeadshotKills <= Kills;
}

public sealed record CareerPlayerResult(string AccountId, byte Team, int Kills, int Deaths, int HeadshotKills);
public sealed record CareerMatchResult(string MatchId, int ServerPort, byte WinnerTeam, CareerPlayerResult[] Players);

public sealed record Profile(string AccountId, string Username, int Revision, Appearance Appearance, Loadout Loadout)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Uid { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public MatchAdmission? Match { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public RoomAccess? RoomAccess { get; init; }
    public byte AvatarId { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public PersonalProfile? Personal { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int PersonalRevision { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public CareerSummary? Career { get; init; }
    [JsonIgnore] public string DisplayName => !string.IsNullOrWhiteSpace(Personal?.DisplayName) ? Personal.DisplayName : Username;
}
public sealed record SaveAvatarRequest(byte AvatarId);
public sealed record SavePersonalProfileRequest(int Revision, PersonalProfile? Personal);
public sealed record Credentials(string? Username, string? Password);
public sealed record RegistrationCheckRequest(string? Username);
public sealed record RegistrationCheckResponse(bool Registered);
public sealed record RegistrationResponse(string Username);
public sealed record SaveProfileRequest(int Revision, Appearance? Appearance, Loadout? Loadout);
public sealed record AuthResponse(string AccessToken, long ExpiresAtUnixSeconds, Profile Profile);
public sealed record RoomTicketRequest(int Code, string? Password, string? Inviter);
public sealed record RoomAccess(int Code, string? PasswordKey, string? Inviter);
public sealed record GameTicketResponse(string Ticket, long ExpiresAtUnixSeconds);
public sealed record RedeemTicketRequest(string? Ticket);
public sealed record ApiError(string Code, string Message);

public sealed record Session(string TokenHash, DateTimeOffset ExpiresAt, DateTimeOffset CreatedAt);
public sealed record Account(string Id, string Username, string PasswordHash, Profile Profile, List<Session> Sessions);
public sealed record Database(int FormatVersion, List<Account> Accounts);

public sealed class ApiException(int statusCode, string code, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
}

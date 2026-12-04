using System.Collections.Generic;
using System.Text;
using Unity.Netcode;

/// <summary>大厅成员列表只读查询与 UTF-8 字符串安全截断辅助器（Logic 层）。</summary>
internal static class LobbyRosterQueries
{
    private const int MAX_FIXED_STRING_BYTES = 60;
    private const int MAX_CHAT_UTF8_BYTES = 118;
    private const int MAX_CHAT_CHAR_COUNT = 60;

    public static void BindStateEvents(
        LobbyState s, bool on,
        NetworkList<LobbyPlayerData>.OnListChangedDelegate onList,
        NetworkVariable<bool>.OnValueChangedDelegate onStarted,
        NetworkVariable<bool>.OnValueChangedDelegate onBool,
        NetworkVariable<Unity.Collections.FixedString64Bytes>.OnValueChangedDelegate onStr)
    {
        if (on)
        {
            s.PvpPlayers.OnListChanged += onList; s.IsStarted.OnValueChanged += onStarted;
            s.RoomName.OnValueChanged += onStr; s.MatchedSessionId.OnValueChanged += onStr;
            s.IsPvpSuddenDeath.OnValueChanged += onBool; s.PvpIsPreparingMatch.OnValueChanged += onBool;
            return;
        }
        s.PvpPlayers.OnListChanged -= onList; s.IsStarted.OnValueChanged -= onStarted;
        s.RoomName.OnValueChanged -= onStr; s.MatchedSessionId.OnValueChanged -= onStr;
        s.IsPvpSuddenDeath.OnValueChanged -= onBool; s.PvpIsPreparingMatch.OnValueChanged -= onBool;
    }

    public static int FindPlayerIndex(NetworkList<LobbyPlayerData> players, ulong clientId)
    {
        for (int i = 0; i < players.Count; i++)
        {
            if (players[i].ClientId == clientId)
                return i;
        }
        return -1;
    }

    public static int CountTeam(NetworkList<LobbyPlayerData> players, LobbyTeam team)
    {
        int count = 0;
        for (int i = 0; i < players.Count; i++)
        {
            if (players[i].Team == team)
                count++;
        }
        return count;
    }

    public static List<LobbyPlayerData> CopyAllPlayers(NetworkList<LobbyPlayerData> players)
    {
        var result = new List<LobbyPlayerData>(players.Count);
        for (int i = 0; i < players.Count; i++)
            result.Add(players[i]);
        return result;
    }

    public static List<string> CopyPlayerNames(NetworkList<LobbyPlayerData> players)
    {
        var names = new List<string>(players.Count);
        for (int i = 0; i < players.Count; i++)
            names.Add(players[i].PlayerName.ToString());
        return names;
    }

    public static List<LobbyPlayerData> CopyTeamPlayers(NetworkList<LobbyPlayerData> players, LobbyTeam team, int capacity)
    {
        var result = new List<LobbyPlayerData>(capacity);
        for (int i = 0; i < players.Count; i++)
        {
            if (players[i].Team == team)
                result.Add(players[i]);
        }
        return result;
    }

    public static string SanitizeFixedString(string value, string fallback)
    {
        string result = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        while (result.Length > 0 && Encoding.UTF8.GetByteCount(result) > MAX_FIXED_STRING_BYTES)
            result = result.Substring(0, result.Length - 1);
        if (result.Length > 0 && char.IsHighSurrogate(result[result.Length - 1]))
            result = result.Substring(0, result.Length - 1);
        return string.IsNullOrEmpty(result) ? fallback : result;
    }

    public static string SanitizeChatContent(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
            return string.Empty;

        var cleanBuilder = new StringBuilder(rawText.Length);
        for (int i = 0; i < rawText.Length; i++)
        {
            char ch = rawText[i];
            if (!char.IsControl(ch))
                cleanBuilder.Append(ch);
        }

        string trimmed = cleanBuilder.ToString().Trim();
        if (trimmed.Length > MAX_CHAT_CHAR_COUNT)
            trimmed = trimmed.Substring(0, MAX_CHAT_CHAR_COUNT);
        while (trimmed.Length > 0 && Encoding.UTF8.GetByteCount(trimmed) > MAX_CHAT_UTF8_BYTES)
            trimmed = trimmed.Substring(0, trimmed.Length - 1);
        if (trimmed.Length > 0 && char.IsHighSurrogate(trimmed[trimmed.Length - 1]))
            trimmed = trimmed.Substring(0, trimmed.Length - 1);
        return trimmed;
    }
}

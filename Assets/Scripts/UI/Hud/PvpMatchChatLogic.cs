using System.Text;
using FPS.Settings;
using UnityEngine;

/// <summary>局内聊天消息格式化上下文快照（Data值结构），封装本地身份与设置状态。</summary>
public readonly struct PvpChatFilterContext
{
    public ulong LocalClientId { get; }
    public LobbyTeam LocalTeam { get; }
    public GameSettingsData Settings { get; }

    public PvpChatFilterContext(ulong localClientId, LobbyTeam localTeam, GameSettingsData settings)
    {
        LocalClientId = localClientId;
        LocalTeam = localTeam;
        Settings = settings;
    }
}

/// <summary>局内聊天纯逻辑层（Logic层，无引擎对象依赖）：负责频道切换、屏蔽过滤、防富文本注入转义、对局阶段播报与渐隐计时。</summary>
public sealed class PvpMatchChatLogic
{
    public const int MAX_INPUT_CHARS = 60;
    public const int MAX_HISTORY_COUNT = 40;
    public const float PASSIVE_VISIBLE_SECONDS = 6f;
    public const float PASSIVE_FADE_SECONDS = 0.45f;

    private const int PRIVACY_CHAT_ALL = 0;
    private const int PRIVACY_CHAT_TEAM_ONLY = 1;
    private const int PRIVACY_CHAT_DISABLED = 2;

    private readonly StringBuilder _formatBuilder = new StringBuilder(192);
    private bool _announcedMatchStart;
    private bool _announcedSuddenDeath;
    private bool _announcedMatchOver;

    public PvpChatChannel ActiveChannel { get; private set; } = PvpChatChannel.Team;

    /// <summary>重置本局里程碑播报标记并根据隐私设置对齐初始输入频道，由聊天视图启用时调用。</summary>
    public void ResetSession(GameSettingsData settings)
    {
        _announcedMatchStart = false;
        _announcedSuddenDeath = false;
        _announcedMatchOver = false;
        SyncChannelWithPrivacy(settings);
    }

    /// <summary>在全部与小队频道间切换输入目标（受限于隐私频道设置），由按 TAB 或点击频道胶囊调用。</summary>
    public PvpChatChannel ToggleChannel(GameSettingsData settings)
    {
        if (settings != null && settings.priv_matchChat == PRIVACY_CHAT_TEAM_ONLY)
        {
            ActiveChannel = PvpChatChannel.Team;
            return ActiveChannel;
        }
        ActiveChannel = ActiveChannel == PvpChatChannel.Team ? PvpChatChannel.All : PvpChatChannel.Team;
        return ActiveChannel;
    }

    /// <summary>同步隐私设置变更后的合法发送频道，由设置更新回调调用。</summary>
    public void SyncChannelWithPrivacy(GameSettingsData settings)
    {
        if (settings != null && settings.priv_matchChat == PRIVACY_CHAT_TEAM_ONLY)
            ActiveChannel = PvpChatChannel.Team;
    }

    /// <summary>判断当前隐私设置是否完全关闭了局内文字聊天，无副作用。</summary>
    public static bool IsChatDisabledByPrivacy(GameSettingsData settings) =>
        settings != null && settings.priv_matchChat == PRIVACY_CHAT_DISABLED;

    /// <summary>计算常态模式下聊天文字层的透明度（6秒常亮后平滑渐隐），热路径零GC且无副作用。</summary>
    public static float EvaluatePassiveAlpha(float unscaledTime, float lastMessageTime, bool isInputOpen)
    {
        if (isInputOpen) return 1f;
        if (lastMessageTime < 0f) return 0f;
        float elapsed = unscaledTime - lastMessageTime;
        if (elapsed <= PASSIVE_VISIBLE_SECONDS) return 1f;
        float fadeProgress = (elapsed - PASSIVE_VISIBLE_SECONDS) / PASSIVE_FADE_SECONDS;
        return Mathf.Clamp01(1f - fadeProgress);
    }

    /// <summary>过滤并将收到的网络聊天包格式化为安全富文本行；被屏蔽时返回 false。</summary>
    public bool TryFormatNetMessage(in PvpChatNetMessage msg, in PvpChatFilterContext ctx, out string formattedLine)
    {
        formattedLine = string.Empty;
        if (IsChatDisabledByPrivacy(ctx.Settings)) return false;

        PvpChatChannel channel = (PvpChatChannel)msg.Channel;
        if (channel == PvpChatChannel.System)
        {
            formattedLine = FormatSystemText(msg.Content.ToString());
            return formattedLine.Length > 0;
        }

        LobbyTeam senderTeam = (LobbyTeam)msg.SenderTeam;
        bool isTeammate = ctx.LocalTeam != LobbyTeam.None && senderTeam == ctx.LocalTeam;
        if (channel == PvpChatChannel.Team && !isTeammate && msg.SenderClientId != ctx.LocalClientId)
            return false;
        if (!SquadCommsService.CanDisplayTextMessage(msg.SenderClientId, isTeammate, ctx.Settings))
            return false;

        formattedLine = BuildPlayerChatLine(in msg, in ctx, channel, isTeammate);
        return formattedLine.Length > 0;
    }

    /// <summary>构造一条带金色前缀的安全系统提示富文本行，供里程碑状态提示调用。</summary>
    public string FormatSystemText(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText)) return string.Empty;
        _formatBuilder.Clear().Append("<color=").Append(PvpDarkGlassTheme.HEX_SYSTEM).Append("><b>[系统]</b></color> ");
        AppendEscaped(_formatBuilder, rawText.Trim());
        return _formatBuilder.ToString();
    }

    /// <summary>检测对局开局、加时一击制胜与赛果切换，返回需要追加的系统播报文案（无新阶段时返回空串）。</summary>
    public string PollMatchMilestoneSystemNotice(bool isMatchStarted, bool isSuddenDeath, bool isMatchOver, LobbyTeam winner, int minutes = 10, int target = 40)
    {
        if (isMatchStarted && !_announcedMatchStart)
        {
            _announcedMatchStart = true;
            return FormatSystemText($"对局已开始：限时 {minutes:00}:00，率先达成 {target} 次击杀的队伍获胜。");
        }
        if (isSuddenDeath && !_announcedSuddenDeath && !isMatchOver)
        {
            _announcedSuddenDeath = true;
            return FormatSystemText("常规时间比分持平！进入「加时一击制胜」，下一杀直接获胜！");
        }
        if (isMatchOver && !_announcedMatchOver)
        {
            _announcedMatchOver = true;
            string winLabel = winner == LobbyTeam.Blue ? "蓝队获胜！" : "红队获胜！";
            return FormatSystemText("对局结束：" + winLabel);
        }
        return string.Empty;
    }

    private string BuildPlayerChatLine(in PvpChatNetMessage msg, in PvpChatFilterContext ctx, PvpChatChannel channel, bool isTeammate)
    {
        bool isSelf = msg.SenderClientId == ctx.LocalClientId;
        bool useAnon = isSelf && ctx.Settings != null && ctx.Settings.priv_anonSelf;
        string rawName = useAnon
            ? ("干员#" + ((msg.SenderClientId % 9000UL) + 1000UL))
            : msg.SenderName.ToString();
        if (string.IsNullOrWhiteSpace(rawName)) rawName = "玩家";

        string prefixHex = channel == PvpChatChannel.Team
            ? PvpDarkGlassTheme.HEX_TEAM
            : (isTeammate ? PvpDarkGlassTheme.HEX_ALLY_ALL : PvpDarkGlassTheme.HEX_ENEMY_ALL);
        string chanTag = channel == PvpChatChannel.Team ? "[小队]" : "[全部]";

        _formatBuilder.Clear().Append("<color=").Append(prefixHex).Append("><b>").Append(chanTag);
        if (isTeammate && msg.SenderSlot >= 1 && msg.SenderSlot <= LobbyState.PvpTeamCapacity)
            _formatBuilder.Append(" [").Append(msg.SenderSlot).Append(']');
        _formatBuilder.Append(' ');
        AppendEscaped(_formatBuilder, rawName);
        if (msg.IsSenderDead)
            _formatBuilder.Append("<color=").Append(PvpDarkGlassTheme.HEX_MUTED).Append(">(阵亡)</color>");
        _formatBuilder.Append(":</b></color> ");
        AppendEscaped(_formatBuilder, msg.Content.ToString());
        return _formatBuilder.ToString();
    }

    private static void AppendEscaped(StringBuilder builder, string raw)
    {
        if (string.IsNullOrEmpty(raw)) return;
        for (int i = 0; i < raw.Length; i++)
        {
            char ch = raw[i];
            if (ch == '<') builder.Append('＜');
            else if (ch == '>') builder.Append('＞');
            else if (!char.IsControl(ch)) builder.Append(ch);
        }
    }
}

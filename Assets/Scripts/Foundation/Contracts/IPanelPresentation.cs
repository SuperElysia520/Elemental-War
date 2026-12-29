namespace FPS.Contracts
{
    /// <summary>仅消费已计算的展示值。不得改变账号、操作权限、战斗统计或网络协议。</summary>
    public interface IPanelPresentation
    {
        string ProfileId(string id);
        string CareerRate(float value, bool percentage);
        string FriendState(string presence);
        string FriendSummary(string relation, string presence, string preview);
        string InviteTitle(bool room);
        string InviteBody(bool room);
        string InviteAction(bool accept);
        string RoomHeading();
        string TeamAction(bool mine, bool full, bool unassigned, bool red);
        string MatchLabel(bool entering);
        string EstimatePrefix();
        string SettingsTitle(int tab, string fallback);
        string SettingDescription(string key, string fallback);
        string PartyMember(bool captain, bool ready);
        string PartyExit(bool owner);
        string Notice(string text, bool confirm);
    }
}

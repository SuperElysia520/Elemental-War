namespace FPS.Contracts
{
    /// <summary>按需运行的纯客户端决策。候选资格、账号权限、物品合法性由调用方先检查。</summary>
    public interface IClientRules
    {
        bool RememberPage(int previous, int next);
        int FriendOrder(string presence, string relation);
        bool MatchesContact(string name, string uid, string filter);
        int QuickJoinPriority(int occupied, int capacity);
        bool ShowMatchNavigation(bool home, bool social, bool modal);
        int EstimateWait(int estimate, int defaultSeconds, int maxSeconds);
        int PaletteSize(int slot);
        bool ShowDraftActions(bool editable, bool dirty);
        int DisplayControl(byte weapon, byte muzzle, byte grip);
        int DisplayMobility(byte weapon, byte muzzle);
        bool OfferSettingsApply(int changed);
    }
}

using System;

namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        public bool RememberPage(int previous, int next) => previous != next;
        public int FriendOrder(string presence, string relation) =>
            (presence == "offline" ? 2 : 0) + (relation == "outgoing" ? 1 : 0);
        public bool MatchesContact(string name, string uid, string filter) =>
            string.IsNullOrEmpty(filter) || Matches(name, filter) || Matches(uid, filter);
        public int QuickJoinPriority(int occupied, int capacity) => occupied;
        public bool ShowMatchNavigation(bool home, bool social, bool modal) => !modal && (!home || social);
        public int EstimateWait(int estimate, int defaultSeconds, int maxSeconds) =>
            estimate > 0 ? Math.Min(maxSeconds, estimate) : defaultSeconds;
        public bool OfferSettingsApply(int changed) => changed > 0;
    }
}

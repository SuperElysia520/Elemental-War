using System;

namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        public int PaletteSize(int slot) => slot == 0 ? 4 : 5;
        public bool ShowDraftActions(bool editable, bool dirty) => editable && dirty;

        public int DisplayControl(byte weapon, byte muzzle, byte grip)
        {
            int score = weapon == 2 ? 54 : weapon == 1 ? 82 : 76;
            return Math.Max(10, Math.Min(99, score + (muzzle == 1 ? 8 : 0) + (grip == 1 ? 4 : 0)));
        }

        public int DisplayMobility(byte weapon, byte muzzle)
        {
            int score = weapon == 2 ? 64 : weapon == 1 ? 94 : 82;
            return Math.Max(10, Math.Min(99, score - (muzzle == 1 ? 3 : 0)));
        }
    }
}

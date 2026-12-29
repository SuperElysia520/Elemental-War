namespace FPS.HotUpdate
{
    public sealed partial class RoomCaption
    {
        private static void SetTraining(FPS.Contracts.DisplayLabels labels)
        {
            labels.Hits = "命中 ";
            labels.Heads = "  ·  爆头 ";
            labels.NoHit = "单发伤害: --";
            labels.HeadDamage = "爆头伤害: ";
            labels.BodyDamage = "躯干伤害: ";
            labels.Moving = "移动靶: ";
        }
    }
}

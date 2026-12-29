using UnityEngine;

namespace FPS.UI
{
    /// <summary>武器面板六维属性条与标签计算快照（Data 只读结构）。</summary>
    internal readonly struct WeaponPanelStatSnapshot
    {
        public string DamageText { get; }
        public float DamageRatio { get; }
        public string RpmText { get; }
        public float RpmRatio { get; }
        public string RangeText { get; }
        public float RangeRatio { get; }
        public string AdsText { get; }
        public float AdsRatio { get; }
        public string ControlText { get; }
        public float ControlRatio { get; }
        public string MobilityText { get; }
        public float MobilityRatio { get; }
        public string FireModeTag { get; }
        public string ChamberTag { get; }

        public WeaponPanelStatSnapshot(
            string damageText, float damageRatio, string rpmText, float rpmRatio,
            string rangeText, float rangeRatio, string adsText, float adsRatio,
            string controlText, float controlRatio, string mobilityText, float mobilityRatio,
            string fireModeTag, string chamberTag)
        {
            DamageText = damageText; DamageRatio = damageRatio;
            RpmText = rpmText; RpmRatio = rpmRatio;
            RangeText = rangeText; RangeRatio = rangeRatio;
            AdsText = adsText; AdsRatio = adsRatio;
            ControlText = controlText; ControlRatio = controlRatio;
            MobilityText = mobilityText; MobilityRatio = mobilityRatio;
            FireModeTag = fireModeTag; ChamberTag = chamberTag;
        }
    }

    /// <summary>配件改装摘要栏三胶囊文案快照（Data 只读结构）。</summary>
    internal readonly struct AttachmentSummarySnapshot
    {
        public string Title { get; }
        public string PillA { get; }
        public string PillB { get; }
        public string PillC { get; }
        public bool HighlightPositivePill { get; }

        public AttachmentSummarySnapshot(string title, string pillA, string pillB, string pillC, bool highlightPositivePill)
        {
            Title = title;
            PillA = pillA;
            PillB = pillB;
            PillC = pillC;
            HighlightPositivePill = highlightPositivePill;
        }
    }

    /// <summary>弹道诊断子面板摘要快照（Data 只读结构）。</summary>
    internal readonly struct BallisticsSummarySnapshot
    {
        public byte PrimaryWeaponId { get; }
        public string PrimaryTitle { get; }
        public string PrimaryMods { get; }
        public string SidearmTitle { get; }
        public string SidearmMods { get; }
        public string HipSpread { get; }
        public string AdsAccuracy { get; }
        public string Capacity { get; }
        public string FireMode { get; }
        public string MuzzleVelocity { get; }

        public BallisticsSummarySnapshot(
            byte primaryWeaponId, string primaryTitle, string primaryMods,
            string sidearmTitle, string sidearmMods, string hipSpread,
            string adsAccuracy, string capacity, string fireMode, string muzzleVelocity)
        {
            PrimaryWeaponId = primaryWeaponId; PrimaryTitle = primaryTitle; PrimaryMods = primaryMods;
            SidearmTitle = sidearmTitle; SidearmMods = sidearmMods; HipSpread = hipSpread;
            AdsAccuracy = adsAccuracy; Capacity = capacity; FireMode = fireMode; MuzzleVelocity = muzzleVelocity;
        }
    }

    /// <summary>军械库武器六维评分、配件增益胶囊与弹道文案纯逻辑计算器（Logic 层，零 MonoBehaviour 依赖）。</summary>
    internal static class WeaponStatCalculator
    {
        public static WeaponPanelStatSnapshot EvaluateWeaponStats(byte weaponId, byte muzzleId, byte underbarrelId, FPS.Contracts.ILobbyPresentation rules = null)
        {
            PvpWeaponDefinition definition = PvpWeaponCatalog.Get(weaponId);
            float damage = definition != null ? definition.damage : 25f;
            float roundsPerMinute = definition != null ? definition.roundsPerMinute : 800f;
            float range = definition != null ? definition.range : 300f;
            float adsSeconds = WeaponLoadoutRules.EffectiveAimDuration(definition, muzzleId);

            int controlBonus = (muzzleId == 1 ? 8 : 0) + (underbarrelId == 1 ? 4 : 0);
            int controlScore = rules?.DisplayControl(weaponId, muzzleId, underbarrelId) ?? Mathf.Clamp(ResolveBaseControlScore(weaponId) + controlBonus, 10, 99);
            int mobilityPenalty = muzzleId == 1 ? 3 : 0;
            int mobilityScore = rules?.DisplayMobility(weaponId, muzzleId) ?? Mathf.Clamp(ResolveBaseMobilityScore(weaponId) - mobilityPenalty, 10, 99);
            int magazineSize = definition != null ? definition.magazineCapacity : 30;
            float adsNormalized = Mathf.Clamp01(1f - (adsSeconds - 0.14f) / 0.25f);

            return new WeaponPanelStatSnapshot(
                Mathf.RoundToInt(damage).ToString(), damage / 120f,
                Mathf.RoundToInt(roundsPerMinute).ToString(), roundsPerMinute / 1050f,
                rules?.StatValue(2, Mathf.RoundToInt(range).ToString(), "m") ?? Mathf.RoundToInt(range) + "m", range / 750f,
                rules?.StatValue(3, adsSeconds.ToString("0.00"), "s") ?? adsSeconds.ToString("0.00") + "s", adsNormalized,
                controlScore.ToString(), controlScore / 100f,
                mobilityScore.ToString(), mobilityScore / 100f,
                ResolveWeaponTabFireMode(weaponId),
                magazineSize + "+1 膛内留弹");
        }

        public static AttachmentSummarySnapshot EvaluateOpticSummary(byte weaponId, byte sightId, byte muzzleId)
        {
            float adsSeconds = WeaponLoadoutRules.EffectiveAimDuration(PvpWeaponCatalog.Get(weaponId), muzzleId);
            string title = WeaponLoadoutRules.SightNames[sightId] + " · " + ResolveSightZoomDescription(sightId);
            string pillA = "瞄准视野 " + ResolveSightFovLabel(sightId);
            string pillB = ResolveSightBenefitLabel(sightId);
            string pillC = "开镜耗时 " + adsSeconds.ToString("0.00") + "s";
            return new AttachmentSummarySnapshot(title, pillA, pillB, pillC, sightId != 0);
        }

        public static AttachmentSummarySnapshot EvaluateMuzzleSummary(byte muzzleId)
        {
            if (muzzleId == 1)
            {
                return new AttachmentSummarySnapshot(
                    "战术消音器 · 隐蔽消焰降噪",
                    "声音暴露 -45%",
                    "后坐力 -10% · 初速 +5%",
                    "开镜耗时 +0.02s",
                    true);
            }
            return new AttachmentSummarySnapshot(
                "标准制退器 · 均衡原厂制式",
                "标准枪口焰",
                "开镜响应 0.20s",
                "机动性 无惩罚",
                false);
        }

        public static AttachmentSummarySnapshot EvaluateUnderbarrelSummary(byte underbarrelId)
        {
            if (underbarrelId == 1)
            {
                return new AttachmentSummarySnapshot(
                    "激光指示器 · 近战腰射强化",
                    "局内 [T] 自由开关",
                    "腰射散布 -25%",
                    "切枪移速 无惩罚",
                    true);
            }
            return new AttachmentSummarySnapshot(
                "无下挂 · 极简轻量导轨",
                "零可见光束暴露",
                "标准腰射散布",
                "保持最高轻便度",
                false);
        }

        public static BallisticsSummarySnapshot EvaluateBallistics(PvpLoadoutData current, byte editingSlot, byte activeWeaponId, byte muzzleId, byte underbarrelId)
        {
            byte primaryId = current.primaryWeaponId == 2 ? (byte)2 : (byte)0;
            string primaryMods = WeaponLoadoutRules.SightShortNames[current.primarySightId] + "  ·  " +
                                 WeaponLoadoutRules.MuzzleShortNames[WeaponLoadoutRules.PrimaryMuzzle(current)] + "  ·  " +
                                 WeaponLoadoutRules.UnderbarrelShortNames[WeaponLoadoutRules.PrimaryUnderbarrel(current)];
            string sidearmMods = WeaponLoadoutRules.SightShortNames[current.sidearmSightId] + "  ·  " +
                                 WeaponLoadoutRules.MuzzleShortNames[WeaponLoadoutRules.SidearmMuzzle(current)];

            PvpWeaponDefinition definition = PvpWeaponCatalog.Get(activeWeaponId);
            int magazineSize = definition != null ? definition.magazineCapacity : 30;
            int reserveAmmo = definition != null ? definition.reserveAmmo : 200;
            byte slotSight = WeaponLoadoutRules.SightForSlot(current, editingSlot);
            int velocity = Mathf.RoundToInt(WeaponLoadoutRules.EffectiveMuzzleVelocity(definition, muzzleId));

            return new BallisticsSummarySnapshot(
                primaryId,
                "[1] " + WeaponLoadoutRules.WeaponName(primaryId),
                primaryMods,
                "[2] 制式手枪",
                sidearmMods,
                underbarrelId == 1 ? "-25%" : "标准",
                slotSight == 5 ? "99.8%" : "99%",
                magazineSize + "+1 / " + reserveAmmo,
                ResolveBallisticsFireMode(activeWeaponId),
                velocity + " m/s");
        }

        public static string ResolvePrimaryCardBadge(bool isSelected, bool isSaved)
        {
            if (isSelected && !isSaved) return "试装中";
            return isSelected ? "已装备" : "可切换";
        }

        public static string ResolveAttachmentBadge(bool isSelected, bool isEquipped, bool isDefault)
        {
            if (isSelected && !isEquipped) return "试装中";
            if (isEquipped) return "已装配";
            return isDefault ? "默认" : "";
        }

        public static string ResolveReticleZoomTag(byte sightId)
        {
            if (sightId == 5) return "8.0X";
            if (sightId == 4) return "1.25X";
            return sightId == 0 ? "1.0X" : "1.15X";
        }

        public static string ResolveDragHint(ArsenalPreviewMode mode)
        {
            if (mode == ArsenalPreviewMode.FirstPerson) return "拖动查看视角";
            return mode == ArsenalPreviewMode.GunBench ? "拖动检视枪械" : "拖动旋转";
        }

        private static int ResolveBaseControlScore(byte weaponId)
        {
            if (weaponId == 2) return 54;
            return weaponId == 1 ? 82 : 76;
        }

        private static int ResolveBaseMobilityScore(byte weaponId)
        {
            if (weaponId == 2) return 64;
            return weaponId == 1 ? 94 : 82;
        }

        private static string ResolveWeaponTabFireMode(byte weaponId)
        {
            if (weaponId == 0) return "全自动 / 单发";
            return weaponId == 2 ? "栓动单发" : "半自动连射";
        }

        private static string ResolveBallisticsFireMode(byte weaponId)
        {
            if (weaponId == 0) return "全自动 / 单发";
            return weaponId == 2 ? "栓动单发" : "半自动";
        }

        private static string ResolveSightZoomDescription(byte sightId)
        {
            if (sightId == 5) return "8.0x 远距高倍";
            if (sightId == 4) return "1.25x 宽幅视野";
            return sightId == 0 ? "1.0x 标准机械基线" : "1.15x 快速反射红点";
        }

        private static string ResolveSightFovLabel(byte sightId)
        {
            if (sightId == 5) return "15°";
            if (sightId == 4) return "45°";
            return sightId == 2 ? "40°" : "55°";
        }

        private static string ResolveSightBenefitLabel(byte sightId)
        {
            if (sightId == 5) return "远距精度 +35%";
            return sightId == 0 ? "无遮挡开阔视野" : "目标捕获 +15%";
        }
    }
}

namespace FPS.Training
{
    /// <summary>靶场会话内临时换枪与配件组装逻辑（Logic 层纯 C#）：基于大厅配装快照派生临时配装且不篡改云端档案。</summary>
    public sealed class TrainingLoadoutOverrideLogic
    {
        private PvpLoadoutData _savedBaseline;
        private PvpLoadoutData _workingLoadout;

        public PvpLoadoutData CurrentLoadout => _workingLoadout;

        /// <summary>以玩家进入靶场时的已保存档案配装作为初始基线，由靶场组合根初始化时调用。</summary>
        public void InitializeFromProfile(PvpLoadoutData profileLoadout)
        {
            _savedBaseline = profileLoadout.Sanitized();
            _workingLoadout = _savedBaseline;
        }

        /// <summary>切换主武器槽位的枪械编号（0 突击步枪 / 2 狙击步枪），由靶场快捷换枪面板调用。</summary>
        public PvpLoadoutData SetPrimaryWeapon(byte primaryWeaponId)
        {
            _workingLoadout = WeaponLoadoutRules.SetPrimaryWeapon(_workingLoadout, primaryWeaponId);
            return _workingLoadout;
        }

        /// <summary>切换指定槽位（0 主武器 / 1 副武器）装配的光学瞄具编号，由靶场快捷换枪面板调用。</summary>
        public PvpLoadoutData SetSight(byte slot, byte sightId)
        {
            _workingLoadout = WeaponLoadoutRules.SetSight(_workingLoadout, slot, sightId);
            return _workingLoadout;
        }

        /// <summary>切换指定槽位（0 主武器 / 1 副武器）装配的枪口装置编号，由靶场快捷换枪面板调用。</summary>
        public PvpLoadoutData SetMuzzle(byte slot, byte muzzleId)
        {
            _workingLoadout = WeaponLoadoutRules.SetMuzzle(_workingLoadout, slot, muzzleId);
            return _workingLoadout;
        }

        /// <summary>切换指定槽位（0 主武器 / 1 副武器）装配的战术下挂编号，由靶场快捷换枪面板调用。</summary>
        public PvpLoadoutData SetUnderbarrel(byte slot, byte underbarrelId)
        {
            _workingLoadout = WeaponLoadoutRules.SetUnderbarrel(_workingLoadout, slot, underbarrelId);
            return _workingLoadout;
        }

        /// <summary>切换至玩家配装档案中的指定预设槽（0 / 1 / 2），由靶场快捷换枪面板调用。</summary>
        public PvpLoadoutData SelectPreset(int presetIndex)
        {
            _workingLoadout = WeaponLoadoutRules.SelectPreset(_workingLoadout, presetIndex);
            return _workingLoadout;
        }

        /// <summary>一键恢复为进入靶场时从大厅携带的原始保存配装，由靶场快捷换枪面板重置按钮调用。</summary>
        public PvpLoadoutData ResetToSavedBaseline()
        {
            _workingLoadout = _savedBaseline;
            return _workingLoadout;
        }
    }
}

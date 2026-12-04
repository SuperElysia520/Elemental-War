using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace FPS.Settings
{
    /// <summary>应用玩家保存的键鼠/滚轮改键绑定并维护按住/切换动作锁存状态（热路径零 GC）。</summary>
    public sealed class SettingsPlayerInput : IDisposable
    {
        private readonly MyInputSystem _source;
        private readonly InputAction _reload = new InputAction("ConfiguredReload", InputActionType.Button);
        private readonly InputAction _crouch = new InputAction("ConfiguredCrouch", InputActionType.Button);
        private readonly InputAction _leanLeft = new InputAction("ConfiguredLeanLeft", InputActionType.Button);
        private readonly InputAction _leanRight = new InputAction("ConfiguredLeanRight", InputActionType.Button);
        private readonly InputAction _fireMode = new InputAction("ConfiguredFireMode", InputActionType.Button);
        private readonly InputAction _primaryWeapon = new InputAction("ConfiguredPrimaryWeapon", InputActionType.Button);
        private readonly InputAction _secondaryWeapon = new InputAction("ConfiguredSecondaryWeapon", InputActionType.Button);
        private readonly InputAction _quickSwitch = new InputAction("ConfiguredQuickSwitch", InputActionType.Button);
        private readonly InputAction _laserToggle = new InputAction("ConfiguredLaserToggle", InputActionType.Button);
        private readonly InputAction _inspectWeapon = new InputAction("ConfiguredInspectWeapon", InputActionType.Button);
        private readonly InputAction _scoreboard = new InputAction("ConfiguredScoreboard", InputActionType.Button);
        private readonly InputAction[] _allExtendedActions;

        private string _fireModePath = "<Keyboard>/v", _primaryPath = "<Keyboard>/1", _secondaryPath = "<Keyboard>/2";
        private string _quickSwitchPath = SettingsBindingRules.SCROLL_ANY_PATH;
        private string _laserPath = "<Keyboard>/t", _inspectPath = "<Keyboard>/f", _scoreboardPath = "<Keyboard>/tab";
        private bool _isEnabled, _aimLatch, _sprintLatch, _crouchLatch, _scoreboardLatch;
        private int _leanLatch;

        public bool Aim { get; private set; }
        public bool Sprint { get; private set; }
        public bool Crouch { get; private set; }
        public bool Scoreboard { get; private set; }
        public int LeanDirection { get; private set; }
        public bool ReloadPressed => _isEnabled && _reload.WasPressedThisFrame();
        public bool FireModePressed => CheckTriggered(_fireMode, _fireModePath);
        public bool PrimaryWeaponPressed => CheckTriggered(_primaryWeapon, _primaryPath);
        public bool SecondaryWeaponPressed => CheckTriggered(_secondaryWeapon, _secondaryPath);
        public bool QuickSwitchPressed => CheckTriggered(_quickSwitch, _quickSwitchPath);
        public bool LaserTogglePressed => CheckTriggered(_laserToggle, _laserPath);
        public bool InspectPressed => CheckTriggered(_inspectWeapon, _inspectPath);

        /// <summary>绑定底层输入源并订阅全局设置变更，由本地角色控制器初始化时调用，会立即应用当前保存键位。</summary>
        public SettingsPlayerInput(MyInputSystem input)
        {
            _source = input;
            _allExtendedActions = new[]
            {
                _reload, _crouch, _leanLeft, _leanRight, _fireMode,
                _primaryWeapon, _secondaryWeapon, _quickSwitch, _laserToggle, _inspectWeapon, _scoreboard
            };
            InitializeDefaultBindings();
            Apply(GameSettingsService.Current);
            GameSettingsService.Changed += Apply;
        }

        private void InitializeDefaultBindings()
        {
            _reload.AddBinding("<Keyboard>/r"); _crouch.AddBinding("<Keyboard>/leftCtrl");
            _leanLeft.AddBinding("<Keyboard>/q"); _leanRight.AddBinding("<Keyboard>/e");
            _fireMode.AddBinding("<Keyboard>/v"); _primaryWeapon.AddBinding("<Keyboard>/1");
            _secondaryWeapon.AddBinding("<Keyboard>/2"); _quickSwitch.AddBinding("<Keyboard>/q");
            _laserToggle.AddBinding("<Keyboard>/t"); _inspectWeapon.AddBinding("<Keyboard>/f");
            _scoreboard.AddBinding("<Keyboard>/tab");
        }

        /// <summary>启用全部扩展键位动作监听，由本地角色控制器在激活输入时调用。</summary>
        public void Enable() { _isEnabled = true; SetActionsEnabled(true); }

        /// <summary>停用扩展键位动作监听并清空锁存状态，由角色控制器禁用或打开覆盖界面时调用。</summary>
        public void Disable() { _isEnabled = false; SetActionsEnabled(false); Reset(); }

        private void SetActionsEnabled(bool shouldEnable)
        {
            for (int i = 0; i < _allExtendedActions.Length; i++)
            {
                if (shouldEnable) _allExtendedActions[i].Enable();
                else _allExtendedActions[i].Disable();
            }
        }

        /// <summary>每帧采样瞄准、疾跑、下蹲、探头与计分板的按住/切换状态，由角色控制器每帧调用，热路径零 GC。</summary>
        public void Tick(bool isActive)
        {
            if (!isActive) { Reset(); return; }
            GameSettingsData data = GameSettingsService.Current;
            Aim = EvaluateMode(_source.Player.IsAiming, data.aimMode, ref _aimLatch);
            Sprint = EvaluateMode(_source.Player.IsSprint, data.sprintMode, ref _sprintLatch);
            Crouch = EvaluateMode(_crouch, data.crouchMode, ref _crouchLatch);
            Scoreboard = EvaluateButtonOrScrollMode(_scoreboard, _scoreboardPath, data.scoreboardMode, ref _scoreboardLatch);
            UpdateLeanState(data.leanMode);
        }

        private bool CheckTriggered(InputAction action, string path)
        {
            if (!_isEnabled) return false;
            if (!SettingsBindingRules.IsScrollBinding(path)) return action.WasPressedThisFrame();
            Mouse mouse = Mouse.current;
            return mouse != null && SettingsBindingRules.IsScrollTriggered(path, mouse.scroll.ReadValue().y);
        }

        private bool EvaluateButtonOrScrollMode(InputAction action, string path, int mode, ref bool latch)
        {
            if (!SettingsBindingRules.IsScrollBinding(path)) return EvaluateMode(action, mode, ref latch);
            bool isScrolled = CheckTriggered(action, path);
            if (mode == 0) { latch = false; return isScrolled; }
            if (isScrolled) latch = !latch;
            return latch;
        }

        private void UpdateLeanState(int leanMode)
        {
            if (leanMode == 0)
            {
                _leanLatch = 0;
                bool isLeft = _leanLeft.IsPressed();
                bool isRight = _leanRight.IsPressed();
                LeanDirection = isLeft == isRight ? 0 : (isRight ? 1 : -1);
                return;
            }
            if (_leanLeft.WasPressedThisFrame()) _leanLatch = _leanLatch == -1 ? 0 : -1;
            if (_leanRight.WasPressedThisFrame()) _leanLatch = _leanLatch == 1 ? 0 : 1;
            LeanDirection = _leanLatch;
        }

        private static bool EvaluateMode(InputAction action, int mode, ref bool latch)
        {
            if (mode == 0) { latch = false; return action.IsPressed(); }
            if (action.WasPressedThisFrame()) latch = !latch;
            return latch;
        }

        /// <summary>强制取消瞄准锁存状态，由换弹或切枪打断瞄准时调用。</summary>
        public void CancelAim() { _aimLatch = false; Aim = false; }

        /// <summary>强制取消疾跑锁存状态，由开镜、射击或停止移动时调用。</summary>
        public void CancelSprint() { _sprintLatch = false; Sprint = false; }

        /// <summary>强制取消探头锁存状态，由疾跑或状态重置时调用。</summary>
        public void CancelLean() { _leanLatch = 0; LeanDirection = 0; }

        /// <summary>清空所有动作锁存与当前输出状态，由重生、禁用或改键重绑后调用。</summary>
        public void Reset()
        {
            _aimLatch = _sprintLatch = _crouchLatch = _scoreboardLatch = false;
            Aim = Sprint = Crouch = Scoreboard = false;
            _leanLatch = 0; LeanDirection = 0;
        }

        private void Apply(GameSettingsData data)
        {
            bool wasActive = _source.Player.enabled;
            _source.Player.Disable();
            InputBindingOverrideApplier.ApplyMoveOverrides(_source.Player.Move, data);
            InputBindingOverrideApplier.OverrideKeyboardOrMouse(_source.Player.Fire, data.kb_fire);
            InputBindingOverrideApplier.OverrideKeyboardOrMouse(_source.Player.IsAiming, data.kb_aim);
            InputBindingOverrideApplier.OverrideKeyboardOrMouse(_source.Player.IsSprint, data.kb_sprint);
            InputBindingOverrideApplier.OverrideKeyboardOrMouse(_source.Player.IsJumping, data.kb_jump);
            InputBindingOverrideApplier.ApplySingleOverride(_reload, data.kb_reload);
            InputBindingOverrideApplier.ApplySingleOverride(_crouch, data.kb_crouch);
            InputBindingOverrideApplier.ApplySingleOverride(_leanLeft, data.kb_leanLeft);
            InputBindingOverrideApplier.ApplySingleOverride(_leanRight, data.kb_leanRight);
            _fireModePath = InputBindingOverrideApplier.ApplySingleOverride(_fireMode, data.kb_fireMode);
            _primaryPath = InputBindingOverrideApplier.ApplySingleOverride(_primaryWeapon, data.kb_primaryWeapon);
            _secondaryPath = InputBindingOverrideApplier.ApplySingleOverride(_secondaryWeapon, data.kb_secondaryWeapon);
            _quickSwitchPath = InputBindingOverrideApplier.ApplySingleOverride(_quickSwitch, data.kb_quickSwitch);
            _laserPath = InputBindingOverrideApplier.ApplySingleOverride(_laserToggle, data.kb_laser);
            _inspectPath = InputBindingOverrideApplier.ApplySingleOverride(_inspectWeapon, data.kb_inspect);
            _scoreboardPath = InputBindingOverrideApplier.ApplySingleOverride(_scoreboard, data.kb_scoreboard);
            Reset();
            if (wasActive) _source.Player.Enable();
        }

        /// <summary>退订设置变更事件并释放全部输入动作实例，由宿主控制器销毁时调用。</summary>
        public void Dispose()
        {
            GameSettingsService.Changed -= Apply;
            for (int i = 0; i < _allExtendedActions.Length; i++)
                _allExtendedActions[i].Dispose();
        }

        /// <summary>转发至纯规则层判定路径是否为系统保留键，供改键界面调用，无副作用。</summary>
        public static bool Reserved(string path) => SettingsBindingRules.IsReserved(path);
        /// <summary>转发至纯规则层校验键鼠及滚轮绑定路径合法性，供设置面板改键监听调用，无副作用。</summary>
        public static bool ValidBinding(string path) => SettingsBindingRules.IsValidBinding(path);
        /// <summary>转发至纯规则层挑选未占用的后备键位，供冲突回退调用，无副作用。</summary>
        public static string AvailableFallback(HashSet<string> used) => SettingsBindingRules.FindAvailableFallback(used);
        /// <summary>转发至纯规则层格式化键帽显示名，供设置面板与编辑器构建器调用，无副作用。</summary>
        public static string DisplayName(string path) => SettingsBindingRules.FormatDisplayName(path);
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS.Settings
{
    /// <summary>应用玩家保存的键鼠改键绑定并维护按住/切换动作锁存状态。</summary>
    public sealed class SettingsPlayerInput : IDisposable
    {
        private readonly MyInputSystem _source;
        private readonly InputAction _reload = new InputAction("ConfiguredReload", InputActionType.Button);
        private readonly InputAction _crouch = new InputAction("ConfiguredCrouch", InputActionType.Button);
        private readonly InputAction _leanLeft = new InputAction("ConfiguredLeanLeft", InputActionType.Button);
        private readonly InputAction _leanRight = new InputAction("ConfiguredLeanRight", InputActionType.Button);
        private bool _enabled, _aimLatch, _sprintLatch, _crouchLatch;
        private int _leanLatch;

        public bool Aim { get; private set; }
        public bool Sprint { get; private set; }
        public bool Crouch { get; private set; }
        public int LeanDirection { get; private set; }
        public bool ReloadPressed => _enabled && _reload.WasPressedThisFrame();

        /// <summary>绑定底层输入源并订阅全局设置变更，由本地角色控制器初始化时调用。</summary>
        public SettingsPlayerInput(MyInputSystem input)
        {
            _source = input;
            _reload.AddBinding("<Keyboard>/r");
            _crouch.AddBinding("<Keyboard>/leftCtrl");
            _leanLeft.AddBinding("<Keyboard>/q");
            _leanRight.AddBinding("<Keyboard>/e");
            Apply(GameSettingsService.Current);
            GameSettingsService.Changed += Apply;
        }

        /// <summary>启用扩展键位动作监听，由本地角色控制器在激活输入时调用。</summary>
        public void Enable()
        {
            _enabled = true;
            _reload.Enable();
            _crouch.Enable();
            _leanLeft.Enable();
            _leanRight.Enable();
        }

        /// <summary>停用扩展键位动作监听并清空锁存状态，由角色控制器禁用或打开覆盖界面时调用。</summary>
        public void Disable()
        {
            _enabled = false;
            _reload.Disable();
            _crouch.Disable();
            _leanLeft.Disable();
            _leanRight.Disable();
            Reset();
        }

        /// <summary>每帧采样瞄准、疾跑、下蹲与探头的按住/切换状态，由本地角色控制器每帧调用。</summary>
        public void Tick(bool active)
        {
            if (!active)
            {
                Reset();
                return;
            }

            GameSettingsData data = GameSettingsService.Current;
            Aim = EvaluateMode(_source.Player.IsAiming, data.aimMode, ref _aimLatch);
            Sprint = EvaluateMode(_source.Player.IsSprint, data.sprintMode, ref _sprintLatch);
            Crouch = EvaluateMode(_crouch, data.crouchMode, ref _crouchLatch);
            UpdateLeanState(data.leanMode);
        }

        private void UpdateLeanState(int leanMode)
        {
            if (leanMode == 0)
            {
                _leanLatch = 0;
                bool left = _leanLeft.IsPressed();
                bool right = _leanRight.IsPressed();
                LeanDirection = left == right ? 0 : (right ? 1 : -1);
                return;
            }

            if (_leanLeft.WasPressedThisFrame()) _leanLatch = _leanLatch == -1 ? 0 : -1;
            if (_leanRight.WasPressedThisFrame()) _leanLatch = _leanLatch == 1 ? 0 : 1;
            LeanDirection = _leanLatch;
        }

        private static bool EvaluateMode(InputAction action, int mode, ref bool latch)
        {
            if (mode == 0)
            {
                latch = false;
                return action.IsPressed();
            }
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
            _aimLatch = _sprintLatch = _crouchLatch = Aim = Sprint = Crouch = false;
            _leanLatch = 0;
            LeanDirection = 0;
        }

        private void Apply(GameSettingsData data)
        {
            bool wasActive = _source.Player.enabled;
            _source.Player.Disable();
            ApplyMoveOverrides(_source.Player.Move, data);
            OverrideKeyboardOrMouse(_source.Player.Fire, data.kb_fire);
            OverrideKeyboardOrMouse(_source.Player.IsAiming, data.kb_aim);
            OverrideKeyboardOrMouse(_source.Player.IsSprint, data.kb_sprint);
            OverrideKeyboardOrMouse(_source.Player.IsJumping, data.kb_jump);
            _reload.ApplyBindingOverride(0, data.kb_reload);
            _crouch.ApplyBindingOverride(0, data.kb_crouch);
            _leanLeft.ApplyBindingOverride(0, data.kb_leanLeft);
            _leanRight.ApplyBindingOverride(0, data.kb_leanRight);
            Reset();
            if (wasActive) _source.Player.Enable();
        }

        private static void ApplyMoveOverrides(InputAction moveAction, GameSettingsData data)
        {
            for (int i = 0; i < moveAction.bindings.Count; i++)
            {
                InputBinding binding = moveAction.bindings[i];
                if (!binding.isPartOfComposite || !binding.path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase))
                    continue;
                string path = binding.name == "up" ? data.kb_forward
                    : binding.name == "down" ? data.kb_back
                    : binding.name == "left" ? data.kb_left : data.kb_right;
                moveAction.ApplyBindingOverride(i, path);
            }
        }

        private static void OverrideKeyboardOrMouse(InputAction action, string path)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                string existing = action.bindings[i].path;
                if (existing.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase) ||
                    existing.StartsWith("<Mouse>", StringComparison.OrdinalIgnoreCase))
                {
                    action.ApplyBindingOverride(i, path);
                }
            }
        }

        /// <summary>退订设置变更事件并释放输入动作实例，由宿主控制器销毁时调用。</summary>
        public void Dispose()
        {
            GameSettingsService.Changed -= Apply;
            _reload.Dispose();
            _crouch.Dispose();
            _leanLeft.Dispose();
            _leanRight.Dispose();
        }

        /// <summary>转发至纯规则层判定路径是否为系统保留键，供改键界面调用。</summary>
        public static bool Reserved(string path) => SettingsBindingRules.IsReserved(path);

        /// <summary>转发至纯规则层校验键鼠绑定路径合法性，供设置面板改键监听调用。</summary>
        public static bool ValidBinding(string path) => SettingsBindingRules.IsValidBinding(path);

        /// <summary>转发至纯规则层挑选未占用的后备键位，供冲突回退调用。</summary>
        public static string AvailableFallback(HashSet<string> used) => SettingsBindingRules.FindAvailableFallback(used);

        /// <summary>转发至纯规则层格式化键帽显示名，供设置面板与编辑器构建器调用。</summary>
        public static string DisplayName(string path) => SettingsBindingRules.FormatDisplayName(path);
    }

    /// <summary>在保持脚底贴地的前提下平滑缩放角色胶囊体高度，并在头顶受阻时阻止起立。</summary>
    public sealed class SettingsCrouch
    {
        private readonly CharacterController _controller;
        private readonly float _standingHeight, _crouchHeight, _stepOffset, _smoothTime;
        private readonly Vector3 _standingCenter;
        private readonly Collider[] _overlaps = new Collider[32];
        private float _heightVelocity;

        public bool IsCrouching { get; private set; }
        public float StandingHeight => _standingHeight;
        public float CrouchHeight => _crouchHeight;

        public float CrouchFraction
        {
            get
            {
                if (_controller == null) return IsCrouching ? 1f : 0f;
                float delta = _standingHeight - _crouchHeight;
                return delta > 0.0001f ? Mathf.Clamp01((_standingHeight - _controller.height) / delta) : (IsCrouching ? 1f : 0f);
            }
        }

        public float EyeDrop => _standingHeight * 0.36f * CrouchFraction;

        /// <summary>记录角色站立基准胶囊体尺寸并计算目标下蹲高度，由角色控制器初始化时调用。</summary>
        public SettingsCrouch(CharacterController controller, float targetCrouchHeight = -1f, float smoothTime = 0.13f)
        {
            _controller = controller;
            _smoothTime = Mathf.Max(0.001f, smoothTime);
            if (_controller == null) return;
            _standingHeight = _controller.height;
            _standingCenter = _controller.center;
            _stepOffset = _controller.stepOffset;
            float minHeight = _controller.radius * 2f + 0.01f;
            _crouchHeight = targetCrouchHeight > 0f
                ? Mathf.Clamp(targetCrouchHeight, minHeight, _standingHeight)
                : Mathf.Max(minHeight, _standingHeight * 0.6f);
        }

        /// <summary>立即切换下蹲或站立胶囊体高度（无平滑过渡），由重生或远端状态瞬时同步调用。</summary>
        public void Apply(bool desired, bool checkCeiling = true)
        {
            if (_controller == null) return;
            if (!desired && IsCrouching && checkCeiling && !CanStand()) return;
            IsCrouching = desired;
            _heightVelocity = 0f;
            SetHeight(desired ? _crouchHeight : _standingHeight);
        }

        /// <summary>按帧平滑推进下蹲与站立胶囊体高度过渡，由角色控制器每帧调用。</summary>
        public void Tick(bool desired, float deltaTime, bool checkCeiling = true)
        {
            if (_controller == null) return;
            if (desired) IsCrouching = true;
            else if (IsCrouching && (!checkCeiling || CanStand())) IsCrouching = false;

            float target = IsCrouching ? _crouchHeight : _standingHeight;
            float next = deltaTime > 0f
                ? Mathf.SmoothDamp(_controller.height, target, ref _heightVelocity, _smoothTime, Mathf.Infinity, deltaTime)
                : target;
            if (Mathf.Abs(next - target) < 0.0005f)
            {
                next = target;
                _heightVelocity = 0f;
            }
            SetHeight(next);
        }

        private void SetHeight(float height)
        {
            _controller.stepOffset = Mathf.Min(_stepOffset, height * 0.45f);
            _controller.height = height;
            _controller.center = _standingCenter - Vector3.up * (_standingHeight - height) * 0.5f;
        }

        private bool CanStand()
        {
            Transform root = _controller.transform;
            float horizontalScale = Mathf.Max(Mathf.Abs(root.lossyScale.x), Mathf.Abs(root.lossyScale.z));
            float radius = Mathf.Max(0.01f, _controller.radius * horizontalScale - 0.015f);
            float half = Mathf.Max(0f, _standingHeight * Mathf.Abs(root.lossyScale.y) * 0.5f - radius);
            Vector3 center = root.TransformPoint(_standingCenter);
            int count = Physics.OverlapCapsuleNonAlloc(
                center - root.up * half,
                center + root.up * half,
                radius,
                _overlaps,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (_overlaps[i] != null && _overlaps[i] != _controller && !_overlaps[i].transform.IsChildOf(root))
                    return false;
            }
            return count < _overlaps.Length;
        }
    }
}

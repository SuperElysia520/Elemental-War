using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS.Settings
{
    /// <summary>Applies saved keyboard/mouse bindings while preserving existing gamepad bindings.</summary>
    public sealed class SettingsPlayerInput : IDisposable
    {
        private readonly MyInputSystem source;
        private readonly InputAction reload = new InputAction("ConfiguredReload", InputActionType.Button);
        private readonly InputAction crouch = new InputAction("ConfiguredCrouch", InputActionType.Button);
        private readonly InputAction leanLeft = new InputAction("ConfiguredLeanLeft", InputActionType.Button);
        private readonly InputAction leanRight = new InputAction("ConfiguredLeanRight", InputActionType.Button);
        private bool enabled, aimLatch, sprintLatch, crouchLatch;
        private int leanLatch;
        public bool Aim { get; private set; }
        public bool Sprint { get; private set; }
        public bool Crouch { get; private set; }
        public int LeanDirection { get; private set; }
        public bool ReloadPressed => enabled && reload.WasPressedThisFrame();
        public SettingsPlayerInput(MyInputSystem input)
        {
            source = input;
            reload.AddBinding("<Keyboard>/r"); crouch.AddBinding("<Keyboard>/leftCtrl");
            leanLeft.AddBinding("<Keyboard>/q"); leanRight.AddBinding("<Keyboard>/e");
            Apply(GameSettingsService.Current);
            GameSettingsService.Changed += Apply;
        }
        public void Enable() { enabled = true; reload.Enable(); crouch.Enable(); leanLeft.Enable(); leanRight.Enable(); }
        public void Disable() { enabled = false; reload.Disable(); crouch.Disable(); leanLeft.Disable(); leanRight.Disable(); Reset(); }
        public void Tick(bool active)
        {
            if (!active) { Reset(); return; }
            var data = GameSettingsService.Current;
            Aim = Mode(source.Player.IsAiming, data.aimMode, ref aimLatch);
            Sprint = Mode(source.Player.IsSprint, data.sprintMode, ref sprintLatch);
            Crouch = Mode(crouch, data.crouchMode, ref crouchLatch);
            if (data.leanMode == 0)
            {
                leanLatch = 0;
                bool left = leanLeft.IsPressed(), right = leanRight.IsPressed();
                LeanDirection = left == right ? 0 : (right ? 1 : -1);
            }
            else
            {
                if (leanLeft.WasPressedThisFrame()) leanLatch = leanLatch == -1 ? 0 : -1;
                if (leanRight.WasPressedThisFrame()) leanLatch = leanLatch == 1 ? 0 : 1;
                LeanDirection = leanLatch;
            }
        }
        private static bool Mode(InputAction action, int mode, ref bool latch)
        {
            if (mode == 0) { latch = false; return action.IsPressed(); }
            if (action.WasPressedThisFrame()) latch = !latch;
            return latch;
        }
        public void CancelAim() { aimLatch = false; Aim = false; }
        public void CancelSprint() { sprintLatch = false; Sprint = false; }
        public void CancelLean() { leanLatch = 0; LeanDirection = 0; }
        public void Reset() { aimLatch = sprintLatch = crouchLatch = Aim = Sprint = Crouch = false; leanLatch = 0; LeanDirection = 0; }
        private void Apply(GameSettingsData data)
        {
            bool active = source.Player.enabled;
            source.Player.Disable();
            var move = source.Player.Move;
            for (int i = 0; i < move.bindings.Count; i++)
            {
                var b = move.bindings[i];
                if (!b.isPartOfComposite || !b.path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase)) continue;
                string path = b.name == "up" ? data.kb_forward : b.name == "down" ? data.kb_back : b.name == "left" ? data.kb_left : data.kb_right;
                move.ApplyBindingOverride(i, path);
            }
            Override(source.Player.Fire, data.kb_fire);
            Override(source.Player.IsAiming, data.kb_aim);
            Override(source.Player.IsSprint, data.kb_sprint);
            Override(source.Player.IsJumping, data.kb_jump);
            reload.ApplyBindingOverride(0, data.kb_reload);
            crouch.ApplyBindingOverride(0, data.kb_crouch);
            leanLeft.ApplyBindingOverride(0, data.kb_leanLeft);
            leanRight.ApplyBindingOverride(0, data.kb_leanRight);
            Reset();
            if (active) source.Player.Enable();
        }
        private static void Override(InputAction action, string path)
        {
            for (int i = 0; i < action.bindings.Count; i++)
                if (action.bindings[i].path.StartsWith("<Keyboard>", StringComparison.OrdinalIgnoreCase) || action.bindings[i].path.StartsWith("<Mouse>", StringComparison.OrdinalIgnoreCase))
                    action.ApplyBindingOverride(i, path);
        }
        public void Dispose()
        {
            GameSettingsService.Changed -= Apply;
            reload.Dispose(); crouch.Dispose(); leanLeft.Dispose(); leanRight.Dispose();
        }
        public static bool Reserved(string path) => path == "<Keyboard>/escape" || path == "<Keyboard>/tab" || path == "<Keyboard>/1" || path == "<Keyboard>/2" || path == "<Keyboard>/3" || path == "<Keyboard>/v";
        public static bool ValidBinding(string path)
        {
            if (string.IsNullOrEmpty(path) || Reserved(path)) return false;
            if (path.StartsWith("<Keyboard>/", StringComparison.Ordinal))
            {
                string name = path.Substring(11);
                // Validate names against the Input System's keyboard layout, even without an attached keyboard.
                var layout = InputSystem.LoadLayout("Keyboard");
                foreach (var control in layout.controls)
                    if (string.Equals(control.name.ToString(), name, StringComparison.OrdinalIgnoreCase)) return true;
                return false;
            }
            return path == "<Mouse>/leftButton" || path == "<Mouse>/rightButton" || path == "<Mouse>/middleButton" || path == "<Mouse>/forwardButton" || path == "<Mouse>/backButton";
        }
        public static string AvailableFallback(HashSet<string> used)
        {
            foreach (char c in "abcdefghijklmnopqrstuvwxyz")
            { string path = "<Keyboard>/" + c; if (!Reserved(path) && !used.Contains(path)) return path; }
            return "<Keyboard>/f12";
        }
        public static string DisplayName(string path)
        {
            switch (path)
            {
                case "<Mouse>/leftButton": return "LMB";
                case "<Mouse>/rightButton": return "RMB";
                case "<Mouse>/middleButton": return "MMB";
                case "<Mouse>/forwardButton": return "MOUSE 4";
                case "<Mouse>/backButton": return "MOUSE 5";
                case "<Keyboard>/leftShift": return "SHIFT";
                case "<Keyboard>/rightShift": return "R SHIFT";
                case "<Keyboard>/leftCtrl": return "CTRL";
                case "<Keyboard>/rightCtrl": return "R CTRL";
                case "<Keyboard>/leftAlt": return "ALT";
                case "<Keyboard>/rightAlt": return "R ALT";
                default: int slash = (path ?? "").LastIndexOf('/'); return slash >= 0 ? path.Substring(slash + 1).ToUpperInvariant() : "—";
            }
        }
    }

    /// <summary>Changes capsule height while keeping feet planted; a blocked ceiling prevents standing.</summary>
    public sealed class SettingsCrouch
    {
        private readonly CharacterController controller;
        private readonly float standingHeight, crouchHeight, stepOffset, smoothTime;
        private readonly Vector3 standingCenter;
        private readonly Collider[] overlaps = new Collider[32];
        private float heightVelocity;
        public bool IsCrouching { get; private set; }
        public float StandingHeight => standingHeight;
        public float CrouchHeight => crouchHeight;
        public float CrouchFraction
        {
            get
            {
                if (controller == null) return IsCrouching ? 1f : 0f;
                float delta = standingHeight - crouchHeight;
                return delta > 0.0001f ? Mathf.Clamp01((standingHeight - controller.height) / delta) : (IsCrouching ? 1f : 0f);
            }
        }
        public float EyeDrop => standingHeight * 0.36f * CrouchFraction;
        public SettingsCrouch(CharacterController controller, float targetCrouchHeight = -1f, float smoothTime = 0.13f)
        {
            this.controller = controller;
            this.smoothTime = Mathf.Max(0.001f, smoothTime);
            if (controller == null) return;
            standingHeight = controller.height; standingCenter = controller.center; stepOffset = controller.stepOffset;
            float minHeight = controller.radius * 2f + 0.01f;
            crouchHeight = targetCrouchHeight > 0f
                ? Mathf.Clamp(targetCrouchHeight, minHeight, standingHeight)
                : Mathf.Max(minHeight, standingHeight * 0.6f);
        }
        public void Apply(bool desired, bool checkCeiling = true)
        {
            if (controller == null) return;
            if (!desired && IsCrouching && checkCeiling && !CanStand()) return;
            IsCrouching = desired;
            heightVelocity = 0f;
            SetHeight(desired ? crouchHeight : standingHeight);
        }
        public void Tick(bool desired, float dt, bool checkCeiling = true)
        {
            if (controller == null) return;
            if (desired) IsCrouching = true;
            else if (IsCrouching && (!checkCeiling || CanStand())) IsCrouching = false;
            float target = IsCrouching ? crouchHeight : standingHeight;
            float next = dt > 0f
                ? Mathf.SmoothDamp(controller.height, target, ref heightVelocity, smoothTime, Mathf.Infinity, dt)
                : target;
            if (Mathf.Abs(next - target) < 0.0005f) { next = target; heightVelocity = 0f; }
            SetHeight(next);
        }
        private void SetHeight(float height)
        {
            controller.stepOffset = Mathf.Min(stepOffset, height * 0.45f);
            controller.height = height;
            controller.center = standingCenter - Vector3.up * (standingHeight - height) * 0.5f;
        }
        private bool CanStand()
        {
            var t = controller.transform;
            float scale = Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.z));
            float radius = Mathf.Max(0.01f, controller.radius * scale - 0.015f);
            float half = Mathf.Max(0, standingHeight * Mathf.Abs(t.lossyScale.y) * 0.5f - radius);
            Vector3 center = t.TransformPoint(standingCenter);
            int count = Physics.OverlapCapsuleNonAlloc(center - t.up * half, center + t.up * half, radius, overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (overlaps[i] != null && overlaps[i] != controller && !overlaps[i].transform.IsChildOf(t)) return false;
            return count < overlaps.Length;
        }
    }
}

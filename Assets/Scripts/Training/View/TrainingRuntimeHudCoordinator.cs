using System;
using FPS.Settings;
using UnityEngine.InputSystem;

namespace FPS.Training
{
    /// <summary>靶场快捷键动作回调组（控制轮询方法参数 ≤ 4 个，零每帧委托分配）。</summary>
    internal readonly struct TrainingShortcutCallbacks
    {
        public Action OnCycleSpeed { get; }
        public Action OnResetTargets { get; }
        public Action OnClearStats { get; }

        /// <summary>靶场组合根初始化时缓存三个快捷键回调，供后续轮询复用。</summary>
        public TrainingShortcutCallbacks(Action onCycleSpeed, Action onResetTargets, Action onClearStats)
        {
            OnCycleSpeed = onCycleSpeed;
            OnResetTargets = onResetTargets;
            OnClearStats = onClearStats;
        }
    }

    /// <summary>靶场组合根传入场景中的预制体实例，协调快捷键、菜单互斥和武器栏刷新。</summary>
    internal sealed class TrainingRuntimeHudCoordinator
    {
        private readonly TrainingStatsCardView _statsCard;
        private readonly TrainingArmoryOverlayView _armoryOverlay;
        private readonly PvpTacticalWeaponHudView _weaponHud;
        private readonly PvpMatchTelemetryHudView _telemetryHud;

        internal TrainingRuntimeHudCoordinator(TrainingStatsCardView statsCard, TrainingArmoryOverlayView armoryOverlay,
            PvpTacticalWeaponHudView weaponHud, PvpMatchTelemetryHudView telemetryHud)
        {
            _statsCard = statsCard;
            _armoryOverlay = armoryOverlay;
            _weaponHud = weaponHud;
            _telemetryHud = telemetryHud;
        }

        /// <summary>组合根每帧同步设置与整备台互斥状态，控制统计卡和遥测条显隐并返回遮挡状态。</summary>
        public bool EvaluateOverlaySuppression()
        {
            bool isSettingsOpen = InMatchOverlayRegistry.IsOverlayOpen;
            bool isArmoryOpen = _armoryOverlay.IsOpen;
            if (isSettingsOpen && isArmoryOpen)
            {
                _armoryOverlay.CloseArmory(false);
                isArmoryOpen = false;
            }
            if (_telemetryHud.gameObject.activeSelf == isArmoryOpen)
                _telemetryHud.gameObject.SetActive(!isArmoryOpen);
            bool isAnyOverlayOpen = isSettingsOpen || isArmoryOpen;
            _statsCard.SetOverlaySuppressed(isAnyOverlayOpen);
            return isAnyOverlayOpen;
        }

        /// <summary>组合根每帧轮询靶场快捷键，切换整备台或触发训练操作。</summary>
        public void PollShortcuts(PvpLoadoutData currentLoadout, byte activeSlot, in TrainingShortcutCallbacks callbacks)
        {
            if (InMatchOverlayRegistry.IsOverlayOpen) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.hKey.wasPressedThisFrame || kb.f1Key.wasPressedThisFrame)
            {
                _armoryOverlay.ToggleArmory(currentLoadout, activeSlot);
                return;
            }
            if (_armoryOverlay.IsOpen) return;

            if (kb.f2Key.wasPressedThisFrame) callbacks.OnCycleSpeed?.Invoke();
            if (kb.f3Key.wasPressedThisFrame) callbacks.OnResetTargets?.Invoke();
            if (kb.f4Key.wasPressedThisFrame) callbacks.OnClearStats?.Invoke();
        }

        /// <summary>组合根每帧根据菜单、存活和装备状态更新武器栏。</summary>
        public void RefreshWeaponHud(bool isAnyOverlayOpen, TrainingHostSessionHelper session, PvpWeaponRig localRig)
        {
            PvpLoadoutCombat loadout = session.LocalLoadout;
            bool canShow = !isAnyOverlayOpen && loadout != null && session.LocalCombat != null && !session.LocalCombat.IsDead.Value;
            if (_weaponHud.gameObject.activeSelf != canShow)
                _weaponHud.gameObject.SetActive(canShow);
            if (canShow)
                _weaponHud.Refresh(loadout, localRig, session.LocalBody);
        }

        /// <summary>组合根收到按钮选择时更新临时配装与持枪槽位，返回要应用的配装。</summary>
        public static PvpLoadoutData ApplyArmoryChoice(
            TrainingLoadoutOverrideLogic loadoutLogic, TrainingArmoryChoice choice, ref byte targetSlot)
        {
            switch (choice.Kind)
            {
                case TrainingArmoryActionKind.SelectPrimaryWeapon:
                    targetSlot = 0;
                    return loadoutLogic.SetPrimaryWeapon(choice.OptionId);
                case TrainingArmoryActionKind.SelectSight:
                    targetSlot = choice.WeaponSlot;
                    return loadoutLogic.SetSight(choice.WeaponSlot, choice.OptionId);
                case TrainingArmoryActionKind.SelectMuzzle:
                    targetSlot = choice.WeaponSlot;
                    return loadoutLogic.SetMuzzle(choice.WeaponSlot, choice.OptionId);
                case TrainingArmoryActionKind.SelectUnderbarrel:
                    targetSlot = choice.WeaponSlot;
                    return loadoutLogic.SetUnderbarrel(choice.WeaponSlot, choice.OptionId);
                case TrainingArmoryActionKind.SelectPreset:
                    return loadoutLogic.SelectPreset(choice.OptionId);
                case TrainingArmoryActionKind.EquipSlot:
                    targetSlot = choice.WeaponSlot;
                    return loadoutLogic.CurrentLoadout;
                default:
                    return loadoutLogic.ResetToSavedBaseline();
            }
        }
    }
}

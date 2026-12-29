using System;

namespace FPS.Settings
{
    /// <summary>局内战术设置核心规则与状态机（纯C# Logic层）：管理安全项即时存档、分辨率15秒确认、改键冲突与单页重置。</summary>
    public sealed class InMatchSettingsControllerLogic
    {
        public const float DISPLAY_REVERT_SECONDS = 15f;
        private const string DISPLAY_MODE_ID = "displayMode";
        private const string RESOLUTION_ID = "resolution";

        private GameSettingsData _committedSnapshot;
        private SettingDefinition _swapConflictDef;
        private SettingDefinition _swapTargetDef;
        private string _swapPreviousPath;
        private string _swapNewPath;

        public GameSettingsData WorkingDraft { get; private set; }
        public string CaptureSettingId { get; private set; }
        public InMatchModalKind ActiveModal { get; private set; }
        public float DisplayDeadlineTime { get; private set; }
        public bool IsDisplayPreviewActive { get; private set; }
        public bool IsCapturingKey => CaptureSettingId != null;
        public bool HasPendingDisplayChanges => WorkingDraft != null && _committedSnapshot != null &&
                                                !WorkingDraft.DisplayEquals(_committedSnapshot);

        /// <summary>打开局内设置面板时同步最新已保存快照，由局内设置主视图在展示时调用，重置未提交显示预览。</summary>
        public void OpenSession(GameSettingsData savedSettings)
        {
            _committedSnapshot = (savedSettings ?? GameSettingsData.Defaults()).Copy();
            WorkingDraft = _committedSnapshot.Copy();
            CaptureSettingId = null;
            ActiveModal = InMatchModalKind.None;
            IsDisplayPreviewActive = false;
        }

        /// <summary>判定指定设置项是否属于需要15秒弹窗确认的显示输出项，供视图与存档分支调用，无副作用。</summary>
        public static bool IsDeferredDisplaySetting(string settingId)
        {
            return settingId == DISPLAY_MODE_ID || settingId == RESOLUTION_ID;
        }

        /// <summary>修改单条设置项：非显示项立即持久化生效并保留未提交显示草稿；显示项暂存等待确认。</summary>
        public bool ApplySettingChange(string settingId, object newValue, out string errorMessage)
        {
            errorMessage = string.Empty;
            SettingDefinition definition = WorkingDraft != null ? SettingsSchema.Find(settingId) : null;
            if (definition == null) return false;
            definition.Set(WorkingDraft, newValue);
            return IsDeferredDisplaySetting(settingId) || SaveSafeSettingsPreservingCommittedDisplay(out errorMessage);
        }

        /// <summary>启动显示模式或分辨率的15秒实机预览倒计时，由点击“应用显示修改”按钮时调用，会立即切换窗口模式。</summary>
        public bool TryBeginDisplayApply(float currentUnscaledTime)
        {
            if (!HasPendingDisplayChanges || IsCapturingKey || ActiveModal != InMatchModalKind.None) return false;
            WorkingDraft.Sanitize();
            GameSettingsService.ApplyDisplay(WorkingDraft);
            IsDisplayPreviewActive = true;
            DisplayDeadlineTime = currentUnscaledTime + DISPLAY_REVERT_SECONDS;
            ActiveModal = InMatchModalKind.ConfirmDisplay;
            return true;
        }

        /// <summary>确认保留新的显示模式与分辨率并持久化写入本地存档，由15秒确认框点击确认时调用。</summary>
        public bool ConfirmDisplayChanges(out string errorMessage)
        {
            IsDisplayPreviewActive = false;
            ActiveModal = InMatchModalKind.None;
            bool isSaved = GameSettingsService.Save(WorkingDraft, out errorMessage);
            if (isSaved) { _committedSnapshot = GameSettingsService.Current.Copy(); WorkingDraft = _committedSnapshot.Copy(); }
            return isSaved;
        }

        /// <summary>取消或超时回滚未确认的显示输出变更并恢复旧窗口分辨率，由取消弹窗或关闭面板时调用。</summary>
        public bool RevertDisplayPreviewIfNeeded()
        {
            ActiveModal = InMatchModalKind.None;
            if (_committedSnapshot == null || WorkingDraft == null) return false;
            bool wasPreview = IsDisplayPreviewActive;
            IsDisplayPreviewActive = false;
            WorkingDraft.displayMode = _committedSnapshot.displayMode;
            WorkingDraft.resolution = _committedSnapshot.resolution;
            if (wasPreview) GameSettingsService.ApplyDisplay(_committedSnapshot);
            return wasPreview;
        }

        /// <summary>开启指定键位ID的按键与滚轮捕获状态，由键位行点击时调用。</summary>
        public bool TryBeginKeyCapture(string settingId)
        {
            if (ActiveModal != InMatchModalKind.None || string.IsNullOrEmpty(settingId)) return false;
            CaptureSettingId = settingId;
            return true;
        }

        /// <summary>结束当前按键捕获状态且不改动已有绑定，由按 ESC 或切换页签时调用。</summary>
        public void CancelKeyCapture() => CaptureSettingId = null;

        /// <summary>提交新捕获的绑定路径；无冲突时立即保存生效，冲突时挂起交换确认信息。</summary>
        public bool TrySubmitCapturedBinding(string path, out InMatchKeyConflictInfo conflict, out string feedback)
        {
            conflict = default;
            feedback = string.Empty;
            if (CaptureSettingId == null || WorkingDraft == null) return false;
            if (!SettingsBindingRules.IsValidBinding(path))
            {
                feedback = ClientContentEvents.Labels.BindingReserved;
                return false;
            }
            SettingDefinition target = SettingsSchema.Find(CaptureSettingId);
            string previousPath = (string)target.Get(WorkingDraft);
            SettingDefinition occupied = FindConflictingKey(target.id, path);
            CaptureSettingId = null;
            if (occupied != null) { conflict = StageKeySwap(occupied, target, previousPath, path); return true; }
            target.Set(WorkingDraft, path);
            SaveSafeSettingsPreservingCommittedDisplay(out _);
            feedback = ClientContentEvents.Labels.BindingSaved + target.label + " → " + SettingsBindingRules.FormatDisplayName(path);
            return true;
        }

        /// <summary>确认交换两个冲突动作的键位并立即持久化生效，由冲突确认弹窗点击交换时调用。</summary>
        public bool ConfirmPendingKeySwap(out string errorMessage)
        {
            errorMessage = string.Empty;
            ActiveModal = InMatchModalKind.None;
            if (_swapConflictDef == null || _swapTargetDef == null || WorkingDraft == null) return false;
            _swapConflictDef.Set(WorkingDraft, _swapPreviousPath);
            _swapTargetDef.Set(WorkingDraft, _swapNewPath);
            _swapConflictDef = _swapTargetDef = null;
            return SaveSafeSettingsPreservingCommittedDisplay(out errorMessage);
        }

        /// <summary>开启指定类型的二次确认弹窗状态，由重置本页、离开对局或退出桌面按钮调用。</summary>
        public void OpenModalState(InMatchModalKind modalKind) { CaptureSettingId = null; ActiveModal = modalKind; }

        /// <summary>仅将指定局内页签包含的所有设置项恢复为推荐默认值并立即保存安全项，由重置确认后调用。</summary>
        public bool ResetTabToDefaults(int inMatchTabIndex, out string errorMessage)
        {
            errorMessage = string.Empty;
            ActiveModal = InMatchModalKind.None;
            if (WorkingDraft == null || inMatchTabIndex < 0 || inMatchTabIndex >= InMatchSettingsTabCatalog.TAB_COUNT) return false;
            GameSettingsData defaults = GameSettingsData.Defaults();
            InMatchSectionMetadata[] sections = InMatchSettingsTabCatalog.SectionsByTab[inMatchTabIndex];
            for (int i = 0; i < sections.Length; i++)
            {
                string[] ids = sections[i].SettingIds;
                for (int j = 0; j < ids.Length; j++)
                {
                    SettingDefinition def = SettingsSchema.Find(ids[j]);
                    def?.Set(WorkingDraft, def.Get(defaults));
                }
            }
            return SaveSafeSettingsPreservingCommittedDisplay(out errorMessage);
        }

        private InMatchKeyConflictInfo StageKeySwap(SettingDefinition occupied, SettingDefinition target, string oldPath, string newPath)
        {
            _swapConflictDef = occupied; _swapTargetDef = target; _swapPreviousPath = oldPath; _swapNewPath = newPath;
            ActiveModal = InMatchModalKind.SwapKeyBinding;
            return new InMatchKeyConflictInfo(true, SettingsBindingRules.FormatDisplayName(newPath), occupied.label, target.label);
        }

        private SettingDefinition FindConflictingKey(string targetId, string candidatePath)
        {
            for (int i = 0; i < SettingsSchema.Rows.Length; i++)
            {
                SettingDefinition row = SettingsSchema.Rows[i];
                if (row.kind == SettingKind.Key && row.id != targetId &&
                    string.Equals((string)row.Get(WorkingDraft), candidatePath, StringComparison.OrdinalIgnoreCase))
                    return row;
            }
            return null;
        }

        private bool SaveSafeSettingsPreservingCommittedDisplay(out string errorMessage)
        {
            int pendingMode = WorkingDraft.displayMode;
            string pendingRes = WorkingDraft.resolution;
            GameSettingsData payload = WorkingDraft.Copy();
            payload.displayMode = _committedSnapshot.displayMode;
            payload.resolution = _committedSnapshot.resolution;
            bool isSaved = GameSettingsService.Save(payload, out errorMessage);
            if (!isSaved) return false;
            _committedSnapshot = GameSettingsService.Current.Copy();
            WorkingDraft = _committedSnapshot.Copy();
            WorkingDraft.displayMode = pendingMode;
            WorkingDraft.resolution = pendingRes;
            return true;
        }
    }
}

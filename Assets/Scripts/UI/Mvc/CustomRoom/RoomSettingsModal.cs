using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    public sealed class RoomSettingsModal : RoomModal
    {
        private const string CREATE_TITLE = "创建自定义房间";
        private const string EDIT_TITLE = "房间设置";
        private const string CREATE_ACTION = "创建房间";
        private const string SAVE_ACTION = "保存设置";
        private const string KEEP_PASSWORD = "留空保留当前密码";
        private const string NEW_PASSWORD = "1 至 16 位字母或数字";
        private const string CHANGE_MAP = "    /    切换地图";

        [SerializeField] private TMP_Text _heading, _submitText, _error, _mapName, _passwordHint;
        [SerializeField] private TMP_InputField _roomName, _password, _minutes, _target;
        [SerializeField] private GameObject _noPassword;
        [SerializeField] private Button _open, _protected, _inviteOnly, _map, _dissolve, _submit;
        [SerializeField] private Color _selectedColor, _unselectedColor;

        private RoomSettingsInput _draft;
        private Action<RoomSettingsInput> _onSubmit;
        private Action _onDissolve;

        protected override void Awake()
        {
            base.Awake();
            CheckReference(_heading, nameof(_heading));
            CheckReference(_submitText, nameof(_submitText));
            CheckReference(_error, nameof(_error));
            CheckReference(_mapName, nameof(_mapName));
            CheckReference(_passwordHint, nameof(_passwordHint));
            CheckReference(_roomName, nameof(_roomName));
            CheckReference(_password, nameof(_password));
            CheckReference(_minutes, nameof(_minutes));
            CheckReference(_target, nameof(_target));
            CheckReference(_noPassword, nameof(_noPassword));
            CheckReference(_open, nameof(_open));
            CheckReference(_protected, nameof(_protected));
            CheckReference(_inviteOnly, nameof(_inviteOnly));
            CheckReference(_map, nameof(_map));
            CheckReference(_dissolve, nameof(_dissolve));
            CheckReference(_submit, nameof(_submit));
        }

        internal void Show(string title, CustomRoomRules rules, Action<RoomSettingsInput> submit, Action dissolve = null)
        {
            bool isCreating = dissolve == null;
            _onSubmit = submit;
            _onDissolve = dissolve;
            _draft = new RoomSettingsInput { Rules = rules, CanKeepPassword = !isCreating && rules.privacy == RoomPrivacy.Password };
            _heading.text = isCreating ? CREATE_TITLE : EDIT_TITLE;
            _submitText.text = isCreating ? CREATE_ACTION : SAVE_ACTION;
            _dissolve.gameObject.SetActive(!isCreating);
            _roomName.SetTextWithoutNotify(title);
            _minutes.SetTextWithoutNotify(rules.minutes.ToString());
            _target.SetTextWithoutNotify(rules.target.ToString());
            _passwordHint.text = _draft.CanKeepPassword ? KEEP_PASSWORD : NEW_PASSWORD;
            _error.text = string.Empty;
            _mapName.text = rules.MapName + CHANGE_MAP;
            SelectPrivacy(rules.privacy);
            gameObject.SetActive(true);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            _open.onClick.AddListener(SelectPublic);
            _protected.onClick.AddListener(SelectPassword);
            _inviteOnly.onClick.AddListener(SelectInviteOnly);
            _map.onClick.AddListener(ChangeMap);
            _submit.onClick.AddListener(Submit);
            _dissolve.onClick.AddListener(RequestDissolve);
        }

        protected override void OnDisable()
        {
            _open.onClick.RemoveListener(SelectPublic);
            _protected.onClick.RemoveListener(SelectPassword);
            _inviteOnly.onClick.RemoveListener(SelectInviteOnly);
            _map.onClick.RemoveListener(ChangeMap);
            _submit.onClick.RemoveListener(Submit);
            _dissolve.onClick.RemoveListener(RequestDissolve);
            _password.SetTextWithoutNotify(string.Empty);
            _draft = default;
            _onSubmit = null;
            _onDissolve = null;
            base.OnDisable();
        }

        private void SelectPublic() => SelectPrivacy(RoomPrivacy.Public);
        private void SelectPassword() => SelectPrivacy(RoomPrivacy.Password);
        private void SelectInviteOnly() => SelectPrivacy(RoomPrivacy.InviteOnly);

        private void SelectPrivacy(RoomPrivacy privacy)
        {
            _draft.Rules.privacy = privacy;
            bool hasPassword = privacy == RoomPrivacy.Password;
            _open.targetGraphic.color = privacy == RoomPrivacy.Public ? _selectedColor : _unselectedColor;
            _protected.targetGraphic.color = hasPassword ? _selectedColor : _unselectedColor;
            _inviteOnly.targetGraphic.color = privacy == RoomPrivacy.InviteOnly ? _selectedColor : _unselectedColor;
            _password.interactable = hasPassword;
            _password.gameObject.SetActive(hasPassword);
            _noPassword.SetActive(!hasPassword);
        }

        private void ChangeMap()
        {
            _draft.Rules.map = (byte)(1 - _draft.Rules.map);
            _mapName.text = _draft.Rules.MapName + CHANGE_MAP;
        }

        private void RequestDissolve()
        {
            var notify = _onDissolve;
            Cancel();
            notify();
        }

        private void Submit()
        {
            _draft.Title = _roomName.text;
            _draft.Password = _password.text;
            string error = _draft.Validate(_minutes.text, _target.text);
            _error.text = error;
            if (error.Length != 0) return;
            var notify = _onSubmit;
            var result = _draft;
            Cancel();
            notify(result);
        }
    }
}

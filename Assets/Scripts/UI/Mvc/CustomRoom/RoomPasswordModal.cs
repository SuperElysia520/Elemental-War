using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    public sealed class RoomPasswordModal : RoomModal
    {
        private const string JOIN_TITLE = "加入房间  ";
        [SerializeField] private TMP_Text _heading;
        [SerializeField] private TMP_InputField _password;
        [SerializeField] private Button _join;
        private Action<string> _onJoin;

        protected override void Awake()
        {
            base.Awake();
            CheckReference(_heading, nameof(_heading));
            CheckReference(_password, nameof(_password));
            CheckReference(_join, nameof(_join));
        }

        internal void Show(int code, Action<string> join)
        {
            _heading.text = JOIN_TITLE + code;
            _onJoin = join;
            gameObject.SetActive(true);
            _password.ActivateInputField();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            _join.onClick.AddListener(Join);
        }

        protected override void OnDisable()
        {
            _join.onClick.RemoveListener(Join);
            _password.SetTextWithoutNotify(string.Empty);
            _onJoin = null;
            base.OnDisable();
        }

        private void Join()
        {
            var notify = _onJoin;
            string password = _password.text;
            Cancel();
            notify(password);
        }
    }
}

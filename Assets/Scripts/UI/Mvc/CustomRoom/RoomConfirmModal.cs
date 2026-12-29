using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    public sealed class RoomConfirmModal : RoomModal
    {
        [SerializeField] private TMP_Text _message;
        [SerializeField] private Button _accept;
        private Action _onAccept, _onDecline;

        protected override void Awake()
        {
            base.Awake();
            CheckReference(_message, nameof(_message));
            CheckReference(_accept, nameof(_accept));
        }

        internal void Show(string message, Action accept, Action decline = null)
        {
            _message.text = message;
            _onAccept = accept;
            _onDecline = decline;
            gameObject.SetActive(true);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            _accept.onClick.AddListener(Accept);
        }

        protected override void OnDisable()
        {
            _accept.onClick.RemoveListener(Accept);
            _onAccept = _onDecline = null;
            base.OnDisable();
        }

        private void Accept() => Resolve(_onAccept);
        internal override void Cancel() => Resolve(_onDecline);

        private void Resolve(Action reply)
        {
            gameObject.SetActive(false);
            reply?.Invoke();
        }
    }
}

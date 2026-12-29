using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    public sealed class RoomChatModal : RoomModal
    {
        private const string LINE_BREAK = "\n";
        [SerializeField] private TMP_Text _log;
        [SerializeField] private TMP_InputField _input;
        [SerializeField] private Button _send;
        private Action<string> _onSend;

        protected override void Awake()
        {
            base.Awake();
            CheckReference(_log, nameof(_log));
            CheckReference(_input, nameof(_input));
            CheckReference(_send, nameof(_send));
        }

        internal void Show(Queue<string> history, Action<string> onSend)
        {
            _onSend = onSend;
            ShowHistory(history);
            gameObject.SetActive(true);
            _input.ActivateInputField();
        }

        internal void ShowHistory(Queue<string> history) => _log.text = string.Join(LINE_BREAK, history);

        protected override void OnEnable()
        {
            base.OnEnable();
            _send.onClick.AddListener(Send);
            _input.onSubmit.AddListener(Submit);
        }

        protected override void OnDisable()
        {
            _send.onClick.RemoveListener(Send);
            _input.onSubmit.RemoveListener(Submit);
            _input.SetTextWithoutNotify(string.Empty);
            _log.text = string.Empty;
            _onSend = null;
            base.OnDisable();
        }

        private void Send() => Submit(_input.text);

        private void Submit(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            _onSend(message);
            _input.SetTextWithoutNotify(string.Empty);
            _input.ActivateInputField();
        }
    }
}

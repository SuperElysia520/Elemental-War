using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    public sealed class RoomMemberModal : RoomModal
    {
        [SerializeField] private TMP_Text _nickname;
        [SerializeField] private Button _swap, _transfer, _kick;
        private Action<RoomMemberAction> _onAction;

        protected override void Awake()
        {
            base.Awake();
            CheckReference(_nickname, nameof(_nickname));
            CheckReference(_swap, nameof(_swap));
            CheckReference(_transfer, nameof(_transfer));
            CheckReference(_kick, nameof(_kick));
        }

        internal void Show(string nickname, bool canSwap, bool canManage, Action<RoomMemberAction> onAction)
        {
            _nickname.text = nickname;
            _onAction = onAction;
            _swap.gameObject.SetActive(canSwap);
            _transfer.gameObject.SetActive(canManage);
            _kick.gameObject.SetActive(canManage);
            gameObject.SetActive(true);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            _swap.onClick.AddListener(RequestSwap);
            _transfer.onClick.AddListener(RequestTransfer);
            _kick.onClick.AddListener(RequestKick);
        }

        protected override void OnDisable()
        {
            _swap.onClick.RemoveListener(RequestSwap);
            _transfer.onClick.RemoveListener(RequestTransfer);
            _kick.onClick.RemoveListener(RequestKick);
            _onAction = null;
            base.OnDisable();
        }

        private void RequestSwap() => Select(RoomMemberAction.Swap);
        private void RequestTransfer() => Select(RoomMemberAction.Transfer);
        private void RequestKick() => Select(RoomMemberAction.Kick);

        private void Select(RoomMemberAction action)
        {
            var notify = _onAction;
            Cancel();
            notify(action);
        }
    }
}

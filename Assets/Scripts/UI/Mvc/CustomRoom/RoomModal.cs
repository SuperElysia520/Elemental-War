using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    // 遮罩、标题栏关闭和可选的取消按钮都走同一个取消入口，保证换边申请得到答复。
    public abstract class RoomModal : MonoBehaviour
    {
        [SerializeField] private Button[] _dismissButtons;

        protected virtual void Awake()
        {
            CheckReference(_dismissButtons.Length > 0, nameof(_dismissButtons));
            for (int i = 0; i < _dismissButtons.Length; i++)
                CheckReference(_dismissButtons[i], $"{nameof(_dismissButtons)}[{i}]");
        }

        protected void CheckReference(bool isAssigned, string field)
        {
            if (!isAssigned) Debug.LogError($"{name} 缺少弹窗引用 {field}", this);
        }

        protected virtual void OnEnable()
        {
            foreach (var button in _dismissButtons) button.onClick.AddListener(Cancel);
        }

        protected virtual void OnDisable()
        {
            foreach (var button in _dismissButtons) button.onClick.RemoveListener(Cancel);
        }

        internal virtual void Cancel() => gameObject.SetActive(false);
    }
}

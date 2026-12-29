using UnityEngine;

namespace FPS.UI
{
    /// <summary>Fits the authored PC layout into narrow and ultrawide screens without hiding controls.</summary>
    [ExecuteAlways]
    public sealed class UnifiedLobbyLayout : MonoBehaviour
    {
        private const float DESIGN_WIDTH = 1920f;
        private const float DESIGN_HEIGHT = 1080f;
        private const float MIN_VALID_SCALE = 0.01f;
        private const float MIN_HEIGHT_FRACTION = 0.1f;

        public RectTransform stage;
        [SerializeField] private float referenceFieldOfView = 32f;

        private Camera presentationCamera;
        private RectTransform areaRect;
        private Vector2 lastAreaSize;
        private bool hasApplied;

        /// <summary>绑定大厅展示相机并立即刷新舞台与视野适配，由 LobbyUIRoot 切换页面时调用。</summary>
        public void BindCamera(Camera camera)
        {
            presentationCamera = camera;
            hasApplied = false;
            Refresh();
        }

        private void OnEnable()
        {
            areaRect = transform as RectTransform;
            hasApplied = false;
            Refresh();
        }

        private void OnRectTransformDimensionsChange()
        {
            Refresh();
        }

        /// <summary>按当前容器尺寸等比缩放舞台并同步相机垂直视野，仅在尺寸或相机变化时重算。</summary>
        public void Refresh()
        {
            if (stage == null) return;
            if (areaRect == null) areaRect = transform as RectTransform;
            if (areaRect == null) return;

            Vector2 currentSize = areaRect.rect.size;
            if (currentSize.x <= 0f || currentSize.y <= 0f) return;
            if (hasApplied && Mathf.Approximately(currentSize.x, lastAreaSize.x) && Mathf.Approximately(currentSize.y, lastAreaSize.y)) return;

            float scale = Mathf.Min(currentSize.x / DESIGN_WIDTH, currentSize.y / DESIGN_HEIGHT);
            stage.localScale = Vector3.one * Mathf.Max(MIN_VALID_SCALE, scale);
            lastAreaSize = currentSize;
            hasApplied = true;

            // The 3D character must shrink with the fitted UI on a 4:3 display as well.
            // This leaves the head below the header and the boots above the customization dock.
            if (presentationCamera != null)
            {
                float heightFraction = Mathf.Clamp01(DESIGN_HEIGHT * scale / currentSize.y);
                presentationCamera.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(referenceFieldOfView * Mathf.Deg2Rad * 0.5f) / Mathf.Max(MIN_HEIGHT_FRACTION, heightFraction)) * Mathf.Rad2Deg;
            }
        }
    }
}

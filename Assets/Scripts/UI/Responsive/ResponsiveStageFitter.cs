using UnityEngine;

namespace FPS.UI.Responsive
{
    /// <summary>事件驱动的固定设计舞台等比适配组件：仅在启用或尺寸变化时重算缩放，避免每帧更新开销。</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class ResponsiveStageFitter : MonoBehaviour
    {
        public enum StageFitMode
        {
            Contain,
            Cover,
            ShrinkOnly
        }

        private const float MIN_VALID_DIMENSION = 1f;
        private const float MIN_SAFE_SCALE = 0.01f;

        [SerializeField] private RectTransform _stage;
        [SerializeField] private Vector2 _designSize = ResponsiveCanvasScaler.DEFAULT_REFERENCE_RESOLUTION;
        [SerializeField] private StageFitMode _fitMode = StageFitMode.Contain;
        [SerializeField] private Vector2 _scaleBounds = new Vector2(0.05f, 4f);

        private RectTransform _selfRect;
        private Vector2 _lastAppliedSize;
        private bool _hasApplied;

        private void Awake()
        {
            CacheReferences();
            if (_stage == null)
                Debug.LogError($"[{nameof(ResponsiveStageFitter)}] 节点 '{name}' 缺少 _stage 引用。", this);
        }

        private void OnEnable()
        {
            CacheReferences();
            RefreshScale(true);
        }

        private void OnRectTransformDimensionsChange()
        {
            RefreshScale(false);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _designSize.x = Mathf.Max(MIN_VALID_DIMENSION, _designSize.x);
            _designSize.y = Mathf.Max(MIN_VALID_DIMENSION, _designSize.y);
            _scaleBounds.x = Mathf.Max(MIN_SAFE_SCALE, _scaleBounds.x);
            _scaleBounds.y = Mathf.Max(_scaleBounds.x, _scaleBounds.y);
            CacheReferences();
            RefreshScale(true);
        }
#endif

        /// <summary>按当前容器矩形尺寸重新计算舞台等比缩放，由初始化或外部手动刷新调用，会更新 _stage.localScale。</summary>
        public void RefreshScale(bool isForced = true)
        {
            if (_stage == null || _selfRect == null) return;
            Vector2 currentSize = _selfRect.rect.size;
            if (currentSize.x < MIN_VALID_DIMENSION || currentSize.y < MIN_VALID_DIMENSION) return;
            if (!isForced && _hasApplied && AreSizesEqual(currentSize, _lastAppliedSize)) return;

            float scale = ComputeTargetScale(currentSize, _designSize, _fitMode, _scaleBounds);
            _stage.localScale = new Vector3(scale, scale, 1f);
            _lastAppliedSize = currentSize;
            _hasApplied = true;
        }

        /// <summary>绑定目标舞台并立即刷新一次缩放，供运行时动态构建界面时调用。</summary>
        public void BindStage(RectTransform stage, Vector2 designSize, StageFitMode fitMode = StageFitMode.Contain)
        {
            _stage = stage;
            _designSize = new Vector2(Mathf.Max(MIN_VALID_DIMENSION, designSize.x), Mathf.Max(MIN_VALID_DIMENSION, designSize.y));
            _fitMode = fitMode;
            CacheReferences();
            RefreshScale(true);
        }

        private static float ComputeTargetScale(Vector2 containerSize, Vector2 designSize, StageFitMode mode, Vector2 bounds)
        {
            float scaleX = containerSize.x / Mathf.Max(MIN_VALID_DIMENSION, designSize.x);
            float scaleY = containerSize.y / Mathf.Max(MIN_VALID_DIMENSION, designSize.y);
            float rawScale = mode == StageFitMode.Cover
                ? Mathf.Max(scaleX, scaleY)
                : Mathf.Min(scaleX, scaleY);
            if (mode == StageFitMode.ShrinkOnly) rawScale = Mathf.Min(1f, rawScale);
            return Mathf.Clamp(rawScale, Mathf.Max(MIN_SAFE_SCALE, bounds.x), Mathf.Max(bounds.x, bounds.y));
        }

        private static bool AreSizesEqual(Vector2 first, Vector2 second)
        {
            return Mathf.Approximately(first.x, second.x) && Mathf.Approximately(first.y, second.y);
        }

        private void CacheReferences()
        {
            if (_selfRect == null) _selfRect = transform as RectTransform;
        }
    }
}

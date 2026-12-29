using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI.Responsive
{
    /// <summary>参数化 CanvasScaler 自动配置组件：统一桌面端 PC 多分辨率缩放策略，零热路径开销。</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler))]
    public sealed class ResponsiveCanvasScaler : MonoBehaviour
    {
        public static readonly Vector2 DEFAULT_REFERENCE_RESOLUTION = new Vector2(1920f, 1080f);
        private const float DEFAULT_MATCH_WEIGHT = 0.5f;
        private const float DEFAULT_REFERENCE_PPU = 100f;
        private const float DEFAULT_FALLBACK_DPI = 96f;

        [SerializeField] private Vector2 _referenceResolution = DEFAULT_REFERENCE_RESOLUTION;
        [SerializeField] private CanvasScaler.ScreenMatchMode _screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        [SerializeField, Range(0f, 1f)] private float _matchWidthOrHeight = DEFAULT_MATCH_WEIGHT;
        [SerializeField] private float _referencePixelsPerUnit = DEFAULT_REFERENCE_PPU;

        private CanvasScaler _canvasScaler;

        private void Awake()
        {
            CacheScaler();
            ApplyPolicy();
        }

        private void OnEnable()
        {
            CacheScaler();
            ApplyPolicy();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _referenceResolution.x = Mathf.Max(320f, _referenceResolution.x);
            _referenceResolution.y = Mathf.Max(200f, _referenceResolution.y);
            _referencePixelsPerUnit = Mathf.Max(1f, _referencePixelsPerUnit);
            CacheScaler();
            ApplyPolicy();
        }
#endif

        /// <summary>应用当前配置的缩放策略到 CanvasScaler，由初始化或外部策略切换调用，会修改目标 CanvasScaler 参数。</summary>
        public void ApplyPolicy()
        {
            if (_canvasScaler == null) return;
            _canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _canvasScaler.referenceResolution = _referenceResolution;
            _canvasScaler.screenMatchMode = _screenMatchMode;
            _canvasScaler.matchWidthOrHeight = _matchWidthOrHeight;
            _canvasScaler.referencePixelsPerUnit = _referencePixelsPerUnit;
            _canvasScaler.fallbackScreenDPI = DEFAULT_FALLBACK_DPI;
            _canvasScaler.defaultSpriteDPI = DEFAULT_FALLBACK_DPI;
        }

        /// <summary>以指定参数配置并立即应用缩放策略，供运行时动态创建的 Canvas 组合根调用。</summary>
        public void Configure(Vector2 referenceResolution, CanvasScaler.ScreenMatchMode matchMode, float matchWeight = DEFAULT_MATCH_WEIGHT)
        {
            _referenceResolution = new Vector2(
                Mathf.Max(320f, referenceResolution.x),
                Mathf.Max(200f, referenceResolution.y));
            _screenMatchMode = matchMode;
            _matchWidthOrHeight = Mathf.Clamp01(matchWeight);
            CacheScaler();
            ApplyPolicy();
        }

        private void CacheScaler()
        {
            if (_canvasScaler == null) TryGetComponent(out _canvasScaler);
        }
    }
}

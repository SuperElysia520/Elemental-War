using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>绘制大厅匹配状态栏倒梯形底板、主页小房子与取消叉号的分辨率无关矢量组件（View 层）。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LobbyMatchBannerGraphic : MaskableGraphic, ICanvasRaycastFilter
    {
        public enum GraphicKind
        {
            InvertedTrapezoid = 0,
            HomeIcon = 1,
            CloseCrossIcon = 2
        }

        private const float MIN_TRAPEZOID_WIDTH = 4f;
        private const float CROSS_STROKE_RATIO = 0.215f;
        private const float CROSS_MARGIN_RATIO = 0.11f;
        private const float ROOF_STROKE_RATIO = 0.095f;

        [SerializeField] private GraphicKind _kind = GraphicKind.InvertedTrapezoid;
        [SerializeField] private float _bottomInset = 48f;

        /// <summary>切换矢量图元类型与倒梯形底边收窄宽度并标记网格脏，供编辑器构建器初始化调用。</summary>
        public void Configure(GraphicKind graphicKind, float bottomInset)
        {
            _kind = graphicKind;
            _bottomInset = Mathf.Max(0f, bottomInset);
            SetVerticesDirty();
        }

        /// <summary>按倒梯形真实斜边过滤点击命中区域，确保两侧斜切透明三角区不拦截下层 UI 事件。</summary>
        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (_kind != GraphicKind.InvertedTrapezoid) return true;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 local))
            {
                return false;
            }

            Rect bounds = rectTransform.rect;
            if (!bounds.Contains(local)) return false;
            float inset = ClampInset(bounds);
            float verticalProgress = Mathf.InverseLerp(bounds.yMax, bounds.yMin, local.y);
            float currentInset = inset * verticalProgress;
            return local.x >= bounds.xMin + currentInset && local.x <= bounds.xMax - currentInset;
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            Rect bounds = rectTransform.rect;
            if (bounds.width <= 0.5f || bounds.height <= 0.5f) return;

            switch (_kind)
            {
                case GraphicKind.InvertedTrapezoid:
                    PopulateInvertedTrapezoid(vertexHelper, bounds);
                    break;
                case GraphicKind.HomeIcon:
                    PopulateHomeIcon(vertexHelper, bounds);
                    break;
                case GraphicKind.CloseCrossIcon:
                    PopulateCloseCross(vertexHelper, bounds);
                    break;
            }
        }

        private void PopulateInvertedTrapezoid(VertexHelper vertexHelper, Rect bounds)
        {
            float inset = ClampInset(bounds);
            Vector2 topLeft = new Vector2(bounds.xMin, bounds.yMax);
            Vector2 topRight = new Vector2(bounds.xMax, bounds.yMax);
            Vector2 bottomRight = new Vector2(bounds.xMax - inset, bounds.yMin);
            Vector2 bottomLeft = new Vector2(bounds.xMin + inset, bounds.yMin);
            AddQuad(vertexHelper, bottomLeft, topLeft, topRight, bottomRight);
        }

        private void PopulateCloseCross(VertexHelper vertexHelper, Rect bounds)
        {
            float size = Mathf.Min(bounds.width, bounds.height);
            float stroke = size * CROSS_STROKE_RATIO;
            float marginX = bounds.width * CROSS_MARGIN_RATIO;
            float marginY = bounds.height * CROSS_MARGIN_RATIO;

            Vector2 topLeft = new Vector2(bounds.xMin + marginX, bounds.yMax - marginY);
            Vector2 bottomRight = new Vector2(bounds.xMax - marginX, bounds.yMin + marginY);
            Vector2 bottomLeft = new Vector2(bounds.xMin + marginX, bounds.yMin + marginY);
            Vector2 topRight = new Vector2(bounds.xMax - marginX, bounds.yMax - marginY);

            AddLineSegment(vertexHelper, topLeft, bottomRight, stroke);
            AddLineSegment(vertexHelper, bottomLeft, topRight, stroke);
        }

        private void PopulateHomeIcon(VertexHelper vertexHelper, Rect bounds)
        {
            float roofStroke = Mathf.Min(bounds.width, bounds.height) * ROOF_STROKE_RATIO;
            Vector2 roofLeft = NormalizedPoint(bounds, 0.05f, 0.44f);
            Vector2 roofApex = NormalizedPoint(bounds, 0.50f, 0.07f);
            Vector2 roofRight = NormalizedPoint(bounds, 0.95f, 0.44f);
            AddLineSegment(vertexHelper, roofLeft, roofApex, roofStroke);
            AddLineSegment(vertexHelper, roofApex, roofRight, roofStroke);

            // 屋檐与人字顶之间保留清晰镂空间隙，下方墙体留出中门与双窗镂空。
            AddNormalizedRect(vertexHelper, bounds, new Rect(0.18f, 0.51f, 0.64f, 0.11f));
            AddNormalizedRect(vertexHelper, bounds, new Rect(0.18f, 0.62f, 0.08f, 0.31f));
            AddNormalizedRect(vertexHelper, bounds, new Rect(0.74f, 0.62f, 0.08f, 0.31f));
            AddNormalizedRect(vertexHelper, bounds, new Rect(0.36f, 0.62f, 0.07f, 0.31f));
            AddNormalizedRect(vertexHelper, bounds, new Rect(0.57f, 0.62f, 0.07f, 0.31f));
            AddNormalizedRect(vertexHelper, bounds, new Rect(0.26f, 0.75f, 0.10f, 0.18f));
            AddNormalizedRect(vertexHelper, bounds, new Rect(0.64f, 0.75f, 0.10f, 0.18f));
            AddNormalizedRect(vertexHelper, bounds, new Rect(0.43f, 0.62f, 0.14f, 0.05f));

            Vector2 gableLeft = NormalizedPoint(bounds, 0.18f, 0.51f);
            Vector2 gableApex = NormalizedPoint(bounds, 0.50f, 0.25f);
            Vector2 gableRight = NormalizedPoint(bounds, 0.82f, 0.51f);
            AddTriangle(vertexHelper, gableLeft, gableApex, gableRight);
        }

        private float ClampInset(Rect bounds)
        {
            float maxInset = Mathf.Max(0f, (bounds.width - MIN_TRAPEZOID_WIDTH) * 0.5f);
            return Mathf.Clamp(_bottomInset, 0f, maxInset);
        }

        private static Vector2 NormalizedPoint(Rect bounds, float normalizedX, float normalizedYFromTop)
        {
            float posX = bounds.xMin + normalizedX * bounds.width;
            float posY = bounds.yMax - normalizedYFromTop * bounds.height;
            return new Vector2(posX, posY);
        }

        private void AddNormalizedRect(VertexHelper vertexHelper, Rect bounds, Rect normalizedFromTop)
        {
            Vector2 topLeft = NormalizedPoint(bounds, normalizedFromTop.xMin, normalizedFromTop.yMin);
            Vector2 topRight = NormalizedPoint(bounds, normalizedFromTop.xMax, normalizedFromTop.yMin);
            Vector2 bottomRight = NormalizedPoint(bounds, normalizedFromTop.xMax, normalizedFromTop.yMax);
            Vector2 bottomLeft = NormalizedPoint(bounds, normalizedFromTop.xMin, normalizedFromTop.yMax);
            AddQuad(vertexHelper, bottomLeft, topLeft, topRight, bottomRight);
        }

        private void AddLineSegment(VertexHelper vertexHelper, Vector2 start, Vector2 end, float width)
        {
            Vector2 delta = end - start;
            if (delta.sqrMagnitude <= 0.0001f) return;
            Vector2 normal = new Vector2(-delta.y, delta.x).normalized * (width * 0.5f);
            AddQuad(vertexHelper, start - normal, start + normal, end + normal, end - normal);
        }

        private void AddTriangle(VertexHelper vertexHelper, Vector2 first, Vector2 second, Vector2 third)
        {
            int startIndex = vertexHelper.currentVertCount;
            vertexHelper.AddVert(first, color, Vector2.zero);
            vertexHelper.AddVert(second, color, Vector2.zero);
            vertexHelper.AddVert(third, color, Vector2.zero);
            vertexHelper.AddTriangle(startIndex, startIndex + 1, startIndex + 2);
        }

        private void AddQuad(VertexHelper vertexHelper, Vector2 bottomLeft, Vector2 topLeft, Vector2 topRight, Vector2 bottomRight)
        {
            int startIndex = vertexHelper.currentVertCount;
            vertexHelper.AddVert(bottomLeft, color, Vector2.zero);
            vertexHelper.AddVert(topLeft, color, Vector2.zero);
            vertexHelper.AddVert(topRight, color, Vector2.zero);
            vertexHelper.AddVert(bottomRight, color, Vector2.zero);
            vertexHelper.AddTriangle(startIndex, startIndex + 1, startIndex + 2);
            vertexHelper.AddTriangle(startIndex, startIndex + 2, startIndex + 3);
        }
    }
}

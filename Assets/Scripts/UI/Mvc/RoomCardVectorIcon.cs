using UnityEngine;
using UnityEngine.UI;

namespace FPS.UI
{
    /// <summary>房间列表专用矢量图标绘制组件（锁、放大镜、刷新、闪电、加号、勾选、返回箭头），无位图锯齿与字体依赖。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RoomCardVectorIcon : MaskableGraphic
    {
        public enum IconKind
        {
            Lock = 0,
            Search = 1,
            Refresh = 2,
            Bolt = 3,
            Plus = 4,
            Checkmark = 5,
            BackChevron = 6
        }

        private const int ARC_SEGMENTS = 32;

        [SerializeField] private IconKind _kind;

        public IconKind Kind
        {
            get => _kind;
            set { _kind = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            switch (_kind)
            {
                case IconKind.Lock: DrawLock(vertexHelper); break;
                case IconKind.Search: DrawSearch(vertexHelper); break;
                case IconKind.Refresh: DrawRefresh(vertexHelper); break;
                case IconKind.Bolt: DrawBolt(vertexHelper); break;
                case IconKind.Plus: DrawPlus(vertexHelper); break;
                case IconKind.Checkmark: DrawCheckmark(vertexHelper); break;
                case IconKind.BackChevron: DrawBackChevron(vertexHelper); break;
            }
        }

        private void DrawLock(VertexHelper vh)
        {
            DrawArc(vh, 0.5f, 0.42f, 0.20f, Mathf.PI, Mathf.PI * 2f, 0.085f);
            DrawLine(vh, 0.30f, 0.42f, 0.30f, 0.50f, 0.085f);
            DrawLine(vh, 0.70f, 0.42f, 0.70f, 0.50f, 0.085f);
            DrawFilledRect(vh, 0.20f, 0.48f, 0.60f, 0.42f);
        }

        private void DrawSearch(VertexHelper vh)
        {
            DrawArc(vh, 0.43f, 0.43f, 0.25f, 0f, Mathf.PI * 2f, 0.085f);
            DrawLine(vh, 0.61f, 0.61f, 0.87f, 0.87f, 0.095f);
        }

        private void DrawRefresh(VertexHelper vh)
        {
            DrawArc(vh, 0.5f, 0.5f, 0.31f, 0.35f, Mathf.PI * 1.75f, 0.085f);
            DrawPolygon(vh, new[]
            {
                new Vector2(0.84f, 0.20f),
                new Vector2(0.86f, 0.46f),
                new Vector2(0.61f, 0.38f)
            });
        }

        private void DrawBolt(VertexHelper vh)
        {
            DrawPolygon(vh, new[]
            {
                new Vector2(0.56f, 0.08f),
                new Vector2(0.24f, 0.54f),
                new Vector2(0.49f, 0.54f),
                new Vector2(0.42f, 0.92f),
                new Vector2(0.76f, 0.45f),
                new Vector2(0.51f, 0.45f)
            });
        }

        private void DrawPlus(VertexHelper vh)
        {
            DrawLine(vh, 0.16f, 0.5f, 0.84f, 0.5f, 0.11f);
            DrawLine(vh, 0.5f, 0.16f, 0.5f, 0.84f, 0.11f);
        }

        private void DrawCheckmark(VertexHelper vh)
        {
            DrawLine(vh, 0.18f, 0.52f, 0.42f, 0.76f, 0.11f);
            DrawLine(vh, 0.40f, 0.76f, 0.84f, 0.24f, 0.11f);
        }

        private void DrawBackChevron(VertexHelper vh)
        {
            DrawLine(vh, 0.66f, 0.16f, 0.32f, 0.50f, 0.10f);
            DrawLine(vh, 0.32f, 0.50f, 0.66f, 0.84f, 0.10f);
        }

        private Vector2 MapNormalized(Vector2 normalized)
        {
            Rect rect = rectTransform.rect;
            return new Vector2(rect.xMin + normalized.x * rect.width, rect.yMax - normalized.y * rect.height);
        }

        private void AddColoredVertex(VertexHelper vh, Vector2 normalized)
        {
            UIVertex vertex = UIVertex.simpleVert;
            vertex.position = MapNormalized(normalized);
            vertex.color = color;
            vh.AddVert(vertex);
        }

        private void DrawPolygon(VertexHelper vh, Vector2[] points)
        {
            int startIndex = vh.currentVertCount;
            Vector2 centroid = Vector2.zero;
            for (int i = 0; i < points.Length; i++) centroid += points[i];
            centroid /= points.Length;
            AddColoredVertex(vh, centroid);
            for (int i = 0; i < points.Length; i++) AddColoredVertex(vh, points[i]);
            for (int i = 0; i < points.Length; i++)
                vh.AddTriangle(startIndex, startIndex + i + 1, startIndex + (i + 1) % points.Length + 1);
        }

        private void DrawFilledRect(VertexHelper vh, float x, float y, float width, float height) =>
            DrawPolygon(vh, new[]
            {
                new Vector2(x, y),
                new Vector2(x + width, y),
                new Vector2(x + width, y + height),
                new Vector2(x, y + height)
            });

        private void DrawLine(VertexHelper vh, float startX, float startY, float endX, float endY, float thickness)
        {
            Vector2 start = new Vector2(startX, startY);
            Vector2 end = new Vector2(endX, endY);
            Vector2 delta = end - start;
            if (delta.sqrMagnitude <= 0.00001f) return;
            Vector2 normal = new Vector2(-delta.y, delta.x).normalized * (thickness * 0.5f);
            DrawPolygon(vh, new[] { start + normal, end + normal, end - normal, start - normal });
        }

        private void DrawArc(VertexHelper vh, float centerX, float centerY, float radius, float startRad, float endRad, float thickness)
        {
            for (int i = 0; i < ARC_SEGMENTS; i++)
            {
                float angleA = Mathf.Lerp(startRad, endRad, (float)i / ARC_SEGMENTS);
                float angleB = Mathf.Lerp(startRad, endRad, (float)(i + 1) / ARC_SEGMENTS);
                DrawLine(
                    vh,
                    centerX + Mathf.Cos(angleA) * radius,
                    centerY + Mathf.Sin(angleA) * radius,
                    centerX + Mathf.Cos(angleB) * radius,
                    centerY + Mathf.Sin(angleB) * radius,
                    thickness);
            }
        }
    }
}

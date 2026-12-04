using UnityEngine;
using UnityEngine.UI;

namespace FPS.Settings
{
    /// <summary>可编辑 uGUI 矢量圆角面板、几何装饰与分类线框图标组件。</summary>
    [AddComponentMenu("UI/Settings/Shape")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SettingsShape : MaskableGraphic
    {
        public enum ShapeKind
        {
            Panel, Slanted, Diamond, Hexagon, Ring, DashedLine, Grid,
            Monitor, Audio, Mouse, Keyboard, Crosshair, RoundedPanel, Chevron, Shield
        }

        private const int RING_SEGMENTS = 96;
        private const int CORNER_SEGMENTS = 10;

        public ShapeKind shape;
        public float bevel = 0f, stroke = 1f;
        public bool outline;
        public Color endColor = Color.white;
        public bool gradient;
        public bool verticalGradient;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            if (shape == ShapeKind.Chevron) { DrawChevron(vh, rect); return; }
            if (shape == ShapeKind.Ring) { DrawRing(vh, rect); return; }
            if (shape == ShapeKind.DashedLine) { DrawDashedLine(vh, rect); return; }
            if (shape == ShapeKind.Grid) { DrawGrid(vh, rect); return; }
            if (shape == ShapeKind.RoundedPanel) { DrawRoundedPanel(vh, rect); return; }
            if (shape >= ShapeKind.Monitor) { SettingsShapeIconDrawer.DrawIcon(this, vh, rect); return; }
            DrawPolygonPanel(vh, rect);
        }

        private void DrawChevron(VertexHelper vh, Rect r)
        {
            var center = new Vector2(r.center.x, r.yMin + r.height * 0.28f);
            AddStrokeSegment(vh, new Vector2(r.xMin + r.width * 0.15f, r.yMax - r.height * 0.28f), center, stroke);
            AddStrokeSegment(vh, center, new Vector2(r.xMax - r.width * 0.15f, r.yMax - r.height * 0.28f), stroke);
        }

        private void DrawRing(VertexHelper vh, Rect r)
        {
            for (int i = 0; i < RING_SEGMENTS; i++)
            {
                float a = i * Mathf.PI * 2f / RING_SEGMENTS;
                float b = (i + 1) * Mathf.PI * 2f / RING_SEGMENTS;
                Vector2 p = r.center + Vector2.Scale(new Vector2(Mathf.Cos(a), Mathf.Sin(a)), r.size * 0.5f);
                Vector2 q = r.center + Vector2.Scale(new Vector2(Mathf.Cos(b), Mathf.Sin(b)), r.size * 0.5f);
                AddStrokeSegment(vh, p, q, stroke);
            }
        }

        private void DrawDashedLine(VertexHelper vh, Rect r)
        {
            for (float x = r.xMin; x < r.xMax; x += 8f)
                AddQuad(vh, new Rect(x, r.center.y, Mathf.Min(2f, r.xMax - x), stroke));
        }

        private void DrawGrid(VertexHelper vh, Rect r)
        {
            for (float x = r.xMin; x < r.xMax; x += 44f) AddQuad(vh, new Rect(x, r.yMin, stroke, r.height));
            for (float y = r.yMin; y < r.yMax; y += 44f) AddQuad(vh, new Rect(r.xMin, y, r.width, stroke));
        }

        private void DrawRoundedPanel(VertexHelper vh, Rect r)
        {
            float radius = Mathf.Clamp(bevel, 0f, Mathf.Min(r.width, r.height) * 0.5f);
            var corners = new[]
            {
                new Vector2(r.xMax - radius, r.yMax - radius), new Vector2(r.xMax - radius, r.yMin + radius),
                new Vector2(r.xMin + radius, r.yMin + radius), new Vector2(r.xMin + radius, r.yMax - radius)
            };
            var rounded = new Vector2[4 * (CORNER_SEGMENTS + 1)];
            for (int c = 0; c < 4; c++)
            {
                for (int s = 0; s <= CORNER_SEGMENTS; s++)
                {
                    float angle = (90f - c * 90f - s * 90f / CORNER_SEGMENTS) * Mathf.Deg2Rad;
                    rounded[c * (CORNER_SEGMENTS + 1) + s] = corners[c] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                }
            }
            EmitPolygon(vh, r.center, rounded);
        }

        private void DrawPolygonPanel(VertexHelper vh, Rect r)
        {
            Vector2[] points;
            if (shape == ShapeKind.Diamond)
                points = new[] { new Vector2(r.center.x, r.yMax), new Vector2(r.xMax, r.center.y), new Vector2(r.center.x, r.yMin), new Vector2(r.xMin, r.center.y) };
            else if (shape == ShapeKind.Hexagon)
                points = new[] { new Vector2(r.center.x, r.yMax), new Vector2(r.xMax, r.yMax - r.height * 0.25f), new Vector2(r.xMax, r.yMin + r.height * 0.25f), new Vector2(r.center.x, r.yMin), new Vector2(r.xMin, r.yMin + r.height * 0.25f), new Vector2(r.xMin, r.yMax - r.height * 0.25f) };
            else if (shape == ShapeKind.Slanted)
                points = new[] { new Vector2(r.xMin + bevel, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - bevel, r.yMin), new Vector2(r.xMin, r.yMin) };
            else
                points = new[] { new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin + bevel), new Vector2(r.xMax - bevel, r.yMin), new Vector2(r.xMin, r.yMin) };
            EmitPolygon(vh, r.center, points);
        }

        private void EmitPolygon(VertexHelper vh, Vector2 center, Vector2[] points)
        {
            if (outline)
            {
                for (int i = 0; i < points.Length; i++) AddStrokeSegment(vh, points[i], points[(i + 1) % points.Length], stroke);
                return;
            }
            AddVertex(vh, center);
            for (int i = 0; i < points.Length; i++) AddVertex(vh, points[i]);
            for (int i = 0; i < points.Length; i++) vh.AddTriangle(0, i + 1, (i + 1) % points.Length + 1);
        }

        private void AddQuad(VertexHelper vh, Rect r)
        {
            int start = vh.currentVertCount;
            AddVertex(vh, new Vector2(r.xMin, r.yMin));
            AddVertex(vh, new Vector2(r.xMin, r.yMax));
            AddVertex(vh, new Vector2(r.xMax, r.yMax));
            AddVertex(vh, new Vector2(r.xMax, r.yMin));
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }

        internal void AddStrokeSegment(VertexHelper vh, Vector2 a, Vector2 b, float width)
        {
            Vector2 normal = new Vector2(-(b - a).y, (b - a).x).normalized * width * 0.5f;
            int start = vh.currentVertCount;
            AddVertex(vh, a - normal);
            AddVertex(vh, a + normal);
            AddVertex(vh, b + normal);
            AddVertex(vh, b - normal);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }

        private void AddVertex(VertexHelper vh, Vector2 p)
        {
            Rect r = rectTransform.rect;
            float t = verticalGradient ? Mathf.InverseLerp(r.yMax, r.yMin, p.y) : Mathf.InverseLerp(r.xMin, r.xMax, p.x);
            vh.AddVert(p, gradient ? Color.Lerp(color, endColor, t) : color, Vector2.zero);
        }
    }
}

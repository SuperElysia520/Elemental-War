using UnityEngine;
using UnityEngine.UI;

namespace FPS.Settings
{
    /// <summary>设置面板分类线框矢量图标网格绘制辅助类。</summary>
    internal static class SettingsShapeIconDrawer
    {
        public static void DrawIcon(SettingsShape owner, VertexHelper vh, Rect r)
        {
            if (owner.shape == SettingsShape.ShapeKind.Monitor) DrawMonitor(owner, vh, r);
            else if (owner.shape == SettingsShape.ShapeKind.Audio) DrawAudio(owner, vh, r);
            else if (owner.shape == SettingsShape.ShapeKind.Mouse) DrawMouse(owner, vh, r);
            else if (owner.shape == SettingsShape.ShapeKind.Keyboard) DrawKeyboard(owner, vh, r);
            else if (owner.shape == SettingsShape.ShapeKind.Shield) DrawShield(owner, vh, r);
            else DrawCrosshair(owner, vh, r);
        }

        private static void DrawMonitor(SettingsShape s, VertexHelper vh, Rect r)
        {
            DrawBox(s, vh, r, 0.1f, 0.18f, 0.8f, 0.52f);
            DrawNorm(s, vh, r, 0.5f, 0.7f, 0.5f, 0.87f);
            DrawNorm(s, vh, r, 0.34f, 0.87f, 0.66f, 0.87f);
            DrawNorm(s, vh, r, 0.25f, 0.53f, 0.4f, 0.4f);
            DrawNorm(s, vh, r, 0.4f, 0.4f, 0.53f, 0.5f);
            DrawNorm(s, vh, r, 0.53f, 0.5f, 0.77f, 0.3f);
        }

        private static void DrawAudio(SettingsShape s, VertexHelper vh, Rect r)
        {
            for (int i = 0; i < 5; i++)
            {
                float h = i == 2 ? 0.72f : (i == 1 || i == 3 ? 0.48f : 0.22f);
                float x = 0.15f + i * 0.175f;
                DrawNorm(s, vh, r, x, 0.5f - h * 0.5f, x, 0.5f + h * 0.5f);
            }
        }

        private static void DrawMouse(SettingsShape s, VertexHelper vh, Rect r)
        {
            DrawBox(s, vh, r, 0.26f, 0.08f, 0.48f, 0.84f);
            DrawNorm(s, vh, r, 0.5f, 0.08f, 0.5f, 0.36f);
            DrawNorm(s, vh, r, 0.5f, 0.48f, 0.5f, 0.58f);
        }

        private static void DrawKeyboard(SettingsShape s, VertexHelper vh, Rect r)
        {
            DrawBox(s, vh, r, 0.06f, 0.28f, 0.88f, 0.5f);
            for (int i = 0; i < 4; i++)
            {
                float x = 0.18f + i * 0.2f;
                DrawNorm(s, vh, r, x, 0.45f, x + 0.07f, 0.45f);
                DrawNorm(s, vh, r, x, 0.59f, x + 0.07f, 0.59f);
            }
            DrawNorm(s, vh, r, 0.3f, 0.7f, 0.7f, 0.7f);
        }

        private static void DrawCrosshair(SettingsShape s, VertexHelper vh, Rect r)
        {
            DrawNorm(s, vh, r, 0.5f, 0f, 0.5f, 0.3f);
            DrawNorm(s, vh, r, 0.5f, 0.7f, 0.5f, 1f);
            DrawNorm(s, vh, r, 0f, 0.5f, 0.3f, 0.5f);
            DrawNorm(s, vh, r, 0.7f, 0.5f, 1f, 0.5f);
            DrawBox(s, vh, r, 0.3f, 0.3f, 0.4f, 0.4f);
        }

        private static void DrawShield(SettingsShape s, VertexHelper vh, Rect r)
        {
            DrawNorm(s, vh, r, 0.5f, 0.08f, 0.84f, 0.20f);
            DrawNorm(s, vh, r, 0.84f, 0.20f, 0.80f, 0.56f);
            DrawNorm(s, vh, r, 0.80f, 0.56f, 0.5f, 0.92f);
            DrawNorm(s, vh, r, 0.5f, 0.92f, 0.20f, 0.56f);
            DrawNorm(s, vh, r, 0.20f, 0.56f, 0.16f, 0.20f);
            DrawNorm(s, vh, r, 0.16f, 0.20f, 0.5f, 0.08f);
            DrawNorm(s, vh, r, 0.35f, 0.49f, 0.46f, 0.61f);
            DrawNorm(s, vh, r, 0.46f, 0.61f, 0.67f, 0.37f);
        }

        private static void DrawBox(SettingsShape s, VertexHelper vh, Rect r, float x, float y, float w, float h)
        {
            DrawNorm(s, vh, r, x, y, x + w, y);
            DrawNorm(s, vh, r, x + w, y, x + w, y + h);
            DrawNorm(s, vh, r, x + w, y + h, x, y + h);
            DrawNorm(s, vh, r, x, y + h, x, y);
        }

        private static void DrawNorm(SettingsShape s, VertexHelper vh, Rect r, float x1, float y1, float x2, float y2)
        {
            var a = new Vector2(r.xMin + x1 * r.width, r.yMax - y1 * r.height);
            var b = new Vector2(r.xMin + x2 * r.width, r.yMax - y2 * r.height);
            s.AddStrokeSegment(vh, a, b, s.stroke);
        }
    }
}

using UnityEngine;

namespace FPS.UI
{
    /// <summary>像素级二维光栅绘制工具，供军械库准星与弹道曲线纹理生成复用。</summary>
    internal static class WeaponPixelCanvas
    {
        public static void FillRect(Color32[] pixels, int width, int height, int startX, int startY, int rectWidth, int rectHeight, Color32 color)
        {
            int endX = Mathf.Min(width, startX + rectWidth);
            int endY = Mathf.Min(height, startY + rectHeight);
            for (int y = Mathf.Max(0, startY); y < endY; y++)
            {
                for (int x = Mathf.Max(0, startX); x < endX; x++)
                    pixels[y * width + x] = color;
            }
        }

        public static void DrawDot(Color32[] pixels, int width, int height, int centerX, int centerY, float radius, Color32 color)
        {
            int bound = Mathf.CeilToInt(radius + 1f);
            float radiusSq = radius * radius;
            int minY = Mathf.Max(0, centerY - bound), maxY = Mathf.Min(height - 1, centerY + bound);
            int minX = Mathf.Max(0, centerX - bound), maxX = Mathf.Min(width - 1, centerX + bound);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    if ((x - centerX) * (x - centerX) + (y - centerY) * (y - centerY) <= radiusSq)
                        pixels[y * width + x] = color;
                }
            }
        }

        public static void DrawRing(Color32[] pixels, int width, int height, int centerX, int centerY, float radius, float thickness, Color32 color)
        {
            int bound = Mathf.CeilToInt(radius + thickness + 1f);
            float inner = Mathf.Max(0f, radius - thickness * 0.5f), outer = radius + thickness * 0.5f;
            float innerSq = inner * inner, outerSq = outer * outer;
            int minY = Mathf.Max(0, centerY - bound), maxY = Mathf.Min(height - 1, centerY + bound);
            int minX = Mathf.Max(0, centerX - bound), maxX = Mathf.Min(width - 1, centerX + bound);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float distSq = (x - centerX) * (x - centerX) + (y - centerY) * (y - centerY);
                    if (distSq >= innerSq && distSq <= outerSq) pixels[y * width + x] = color;
                }
            }
        }

        public static void DrawSegment(Color32[] pixels, int width, int height, Vector2 fromPoint, Vector2 toPoint, float radius, Color32 color)
        {
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(fromPoint, toPoint) * 1.5f));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 sample = Vector2.Lerp(fromPoint, toPoint, (float)i / steps);
                DrawDot(pixels, width, height, Mathf.RoundToInt(sample.x), Mathf.RoundToInt(sample.y), radius, color);
            }
        }
    }

    /// <summary>军械库瞄具分划板预览纹理与后坐力/腰射散布诊断图表生成器。</summary>
    internal sealed class WeaponArsenalChartGenerator
    {
        private const int RETICLE_WIDTH = 192;
        private const int RETICLE_HEIGHT = 160;
        private const int RECOIL_WIDTH = 560;
        private const int RECOIL_HEIGHT = 220;

        private static readonly Color32 SKY_COLOR = new Color32(198, 214, 232, 255);
        private static readonly Color32 FLOOR_COLOR = new Color32(168, 185, 206, 255);
        private static readonly Color32 SILHOUETTE_COLOR = new Color32(82, 96, 116, 255);
        private static readonly Color32 HOUSING_COLOR = new Color32(28, 34, 44, 255);
        private static readonly Color32 RETICLE_RED = new Color32(245, 48, 62, 255);
        private static readonly Color32 IRON_GLOW = new Color32(120, 240, 140, 255);
        private static readonly Color32 CHART_BG = new Color32(248, 251, 255, 255);
        private static readonly Color32 CHART_GRID = new Color32(224, 234, 248, 255);
        private static readonly Color32 CHART_BLUE = new Color32(31, 108, 214, 255);
        private static readonly Color32 CHART_SOFT_BLUE = new Color32(130, 178, 240, 255);
        private static readonly Color32 CHART_YELLOW = new Color32(255, 212, 46, 255);
        private static readonly Color32 CHART_NAVY = new Color32(21, 46, 88, 255);

        private Texture2D _reticleTexture;
        private Texture2D _recoilTexture;
        private Color32[] _reticlePixels;
        private Color32[] _recoilPixels;
        private int _cachedReticleKey = -1;
        private int _cachedRecoilKey = -1;

        public void Dispose()
        {
            if (_reticleTexture != null) { Object.Destroy(_reticleTexture); _reticleTexture = null; }
            if (_recoilTexture != null) { Object.Destroy(_recoilTexture); _recoilTexture = null; }
            _cachedReticleKey = -1;
            _cachedRecoilKey = -1;
        }

        public Texture2D GetOrRenderReticle(byte sightId)
        {
            if (_cachedReticleKey == sightId && _reticleTexture != null) return _reticleTexture;
            _cachedReticleKey = sightId;
            if (_reticleTexture == null)
            {
                _reticleTexture = new Texture2D(RETICLE_WIDTH, RETICLE_HEIGHT, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                _reticlePixels = new Color32[RETICLE_WIDTH * RETICLE_HEIGHT];
            }
            PaintReticleBackdrop(_reticlePixels);
            PaintSightOverlay(_reticlePixels, sightId);
            _reticleTexture.SetPixels32(_reticlePixels);
            _reticleTexture.Apply();
            return _reticleTexture;
        }

        public Texture2D GetOrRenderRecoilGraph(byte weaponId, byte muzzleId, byte underbarrelId)
        {
            int cacheKey = weaponId | (muzzleId << 4) | (underbarrelId << 8);
            if (_cachedRecoilKey == cacheKey && _recoilTexture != null) return _recoilTexture;
            _cachedRecoilKey = cacheKey;
            if (_recoilTexture == null)
            {
                _recoilTexture = new Texture2D(RECOIL_WIDTH, RECOIL_HEIGHT, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                _recoilPixels = new Color32[RECOIL_WIDTH * RECOIL_HEIGHT];
            }
            PaintRecoilGrid(_recoilPixels);
            PaintRecoilCurve(_recoilPixels, weaponId, muzzleId);
            PaintSpreadRings(_recoilPixels, underbarrelId);
            _recoilTexture.SetPixels32(_recoilPixels);
            _recoilTexture.Apply();
            return _recoilTexture;
        }

        private static void PaintReticleBackdrop(Color32[] pixels)
        {
            int centerX = RETICLE_WIDTH / 2;
            for (int y = 0; y < RETICLE_HEIGHT; y++)
            {
                for (int x = 0; x < RETICLE_WIDTH; x++)
                    pixels[y * RETICLE_WIDTH + x] = ResolveBackdropPixel(x, y, centerX);
            }
        }

        private static Color32 ResolveBackdropPixel(int x, int y, int centerX)
        {
            if (x < 10 || x >= RETICLE_WIDTH - 10 || y < 10 || y >= RETICLE_HEIGHT - 10) return HOUSING_COLOR;
            int offsetX = Mathf.Abs(x - centerX);
            if ((y > 42 && y < 104 && offsetX < 18) || (y >= 104 && y < 122 && offsetX < 9)) return SILHOUETTE_COLOR;
            return y > RETICLE_HEIGHT * 0.44f ? SKY_COLOR : FLOOR_COLOR;
        }

        private static void PaintSightOverlay(Color32[] pixels, byte sightId)
        {
            int centerX = RETICLE_WIDTH / 2, centerY = RETICLE_HEIGHT / 2;
            if (sightId == 0)
            {
                WeaponPixelCanvas.FillRect(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX - 2, centerY - 26, 4, 26, HOUSING_COLOR);
                WeaponPixelCanvas.FillRect(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX - 28, centerY - 20, 12, 16, HOUSING_COLOR);
                WeaponPixelCanvas.FillRect(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX + 16, centerY - 20, 12, 16, HOUSING_COLOR);
                WeaponPixelCanvas.DrawDot(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX, centerY, 2.5f, IRON_GLOW);
                return;
            }
            if (sightId == 4)
            {
                WeaponPixelCanvas.DrawRing(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX, centerY, 22f, 2.2f, RETICLE_RED);
                WeaponPixelCanvas.DrawDot(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX, centerY, 2.6f, RETICLE_RED);
                WeaponPixelCanvas.FillRect(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX - 1, centerY + 22, 2, 6, RETICLE_RED);
                WeaponPixelCanvas.FillRect(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX - 1, centerY - 28, 2, 6, RETICLE_RED);
                WeaponPixelCanvas.FillRect(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX - 28, centerY - 1, 6, 2, RETICLE_RED);
                WeaponPixelCanvas.FillRect(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX + 22, centerY - 1, 6, 2, RETICLE_RED);
                return;
            }
            if (sightId == 5)
            {
                PaintSniperScopeOverlay(pixels, centerX, centerY);
                return;
            }
            WeaponPixelCanvas.DrawDot(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX, centerY, ResolveReflexDotRadius(sightId), RETICLE_RED);
        }

        private static void PaintSniperScopeOverlay(Color32[] pixels, int centerX, int centerY)
        {
            WeaponPixelCanvas.DrawRing(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX, centerY, 62f, 8f, HOUSING_COLOR);
            WeaponPixelCanvas.FillRect(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, 24, centerY, RETICLE_WIDTH - 48, 1, HOUSING_COLOR);
            WeaponPixelCanvas.FillRect(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX, 20, 1, RETICLE_HEIGHT - 40, HOUSING_COLOR);
            for (int i = -3; i <= 3; i++)
            {
                if (i == 0) continue;
                WeaponPixelCanvas.FillRect(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX + i * 14, centerY - 3, 1, 7, HOUSING_COLOR);
                WeaponPixelCanvas.FillRect(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX - 3, centerY + i * 14, 7, 1, HOUSING_COLOR);
            }
            WeaponPixelCanvas.DrawDot(pixels, RETICLE_WIDTH, RETICLE_HEIGHT, centerX, centerY, 2.8f, RETICLE_RED);
        }

        private static float ResolveReflexDotRadius(byte sightId)
        {
            if (sightId == 1) return 3.5f;
            return sightId == 2 ? 4.2f : 2.6f;
        }

        private static void PaintRecoilGrid(Color32[] pixels)
        {
            for (int y = 0; y < RECOIL_HEIGHT; y++)
            {
                for (int x = 0; x < RECOIL_WIDTH; x++)
                {
                    bool onGrid = x < 260 && (x % 32 == 20 || y % 32 == 18);
                    pixels[y * RECOIL_WIDTH + x] = onGrid ? CHART_GRID : CHART_BG;
                }
            }
            WeaponPixelCanvas.FillRect(pixels, RECOIL_WIDTH, RECOIL_HEIGHT, 272, 16, 1, RECOIL_HEIGHT - 32, CHART_GRID);
        }

        private static void PaintRecoilCurve(Color32[] pixels, byte weaponId, byte muzzleId)
        {
            float recoilScale = WeaponLoadoutRules.EffectiveRecoilMultiplier(muzzleId);
            float drift = ResolveRecoilDrift(weaponId, recoilScale);
            Vector2 start = new Vector2(118f, 26f);
            Vector2 middle = new Vector2(118f + drift * 0.22f, 108f);
            Vector2 end = new Vector2(118f + drift, 188f * recoilScale + 8f);
            Vector2 previous = start;
            for (int i = 1; i <= 48; i++)
            {
                float progress = i / 48f;
                float inv = 1f - progress;
                Vector2 sample = inv * inv * start + 2f * inv * progress * middle + progress * progress * end;
                WeaponPixelCanvas.DrawSegment(pixels, RECOIL_WIDTH, RECOIL_HEIGHT, previous, sample, 2.4f, CHART_BLUE);
                previous = sample;
            }
            WeaponPixelCanvas.DrawDot(pixels, RECOIL_WIDTH, RECOIL_HEIGHT, Mathf.RoundToInt(start.x), Mathf.RoundToInt(start.y), 5.2f, CHART_YELLOW);
            WeaponPixelCanvas.DrawDot(pixels, RECOIL_WIDTH, RECOIL_HEIGHT, Mathf.RoundToInt(middle.x), Mathf.RoundToInt(middle.y), 5.2f, CHART_YELLOW);
            WeaponPixelCanvas.DrawDot(pixels, RECOIL_WIDTH, RECOIL_HEIGHT, Mathf.RoundToInt(end.x), Mathf.RoundToInt(end.y), 5.2f, CHART_YELLOW);
        }

        private static float ResolveRecoilDrift(byte weaponId, float recoilScale)
        {
            if (weaponId == 2) return 12f;
            return weaponId == 1 ? 22f : 44f * recoilScale;
        }

        private static void PaintSpreadRings(Color32[] pixels, byte underbarrelId)
        {
            float hipRadius = underbarrelId == 1 ? 33f : 44f;
            WeaponPixelCanvas.DrawRing(pixels, RECOIL_WIDTH, RECOIL_HEIGHT, 355, 118, hipRadius, 3.2f, CHART_BLUE);
            WeaponPixelCanvas.DrawRing(pixels, RECOIL_WIDTH, RECOIL_HEIGHT, 355, 118, hipRadius + 7f, 1.4f, CHART_SOFT_BLUE);
            WeaponPixelCanvas.DrawRing(pixels, RECOIL_WIDTH, RECOIL_HEIGHT, 482, 118, 42f, 1.2f, CHART_GRID);
            WeaponPixelCanvas.DrawRing(pixels, RECOIL_WIDTH, RECOIL_HEIGHT, 482, 118, 12f, 3.2f, CHART_BLUE);
            WeaponPixelCanvas.DrawDot(pixels, RECOIL_WIDTH, RECOIL_HEIGHT, 482, 118, 5.2f, CHART_YELLOW);
            WeaponPixelCanvas.DrawDot(pixels, RECOIL_WIDTH, RECOIL_HEIGHT, 482, 118, 1.8f, CHART_NAVY);
        }
    }
}

using System.Linq;
using UnityEngine;

namespace Overgrowth
{
    /// <summary>
    /// Runtime-generated textures for the painted water/scene layers.
    /// All textures are plain sRGB RGBA32, no mipmaps, clamp wrap.
    /// Colours are the SPEC §19 / §15 values, given as 0-255 RGB.
    /// </summary>
    public static class TextureFactory
    {
        public static Color C(int r, int g, int b, float a = 1f)
            => new Color(r / 255f, g / 255f, b / 255f, a);

        private static Texture2D NewTex(int w, int h, string name)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.name = name;
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        /// <summary>Vertical gradient (top stop first). Height h, width 4.
        /// Stop position 1 = top of the quad (texture row y=h-1 is v=1).</summary>
        public static Texture2D VerticalGradient((float, Color)[] stops, int h = 128)
        {
            var t = NewTex(4, h, "VerticalGradient");
            var px = new Color[4 * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1); // SetPixels row 0 = bottom (v=0)
                px[y * 4] = SampleStops(stops, v);
                px[y * 4 + 1] = px[y * 4];
                px[y * 4 + 2] = px[y * 4];
                px[y * 4 + 3] = px[y * 4];
            }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        private static Color SampleStops((float, Color)[] stops, float v)
        {
            // Stops are authored top-first (position descending, 1.0 -> 0.0);
            // the scan below needs them in ascending position order, otherwise
            // v <= stops[0] is always true and the texture is a solid colour
            // (the top stop). Sort ascending first.
            var ordered = stops.OrderBy(s => s.Item1).ToArray();
            if (v <= ordered[0].Item1) return ordered[0].Item2;
            for (int i = 1; i < ordered.Length; i++)
            {
                if (v <= ordered[i].Item1)
                {
                    float t = (v - ordered[i - 1].Item1) / (ordered[i].Item1 - ordered[i - 1].Item1);
                    return Color.Lerp(ordered[i - 1].Item2, ordered[i].Item2, t);
                }
            }
            return ordered[ordered.Length - 1].Item2;
        }

        /// <summary>Soft radial glow: opaque-ish centre fading to transparent.</summary>
        public static Texture2D RadialGlow(int size, Color colour, float coreAlpha = 1f, float edge = 0.15f)
        {
            var t = NewTex(size, size, "RadialGlow");
            var px = new Color[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - half + 0.5f) * (x - half + 0.5f) + (y - half + 0.5f) * (y - half + 0.5f)) / half;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    a = Mathf.Lerp(0f, coreAlpha, a);
                    if (d > 1f - edge) a *= Mathf.Clamp01((1f - d) / edge);
                    px[y * size + x] = new Color(colour.r, colour.g, colour.b, a * colour.a);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>Bubble ring: white stroked circle + small highlight arc.</summary>
        public static Texture2D BubbleRing(int size = 64)
        {
            var t = NewTex(size, size, "BubbleRing");
            var px = new Color[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.10f);
                    // faint fill
                    float fill = d < 0.86f ? 0.10f * (1f - d) : 0f;
                    // highlight: upper-left crescent
                    float hx = dx + 0.35f, hy = dy - 0.35f;
                    float hd = Mathf.Sqrt(hx * hx + hy * hy);
                    float hi = Mathf.Clamp01(1f - Mathf.Abs(hd - 0.62f) / 0.16f) * 0.9f;
                    float a = Mathf.Clamp01(ring * 0.85f + fill + hi);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>Fullscreen vignette: transparent centre, dark edges.</summary>
        public static Texture2D Vignette(int w, int h, Color edgeColour)
        {
            var t = NewTex(w, h, "Vignette");
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f) / w * 2f - 1f;
                    float ny = (y + 0.5f) / h * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx * 0.72f + ny * ny); // elliptical
                    float a = Mathf.Clamp01((d - 0.55f) / 0.55f);
                    a = a * a;
                    px[y * w + x] = new Color(edgeColour.r, edgeColour.g, edgeColour.b, a * edgeColour.a);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>Soil bed: horizontal soft ellipse falloff x vertical brown gradient.</summary>
        public static Texture2D SoilBed(int w = 256, int h = 32, bool night = false)
        {
            var t = NewTex(w, h, "SoilBed");
            var px = new Color[w * h];
            Color top = night ? C(48, 48, 62, 0.85f) : new Color(96 / 255f, 74 / 255f, 48 / 255f, 0.9f);
            Color bot = night ? C(30, 30, 44, 0.95f) : new Color(58 / 255f, 44 / 255f, 28 / 255f, 0.95f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f) / w * 2f - 1f;
                    float ny = (y + 0.5f) / h; // 0 bottom, 1 top
                    float horiz = Mathf.Clamp01(1f - nx * nx);
                    horiz = horiz * horiz * (3f - 2f * horiz);
                    // vertical: transparent at very top, solid at bottom
                    float vert = Mathf.Clamp01(ny * 1.6f - 0.15f);
                    Color c = Color.Lerp(bot, top, ny);
                    px[y * w + x] = new Color(c.r, c.g, c.b, c.a * horiz * vert);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>
        /// Water surface band (SPEC §19 drawSurface): bright line near the top,
        /// shimmer gradient below, three faint ripple ellipses baked in.
        /// </summary>
        public static Texture2D SurfaceBand(int w = 128, int h = 64, bool night = false)
        {
            var t = NewTex(w, h, "SurfaceBand");
            var px = new Color[w * h];
            Color bandTop = night ? C(235, 225, 190, 0.30f) : C(255, 255, 230, 0.34f);
            Color lineCol = night ? C(240, 230, 200, 0.65f) : C(255, 255, 240, 0.90f);
            float rippleA = night ? 0.38f : 0.45f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float ny = (float)y / (h - 1); // 0 bottom, 1 top
                    // shimmer gradient: strong at the top (just under the line), fading down
                    float g = Mathf.Clamp01((ny - 0.05f) * 1.2f);
                    Color c = new Color(bandTop.r, bandTop.g, bandTop.b, bandTop.a * g);
                    // bright line near top (ny ~0.95)
                    float line = Mathf.Clamp01(1f - Mathf.Abs(ny - 0.95f) / 0.035f);
                    c = Color.Lerp(c, lineCol, line * lineCol.a);
                    // ripple arcs at ny ~0.79 / 0.67 / 0.55, centred at x 0.2/0.5/0.8
                    float[] rx = { 0.20f, 0.50f, 0.80f };
                    float[] ry = { 0.79f, 0.67f, 0.55f };
                    for (int i = 0; i < 3; i++)
                    {
                        float ex = ((x + 0.5f) / w - rx[i]) / (0.17f + i * 0.06f);
                        float ey = (ny - ry[i]) / 0.045f;
                        float ed = Mathf.Sqrt(ex * ex + ey * ey);
                        float arc = Mathf.Clamp01(1f - Mathf.Abs(ed - 1f) / 0.35f);
                        if (ey > 0) arc = 0f; // lower half of ellipse only
                        c.a = Mathf.Clamp01(c.a + arc * rippleA * 0.5f);
                    }
                    px[y * w + x] = c;
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>Moon disc with two crater dots (SPEC §15), 128x128.</summary>
        public static Texture2D MoonDisc(int size = 128)
        {
            var t = NewTex(size, size, "MoonDisc");
            var px = new Color[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = C(228, 236, 255, 0.95f);
                    if (d > 1f)
                    {
                        px[y * size + x] = new Color(0, 0, 0, 0);
                        continue;
                    }
                    // craters at (-4,-3) r3 and (+4,+4) r2 in a 13px disc -> scaled
                    float c1 = Mathf.Sqrt((dx + 0.30f) * (dx + 0.30f) + (dy + 0.23f) * (dy + 0.23f));
                    float c2 = Mathf.Sqrt((dx - 0.30f) * (dx - 0.30f) + (dy - 0.30f) * (dy - 0.30f));
                    if (c1 < 0.23f || c2 < 0.15f) c = C(170, 185, 220, 0.55f);
                    // soft edge
                    if (d > 0.92f) c.a *= Mathf.Clamp01((1f - d) / 0.08f);
                    px[y * size + x] = c;
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>God-ray gradient: bright at top, fading down; soft side falloff.</summary>
        public static Texture2D GodRayGradient(int w = 64, int h = 256)
        {
            var t = NewTex(w, h, "GodRayGradient");
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float ny = (float)y / (h - 1); // 1 at top (SetPixels row 0 = bottom)
                    float nx = (x + 0.5f) / w * 2f - 1f;
                    float side = Mathf.Clamp01(1f - nx * nx);
                    side = side * side;
                    float a = side * Mathf.Clamp01(ny * 1.4f - 0.08f);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }
    }
}

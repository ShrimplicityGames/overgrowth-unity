using UnityEngine;

namespace Overgrowth
{
    /// <summary>
    /// Procedural top-bar icons (SPEC §17, like ShrimpFactory): speaker
    /// (on/off with orange-red X), leaf (Ecosystem), trophy (Achievements,
    /// drawn from the verbatim 48x48 canvas spec in SPEC §19). Real drawn
    /// sprites — never emojis, never text glyphs.
    /// </summary>
    public static class IconFactory
    {
        private const int S = 64;

        private class Canvas
        {
            public readonly Color[] px = new Color[S * S];
            public void Set(int x, int y, Color c)
            {
                if (x < 0 || y < 0 || x >= S || y >= S) return;
                // texture row 0 = bottom; our drawing coords use y-down like canvas
                int ty = (S - 1) - y;
                px[ty * S + x] = c;
            }
            public void FillCircle(float cx, float cy, float r, Color c)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r)), x1 = Mathf.Min(S - 1, Mathf.CeilToInt(cx + r));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r)), y1 = Mathf.Min(S - 1, Mathf.CeilToInt(cy + r));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                        if (dx * dx + dy * dy <= r * r) Set(x, y, c);
                    }
            }
            public void FillRect(float x0, float y0, float x1, float y1, Color c)
            {
                for (int y = Mathf.Max(0, Mathf.FloorToInt(y0)); y <= Mathf.Min(S - 1, Mathf.CeilToInt(y1)); y++)
                    for (int x = Mathf.Max(0, Mathf.FloorToInt(x0)); x <= Mathf.Min(S - 1, Mathf.CeilToInt(x1)); x++)
                        Set(x, y, c);
            }
            public void FillRoundRect(float x0, float y0, float x1, float y1, float r, Color c)
            {
                for (int y = Mathf.Max(0, Mathf.FloorToInt(y0)); y <= Mathf.Min(S - 1, Mathf.CeilToInt(y1)); y++)
                    for (int x = Mathf.Max(0, Mathf.FloorToInt(x0)); x <= Mathf.Min(S - 1, Mathf.CeilToInt(x1)); x++)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, x0 + r, x1 - r);
                        float cy = Mathf.Clamp(y + 0.5f, y0 + r, y1 - r);
                        float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                        if (dx * dx + dy * dy <= r * r) Set(x, y, c);
                    }
            }
            public void FillPoly(Vector2[] poly, Color c)
            {
                float minX = S, minY = S, maxX = 0, maxY = 0;
                foreach (var p in poly)
                {
                    minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                    minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                }
                for (int y = Mathf.Max(0, Mathf.FloorToInt(minY)); y <= Mathf.Min(S - 1, Mathf.CeilToInt(maxY)); y++)
                    for (int x = Mathf.Max(0, Mathf.FloorToInt(minX)); x <= Mathf.Min(S - 1, Mathf.CeilToInt(maxX)); x++)
                    {
                        if (PointInPoly(x + 0.5f, y + 0.5f, poly)) Set(x, y, c);
                    }
            }
            private static bool PointInPoly(float x, float y, Vector2[] poly)
            {
                bool inside = false;
                for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                {
                    if (((poly[i].y > y) != (poly[j].y > y)) &&
                        (x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                        inside = !inside;
                }
                return inside;
            }
            public void RingSegment(float cx, float cy, float r, float thick, float a0Deg, float a1Deg, Color c)
            {
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (Mathf.Abs(d - r) > thick / 2f) continue;
                        float a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                        if (a < 0) a += 360f;
                        if (a0Deg <= a1Deg ? (a >= a0Deg && a <= a1Deg) : (a >= a0Deg || a <= a1Deg))
                            Set(x, y, c);
                    }
            }
            public void ThickLine(float x0, float y0, float x1, float y1, float w, Color c)
            {
                float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
                int steps = Mathf.CeilToInt(len * 2f);
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    FillCircle(Mathf.Lerp(x0, x1, t), Mathf.Lerp(y0, y1, t), w / 2f, c);
                }
            }
        }

        private static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString(h, out var c);
            return c;
        }

        private static Sprite ToSprite(Canvas cv, string name)
        {
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.name = name;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels(cv.px);
            tex.Apply();
            var sp = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            sp.name = name;
            return sp;
        }

        private static Sprite _speakerOn, _speakerOff, _leaf, _trophy;

        public static Sprite SpeakerOn
        {
            get
            {
                if (_speakerOn == null) _speakerOn = BuildSpeaker(false);
                return _speakerOn;
            }
        }

        public static Sprite SpeakerOff
        {
            get
            {
                if (_speakerOff == null) _speakerOff = BuildSpeaker(true);
                return _speakerOff;
            }
        }

        public static Sprite Leaf
        {
            get
            {
                if (_leaf == null) _leaf = BuildLeaf();
                return _leaf;
            }
        }

        public static Sprite Trophy
        {
            get
            {
                if (_trophy == null) _trophy = BuildTrophy();
                return _trophy;
            }
        }

        private static Sprite BuildSpeaker(bool muted)
        {
            var cv = new Canvas();
            Color body = muted ? new Color(0.55f, 0.60f, 0.58f) : Hex("#eaf7ec");
            // cone: bar + flared horn (y-down coords, centre y=32)
            cv.FillPoly(new[]
            {
                new Vector2(13, 26), new Vector2(13, 38), new Vector2(21, 38),
                new Vector2(31, 47), new Vector2(31, 17), new Vector2(21, 26),
            }, body);
            if (!muted)
            {
                // two sound arcs to the right
                cv.RingSegment(20, 32, 12, 3.5f, -55, 55, body);
                cv.RingSegment(20, 32, 19, 3.5f, -48, 48, body);
            }
            else
            {
                Color xcol = Hex("#ff9b7a");
                cv.ThickLine(36, 18, 52, 34, 5f, xcol);
                cv.ThickLine(52, 18, 36, 34, 5f, xcol);
            }
            return ToSprite(cv, muted ? "Icon_SpeakerOff" : "Icon_SpeakerOn");
        }

        private static Sprite BuildLeaf()
        {
            var cv = new Canvas();
            Color body = Hex("#d9f8e8");
            Color vein = Hex("#2e5d3a");
            // leaf: rotated ellipse (45 deg) + pointed tip, centre (32,34)
            float cx = 32f, cy = 34f;
            float ca = Mathf.Cos(Mathf.PI / 4f), sa = Mathf.Sin(Mathf.PI / 4f);
            for (int y = 6; y < 58; y++)
                for (int x = 6; x < 58; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    // rotate into leaf frame (leaf axis = -45deg: tip up-right)
                    float lx = dx * ca + dy * sa;
                    float ly = -dx * sa + dy * ca;
                    // superellipse body + tip taper
                    float a = 13f, b = 21f;
                    float v = Mathf.Pow(Mathf.Abs(lx / a), 2.4f) + Mathf.Pow(Mathf.Abs(ly / b), 2.4f);
                    // pointed tip: narrow the far end
                    float taper = ly > 0 ? Mathf.Clamp01(1f - (ly - 10f) / 14f) : 1f;
                    if (v <= 1f && Mathf.Abs(lx) <= a * (0.35f + 0.65f * taper) + 1.5f)
                        cv.Set(x, y, body);
                }
            // vein along the leaf axis + stem
            cv.ThickLine(24, 46, 42, 18, 2.2f, vein);
            cv.ThickLine(24, 46, 20, 52, 3f, vein);
            // side veins
            cv.ThickLine(30, 38, 38, 32, 1.4f, vein);
            cv.ThickLine(32, 34, 40, 28, 1.4f, vein);
            cv.ThickLine(28, 40, 20, 34, 1.4f, vein);
            return ToSprite(cv, "Icon_Leaf");
        }

        private static Sprite BuildTrophy()
        {
            // SPEC §19 trophy icon, 48x48 canvas scaled to 64.
            float k = 64f / 48f;
            var cv = new Canvas();
            // dark rounded-rect background
            cv.FillRoundRect(2.5f * k, 2.5f * k, 45.5f * k, 45.5f * k, 14f * k, new Color(0.06f, 0.11f, 0.09f, 0.98f));
            // moss tufts (behind cup)
            cv.FillCircle(9 * k, 7 * k, 3.4f * k, Hex("#285f2c"));
            cv.FillCircle(37 * k, 8 * k, 3.4f * k, Hex("#4f9a43"));
            cv.FillCircle(8 * k, 33 * k, 3.4f * k, Hex("#347a34"));
            cv.FillCircle(38 * k, 34 * k, 3.4f * k, Hex("#5fa14b"));
            Color gold = Hex("#c58f32");
            Color goldDark = Hex("#81551d");
            // handles: outer half-rings
            cv.RingSegment(12 * k, 17 * k, 6 * k, 4.2f * k, 90, 270, gold);
            cv.RingSegment(36 * k, 17 * k, 6 * k, 4.2f * k, 270, 90, gold);
            // cup: vertical gold gradient approximated in 3 bands
            cv.FillRoundRect(14 * k, 8 * k, 34 * k, 14 * k, 4 * k, Hex("#f4cf68"));
            cv.FillRoundRect(14 * k, 14 * k, 34 * k, 19 * k, 2 * k, Hex("#d59a35"));
            cv.FillRoundRect(14 * k, 19 * k, 34 * k, 23 * k, 4 * k, Hex("#6c4415"));
            // stem trapezoid
            cv.FillPoly(new[]
            {
                new Vector2(16 * k, 21 * k), new Vector2(32 * k, 21 * k),
                new Vector2(28 * k, 27 * k), new Vector2(20 * k, 27 * k),
            }, Hex("#d59a35"));
            // base
            cv.FillRoundRect(16 * k, 33 * k, 32 * k, 37 * k, 2 * k, gold);
            cv.FillRoundRect(11 * k, 37 * k, 37 * k, 42 * k, 3 * k, goldDark);
            // highlight
            cv.FillRoundRect(16 * k, 10 * k, 25 * k, 12 * k, 2 * k, new Color(1f, 0.96f, 0.66f, 0.62f));
            return ToSprite(cv, "Icon_Trophy");
        }
    }
}

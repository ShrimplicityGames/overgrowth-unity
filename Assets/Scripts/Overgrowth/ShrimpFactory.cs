using UnityEngine;

namespace Overgrowth
{
    /// <summary>
    /// Procedurally generates the shrimp pixel sprite from the VERBATIM rect
    /// list in SPEC §19 (drawShrimp). Local bounds x -18..+44, y -11..+25.
    /// One texture per type (red/blue/purple); point filter, no anti-aliasing.
    /// The sprite faces LEFT in local space (eye at x≈-7, tail at +25..+44)
    /// and is flipped by facing direction via transform scale.
    /// </summary>
    public static class ShrimpFactory
    {
        // (x, y, w, h, paletteKey) — y is the HTML canvas y (down positive);
        // we flip y when writing into the texture (texture row 0 = bottom).
        private struct Rect { public int x, y, w, h; public string c; public Rect(int x, int y, int w, int h, string c) { this.x = x; this.y = y; this.w = w; this.h = h; this.c = c; } }

        private static readonly Rect[] Rects = new Rect[]
        {
            new Rect(-18,-6,1,1,"orange"), new Rect(-17,-8,1,1,"orange"), new Rect(-16,-10,1,1,"orange"),
            new Rect(-15,-11,1,2,"orange"), new Rect(-18,-3,1,1,"orange"), new Rect(-16,-3,1,1,"orange"),
            new Rect(-14,-2,1,1,"orange"), new Rect(-16,-5,4,2,"mid"), new Rect(-14,-4,6,2,"orange"),
            new Rect(-12,-3,7,3,"orange"), new Rect(-10,0,5,2,"mid"), new Rect(-8,-7,8,2,"orange"),
            new Rect(-10,-5,13,3,"orange"), new Rect(-9,-2,14,4,"mid"), new Rect(-7,2,11,3,"dark"),
            new Rect(0,-8,7,2,"orange"), new Rect(6,-9,8,2,"orange"), new Rect(13,-8,8,2,"orange"),
            new Rect(20,-7,5,2,"mid"), new Rect(6,-7,8,2,"orange"), new Rect(2,-5,25,4,"light"),
            new Rect(5,-1,26,4,"orange"), new Rect(6,3,23,3,"mid"), new Rect(10,6,16,3,"dark"),
            new Rect(27,-5,8,4,"orange"), new Rect(31,-2,8,4,"mid"), new Rect(34,2,7,5,"orange"),
            new Rect(35,7,6,5,"mid"), new Rect(33,12,6,5,"orange"), new Rect(29,17,7,5,"dark"),
            new Rect(25,21,7,4,"mid"), new Rect(37,5,5,3,"orange"), new Rect(41,4,3,2,"mid"),
            new Rect(41,8,3,2,"light"), new Rect(37,11,4,2,"dark"), new Rect(40,6,2,4,"mid"),
            new Rect(4,-7,6,1,"pale"), new Rect(11,-7,5,1,"light"), new Rect(20,-5,4,1,"pale"),
            new Rect(34,4,3,1,"pale"), new Rect(32,15,3,1,"light"),
            new Rect(4,3,2,5,"mid"), new Rect(12,2,2,6,"mid"), new Rect(20,1,2,6,"mid"),
            new Rect(28,0,2,6,"mid"), new Rect(34,6,2,5,"mid"),
            new Rect(-4,5,1,4,"orange"), new Rect(-3,8,1,2,"mid"), new Rect(3,6,1,4,"orange"),
            new Rect(4,9,1,2,"mid"), new Rect(10,7,1,4,"orange"), new Rect(11,10,1,2,"mid"),
            new Rect(17,7,1,4,"orange"), new Rect(18,10,1,2,"mid"), new Rect(24,7,1,3,"orange"),
            new Rect(25,9,1,2,"mid"),
            new Rect(-6,3,8,2,"shadow"), new Rect(6,8,16,2,"shadow"), new Rect(27,23,5,2,"shadow"),
            new Rect(-7,-4,3,4,"eye"), new Rect(-6,-4,1,1,"white"),
        };

        public const int MinX = -18, MaxX = 44, MinY = -11, MaxY = 25; // inclusive bounds
        public const int TexW = MaxX - MinX + 1; // 63
        public const int TexH = MaxY - MinY + 1; // 37

        private static Color Shade(Color baseCol, float percent)
        {
            float f = 1f + percent / 100f;
            return new Color(
                Mathf.Clamp01(baseCol.r * f), Mathf.Clamp01(baseCol.g * f), Mathf.Clamp01(baseCol.b * f), 1f);
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        /// <summary>Builds the pixel texture for one shrimp type ("red","blue","purple").</summary>
        public static Texture2D BuildTexture(string type)
        {
            Color baseCol = type == "purple" ? Hex("#7c3aed") : type == "blue" ? Hex("#2563eb") : Hex("#d62828");
            var palette = new System.Collections.Generic.Dictionary<string, Color>
            {
                ["dark"] = Shade(baseCol, -38),
                ["mid"] = baseCol,
                ["orange"] = Shade(baseCol, 12),
                ["light"] = Shade(baseCol, 42),
                ["pale"] = type == "purple" ? Hex("#dcc7ff") : type == "blue" ? Hex("#b7d4ff") : Hex("#ffc9b5"),
                ["eye"] = Hex("#050505"),
                ["white"] = Color.white,
                ["shadow"] = new Color(0f, 0f, 0f, 0.20f),
            };

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[TexW * TexH]; // transparent by default
            foreach (var r in Rects)
            {
                Color c = palette[r.c];
                for (int dx = 0; dx < r.w; dx++)
                    for (int dy = 0; dy < r.h; dy++)
                    {
                        int lx = r.x + dx - MinX;
                        int ly = r.y + dy - MinY; // HTML y down; texture row 0 = bottom, so invert
                        int ty = (TexH - 1) - ly;
                        if (lx >= 0 && lx < TexW && ty >= 0 && ty < TexH)
                            px[ty * TexW + lx] = c;
                    }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Sprite from a generated texture. 100 px = 1 world unit.</summary>
        public static Sprite BuildSprite(string type)
        {
            var tex = BuildTexture(type);
            tex.name = "Shrimp_" + type;
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, TexW, TexH), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Soft radial blob texture (white, for moss-node placeholder views).</summary>
        public static Texture2D BuildBlobTexture(int size = 64)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color[size * size];
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a); // smoothstep
                    px[y * size + x] = new Color(1f, 1f, 1f, a * 0.9f);
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}

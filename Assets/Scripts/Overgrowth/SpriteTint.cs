using System.Collections.Generic;
using UnityEngine;

namespace Overgrowth
{
    /// <summary>
    /// Hue-shift tinting of the painted moss/plant sprites, per SPEC §19.
    /// tintSprite rule: only 45% of the shortest hue shift toward the target
    /// hue, saturation blended 72% sprite / 28% target, lightness 78% / 22%.
    /// Night adds the per-pixel shift r*0.55+30, g*0.62+44, b*0.78+70.
    /// Results are cached (texture + Unlit transparent material) by
    /// source|targetRGB|night — the HTML caches by img|targetRGB|night too.
    /// A soft underpainting blob in the muted strain colour is composited
    /// behind the sprite (the HTML draws 4 radial blobs per node so patches
    /// merge into a carpet).
    ///
    /// COHERENCE NOTE: the shift direction is computed ONCE per sprite from
    /// its dominant hue (circular mean of saturated pixels), then applied
    /// uniformly to every pixel. A per-pixel shortest-path shift splits
    /// sprites whose hue range straddles the ±180° boundary — verified on
    /// moss-tuft toward purple: yellow highlights flipped through red
    /// (340°) while the green mass went to teal (160°), so one tuft came
    /// out pink AND teal. One uniform shift keeps each tuft one coherent,
    /// muted, natural colour, which is what the 45% rule is for.
    /// Requires the source PNGs to be imported readable (SetupOvergrowthVisuals).
    /// </summary>
    public static class SpriteTint
    {
        public static readonly Color BaseGreen = new Color(46f / 255f, 110f / 255f, 52f / 255f);

        private static readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Texture2D> _srcCache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, float> _dominantHueCache = new Dictionary<string, float>();

        /// <summary>Strain colour muted 45% toward natural base green [46,110,52].</summary>
        public static Color MutedStrainColor(Color strain)
        {
            return new Color(
                strain.r * 0.55f + BaseGreen.r * 0.45f,
                strain.g * 0.55f + BaseGreen.g * 0.45f,
                strain.b * 0.55f + BaseGreen.b * 0.45f, 1f);
        }

        public static Color NightShift(Color c)
        {
            return new Color(
                c.r * 0.55f + 30f / 255f,
                c.g * 0.62f + 44f / 255f,
                c.b * 0.78f + 70f / 255f, c.a);
        }

        public static Texture2D LoadSource(string resourceName)
        {
            if (_srcCache.TryGetValue(resourceName, out var t)) return t;
            t = Resources.Load<Texture2D>("Overgrowth/" + resourceName);
            if (t == null) Debug.LogError("SpriteTint: missing resource Overgrowth/" + resourceName);
            _srcCache[resourceName] = t;
            return t;
        }

        /// <summary>
        /// Dominant hue of a source sprite: circular mean of the hues of
        /// saturated opaque pixels (sampled). Used to pick ONE shift
        /// direction for the whole sprite (see coherence note above).
        /// </summary>
        private static float DominantHue(string resourceName, Color32[] px)
        {
            if (_dominantHueCache.TryGetValue(resourceName, out var cached)) return cached;
            double sx = 0, sy = 0;
            int n = 0;
            int step = Mathf.Max(1, px.Length / 2000);
            for (int i = 0; i < px.Length; i += step)
            {
                var c = px[i];
                if (c.a < 200) continue;
                Color.RGBToHSV(c, out float h, out float s, out float v);
                if (s < 0.15f) continue;
                double a = h * System.Math.PI * 2.0;
                sx += System.Math.Cos(a);
                sy += System.Math.Sin(a);
                n++;
            }
            float mean = 0f;
            if (n > 0)
            {
                mean = (float)(System.Math.Atan2(sy, sx) / (System.Math.PI * 2.0));
                if (mean < 0f) mean += 1f;
            }
            _dominantHueCache[resourceName] = mean;
            return mean;
        }

        /// <summary>
        /// Tinted copy of a source sprite. target = the strain colour to shift
        /// toward (or a tint target like the back-plant green). Set target to
        /// null to skip the hue shift (raw sprite, optionally night-shifted).
        /// </summary>
        public static Texture2D GetTinted(string resourceName, Color? target, bool night, bool withBlob)
        {
            string key = resourceName + "|" + (target.HasValue
                ? $"{target.Value.r:F3},{target.Value.g:F3},{target.Value.b:F3}" : "raw")
                + "|" + (night ? "n" : "d") + "|" + (withBlob ? "b" : "x");
            if (_texCache.TryGetValue(key, out var cached)) return cached;

            var src = LoadSource(resourceName);
            if (src == null) return null;
            var px = src.GetPixels32();
            int w = src.width, h = src.height;

            Color targetCol = target ?? Color.white;
            Color.RGBToHSV(targetCol, out float th, out float ts, out float tv);
            // One uniform hue delta for the whole sprite (coherence note above).
            float hueDelta = 0f;
            if (target.HasValue)
            {
                float dh = th - DominantHue(resourceName, px);
                if (dh > 0.5f) dh -= 1f;
                else if (dh < -0.5f) dh += 1f;
                hueDelta = 0.45f * dh;
            }
            Color blobCol = target.HasValue ? MutedStrainColor(targetCol) : new Color(0.18f, 0.43f, 0.20f);
            if (night) blobCol = NightShift(blobCol);

            float cx = w / 2f, cy = h / 2f;
            float rx = w * 0.48f, ry = h * 0.48f * 0.72f; // blob ellipse, squash 0.72

            for (int i = 0; i < px.Length; i++)
            {
                int x = i % w, y = i / w;
                Color32 s = px[i];
                float sa = s.a / 255f;

                // underpainting blob (behind the sprite)
                float bx = (x + 0.5f - cx) / rx, by = (y + 0.5f - cy) / ry;
                float bd = bx * bx + by * by;
                float ba = 0f;
                if (withBlob && bd < 1f)
                {
                    float f = 1f - bd;
                    ba = 0.42f * f * f * (3f - 2f * f);
                }

                float r, g, b, a;
                if (sa > 0.003f)
                {
                    Color c = s;
                    if (target.HasValue)
                    {
                        Color.RGBToHSV(c, out float hh, out float ss, out float vv);
                        hh += hueDelta;
                        if (hh < 0f) hh += 1f;
                        else if (hh >= 1f) hh -= 1f;
                        ss = ss * 0.72f + ts * 0.28f;
                        vv = vv * 0.78f + tv * 0.22f;
                        c = Color.HSVToRGB(hh, ss, vv);
                    }
                    if (night) c = NightShift(c);
                    r = c.r; g = c.g; b = c.b; a = sa;
                }
                else
                {
                    r = blobCol.r; g = blobCol.g; b = blobCol.b; a = 0f;
                }

                // composite sprite over blob
                float outA = a + ba * (1f - a);
                if (outA > 0.001f)
                {
                    r = (r * a + blobCol.r * ba * (1f - a)) / outA;
                    g = (g * a + blobCol.g * ba * (1f - a)) / outA;
                    b = (b * a + blobCol.b * ba * (1f - a)) / outA;
                }
                else { r = g = b = 0f; }
                px[i] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                    (byte)Mathf.Clamp(Mathf.RoundToInt(outA * 255f), 0, 255));
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "Tinted_" + key;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(px);
            tex.Apply();
            _texCache[key] = tex;
            return tex;
        }

        /// <summary>URP Unlit transparent material for a texture (shared/cached).</summary>
        public static Material GetMaterial(string resourceName, Color? target, bool night, bool withBlob)
        {
            string key = resourceName + "|" + (target.HasValue
                ? $"{target.Value.r:F3},{target.Value.g:F3},{target.Value.b:F3}" : "raw")
                + "|" + (night ? "n" : "d") + "|" + (withBlob ? "b" : "x");
            if (_matCache.TryGetValue(key, out var m)) return m;
            var tex = GetTinted(resourceName, target, night, withBlob);
            if (tex == null) return null;
            m = MakeUnlitTransparent(tex, Color.white);
            m.name = "MossMat_" + key;
            _matCache[key] = m;
            return m;
        }

        /// <summary>Plain Unlit transparent material (no tint cache) for a texture.</summary>
        public static Material MakeUnlitTransparent(Texture2D tex, Color colour)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader);
            mat.mainTexture = tex;
            mat.color = colour;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        /// <summary>URP Unlit additive material (god rays, glows, light pool).
        /// Blend is (SrcAlpha, One): the fragment's alpha — texture falloff x
        /// material alpha — scales the added colour. (One, One) ignores alpha
        /// entirely, so every glow/ray/particle added at full white strength
        /// and the bokeh rendered as hard white squares.</summary>
        public static Material MakeUnlitAdditive(Texture2D tex, Color colour)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader);
            mat.mainTexture = tex;
            mat.color = colour;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        /// <summary>URP Lit material with alpha-clip cutout (rock relief).</summary>
        public static Material MakeLitCutout(Texture2D tex, Color colour, float cutoff = 0.4f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(shader);
            mat.mainTexture = tex;
            mat.color = colour;
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", cutoff);
            mat.EnableKeyword("_ALPHATEST_ON");
            return mat;
        }
    }
}

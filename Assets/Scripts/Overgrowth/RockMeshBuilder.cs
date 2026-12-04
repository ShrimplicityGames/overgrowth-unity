using System.Collections.Generic;
using UnityEngine;

namespace Overgrowth
{
    /// <summary>
    /// Sculpted rock relief mesh (DECISIONS #12): a grid over the painted-rock
    /// footprint, displaced toward the camera by a dome profile + layered
    /// value-noise cragginess, textured with painted-rock.png and alpha-clipped
    /// so the texture's own silhouette is the rock's outline. The mesh is
    /// built in local space (origin = footprint centre); the RockPlaceholder
    /// GameObject is repositioned to put the footprint base at world y=-1.66
    /// (SPEC §19 rockBaseY) with scale 1.
    ///
    /// The same relief function drives moss placement: DomeDepth() returns
    /// the front-face z at a moss node's (rx, ry) so tufts sit ON the rock.
    /// </summary>
    public static class RockMeshBuilder
    {
        public const float RockWorldW = 3.783f;            // RockWpx 378.3 / 100
        public const float RockWorldH = 2.724f;            // RockHpx 272.4 / 100 (SPEC rock box)
        public const float BaseWorldY = -1.66f;            // RockBaseYPx 588 -> world
        public const float ImageAspect = 377f / 608f;      // painted-rock.png
        public static readonly float FootprintH = RockWorldW * ImageAspect; // 2.345
        public static readonly float FootprintCentreY = BaseWorldY + FootprintH / 2f; // -0.4875

        public const float MaxBulge = 0.52f;   // dome front-most offset (toward camera)
        public const int NoiseSeed = 1337;

        /// <summary>Relief z (negative = toward camera) at footprint UV coords.</summary>
        public static float ReliefZ(float u, float v, int seed = NoiseSeed)
        {
            // u,v in [-1,1] across the footprint.
            float du = Mathf.Clamp01(1f - u * u);
            float dv = Mathf.Sin(Mathf.PI * Mathf.Clamp01((v + 1f) / 2f));
            float dome = Mathf.Pow(du, 0.85f) * Mathf.Pow(Mathf.Max(0f, dv), 0.9f);
            float n = MeshKit.Fbm2D(u * 3.1f + 11f, v * 3.1f + 5f, seed);
            float fine = MeshKit.Fbm2D(u * 7.3f + 31f, v * 7.3f + 17f, seed + 40);
            float z = MaxBulge * dome + (n - 0.5f) * 0.24f * dome + (fine - 0.5f) * 0.07f * dome;
            return -Mathf.Max(0f, z);
        }

        /// <summary>Front-face z at a moss node's rock-relative coords (SPEC §2 rx/ry).</summary>
        public static float DomeDepth(float rx, float ry)
        {
            float nodeX = rx * RockWorldW; // world x (rock centred at 0)
            float nodeY = BaseWorldY + ry * RockWorldH; // world y above base
            float u = nodeX / (RockWorldW / 2f);
            float v = (nodeY - FootprintCentreY) / (FootprintH / 2f);
            return ReliefZ(Mathf.Clamp(u, -1f, 1f), Mathf.Clamp(v, -1f, 1f));
        }

        /// <summary>Approx surface tilt (degrees) at a node, for orienting tufts.</summary>
        public static Vector2 SurfaceTilt(float rx, float ry)
        {
            float nodeX = rx * RockWorldW;
            float nodeY = BaseWorldY + ry * RockWorldH;
            float u = nodeX / (RockWorldW / 2f);
            float v = (nodeY - FootprintCentreY) / (FootprintH / 2f);
            float e = 0.06f;
            float dzdu = (ReliefZ(u + e, v) - ReliefZ(u - e, v)) / (2f * e);
            float dzdv = (ReliefZ(u, v + e) - ReliefZ(u, v - e)) / (2f * e);
            // z is in world units per unit-u/v; convert slope to degrees (clamped).
            float tiltX = Mathf.Clamp(-Mathf.Atan(dzdv / (FootprintH / 2f)) * Mathf.Rad2Deg, -28f, 28f);
            float tiltY = Mathf.Clamp(Mathf.Atan(dzdu / (RockWorldW / 2f)) * Mathf.Rad2Deg, -28f, 28f);
            return new Vector2(tiltX, tiltY);
        }

        /// <summary>Builds the relief mesh for a footprint of (w,h) with a noise seed.</summary>
        public static Mesh Build(float w, float h, int seed, int cols = 48, int rows = 30)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int j = 0; j <= rows; j++)
            {
                float v = (float)j / rows * 2f - 1f;
                for (int i = 0; i <= cols; i++)
                {
                    float u = (float)i / cols * 2f - 1f;
                    float z = ReliefZ(u, v, seed);
                    verts.Add(new Vector3(u * w / 2f, v * h / 2f, z));
                    uvs.Add(new Vector2((u + 1f) / 2f, (v + 1f) / 2f));
                }
            }
            int stride = cols + 1;
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    int a = j * stride + i, b = a + 1, c = a + stride, d = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d });
                }
            var m = new Mesh { name = "RockRelief" };
            m.vertices = verts.ToArray();
            m.uv = uvs.ToArray();
            m.triangles = tris.ToArray();
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ---- rockPath silhouette (SPEC §19), in rock-box units ----
        // Returned as a polygon in local coords: x in [-0.5,0.5]*rw, y above base in [0,1]*rh.
        // Used only for reference/clipping checks; the visible outline comes from
        // the painted texture's alpha (alpha-clip material).
        public static Vector2[] RockPathPolygon(int samplesPerCurve = 24)
        {
            // Control points in (x/rw, y/rh-above-base) with canvas y flipped.
            Vector2 P(float x, float y) => new Vector2(x, y);
            var pts = new List<Vector2>();
            Cubic(pts, P(-0.46f, 0.06f), P(-0.46f, 0.52f), P(-0.34f, 0.78f), P(-0.16f, 0.72f), samplesPerCurve);
            Cubic(pts, P(-0.16f, 0.72f), P(-0.06f, 0.68f), P(-0.02f, 0.62f), P(0.06f, 0.66f), samplesPerCurve);
            Cubic(pts, P(0.06f, 0.66f), P(0.18f, 0.98f), P(0.40f, 0.86f), P(0.46f, 0.38f), samplesPerCurve);
            Cubic(pts, P(0.46f, 0.38f), P(0.46f, 0.10f), P(0.40f, -0.06f), P(0.10f, -0.06f), samplesPerCurve);
            Cubic(pts, P(0.10f, -0.06f), P(-0.20f, -0.08f), P(-0.38f, -0.04f), P(-0.46f, 0.06f), samplesPerCurve);
            return pts.ToArray();
        }

        private static void Cubic(List<Vector2> pts, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float mt = 1f - t;
                pts.Add(new Vector2(
                    mt * mt * mt * p0.x + 3f * mt * mt * t * p1.x + 3f * mt * t * t * p2.x + t * t * t * p3.x,
                    mt * mt * mt * p0.y + 3f * mt * mt * t * p1.y + 3f * mt * t * t * p2.y + t * t * t * p3.y));
            }
        }
    }
}

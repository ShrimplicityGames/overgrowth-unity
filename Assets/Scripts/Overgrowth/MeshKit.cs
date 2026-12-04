using System.Collections.Generic;
using UnityEngine;

namespace Overgrowth
{
    /// <summary>
    /// Small mesh-building helpers + the deterministic Park-Miller RNG used
    /// by the HTML reference (seed = (seed*16807) % 2147483647).
    /// All meshes are XY-plane facing +Z (camera looks along +Z from -Z).
    /// </summary>
    public static class MeshKit
    {
        // ---------- deterministic RNG (Park-Miller, as in the HTML) ----------
        public struct ParkMiller
        {
            private long _seed;
            public ParkMiller(long seed) { _seed = seed <= 0 ? 1 : seed; }
            public float Next()
            {
                _seed = (_seed * 16807) % 2147483647;
                return (float)_seed / 2147483647f;
            }
        }

        // ---------- value noise (for the rock relief) ----------
        public static float ValueNoise2D(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3f - 2f * xf);
            float v = yf * yf * (3f - 2f * yf);
            float h00 = Hash(xi, yi, seed), h10 = Hash(xi + 1, yi, seed);
            float h01 = Hash(xi, yi + 1, seed), h11 = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(h00, h10, u), Mathf.Lerp(h01, h11, u), v);
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 974634211;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return ((h & 0x7fffffff) % 10000) / 10000f;
            }
        }

        public static float Fbm2D(float x, float y, int seed)
        {
            float a = 0.55f * ValueNoise2D(x, y, seed)
                    + 0.30f * ValueNoise2D(x * 2.13f + 7.7f, y * 2.13f + 3.1f, seed + 5)
                    + 0.15f * ValueNoise2D(x * 4.31f + 13.7f, y * 4.31f + 9.4f, seed + 11);
            return a; // ~0..1
        }

        // ---------- quad meshes ----------
        /// <summary>XY quad centred at origin, facing +Z, full 0..1 UVs.</summary>
        public static Mesh Quad(float w, float h)
        {
            var m = new Mesh { name = "Quad" };
            float hw = w / 2f, hh = h / 2f;
            m.vertices = new[]
            {
                new Vector3(-hw, -hh, 0f), new Vector3(hw, -hh, 0f),
                new Vector3(hw, hh, 0f), new Vector3(-hw, hh, 0f),
            };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            return m;
        }

        /// <summary>XY quad with its base (y=0) at the origin, top at y=h.</summary>
        public static Mesh QuadBottomPivot(float w, float h)
        {
            var m = new Mesh { name = "QuadBottomPivot" };
            float hw = w / 2f;
            m.vertices = new[]
            {
                new Vector3(-hw, 0f, 0f), new Vector3(hw, 0f, 0f),
                new Vector3(hw, h, 0f), new Vector3(-hw, h, 0f),
            };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            return m;
        }

        /// <summary>
        /// Moss tuft mesh: a front-facing quad plus a second quad yawed by
        /// <paramref name="sideYawDeg"/> and pushed back, so the tuft reads as a
        /// layered 3D cluster from the fixed front camera. UVs cover the full
        /// sprite on both quads. <paramref name="yShift"/> (fraction of height)
        /// drops the quads below the anchor — used for hanging strands.
        /// </summary>
        public static Mesh MossTuftMesh(float w, float h, float sideYawDeg, float drape, float yShift = 0f)
        {
            var m = new Mesh { name = "MossTuft" };
            float hw = w / 2f, hh = h / 2f;
            float yDrop = yShift * h;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var norms = new List<Vector3>();

            // front quad (z = 0)
            int b = 0;
            verts.AddRange(new[]
            {
                new Vector3(-hw, -hh - yDrop, 0f), new Vector3(hw, -hh - yDrop, 0f),
                new Vector3(hw, hh - yDrop, 0f), new Vector3(-hw, hh - yDrop, 0f),
            });
            uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            tris.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            for (int i = 0; i < 4; i++) norms.Add(Vector3.forward);

            // side quad: yawed, narrower, pushed back, slightly lower (drape)
            float yaw = sideYawDeg * Mathf.Deg2Rad;
            float cw = Mathf.Cos(yaw), sw = Mathf.Sin(yaw);
            float sideW = hw * 0.86f;
            float zBack = -0.10f;
            b = 4;
            Vector3[] side =
            {
                new Vector3(-sideW, -hh - drape - yDrop, 0f), new Vector3(sideW, -hh - drape - yDrop, 0f),
                new Vector3(sideW, hh - yDrop, 0f), new Vector3(-sideW, hh - yDrop, 0f),
            };
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = side[i];
                verts.Add(new Vector3(p.x * cw, p.y, p.x * sw + zBack));
                norms.Add(new Vector3(-sw, 0f, cw).normalized);
            }
            uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            tris.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });

            m.vertices = verts.ToArray();
            m.uv = uvs.ToArray();
            m.triangles = tris.ToArray();
            m.normals = norms.ToArray();
            return m;
        }

        /// <summary>Tube along a polyline (driftwood). Closed caps off.</summary>
        public static Mesh Tube(Vector3[] pts, float radius, int radialSegs = 6)
        {
            int n = pts.Length;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int i = 0; i < n; i++)
            {
                Vector3 dir;
                if (i == 0) dir = (pts[1] - pts[0]).normalized;
                else if (i == n - 1) dir = (pts[n - 1] - pts[n - 2]).normalized;
                else dir = (pts[i + 1] - pts[i - 1]).normalized;
                // frame: pick a stable side vector (tube lives in XY plane, so Z is the binormal)
                Vector3 side = Vector3.Cross(dir, Vector3.forward).normalized;
                Vector3 up = Vector3.Cross(side, dir).normalized;
                for (int j = 0; j <= radialSegs; j++)
                {
                    float a = (float)j / radialSegs * Mathf.PI * 2f;
                    Vector3 off = side * Mathf.Cos(a) * radius + up * Mathf.Sin(a) * radius;
                    verts.Add(pts[i] + off);
                    norms.Add(off.normalized);
                    uvs.Add(new Vector2((float)j / radialSegs, (float)i / (n - 1)));
                }
            }
            int ring = radialSegs + 1;
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < radialSegs; j++)
                {
                    int a = i * ring + j, b = a + ring;
                    tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            var m = new Mesh { name = "Tube" };
            m.vertices = verts.ToArray();
            m.normals = norms.ToArray();
            m.uv = uvs.ToArray();
            m.triangles = tris.ToArray();
            return m;
        }

        // ---------- per-colour merged mesh (pebbles / grass / flowers) ----------
        /// <summary>
        /// Collects quads/circles/blades grouped by exact colour; Build() makes
        /// one Mesh+Material per colour (plain URP Unlit, colour = material colour).
        /// </summary>
        public class ColorMeshBuilder
        {
            private readonly Dictionary<Color, List<Vector3>> _verts = new Dictionary<Color, List<Vector3>>();
            private readonly Dictionary<Color, List<Vector2>> _uvs = new Dictionary<Color, List<Vector2>>();
            private readonly Dictionary<Color, List<int>> _tris = new Dictionary<Color, List<int>>();

            private void Ensure(Color c)
            {
                if (!_verts.ContainsKey(c))
                {
                    _verts[c] = new List<Vector3>();
                    _uvs[c] = new List<Vector2>();
                    _tris[c] = new List<int>();
                }
            }

            public void AddQuad(Vector3 centre, Vector2 size, float rotZDeg, Color c, float z = 0f)
            {
                Ensure(c);
                var v = _verts[c]; var t = _tris[c]; var u = _uvs[c];
                float r = rotZDeg * Mathf.Deg2Rad;
                float cr = Mathf.Cos(r), sr = Mathf.Sin(r);
                float hx = size.x / 2f, hy = size.y / 2f;
                Vector2[] corners = { new Vector2(-hx, -hy), new Vector2(hx, -hy), new Vector2(hx, hy), new Vector2(-hx, hy) };
                int b = v.Count;
                for (int i = 0; i < 4; i++)
                {
                    Vector2 p = corners[i];
                    Vector2 rp = new Vector2(p.x * cr - p.y * sr, p.x * sr + p.y * cr);
                    v.Add(new Vector3(centre.x + rp.x, centre.y + rp.y, z));
                    u.Add(new Vector2(i == 0 || i == 3 ? 0 : 1, i < 2 ? 0 : 1));
                }
                t.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }

            /// <summary>Flat disc (triangle fan) in the XY plane.</summary>
            public void AddCircle(Vector3 centre, float radius, Color c, int segs = 8, float z = 0f)
            {
                Ensure(c);
                var v = _verts[c]; var t = _tris[c]; var u = _uvs[c];
                int b = v.Count;
                v.Add(new Vector3(centre.x, centre.y, z));
                u.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= segs; i++)
                {
                    float a = (float)i / segs * Mathf.PI * 2f;
                    v.Add(new Vector3(centre.x + Mathf.Cos(a) * radius, centre.y + Mathf.Sin(a) * radius, z));
                    u.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int i = 0; i < segs; i++)
                    t.AddRange(new[] { b, b + 1 + i, b + 2 + i });
            }

            /// <summary>Tapered blade: base width w at basePos, tip pulled by lean.</summary>
            public void AddBlade(Vector3 basePos, float height, float width, float lean, Color c, float z = 0f)
            {
                Ensure(c);
                var v = _verts[c]; var t = _tris[c]; var u = _uvs[c];
                int b = v.Count;
                float hw = width / 2f;
                v.Add(new Vector3(basePos.x - hw, basePos.y, z));
                v.Add(new Vector3(basePos.x + hw, basePos.y, z));
                v.Add(new Vector3(basePos.x + lean + hw * 0.25f, basePos.y + height, z));
                v.Add(new Vector3(basePos.x + lean - hw * 0.25f, basePos.y + height, z));
                u.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                t.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }

            /// <summary>Builds one child GameObject per colour under parent.</summary>
            public List<GameObject> Build(GameObject parent, string prefix, Material baseMaterial, int sortingOrder = 1)
            {
                var gos = new List<GameObject>();
                foreach (var kv in _verts)
                {
                    var m = new Mesh { name = prefix + "_mesh" };
                    m.vertices = kv.Value.ToArray();
                    m.uv = _uvs[kv.Key].ToArray();
                    m.triangles = _tris[kv.Key].ToArray();
                    var norms = new Vector3[kv.Value.Count];
                    for (int i = 0; i < norms.Length; i++) norms[i] = Vector3.forward;
                    m.normals = norms;
                    var go = new GameObject(prefix + "_" + ColorUtility.ToHtmlStringRGB(kv.Key));
                    go.transform.SetParent(parent.transform, false);
                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = m;
                    var mr = go.AddComponent<MeshRenderer>();
                    var mat = new Material(baseMaterial) { color = kv.Key };
                    mat.name = prefix + "_mat";
                    mr.sharedMaterial = mat;
                    mr.sortingOrder = sortingOrder;
                    gos.Add(go);
                }
                return gos;
            }

            public void Clear()
            {
                _verts.Clear(); _uvs.Clear(); _tris.Clear();
            }
        }
    }
}

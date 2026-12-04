using System.Collections.Generic;
using UnityEngine;

namespace Overgrowth
{
    /// <summary>
    /// Builds the painted-realistic 3D scene (DECISIONS #12) at runtime under
    /// SceneRoot: layered teal water, god rays, sun/moon, light pool, surface
    /// band, vignette, back plants, substrate, succession features, and the
    /// bubble / bokeh / dust particle systems. Keeps the placeholder
    /// GameObjects (RockPlaceholder / MossLayer / WaterVolume) and the
    /// OvergrowthShaderRef quad untouched. Orthographic camera is kept —
    /// depth comes from layering, lighting and fog-like gradients, and the
    /// NodePx()-&gt;PxToWorld() mapping stays exact.
    ///
    /// World: 3.9 x 8.44 units (100 px = 1 u), camera ortho size 4.22 at
    /// z=-10 looking +Z. Smaller z = closer to camera.
    /// </summary>
    public class SceneParts
    {
        // ---- water / atmosphere ----
        private Material _waterMat;
        private Texture2D _waterDayTex, _waterNightTex;
        private Material _hazeMat;
        private Texture2D _hazeDayTex, _hazeNightTex;
        private Material _vignetteMat;
        private Texture2D _vigDayTex, _vigNightTex;
        private Material _surfaceMat;
        private Texture2D _surfDayTex, _surfNightTex;
        private Material _rayMat;
        private readonly List<Transform> _rays = new List<Transform>();
        private GameObject _sunGlowGo, _moonGlowGo, _moonDiscGo;
        private Material _sunGlowMat, _moonGlowMat;
        private Material _lightPoolMat;
        private Material _rockMat;

        // ---- plants / substrate ----
        private MeshRenderer _plantLeftSr, _plantRightSr;
        private Material _plantDayMat, _plantNightMat;
        private Transform _plantLeft, _plantRight;
        private GameObject _substrateGo;
        private GrassField _grass, _s3Grass;

        // ---- particles ----
        private ParticleSystem _bubbles, _bokeh, _dust;
        private Material _bubbleMat, _bokehMat, _dustMat;
        private int _lastFlow = -1;

        // ---- succession ----
        private Material _stoneMat, _branchDarkMat, _branchLightMat, _branchBarkMat;
        private GameObject _s4Go;
        private bool _night;

        // ============================== build ==============================

        public static SceneParts Build(SceneView sv)
        {
            var p = new SceneParts();
            var root = sv.sceneRoot;

            // ---------- rock: sculpted relief mesh + painted texture ----------
            var rockTex = SpriteTint.LoadSource("painted-rock");
            p._rockMat = SpriteTint.MakeLitCutout(rockTex, Color.white, 0.4f);
            p._rockMat.name = "RockPaintedMat";
            var rockGo = sv.rockPlaceholder.gameObject;
            rockGo.transform.localPosition = new Vector3(0f, RockMeshBuilder.FootprintCentreY, 0f);
            rockGo.transform.localScale = Vector3.one;
            rockGo.transform.localRotation = Quaternion.identity;
            var rockMf = rockGo.GetComponent<MeshFilter>();
            if (rockMf == null) rockMf = rockGo.AddComponent<MeshFilter>();
            rockMf.sharedMesh = RockMeshBuilder.Build(RockMeshBuilder.RockWorldW, RockMeshBuilder.FootprintH, RockMeshBuilder.NoiseSeed);
            var rockMr = rockGo.GetComponent<MeshRenderer>();
            rockMr.sharedMaterial = p._rockMat;
            rockMr.sortingOrder = 0;
            var rockCol = rockGo.GetComponent<Collider>();
            if (rockCol != null) rockCol.enabled = false;

            // ground shadow under the rock (SPEC §19 baked shadow)
            var shadowTex = TextureFactory.RadialGlow(128, Color.black, 0.5f);
            var shadowMat = SpriteTint.MakeUnlitTransparent(shadowTex, new Color(0f, 0f, 0f, 0.5f));
            var shadow = NewQuad(root, "GroundShadow", MeshKit.Quad(3.55f, 0.72f), shadowMat, new Vector3(0f, -1.62f, 0.3f));
            shadow.GetComponent<MeshRenderer>().sortingOrder = 0;

            // ---------- water back plane (replaces the WaterVolume cube) ----------
            p._waterDayTex = TextureFactory.VerticalGradient(new (float, Color)[]
            {
                (1f, TextureFactory.C(181, 233, 180)), (0.82f, TextureFactory.C(99, 201, 155)),
                (0.55f, TextureFactory.C(42, 158, 125)), (0.28f, TextureFactory.C(18, 95, 73)),
                (0f, TextureFactory.C(6, 43, 32)),
            });
            p._waterNightTex = TextureFactory.VerticalGradient(new (float, Color)[]
            {
                (1f, TextureFactory.C(46, 90, 72)), (0.55f, TextureFactory.C(23, 53, 40)),
                (0f, TextureFactory.C(4, 22, 15)),
            });
            p._waterMat = SpriteTint.MakeUnlitTransparent(p._waterDayTex, Color.white);
            // opaque backdrop: no blending, renders in the opaque pass
            p._waterMat.SetFloat("_Surface", 0f);
            p._waterMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            p._waterMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            p._waterMat.SetInt("_ZWrite", 1);
            p._waterMat.DisableKeyword("_ALPHABLEND_ON");
            p._waterMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            p._waterMat.name = "WaterGradientMat";
            var waterGo = sv.waterVolume.gameObject;
            waterGo.transform.localPosition = new Vector3(0f, 0f, 1.5f);
            waterGo.transform.localScale = Vector3.one;
            waterGo.transform.localRotation = Quaternion.identity;
            var waterMf = waterGo.GetComponent<MeshFilter>();
            waterMf.sharedMesh = MeshKit.Quad(3.9f, 8.44f);
            var waterMr = waterGo.GetComponent<MeshRenderer>();
            waterMr.sharedMaterial = p._waterMat;
            var waterCol = waterGo.GetComponent<Collider>();
            if (waterCol != null) waterCol.enabled = false;

            // ---------- front haze + vignette (depth / fog feel) ----------
            p._hazeDayTex = TextureFactory.VerticalGradient(new (float, Color)[]
            {
                (1f, TextureFactory.C(47, 163, 126, 0.03f)), (0f, TextureFactory.C(20, 98, 76, 0.09f)),
            });
            p._hazeNightTex = TextureFactory.VerticalGradient(new (float, Color)[]
            {
                (1f, TextureFactory.C(23, 53, 40, 0.04f)), (0f, TextureFactory.C(4, 22, 15, 0.12f)),
            });
            p._hazeMat = SpriteTint.MakeUnlitTransparent(p._hazeDayTex, Color.white);
            var haze = NewQuad(root, "WaterHazeFront", MeshKit.Quad(3.9f, 8.44f), p._hazeMat, new Vector3(0f, 0f, -2.5f));
            haze.GetComponent<MeshRenderer>().sortingOrder = 8;

            p._vigDayTex = TextureFactory.Vignette(128, 256, TextureFactory.C(10, 30, 18, 0.15f));
            p._vigNightTex = TextureFactory.Vignette(128, 256, TextureFactory.C(4, 18, 14, 0.30f));
            p._vignetteMat = SpriteTint.MakeUnlitTransparent(p._vigDayTex, Color.white);
            var vig = NewQuad(root, "Vignette", MeshKit.Quad(3.9f, 8.44f), p._vignetteMat, new Vector3(0f, 0f, -3f));
            vig.GetComponent<MeshRenderer>().sortingOrder = 9;

            // ---------- god rays (SPEC §19 drawGodRays) ----------
            var rayTex = TextureFactory.GodRayGradient();
            p._rayMat = SpriteTint.MakeUnlitAdditive(rayTex, new Color(1f, 0.96f, 0.78f, 0.06f));
            p._rayMat.name = "GodRayMat";
            for (int i = 0; i < 4; i++)
            {
                float t = i / 3f;
                float baseXpx = 390f * (0.16f + t * 0.7f);
                float baseX = (baseXpx / 390f - 0.5f) * 3.9f;
                float topW = (10f + i * 4f) / 100f;
                float botW = (46f + i * 14f) / 100f;
                float topY = 4.4f, botY = topY - 844f * 0.72f / 100f;
                float slant = 0.72f;
                var mesh = new Mesh { name = "GodRay_" + i };
                mesh.vertices = new[]
                {
                    new Vector3(baseX - topW / 2f, topY, 0f), new Vector3(baseX + topW / 2f, topY, 0f),
                    new Vector3(baseX - slant + botW / 2f, botY, 0f), new Vector3(baseX - slant - botW / 2f, botY, 0f),
                };
                mesh.uv = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
                mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                var n = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
                mesh.normals = n;
                var go = new GameObject("GodRay_" + i);
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(0f, 0f, 1.0f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = p._rayMat;
                mr.sortingOrder = 1;
                p._rays.Add(go.transform);
            }

            // ---------- sun glow / moon glow + disc (SPEC §15) ----------
            var glowTex = TextureFactory.RadialGlow(256, Color.white, 1f);
            p._sunGlowMat = SpriteTint.MakeUnlitAdditive(glowTex, new Color(1f, 0.96f, 0.78f, 0.30f));
            p._sunGlowGo = NewQuad(root, "SunGlow", MeshKit.Quad(7.6f, 7.6f), p._sunGlowMat, new Vector3(0.47f, 3.80f, 1.2f));
            p._sunGlowGo.GetComponent<MeshRenderer>().sortingOrder = 1;
            p._moonGlowMat = SpriteTint.MakeUnlitAdditive(glowTex, new Color(0.75f, 0.84f, 1f, 0.34f));
            p._moonGlowGo = NewQuad(root, "MoonGlow", MeshKit.Quad(7.6f, 7.6f), p._moonGlowMat, new Vector3(1.09f, 3.46f, 1.2f));
            p._moonGlowGo.GetComponent<MeshRenderer>().sortingOrder = 1;
            var moonTex = TextureFactory.MoonDisc();
            var moonMat = SpriteTint.MakeUnlitTransparent(moonTex, Color.white);
            p._moonDiscGo = NewQuad(root, "MoonDisc", MeshKit.Quad(0.26f, 0.26f), moonMat, new Vector3(1.09f, 3.46f, 1.1f));
            p._moonDiscGo.GetComponent<MeshRenderer>().sortingOrder = 1;

            // ---------- light pool over the rock ----------
            p._lightPoolMat = SpriteTint.MakeUnlitAdditive(glowTex, new Color(0.75f, 1f, 0.80f, 0.10f));
            var pool = NewQuad(root, "LightPool", MeshKit.Quad(4.4f, 3.4f), p._lightPoolMat, new Vector3(0f, -0.2f, -0.6f));
            pool.GetComponent<MeshRenderer>().sortingOrder = 4;

            // ---------- surface band (SPEC §19 drawSurface) ----------
            p._surfDayTex = TextureFactory.SurfaceBand(128, 64, false);
            p._surfNightTex = TextureFactory.SurfaceBand(128, 64, true);
            p._surfaceMat = SpriteTint.MakeUnlitTransparent(p._surfDayTex, Color.white);
            var surf = NewQuad(root, "SurfaceBand", MeshKit.Quad(3.9f, 0.58f), p._surfaceMat, new Vector3(0f, 3.39f, -1.8f));
            surf.GetComponent<MeshRenderer>().sortingOrder = 8;

            // ---------- back plants (SPEC §19 drawBackPlants) ----------
            p._plantDayMat = SpriteTint.GetMaterial("tall-plant", new Color(34f / 255f, 110f / 255f, 58f / 255f), false, false);
            p._plantNightMat = SpriteTint.GetMaterial("tall-plant", new Color(30f / 255f, 78f / 255f, 50f / 255f), true, false);
            float plantH = (588f - 70f) * 0.62f / 100f; // 3.21
            float plantW = plantH * 238f / 784f;        // 0.97
            p._plantLeft = NewQuad(root, "BackPlant_Left", MeshKit.QuadBottomPivot(plantW, plantH), p._plantDayMat, new Vector3(-1.87f, -1.66f, 0.9f)).transform;
            p._plantLeftSr = p._plantLeft.GetComponent<MeshRenderer>();
            p._plantLeftSr.sortingOrder = 0;
            p._plantRight = NewQuad(root, "BackPlant_Right", MeshKit.QuadBottomPivot(plantW, plantH), p._plantDayMat, new Vector3(0.90f, -1.66f, 0.9f)).transform;
            p._plantRightSr = p._plantRight.GetComponent<MeshRenderer>();
            p._plantRightSr.sortingOrder = 0;

            // ---------- cool fill light (models the relief form) ----------
            var fillGo = new GameObject("FillLight");
            fillGo.transform.SetParent(root, false);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.62f, 0.78f, 0.95f);
            fill.intensity = 0.30f;
            fillGo.transform.rotation = Quaternion.Euler(35f, 140f, 0f);

            // ---------- substrate ----------
            p._substrateGo = new GameObject("Substrate");
            p._substrateGo.transform.SetParent(root, false);
            var soilTex = TextureFactory.SoilBed(256, 32, false);
            var soilMat = SpriteTint.MakeUnlitTransparent(soilTex, Color.white);
            var soil = NewQuad(p._substrateGo.transform, "SoilBed", MeshKit.Quad(5.0f, 0.24f), soilMat, new Vector3(0f, -1.63f, -0.15f));
            soil.GetComponent<MeshRenderer>().sortingOrder = 1;
            p.BuildPebblesAndTufts(false);
            p._grass = new GrassField(p._substrateGo.transform, "Grass", GrassField.SubstrateBlades());
            p._grass.Rebuild(0f, false);

            // ---------- succession geometry (SPEC §14) ----------
            p.BuildSuccession(sv);

            // ---------- particles ----------
            p._bubbles = BuildParticles(root, "Bubbles", TextureFactory.BubbleRing(),
                new Vector3(0f, -1.5f, 0f), new Vector3(2.4f, 0.1f, 0.4f),
                48, 18f, new Vector2(0.03f, 0.09f), 0.30f, 0.60f, 7, false);
            p._bubbleMat = p._bubbles.GetComponent<ParticleSystemRenderer>().material;
            p._bokeh = BuildParticles(root, "Bokeh", TextureFactory.RadialGlow(64, Color.white, 1f),
                new Vector3(0f, 1.2f, 0.8f), new Vector3(3.6f, 2.0f, 0.2f),
                12, 22f, new Vector2(0.04f, 0.15f), 0.05f, 0.10f, 6, true);
            p._bokehMat = p._bokeh.GetComponent<ParticleSystemRenderer>().material;
            p._dust = BuildParticles(root, "Dust", TextureFactory.RadialGlow(32, Color.white, 1f),
                new Vector3(0f, 0.5f, 0.5f), new Vector3(3.6f, 6.0f, 0.3f),
                48, 30f, new Vector2(0.008f, 0.02f), 0.03f, 0.50f, 6, false);
            p._dustMat = p._dust.GetComponent<ParticleSystemRenderer>().material;
            var dustMain = p._dust.main;
            dustMain.startColor = new ParticleSystem.MinMaxGradient(TextureFactory.C(216, 239, 224, 0.5f));

            return p;
        }

        // ============================== per-frame ==============================

        public void Sync(float time, GameManager gm)
        {
            if (gm == null) return;
            // back-plant sway (SPEC §19: sin(time*0.4 + side*2.2)*4px)
            if (_plantLeft != null)
            {
                _plantLeft.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 0.4f) * 0.9f);
                _plantRight.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 0.4f + 2.2f) * 0.9f);
            }
            // god-ray drift
            for (int i = 0; i < _rays.Count; i++)
            {
                var t = _rays[i];
                var pos = t.position;
                pos.x = Mathf.Sin(time * 0.1f + i * 2.1f) * 0.12f;
                t.position = pos;
            }
            // light pool: SPEC §19 alpha = 0.10 + min(0.12, light*0.014) + lightPulse*0.12
            if (_lightPoolMat != null)
            {
                float a = _night ? 0.10f : 0.10f + Mathf.Min(0.12f, gm.Light * 0.014f) + gm.LightPulse * 0.12f;
                var c = _lightPoolMat.color;
                c.a = Mathf.Clamp01(a);
                _lightPoolMat.color = c;
                if (!_night)
                {
                    var rc = _rayMat.color;
                    rc.a = 0.06f + gm.Light * 0.003f;
                    _rayMat.color = rc;
                }
            }
            // bubbles follow Flow (SPEC §18: target min(90, 48+flow*4))
            if (_bubbles != null && gm.Flow != _lastFlow)
            {
                _lastFlow = gm.Flow;
                int target = Mathf.Min(90, 48 + gm.Flow * 4);
                var main = _bubbles.main;
                main.maxParticles = target;
                var em = _bubbles.emission;
                em.rateOverTime = target / 18f;
            }
            _grass?.Rebuild(time, _night);
            _s3Grass?.Rebuild(time, _night);
        }

        // ============================== night ==============================

        public void ApplyNight(bool night)
        {
            _night = night;
            if (_waterMat != null) _waterMat.mainTexture = night ? _waterNightTex : _waterDayTex;
            if (_hazeMat != null) _hazeMat.mainTexture = night ? _hazeNightTex : _hazeDayTex;
            if (_vignetteMat != null) _vignetteMat.mainTexture = night ? _vigNightTex : _vigDayTex;
            if (_surfaceMat != null) _surfaceMat.mainTexture = night ? _surfNightTex : _surfDayTex;
            if (_rayMat != null)
            {
                _rayMat.color = night
                    ? new Color(1f, 0.92f, 0.70f, 0.04f)
                    : new Color(1f, 0.96f, 0.78f, 0.06f);
            }
            if (_rays.Count == 4) _rays[3].gameObject.SetActive(!night); // 4 day / 3 night
            if (_sunGlowGo != null) _sunGlowGo.SetActive(!night);
            if (_moonGlowGo != null) _moonGlowGo.SetActive(night);
            if (_moonDiscGo != null) _moonDiscGo.SetActive(night);
            if (_lightPoolMat != null)
                _lightPoolMat.color = night
                    ? new Color(0.55f, 0.72f, 0.60f, 0.10f)
                    : new Color(0.75f, 1f, 0.80f, 0.10f);
            if (_plantLeftSr != null) _plantLeftSr.sharedMaterial = night ? _plantNightMat : _plantDayMat;
            if (_plantRightSr != null) _plantRightSr.sharedMaterial = night ? _plantNightMat : _plantDayMat;
            if (_plantDayMat != null) { var c = _plantDayMat.color; c.a = night ? 0.5f : 0.85f; _plantDayMat.color = c; }
            if (_plantNightMat != null) { var c = _plantNightMat.color; c.a = night ? 0.5f : 0.85f; _plantNightMat.color = c; }
            if (_rockMat != null)
                _rockMat.color = night ? new Color(0.55f, 0.57f, 0.52f) : Color.white;
            if (_bubbleMat != null)
            {
                var bm = _bubbles.main;
                bm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, night ? 0.35f : 0.60f));
            }
            if (_bokehMat != null)
                _bokehMat.color = night ? new Color(0.85f, 0.88f, 0.70f, 1f) : new Color(1f, 0.98f, 0.86f, 1f);
            if (_stoneMat != null)
                _stoneMat.color = night ? new Color(0.42f, 0.38f, 0.33f) : new Color(0.9f, 0.85f, 0.78f);
            if (_branchDarkMat != null) _branchDarkMat.color = night ? TextureFactory.C(69, 58, 48) : TextureFactory.C(90, 65, 40);
            if (_branchLightMat != null) _branchLightMat.color = night ? TextureFactory.C(93, 80, 68) : TextureFactory.C(125, 92, 56);
            if (_branchBarkMat != null) _branchBarkMat.color = night ? TextureFactory.C(50, 44, 40) : TextureFactory.C(58, 42, 24);
            BuildPebblesAndTufts(night);
            _grass?.SetNight(night);
            _s3Grass?.SetNight(night);
        }

        // ---------- QA diagnostic (temporary, build5 fix pass) ----------
        /// <summary>Dump the water texture samples + additive material blend state so
        /// the lighting fix can be verified at runtime. Temporary diagnostic.</summary>
        public void QaDumpScene()
        {
            if (_waterDayTex != null)
            {
                Color top = _waterDayTex.GetPixel(0, _waterDayTex.height - 1);
                Color mid = _waterDayTex.GetPixel(0, _waterDayTex.height / 2);
                Color bot = _waterDayTex.GetPixel(0, 0);
                Debug.Log("QADIAG waterDay top=" + ColStr(top) + " mid=" + ColStr(mid) + " bot=" + ColStr(bot));
            }
            if (_waterNightTex != null)
            {
                Color top = _waterNightTex.GetPixel(0, _waterNightTex.height - 1);
                Color bot = _waterNightTex.GetPixel(0, 0);
                Debug.Log("QADIAG waterNight top=" + ColStr(top) + " bot=" + ColStr(bot));
            }
            Debug.Log("QADIAG waterMat tex=" + (_waterMat != null && _waterMat.mainTexture != null ? _waterMat.mainTexture.name : "null")
                + " queue=" + (_waterMat != null ? _waterMat.renderQueue.ToString() : "?"));
            DumpMat("sunGlow", _sunGlowMat, _sunGlowGo);
            DumpMat("ray", _rayMat, null);
            DumpMat("lightPool", _lightPoolMat, null);
            DumpMat("bokeh", _bokehMat, _bokeh != null ? _bokeh.gameObject : null);
            DumpMat("bubble", _bubbleMat, _bubbles != null ? _bubbles.gameObject : null);
            DumpMat("haze", _hazeMat, null);
        }

        private static void DumpMat(string name, Material m, GameObject go)
        {
            if (m == null) { Debug.Log("QADIAG mat " + name + ": null"); return; }
            Debug.Log("QADIAG mat " + name + " color=" + ColStr(m.color)
                + " queue=" + m.renderQueue
                + " src=" + m.GetInt("_SrcBlend") + " dst=" + m.GetInt("_DstBlend")
                + " zwrite=" + m.GetInt("_ZWrite")
                + " tex=" + (m.mainTexture != null ? m.mainTexture.name : "null")
                + (go != null ? " goActive=" + go.activeSelf : ""));
        }

        private static string ColStr(Color c)
        {
            return "(" + Mathf.RoundToInt(c.r * 255) + "," + Mathf.RoundToInt(c.g * 255) + "," + Mathf.RoundToInt(c.b * 255) + "," + c.a.ToString("F2") + ")";
        }

        // ============================== substrate ==============================

        private void BuildPebblesAndTufts(bool night)
        {
            if (_substrateGo == null) return;
            var old = _substrateGo.transform.Find("Pebbles");
            if (old != null) Object.Destroy(old.gameObject);
            var pebGo = new GameObject("Pebbles");
            pebGo.transform.SetParent(_substrateGo.transform, false);
            var b = new MeshKit.ColorMeshBuilder();
            var rng = new MeshKit.ParkMiller(2468);
            Color[] dayCols =
            {
                new Color(0.72f, 0.66f, 0.52f), new Color(0.60f, 0.60f, 0.58f), new Color(0.42f, 0.38f, 0.32f),
            };
            Color[] nightCols =
            {
                new Color(0.45f, 0.50f, 0.60f), new Color(0.36f, 0.42f, 0.52f), new Color(0.28f, 0.32f, 0.42f),
            };
            Color[] cols = night ? nightCols : dayCols;
            var whiteMat = SpriteTint.MakeUnlitTransparent(null, Color.white);
            for (int i = 0; i < 64; i++)
            {
                float x = (rng.Next() * 2f - 1f) * 1.79f;
                float y = -1.61f - rng.Next() * 0.11f;
                float r = 0.008f + rng.Next() * 0.022f;
                Color c = cols[i % 3];
                b.AddCircle(new Vector3(x, y, 0f), r, c, 8);
                // lit top-edge dot
                Color lit = new Color(Mathf.Min(1f, c.r * 1.35f), Mathf.Min(1f, c.g * 1.35f), Mathf.Min(1f, c.b * 1.35f));
                b.AddCircle(new Vector3(x - r * 0.2f, y + r * 0.45f, 0f), r * 0.35f, lit, 6);
            }
            // 6 leafy tufts (short stem + 3 leaves)
            var rng2 = new MeshKit.ParkMiller(987);
            Color leaf = night ? TextureFactory.C(77, 133, 120) : TextureFactory.C(74, 158, 92);
            Color stem = night ? TextureFactory.C(61, 106, 114) : TextureFactory.C(63, 158, 87);
            for (int i = 0; i < 6; i++)
            {
                float x = -1.6f + rng2.Next() * 3.2f;
                float y = -1.66f;
                b.AddBlade(new Vector3(x, y, 0f), 0.09f, 0.012f, 0.01f, stem);
                for (int l = 0; l < 3; l++)
                {
                    float lx = x + (l - 1) * 0.035f;
                    float ly = y + 0.06f + (l % 2) * 0.025f;
                    b.AddCircle(new Vector3(lx, ly, 0f), 0.018f, leaf, 6);
                }
            }
            b.Build(pebGo, "Pebbles", whiteMat, 1);
        }

        // ============================== succession ==============================

        private void BuildSuccession(SceneView sv)
        {
            // S1 — second stone (SPEC §14): small sculpted dome, left base.
            var stoneGo = sv.successionStone;
            if (stoneGo != null)
            {
                stoneGo.transform.localPosition = new Vector3(-1.365f, -1.47f, -0.3f);
                stoneGo.transform.localScale = Vector3.one;
                stoneGo.transform.localRotation = Quaternion.identity;
                var mf = stoneGo.GetComponent<MeshFilter>();
                mf.sharedMesh = RockMeshBuilder.Build(0.72f, 0.34f, 777, 24, 14);
                var tex = SpriteTint.LoadSource("painted-rock");
                _stoneMat = SpriteTint.MakeLitCutout(tex, new Color(0.9f, 0.85f, 0.78f), 0.4f);
                _stoneMat.name = "SuccessionStoneMat";
                stoneGo.GetComponent<MeshRenderer>().sharedMaterial = _stoneMat;
                var col = stoneGo.GetComponent<Collider>();
                if (col != null) col.enabled = false;
            }

            // S2 — driftwood branch (SPEC §14): two-tone tube along a quadratic.
            var branchGo = sv.successionBranch;
            if (branchGo != null)
            {
                branchGo.transform.localPosition = new Vector3(0f, 0f, -0.3f);
                branchGo.transform.localScale = Vector3.one;
                branchGo.transform.localRotation = Quaternion.identity;
                var oldMf = branchGo.GetComponent<MeshFilter>();
                if (oldMf != null) Object.Destroy(oldMf);
                var oldMr = branchGo.GetComponent<MeshRenderer>();
                if (oldMr != null) Object.Destroy(oldMr);
                var col = branchGo.GetComponent<Collider>();
                if (col != null) col.enabled = false;
                Vector3[] curve = SampleQuadratic(
                    Px(296.4f, 562f), Px(335.4f, 536f), Px(378.3f, 530f), 16);
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                _branchDarkMat = new Material(lit) { color = TextureFactory.C(90, 65, 40) };
                _branchLightMat = new Material(lit) { color = TextureFactory.C(125, 92, 56) };
                _branchBarkMat = new Material(lit) { color = TextureFactory.C(58, 42, 24) };
                AddTube(branchGo.transform, "BranchOuter", curve, 0.08f, _branchDarkMat, 0f);
                AddTube(branchGo.transform, "BranchInner", curve, 0.05f, _branchLightMat, -0.02f);
                Vector3[] bark = SampleQuadratic(
                    Px(296.4f, 562f) + new Vector3(0.03f, 0.02f, 0f),
                    Px(335.4f, 536f) + new Vector3(0.03f, 0.02f, 0f),
                    Px(378.3f, 530f) + new Vector3(0.03f, 0.02f, 0f), 16);
                AddTube(branchGo.transform, "BranchBark", bark, 0.012f, _branchBarkMat, -0.04f);
            }

            // S3 — foreground plant cluster (SPEC §14): 9 swaying blades.
            var plantsGo = sv.successionPlants;
            if (plantsGo != null)
            {
                plantsGo.transform.localPosition = new Vector3(0f, 0f, -0.3f);
                plantsGo.transform.localScale = Vector3.one;
                plantsGo.transform.localRotation = Quaternion.identity;
                var oldKids = new List<GameObject>();
                foreach (Transform child in plantsGo.transform) oldKids.Add(child.gameObject);
                foreach (var kid in oldKids) Object.Destroy(kid);
                var blades = new List<GrassField.Blade>();
                for (int i = 0; i < 9; i++)
                {
                    float bx = 327.6f - 30f + i * 8f;
                    float wx = (bx / 390f - 0.5f) * 3.9f;
                    float h = (30f + ((i * 37) % 36)) / 100f;
                    blades.Add(new GrassField.Blade(wx, -1.68f, h, 0.03f, i % 2, i));
                }
                _s3Grass = new GrassField(plantsGo.transform, "S3Plants", blades,
                    new[] { TextureFactory.C(63, 158, 87), TextureFactory.C(87, 185, 106) },
                    new[] { TextureFactory.C(61, 106, 114), TextureFactory.C(77, 133, 120) }, 0.7f);
                _s3Grass.Rebuild(0f, false);
            }

            // S4 — tiny white flowers among the plants (SPEC §14).
            var flowersGo = sv.successionFlowers;
            if (flowersGo != null)
            {
                flowersGo.transform.localPosition = new Vector3(0f, 0f, -0.4f);
                flowersGo.transform.localScale = Vector3.one;
                flowersGo.transform.localRotation = Quaternion.identity;
                var oldFlowers = new List<GameObject>();
                foreach (Transform child in flowersGo.transform) oldFlowers.Add(child.gameObject);
                foreach (var kid in oldFlowers) Object.Destroy(kid);
                _s4Go = flowersGo;
                var b = new MeshKit.ColorMeshBuilder();
                var whiteMat = SpriteTint.MakeUnlitTransparent(null, Color.white);
                Color stem = TextureFactory.C(63, 158, 87);
                Color petal = new Color(1f, 1f, 1f, 0.92f);
                Color centre = TextureFactory.C(232, 201, 106);
                for (int i = 0; i < 5; i++)
                {
                    float fx = ((0.78f + i * 0.035f) - 0.5f) * 3.9f;
                    float fy = (0.5f - (588f - 18f - ((i * 23) % 22)) / 844f) * 8.44f;
                    b.AddBlade(new Vector3(fx, -1.68f, 0f), fy + 1.68f, 0.012f, 0f, stem);
                    for (int k = 0; k < 4; k++)
                    {
                        float a = k * Mathf.PI / 2f;
                        b.AddCircle(new Vector3(fx + Mathf.Cos(a) * 0.022f, fy + Mathf.Sin(a) * 0.022f, 0f), 0.016f, petal, 6);
                    }
                    b.AddCircle(new Vector3(fx, fy, 0f), 0.012f, centre, 6);
                }
                b.Build(flowersGo, "Flowers", whiteMat, 2);
            }
        }

        private static Vector3 Px(float px, float py)
        {
            return new Vector3((px / 390f - 0.5f) * 3.9f, (0.5f - py / 844f) * 8.44f, 0f);
        }

        private static Vector3[] SampleQuadratic(Vector3 p0, Vector3 p1, Vector3 p2, int n)
        {
            var pts = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n, mt = 1f - t;
                pts[i] = new Vector3(
                    mt * mt * p0.x + 2f * mt * t * p1.x + t * t * p2.x,
                    mt * mt * p0.y + 2f * mt * t * p1.y + t * t * p2.y,
                    mt * mt * p0.z + 2f * mt * t * p1.z + t * t * p2.z);
            }
            return pts;
        }

        private static void AddTube(Transform parent, string name, Vector3[] curve, float radius, Material mat, float zOff)
        {
            var pts = new Vector3[curve.Length];
            for (int i = 0; i < curve.Length; i++)
            {
                pts[i] = curve[i];
                pts[i].z += zOff;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshKit.Tube(pts, radius, 6);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = 1;
        }

        // ============================== particles ==============================

        private static ParticleSystem BuildParticles(Transform root, string name, Texture2D tex,
            Vector3 pos, Vector3 box, int max, float lifetime, Vector2 sizeRange,
            float riseSpeed, float alpha, int sortingOrder, bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = lifetime;
            main.loop = true;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeRange.x, sizeRange.y);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, alpha));
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = max / lifetime;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = riseSpeed;
            vel.space = ParticleSystemSimulationSpace.World;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.6f;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sortingOrder = sortingOrder;
            rend.material = additive
                ? SpriteTint.MakeUnlitAdditive(tex, Color.white)
                : SpriteTint.MakeUnlitTransparent(tex, Color.white);
            return ps;
        }

        // ============================== helpers ==============================

        private static GameObject NewQuad(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }
    }

    /// <summary>
    /// Swaying grass blades as per-colour meshes, rebuilt each frame with a
    /// sine sway at the tips (SPEC §19 substrate / §14 succession plants).
    /// </summary>
    internal class GrassField
    {
        public struct Blade
        {
            public float x, baseY, height, width;
            public int colorIdx, phase;
            public Blade(float x, float baseY, float height, float width, int colorIdx, int phase)
            {
                this.x = x; this.baseY = baseY; this.height = height; this.width = width;
                this.colorIdx = colorIdx; this.phase = phase;
            }
        }

        private readonly Transform _parent;
        private readonly string _prefix;
        private readonly List<Blade> _blades;
        private readonly Color[] _dayCols, _nightCols;
        private readonly float _swayFreq, _swayAmp;
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<MeshFilter> _filters = new List<MeshFilter>();
        private bool _night;

        public GrassField(Transform parent, string prefix, List<Blade> blades,
            Color[] dayCols = null, Color[] nightCols = null, float swayFreq = 0.8f, float swayAmp = 0.025f)
        {
            _parent = parent;
            _prefix = prefix;
            _blades = blades;
            _dayCols = dayCols ?? new[]
            {
                TextureFactory.C(63, 158, 87), TextureFactory.C(87, 185, 106), TextureFactory.C(47, 122, 62),
            };
            _nightCols = nightCols ?? new[] { TextureFactory.C(61, 106, 114), TextureFactory.C(77, 133, 120) };
            _swayFreq = swayFreq;
            _swayAmp = swayAmp;
            int groups = Mathf.Max(_dayCols.Length, _nightCols.Length);
            var whiteMat = SpriteTint.MakeUnlitTransparent(null, Color.white);
            for (int g = 0; g < groups; g++)
            {
                var go = new GameObject(_prefix + "_c" + g);
                go.transform.SetParent(parent, false);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = new Material(whiteMat) { color = _dayCols[g % _dayCols.Length] };
                mr.sortingOrder = 1;
                _filters.Add(mf);
                _meshes.Add(new Mesh { name = _prefix + "_mesh" + g });
                mf.sharedMesh = _meshes[g];
            }
        }

        public static List<Blade> SubstrateBlades()
        {
            var rng = new MeshKit.ParkMiller(4321);
            var list = new List<Blade>();
            for (int i = 0; i < 14; i++)
            {
                float x = (0.04f + rng.Next() * 0.92f - 0.5f) * 3.9f;
                float h = (6f + rng.Next() * 8f) / 100f;
                list.Add(new Blade(x, -1.66f, h, 0.02f, i % 3, i));
            }
            return list;
        }

        public void SetNight(bool night)
        {
            if (_night == night) return;
            _night = night;
            var cols = night ? _nightCols : _dayCols;
            for (int g = 0; g < _filters.Count; g++)
            {
                var mr = _filters[g].GetComponent<MeshRenderer>();
                var m = mr.sharedMaterial;
                m.color = cols[g % cols.Length];
            }
        }

        public void Rebuild(float time, bool night)
        {
            if (night != _night) SetNight(night);
            var cols = night ? _nightCols : _dayCols;
            int groups = _meshes.Count;
            var verts = new List<Vector3>[groups];
            var tris = new List<int>[groups];
            for (int g = 0; g < groups; g++)
            {
                verts[g] = new List<Vector3>();
                tris[g] = new List<int>();
            }
            foreach (var b in _blades)
            {
                int g = b.colorIdx % groups;
                float sway = Mathf.Sin(time * _swayFreq + b.phase * 1.3f) * _swayAmp;
                float hw = b.width / 2f;
                int baseIdx = verts[g].Count;
                verts[g].Add(new Vector3(b.x - hw, b.baseY, 0f));
                verts[g].Add(new Vector3(b.x + hw, b.baseY, 0f));
                verts[g].Add(new Vector3(b.x + sway + hw * 0.25f, b.baseY + b.height, 0f));
                verts[g].Add(new Vector3(b.x + sway - hw * 0.25f, b.baseY + b.height, 0f));
                tris[g].AddRange(new[] { baseIdx, baseIdx + 2, baseIdx + 1, baseIdx, baseIdx + 3, baseIdx + 2 });
            }
            for (int g = 0; g < groups; g++)
            {
                var m = _meshes[g];
                m.Clear();
                m.vertices = verts[g].ToArray();
                m.triangles = tris[g].ToArray();
                var norms = new Vector3[verts[g].Count];
                for (int i = 0; i < norms.Length; i++) norms[i] = Vector3.forward;
                m.normals = norms;
                var uvs = new Vector2[verts[g].Count];
                for (int i = 0; i < uvs.Length; i++) uvs[i] = new Vector2((i % 4 == 0 || i % 4 == 3) ? 0 : 1, i % 4 < 2 ? 0 : 1);
                m.uv = uvs;
            }
        }
    }
}

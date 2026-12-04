using System.Collections.Generic;
using UnityEngine;

namespace Overgrowth
{
    /// <summary>
    /// World-space visuals (SPEC §19, DECISIONS #12 — painted-realistic tier).
    /// SceneRoot contains: RockPlaceholder (sculpted relief mesh, painted-rock
    /// texture), MossLayer (one 3D tuft view per moss node, built here),
    /// WaterVolume (layered teal gradient plane), god rays / sun-moon /
    /// light pool / surface band / back plants / substrate / succession
    /// features / bubble-bokeh-dust particles (built by SceneBuilder),
    /// a warm directional light, and the Main Camera (portrait,
    /// ORTHOGRAPHIC — kept so the NodePx()-&gt;PxToWorld() mapping stays
    /// exact; depth comes from layering, lighting and gradients).
    /// All visuals are driven from GameManager state; nothing here owns logic.
    /// </summary>
    public class SceneView : MonoBehaviour
    {
        [Header("Wired by SetupGameScene — visuals agent may rewire")]
        [SerializeField] public Transform sceneRoot;
        [SerializeField] public Transform rockPlaceholder;
        [SerializeField] public Transform mossLayer;
        [SerializeField] public Renderer waterVolume;
        [SerializeField] public Light directionalLight;
        [SerializeField] public Camera mainCamera;
        [SerializeField] public Material waterMaterial;
        [SerializeField] public Material rockMaterial;
        [SerializeField] public GameObject successionStone;   // S>=1
        [SerializeField] public GameObject successionBranch;  // S>=2
        [SerializeField] public GameObject successionPlants;  // S>=3
        [SerializeField] public GameObject successionFlowers; // S>=4

        [Header("Runtime (assigned by GameManager)")]
        public GameManager gameManager;
        public bool NodesDirty = true;

        private class MossView
        {
            public GameObject go;
            public Transform tuft;
            public MeshFilter tuftMf;
            public MeshRenderer tuftMr;
            public GameObject cloverGo;
            public MeshRenderer cloverMr;
            public string key;
            public float sizeBase;
            public float rotZDeg;
            public float flip;
            public float swayPhase;
            public Vector2 tilt;
            public Vector2 cloverOffset;
            public float cloverRotDeg;
        }

        private readonly Dictionary<MossNode, MossView> _nodeViews = new Dictionary<MossNode, MossView>();
        private readonly Dictionary<string, Sprite> _shrimpSprites = new Dictionary<string, Sprite>();
        private Sprite _blobSprite;
        private GameObject _ambientShrimpGo;
        private SpriteRenderer _ambientShrimpSr;
        private readonly Dictionary<TrimCrewShrimp, GameObject> _crewViews = new Dictionary<TrimCrewShrimp, GameObject>();
        private readonly List<GameObject> _clippingViews = new List<GameObject>();
        private GameObject _sporeGo;
        private SpriteRenderer _sporeSr;
        private int _lastSuccession = -1;
        private SceneParts _parts;
        private bool _pendingNight;

        void Awake()
        {
            _blobSprite = Sprite.Create(ShrimpFactory.BuildBlobTexture(64),
                new UnityEngine.Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
            _blobSprite.name = "MossBlob";
            foreach (var t in new[] { "red", "blue", "purple" })
                _shrimpSprites[t] = ShrimpFactory.BuildSprite(t);
        }

        void Start()
        {
            if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
            EnsureAmbientShrimp();
            EnsureSpore();
            _parts = SceneParts.Build(this);
            bool night = gameManager != null ? gameManager.NightMode : _pendingNight;
            ApplyNightVisuals(night);
        }

        // ---- Night palettes (SPEC §15) ----
        public void ApplyNightVisuals(bool night)
        {
            _pendingNight = night;
            if (mainCamera != null)
                mainCamera.backgroundColor = night
                    ? new Color(0.02f, 0.09f, 0.07f)
                    : new Color(0.08f, 0.38f, 0.31f);
            if (directionalLight != null)
            {
                directionalLight.color = night ? new Color(0.88f, 0.84f, 0.70f) : new Color(1f, 0.93f, 0.78f);
                directionalLight.intensity = night ? 0.5f : 0.95f;
            }
            if (_parts != null)
            {
                _parts.ApplyNight(night);
                // moss tints are baked per day/night — rebuild the tuft views.
                NodesDirty = true;
            }
        }

        // ---- Per-frame sync ----
        public void SyncFrame(float time)
        {
            if (gameManager == null) return;
            if (NodesDirty) { SyncNodes(); NodesDirty = false; }
            SyncNodeMotion(time);
            SyncAmbientShrimp(time);
            SyncTrimCrew(time);
            SyncClippings();
            SyncSpore(time);
            SyncSuccession();
            if (_parts != null) _parts.Sync(time, gameManager);
        }

        // ---- QA diagnostic (temporary, build5 fix pass) ----
        public void QaDumpScene()
        {
            if (mainCamera != null)
                Debug.Log("QADIAG camera bg=" + mainCamera.backgroundColor + " ortho=" + mainCamera.orthographicSize + " pos=" + mainCamera.transform.position + " clearFlags=" + mainCamera.clearFlags);
            if (_parts != null) _parts.QaDumpScene();
        }

        // ---- Moss: 3D tufts conforming to the rock (SPEC §19) ----
        private void SyncNodes()
        {
            var alive = new HashSet<MossNode>(gameManager.MossNodes);
            var dead = new List<MossNode>();
            foreach (var kv in _nodeViews) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var d in dead) { Destroy(_nodeViews[d].go); _nodeViews.Remove(d); }

            bool night = gameManager.NightMode;
            foreach (var n in gameManager.MossNodes)
            {
                // Form by the SPEC §19 seed rules.
                float formRoll = (n.seed % 100) / 100f;
                string form;
                float sizeBase;
                string texName;
                bool isStrands = n.ry > 0.45f && formRoll < 0.28f;
                bool isDrape = !isStrands && formRoll < 0.62f;
                if (isStrands) { form = "strands"; sizeBase = 2.2f; texName = "moss-strands"; }
                else if (isDrape) { form = "drape"; sizeBase = 2.8f; texName = "moss-carpet-drape"; }
                else if (n.seed % 2 == 0) { form = "tuft"; sizeBase = 2.4f; texName = "moss-tuft"; }
                else { form = "carpet"; sizeBase = 2.0f; texName = "moss-carpet"; }
                bool hasClover = formRoll > 0.68f;
                string key = form + "|" + n.strain + "|" + (night ? "n" : "d") + "|" + (hasClover ? "c" : "x");

                if (!_nodeViews.TryGetValue(n, out var view))
                {
                    var go = new GameObject("MossNode_" + n.id);
                    go.transform.SetParent(mossLayer, false);
                    view = new MossView { go = go, key = null };
                    _nodeViews[n] = view;
                }

                if (view.key != key)
                {
                    RebuildMossView(n, view, form, sizeBase, texName, isStrands, hasClover, night, formRoll);
                    view.key = key;
                }

                // Position: GameManager mapping, z = rock face depth at the node.
                Vector2 px = gameManager.NodePx(n);
                Vector3 w = GameManager.PxToWorld(px.x, px.y);
                float faceZ = RockMeshBuilder.DomeDepth(n.rx, n.ry);
                view.go.transform.position = new Vector3(w.x, w.y, faceZ - 0.10f);
            }
        }

        private void RebuildMossView(MossNode n, MossView view, string form, float sizeBase,
            string texName, bool isStrands, bool hasClover, bool night, float formRoll)
        {
            // Clear previous children.
            var oldChildren = new List<GameObject>();
            foreach (Transform child in view.go.transform) oldChildren.Add(child.gameObject);
            foreach (var kid in oldChildren) Destroy(kid);

            var rng = new MeshKit.ParkMiller(n.seed);
            float rot = (rng.Next() * 2f - 1f) * (isStrands ? 0.125f : 0.35f);
            float flip = rng.Next() < 0.5f ? -1f : 1f;
            view.sizeBase = sizeBase;
            view.rotZDeg = rot * Mathf.Rad2Deg;
            view.flip = flip;
            view.swayPhase = rng.Next() * 6.28f;
            view.tilt = RockMeshBuilder.SurfaceTilt(n.rx, n.ry);
            view.cloverOffset = new Vector2((rng.Next() * 2f - 1f) * 0.3f, (rng.Next() * 2f - 1f) * 0.2f);
            view.cloverRotDeg = (rng.Next() * 2f - 1f) * 40f;

            // Full-size mesh (maturity = 1); growth is applied via GO scale.
            var src = SpriteTint.LoadSource(texName);
            float w = n.maxSize * sizeBase / 100f;
            if (isStrands) w *= 0.75f;
            float h = src != null ? w * src.height / src.width : w;
            var tuftGo = new GameObject("Tuft");
            tuftGo.transform.SetParent(view.go.transform, false);
            tuftGo.transform.localPosition = Vector3.zero;
            var mf = tuftGo.AddComponent<MeshFilter>();
            mf.sharedMesh = MeshKit.MossTuftMesh(w, h, 35f, isStrands ? 0.06f : 0.02f, isStrands ? 0.35f : 0.08f);
            var mr = tuftGo.AddComponent<MeshRenderer>();
            var def = Data.StrainById(n.strain);
            Color strain = new Color(def.r / 255f, def.g / 255f, def.b / 255f, 1f);
            mr.sharedMaterial = SpriteTint.GetMaterial(texName, strain, night, true);
            mr.sortingOrder = 3;
            view.tuft = tuftGo.transform;
            view.tuftMf = mf;
            view.tuftMr = mr;

            // Clover accent (SPEC §19: formRoll > 0.68).
            view.cloverGo = null;
            view.cloverMr = null;
            if (hasClover)
            {
                var cloverSrc = SpriteTint.LoadSource("clover-sprig");
                float cw = n.maxSize * 1.1f / 100f;
                float ch = cloverSrc != null ? cw * cloverSrc.height / cloverSrc.width : cw;
                var cGo = new GameObject("Clover");
                cGo.transform.SetParent(view.go.transform, false);
                cGo.transform.localPosition = new Vector3(view.cloverOffset.x * w, view.cloverOffset.y * h, -0.02f);
                cGo.transform.localRotation = Quaternion.Euler(0f, 0f, view.cloverRotDeg);
                var cmf = cGo.AddComponent<MeshFilter>();
                cmf.sharedMesh = MeshKit.Quad(cw, ch);
                var cmr = cGo.AddComponent<MeshRenderer>();
                cmr.sharedMaterial = SpriteTint.GetMaterial("clover-sprig", null, night, false);
                cmr.sortingOrder = 4;
                view.cloverGo = cGo;
                view.cloverMr = cmr;
            }
        }

        private void SyncNodeMotion(float time)
        {
            foreach (var kv in _nodeViews)
            {
                var n = kv.Key;
                var view = kv.Value;
                if (view.go == null || view.tuft == null) continue;
                float maturity = Mathf.Clamp01(n.age / n.growTime);
                float nodeSize = n.startSize + (n.maxSize - n.startSize) * maturity;
                // GO scale = growth: nodeSize/maxSize * (0.35 + 0.65*maturity) (SPEC §19).
                float s = (nodeSize / n.maxSize) * (0.35f + 0.65f * maturity);
                view.go.transform.localScale = new Vector3(s, s, 1f);
                // Gentle wobble (SPEC §19 moss canvas wobble), plus surface tilt + seed rotation.
                float sway = Mathf.Sin(time * 0.35f + view.swayPhase) * 1.1f;
                view.tuft.localRotation = Quaternion.Euler(view.tilt.x, view.tilt.y, view.rotZDeg + sway);
                view.tuft.localScale = new Vector3(view.flip, 1f, 1f);
                if (view.cloverGo != null)
                {
                    // Clover grows on its own curve: 1.1*(0.4+0.6m) vs tuft sizeBase*(0.35+0.65m).
                    float cs = (1.1f * (0.4f + 0.6f * maturity)) / (view.sizeBase * (0.35f + 0.65f * maturity));
                    view.cloverGo.transform.localScale = new Vector3(cs, cs, 1f);
                }
            }
        }

        private void EnsureAmbientShrimp()
        {
            if (_ambientShrimpGo != null) return;
            _ambientShrimpGo = new GameObject("AmbientShrimp");
            _ambientShrimpGo.transform.SetParent(sceneRoot, false);
            _ambientShrimpSr = _ambientShrimpGo.AddComponent<SpriteRenderer>();
            _ambientShrimpSr.sortingOrder = 5;
        }

        private void SyncAmbientShrimp(float time)
        {
            var s = gameManager.AmbientShrimp;
            if (s == null || _ambientShrimpSr == null) return;
            if (s.state == "waiting" || s.opacity <= 0f)
            {
                _ambientShrimpSr.enabled = false;
                return;
            }
            _ambientShrimpSr.enabled = true;
            _ambientShrimpSr.sprite = _shrimpSprites[s.type];
            float bob = Mathf.Sin(time * 1.05f + s.phase) * 1.4f;
            Vector3 w = GameManager.PxToWorld(s.x, s.y + bob);
            _ambientShrimpGo.transform.position = new Vector3(w.x, w.y, -1f);
            float eff = s.scale * 0.72f;
            _ambientShrimpGo.transform.localScale = new Vector3(s.dir * eff, eff, 1f);
            var col = _ambientShrimpSr.color;
            col.a = Mathf.Min(0.62f, s.opacity); // alpha cap 0.62 (SPEC §19 / DECISIONS #7)
            _ambientShrimpSr.color = col;
        }

        private void SyncTrimCrew(float time)
        {
            var alive = new HashSet<TrimCrewShrimp>(gameManager.TrimCrew);
            var dead = new List<TrimCrewShrimp>();
            foreach (var kv in _crewViews) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var d in dead) { Destroy(_crewViews[d]); _crewViews.Remove(d); }

            foreach (var s in gameManager.TrimCrew)
            {
                if (!_crewViews.TryGetValue(s, out var go))
                {
                    go = new GameObject("TrimCrewShrimp");
                    go.transform.SetParent(sceneRoot, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = 6;
                    var c = sr.color; c.a = 0.62f; sr.color = c;
                    _crewViews[s] = go;
                }
                var sr2 = go.GetComponent<SpriteRenderer>();
                sr2.sprite = _shrimpSprites[s.type];
                float bob = Mathf.Sin(time * 1.05f + s.phase) * 1.4f;
                Vector3 w = GameManager.PxToWorld(s.x, s.y + bob);
                go.transform.position = new Vector3(w.x, w.y, -1.2f);
                float eff = 0.32f * 0.72f;
                go.transform.localScale = new Vector3(s.dir * eff, eff, 1f);
            }
        }

        private void SyncClippings()
        {
            while (_clippingViews.Count > gameManager.LooseClippings.Count)
            {
                var last = _clippingViews[_clippingViews.Count - 1];
                _clippingViews.RemoveAt(_clippingViews.Count - 1);
                Destroy(last);
            }
            while (_clippingViews.Count < gameManager.LooseClippings.Count)
            {
                var go = new GameObject("LooseClipping");
                go.transform.SetParent(sceneRoot, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _blobSprite;
                sr.sortingOrder = 4;
                _clippingViews.Add(go);
            }
            for (int i = 0; i < gameManager.LooseClippings.Count; i++)
            {
                var c = gameManager.LooseClippings[i];
                var go = _clippingViews[i];
                Vector3 w = GameManager.PxToWorld(c.x, c.y);
                go.transform.position = new Vector3(w.x, w.y, -0.8f);
                go.transform.localScale = new Vector3(0.16f, 0.10f, 1f);
                go.GetComponent<SpriteRenderer>().color = c.color;
            }
        }

        private void EnsureSpore()
        {
            if (_sporeGo != null) return;
            _sporeGo = new GameObject("GhostSpore");
            _sporeGo.transform.SetParent(sceneRoot, false);
            _sporeSr = _sporeGo.AddComponent<SpriteRenderer>();
            _sporeSr.sprite = _blobSprite;
            _sporeSr.sortingOrder = 3;
            _sporeGo.SetActive(false);
        }

        private void SyncSpore(float time)
        {
            var sp = gameManager.GhostSpore;
            if (sp == null || _sporeSr == null) { if (_sporeGo != null) _sporeGo.SetActive(false); return; }
            _sporeGo.SetActive(true);
            Vector3 w = GameManager.PxToWorld(sp.x, sp.y);
            _sporeGo.transform.position = new Vector3(w.x, w.y, -0.9f);
            float pulse = 0.14f + Mathf.Sin(time * 2.4f) * 0.04f;
            float r = 3.5f + Mathf.Sin(time * 3.2f);
            _sporeGo.transform.localScale = new Vector3(r / 64f * 2f, r / 64f * 2f, 1f);
            _sporeSr.color = gameManager.NightMode
                ? new Color(0.70f, 0.85f, 0.62f, pulse)
                : new Color(0.78f, 1f, 0.69f, pulse);
        }

        private void SyncSuccession()
        {
            int s = gameManager.Succession;
            if (s == _lastSuccession) return;
            _lastSuccession = s;
            if (successionStone != null) successionStone.SetActive(s >= 1);
            if (successionBranch != null) successionBranch.SetActive(s >= 2);
            if (successionPlants != null) successionPlants.SetActive(s >= 3);
            if (successionFlowers != null) successionFlowers.SetActive(s >= 4);
        }
    }
}

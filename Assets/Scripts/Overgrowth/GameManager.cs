using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Overgrowth
{
    // Runtime (non-saved) data structures.
    [Serializable]
    public class MossNode
    {
        public int id, seed;
        public float rx, ry, age, growTime, startSize, maxSize;
        public string strain; // strain id
    }

    public class LooseClipping
    {
        public float x, y; // reference px (390x844)
        public Color32 color;
        public int value;
        public bool taken;
    }

    public class TrimCrewShrimp
    {
        public float x, y, speed, phase;
        public int dir;
        public string type; // red/blue/purple
        public string state; // "arrive" | "leave" | "done"
        public LooseClipping target;
    }

    public class GhostSporeData
    {
        public float x, y, life;
    }

    public class InspectionTargetData
    {
        public string id;
        public float x, y; // reference px
    }

    public class AmbientShrimpData
    {
        public float x, y, targetX, targetY, scale, phase, idleDur, idleTimer, waitAfterLeave, opacity;
        public int dir;
        public string type;
        public string state; // swim | idle | leave | waiting
        public bool countedSeen;
    }

    /// <summary>
    /// GameManager — all Overgrowth systems per SPEC §§2–18 + DECISIONS.md.
    /// Reference resolution: 390x844 px; world is 3.9 x 8.44 units (100 px = 1 u).
    /// </summary>
    public partial class GameManager : MonoBehaviour
    {
        public const string SaveKey = "OVERGROWTH_OVERHAUL_01";
        public const float RefW = 390f, RefH = 844f;
        public const float RockWpx = 378.3f;              // min(W*0.97, 480)
        public const float RockHpx = 272.4f;              // RockW * 0.72
        public const float RockBaseYPx = 588f;            // just above the bottom deck
        public const float RockCentreXPx = 195f;

        [Header("Wired by SetupGameScene — visuals agent may rewire")]
        [SerializeField] public SceneView sceneView;
        [SerializeField] public UIManager ui;
        [SerializeField] public SfxSynth sfx;

        // ---- State (SPEC §2) ----
        public bool Started { get; private set; }
        public int Money = 20;
        public int Clippings;
        public int Observations;
        public float Overgrowth; // tracked, never displayed, never read by any system (DECISIONS #9)
        public float BaseRate = 0.8f;
        public int Flow, Anchor, Light;
        public List<MossNode> MossNodes = new List<MossNode>();
        public int NextMossNodeId = 1;
        public long CreationTimeMs;
        public Dictionary<string, string> Achievements = new Dictionary<string, string>();
        public bool PurpleShrimpSeen;
        public int SeenShrimpCount;
        public long LastOfflineAppliedAtMs;
        public int TrimCount;
        public int Succession;
        public int Nutrients = 35;
        public bool NightMode;
        public bool GuidanceDismissed;
        public bool Muted;
        public Dictionary<string, string> DiscoveredMoss = new Dictionary<string, string>();
        public Dictionary<string, string> DiscoveredVisitors = new Dictionary<string, string>();
        public Dictionary<string, string> DiscoveredOrganisms = new Dictionary<string, string>();
        public HashSet<string> CompletedGoals = new HashSet<string>();
        public Dictionary<string, bool> Tools = new Dictionary<string, bool>();
        public InspectionTargetData InspectionTarget;
        public float OrganismDotExpires;
        public List<TrimCrewShrimp> TrimCrew = new List<TrimCrewShrimp>();
        public List<LooseClipping> LooseClippings = new List<LooseClipping>();
        public int PendingHeavyRegrowth;
        public string PreservedStrain;
        public string ForcedMoss;
        public GhostSporeData GhostSpore;
        public float Anticipation;
        public float LightPulse;
        public float VisitorTimer = 90f;
        public float OrganismTimer = 75f;
        public float Time; // seconds since load
        public int OnboardingTipIdx;
        public bool SaveExisted;
        public AmbientShrimpData AmbientShrimp;

        private float _secTimer, _uiRefreshTimer, _saveTimer, _rebuildTimer, _onboardingTimer;
        private string _pendingToastTitle, _pendingToastText;
        private bool _hasPendingToast;
        private bool _loaded;

        public static string DateString() => DateTime.Now.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
        public static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // ---- Derived ----
        public float EcosystemAgeSeconds() => Mathf.Max(0f, (NowMs() - CreationTimeMs) / 1000f);
        public int CurrentWaterAge()
        {
            int age = Mathf.FloorToInt(EcosystemAgeSeconds() / 1800f) + TrimCount * 2 + Succession * 5;
            return Mathf.Min(100, age);
        }
        public int Biodiversity() => DiscoveredMoss.Count + DiscoveredOrganisms.Count + Mathf.Min(5, DiscoveredVisitors.Count);
        public int MatureNodeCount()
        {
            int n = 0;
            foreach (var m in MossNodes) if (m.age >= m.growTime * 0.72f) n++;
            return n;
        }
        public int MaxNodeCap() => Mathf.Min(62, 44 + TrimCount * 4);
        public int GrowthPct()
        {
            float v = Mathf.Max(MossNodes.Count / 38f, MatureNodeCount() / 5f) * 100f;
            return Mathf.Min(100, Mathf.RoundToInt(v));
        }
        public List<string> ActiveMossStrains()
        {
            var set = new HashSet<string>();
            foreach (var m in MossNodes) set.Add(m.strain);
            return new List<string>(set);
        }
        public float TrimBonus() => 1f + Mathf.Min(0.75f, TrimCount * 0.06f);
        public float GetRate() => (BaseRate + Flow * 0.22f) * (1f + Light * 0.14f) * TrimBonus();

        // ---- Coordinate helpers (reference px <-> world units) ----
        public static Vector3 PxToWorld(float px, float py)
        {
            return new Vector3((px / RefW - 0.5f) * 3.9f, (0.5f - py / RefH) * 8.44f, 0f);
        }
        public static Vector2 WorldToPx(Vector3 w)
        {
            return new Vector2((w.x / 3.9f + 0.5f) * RefW, (0.5f - w.y / 8.44f) * RefH);
        }
        public Vector2 NodePx(MossNode n)
        {
            return new Vector2(RockCentreXPx + n.rx * RockWpx, RockBaseYPx - n.ry * RockHpx);
        }

        // ---- Lifecycle ----
        void Awake()
        {
            foreach (var t in Data.Tools) Tools[t.id] = false;
        }

        void Start()
        {
            CreationTimeMs = NowMs();
            LastOfflineAppliedAtMs = NowMs();
            bool ok = Load();
            if (!ok)
            {
                FreshState();
                SeedInitialNodes();
            }
            BuildAmbientShrimp(initial: true);
            if (sceneView != null) sceneView.ApplyNightVisuals(NightMode);
            if (ui != null) ui.ShowTitle();
            _loaded = true;
        }

        void Update()
        {
            if (!_loaded) return;
            float dt = Mathf.Min(0.05f, UnityEngine.Time.deltaTime);
            Time += dt;

            UpdateAmbientShrimp(dt); // runs even before start (SPEC §8a)

            if (Started)
            {
                Overgrowth += GetRate() * dt;
                float earlyBoost = (MossNodes.Count == 1 && MossNodes[0].age < 240f) ? 3f : 1.35f;
                if (MossNodes.Count > 0) AgeMossNodes(dt * earlyBoost);

                VisitorTimer -= dt;
                if (VisitorTimer <= 0f) VisitorArrives();
                OrganismTimer -= dt;
                if (OrganismTimer <= 0f)
                {
                    OrganismTimer = Tools["macroLens"] ? 40f : 75f;
                    OrganismRoll();
                }

                // Ghost spore — per-second rate (DECISIONS #3)
                if (MossNodes.Count > 0 && GhostSpore == null)
                {
                    Anticipation += dt * 0.15f;
                    float ratePerSec = 0.144f + Anticipation * 0.0228f;
                    if (UnityEngine.Random.value < ratePerSec * dt)
                    {
                        var parent = MossNodes[UnityEngine.Random.Range(0, MossNodes.Count)];
                        Vector2 pp = NodePx(parent);
                        GhostSpore = new GhostSporeData
                        {
                            x = pp.x + (UnityEngine.Random.value - 0.5f) * 0.28f * RockWpx,
                            y = pp.y - (UnityEngine.Random.value - 0.5f) * 0.18f * RockHpx,
                            life = 0f
                        };
                        LightPulse = 0.35f;
                    }
                }
                if (GhostSpore != null)
                {
                    GhostSpore.life += dt;
                    if (GhostSpore.life > 4.5f)
                    {
                        CreateMossNode(GhostSpore.x, GhostSpore.y, 0f);
                        LightPulse = 0.55f;
                        GhostSpore = null;
                        Anticipation = 0f;
                        MarkNodesDirty();
                    }
                }

                // 45 s regrowth roll
                _rebuildTimer += dt;
                if (_rebuildTimer >= 45f)
                {
                    _rebuildTimer = 0f;
                    if (MossNodes.Count > 0 && MossNodes.Count < MaxNodeCap()
                        && UnityEngine.Random.value < 0.44f + Anchor * 0.026f)
                    {
                        CreateNearbyMossNode();
                        LightPulse = 0.35f;
                        MarkNodesDirty();
                    }
                }

                // Empty-garden rescue
                if (MossNodes.Count == 0 && Time > 4f)
                {
                    CreateMossNode(RockCentreXPx, RockBaseYPx - RockHpx * 0.42f, 95f);
                    LightPulse = 0.55f;
                    MarkNodesDirty();
                }

                LightPulse = Mathf.Max(0f, LightPulse - dt * 1.8f);

                if (InspectionTarget != null && Time > OrganismDotExpires)
                {
                    InspectionTarget = null;
                    if (ui != null) ui.SetInspectionDot(null);
                }

                UpdateTrimCrew(dt);

                _secTimer += dt;
                if (_secTimer >= 1f)
                {
                    _secTimer = 0f;
                    CompleteGoals();
                    EvaluateAchievements();
                }

                _onboardingTimer += dt;
                if (_onboardingTimer > 6f)
                {
                    _onboardingTimer = 0f;
                    OnboardingTipIdx = (OnboardingTipIdx + 1) % 3;
                    if (ui != null) ui.RefreshOnboarding();
                }
            }

            _uiRefreshTimer += dt;
            if (_uiRefreshTimer >= 0.25f)
            {
                _uiRefreshTimer = 0f;
                if (ui != null) ui.RefreshDynamic();
            }

            _saveTimer += dt;
            if (_saveTimer >= 5f)
            {
                _saveTimer = 0f;
                Save();
            }

            if (sceneView != null) sceneView.SyncFrame(Time);
        }

        void OnApplicationPause(bool paused)
        {
            if (!_loaded) return;
            if (paused)
            {
                LastOfflineAppliedAtMs = NowMs();
                Save();
            }
            else
            {
                ApplyOfflineFromBaseline();
            }
        }

        void OnApplicationQuit()
        {
            if (_loaded) Save();
        }

        // ---- Fresh state / seeding ----
        public void FreshState()
        {
            Money = 20; Clippings = 0; Observations = 0; Overgrowth = 0f; BaseRate = 0.8f;
            Flow = 0; Anchor = 0; Light = 0;
            MossNodes.Clear(); NextMossNodeId = 1;
            CreationTimeMs = NowMs();
            Achievements.Clear(); PurpleShrimpSeen = false; SeenShrimpCount = 0;
            LastOfflineAppliedAtMs = NowMs();
            TrimCount = 0; Succession = 0; Nutrients = 35;
            NightMode = false; GuidanceDismissed = false;
            DiscoveredMoss.Clear(); DiscoveredVisitors.Clear(); DiscoveredOrganisms.Clear();
            CompletedGoals.Clear();
            foreach (var t in Data.Tools) Tools[t.id] = false;
            InspectionTarget = null; OrganismDotExpires = 0f;
            TrimCrew.Clear(); LooseClippings.Clear();
            PendingHeavyRegrowth = 0; PreservedStrain = null; ForcedMoss = null; GhostSpore = null;
            Anticipation = 0f; LightPulse = 0f;
            VisitorTimer = 90f; OrganismTimer = 75f;
            OnboardingTipIdx = 0; _onboardingTimer = 0f;
        }

        public void SeedInitialNodes()
        {
            var spots = new (float rx, float ry)[] { (-0.30f, 0.50f), (-0.08f, 0.66f), (0.16f, 0.44f), (0.32f, 0.62f), (0.02f, 0.30f) };
            foreach (var s in spots)
            {
                var n = CreateMossNode(RockCentreXPx + s.rx * RockWpx, RockBaseYPx - s.ry * RockHpx, 0f);
                if (n != null)
                {
                    n.age = n.growTime * 0.55f;
                    n.maxSize = 26f + UnityEngine.Random.value * 14f;
                }
            }
            MarkNodesDirty();
        }

        public void MarkNodesDirty() { if (sceneView != null) sceneView.NodesDirty = true; }

        // ---- Moss nodes ----
        public void AgeMossNodes(float seconds)
        {
            foreach (var n in MossNodes) n.age = Mathf.Min(n.growTime, n.age + seconds);
        }

        public Dictionary<string, float> EnvironmentWeights()
        {
            var w = new Dictionary<string, float>();
            foreach (var s in Data.Strains) w[s.id] = s.baseWeight;
            int wa = CurrentWaterAge();
            w["pale"] *= 1f + Flow * 0.45f;
            w["teal"] *= 1f + Flow * 0.70f;
            w["emerald"] *= 1f + Anchor * 0.40f;
            w["olive"] *= 1f + Anchor * 0.28f;
            w["red"] *= 1f + Light * 0.65f;
            w["purple"] *= 1f + (Flow + Anchor + Light) * 0.16f + TrimCount * 0.35f;
            w["forest"] *= 1f + Anchor * 0.24f + wa * 0.004f;
            w["lime"] *= 1f + Light * 0.28f + Flow * 0.16f;
            w["jade"] *= 1f + Anchor * 0.22f + Mathf.Max(0f, 60f - Mathf.Abs(Nutrients - 55f)) * 0.008f;
            w["blueSpruce"] *= 1f + Flow * 0.30f + wa * 0.006f;
            w["copper"] *= 1f + Light * 0.24f + TrimCount * 0.12f;
            w["rose"] *= 1f + Light * 0.34f + TrimCount * 0.10f;
            w["violet"] *= 1f + (Flow + Anchor + Light) * 0.10f + Succession * 0.25f;
            w["silver"] *= 1f + wa * 0.008f + Light * 0.12f;
            w["amber"] *= 1f + Light * 0.30f + TrimCount * 0.16f;
            w["midnight"] *= 1f + (NightMode ? 3f : 0f) + wa * 0.009f + Succession * 0.35f;
            w["gold"] = (DiscoveredMoss.Count >= 18 && TrimCount >= 5) ? 2f : 0.001f;
            if (PendingHeavyRegrowth > 0)
                foreach (var s in Data.Strains)
                    if (s.id != "deep" && s.id != "moss") w[s.id] *= 1.8f;
            return w;
        }

        public string PickMossColor()
        {
            string chosen;
            if (!string.IsNullOrEmpty(ForcedMoss))
            {
                chosen = ForcedMoss;
                ForcedMoss = null;
            }
            else
            {
                var w = EnvironmentWeights();
                float total = 0f;
                foreach (var s in Data.Strains) total += w[s.id];
                float roll = UnityEngine.Random.value * total;
                chosen = Data.Strains[0].id;
                foreach (var s in Data.Strains)
                {
                    roll -= w[s.id];
                    if (roll <= 0f) { chosen = s.id; break; }
                }
            }
            DiscoverMoss(chosen);
            if (PendingHeavyRegrowth > 0) PendingHeavyRegrowth--;
            return chosen;
        }

        public void DiscoverMoss(string strainId)
        {
            if (DiscoveredMoss.ContainsKey(strainId)) return;
            DiscoveredMoss[strainId] = DateString();
            var def = Data.StrainById(strainId);
            DiscoveryToast("New Strain", def.label);
        }

        public MossNode CreateMossNode(float px, float py, float startingAge)
        {
            float rx = Mathf.Clamp((px - RockCentreXPx) / RockWpx, -0.38f, 0.38f);
            float ry = Mathf.Clamp((RockBaseYPx - py) / RockHpx, 0.16f, 0.80f);
            var node = new MossNode
            {
                id = NextMossNodeId,
                seed = 9000 + NextMossNodeId * 7919,
                rx = rx, ry = ry,
                strain = PickMossColor(),
                age = startingAge,
                growTime = (TrimCount == 0 && MossNodes.Count < 12) ? 120f + UnityEngine.Random.value * 90f : 900f + UnityEngine.Random.value * 900f,
                startSize = 2f + UnityEngine.Random.value * 1.2f,
                maxSize = 16f + UnityEngine.Random.value * 20f,
            };
            NextMossNodeId++;
            MossNodes.Add(node);
            if (MossNodes.Count > MaxNodeCap()) MossNodes.RemoveAt(0); // oldest dropped silently
            return node;
        }

        public void CreateNearbyMossNode()
        {
            if (MossNodes.Count == 0)
            {
                CreateMossNode(RockCentreXPx, RockBaseYPx - RockHpx * 0.42f, 0f);
                return;
            }
            var parent = MossNodes[UnityEngine.Random.Range(0, MossNodes.Count)];
            float spread = 0.12f + UnityEngine.Random.value * (0.12f + Anchor * 0.004f);
            float angle = UnityEngine.Random.value * Mathf.PI * 2f;
            float nrx = parent.rx + Mathf.Cos(angle) * spread;
            float nry = parent.ry + Mathf.Sin(angle) * spread * 0.72f;
            CreateMossNode(RockCentreXPx + nrx * RockWpx, RockBaseYPx - nry * RockHpx, 0f);
        }

        // ---- Economy: Flow / Anchor / Light ----
        public int FlowCost() => Mathf.FloorToInt(8f * Mathf.Pow(1.14f, Flow));
        public int AnchorCost() => Mathf.FloorToInt(16f * Mathf.Pow(1.18f, Anchor));
        public int LightCost() => Light >= 8 ? -1 : Mathf.FloorToInt(22f * Mathf.Pow(1.17f, Light)); // -1 = MAX

        public void Buy(string type)
        {
            if (type == "light" && Light >= 8) return; // silent return at MAX
            int cost = type == "flow" ? FlowCost() : type == "anchor" ? AnchorCost() : LightCost();
            string cap = type == "flow" ? "Flow" : type == "anchor" ? "Anchor" : "Light";
            if (Money < cost)
            {
                DiscoveryToast("More Money Needed", cap + " costs $" + cost + ". Sell collected Trimmings.");
                if (sfx != null) sfx.Play("denied");
                return;
            }
            Money -= cost;
            if (type == "flow") Flow++;
            else if (type == "anchor") Anchor++;
            else Light++;
            CompleteGoals();
            Save();
            if (ui != null) ui.RefreshDynamic();
        }

        // ---- Save / load ----
        public void Save()
        {
            var d = new SaveData
            {
                overgrowth = Overgrowth, money = Money, baseRate = BaseRate,
                flow = Flow, anchor = Anchor, light = Light,
                nextMossNodeId = NextMossNodeId, creationTime = CreationTimeMs,
                purpleShrimpSeen = PurpleShrimpSeen, seenShrimpCount = SeenShrimpCount,
                lastOfflineAppliedAt = LastOfflineAppliedAtMs,
                trimCount = TrimCount, clippings = Clippings, observations = Observations,
                succession = Succession, nutrients = Nutrients,
                nightMode = NightMode, guidanceDismissed = GuidanceDismissed, muted = Muted,
                preservedStrain = PreservedStrain ?? "",
                pendingHeavyRegrowth = PendingHeavyRegrowth,
                lastTime = NowMs(),
                toolMagnifier = Tools["magnifier"], toolWaterTest = Tools["waterTest"],
                toolNightLight = Tools["nightLight"], toolPropagation = Tools["propagation"],
                toolSelectiveTrim = Tools["selectiveTrim"], toolMacroLens = Tools["macroLens"],
            };
            foreach (var n in MossNodes)
                d.mossNodes.Add(new MossNodeSave { id = n.id, seed = n.seed, rx = n.rx, ry = n.ry, age = n.age, growTime = n.growTime, startSize = n.startSize, maxSize = n.maxSize, color = n.strain });
            foreach (var kv in Achievements) d.achievements.Add(new DiscoverySave { id = kv.Key, date = kv.Value });
            foreach (var kv in DiscoveredMoss) d.discoveredMoss.Add(new DiscoverySave { id = kv.Key, date = kv.Value });
            foreach (var kv in DiscoveredVisitors) d.discoveredVisitors.Add(new DiscoverySave { id = kv.Key, date = kv.Value });
            foreach (var kv in DiscoveredOrganisms) d.discoveredOrganisms.Add(new DiscoverySave { id = kv.Key, date = kv.Value });
            foreach (var g in CompletedGoals) d.completedGoals.Add(g);
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(d));
            PlayerPrefs.Save();
        }

        public bool Load()
        {
            if (!PlayerPrefs.HasKey(SaveKey)) return false;
            SaveData d;
            try { d = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey)); }
            catch { return false; }
            if (d == null) return false;
            SaveExisted = true;

            Overgrowth = d.overgrowth;
            Money = float.IsInfinity(d.money) || d.money < 0 ? 20 : d.money;
            BaseRate = d.baseRate > 0f ? d.baseRate : 0.8f;
            Flow = d.flow; Anchor = d.anchor; Light = d.light;
            MossNodes.Clear();
            foreach (var s in d.mossNodes)
                MossNodes.Add(new MossNode { id = s.id, seed = s.seed, rx = s.rx, ry = s.ry, age = s.age, growTime = s.growTime > 0f ? s.growTime : 1200f, startSize = s.startSize, maxSize = s.maxSize, strain = string.IsNullOrEmpty(s.color) ? "deep" : s.color });
            NextMossNodeId = d.nextMossNodeId > 0 ? d.nextMossNodeId : MossNodes.Count + 1;
            CreationTimeMs = d.creationTime > 0 ? d.creationTime : NowMs();
            Achievements.Clear(); foreach (var a in d.achievements) Achievements[a.id] = a.date;
            PurpleShrimpSeen = d.purpleShrimpSeen; SeenShrimpCount = d.seenShrimpCount;
            LastOfflineAppliedAtMs = d.lastOfflineAppliedAt;
            TrimCount = d.trimCount; Clippings = d.clippings; Observations = d.observations;
            Succession = d.succession;
            Nutrients = (d.nutrients >= 0 && d.nutrients <= 100) ? d.nutrients : 35;
            NightMode = d.nightMode; GuidanceDismissed = d.guidanceDismissed; Muted = d.muted;
            if (sfx != null) sfx.Muted = Muted;
            DiscoveredMoss.Clear(); foreach (var a in d.discoveredMoss) DiscoveredMoss[a.id] = a.date;
            DiscoveredVisitors.Clear(); foreach (var a in d.discoveredVisitors) DiscoveredVisitors[a.id] = a.date;
            DiscoveredOrganisms.Clear(); foreach (var a in d.discoveredOrganisms) DiscoveredOrganisms[a.id] = a.date;
            CompletedGoals.Clear(); foreach (var g in d.completedGoals) CompletedGoals.Add(g);
            Tools["magnifier"] = d.toolMagnifier; Tools["waterTest"] = d.toolWaterTest;
            Tools["nightLight"] = d.toolNightLight; Tools["propagation"] = d.toolPropagation;
            Tools["selectiveTrim"] = d.toolSelectiveTrim; Tools["macroLens"] = d.toolMacroLens;
            PreservedStrain = string.IsNullOrEmpty(d.preservedStrain) ? null : d.preservedStrain;
            PendingHeavyRegrowth = d.pendingHeavyRegrowth;
            VisitorTimer = 90f; OrganismTimer = 75f;

            // Offline progress — exactly once per away period (DECISIONS #2):
            // applied here from saved lastTime; the resume path uses
            // LastOfflineAppliedAtMs as its baseline, so no double-apply.
            long lastTime = d.lastTime > 0 ? d.lastTime : NowMs();
            float seconds = Mathf.Min(43200f, Mathf.Max(0f, (NowMs() - lastTime) / 1000f));
            float gained = seconds * GetRate();
            if (gained > 0.2f)
            {
                Overgrowth += gained;
                AgeMossNodes(seconds);
                int newNodes = Mathf.Min(18, Mathf.FloorToInt(seconds / 1200f));
                for (int i = 0; i < newNodes; i++) CreateNearbyMossNode();
                MarkNodesDirty();
                _pendingToastTitle = "Welcome Back";
                _pendingToastText = "The moss kept growing while you were away.";
                _hasPendingToast = true;
            }
            LastOfflineAppliedAtMs = NowMs();
            return true;
        }

        /// <summary>Resume path (tab back to foreground): apply only time since the pause baseline.</summary>
        private void ApplyOfflineFromBaseline()
        {
            if (!Started) return;
            float elapsed = (NowMs() - LastOfflineAppliedAtMs) / 1000f;
            LastOfflineAppliedAtMs = NowMs();
            if (elapsed < 2f) return;
            elapsed = Mathf.Min(elapsed, 43200f);
            Overgrowth += elapsed * GetRate();
            AgeMossNodes(elapsed);
            int newNodes = Mathf.Min(18, Mathf.FloorToInt(elapsed / 1200f));
            for (int i = 0; i < newNodes && MossNodes.Count > 0; i++) CreateNearbyMossNode();
            MarkNodesDirty();
            Save();
            if (ui != null) ui.RefreshDynamic();
        }

        // ---- Toast helpers ----
        public void ShowToast(string label, string title, string text)
        {
            if (ui != null) ui.ShowToast(label, title, text);
        }
        public void DiscoveryToast(string title, string text)
        {
            ShowToast(null, title, text);
            if (sfx != null) sfx.Play("discovery");
        }
    }
}

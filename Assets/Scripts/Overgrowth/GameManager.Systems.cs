using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Overgrowth
{
    /// <summary>GameManager systems, part 2 — SPEC §§6–15, 18, 20.</summary>
    public partial class GameManager : MonoBehaviour
    {
        // ---- Title screen flow ----
        public void StartGame()
        {
            Started = true;
            if (ui != null) ui.HideTitle();
            if (_hasPendingToast)
            {
                _hasPendingToast = false;
                ShowToast(null, _pendingToastTitle, _pendingToastText);
            }
        }

        public void BeginNewGarden()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            FreshState();
            SeedInitialNodes();
            SaveExisted = false;
            StartGame();
        }

        public void ResetGarden()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void ToggleMute()
        {
            Muted = !Muted;
            if (sfx != null) sfx.Muted = Muted;
            Save();
            if (ui != null) ui.RefreshDynamic();
        }

        // ---- Trim (SPEC §6) ----
        public bool CanTrim() => MossNodes.Count >= 38 || MatureNodeCount() >= 5;

        public void PerformTrim(bool heavy)
        {
            float frac = heavy ? 0.60f : 0.25f;
            int removeCount = Mathf.Max(1, Mathf.FloorToInt(MossNodes.Count * frac));
            var sorted = new List<MossNode>(MossNodes);
            sorted.Sort((a, b) => b.age.CompareTo(a.age)); // oldest first

            var strainCounts = new Dictionary<string, int>();
            foreach (var n in MossNodes)
            {
                if (!strainCounts.ContainsKey(n.strain)) strainCounts[n.strain] = 0;
                strainCounts[n.strain]++;
            }
            bool selective = Tools["selectiveTrim"];
            var spared = new HashSet<string>();
            var removed = new List<MossNode>();
            foreach (var n in sorted)
            {
                if (removed.Count >= removeCount) break;
                if (selective && strainCounts[n.strain] <= 2 && !spared.Contains(n.strain))
                {
                    spared.Add(n.strain); // one spared node per rare strain
                    continue;
                }
                removed.Add(n);
            }
            foreach (var n in removed) MossNodes.Remove(n);

            LooseClippings.Clear();
            int clipCount = Mathf.Min(14, removed.Count);
            for (int i = 0; i < clipCount; i++)
            {
                Vector2 p = NodePx(removed[i]);
                var def = Data.StrainById(removed[i].strain);
                LooseClippings.Add(new LooseClipping
                {
                    x = p.x + UnityEngine.Random.Range(-9f, 9f),
                    y = p.y + UnityEngine.Random.Range(0f, 20f),
                    color = def.Color,
                    value = heavy ? 2 : 1,
                    taken = false
                });
            }

            int crew = Mathf.Min(10, Mathf.Max(3, Mathf.CeilToInt(LooseClippings.Count * 0.75f)));
            TrimCrew.Clear();
            for (int i = 0; i < crew; i++)
            {
                string type = i % 4 == 0 ? "purple" : i % 3 == 0 ? "blue" : "red";
                TrimCrew.Add(new TrimCrewShrimp
                {
                    x = i % 2 == 0 ? -35f : RefW + 35f,
                    y = RefH * (0.25f + UnityEngine.Random.value * 0.45f),
                    dir = i % 2 == 0 ? 1 : -1,
                    type = type,
                    speed = 24f + UnityEngine.Random.value * 12f,
                    phase = UnityEngine.Random.value * Mathf.PI * 2f,
                    state = "arrive",
                    target = null
                });
            }

            TrimCount++;
            if (heavy) PendingHeavyRegrowth += 8;
            if (sfx != null) sfx.Play("trim");
            DiscoveryToast("Trim Complete", crew + " shrimp arrived. Trimmings are earned only when they carry pieces away.");
            CompleteGoals();
            MarkNodesDirty();
            Save();
            if (ui != null) ui.RefreshDynamic();
        }

        private void UpdateTrimCrew(float dt)
        {
            foreach (var s in TrimCrew)
            {
                if (s.state == "arrive")
                {
                    if (s.target == null || LooseClippings.IndexOf(s.target) < 0)
                    {
                        s.target = null;
                        foreach (var c in LooseClippings)
                            if (!c.taken) { s.target = c; c.taken = true; break; }
                        if (s.target == null) { s.state = "leave"; continue; }
                    }
                    float dx = s.target.x - s.x, dy = s.target.y - s.y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < 6f)
                    {
                        Clippings += s.target.value;
                        LooseClippings.Remove(s.target);
                        s.target = null;
                        if (ui != null) ui.RefreshDynamic();
                        continue;
                    }
                    s.x += dx / d * s.speed * dt;
                    s.y += dy / d * s.speed * dt;
                    s.dir = dx >= 0 ? 1 : -1;
                }
                else if (s.state == "leave")
                {
                    float edgeX = s.x < RefW / 2f ? -50f : RefW + 50f;
                    float dx = edgeX - s.x;
                    s.x += Mathf.Sign(dx) * 18f * dt;
                    s.dir = dx >= 0 ? 1 : -1;
                    if (Mathf.Abs(dx) < 6f || s.x < -60f || s.x > RefW + 60f) s.state = "done";
                }
            }
            TrimCrew.RemoveAll(s => s.state == "done");
        }

        // ---- Sell / Cultivate (SPEC §7) ----
        public void SellAllTrimmings()
        {
            if (Clippings <= 0) return;
            int sold = Clippings, payout = sold * 3;
            Clippings = 0; Money += payout;
            if (sfx != null) sfx.Play("sell");
            DiscoveryToast("Trimmings Sold", sold + " Trimmings became $" + payout + ".");
            Save();
            if (ui != null) ui.RefreshDynamic();
        }

        public int CultivateCost() => DiscoveredMoss.Count;

        public List<StrainDef> CultivationChoices()
        {
            var list = new List<StrainDef>();
            foreach (var s in Data.Strains)
            {
                if (DiscoveredMoss.ContainsKey(s.id)) continue;
                if (s.id == "gold" && !(DiscoveredMoss.Count >= 18 && TrimCount >= 5)) continue;
                list.Add(s);
            }
            return list;
        }

        public void CultivateStrain()
        {
            var choices = CultivationChoices();
            int cost = CultivateCost();
            if (choices.Count == 0 || Clippings < cost)
            {
                if (sfx != null) sfx.Play("denied");
                return;
            }
            Clippings -= cost;
            var chosen = choices[UnityEngine.Random.Range(0, choices.Count)];
            ForcedMoss = chosen.id;
            CreateNearbyMossNode();
            MarkNodesDirty();
            if (sfx != null) sfx.Play("cultivate");
            DiscoveryToast("Cultivation Successful", chosen.label + " was encouraged to take hold.");
            CompleteGoals();
            Save();
            if (ui != null) ui.RefreshDynamic();
        }

        // ---- Visitors (SPEC §9) ----
        public void VisitorArrives()
        {
            float interval = Mathf.Max(120f, 240f - 12f * Flow) * (DiscoveredOrganisms.ContainsKey("copepods") ? 0.8f : 1f);
            VisitorTimer = interval;
            string id = ChooseVisitor();
            RecordVisitor(id);
            if (sfx != null) sfx.Play("visitorPop");
        }

        public string ChooseVisitor()
        {
            var pool = new List<string> { "cherry" };
            int wa = CurrentWaterAge();
            var active = new HashSet<string>(ActiveMossStrains());
            int bio = Biodiversity();
            if (Flow >= 5 && wa < 45) pool.Add("blueDream");
            if (DiscoveredOrganisms.ContainsKey("algae") && Flow >= 3) pool.Add("amano");
            if (Light >= 5 && wa < 40) pool.Add("snowball");
            if (active.Contains("emerald")) pool.Add("greenJade");
            if (wa > 70 && bio > 8) pool.Add("orangeEye");
            if (Flow >= 8 && wa > 55) pool.Add("vampire");
            if (NightMode) pool.Add("ghost");
            if (active.Contains("gold")) pool.Add("golden");
            if (Succession >= 4 && wa > 80) pool.Add("ancient");
            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }

        public bool RecordVisitor(string id)
        {
            var def = Data.VisitorById(id);
            if (!DiscoveredVisitors.ContainsKey(id))
            {
                DiscoveredVisitors[id] = DateString();
                Observations++;
                DiscoveryToast("New Visitor", def.name);
                CompleteGoals();
                return true;
            }
            ShowToast(null, "A Visitor Drifts By", "A " + def.name + " passes through the garden.");
            return false;
        }

        // ---- Organisms (SPEC §10) ----
        public void OrganismRoll()
        {
            int wa = CurrentWaterAge();
            int bio = Biodiversity();
            var candidates = new List<string>();
            if (wa > 35 && MossNodes.Count > 18) candidates.Add("copepods");
            if (wa < 55 && Light >= 2) candidates.Add("limpet");
            if (wa > 65 && DiscoveredOrganisms.ContainsKey("copepods")) candidates.Add("hydra");
            if (MossNodes.Count > 28) candidates.Add("snailEggs");
            if (TrimCount >= 3 && Nutrients > 45) candidates.Add("seedling");
            if (wa > 50 && Nutrients > 55) candidates.Add("worm");
            if (wa > 72 && bio > 6) candidates.Add("ostracod");
            if (Light >= 6 && Nutrients > 70) candidates.Add("algae");
            if (Succession >= 2) candidates.Add("burrow");
            if (Succession >= 4 && wa > 75 && bio > 12) candidates.Add("flower");

            var unseen = new List<string>();
            foreach (var id in candidates) if (!DiscoveredOrganisms.ContainsKey(id)) unseen.Add(id);
            if (!Tools["macroLens"]) unseen.RemoveAll(id => id == "flower" || id == "ostracod" || id == "hydra");
            if (unseen.Count == 0) return;
            string pick = unseen[UnityEngine.Random.Range(0, unseen.Count)];
            // DECISIONS #6: a new roll overwrites a live dot and restarts its 60 s clock.
            InspectionTarget = new InspectionTargetData
            {
                id = pick,
                x = RefW * (0.2f + UnityEngine.Random.value * 0.6f),
                y = RefH * (0.2f + UnityEngine.Random.value * 0.5f)
            };
            OrganismDotExpires = Time + 60f;
            if (ui != null) ui.SetInspectionDot(InspectionTarget);
        }

        /// <summary>Called when the player taps within 38 px of the inspection dot.</summary>
        public void TryInspectDot(float tapX, float tapY)
        {
            if (InspectionTarget == null) return;
            float dx = tapX - InspectionTarget.x, dy = tapY - InspectionTarget.y;
            if (dx * dx + dy * dy > 38f * 38f) return;
            if (!Tools["magnifier"])
            {
                ShowToast(null, "Magnifying Glass Needed", "You need the Magnifying Glass to inspect this.");
                return;
            }
            InspectTargetNow();
        }

        public void InspectTargetNow()
        {
            if (InspectionTarget == null) return;
            var def = Data.OrganismById(InspectionTarget.id);
            DiscoveredOrganisms[InspectionTarget.id] = DateString();
            Observations++;
            InspectionTarget = null;
            if (ui != null) ui.SetInspectionDot(null);
            DiscoveryToast("Discovery", def.name);
            CompleteGoals();
            Save();
            if (ui != null) { ui.RefreshDynamic(); ui.RenderEcoPanel(); }
        }

        // ---- Research tools (SPEC §11) ----
        public void BuyTool(string id)
        {
            var def = Data.ToolById(id);
            if (Tools[id] || Observations < def.cost)
            {
                if (sfx != null) sfx.Play("denied");
                return;
            }
            Observations -= def.cost;
            Tools[id] = true;
            DiscoveryToast("Tool Unlocked", def.name);
            CompleteGoals();
            Save();
            if (ui != null) { ui.RefreshDynamic(); ui.RenderEcoPanel(); }
        }

        // ---- Eco Panel environment adjust (SPEC §17; DECISIONS #4) ----
        public void AdjustEnvironment(string kind, int delta)
        {
            if (kind == "flow" || kind == "light")
            {
                string cap = kind == "flow" ? "Flow" : "Light";
                DiscoveryToast("Use Growth Controls", cap + " is upgraded from the main screen.");
                return;
            }
            if (kind == "nutrients")
            {
                Nutrients = Mathf.Clamp(Nutrients + delta, 0, 100);
                Save();
                if (ui != null) { ui.RefreshDynamic(); ui.RenderEcoPanel(); }
            }
        }

        public void ToggleNight()
        {
            if (!Tools["nightLight"]) return; // silent without the tool
            NightMode = !NightMode;
            DiscoveryToast(NightMode ? "Night Cycle" : "Day Cycle",
                NightMode ? "Different things begin to move." : "The aquarium light returns.");
            if (sceneView != null) sceneView.ApplyNightVisuals(NightMode);
            Save();
            if (ui != null) { ui.RefreshDynamic(); ui.RenderEcoPanel(); }
        }

        // ---- Goals (SPEC §12) ----
        public void CompleteGoals()
        {
            foreach (var g in Data.Goals)
            {
                if (CompletedGoals.Contains(g.id)) continue;
                if (!GoalMet(g.id)) continue;
                CompletedGoals.Add(g.id);
                Observations += g.reward;
                DiscoveryToast("Ecosystem Goal", g.name + " • +" + g.reward + " Observations");
            }
        }

        private bool GoalMet(string id)
        {
            switch (id)
            {
                case "threeStrains": return ActiveMossStrains().Count >= 3;
                case "fiveStrains": return ActiveMossStrains().Count >= 5;
                case "visitor": return DiscoveredVisitors.Count >= 1;
                case "microfauna": return DiscoveredOrganisms.Count >= 3;
                case "night": return NightMode && DiscoveredVisitors.Count >= 2;
                case "gold": return DiscoveredMoss.ContainsKey("gold");
                case "balance": return Biodiversity() >= 12;
                case "trimCrew": return TrimCount >= 5;
                case "oldWater": return CurrentWaterAge() >= 80;
                case "succession": return Succession >= 1;
                default: return false;
            }
        }

        // ---- Achievements (SPEC §13 + DECISIONS #1: evaluate ALL 51) ----
        public int UnlockedAchievementCount() => Achievements.Count; // counts ALL unlocked (fixed per DECISIONS #1)

        public void EvaluateAchievements()
        {
            foreach (var a in Data.Achievements)
            {
                if (Achievements.ContainsKey(a.id)) continue;
                if (AchievementMet(a.id)) UnlockAchievement(a.id);
            }
        }

        private bool AchievementMet(string id)
        {
            int n = MossNodes.Count;
            float age = EcosystemAgeSeconds();
            switch (id)
            {
                case "firstBloom": return n >= 1;
                case "softSpread": return n >= 4;
                case "settledStone": return n >= 8;
                case "verdantStone": return n >= 14;
                case "deepRoots": return n >= 22;
                case "livingSurface": return n >= 38;
                case "heldFast": return Anchor >= 3;
                case "softLight": return Light >= 1;
                case "gentleCurrent": return Flow >= 1;
                case "quietWater": return Flow == 0 && age >= 3600f;
                case "darkGlass": return Light == 0 && age >= 3600f;
                case "restingGlow": return Light >= 5;
                case "firstHour": return age >= 3600f;
                case "overnight": return age >= 8f * 3600f;
                case "oneDayLater": return age >= 24f * 3600f;
                case "threeDaysSettled": return age >= 72f * 3600f;
                case "oneWeekOld": return age >= 7f * 24f * 3600f;
                case "twoWeeksDeep": return age >= 14f * 24f * 3600f;
                case "oneMonthSettled": return age >= 30f * 24f * 3600f;
                case "quietVisitor": return SeenShrimpCount >= 1;
                case "stillWatching": return SeenShrimpCount >= 3;
                case "shadowMovement": return SeenShrimpCount >= 1 && Light <= 1;
                case "briefColor": return SeenShrimpCount >= 2;
                case "tinyFeet": return Flow >= 2 && n >= 8;
                case "lowTide": return Flow == 0 && n >= 8;
                case "glassHabitat": return n >= 12 && SeenShrimpCount >= 1;
                case "slowChange": return n >= 18;
                case "greenSilence": return n >= 30 && Flow <= 2;
                case "patientRoom": return age >= 2f * 3600f && n >= 5;
                case "softBloom": return MossNodes.Exists(m => m.age >= m.growTime * 0.75f);
                case "forgottenCorner": return MossNodes.Exists(m => Mathf.Abs(m.rx) > 0.34f);
                case "dimReflection": return Light >= 2 && n >= 12;
                case "waterMemory": return age >= 24f * 3600f && n >= 10;
                case "stillHere": return age >= 48f * 3600f && n >= 1;
                case "stoneBreathing": return n >= 28;
                case "matureGrowth": return n >= 42;
                case "restingWater": return age >= 24f * 3600f && Flow == 0 && Anchor == 0 && Light == 0;
                case "stoneMemory": return age >= 7f * 24f * 3600f && n >= 25;
                case "smallMercy": return n >= 44;
                case "noHurry": return age >= 6f * 3600f && Flow + Anchor + Light <= 1;
                case "violetVisitor": return PurpleShrimpSeen;
                case "firstTrim": return TrimCount >= 1;
                case "secondGrowth": return TrimCount >= 2;
                case "olderRoots": return TrimCount >= 3;
                case "mossArchive": return UnlockedAchievementCount() >= 25;
                case "closedWorld": return n >= 44 && TrimCount >= 1 && Light >= 5 && Anchor >= 5;
                case "quietEnd": return UnlockedAchievementCount() >= 40;
                case "finalLight": return Light >= 8;
                case "persistent": return age >= 30f * 24f * 3600f && n >= 30;
                case "mossCollector": return DiscoveredMoss.Count >= 5;
                case "goldGrowth": return DiscoveredMoss.ContainsKey("gold");
                default: return false;
            }
        }

        public void UnlockAchievement(string id)
        {
            if (Achievements.ContainsKey(id)) return;
            var def = Data.AchievementById(id);
            if (def == null) return;
            Achievements[id] = DateString();
            ShowToast("Achievement Unlocked", def.name, def.flavour);
            if (sfx != null) sfx.Play("achievement");
            Save();
            if (ui != null) ui.RenderAchievements();
        }

        // ---- Succession (SPEC §14) ----
        public bool SuccessionReady() => Biodiversity() >= 10 && DiscoveredMoss.Count >= 5 && TrimCount >= 3;

        public void BeginSuccession()
        {
            if (!SuccessionReady())
            {
                if (sfx != null) sfx.Play("denied");
                return;
            }
            Succession++;
            if (Tools["propagation"])
            {
                var active = ActiveMossStrains();
                if (active.Count > 0) PreservedStrain = active[UnityEngine.Random.Range(0, active.Count)];
            }
            MossNodes.Clear();
            Overgrowth = 0f;
            Nutrients = 35;
            Flow = Mathf.Max(0, Flow - 2);
            Light = Mathf.Max(0, Light - 1);
            LooseClippings.Clear();
            TrimCrew.Clear();
            InspectionTarget = null;
            if (ui != null) ui.SetInspectionDot(null);
            if (!string.IsNullOrEmpty(PreservedStrain))
            {
                ForcedMoss = PreservedStrain; CreateNearbyMossNode();
                ForcedMoss = PreservedStrain; CreateNearbyMossNode();
            }
            if (sfx != null) sfx.Play("succession");
            DiscoveryToast("Succession", Succession == 1
                ? "A second stone settles into the enclosure."
                : "The ecosystem enters Succession " + Succession + ".");
            CompleteGoals();
            MarkNodesDirty();
            Save();
            if (ui != null) { ui.RefreshDynamic(); ui.RenderEcoPanel(); }
        }

        // ---- Ambient shrimp (SPEC §8a) ----
        private void BuildAmbientShrimp(bool initial)
        {
            AmbientShrimp = new AmbientShrimpData
            {
                type = "red", state = "waiting", opacity = 0f, countedSeen = false,
                waitAfterLeave = 2f + UnityEngine.Random.value * 3f,
                x = -45f, y = RefH * 0.4f, dir = 1, scale = 0.3f, phase = 0f
            };
        }

        private void SpawnAmbientShrimp()
        {
            var s = AmbientShrimp;
            float r = UnityEngine.Random.value;
            s.type = r < 0.01f ? "purple" : (UnityEngine.Random.value < 0.5f ? "blue" : "red");
            bool fromLeft = UnityEngine.Random.value < 0.5f;
            s.x = fromLeft ? -45f : RefW + 45f;
            s.dir = fromLeft ? 1 : -1;
            s.y = RefH * (0.2f + UnityEngine.Random.value * 0.45f);
            s.targetX = RefW * (0.22f + UnityEngine.Random.value * 0.56f);
            s.targetY = RefH * (0.2f + UnityEngine.Random.value * 0.45f);
            s.scale = 0.25f + UnityEngine.Random.value * 0.10f;
            s.phase = UnityEngine.Random.value * Mathf.PI * 2f;
            s.idleDur = 2.5f + UnityEngine.Random.value * 5f;
            s.waitAfterLeave = 180f + UnityEngine.Random.value * 240f;
            s.opacity = 0f;
            s.countedSeen = false;
            s.state = "swim";
        }

        private void UpdateAmbientShrimp(float dt)
        {
            var s = AmbientShrimp;
            if (s == null) return;
            s.opacity = Mathf.Min(0.55f, s.opacity + dt * 0.24f);
            switch (s.state)
            {
                case "swim":
                {
                    float dx = s.targetX - s.x, dy = s.targetY - s.y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < 8f)
                    {
                        s.state = "idle"; s.idleTimer = 0f; s.idleDur = 2f + UnityEngine.Random.value * 5f;
                    }
                    else
                    {
                        s.x += dx / d * 14f * dt;
                        s.y += dy / d * 14f * dt;
                        s.dir = dx >= 0 ? 1 : -1;
                    }
                    break;
                }
                case "idle":
                    s.x += Mathf.Sin(Time * 0.5f + s.phase) * 0.05f;
                    s.y += Mathf.Cos(Time * 0.4f + s.phase) * 0.035f;
                    s.dir = Mathf.Sin(Time * 0.55f + s.phase) >= 0 ? 1 : -1;
                    s.idleTimer += dt;
                    if (s.idleTimer > s.idleDur)
                    {
                        s.state = "leave";
                        s.targetX = s.dir >= 0 ? RefW + 60f : -60f;
                    }
                    break;
                case "leave":
                {
                    float dx = s.targetX - s.x;
                    s.x += Mathf.Sign(dx) * 18f * dt;
                    s.opacity -= dt * 0.18f;
                    if (s.opacity <= 0f || Mathf.Abs(dx) < 6f)
                    {
                        SpawnAmbientShrimp();
                        s.state = "waiting";
                        s.opacity = 0f;
                    }
                    break;
                }
                case "waiting":
                    s.waitAfterLeave -= dt;
                    if (s.waitAfterLeave <= 0f) SpawnAmbientShrimp();
                    break;
            }
            s.x = Mathf.Clamp(s.x, 8f, RefW - 8f);
            s.y = Mathf.Clamp(s.y, RefH * 0.18f, RefH * 0.68f);

            // Counting — only while started (SPEC §8a)
            if (Started && !s.countedSeen && s.opacity > 0.2f)
            {
                s.countedSeen = true;
                SeenShrimpCount++;
                Save();
            }
            if (Started && s.type == "purple" && !PurpleShrimpSeen)
            {
                PurpleShrimpSeen = true;
                UnlockAchievement("violetVisitor");
            }
        }

        // ---- QA hooks (SPEC §20) ----
        public string StateSnapshot()
        {
            return string.Format("money={0} clippings={1} nodes={2} mature={3} observations={4} trimCount={5} succession={6} waterAge={7} discoveredMoss={8} visitors={9} organisms={10} goals={11} achievements={12}",
                Money, Clippings, MossNodes.Count, MatureNodeCount(), Observations, TrimCount, Succession,
                CurrentWaterAge(), DiscoveredMoss.Count, DiscoveredVisitors.Count, DiscoveredOrganisms.Count,
                CompletedGoals.Count, Achievements.Count);
        }
        public void QaAddMoney(int n) { Money += n; if (ui != null) ui.RefreshDynamic(); }
        public void QaGrowAll() { foreach (var m in MossNodes) m.age = m.growTime; MarkNodesDirty(); if (ui != null) ui.RefreshDynamic(); }
        public void QaForceVisitor() { VisitorArrives(); }
        public void QaForceOrganism() { OrganismRoll(); }
        public string QaReadDot() => InspectionTarget == null ? "no dot" : string.Format("dot id={0} x={1:F0} y={2:F0}", InspectionTarget.id, InspectionTarget.x, InspectionTarget.y);
        public void QaGiveObs(int n) { Observations += n; if (ui != null) ui.RefreshDynamic(); }
        public void QaDumpDiag() { if (ui != null) ui.QaDumpPanelLayout(); if (sceneView != null) sceneView.QaDumpScene(); }
        public void QaAddNodes(int n) { for (int i = 0; i < n; i++) CreateNearbyMossNode(); MarkNodesDirty(); if (ui != null) ui.RefreshDynamic(); }
        public void QaDiscoverStrain(string name) { if (Data.StrainById(name) != null) { DiscoverMoss(name); MarkNodesDirty(); if (ui != null) ui.RefreshDynamic(); } }
        public void QaDiscoverOrganism(string id) { DiscoveredOrganisms[id] = DateString(); CompleteGoals(); if (ui != null) ui.RefreshDynamic(); }
        public void QaDiscoverVisitor(string id) { RecordVisitor(id); if (ui != null) ui.RefreshDynamic(); }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overgrowth
{
    // ------------------------------------------------------------------
    // Static data tables — verbatim from SPEC.md §§4, 9, 10, 11, 12, 13.
    // ------------------------------------------------------------------

    [Serializable]
    public class StrainDef
    {
        public string id, label, hint;
        public int r, g, b;
        public float baseWeight;
        public StrainDef(string id, string label, int r, int g, int b, float w, string hint)
        { this.id = id; this.label = label; this.r = r; this.g = g; this.b = b; baseWeight = w; this.hint = hint; }
        public Color32 Color => new Color32((byte)r, (byte)g, (byte)b, 255);
        public Color ColorF => new Color(r / 255f, g / 255f, b / 255f);
    }

    [Serializable]
    public class VisitorDef
    {
        public string id, name, hint;
        public VisitorDef(string id, string name, string hint) { this.id = id; this.name = name; this.hint = hint; }
    }

    [Serializable]
    public class OrganismDef
    {
        public string id, name, hint, effect;
        public bool rare;
        public OrganismDef(string id, string name, string hint, string effect, bool rare)
        { this.id = id; this.name = name; this.hint = hint; this.effect = effect; this.rare = rare; }
    }

    [Serializable]
    public class ToolDef
    {
        public string id, name, desc;
        public int cost;
        public ToolDef(string id, string name, int cost, string desc) { this.id = id; this.name = name; this.cost = cost; this.desc = desc; }
    }

    [Serializable]
    public class GoalDef
    {
        public string id, name, desc;
        public int reward;
        public GoalDef(string id, string name, string desc, int reward) { this.id = id; this.name = name; this.desc = desc; this.reward = reward; }
    }

    [Serializable]
    public class AchievementDef
    {
        public string id, cat, name, flavour;
        public bool hidden;
        public AchievementDef(string id, string cat, string name, string flavour, bool hidden = false)
        { this.id = id; this.cat = cat; this.name = name; this.flavour = flavour; this.hidden = hidden; }
    }

    public static class Data
    {
        public static readonly StrainDef[] Strains = new[]
        {
            new StrainDef("deep", "Deep Moss", 18, 86, 32, 45f, "A dependable first growth."),
            new StrainDef("moss", "Common Moss", 34, 116, 46, 30f, "Appears naturally in almost any tank."),
            new StrainDef("olive", "Olive Moss", 77, 106, 43, 12f, "Anchor upgrades help it establish."),
            new StrainDef("emerald", "Emerald Moss", 8, 72, 56, 6f, "Anchor and Light make it more likely."),
            new StrainDef("pale", "Pale Moss", 116, 158, 77, 4f, "Flow encourages its soft fronds."),
            new StrainDef("teal", "Teal Moss", 21, 123, 115, 2f, "Stronger Flow makes it more likely."),
            new StrainDef("red", "Red Moss", 90, 32, 36, 0.7f, "Light encourages its unusual color."),
            new StrainDef("purple", "Purple Moss", 74, 52, 123, 0.25f, "Several upgrades and repeated trims help it appear."),
            new StrainDef("gold", "Gold Moss", 212, 175, 55, 0.05f, "Find every other strain and complete five trims."),
            new StrainDef("forest", "Forest Moss", 12, 60, 25, 5.5f, "Anchor and mature water favor this deep green strain."),
            new StrainDef("lime", "Lime Moss", 119, 151, 39, 3.8f, "Bright light and steady flow bring out its vivid growth."),
            new StrainDef("jade", "Jade Moss", 21, 137, 83, 2.8f, "Balanced nutrients and strong anchoring help it establish."),
            new StrainDef("blueSpruce", "Blue Spruce Moss", 37, 92, 91, 2.2f, "Cool, aged water and stronger flow favor its blue-green fronds."),
            new StrainDef("copper", "Copper Moss", 143, 77, 39, 1.5f, "Repeated trimming under warm light reveals its copper growth."),
            new StrainDef("rose", "Rose Moss", 142, 55, 72, 1.1f, "Cultivation and strong light encourage its rosy tips."),
            new StrainDef("violet", "Violet Moss", 96, 55, 146, 0.9f, "A developed enclosure with several upgrades may produce it."),
            new StrainDef("silver", "Silver Moss", 142, 157, 139, 0.7f, "Old, clean water and balanced light give it a silver sheen."),
            new StrainDef("amber", "Amber Moss", 186, 125, 34, 0.5f, "Mature trimmed growth occasionally returns in amber."),
            new StrainDef("midnight", "Midnight Moss", 25, 38, 68, 0.35f, "Night lighting and an old ecosystem coax out this rare strain."),
        };

        public static readonly VisitorDef[] Visitors = new[]
        {
            new VisitorDef("cherry", "Cherry Shrimp", "Common in balanced tanks."),
            new VisitorDef("blueDream", "Blue Dream", "Prefers cool, clean water."),
            new VisitorDef("amano", "Amano Shrimp", "Arrives when algae and flow are both present."),
            new VisitorDef("snowball", "Snowball Shrimp", "Bright tanks with clean water."),
            new VisitorDef("greenJade", "Green Jade", "Dense emerald growth."),
            new VisitorDef("orangeEye", "Orange-Eyed Blue Tiger", "Rare visitor to old, diverse tanks."),
            new VisitorDef("vampire", "Vampire Shrimp", "Strong flow and mature water."),
            new VisitorDef("ghost", "Ghost Shrimp", "Most active at night."),
            new VisitorDef("golden", "Golden Bee", "Appears near Gold Moss."),
            new VisitorDef("ancient", "Ancient Grazer", "Something beneath the moss remembers."),
        };

        public static readonly OrganismDef[] Organisms = new[]
        {
            new OrganismDef("copepods", "Copepods", "Old water and dense moss.", "Increase visitor frequency.", false),
            new OrganismDef("limpet", "Freshwater Limpet", "Clean glass and moderate light.", "Reduces algae pressure.", false),
            new OrganismDef("hydra", "Hydra", "Old water with abundant microfauna.", "Raises biodiversity but suppresses copepods.", true),
            new OrganismDef("snailEggs", "Snail Egg Cluster", "Hidden beneath mature moss.", "May hatch into tiny cleaners.", false),
            new OrganismDef("seedling", "Mystery Seedling", "Rich substrate after several trims.", "Adds plant biodiversity.", false),
            new OrganismDef("worm", "Detritus Worm", "Nutrient-rich aged water.", "Improves decomposition.", false),
            new OrganismDef("ostracod", "Seed Shrimp", "Stable, old ecosystems.", "Raises biodiversity.", true),
            new OrganismDef("algae", "Algae Bloom", "High light and excess nutrients.", "Competes with moss but attracts Amano shrimp.", false),
            new OrganismDef("burrow", "Substrate Burrow", "Unlocked in later Successions.", "Something has moved in.", false),
            new OrganismDef("flower", "Aquatic Flower", "Extremely stable mature ecosystem.", "A rare culmination.", true),
        };

        public static readonly ToolDef[] Tools = new[]
        {
            new ToolDef("magnifier", "Magnifying Glass", 2, "Allows inspection of tiny organisms."),
            new ToolDef("waterTest", "Water Testing", 3, "Shows environmental tendencies."),
            new ToolDef("nightLight", "Night Light", 5, "Unlocks night mode and nocturnal visitors."),
            new ToolDef("propagation", "Propagation", 7, "Preserve one moss strain through Succession."),
            new ToolDef("selectiveTrim", "Selective Trim", 8, "Improves rare strain survival after trims."),
            new ToolDef("macroLens", "Macro Lens", 12, "Unlocks the rarest organisms."),
        };

        public static readonly GoalDef[] Goals = new[]
        {
            new GoalDef("threeStrains", "Mixed Growth", "Establish 3 moss strains at once.", 2),
            new GoalDef("fiveStrains", "Living Palette", "Establish 5 moss strains at once.", 4),
            new GoalDef("visitor", "Unexpected Guest", "Record your first visitor.", 2),
            new GoalDef("microfauna", "Life Between Fronds", "Discover 3 organisms.", 3),
            new GoalDef("night", "After the Light", "Discover something at night.", 3),
            new GoalDef("gold", "It Worked", "Grow Gold Moss.", 8),
            new GoalDef("balance", "Balanced Ecosystem", "Reach biodiversity 12.", 5),
            new GoalDef("trimCrew", "Landscape Contractors", "Complete 5 trims.", 4),
            new GoalDef("oldWater", "Established Water", "Maintain water age above 80.", 3),
            new GoalDef("succession", "The Next Stone", "Begin a new Succession.", 5),
        };

        // All 51 achievements, array order (SPEC §13). Cat "" = no cat in the HTML.
        public static readonly AchievementDef[] Achievements = new[]
        {
            new AchievementDef("firstBloom", "growth", "First Bloom", "Something finally took hold."),
            new AchievementDef("softSpread", "growth", "Soft Spread", "The green found another edge."),
            new AchievementDef("settledStone", "growth", "Settled Stone", "The rock began to soften."),
            new AchievementDef("verdantStone", "growth", "Verdant Stone", "The stone remembered water."),
            new AchievementDef("deepRoots", "growth", "Deep Roots", "The moss no longer seemed temporary."),
            new AchievementDef("livingSurface", "growth", "Living Surface", "Almost nothing bare remained."),
            new AchievementDef("heldFast", "growth", "Held Fast", "The moss held its place."),
            new AchievementDef("softLight", "environment", "Soft Light", "The tank became easier to see."),
            new AchievementDef("gentleCurrent", "environment", "Gentle Current", "The water learned to move."),
            new AchievementDef("quietWater", "environment", "Quiet Water", "Nothing disturbed the enclosure."),
            new AchievementDef("darkGlass", "environment", "Dark Glass", "The corners stayed hidden."),
            new AchievementDef("restingGlow", "environment", "Resting Glow", "The light settled into warmth."),
            new AchievementDef("firstHour", "time", "First Hour", "The ecosystem endured."),
            new AchievementDef("overnight", "time", "Overnight", "The tank waited in silence."),
            new AchievementDef("oneDayLater", "time", "One Day Later", "A full day passed beneath the glass."),
            new AchievementDef("threeDaysSettled", "time", "Three Days Settled", "Time passed. The glass waited."),
            new AchievementDef("oneWeekOld", "time", "One Week Old", "The moss persisted."),
            new AchievementDef("twoWeeksDeep", "time", "Two Weeks Deep", "The enclosure felt older now."),
            new AchievementDef("oneMonthSettled", "time", "One Month Settled", "The ecosystem became familiar."),
            new AchievementDef("quietVisitor", "observation", "Quiet Visitor", "Something passed through the glass."),
            new AchievementDef("stillWatching", "observation", "Still Watching", "The shrimp returned eventually."),
            new AchievementDef("shadowMovement", "observation", "Shadow Movement", "A shape moved through the dark water."),
            new AchievementDef("briefColor", "observation", "Brief Color", "Something brighter crossed the stone."),
            new AchievementDef("tinyFeet", "observation", "Tiny Feet", "The moss shifted slightly."),
            new AchievementDef("lowTide", "observation", "Low Tide", "The tank felt unusually still."),
            new AchievementDef("glassHabitat", "observation", "Glass Habitat", "The enclosure no longer felt empty."),
            new AchievementDef("slowChange", "observation", "Slow Change", "The rock looked different somehow."),
            new AchievementDef("greenSilence", "observation", "Green Silence", "The ecosystem settled into itself."),
            new AchievementDef("patientRoom", "observation", "Patient Room", "Nothing hurried here."),
            new AchievementDef("softBloom", "observation", "Soft Bloom", "The moss thickened quietly."),
            new AchievementDef("forgottenCorner", "observation", "Forgotten Corner", "Growth reached the darker edge."),
            new AchievementDef("dimReflection", "observation", "Dim Reflection", "The glass barely reflected the room anymore."),
            new AchievementDef("waterMemory", "observation", "Water Memory", "The enclosure remembered its shape."),
            new AchievementDef("stillHere", "observation", "Still Here", "Even after time passed, it remained."),
            new AchievementDef("stoneBreathing", "observation", "Stone Breathing", "The rock no longer seemed lifeless."),
            new AchievementDef("matureGrowth", "observation", "Mature Growth", "The ecosystem felt complete."),
            new AchievementDef("restingWater", "hidden", "Resting Water", "Nothing disturbed the enclosure.", true),
            new AchievementDef("stoneMemory", "hidden", "Stone Memory", "The rock kept what the water left behind.", true),
            new AchievementDef("smallMercy", "hidden", "Small Mercy", "A little stone remained uncovered.", true),
            new AchievementDef("noHurry", "hidden", "No Hurry", "The tank did not ask to be finished.", true),
            new AchievementDef("violetVisitor", "hidden", "Violet Visitor", "A rare color crossed the water.", true),
            new AchievementDef("firstTrim", "trimming", "First Trim", "The moss was cut back. It would return."),
            new AchievementDef("secondGrowth", "trimming", "Second Growth", "It came back knowing the shape of the glass."),
            new AchievementDef("olderRoots", "trimming", "Older Roots", "The enclosure no longer began from nothing."),
            new AchievementDef("mossArchive", "completion", "Moss Archive", "The tank kept its own quiet record."),
            new AchievementDef("closedWorld", "completion", "Closed World", "Nothing more was needed."),
            new AchievementDef("quietEnd", "completion", "Quiet End", "The enclosure settled permanently."),
            new AchievementDef("finalLight", "completion", "Final Light", "The glow remained long after the room emptied."),
            new AchievementDef("persistent", "completion", "Persistent", "It stayed alive longer than expected."),
            new AchievementDef("mossCollector", "", "Living Palette", "Five strains share one stone."),
            new AchievementDef("goldGrowth", "", "It Worked", "Gold found a reason to grow.", true),
        };

        public static StrainDef StrainById(string id)
        {
            foreach (var s in Strains) if (s.id == id) return s;
            return Strains[0];
        }
        public static VisitorDef VisitorById(string id)
        {
            foreach (var v in Visitors) if (v.id == id) return v;
            return Visitors[0];
        }
        public static OrganismDef OrganismById(string id)
        {
            foreach (var o in Organisms) if (o.id == id) return o;
            return Organisms[0];
        }
        public static ToolDef ToolById(string id)
        {
            foreach (var t in Tools) if (t.id == id) return t;
            return Tools[0];
        }
        public static AchievementDef AchievementById(string id)
        {
            foreach (var a in Achievements) if (a.id == id) return a;
            return null;
        }
    }

    // ------------------------------------------------------------------
    // Save DTOs (JsonUtility). Same fields as SPEC §3 minus dead fields
    // (fronds/tipCount, spawnTimer) per DECISIONS.md #10.
    // ------------------------------------------------------------------

    [Serializable]
    public class MossNodeSave
    {
        public int id, seed;
        public float rx, ry, age, growTime, startSize, maxSize;
        public string color; // strain id
    }

    [Serializable]
    public class DiscoverySave
    {
        public string id, date;
    }

    [Serializable]
    public class SaveData
    {
        public float overgrowth;
        public int money;
        public float baseRate;
        public int flow, anchor, light;
        public List<MossNodeSave> mossNodes = new List<MossNodeSave>();
        public int nextMossNodeId;
        public long creationTime;
        public List<DiscoverySave> achievements = new List<DiscoverySave>();
        public bool purpleShrimpSeen;
        public int seenShrimpCount;
        public long lastOfflineAppliedAt;
        public int trimCount, clippings, observations, succession, nutrients;
        public bool nightMode, guidanceDismissed, muted;
        public List<DiscoverySave> discoveredMoss = new List<DiscoverySave>();
        public List<DiscoverySave> discoveredVisitors = new List<DiscoverySave>();
        public List<DiscoverySave> discoveredOrganisms = new List<DiscoverySave>();
        public List<string> completedGoals = new List<string>();
        public bool toolMagnifier, toolWaterTest, toolNightLight, toolPropagation, toolSelectiveTrim, toolMacroLens;
        public string preservedStrain;
        public int pendingHeavyRegrowth;
        public long lastTime;
    }
}

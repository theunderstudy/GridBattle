// Between-run progression: crafting materials, owned items, weapon upgrades and the starting grid.
// Pure functions over a serialisable MetaState, like Run.
using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>Upgrade level of a starting item (1 = not upgraded).</summary>
    [Serializable]
    public class GearLevel
    {
        public string id;
        public int level;
    }

    [Serializable]
    public class MetaStats
    {
        public int runs, wins, bestAct;
    }

    [Serializable]
    public class MetaState
    {
        public int version;
        /// <summary>Legacy (version 2): items unlocked before crafting. Still counted as owned.</summary>
        public List<string> items = new List<string>();
        public MetaStats stats = new MetaStats();
        /// <summary>Legacy (version 2): chosen item per starting-gear slot. Only read when migrating.</summary>
        public List<string> gear = new List<string>();
        /// <summary>Items crafted (MetaData.Unlocks). Owned items = MetaData.FreeItems + these + legacy items.</summary>
        public List<string> gearUnlocks = new List<string>();
        /// <summary>The starting grid: where owned items sit when a run begins.</summary>
        public List<PlacedItem> startGrid = new List<PlacedItem>();
        /// <summary>Owned items not in the starting grid, laid out on the landing-screen backpack.</summary>
        public List<PlacedItem> backpack = new List<PlacedItem>();
        /// <summary>Crafting materials, indexed by Material.</summary>
        public int[] materials = Materials.Empty();
        /// <summary>Starting items upgraded with materials.</summary>
        public List<GearLevel> gearLevels = new List<GearLevel>();
        /// <summary>Upgrade tree nodes bought (GearTrees), with their tier.</summary>
        public List<SkillRank> gearNodes = new List<SkillRank>();

        public MetaState Clone() => new MetaState
        {
            version = version,
            materials = Materials.Normalize(materials),
            gearLevels = (gearLevels ?? new List<GearLevel>()).Select(g => new GearLevel { id = g.id, level = g.level }).ToList(),
            gearNodes = (gearNodes ?? new List<SkillRank>()).Select(g => g.Clone()).ToList(),
            items = items.ToList(),
            gear = (gear ?? new List<string>()).ToList(),
            gearUnlocks = (gearUnlocks ?? new List<string>()).ToList(),
            startGrid = (startGrid ?? new List<PlacedItem>()).Select(p => p.Clone()).ToList(),
            backpack = (backpack ?? new List<PlacedItem>()).Select(p => p.Clone()).ToList(),
            stats = new MetaStats { runs = stats.runs, wins = stats.wins, bestAct = stats.bestAct },
        };
    }

    public enum MetaFailure { None, Maxed, Owned, Locked, Materials, NoRoom }

    public static class Meta
    {
        public const int Version = 3;

        public static MetaState New() => new MetaState
        {
            version = Version,
            startGrid = MetaData.DefaultStartGrid.Select(p => p.Clone()).ToList(),
        };

        /// <summary>
        /// Bring an older profile up to date. Version 2 picked one weapon, off-hand and trinket for fixed spots;
        /// those become the starting grid, and every other owned item goes in the backpack. Null if unreadable.
        /// </summary>
        public static MetaState Migrate(MetaState meta)
        {
            if (meta == null) return null;
            if (meta.version == Version) return meta;
            if (meta.version != 2) return null;
            var next = meta.Clone();
            next.version = Version;
            next.materials = Materials.Normalize(next.materials);
            next.backpack = new List<PlacedItem>();
            next.startGrid = new List<PlacedItem>();
            // The old slots: weapon at (0,0), off-hand at (1,0), trinket at (1,2); defaults sword and buckler.
            var spots = new[] { (x: 0, y: 0, def: "iron_sword"), (x: 1, y: 0, def: "buckler"), (x: 1, y: 2, def: "") };
            for (int i = 0; i < spots.Length; i++)
            {
                string pick = meta.gear != null && i < meta.gear.Count ? meta.gear[i] : null;
                if (string.IsNullOrEmpty(pick) || !IsOwned(next, pick)) pick = spots[i].def;
                if (!string.IsNullOrEmpty(pick)) next.startGrid.Add(new PlacedItem(pick, spots[i].x, spots[i].y));
            }
            next.gear = new List<string>();
            return next;
        }

        // ---------------------------------------------------------------------------
        // Owned items, the starting grid and the backpack
        // ---------------------------------------------------------------------------

        public static bool IsOwned(MetaState meta, string itemId) =>
            !string.IsNullOrEmpty(itemId) && (MetaData.FreeItems.Contains(itemId) || (meta.gearUnlocks?.Contains(itemId) ?? false)
                                              || (meta.items?.Contains(itemId) ?? false));

        /// <summary>Every owned item id, once each: free items, then crafted ones in workshop order.</summary>
        public static List<string> Owned(MetaState meta)
        {
            var ids = new List<string>(MetaData.FreeItems);
            foreach (var u in MetaData.Unlocks) if (IsOwned(meta, u.ItemId) && !ids.Contains(u.ItemId)) ids.Add(u.ItemId);
            return ids;
        }

        /// <summary>Unlocks not yet crafted, in workshop order.</summary>
        public static List<UnlockDef> Craftable(MetaState meta) => MetaData.Unlocks.Where(u => !IsOwned(meta, u.ItemId)).ToList();

        public static int StartGridWidth(MetaState meta) => 3;
        public const int StartGridHeight = 3;

        /// <summary>Weapons without an upgrade tree can be levelled up with materials so runs start with them at a higher level.</summary>
        public static bool Upgradable(string itemId, DefLookup getDef) =>
            !string.IsNullOrEmpty(itemId) && !GearTrees.HasTree(itemId) && (getDef ?? Items.Lookup)(itemId).HasTag(Tag.Weapon);

        // ---------------------------------------------------------------------------
        // Upgrade trees (GearTrees): nodes bought with materials, kept between runs
        // ---------------------------------------------------------------------------

        public static int GearRank(MetaState meta, string nodeId) => meta.gearNodes?.FirstOrDefault(g => g.id == nodeId)?.rank ?? 0;

        /// <summary>Open once every parent is owned.</summary>
        public static bool GearNodeOpen(MetaState meta, GearNodeDef n) => n.Parents.All(p => GearRank(meta, p) > 0);

        /// <summary>Materials for the node's next tier, or null when maxed.</summary>
        public static int[] NextGearNodeCost(MetaState meta, GearNodeDef n)
        {
            int rank = GearRank(meta, n.Id);
            return rank < n.MaxRank ? n.Costs[rank] : null;
        }

        public static MetaFailure CanBuyGearNode(MetaState meta, string nodeId)
        {
            var n = GearTrees.Get(nodeId);
            if (!IsOwned(meta, n.ItemId) || !GearNodeOpen(meta, n)) return MetaFailure.Locked;
            var cost = NextGearNodeCost(meta, n);
            if (cost == null) return MetaFailure.Maxed;
            return Materials.CanAfford(meta.materials, cost) ? MetaFailure.None : MetaFailure.Materials;
        }

        /// <summary>Buy the next tier of an upgrade tree node, paying its materials.</summary>
        public static (MetaState meta, MetaFailure error) BuyGearNode(MetaState meta, string nodeId)
        {
            var err = CanBuyGearNode(meta, nodeId);
            if (err != MetaFailure.None) return (meta, err);
            var n = GearTrees.Get(nodeId);
            var next = meta.Clone();
            next.materials = Materials.Subtract(next.materials, NextGearNodeCost(meta, n));
            var entry = next.gearNodes.FirstOrDefault(g => g.id == nodeId);
            if (entry == null) next.gearNodes.Add(new SkillRank { id = nodeId, rank = 1 });
            else entry.rank++;
            return (next, MetaFailure.None);
        }

        /// <summary>Whether some node of this item's upgrade tree can be bought right now (camp highlights).</summary>
        public static bool CanUpgradeTree(MetaState meta, string itemId) =>
            GearTrees.For(itemId).Any(n => CanBuyGearNode(meta, n.Id) == MetaFailure.None);

        /// <summary>Whether a weapon without a tree can be levelled up right now (the forge's Upgrade tab).</summary>
        public static bool CanLevelAnything(MetaState meta, DefLookup getDef = null) =>
            Owned(meta).Any(id => Upgradable(id, getDef) && CanAffordGearUpgrade(meta, id));

        /// <summary>Anything at the forge you can afford now: an upgrade tree node or a weapon level.</summary>
        public static bool CanUpgradeAnything(MetaState meta, DefLookup getDef = null) =>
            Owned(meta).Where(GearTrees.HasTree).Any(id => CanUpgradeTree(meta, id)) || CanLevelAnything(meta, getDef);

        /// <summary>What the owned upgrade tree nodes do in battle.</summary>
        public static List<GearMods> Gear(MetaState meta) => GearTrees.ForBattle(id => GearRank(meta, id));

        /// <summary>
        /// The starting grid (as Grid) and the backpack (as Bench), with levels applied. Each owned item appears once:
        /// saved positions are kept when valid; anything missing goes in the first free backpack spot. An item that
        /// fits nowhere is left out until there's room.
        /// </summary>
        public static BoardState Layout(MetaState meta, DefLookup getDef = null)
        {
            getDef = getDef ?? Items.Lookup;
            var owned = Owned(meta);
            var seen = new HashSet<string>();
            var start = new ItemGrid(StartGridWidth(meta), StartGridHeight);
            var pack = new ItemGrid(MetaData.BackpackWidth, MetaData.BackpackHeight);
            PlacedItem Levelled(PlacedItem p) => new PlacedItem(p.defId, p.x, p.y, Upgradable(p.defId, getDef) ? GearLevel(meta, p.defId) : 1);
            void Keep(ItemGrid g, IEnumerable<PlacedItem> saved)
            {
                foreach (var p in saved ?? Enumerable.Empty<PlacedItem>())
                {
                    if (p == null || !owned.Contains(p.defId) || seen.Contains(p.defId)) continue;
                    var item = Levelled(p);
                    if (!GridMath.CanPlace(g, item, getDef)) continue;
                    g.items.Add(item);
                    seen.Add(p.defId);
                }
            }
            Keep(start, meta.startGrid);
            Keep(pack, meta.backpack);
            foreach (var id in owned)
            {
                if (seen.Contains(id)) continue;
                var spot = Board.FindFreeSpot(pack, id, getDef);
                if (spot == null) continue;
                pack.items.Add(Levelled(new PlacedItem(id, spot.Value.x, spot.Value.y)));
                seen.Add(id);
            }
            return new BoardState { grid = start, bench = pack };
        }

        /// <summary>Save a rearranged layout (from dragging on the landing screen). Positions only; levels live in gearLevels.</summary>
        public static MetaState SetLayout(MetaState meta, BoardState layout)
        {
            var next = meta.Clone();
            next.startGrid = layout.grid.items.Select(p => new PlacedItem(p.defId, p.x, p.y)).ToList();
            next.backpack = layout.bench.items.Select(p => new PlacedItem(p.defId, p.x, p.y)).ToList();
            return next;
        }

        /// <summary>
        /// Craft a locked item, paying its materials. It goes where it was dropped (container and cell), or with no
        /// spot given, the first free backpack spot (then the starting grid).
        /// </summary>
        public static (MetaState meta, MetaFailure error) Craft(MetaState meta, string itemId, ContainerId? to = null, int x = 0, int y = 0, DefLookup getDef = null)
        {
            getDef = getDef ?? Items.Lookup;
            var def = MetaData.Unlock(itemId);
            if (def == null) return (meta, MetaFailure.Locked);
            if (IsOwned(meta, itemId)) return (meta, MetaFailure.Owned);
            if (!Materials.CanAfford(meta.materials, def.Cost)) return (meta, MetaFailure.Materials);
            var layout = Layout(meta, getDef);
            var placed = to.HasValue
                ? Board.AddAt(layout, to.Value, itemId, x, y, getDef)
                : Board.AddItem(layout, ContainerId.Bench, itemId, getDef) ?? Board.AddItem(layout, ContainerId.Grid, itemId, getDef);
            if (placed == null) return (meta, MetaFailure.NoRoom);
            var next = SetLayout(meta, placed.State);
            next.materials = Materials.Subtract(next.materials, def.Cost);
            next.gearUnlocks.Add(itemId);
            return (next, MetaFailure.None);
        }

        /// <summary>Upgrade level of an owned weapon (1 = base).</summary>
        public static int GearLevel(MetaState meta, string itemId) =>
            Math.Max(1, meta.gearLevels?.FirstOrDefault(g => g.id == itemId)?.level ?? 1);

        /// <summary>Materials to upgrade an owned weapon one level, or null when it's maxed.</summary>
        public static int[] NextGearUpgradeCost(MetaState meta, string itemId)
        {
            int lv = GearLevel(meta, itemId);
            return lv - 1 < MetaData.GearUpgradeCosts.Length && lv < ItemLevels.MaxLevel ? MetaData.GearUpgradeCosts[lv - 1] : null;
        }

        /// <summary>Whether the next weapon upgrade's materials are affordable.</summary>
        public static bool CanAffordGearUpgrade(MetaState meta, string itemId)
        {
            var cost = NextGearUpgradeCost(meta, itemId);
            return cost != null && Materials.CanAfford(meta.materials, cost);
        }

        /// <summary>Upgrade an owned weapon by one level, paying materials. Runs start with it at that level.</summary>
        public static (MetaState meta, MetaFailure error) UpgradeGear(MetaState meta, string itemId, DefLookup getDef = null)
        {
            if (!IsOwned(meta, itemId) || !Upgradable(itemId, getDef)) return (meta, MetaFailure.Locked);
            var cost = NextGearUpgradeCost(meta, itemId);
            if (cost == null) return (meta, MetaFailure.Maxed);
            if (!Materials.CanAfford(meta.materials, cost)) return (meta, MetaFailure.Materials);
            var next = meta.Clone();
            next.materials = Materials.Subtract(next.materials, cost);
            var entry = next.gearLevels.FirstOrDefault(g => g.id == itemId);
            if (entry == null) next.gearLevels.Add(new GearLevel { id = itemId, level = 2 });
            else entry.level = Math.Max(1, entry.level) + 1;
            return (next, MetaFailure.None);
        }

        /// <summary>The starting grid's items (with levels) that a new run begins with.</summary>
        public static PlacedItem[] Kit(MetaState meta, DefLookup getDef = null) => Layout(meta, getDef).grid.items.ToArray();

        /// <summary>Item ids available in the shop / general loot table for this profile.</summary>
        public static List<string> ItemPool(MetaState meta, IEnumerable<ItemDef> all)
        {
            var locked = new HashSet<string>(MetaData.Unlocks.Where(u => u.PoolLocked && !IsOwned(meta, u.ItemId)).Select(u => u.ItemId));
            return all.Where(d => !locked.Contains(d.Id)).Select(d => d.Id).ToList();
        }

        /// <summary>Everything a new run takes from the profile. Captured at run start; meta changes never affect a live run.</summary>
        public static RunSetup RunSetup(MetaState meta, IEnumerable<ItemDef> all, string adventure = null) => new RunSetup
        {
            Kit = Kit(meta),
            Adventure = adventure ?? Adventures.Forest,
            BaseMaxHp = Run.BaseMaxHp,
            StartGold = Run.StartGold,
            BenchWidth = Run.BenchWidth,
            GridWidth = StartGridWidth(meta),
            PostWinHeal = Run.PostWinHeal,
            GoldPerWinBonus = 0,
            ItemPool = ItemPool(meta, all),
            Gear = Gear(meta),
        };

        /// <summary>Bank a finished run (its materials and stats) exactly once. Calling it again on a settled run changes nothing.</summary>
        public static (MetaState meta, RunState run) SettleRun(MetaState meta, RunState run)
        {
            if (run.settled || !Run.IsOver(run)) return (meta, run);
            var r = run.Clone();
            r.settled = true;
            var m = meta.Clone();
            // Materials won during the run are kept, win or lose.
            m.materials = Materials.Add(m.materials, run.materials);
            m.stats.runs++;
            if (run.phase == RunPhase.Won) m.stats.wins++;
            m.stats.bestAct = Math.Max(m.stats.bestAct, run.act);
            return (m, r);
        }
    }
}

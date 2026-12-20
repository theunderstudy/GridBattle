// Between-run progression: lifetime XP (Camp Level for loadout talents), owned items and the starting grid.
// Pure functions over a serialisable MetaState, like Run.
using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    [Serializable]
    public class MetaStats
    {
        public int runs, wins, bestAct;
    }

    [Serializable]
    public class MetaState
    {
        public int version;
        public MetaStats stats = new MetaStats();
        /// <summary>The starting grid: where owned items sit when a run begins.</summary>
        public List<PlacedItem> startGrid = new List<PlacedItem>();
        /// <summary>Owned items not in the starting grid, laid out on the landing-screen backpack.</summary>
        public List<PlacedItem> backpack = new List<PlacedItem>();
        /// <summary>Every XP point earned in finished runs. Sets the Camp Level (Talents.LevelFor).</summary>
        public int lifetimeXp;

        public MetaState Clone() => new MetaState
        {
            version = version,
            lifetimeXp = lifetimeXp,
            startGrid = (startGrid ?? new List<PlacedItem>()).Select(p => p.Clone()).ToList(),
            backpack = (backpack ?? new List<PlacedItem>()).Select(p => p.Clone()).ToList(),
            stats = new MetaStats { runs = stats.runs, wins = stats.wins, bestAct = stats.bestAct },
        };
    }

    public static class Meta
    {
        /// <summary>4: loadout talents replaced materials, crafting, weapon levels and upgrade trees (2026-12-19).</summary>
        public const int Version = 4;

        public static MetaState New() => new MetaState
        {
            version = Version,
            startGrid = MetaData.DefaultStartGrid.Select(p => p.Clone()).ToList(),
        };

        /// <summary>
        /// Bring an older profile up to date. Versions 2 and 3 keep their stats and layout; their materials, crafted
        /// items, weapon levels and upgrade trees are discarded (the fields no longer exist, so they don't load).
        /// Null if unreadable.
        /// </summary>
        public static MetaState Migrate(MetaState meta)
        {
            if (meta == null) return null;
            if (meta.version == Version) return meta;
            if (meta.version != 2 && meta.version != 3) return null;
            var next = meta.Clone();
            next.version = Version;
            next.lifetimeXp = 0;
            if (next.startGrid.Count == 0) next.startGrid = MetaData.DefaultStartGrid.Select(p => p.Clone()).ToList();
            return next;
        }

        /// <summary>Camp Level (1–3) from lifetime XP.</summary>
        public static int CampLevel(MetaState meta) => Talents.LevelFor(meta.lifetimeXp);

        // ---------------------------------------------------------------------------
        // Owned items, the starting grid and the backpack
        // ---------------------------------------------------------------------------

        public static bool IsOwned(MetaState meta, string itemId) => !string.IsNullOrEmpty(itemId) && MetaData.FreeItems.Contains(itemId);

        /// <summary>Every owned item id: the Pilgrim's free items.</summary>
        public static List<string> Owned(MetaState meta) => new List<string>(MetaData.FreeItems);

        public static int StartGridWidth(MetaState meta) => 3;
        public const int StartGridHeight = 3;

        /// <summary>
        /// The starting grid (as Grid) and the backpack (as Bench). Each owned item appears once:
        /// saved positions are kept when valid (a grid with nothing valid left gets the default kit); anything missing goes in the first free backpack spot. An item that
        /// fits nowhere is left out until there's room.
        /// </summary>
        public static BoardState Layout(MetaState meta, DefLookup getDef = null)
        {
            getDef = getDef ?? Items.Lookup;
            var owned = Owned(meta);
            var seen = new HashSet<string>();
            var start = new ItemGrid(StartGridWidth(meta), StartGridHeight);
            var pack = new ItemGrid(MetaData.BackpackWidth, MetaData.BackpackHeight);
            PlacedItem Levelled(PlacedItem p) => new PlacedItem(p.defId, p.x, p.y);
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
            // A saved grid made only of items that no longer exist (an older item set) falls back to the default kit.
            if (start.items.Count == 0) Keep(start, MetaData.DefaultStartGrid);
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

        /// <summary>Save a rearranged layout (from dragging on the landing screen). Positions only.</summary>
        public static MetaState SetLayout(MetaState meta, BoardState layout)
        {
            var next = meta.Clone();
            next.startGrid = layout.grid.items.Select(p => new PlacedItem(p.defId, p.x, p.y)).ToList();
            next.backpack = layout.bench.items.Select(p => new PlacedItem(p.defId, p.x, p.y)).ToList();
            return next;
        }

        /// <summary>The starting grid's items that a new run begins with.</summary>
        public static PlacedItem[] Kit(MetaState meta, DefLookup getDef = null) => Layout(meta, getDef).grid.items.ToArray();

        /// <summary>Everything a new run takes from the profile. Captured at run start; meta changes never affect a live run.</summary>
        public static RunSetup RunSetup(MetaState meta, IEnumerable<ItemDef> all, string adventure = null) => new RunSetup
        {
            Kit = Kit(meta),
            Adventure = adventure ?? Adventures.Inferno,
            BaseMaxHp = Run.BaseMaxHp,
            StartGold = Run.StartGold,
            BenchWidth = Run.BenchWidth,
            GridWidth = StartGridWidth(meta),
            PostWinHeal = Run.PostWinHeal,
            GoldPerWinBonus = 0,
            ItemPool = all.Select(d => d.Id).ToList(),
            TalentLevel = CampLevel(meta),
        };

        /// <summary>Bank a finished run (its XP and stats) exactly once. Calling it again on a settled run changes nothing.</summary>
        public static (MetaState meta, RunState run) SettleRun(MetaState meta, RunState run)
        {
            if (run.settled || !Run.IsOver(run)) return (meta, run);
            var r = run.Clone();
            r.settled = true;
            var m = meta.Clone();
            // XP earned during the run counts towards the Camp Level, win or lose.
            m.lifetimeXp += run.xpEarned;
            m.stats.runs++;
            if (run.phase == RunPhase.Won) m.stats.wins++;
            m.stats.bestAct = Math.Max(m.stats.bestAct, run.act);
            return (m, r);
        }
    }
}

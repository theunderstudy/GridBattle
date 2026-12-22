// The between-run profile: stats, Renown and what it has unlocked, and where owned gear sits on the starting grid and
// backpack (design note 27). Pure functions over a serialisable MetaState, like Run.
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
        /// <summary>The starting grid: one weapon and one other item, placed as they'll be when a run begins.</summary>
        public List<PlacedItem> startGrid = new List<PlacedItem>();
        /// <summary>Owned items not in the starting grid, laid out on the landing-screen backpack.</summary>
        public List<PlacedItem> backpack = new List<PlacedItem>();
        /// <summary>Renown to spend, and all the Renown ever earned.</summary>
        public int renown, renownEarned;
        /// <summary>Ids of bought unlocks; one entry per purchase, so a grid slot can be listed up to 3 times.</summary>
        public List<string> unlocks = new List<string>();
        /// <summary>Ids of adventures beaten.</summary>
        public List<string> cleared = new List<string>();

        public MetaState Clone() => new MetaState
        {
            version = version,
            startGrid = (startGrid ?? new List<PlacedItem>()).Select(p => p.Clone()).ToList(),
            backpack = (backpack ?? new List<PlacedItem>()).Select(p => p.Clone()).ToList(),
            stats = new MetaStats { runs = stats.runs, wins = stats.wins, bestAct = stats.bestAct },
            renown = renown,
            renownEarned = renownEarned,
            unlocks = new List<string>(unlocks ?? new List<string>()),
            cleared = new List<string>(cleared ?? new List<string>()),
        };
    }

    public static class Meta
    {
        /// <summary>6: Renown, unlocks and cleared adventures added; the starting grid holds one weapon and one other item (2026-12-22).</summary>
        public const int Version = 6;

        public static MetaState New() => new MetaState
        {
            version = Version,
            startGrid = MetaData.DefaultStartGrid.Select(p => p.Clone()).ToList(),
        };

        /// <summary>
        /// Bring an older profile up to date. Versions 2 to 5 keep their stats and layout (<see cref="Layout"/> moves what
        /// the one-weapon, one-item rule leaves out into the backpack); anything else they held no longer exists. A
        /// profile that has already beaten Lucifer has Act 2 open. Null if unreadable.
        /// </summary>
        public static MetaState Migrate(MetaState meta)
        {
            if (meta == null) return null;
            if (meta.version == Version) return meta;
            if (meta.version < 2 || meta.version > Version) return null;
            var next = meta.Clone();
            next.version = Version;
            if (next.startGrid.Count == 0) next.startGrid = MetaData.DefaultStartGrid.Select(p => p.Clone()).ToList();
            if (next.stats.wins > 0 && !next.cleared.Contains(Adventures.Inferno)) next.cleared.Add(Adventures.Inferno);
            return next;
        }

        // ---------------------------------------------------------------------------
        // Unlocks
        // ---------------------------------------------------------------------------

        public static int UnlockCount(MetaState meta, string id) => meta.unlocks?.Count(u => u == id) ?? 0;
        public static bool IsMaxed(MetaState meta, UnlockDef u) => UnlockCount(meta, u.Id) >= u.Max;
        public static bool CanUnlock(MetaState meta, UnlockDef u) => u != null && !IsMaxed(meta, u) && meta.renown >= MetaData.UnlockCost;
        public static bool AnyUnlockAffordable(MetaState meta) => MetaData.Unlocks.Any(u => CanUnlock(meta, u));

        /// <summary>Spend Renown on an unlock. Unchanged if it can't be bought.</summary>
        public static MetaState BuyUnlock(MetaState meta, string id)
        {
            if (!CanUnlock(meta, MetaData.Unlock(id))) return meta;
            var next = meta.Clone();
            next.renown -= MetaData.UnlockCost;
            next.unlocks.Add(id);
            return next;
        }

        /// <summary>Item ids of the bought unlocks of these kinds, in list order.</summary>
        private static IEnumerable<string> UnlockedItems(MetaState meta, params UnlockKind[] kinds) =>
            MetaData.Unlocks.Where(u => kinds.Contains(u.Kind) && UnlockCount(meta, u.Id) > 0).Select(u => u.ItemId);

        public static List<string> PowerItems(MetaState meta) => UnlockedItems(meta, UnlockKind.PowerItem).ToList();

        public static bool IsAdventureOpen(MetaState meta, string adventureId)
        {
            var need = Adventures.Get(adventureId).UnlockedBy;
            return string.IsNullOrEmpty(need) || (meta.cleared?.Contains(need) ?? false);
        }

        // ---------------------------------------------------------------------------
        // Owned items, the starting grid and the backpack
        // ---------------------------------------------------------------------------

        public static bool IsOwned(MetaState meta, string itemId) => !string.IsNullOrEmpty(itemId) && Owned(meta).Contains(itemId);

        /// <summary>Every owned item id: the Pilgrim's free items, then unlocked starting gear.</summary>
        public static List<string> Owned(MetaState meta) =>
            MetaData.FreeItems.Concat(UnlockedItems(meta, UnlockKind.StartWeapon, UnlockKind.StartItem)).Where(Items.Exists).ToList();

        /// <summary>Full columns in the starting grid; bought cells sit in a 4th.</summary>
        public const int StartGridWidth = 3;
        public static int ExtraCells(MetaState meta) => Math.Min(Board.GridHeight, UnlockCount(meta, MetaData.GridCell));

        private static bool SameKind(string a, string b, DefLookup getDef) => getDef(a).DealsDamage == getDef(b).DealsDamage;

        /// <summary>A starting grid is exactly one weapon and one item that isn't a weapon (a shield or trinket).</summary>
        public static bool IsValidStart(ItemGrid grid, DefLookup getDef = null)
        {
            getDef = getDef ?? Items.Lookup;
            return grid.items.Count == 2 && grid.items.Count(p => getDef(p.defId).DealsDamage) == 1;
        }

        /// <summary>
        /// The starting grid (as Grid) and the backpack (as Bench). Each owned item appears once. Saved positions are kept
        /// when valid; the first saved weapon and the first saved other item keep the grid, and a missing one is filled
        /// from the default kit, else anything owned. The rest goes in the backpack.
        /// </summary>
        public static BoardState Layout(MetaState meta, DefLookup getDef = null)
        {
            getDef = getDef ?? Items.Lookup;
            var owned = Owned(meta);
            var seen = new HashSet<string>();
            var start = Run.StarterGrid(StartGridWidth, ExtraCells(meta));
            var pack = new ItemGrid(MetaData.BackpackWidth, MetaData.BackpackHeight);

            bool Put(ItemGrid g, PlacedItem p)
            {
                if (p == null || !owned.Contains(p.defId) || seen.Contains(p.defId)) return false;
                if (g == start && start.items.Any(o => SameKind(o.defId, p.defId, getDef))) return false;
                var item = new PlacedItem(p.defId, p.x, p.y);
                if (!GridMath.CanPlace(g, item, getDef)) return false;
                g.items.Add(item);
                seen.Add(p.defId);
                return true;
            }
            bool PutAnywhere(ItemGrid g, string id)
            {
                var spot = Board.FindFreeSpot(g, id, getDef);
                return spot != null && Put(g, new PlacedItem(id, spot.Value.x, spot.Value.y));
            }

            foreach (var p in meta.startGrid ?? new List<PlacedItem>()) Put(start, p);
            foreach (var p in MetaData.DefaultStartGrid) Put(start, p);
            foreach (var id in owned) if (start.items.Count < 2) PutAnywhere(start, id);
            foreach (var p in meta.backpack ?? new List<PlacedItem>()) Put(pack, p);
            foreach (var id in owned) if (!seen.Contains(id)) PutAnywhere(pack, id);
            return new BoardState { grid = start, bench = pack };
        }

        /// <summary>
        /// Drag rule for the camp: like <see cref="Board.TryMove"/>, but the starting grid must end up with exactly one
        /// weapon and one other item. Dropping a new weapon (or shield/trinket) on the grid sends the one it replaces to
        /// the backpack. Null if the move isn't allowed.
        /// </summary>
        public static MoveResult TryMove(BoardState layout, ItemRef r, ContainerId to, int x, int y, DefLookup getDef)
        {
            var moved = Board.TryMove(layout, r, to, x, y, getDef);
            if (moved != null && IsValidStart(moved.State.grid, getDef)) return moved;
            var item = Board.GetItem(layout, r);
            if (item == null || r.Container != ContainerId.Bench || to != ContainerId.Grid) return null;

            var next = layout.Clone();
            next.bench.items.RemoveAt(r.Index);
            int old = next.grid.items.FindIndex(p => SameKind(p.defId, item.defId, getDef));
            if (old >= 0)
            {
                var replaced = next.grid.items[old];
                next.grid.items.RemoveAt(old);
                // Into the spot the new item left if it fits there, else the first free one.
                var back = replaced.At(item.x, item.y);
                if (!GridMath.CanPlace(next.bench, back, getDef))
                {
                    var spot = Board.FindFreeSpot(next.bench, replaced.defId, getDef);
                    if (spot == null) return null;
                    back = replaced.At(spot.Value.x, spot.Value.y);
                }
                next.bench.items.Add(back);
            }
            var placed = item.At(x, y);
            if (!GridMath.CanPlace(next.grid, placed, getDef)) return null;
            next.grid.items.Add(placed);
            return IsValidStart(next.grid, getDef) ? new MoveResult { State = next, Ref = new ItemRef(ContainerId.Grid, next.grid.items.Count - 1) } : null;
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
            BenchWidth = Run.BenchWidth + UnlockCount(meta, MetaData.BenchColumn),
            BenchHeight = Board.GridHeight + UnlockCount(meta, MetaData.BenchRow),
            LootRerolls = UnlockCount(meta, MetaData.LootReroll),
            GridWidth = StartGridWidth,
            ExtraCells = ExtraCells(meta),
            BonusXpPct = UnlockCount(meta, MetaData.QuickStudy) > 0 ? MetaData.BonusXpPct : 0,
            PowerItems = PowerItems(meta),
            PostWinHeal = Run.PostWinHeal,
            GoldPerWinBonus = 0,
            ItemPool = all.Select(d => d.Id).ToList(),
        };

        /// <summary>Renown a run is worth: paid whether it was won or lost.</summary>
        public static int RenownFor(RunState run) =>
            (run.stats.fightsWon * MetaData.RenownPerFight + run.stats.elitesWon * MetaData.RenownPerElite
                + (run.phase == RunPhase.Won ? MetaData.RenownForWin : 0)) * Adventures.Get(run.adventure).RenownMultiplier;

        /// <summary>Bank a finished run's stats and Renown exactly once. Calling it again on a settled run changes nothing.</summary>
        public static (MetaState meta, RunState run) SettleRun(MetaState meta, RunState run)
        {
            if (run.settled || !Run.IsOver(run)) return (meta, run);
            var r = run.Clone();
            r.settled = true;
            r.renownEarned = RenownFor(run);
            var m = meta.Clone();
            m.stats.runs++;
            m.renown += r.renownEarned;
            m.renownEarned += r.renownEarned;
            if (run.phase == RunPhase.Won)
            {
                m.stats.wins++;
                if (!m.cleared.Contains(run.adventure)) m.cleared.Add(run.adventure);
            }
            m.stats.bestAct = Math.Max(m.stats.bestAct, run.adventure == Adventures.InfernoAct2 ? 2 : run.act);
            return (m, r);
        }
    }
}

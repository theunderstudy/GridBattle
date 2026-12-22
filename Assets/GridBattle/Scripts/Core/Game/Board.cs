using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    public enum ContainerId { Grid, Bench }

    public struct ItemRef : IEquatable<ItemRef>
    {
        public ContainerId Container;
        public int Index;
        public ItemRef(ContainerId c, int i) { Container = c; Index = i; }
        public bool Equals(ItemRef o) => Container == o.Container && Index == o.Index;
        public override bool Equals(object obj) => obj is ItemRef o && Equals(o);
        public override int GetHashCode() => ((int)Container * 397) ^ Index;
    }

    /// <summary>The character grid + the bench.</summary>
    [Serializable]
    public class BoardState
    {
        public ItemGrid grid;
        public ItemGrid bench;

        public BoardState Clone() => new BoardState { grid = grid.Clone(), bench = bench.Clone() };
        public ItemGrid Get(ContainerId c) => c == ContainerId.Grid ? grid : bench;
    }

    public sealed class MoveResult
    {
        public BoardState State;
        /// <summary>Where the moved item ended up.</summary>
        public ItemRef Ref;
    }

    public sealed class MergeResult
    {
        public BoardState State;
        /// <summary>Where the focus item ended up (the merged item if it was absorbed).</summary>
        public ItemRef? Ref;
        public int Merges;
    }

    /// <summary>Pure board operations: every function returns a new state and never mutates its input.</summary>
    public static class Board
    {
        public const int GridHeight = 3;
        /// <summary>3 to start, 1 for the camp's grid slots, 2 grown during the act and 1 for Extra Tile talents.</summary>
        public const int MaxGridWidth = 7;

        public static BoardState Create(int gridWidth, int benchWidth) => new BoardState
        {
            grid = new ItemGrid(gridWidth, GridHeight),
            bench = new ItemGrid(benchWidth, GridHeight),
        };

        public static PlacedItem GetItem(BoardState s, ItemRef r)
        {
            var items = s.Get(r.Container).items;
            return r.Index >= 0 && r.Index < items.Count ? items[r.Index] : null;
        }

        /// <summary>
        /// Move an item to (x, y) in a container. If the destination overlaps exactly one other item and that
        /// item fits where the moved item came from, the two swap. Returns null if illegal.
        /// </summary>
        public static MoveResult TryMove(BoardState state, ItemRef r, ContainerId to, int x, int y, DefLookup getDef)
        {
            var item = GetItem(state, r);
            if (item == null) return null;
            var moved = item.At(x, y);

            // Working copies with the moving item removed from its source.
            var work = state.Clone();
            work.Get(r.Container).items.RemoveAt(r.Index);
            var target = work.Get(to);

            if (GridMath.CanPlace(target, moved, getDef))
            {
                target.items.Add(moved);
                return new MoveResult { State = work, Ref = new ItemRef(to, target.items.Count - 1) };
            }

            // Try a swap with a single overlapped item.
            var movedRect = GridMath.RectOf(moved, getDef);
            int hitIndex = -1, hits = 0;
            for (int i = 0; i < target.items.Count; i++)
                if (GridMath.Overlaps(movedRect, GridMath.RectOf(target.items[i], getDef))) { hits++; hitIndex = i; }
            if (hits != 1) return null;
            var other = target.items[hitIndex];
            target.items.RemoveAt(hitIndex);
            if (!GridMath.CanPlace(target, moved, getDef)) return null;
            target.items.Add(moved);
            var source = work.Get(r.Container);
            var displaced = other.At(item.x, item.y);
            if (!GridMath.CanPlace(source, displaced, getDef)) return null;
            source.items.Add(displaced);
            return new MoveResult { State = work, Ref = new ItemRef(to, target.items.IndexOf(moved)) };
        }

        /// <summary>First free spot (column-major, top-left first) for an item, or null.</summary>
        public static (int x, int y)? FindFreeSpot(ItemGrid grid, string defId, DefLookup getDef)
        {
            for (int x = 0; x < grid.width; x++)
                for (int y = 0; y < grid.height; y++)
                    if (GridMath.CanPlace(grid, new PlacedItem(defId, x, y), getDef)) return (x, y);
            return null;
        }

        /// <summary>
        /// Fix a saved board after item sizes change: items that still fit keep their place (grid first, then bench);
        /// any that don't go to the first free bench spot, then the first free grid spot. Returns the ids of items that
        /// fit nowhere (left out). Order and levels are kept for everything that stays.
        /// </summary>
        public static List<string> Repair(BoardState state, DefLookup getDef)
        {
            var lost = new List<string>();
            var homeless = new List<PlacedItem>();
            foreach (var g in new[] { state.grid, state.bench })
            {
                var items = new List<PlacedItem>(g.items);
                g.items.Clear();
                foreach (var p in items)
                    if (GridMath.CanPlace(g, p, getDef)) g.items.Add(p); else homeless.Add(p);
            }
            foreach (var p in homeless)
            {
                bool placed = false;
                foreach (var g in new[] { state.bench, state.grid })
                {
                    var spot = FindFreeSpot(g, p.defId, getDef);
                    if (spot == null) continue;
                    var moved = p.Clone(); moved.x = spot.Value.x; moved.y = spot.Value.y;
                    g.items.Add(moved);
                    placed = true;
                    break;
                }
                if (!placed) lost.Add(p.defId);
            }
            return lost;
        }

        /// <summary>Add a new item to a container at the first free spot. Null if it doesn't fit.</summary>
        public static MoveResult AddItem(BoardState state, ContainerId c, string defId, DefLookup getDef)
        {
            var spot = FindFreeSpot(state.Get(c), defId, getDef);
            if (spot == null) return null;
            var next = state.Clone();
            var items = next.Get(c).items;
            items.Add(new PlacedItem(defId, spot.Value.x, spot.Value.y));
            return new MoveResult { State = next, Ref = new ItemRef(c, items.Count - 1) };
        }

        /// <summary>
        /// Merge every pair of identical items (same id, same level, below the max level) into one item a level
        /// higher, repeating until no pair is left, so merges chain (two level 1s that make a level 2 next to an
        /// existing level 2 become a level 3). The survivor keeps its place: a grid item beats a bench item,
        /// otherwise the one that isn't <paramref name="focus"/> (the item just added or moved) stays.
        /// Returns where <paramref name="focus"/> ended up: the merged item if it was absorbed.
        /// </summary>
        public static MergeResult AutoMerge(BoardState state, ItemRef? focus = null)
        {
            var next = state.Clone();
            var focusItem = focus.HasValue ? GetItem(next, focus.Value) : null;
            int merges = 0;
            while (true)
            {
                var all = new List<(ContainerId c, PlacedItem item)>();
                foreach (var p in next.grid.items) all.Add((ContainerId.Grid, p));
                foreach (var p in next.bench.items) all.Add((ContainerId.Bench, p));
                (ContainerId c, PlacedItem item) keep = default, drop = default;
                bool found = false;
                for (int i = 0; i < all.Count && !found; i++)
                    for (int j = i + 1; j < all.Count && !found; j++)
                    {
                        var a = all[i];
                        var b = all[j];
                        if (a.item.defId != b.item.defId || a.item.Level != b.item.Level || a.item.Level >= ItemLevels.MaxLevel) continue;
                        found = true;
                        bool keepA = a.c != b.c ? a.c == ContainerId.Grid : !ReferenceEquals(a.item, focusItem);
                        keep = keepA ? a : b;
                        drop = keepA ? b : a;
                    }
                if (!found) break;
                next.Get(drop.c).items.Remove(drop.item);
                keep.item.level = keep.item.Level + 1;
                if (ReferenceEquals(drop.item, focusItem)) focusItem = keep.item;
                merges++;
            }
            ItemRef? where = null;
            if (focusItem != null)
            {
                int gi = next.grid.items.IndexOf(focusItem);
                where = gi >= 0 ? new ItemRef(ContainerId.Grid, gi) : new ItemRef(ContainerId.Bench, next.bench.items.IndexOf(focusItem));
            }
            return new MergeResult { State = merges > 0 ? next : state, Ref = merges > 0 ? where : focus, Merges = merges };
        }

        /// <summary>
        /// Add a new level-1 item (bench first, then grid; or grid first if <paramref name="gridFirst"/>) and merge.
        /// With no free space it can still go in if it merges straight into an identical level-1 item. Null if it fits nowhere.
        /// </summary>
        public static MoveResult AddAndMerge(BoardState state, string defId, DefLookup getDef, bool gridFirst = false)
        {
            var first = gridFirst ? ContainerId.Grid : ContainerId.Bench;
            var second = gridFirst ? ContainerId.Bench : ContainerId.Grid;
            var placed = AddItem(state, first, defId, getDef) ?? AddItem(state, second, defId, getDef);
            if (placed != null)
            {
                var m = AutoMerge(placed.State, placed.Ref);
                return new MoveResult { State = m.State, Ref = m.Ref ?? placed.Ref };
            }
            foreach (var c in new[] { ContainerId.Grid, ContainerId.Bench })
            {
                var items = state.Get(c).items;
                int i = items.FindIndex(p => p.defId == defId && p.Level == 1);
                if (i < 0) continue;
                var next = state.Clone();
                next.Get(c).items[i].level = 2;
                var m = AutoMerge(next, new ItemRef(c, i));
                return new MoveResult { State = m.State, Ref = m.Ref ?? new ItemRef(c, i) };
            }
            return null;
        }

        /// <summary>
        /// Add a new level-1 item at (x, y) in a container, then merge. If the spot is taken by exactly one identical
        /// level-1 item, the new one merges straight into it. Null if it can't go there.
        /// </summary>
        public static MoveResult AddAt(BoardState state, ContainerId c, string defId, int x, int y, DefLookup getDef)
        {
            var item = new PlacedItem(defId, x, y);
            var grid = state.Get(c);
            if (GridMath.CanPlace(grid, item, getDef))
            {
                var next = state.Clone();
                var items = next.Get(c).items;
                items.Add(item);
                var placed = new ItemRef(c, items.Count - 1);
                var m = AutoMerge(next, placed);
                return new MoveResult { State = m.State, Ref = m.Ref ?? placed };
            }
            var rect = GridMath.RectOf(item, getDef);
            int hit = -1, hits = 0;
            for (int i = 0; i < grid.items.Count; i++)
                if (GridMath.Overlaps(rect, GridMath.RectOf(grid.items[i], getDef))) { hits++; hit = i; }
            if (hits != 1 || grid.items[hit].defId != defId || grid.items[hit].Level != 1) return null;
            var merged = state.Clone();
            merged.Get(c).items[hit].level = 2;
            var mm = AutoMerge(merged, new ItemRef(c, hit));
            return new MoveResult { State = mm.State, Ref = mm.Ref ?? new ItemRef(c, hit) };
        }

        public static BoardState RemoveItem(BoardState state, ItemRef r)
        {
            var next = state.Clone();
            var items = next.Get(r.Container).items;
            if (r.Index >= 0 && r.Index < items.Count) items.RemoveAt(r.Index);
            return next;
        }

        /// <summary>
        /// One more usable cell: the first closed one (left to right, top down), or else the top cell of a new column on
        /// the right. Unchanged when the grid is as big as it gets.
        /// </summary>
        public static BoardState OpenTile(BoardState s)
        {
            bool full = s.grid.closed == null || s.grid.closed.Count == 0;
            if (full && !CanGrow(s)) return s;
            var next = new BoardState { grid = full ? GridMath.GrowGrid(s.grid, false) : s.grid.Clone(), bench = s.bench.Clone() };
            if (full) for (int y = 1; y < next.grid.height; y++) next.grid.closed.Add((next.grid.width - 1) * next.grid.height + y);
            else next.grid.closed.Remove(next.grid.closed.Min());
            return next;
        }

        public static bool CanGrow(BoardState s) => s.grid.width < MaxGridWidth;

        public static BoardState Grow(BoardState s, bool left)
        {
            if (!CanGrow(s)) return s;
            return new BoardState { grid = GridMath.GrowGrid(s.grid, left), bench = s.bench.Clone() };
        }
    }
}

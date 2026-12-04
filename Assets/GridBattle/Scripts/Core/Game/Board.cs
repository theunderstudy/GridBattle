using System;
using System.Collections.Generic;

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

    /// <summary>Pure board operations: every function returns a new state and never mutates its input.</summary>
    public static class Board
    {
        public const int GridHeight = 3;
        public const int MaxGridWidth = 6;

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

        public static BoardState RemoveItem(BoardState state, ItemRef r)
        {
            var next = state.Clone();
            var items = next.Get(r.Container).items;
            if (r.Index >= 0 && r.Index < items.Count) items.RemoveAt(r.Index);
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

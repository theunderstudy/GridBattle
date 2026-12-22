using System;
using System.Collections.Generic;

namespace GridBattle
{
    public delegate ItemDef DefLookup(string id);

    public struct CellRect
    {
        public int X, Y, W, H;
        public CellRect(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
    }

    public static class GridMath
    {
        public static CellRect RectOf(PlacedItem p, DefLookup getDef)
        {
            var d = getDef(p.defId);
            return new CellRect(p.x, p.y, d.W, d.H);
        }

        public static bool InBounds(CellRect r, int width, int height) =>
            r.X >= 0 && r.Y >= 0 && r.X + r.W <= width && r.Y + r.H <= height;

        public static bool Overlaps(CellRect a, CellRect b) =>
            a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H;

        /// <summary>Two rects are adjacent if they share an edge segment (orthogonal, not diagonal).</summary>
        public static bool Adjacent(CellRect a, CellRect b)
        {
            if (Overlaps(a, b)) return false;
            bool horizontalTouch = a.X + a.W == b.X || b.X + b.W == a.X;
            bool verticalOverlap = a.Y < b.Y + b.H && b.Y < a.Y + a.H;
            if (horizontalTouch && verticalOverlap) return true;
            bool verticalTouch = a.Y + a.H == b.Y || b.Y + b.H == a.Y;
            bool horizontalOverlap = a.X < b.X + b.W && b.X < a.X + a.W;
            return verticalTouch && horizontalOverlap;
        }

        /// <summary>Can item be placed into grid, ignoring the item at ignoreIndex (when moving)?</summary>
        public static bool CanPlace(ItemGrid grid, PlacedItem item, DefLookup getDef, int ignoreIndex = -1)
        {
            var r = RectOf(item, getDef);
            if (!InBounds(r, grid.width, grid.height) || OnClosedCell(grid, r)) return false;
            for (int i = 0; i < grid.items.Count; i++)
                if (i != ignoreIndex && Overlaps(r, RectOf(grid.items[i], getDef))) return false;
            return true;
        }

        private static bool OnClosedCell(ItemGrid grid, CellRect r)
        {
            if (grid.closed == null || grid.closed.Count == 0) return false;
            for (int x = r.X; x < r.X + r.W; x++)
                for (int y = r.Y; y < r.Y + r.H; y++)
                    if (grid.IsClosed(x, y)) return true;
            return false;
        }

        public static List<string> ValidateGrid(ItemGrid grid, DefLookup getDef)
        {
            var errors = new List<string>();
            var rects = new List<CellRect>();
            foreach (var p in grid.items) rects.Add(RectOf(p, getDef));
            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                if (!InBounds(r, grid.width, grid.height))
                    errors.Add($"{grid.items[i].defId} at ({r.X},{r.Y}) is out of bounds");
                else if (OnClosedCell(grid, r))
                    errors.Add($"{grid.items[i].defId} at ({r.X},{r.Y}) is on a closed cell");
                for (int j = i + 1; j < rects.Count; j++)
                    if (Overlaps(r, rects[j])) errors.Add($"{grid.items[i].defId} overlaps {grid.items[j].defId}");
            }
            return errors;
        }

        public static bool IsValid(ItemGrid grid, DefLookup getDef)
        {
            try { return ValidateGrid(grid, getDef).Count == 0; }
            catch (ArgumentException) { return false; } // unknown item id
        }

        /// <summary>ItemGrid with a column added on the left or right; items shift when added on the left.</summary>
        public static ItemGrid GrowGrid(ItemGrid grid, bool left)
        {
            var g = new ItemGrid { width = grid.width + 1, height = grid.height };
            foreach (var p in grid.items) g.items.Add(left ? p.At(p.x + 1, p.y) : p.Clone());
            if (grid.closed != null) foreach (int c in grid.closed) g.closed.Add(left ? c + grid.height : c);
            return g;
        }

        /// <summary>Static checks on item definitions. Returns human-readable problems.</summary>
        public static List<string> ValidateItemDefs(IEnumerable<ItemDef> defs, int gridHeight = 3)
        {
            var problems = new List<string>();
            var ids = new HashSet<string>();
            foreach (var d in defs)
            {
                void P(string msg) => problems.Add($"{d.Id}: {msg}");
                if (!ids.Add(d.Id)) P("duplicate id");
                if (d.W < 1 || d.H < 1 || d.H > gridHeight) P($"invalid shape {d.W}x{d.H}");
                if (d.Cooldown < 0) P("cooldown must be positive");
                if (d.Cooldown % 100 != 0) P("cooldown must be a multiple of the tick");
                if (d.Tags == null || d.Tags.Length == 0) P("no tags");
                if (d.MinCircle < 0 || d.MinCircle > 9) P($"minCircle {d.MinCircle} is outside 0..9");
                if (d.ShopCircle > 9) P($"shopCircle {d.ShopCircle} is outside 0..9");
                foreach (var e in d.Effects)
                {
                    bool passiveAction = e.Action.IsPassiveOnly;
                    if (passiveAction && e.Trigger != Trigger.Passive) P($"{e.Action.Type} requires trigger Passive");
                    if (!passiveAction && e.Trigger == Trigger.Passive) P($"{e.Action.Type} cannot be passive");
                    if (e.Trigger == Trigger.OnFire && d.Cooldown == 0) P("OnFire effect but no cooldown");
                    if (e.Trigger == Trigger.OnLowHP && (e.Threshold <= 0 || e.Threshold >= 1)) P("OnLowHP needs threshold in (0,1)");
                    if (e.Trigger == Trigger.OnAllyTrigger && !e.TriggerTag.HasValue && !e.TriggerTag2.HasValue) P("OnAllyTrigger needs a trigger tag");
                    if (e.Target == Target.TriggerItem && e.Trigger != Trigger.OnEnemyFire) P("TriggerItem target needs trigger OnEnemyFire");
                    if (e.Target == Target.TriggerItem && !e.Action.IsItemAction) P("TriggerItem target needs an item action (haste/slow/freeze/charge)");
                    if (e.Action.Pierce && e.Action.Type != ActionType.Damage) P("Pierce only applies to Damage");
                }
            }
            return problems;
        }
    }
}

using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>Procedural enemy loadouts that match the player's grid width (fallback for non-standard widths).</summary>
    public static class EnemyGen
    {
        private static readonly string[] Names = { "Shade", "Sinner", "Demon", "Lost Soul", "Centaur", "Harpy", "Malebranche", "Giant" };

        private static (int x, int y)? RandomSpot(ItemGrid grid, ItemDef def, Rng rng, DefLookup getDef)
        {
            var spots = new List<(int x, int y)>();
            for (int x = 0; x <= grid.width - def.W; x++)
                for (int y = 0; y <= grid.height - def.H; y++)
                    if (GridMath.CanPlace(grid, new PlacedItem(def.Id, x, y), getDef)) spots.Add((x, y));
            if (spots.Count == 0) return null;
            return rng.Pick(spots);
        }

        public static FighterInput Generate(int width, uint seed, IReadOnlyList<ItemDef> pool, DefLookup getDef,
            string name = null, int hp = 100, double fill = 0.75)
        {
            var rng = new Rng(seed);
            var grid = new ItemGrid(width, Board.GridHeight);
            // Everything in the pool is fair game: an enemy's pool is its own gear, exclusives included.
            var usable = pool.Where(d => d.W <= width && d.H <= Board.GridHeight).ToList();
            var weapons = usable.Where(d => d.DealsDamage).ToList();
            int target = (int)System.Math.Floor(width * Board.GridHeight * fill);
            int used = 0;

            bool Place(ItemDef def)
            {
                var spot = RandomSpot(grid, def, rng, getDef);
                if (spot == null) return false;
                grid.items.Add(new PlacedItem(def.Id, spot.Value.x, spot.Value.y));
                used += def.W * def.H;
                return true;
            }

            // Always at least one weapon; a second one on wider grids.
            int weaponCount = width >= 5 ? 2 : 1;
            for (int i = 0; i < weaponCount; i++)
            {
                var w = rng.Pick(weapons);
                if (w != null) Place(w);
            }
            for (int attempts = 0; used < target && attempts < 60; attempts++)
            {
                var def = rng.Pick(usable);
                if (def != null && used + def.W * def.H <= width * Board.GridHeight) Place(def);
            }

            return new FighterInput { Name = name ?? rng.Pick(Names), Hp = hp, BaseMaxHp = hp, Grid = grid };
        }
    }
}

using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>Crafting materials: won from fights (a chance on every win), kept between runs, spent at the forge.</summary>
    public enum Material { Wood, Metal, Leather, Gem }

    public static class Materials
    {
        public static readonly Material[] All = { Material.Wood, Material.Metal, Material.Leather, Material.Gem };
        public static int Count => All.Length;

        public static string Name(Material m) => m == Material.Gem ? "Gems" : m.ToString();

        /// <summary>"1 Gem", "2 Gems", "3 Wood".</summary>
        public static string Name(Material m, int n) => m == Material.Gem && n == 1 ? "Gem" : Name(m);

        /// <summary>
        /// Each enemy's main material, by what it's made of or carries. Every enemy has one (2026-12-19), so any win
        /// can pay out; Gems stay rare (bosses and later elites, on top of the main material).
        /// </summary>
        private static readonly Dictionary<string, Material> Source = new Dictionary<string, Material>
        {
            // Wood: trees, druids, bow users, and herb and fire folk with staves and kindling.
            { "old_tree", Material.Wood }, { "tree_ent", Material.Wood }, { "druid", Material.Wood },
            { "blighted_treant", Material.Wood }, { "ranger", Material.Wood }, { "elder_druid", Material.Wood },
            { "heartwood_ancient", Material.Wood }, { "hedge_witch", Material.Wood }, { "bog_witch", Material.Wood },
            { "herbalist", Material.Wood }, { "charcoal_burner", Material.Wood }, { "wisp_swarm", Material.Wood },
            { "siege_crew", Material.Wood },
            // Metal: armed people and big brutes with forged weapons.
            { "poacher", Material.Metal }, { "outlaw", Material.Metal }, { "highwayman", Material.Metal },
            { "forest_troll", Material.Metal }, { "forest_ogre", Material.Metal }, { "wild_hunt_knight", Material.Metal },
            { "hollow_hag", Material.Metal }, { "hedge_knight", Material.Metal }, { "swordmaster", Material.Metal },
            // Leather: furred, hided and winged beasts, spiders' chitin and silk, and the bandit's horse tack.
            { "wolf", Material.Leather }, { "wild_boar", Material.Leather }, { "alpha_wolf", Material.Leather },
            { "dire_wolf", Material.Leather }, { "brown_bear", Material.Leather }, { "werewolf", Material.Leather },
            { "giant_spider", Material.Leather }, { "spider_swarm", Material.Leather }, { "spider_queen", Material.Leather },
            { "vampire_bats", Material.Leather }, { "night_stalker", Material.Leather }, { "mounted_bandit", Material.Leather },
        };

        /// <summary>How much of its main material a drop pays: 1 for a normal fight, 2 for an elite, 3 for a boss.</summary>
        public static int AmountFor(EnemyTier tier) => tier == EnemyTier.Boss ? 3 : tier == EnemyTier.Elite ? 2 : 1;

        /// <summary>The enemy's main material, or null if it carries none.</summary>
        public static Material? SourceOf(string enemyId) =>
            enemyId != null && Source.TryGetValue(enemyId, out var m) ? m : (Material?)null;

        // Drop chances in percent, by act (1–3). Later acts and tougher fights drop more often.
        private static readonly int[] NormalChance = { 35, 50, 65 };
        private static readonly int[] EliteChance = { 70, 85, 100 };
        private static readonly int[] BossChance = { 100, 100, 100 };
        // Gems are rare: bosses, and elites from act 2.
        private static readonly int[] BossGemChance = { 50, 75, 100 };
        private static readonly int[] EliteGemChance = { 0, 10, 20 };

        private static int ByAct(int[] table, int act) => table[System.Math.Max(0, System.Math.Min(table.Length - 1, act - 1))];

        /// <summary>Chance (percent) that a win drops the enemy's main material.</summary>
        public static int DropChance(EnemyTier tier, int act) =>
            ByAct(tier == EnemyTier.Boss ? BossChance : tier == EnemyTier.Elite ? EliteChance : NormalChance, act);

        /// <summary>Chance (percent) that a win also drops a Gem.</summary>
        public static int GemChance(EnemyTier tier, int act) =>
            tier == EnemyTier.Boss ? ByAct(BossGemChance, act) : tier == EnemyTier.Elite ? ByAct(EliteGemChance, act) : 0;

        /// <summary>What beating this enemy can pay at most, indexed by Material (for previews).</summary>
        public static int[] Possible(string enemyId, EnemyTier tier, int act)
        {
            var bag = Empty();
            var m = SourceOf(enemyId);
            if (m.HasValue && DropChance(tier, act) > 0) bag[(int)m.Value] = AmountFor(tier);
            if (GemChance(tier, act) > 0) bag[(int)Material.Gem] += 1;
            return bag;
        }

        /// <summary>Roll a win's drops (deterministic for the seed). All zeros when nothing drops.</summary>
        /// <param name="bonusPct">Extra percentage points on the main drop chance (skills).</param>
        public static int[] Roll(uint seed, string enemyId, EnemyTier tier, int act, int bonusPct = 0)
        {
            var rng = new Rng(seed);
            var bag = Empty();
            var m = SourceOf(enemyId);
            bool main = rng.Chance(DropChance(tier, act) + bonusPct);
            bool gem = rng.Chance(GemChance(tier, act));
            if (m.HasValue && main) bag[(int)m.Value] = AmountFor(tier);
            if (gem) bag[(int)Material.Gem] += 1;
            return bag;
        }

        public static int[] Empty() => new int[Count];

        /// <summary>A bag sized for every material (old saves may have none, or fewer entries).</summary>
        public static int[] Normalize(int[] bag)
        {
            var n = Empty();
            if (bag != null) for (int i = 0; i < n.Length && i < bag.Length; i++) n[i] = bag[i];
            return n;
        }

        public static int Get(int[] bag, Material m) => bag != null && (int)m < bag.Length ? bag[(int)m] : 0;

        public static bool IsEmpty(int[] bag) => bag == null || bag.All(v => v <= 0);

        public static int[] Add(int[] a, int[] b)
        {
            var n = Normalize(a);
            if (b != null) for (int i = 0; i < n.Length && i < b.Length; i++) n[i] += b[i];
            return n;
        }

        public static bool CanAfford(int[] have, int[] cost) =>
            cost == null || All.All(m => Get(have, m) >= Get(cost, m));

        public static int[] Subtract(int[] have, int[] cost)
        {
            var n = Normalize(have);
            if (cost != null) for (int i = 0; i < n.Length && i < cost.Length; i++) n[i] -= cost[i];
            return n;
        }

        /// <summary>"3 Wood, 2 Metal, 1 Gem" (skips zeros; empty string if nothing).</summary>
        public static string Format(int[] bag) =>
            string.Join(", ", All.Where(m => Get(bag, m) > 0).Select(m => $"{Get(bag, m)} {Name(m, Get(bag, m))}"));

        /// <summary>A bag in Material order.</summary>
        public static int[] Of(int wood, int metal, int leather = 0, int gems = 0) => new[] { wood, metal, leather, gems };
    }
}

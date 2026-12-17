using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    [Serializable]
    public class LootOffer
    {
        public string defId;
        /// <summary>Enemy name when the offer came from the enemy's gear; empty otherwise.</summary>
        public string droppedBy = "";

        public bool IsDrop => !string.IsNullOrEmpty(droppedBy);
        public LootOffer Clone() => new LootOffer { defId = defId, droppedBy = droppedBy };
    }

    /// <summary>Post-fight loot: 3 distinct offers, each slot either the enemy's own gear or the general table.</summary>
    public static class Loot
    {
        /// <summary>Items offered after a won fight (take one or pass).</summary>
        public const int Offers = 2;

        /// <summary>Chance per slot (0..1) that the offer is taken from the defeated enemy's equipped gear.</summary>
        public static double EnemyDropChance(EnemyTier t) => t == EnemyTier.Normal ? 0.25 : t == EnemyTier.Elite ? 0.4 : 0.5;

        /// <summary>General-table rarity weights by act (Common, Rare, Epic, Legendary).</summary>
        private static readonly int[][] RarityWeights =
        {
            new[] { 70, 30, 0, 0 },
            new[] { 45, 45, 10, 0 },
            new[] { 25, 50, 20, 5 },
        };

        private static List<ItemDef> EligibleGeneral(IEnumerable<ItemDef> pool, int act) =>
            pool.Where(d => !d.BossOnly && d.MinAct <= act).ToList();

        private static Rarity RollRarity(Rng rng, int act)
        {
            var weights = RarityWeights[Math.Min(3, Math.Max(1, act)) - 1];
            double roll = rng.Next() * weights.Sum();
            for (int r = 0; r < 4; r++)
            {
                roll -= weights[r];
                if (roll < 0) return (Rarity)r;
            }
            return Rarity.Common;
        }

        private static ItemDef RollGeneral(Rng rng, int act, List<ItemDef> items, ICollection<string> exclude)
        {
            for (int idx = (int)RollRarity(rng, act); idx >= 0; idx--)
            {
                var candidates = items.Where(d => d.Rarity == (Rarity)idx && !exclude.Contains(d.Id)).ToList();
                if (candidates.Count > 0) return rng.Pick(candidates);
            }
            return rng.Pick(items.Where(d => !exclude.Contains(d.Id)).ToList());
        }

        /// <summary>n distinct items from the general table (shop stock).</summary>
        public static List<string> RollGeneralItems(uint seed, int act, IEnumerable<ItemDef> pool, int n)
        {
            var rng = new Rng(seed);
            var general = EligibleGeneral(pool, act);
            var taken = new List<string>();
            for (int i = 0; i < n; i++)
            {
                var d = RollGeneral(rng, act, general, taken);
                if (d == null) break;
                taken.Add(d.Id);
            }
            return taken;
        }

        public static List<LootOffer> Roll(uint seed, int act, EnemyTier tier, string enemyName, IEnumerable<string> enemyGear,
            IEnumerable<ItemDef> pool)
        {
            var rng = new Rng(seed);
            var general = EligibleGeneral(pool, act);
            var gear = enemyGear.Distinct().ToList(); // keeps first-seen order, like a JS Set
            var offers = new List<LootOffer>();
            var taken = new List<string>();

            bool TakeGear()
            {
                var options = gear.Where(id => !taken.Contains(id)).ToList();
                var id = rng.Pick(options);
                if (id == null) return false;
                offers.Add(new LootOffer { defId = id, droppedBy = enemyName });
                taken.Add(id);
                return true;
            }

            for (int slot = 0; slot < Offers; slot++)
            {
                if (rng.Next() < EnemyDropChance(tier) && TakeGear()) continue;
                var d = RollGeneral(rng, act, general, taken);
                if (d == null) break;
                offers.Add(new LootOffer { defId = d.Id });
                taken.Add(d.Id);
            }

            // Bosses always offer at least one piece of their own gear.
            if (tier == EnemyTier.Boss && !offers.Any(o => o.IsDrop) && offers.Count > 0)
            {
                var options = gear.Where(id => !taken.Contains(id)).ToList();
                var id = rng.Pick(options);
                if (id != null) offers[offers.Count - 1] = new LootOffer { defId = id, droppedBy = enemyName };
            }
            return offers;
        }
    }
}

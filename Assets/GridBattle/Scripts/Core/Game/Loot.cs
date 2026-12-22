// Post-fight loot: 3 distinct offers, each slot either the enemy's own gear or the general table.
// Event rewards always appear; deep in Hell a slot is occasionally replaced by a Divine "teaser".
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
        /// <summary>Flavour line for event rewards and teasers; empty otherwise.</summary>
        public string note = "";

        public bool IsDrop => !string.IsNullOrEmpty(droppedBy);
        public bool HasNote => !string.IsNullOrEmpty(note);
        public LootOffer Clone() => new LootOffer { defId = defId, droppedBy = droppedBy, note = note };
    }

    public static class Loot
    {
        /// <summary>Items offered after a won fight (take one or pass).</summary>
        public const int Offers = 3;

        public const string EventNote = "A gift from the Messenger of Heaven";
        public const string TeaserNote = "A glimpse of what lies beyond";

        /// <summary>Chance per slot (0..1) that the offer is taken from the defeated enemy's equipped gear.</summary>
        public static double EnemyDropChance(EnemyTier t) => t == EnemyTier.Normal ? 0.25 : t == EnemyTier.Elite ? 0.4 : 0.5;

        /// <summary>Chance that the last general slot shows a teaser item instead (only from TeaserMinCircle down).</summary>
        public static double TeaserChance(EnemyTier t) => t == EnemyTier.Normal ? 0.08 : t == EnemyTier.Elite ? 0.25 : 0;
        public const int TeaserMinCircle = 6;

        /// <summary>
        /// Chance that a general reward or merchant slot is one of the power items the profile unlocked: 3% for each
        /// unlocked, up to 15%. Unlocking more mostly adds variety, not a flood.
        /// </summary>
        public static double PowerItemChance(int unlocked) => Math.Min(0.15, 0.03 * unlocked);

        /// <summary>When a roll for enemy gear lands on a prize (1x2 weapons, the Giant's Cudgel), the chance it really drops.</summary>
        public const double PrizeDropChance = 0.4;
        private static int TeaserWeight(Rarity r) => r == Rarity.Rare ? 4 : r == Rarity.Epic ? 2 : r == Rarity.Legendary ? 1 : 0;

        /// <summary>Rarity weights for later acts (index = act - 2). Act 1 uses the player's drop table (DropTables).</summary>
        private static readonly int[][] ActRarityWeights =
        {
            new[] { 20, 50, 25, 5 },
            new[] { 10, 45, 35, 10 },
        };

        /// <summary>
        /// The general table: what loot and the merchant may draw at this depth. In act 1 it is the drop table's band
        /// for the circle (items the run's pool doesn't hold are skipped); later acts take everything unlocked by then.
        /// </summary>
        public static List<ItemDef> EligibleGeneral(IEnumerable<ItemDef> pool, int act, int circle)
        {
            if (act > 1) return pool.Where(d => !d.IsExclusive && d.ShopCircle < 0 && d.MinAct <= act).ToList();
            var band = DropTables.BandFor(circle);
            if (band == null) return new List<ItemDef>();
            var byId = new Dictionary<string, ItemDef>();
            foreach (var d in pool) if (!byId.ContainsKey(d.Id)) byId[d.Id] = d;
            var result = new List<ItemDef>();
            foreach (var id in band.Items) if (byId.TryGetValue(id, out var d) && !result.Contains(d)) result.Add(d);
            return result;
        }

        public static int[] RarityWeights(int act, int circle)
        {
            if (act <= 1) return DropTables.BandFor(circle)?.Weights ?? new[] { 1, 0, 0, 0 };
            return ActRarityWeights[Math.Min(ActRarityWeights.Length, Math.Max(2, act) - 1) - 1];
        }

        private static Rarity RollRarity(Rng rng, int[] weights)
        {
            double roll = rng.Next() * weights.Sum();
            for (int r = 0; r < 4; r++)
            {
                roll -= weights[r];
                if (roll < 0) return (Rarity)r;
            }
            return Rarity.Common;
        }

        /// <summary>A power item for this slot, or null (always, with none unlocked; no random number is used then).</summary>
        private static ItemDef RollPower(Rng rng, List<ItemDef> powers, ICollection<string> taken)
        {
            if (powers.Count == 0 || rng.Next() >= PowerItemChance(powers.Count)) return null;
            return rng.Pick(powers.Where(d => !taken.Contains(d.Id)).ToList());
        }

        private static List<ItemDef> PowerDefs(List<ItemDef> pool, IEnumerable<string> ids) =>
            (ids ?? Enumerable.Empty<string>()).Select(id => pool.FirstOrDefault(d => d.Id == id)).Where(d => d != null).ToList();

        /// <summary>Rarities with no eligible items fall back to the next lower one.</summary>
        private static ItemDef RollGeneral(Rng rng, int[] weights, List<ItemDef> items, ICollection<string> exclude)
        {
            for (int idx = (int)RollRarity(rng, weights); idx >= 0; idx--)
            {
                var candidates = items.Where(d => d.Rarity == (Rarity)idx && !exclude.Contains(d.Id)).ToList();
                if (candidates.Count > 0) return rng.Pick(candidates);
            }
            return rng.Pick(items.Where(d => !exclude.Contains(d.Id)).ToList());
        }

        /// <summary>
        /// Merchant stock: the circle's special wares first (ShopCircle), then distinct general-table items. With a
        /// bias, half the slots prefer items carrying one of those tags (the circle's local stock).
        /// </summary>
        public static List<string> RollShopItems(uint seed, int act, int circle, IEnumerable<ItemDef> pool, int count, IReadOnlyList<Tag> bias = null,
            IEnumerable<string> powerItems = null)
        {
            var rng = new Rng(seed);
            var all = pool.ToList();
            var general = EligibleGeneral(all, act, circle);
            var weights = RarityWeights(act, circle);
            var taken = new List<string>();
            if (act <= 1) foreach (var d in all) if (d.ShopCircle == circle && !taken.Contains(d.Id)) taken.Add(d.Id);
            var powers = PowerDefs(all, powerItems);
            var biased = bias != null && bias.Count > 0 ? general.Where(d => bias.Any(t => d.HasTag(t))).ToList() : new List<ItemDef>();
            while (taken.Count < count)
            {
                var power = RollPower(rng, powers, taken);
                if (power != null) { taken.Add(power.Id); continue; }
                bool useBias = biased.Count > 0 && rng.Chance(50);
                var d = (useBias ? RollGeneral(rng, weights, biased, taken) : null) ?? RollGeneral(rng, weights, general, taken);
                if (d == null) break;
                taken.Add(d.Id);
            }
            return taken;
        }

        public static List<LootOffer> Roll(uint seed, int act, int circle, EnemyTier tier, string enemyName, IEnumerable<string> enemyGear,
            IEnumerable<ItemDef> pool, IEnumerable<string> extraLoot = null, IEnumerable<string> powerItems = null)
        {
            var rng = new Rng(seed);
            var all = pool.ToList();
            var general = EligibleGeneral(all, act, circle);
            var weights = RarityWeights(act, circle);
            var gear = enemyGear.Distinct().ToList(); // keeps first-seen order, like a JS Set
            var offers = new List<LootOffer>();
            var taken = new List<string>();
            var powers = PowerDefs(all, powerItems);

            foreach (var id in extraLoot ?? Enumerable.Empty<string>())
            {
                if (taken.Contains(id) || offers.Count >= Offers) continue;
                offers.Add(new LootOffer { defId = id, note = EventNote });
                taken.Add(id);
            }

            bool TakeGear()
            {
                var options = gear.Where(id => !taken.Contains(id)).ToList();
                var id = rng.Pick(options);
                if (id == null) return false;
                if ((all.FirstOrDefault(d => d.Id == id)?.IsPrize ?? false) && rng.Next() >= PrizeDropChance) return false;
                offers.Add(new LootOffer { defId = id, droppedBy = enemyName });
                taken.Add(id);
                return true;
            }

            while (offers.Count < Offers)
            {
                if (rng.Next() < EnemyDropChance(tier) && TakeGear()) continue;
                var power = RollPower(rng, powers, taken);
                if (power != null)
                {
                    offers.Add(new LootOffer { defId = power.Id });
                    taken.Add(power.Id);
                    continue;
                }
                var d = RollGeneral(rng, weights, general, taken);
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

            // Deep in Hell, a glimpse of the Divine: the last general slot may become a teaser.
            if (act <= 1 && circle >= TeaserMinCircle && rng.Next() < TeaserChance(tier))
            {
                var teasers = all.Where(d => d.Exclusive == Exclusivity.Teaser && d.MinCircle <= circle && !taken.Contains(d.Id)).ToList();
                double total = teasers.Sum(d => TeaserWeight(d.Rarity));
                double roll = rng.Next() * total;
                ItemDef pick = null;
                foreach (var d in teasers) { roll -= TeaserWeight(d.Rarity); if (roll < 0) { pick = d; break; } }
                int slot = -1;
                for (int i = 0; i < offers.Count; i++) if (!offers[i].IsDrop && !offers[i].HasNote) slot = i;
                if (pick != null && slot >= 0) offers[slot] = new LootOffer { defId = pick.Id, note = TeaserNote };
            }
            return offers;
        }
    }
}

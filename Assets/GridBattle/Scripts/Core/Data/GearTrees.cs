using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    public enum GearEffect { Bleed, ChargeSpeed, Damage, Stun, Crit, DoubleCharge, TwinStrike, ShieldBonus, StartShield, Bash, Rally, Slow }

    /// <summary>One node of a starting item's upgrade tree, bought at camp with materials and kept between runs.</summary>
    public sealed class GearNodeDef
    {
        public string Id;
        public string ItemId;
        public string Name;
        public GearEffect Effect;
        /// <summary>Value per tier (index = tier - 1).</summary>
        public int[] Values;
        /// <summary>Materials for each tier (index = tier - 1).</summary>
        public int[][] Costs;
        /// <summary>Every one of these must be owned (any tier) before this node opens.</summary>
        public string[] Parents;
        /// <summary>Description; {0} is the value at the shown tier.</summary>
        public string Text;
        /// <summary>Position in the tree view: column and row.</summary>
        public int Col, Row;

        public int MaxRank => Costs.Length;
    }

    /// <summary>The camp upgrade trees for the starting items. Same rule as the run skill tree: a node opens once every node pointing into it is owned.</summary>
    public static class GearTrees
    {
        private static int[] M(int wood, int metal, int leather = 0, int gems = 0) => Materials.Of(wood, metal, leather, gems);

        private static GearNodeDef N(string item, string id, string name, GearEffect effect, int[] values, int[][] costs,
            string text, int col, int row, params string[] parents) => new GearNodeDef
        {
            Id = id, ItemId = item, Name = name, Effect = effect, Values = values, Costs = costs, Text = text,
            Col = col, Row = row, Parents = parents,
        };

        // Cheap first tiers (a fight or two of drops), the last nodes cost several runs' worth.
        public static readonly GearNodeDef[] All =
        {
            N("iron_sword", "sword_bleed", "Serrated Edge", GearEffect.Bleed, new[] { 1, 2, 3 },
                new[] { M(0, 1), M(0, 2, 1), M(1, 3, 2) }, "Apply {0} Bleed on hit.", 0, 0),
            N("iron_sword", "sword_speed", "Balanced Grip", GearEffect.ChargeSpeed, new[] { 10, 20, 30 },
                new[] { M(0, 0, 0, 1), M(1, 2, 1), M(2, 3, 2) }, "+{0}% charge speed.", 1, 0),
            N("iron_sword", "sword_damage", "Honed Blade", GearEffect.Damage, new[] { 2, 4, 6 },
                new[] { M(0, 1), M(1, 2), M(2, 3, 1) }, "+{0} damage.", 2, 0),
            N("iron_sword", "sword_stun", "Pommel Strike", GearEffect.Stun, new[] { 500 },
                new[] { M(2, 4, 2) }, "Each hit stuns a random enemy item for {0}.", 1, 1, "sword_speed"),
            N("iron_sword", "sword_crit", "Keen Point", GearEffect.Crit, new[] { 15, 25, 35 },
                new[] { M(1, 3, 1), M(2, 4, 2), M(3, 5, 2, 1) }, "{0}% chance to crit (double damage).", 2, 1, "sword_damage"),
            N("iron_sword", "sword_double_charge", "Bloodthirst", GearEffect.DoubleCharge, new[] { 2 },
                new[] { M(2, 4, 3, 1) }, "Receives double charge.", 0, 2, "sword_bleed"),
            N("iron_sword", "sword_twin", "Twin Strike", GearEffect.TwinStrike, new[] { 750 },
                new[] { M(4, 6, 3, 2) }, "Cooldown +{0}, but each activation triggers twice.", 1, 2, "sword_stun", "sword_double_charge"),

            // Buckler: same shape and price curve as the sword, more Wood and Leather.
            N("buckler", "buckler_bash", "Shield Bash", GearEffect.Bash, new[] { 2, 4, 6 },
                new[] { M(0, 0, 1), M(1, 0, 2), M(2, 1, 3) }, "Also deal {0} damage when it fires.", 0, 0),
            N("buckler", "buckler_speed", "Quick Guard", GearEffect.ChargeSpeed, new[] { 10, 20, 30 },
                new[] { M(1, 1), M(1, 2, 1), M(2, 3, 2) }, "+{0}% charge speed.", 1, 0),
            N("buckler", "buckler_rim", "Thick Rim", GearEffect.ShieldBonus, new[] { 1, 2, 3 },
                new[] { M(1, 0), M(2, 1), M(3, 2, 1) }, "+{0} shield each time it fires.", 2, 0),
            N("buckler", "buckler_slow", "Off-balance", GearEffect.Slow, new[] { 1000 },
                new[] { M(3, 2, 3, 1) }, "Each bash slows a random enemy item for {0}.", 0, 1, "buckler_bash"),
            N("buckler", "buckler_rally", "Rally", GearEffect.Rally, new[] { 1000 },
                new[] { M(3, 2, 2) }, "Charge adjacent Weapons by {0} when it fires.", 1, 1, "buckler_speed"),
            N("buckler", "buckler_bulwark", "Bulwark", GearEffect.StartShield, new[] { 3, 6, 9 },
                new[] { M(2, 2, 1), M(3, 3, 2), M(4, 3, 2, 1) }, "Start each battle with {0} shield.", 2, 1, "buckler_rim"),
            N("buckler", "buckler_aegis", "Aegis", GearEffect.TwinStrike, new[] { 1000 },
                new[] { M(6, 3, 4, 2) }, "Cooldown +{0}, but each activation triggers twice.", 1, 2, "buckler_rally", "buckler_slow"),
        };

        public static GearNodeDef Get(string id) =>
            All.FirstOrDefault(n => n.Id == id) ?? throw new ArgumentException($"Unknown gear node: {id}");

        public static List<GearNodeDef> For(string itemId) => All.Where(n => n.ItemId == itemId).ToList();

        public static bool HasTree(string itemId) => All.Any(n => n.ItemId == itemId);

        public static string Describe(GearNodeDef n, int rank)
        {
            int v = n.Values[Math.Max(0, Math.Min(n.Values.Length, Math.Max(1, rank)) - 1)];
            bool ms = n.Effect == GearEffect.Stun || n.Effect == GearEffect.TwinStrike || n.Effect == GearEffect.Slow || n.Effect == GearEffect.Rally;
            return string.Format(n.Text, ms ? (v / 1000.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "s" : v.ToString());
        }

        /// <summary>What an item's forge upgrades do, one line each (item details).</summary>
        public static List<string> Lines(GearMods g)
        {
            string S(int ms) => (ms / 1000.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "s";
            var l = new List<string>();
            if (g == null) return l;
            if (g.bonusDamage > 0) l.Add($"+{g.bonusDamage} damage");
            if (g.bleed > 0) l.Add($"Apply {g.bleed} Bleed on hit");
            if (g.speedPct > 0) l.Add($"+{g.speedPct}% charge speed");
            if (g.critPct > 0) l.Add($"{g.critPct}% crit chance");
            if (g.stunMs > 0) l.Add($"Each hit stuns a random enemy item for {S(g.stunMs)}");
            if (g.doubleCharge) l.Add("Receives double charge");
            if (g.bonusShield > 0) l.Add($"+{g.bonusShield} shield each time it fires");
            if (g.startShield > 0) l.Add($"Start each battle with {g.startShield} shield");
            if (g.bashDamage > 0) l.Add($"Also deal {g.bashDamage} damage when it fires");
            if (g.slowMs > 0) l.Add($"Each bash slows a random enemy item for {S(g.slowMs)}");
            if (g.rallyMs > 0) l.Add($"Charge adjacent Weapons by {S(g.rallyMs)} when it fires");
            if (g.repeats > 1) l.Add($"Cooldown +{S(g.extraCooldownMs)}, triggers {g.repeats} times");
            return l;
        }

        /// <summary>The battle numbers for every item with owned nodes. rankOf gives a node's owned tier (0 = not owned).</summary>
        public static List<GearMods> ForBattle(Func<string, int> rankOf)
        {
            var list = new List<GearMods>();
            foreach (var item in All.Select(n => n.ItemId).Distinct())
            {
                var g = new GearMods { itemId = item };
                bool any = false;
                foreach (var n in For(item))
                {
                    int rank = Math.Min(n.MaxRank, rankOf(n.Id));
                    if (rank <= 0) continue;
                    any = true;
                    int v = n.Values[rank - 1];
                    switch (n.Effect)
                    {
                        case GearEffect.Bleed: g.bleed += v; break;
                        case GearEffect.ChargeSpeed: g.speedPct += v; break;
                        case GearEffect.Damage: g.bonusDamage += v; break;
                        case GearEffect.Stun: g.stunMs = Math.Max(g.stunMs, v); break;
                        case GearEffect.Crit: g.critPct += v; break;
                        case GearEffect.DoubleCharge: g.doubleCharge = true; break;
                        case GearEffect.TwinStrike: g.extraCooldownMs += v; g.repeats = 2; break;
                        case GearEffect.ShieldBonus: g.bonusShield += v; break;
                        case GearEffect.StartShield: g.startShield += v; break;
                        case GearEffect.Bash: g.bashDamage += v; break;
                        case GearEffect.Rally: g.rallyMs += v; break;
                        case GearEffect.Slow: g.slowMs = Math.Max(g.slowMs, v); break;
                    }
                }
                if (any) list.Add(g);
            }
            return list;
        }
    }
}

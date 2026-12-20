// The player's drop table: what the general loot slots (and the merchant) may draw, in bands of circles.
// Each band lists the items on offer at that depth and how the rarities are weighted there: shallow bands
// lean Common, deep bands lean Rare and Epic. Edit it with GridBattle › Drop Table.
using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    public class DropBandDef
    {
        public string Label = "";
        /// <summary>First and last circle (0 = the dark wood, 9 = Cocytus) this band applies to.</summary>
        public int MinCircle, MaxCircle;
        /// <summary>Weights for Common, Rare, Epic, Legendary. Only the ratio matters.</summary>
        public int[] Weights = { 80, 20, 0, 0 };
        /// <summary>Item ids on offer in this band, in table order.</summary>
        public string[] Items = Array.Empty<string>();

        public bool Covers(int circle) => circle >= MinCircle && circle <= MaxCircle;

        public DropBandDef Clone() => new DropBandDef { Label = Label, MinCircle = MinCircle, MaxCircle = MaxCircle, Weights = Weights.ToArray(), Items = Items.ToArray() };
    }

    public static class DropTables
    {
        public const int Rarities = 4;

        /// <summary>The bands the game is using. Starts as <see cref="Defaults"/>; the GameDatabase replaces it at startup.</summary>
        public static DropBandDef[] Player { get; private set; }

        public static void Load(IEnumerable<DropBandDef> bands) => Player = bands.Select(b => b.Clone()).ToArray();
        public static void ResetToDefaults() => Load(Defaults);

        /// <summary>The band for a circle: the first that covers it, else the deepest band above it, else the first band.</summary>
        public static DropBandDef BandFor(int circle)
        {
            var bands = Player;
            if (bands == null || bands.Length == 0) return null;
            return bands.FirstOrDefault(b => b.Covers(circle))
                ?? bands.Where(b => b.MaxCircle < circle).OrderByDescending(b => b.MaxCircle).FirstOrDefault()
                ?? bands[0];
        }

        /// <summary>Problems a table has: circles 0–9 not covered exactly once, bad weights, unknown items, rarities that can never drop.</summary>
        public static List<string> Validate(IEnumerable<DropBandDef> bands, DefLookup getDef = null)
        {
            var list = bands.ToList();
            var problems = new List<string>();
            if (list.Count == 0) { problems.Add("The table has no bands"); return problems; }
            for (int c = 0; c <= 9; c++)
            {
                int n = list.Count(b => b.Covers(c));
                if (n == 0) problems.Add($"Circle {c} is in no band");
                else if (n > 1) problems.Add($"Circle {c} is in {n} bands");
            }
            foreach (var b in list)
            {
                string name = string.IsNullOrEmpty(b.Label) ? $"circles {b.MinCircle}–{b.MaxCircle}" : b.Label;
                if (b.MinCircle > b.MaxCircle) problems.Add($"{name}: the first circle is after the last");
                if (b.Weights == null || b.Weights.Length != Rarities) problems.Add($"{name}: needs {Rarities} rarity weights");
                else
                {
                    if (b.Weights.Any(w => w < 0)) problems.Add($"{name}: a weight is negative");
                    if (b.Weights.Sum() <= 0) problems.Add($"{name}: every weight is 0");
                }
                if (b.Items == null || b.Items.Length == 0) { problems.Add($"{name}: no items"); continue; }
                foreach (var dup in b.Items.GroupBy(i => i).Where(g => g.Count() > 1)) problems.Add($"{name}: {dup.Key} is listed twice");
                if (getDef == null) continue;
                var defs = b.Items.Select(id => (id, def: Safe(getDef, id))).ToList();
                foreach (var (id, def) in defs) if (def == null) problems.Add($"{name}: unknown item {id}");
                if (b.Weights != null && b.Weights.Length == Rarities)
                    for (int r = 0; r < Rarities; r++)
                        if (b.Weights[r] > 0 && !defs.Any(x => x.def != null && (int)x.def.Rarity == r))
                            problems.Add($"{name}: {(Rarity)r} has weight but no items");
            }
            return problems;
        }

        /// <summary>Chance (0..1) that one general loot slot in this band is this item, given the band's items.</summary>
        public static double ChancePerSlot(DropBandDef band, ItemDef item, DefLookup getDef)
        {
            if (band == null || item == null || band.Weights == null || band.Weights.Length != Rarities) return 0;
            int total = band.Weights.Sum();
            if (total <= 0) return 0;
            var defs = band.Items.Select(id => Safe(getDef, id)).Where(d => d != null).ToList();
            // Rarities with weight but no items fall through to the next lower rarity (see Loot.RollGeneral).
            double share = 0;
            for (int r = Rarities - 1, carried = 0; r >= 0; r--)
            {
                int w = band.Weights[r] + carried;
                bool has = defs.Any(d => (int)d.Rarity == r);
                if (!has) { carried = w; continue; }
                carried = 0;
                if ((int)item.Rarity == r) share = (double)w / total / defs.Count(d => (int)d.Rarity == r);
            }
            return share;
        }

        /// <summary>A lookup that returns null for an unknown id (Items.Lookup throws).</summary>
        private static ItemDef Safe(DefLookup getDef, string id)
        {
            try { return getDef(id); }
            catch (ArgumentException) { return null; }
        }

        // ------------------------------------------------------------------ built-in table

        private static readonly string[] StartingKit = { "pilgrims_staff", "pilgrims_buckler", "virgils_laurel" };
        private static readonly string[] DarkWoodSpoils = { "thorn_of_the_dark_wood", "hunters_bow", "hunters_quiver" };

        /// <summary>
        /// The built-in table: basic gear only. A band offers every plain item (Exclusive None, not a merchant special)
        /// unlocked by its last circle; named "signature" gear, elite and boss gear, event rewards and teasers stay out
        /// and come from the fights that carry them. The starting kit stops dropping inside the walls of Dis, and the
        /// dark wood's spoils stop in Malebolge.
        /// </summary>
        public static readonly DropBandDef[] Defaults =
        {
            Band("The Dark Wood, Limbo & Lust", 0, 2, new[] { 80, 20, 0, 0 }),
            Band("Gluttony to Wrath", 3, 5, new[] { 60, 40, 0, 0 }),
            Band("The City of Dis", 6, 7, new[] { 40, 50, 10, 0 }, StartingKit),
            Band("Malebolge & Cocytus", 8, 9, new[] { 25, 55, 20, 0 }, StartingKit.Concat(DarkWoodSpoils).ToArray()),
        };

        private static DropBandDef Band(string label, int min, int max, int[] weights, string[] retired = null) => new DropBandDef
        {
            Label = label, MinCircle = min, MaxCircle = max, Weights = weights,
            Items = Items.Defaults.Where(d => !d.IsExclusive && d.ShopCircle < 0 && d.MinAct <= 1 && d.MinCircle <= max && (retired == null || !retired.Contains(d.Id)))
                .Select(d => d.Id).ToArray(),
        };

        static DropTables() => ResetToDefaults();
    }
}

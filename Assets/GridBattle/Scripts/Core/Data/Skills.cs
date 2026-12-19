using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>
    /// The skill tree the game uses. Starts as <see cref="Defaults"/>; the GameDatabase's SkillTree asset
    /// replaces it at startup. The tree resets every run: XP from fights is spent on it during the run.
    /// </summary>
    public static class Skills
    {
        private static SkillNodeDef N(string id, string name, SkillBranch branch, SkillEffect effect, int[] values, int cost,
            string description, float col, float row, string[] requires = null, SkillCondition condition = SkillCondition.None, int count = 0) =>
            new SkillNodeDef
            {
                Id = id, Name = name, Branch = branch, Effect = effect, Values = values, Costs = Enumerable.Repeat(cost, values.Length).ToArray(),
                Description = description, Requires = requires ?? Array.Empty<string>(), Condition = condition, ConditionCount = count,
                X = col * 200, Y = row * 110,
            };

        private static string[] R(params string[] ids) => ids;

        /// <summary>The built-in tree. Cost per tier rises with distance from More HP (1, 2 or 3 XP).</summary>
        public static readonly IReadOnlyList<SkillNodeDef> Defaults = new List<SkillNodeDef>
        {
            N("more_hp", "More HP", SkillBranch.Survival, SkillEffect.MoreHp, new[] { 10, 20, 30 }, 1, "+{0} Max HP.", 0, 2),
            N("shield_gain", "Bonus Shield Gain", SkillBranch.Shields, SkillEffect.ShieldGain, new[] { 1, 2, 3 }, 1, "Shield and Armor items give +{0} shield.", 1, 2, R("more_hp")),
            N("natural_damage", "Natural Damage", SkillBranch.Survival, SkillEffect.NaturalDamage, new[] { 1, 2, 3 }, 1, "Natural weapons deal +{0} damage.", 0, 4, R("more_hp")),
            N("duelist", "Duelist", SkillBranch.Blades, SkillEffect.Duelist, new[] { 50, 75, 100 }, 2, "With exactly one Blade, it deals +{0}% damage.", 1, 1, R("shield_gain")),
            N("keen_edge", "Keen Edge", SkillBranch.Blades, SkillEffect.KeenEdge, new[] { 10, 20, 30 }, 2, "Blades get +{0}% crit chance.", 2, 2, R("shield_gain")),
            N("thorns", "Thorns", SkillBranch.Survival, SkillEffect.Thorns, new[] { 2, 4 }, 2, "While you have shield, enemies take {0} damage each time they hit you.", 1, 4, R("shield_gain", "natural_damage")),
            N("resources", "More Resources", SkillBranch.Survival, SkillEffect.Resources, new[] { 10, 20 }, 2, "+{0}% chance of crafting materials from fights.", 0, 5, R("natural_damage")),
            N("shield_charge", "Shields Charge Weapons", SkillBranch.Shields, SkillEffect.ShieldCharge, new[] { 500, 1000 }, 2, "When a Shield item fires, adjacent weapons charge {0}.", 1, 0, R("duelist")),
            N("blade_damage", "Bonus Blade Damage", SkillBranch.Blades, SkillEffect.BladeDamage, new[] { 1, 2, 3 }, 2, "Blades deal +{0} damage.", 2, 1, R("keen_edge")),
            N("heal_between_fights", "Heal Between Fights", SkillBranch.Survival, SkillEffect.HealBetweenFights, new[] { 5, 10 }, 2, "Heal {0}% of Max HP after each win.", 3, 2, R("keen_edge")),
            N("overrun", "Overrun", SkillBranch.Survival, SkillEffect.Overrun, new[] { 1, 2 }, 2, "Every weapon deals +{0} damage for each Natural item on your grid.", 2, 3, R("keen_edge"), SkillCondition.NaturalWeapons, 3),
            N("shield_wall", "Shield Wall", SkillBranch.Shields, SkillEffect.ShieldWall, new[] { 50, 75, 100 }, 2, "Shield and Armor items next to another Shield or Armor item give +{0}% shield.", 1, 5, R("thorns"), SkillCondition.ShieldOrArmorItems, 3),
            N("serrated", "Serrated", SkillBranch.Blades, SkillEffect.Serrated, new[] { 1, 2 }, 2, "Blades apply {0} Bleed when they fire.", 2, 4, R("overrun", "thorns")),
            N("bonus_xp", "+1 XP From Fights", SkillBranch.Survival, SkillEffect.BonusXp, new[] { 1 }, 2, "+{0} XP from every fight won.", 0, 6, R("resources")),
            N("martial_law", "Martial Law", SkillBranch.Shields, SkillEffect.MartialLaw, new[] { 1000 }, 3, "While you have no Natural or Magic items, each non-weapon item that fires charges a random weapon {0}.", 4, 2, R("heal_between_fights")),
            N("call_of_the_wild", "Call of the Wild", SkillBranch.Shields, SkillEffect.CallOfTheWild, new[] { 1 }, 3, "Natural weapons deal extra damage equal to the enemy's Bleed.", 3, 3, R("heal_between_fights", "overrun")),
            N("dancing_blades", "Dancing Blades", SkillBranch.Blades, SkillEffect.DancingBlades, new[] { 500 }, 3, "When a Blade fires, adjacent Blades are hasted for {0}.", 4, 1, R("martial_law"), SkillCondition.Level2Blades, 2),

            // Bows: its own starting point above the tree, joining the Shields line at Covering Fire.
            N("quick_draw", "Quick Draw", SkillBranch.Bows, SkillEffect.QuickDraw, new[] { 10, 20, 30 }, 1, "Ranged weapons charge {0}% faster.", 0, -3, null, SkillCondition.RangedWeapons, 1),
            N("eagle_eye", "Eagle Eye", SkillBranch.Bows, SkillEffect.EagleEye, new[] { 10, 20, 30 }, 1, "Ranged weapons get +{0}% crit chance.", 1, -3, R("quick_draw")),
            N("heavy_draw", "Heavy Draw", SkillBranch.Bows, SkillEffect.HeavyDraw, new[] { 1, 2, 3 }, 1, "Ranged weapons deal +{0} damage.", 1, -2, R("quick_draw")),
            N("pinning_shot", "Pinning Shot", SkillBranch.Bows, SkillEffect.PinningShot, new[] { 1000, 2000 }, 2, "When a Ranged weapon crits, slow a random enemy item for {0}.", 2, -3, R("eagle_eye")),
            N("volley", "Volley", SkillBranch.Bows, SkillEffect.Volley, new[] { 500, 1000 }, 2, "When a Ranged weapon fires, adjacent Ranged weapons charge {0}.", 2, -2, R("heavy_draw"), SkillCondition.RangedWeapons, 2),
            N("steady_aim", "Steady Aim", SkillBranch.Bows, SkillEffect.SteadyAim, new[] { 25, 50 }, 2, "With exactly one Ranged weapon, it charges {0}% faster.", 1, -1, R("heavy_draw")),
            Keystone(N("deadeye", "Deadeye", SkillBranch.Bows, SkillEffect.Deadeye, new[] { 1 }, 3, "Ranged crits deal triple damage instead of double.", 3, -3, R("pinning_shot"))),
            N("covering_fire", "Covering Fire", SkillBranch.Bows, SkillEffect.CoveringFire, new[] { 1, 2 }, 2, "When a Ranged weapon fires, gain {0} shield.", 3, 0, R("volley", "shield_charge")),
        };

        private static SkillNodeDef Keystone(SkillNodeDef n) { n.Keystone = true; return n; }

        private static List<SkillNodeDef> _all = Defaults.ToList();

        public static IReadOnlyList<SkillNodeDef> All => _all;

        /// <summary>Use these nodes (from the GameDatabase) instead of the defaults.</summary>
        public static void Load(IEnumerable<SkillNodeDef> nodes)
        {
            var list = nodes.ToList();
            _all = list.Count > 0 ? list : Defaults.ToList();
        }

        public static void ResetToDefaults() => _all = Defaults.ToList();

        public static SkillNodeDef Get(string id) => _all.FirstOrDefault(n => n.Id == id);

        /// <summary>The node's effect text for a rank (rank 0 shows the first tier).</summary>
        public static string Describe(SkillNodeDef n, int rank)
        {
            int v = n.ValueAt(Math.Max(1, rank));
            string shown = n.Effect == SkillEffect.ShieldCharge || n.Effect == SkillEffect.MartialLaw || n.Effect == SkillEffect.DancingBlades
                || n.Effect == SkillEffect.PinningShot || n.Effect == SkillEffect.Volley
                ? $"{v / 1000.0:0.#}s" : v.ToString();
            try { return string.Format(n.Description ?? "", shown); } catch (FormatException) { return n.Description ?? ""; }
        }

        /// <summary>What has to be true to buy the node, in words; empty when there's no condition.</summary>
        public static string ConditionText(SkillNodeDef n)
        {
            switch (n.Condition)
            {
                case SkillCondition.NaturalWeapons: return $"Own {n.ConditionCount} Natural weapons";
                case SkillCondition.ShieldItems: return $"Own {n.ConditionCount} Shield items";
                case SkillCondition.ShieldOrArmorItems: return $"Own {n.ConditionCount} Shield or Armor items";
                case SkillCondition.Level2Blades: return $"Own {n.ConditionCount} Blades at level 2 or higher";
                case SkillCondition.RangedWeapons: return n.ConditionCount == 1 ? "Own a Ranged weapon" : $"Own {n.ConditionCount} Ranged weapons";
                default: return "";
            }
        }

        /// <summary>Whether the board (grid and bench) meets the node's buying condition.</summary>
        public static bool ConditionMet(SkillNodeDef n, BoardState board, DefLookup getDef)
        {
            if (n.Condition == SkillCondition.None) return true;
            var owned = board.grid.items.Concat(board.bench.items).ToList();
            int count;
            switch (n.Condition)
            {
                case SkillCondition.NaturalWeapons: count = owned.Count(p => { var d = getDef(p.defId); return d.HasTag(Tag.Natural) && d.HasTag(Tag.Weapon); }); break;
                case SkillCondition.ShieldItems: count = owned.Count(p => getDef(p.defId).HasTag(Tag.Shield)); break;
                case SkillCondition.ShieldOrArmorItems: count = owned.Count(p => { var d = getDef(p.defId); return d.HasTag(Tag.Shield) || d.HasTag(Tag.Armor); }); break;
                case SkillCondition.Level2Blades: count = owned.Count(p => p.Level >= 2 && getDef(p.defId).HasTag(Tag.Blade)); break;
                case SkillCondition.RangedWeapons: count = owned.Count(p => { var d = getDef(p.defId); return d.HasTag(Tag.Ranged) && d.HasTag(Tag.Weapon); }); break;
                default: count = 0; break;
            }
            return count >= n.ConditionCount;
        }

        /// <summary>
        /// Skills whose effect depends on what's on your grid right now (not the unlock condition): whether the
        /// node is one of them, whether it's working with this grid, and why not. Bench items don't count.
        /// </summary>
        public static (bool conditional, bool active, string reason) ActiveOn(SkillNodeDef n, ItemGrid grid, DefLookup getDef)
        {
            var defs = grid.items.Select(p => getDef(p.defId)).ToList();
            switch (n.Effect)
            {
                case SkillEffect.MartialLaw:
                {
                    var off = defs.FirstOrDefault(d => d.HasTag(Tag.Natural) || d.HasTag(Tag.Magic));
                    return (true, off == null, off == null ? "Active: no Natural or Magic items on your grid."
                        : $"Inactive: {off.Name} is {(off.HasTag(Tag.Natural) ? "Natural" : "Magic")}. Needs no Natural or Magic items on your grid.");
                }
                case SkillEffect.Duelist:
                {
                    int blades = defs.Count(d => d.HasTag(Tag.Blade));
                    return (true, blades == 1, blades == 1 ? "Active: exactly one Blade on your grid."
                        : $"Inactive: you have {blades} Blades on your grid. Needs exactly one.");
                }
                case SkillEffect.SteadyAim:
                {
                    int bows = defs.Count(d => d.HasTag(Tag.Ranged) && d.HasTag(Tag.Weapon));
                    return (true, bows == 1, bows == 1 ? "Active: exactly one Ranged weapon on your grid."
                        : $"Inactive: you have {bows} Ranged weapons on your grid. Needs exactly one.");
                }
                case SkillEffect.Overrun:
                {
                    int naturals = defs.Count(d => d.HasTag(Tag.Natural));
                    return (true, naturals > 0, naturals > 0 ? $"Active: {naturals} Natural item{(naturals == 1 ? "" : "s")} on your grid."
                        : "Inactive: no Natural items on your grid.");
                }
                default: return (false, true, null);
            }
        }

        /// <summary>The summed value of every owned node with this effect.</summary>
        public static int Value(IReadOnlyDictionary<string, int> ranks, SkillEffect effect) =>
            _all.Where(n => n.Effect == effect).Sum(n => n.ValueAt(SkillTree.Rank(ranks, n.Id)));

        /// <summary>The in-battle part of the owned skills.</summary>
        public static FighterSkills ForBattle(IReadOnlyDictionary<string, int> ranks)
        {
            int V(SkillEffect e) => Value(ranks, e);
            return new FighterSkills
            {
                MaxHp = V(SkillEffect.MoreHp),
                ShieldGain = V(SkillEffect.ShieldGain),
                NaturalDamage = V(SkillEffect.NaturalDamage),
                BladeDamage = V(SkillEffect.BladeDamage),
                DuelistPct = V(SkillEffect.Duelist),
                BladeCritPct = V(SkillEffect.KeenEdge),
                Thorns = V(SkillEffect.Thorns),
                ShieldChargeMs = V(SkillEffect.ShieldCharge),
                OverrunPerNatural = V(SkillEffect.Overrun),
                ShieldWallPct = V(SkillEffect.ShieldWall),
                SerratedBleed = V(SkillEffect.Serrated),
                MartialLawMs = V(SkillEffect.MartialLaw),
                CallOfTheWild = V(SkillEffect.CallOfTheWild) > 0,
                DancingBladesMs = V(SkillEffect.DancingBlades),
                RangedSpeedPct = V(SkillEffect.QuickDraw),
                RangedCritPct = V(SkillEffect.EagleEye),
                RangedDamage = V(SkillEffect.HeavyDraw),
                PinningSlowMs = V(SkillEffect.PinningShot),
                VolleyChargeMs = V(SkillEffect.Volley),
                SteadyAimPct = V(SkillEffect.SteadyAim),
                Deadeye = V(SkillEffect.Deadeye) > 0,
                CoveringFireShield = V(SkillEffect.CoveringFire),
            };
        }
    }
}

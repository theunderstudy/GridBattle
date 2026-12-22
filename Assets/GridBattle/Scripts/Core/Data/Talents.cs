// The run's skill tree (design note 27): 28 slots, bought with XP earned from fights and lost when the run ends.
// The six middle slots each have three possible talents; one is picked at random when the run starts.
using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>Only for colour and layout; what opens what is set by <see cref="TalentSlotDef.Links"/>.</summary>
    public enum TalentBranch { Root, Bows, Blades, Shields }

    public sealed class TalentDef
    {
        public string Id;
        public string Name;
        public string Text;
    }

    /// <summary>One place in the tree. With several options, the run rolls which one it holds.</summary>
    public sealed class TalentSlotDef
    {
        public string Id;
        public TalentBranch Branch;
        /// <summary>Column in the tree, left to right (0 = the root).</summary>
        public int Column;
        /// <summary>XP to learn it.</summary>
        public int Cost;
        public string[] Options;
        /// <summary>Slots further along (or down) that this one is linked to. Links work both ways.</summary>
        public string[] Links;
        /// <summary>One of the small steps between the main talents (general bonuses, drawn smaller).</summary>
        public bool Minor;
        /// <summary>The type it's coloured as: its branch, or Root for the general bonuses, which all share one colour.</summary>
        public TalentBranch Look => Minor ? TalentBranch.Root : Branch;
    }

    /// <summary>Every owned talent for one battle, resolved to numbers. "Weapon" = an item that damages the enemy.</summary>
    public sealed class TalentMods
    {
        public int MaxHp;
        // Bows
        public int RangedSpeedPct, RangedCritPct, RangedDamage, SteadyAimPct;
        public int PinningSlowMs, VolleyChargeMs, CoveringFireBlock;
        public bool Deadeye;
        // Blades
        public int BladeDamage, BladeCritPct;
        public int WeaponHastesShieldsMs, PhysicalHastesDefensiveMs;
        public int MartialLawMs, WeaponBlock;
        public bool PhysicalBreaksBlock;
        public int DancingBladesMs;
        // Shields
        public int BlockGain, Thorns, DamagePerDefensive, ShieldCleanse;
        public bool HalfElementalToBlock, HalfPhysicalToBlock;
        public int ShieldSlowMs, ShieldWallPct;
        // The small steps: every weapon, whatever its type
        public int WeaponCritPct, WeaponSpeedPct, WeaponDamage;
        /// <summary>Added to the crit multiplier: 10 turns 2x into 2.1x.</summary>
        public int CritDamagePct;
        public int DoubleStrikePct, CritStunMs, LifestealPct;
        // Between fights
        /// <summary>Cells opened in the grid when learned (nothing happens in battle).</summary>
        public int GridTiles;
        public bool FreeMerchantHeal;
        /// <summary>% of Max HP healed after a won fight, on top of the usual heal.</summary>
        public int PostWinHealPct;
    }

    public static class Talents
    {
        private static TalentDef T(string id, string name, string text) => new TalentDef { Id = id, Name = name, Text = text };

        public static readonly TalentDef[] All =
        {
            T("more_hp", "More HP", "+15 Max HP."),

            T("quickdraw", "Quickdraw", "Ranged weapons charge 20% faster."),
            T("eagle_eye", "Eagle Eye", "Ranged weapons get +20% crit chance."),
            T("heavy_draw", "Heavy Draw", "Ranged weapons deal +3 damage."),
            T("steady_aim", "Steady Aim", "While you have exactly one Ranged weapon, it charges 50% faster."),
            T("pinning_shot", "Pinning Shot", "Ranged crits slow a random enemy item for 2s."),
            T("volley", "Volley", "When a Ranged weapon fires, charge adjacent Ranged items by 0.5s."),
            T("covering_fire", "Covering Fire", "When a Ranged weapon fires, gain 3 Block."),
            T("deadeye", "Deadeye", "Ranged crits deal triple damage instead of double."),

            T("blade_damage", "Bonus Blade Damage", "Slashing weapons deal +2 damage."),
            T("keen_edge", "Keen Edge", "Slashing weapons get +20% crit chance."),
            T("shield_drill", "Shield Drill", "When a weapon fires, haste your Shield items for 0.5s."),
            T("armour_drill", "Armour Drill", "When a Physical weapon fires, haste your Armour and other Defensive items for 0.5s."),
            T("martial_law", "Martial Law", "While you have no Elemental or Nature items, each non-weapon item that fires charges a random weapon by 1s."),
            T("parry", "Parry", "When a weapon fires, gain 2 Block."),
            T("shield_breaker", "Shield Breaker", "Physical weapons deal double damage to Block."),
            T("dancing_blades", "Dancing Blades", "When a Slashing weapon fires, haste adjacent Slashing weapons for 0.5s."),

            T("shield_gain", "Bonus Shield Gain", "Defensive items give +2 Block."),
            T("thorns", "Thorns", "While you have Block, enemies take 3 damage each time they hit you."),
            T("bristling_guard", "Bristling Guard", "Weapons deal +1 damage for each Defensive item in your grid."),
            T("cleansing_guard", "Cleansing Guard", "When a Shield item triggers, remove 5 Poison and 5 Bleed from yourself."),
            T("warded_shield", "Warded Shield", "Elemental damage to your Block is halved, Burn included."),
            T("tempered_shield", "Tempered Shield", "Physical damage to your Block is halved."),
            T("concussive_guard", "Concussive Guard", "When a Shield item triggers, slow all enemy items for 0.5s."),
            T("shield_wall", "Shield Wall", "Defensive items next to another Defensive item give +50% Block."),

            T("crit_chance", "Crit Chance", "Weapons get +5% crit chance."),
            T("attack_speed_1", "Attack Speed", "Weapons charge 5% faster."),
            T("attack_speed_2", "Attack Speed", "Weapons charge 5% faster."),
            T("double_strike", "Double Strike", "Weapons have a 10% chance to fire twice."),
            T("weapon_damage", "Weapon Damage", "Weapons deal +1 damage."),
            T("crit_damage_1", "Crit Damage", "Weapons get +10% crit damage."),
            T("crit_damage_2", "Crit Damage", "Weapons get +10% crit damage."),
            T("stunning_crits", "Stunning Crits", "Weapon crits stun an enemy item for 1s."),
            T("more_hp_2", "More HP", "+15 Max HP."),
            T("grid_tile_1", "Extra Tile", "Adds 1 tile to your grid."),
            T("grid_tile_2", "Extra Tile", "Adds 1 tile to your grid."),
            T("grid_tile_3", "Extra Tile", "Adds 1 tile to your grid."),
            T("free_healing", "Free Healing", "The merchant's heal is free."),
            T("second_wind", "Second Wind", "Heal 10% more Max HP after each fight."),
            T("lifesteal", "Lifesteal", "Weapons heal 5% of the HP damage they deal."),
        };

        /// <summary>XP for a talent, rising the further out it is: three columns each at 1, 2 and 3, then 4 for the last.</summary>
        public static int CostAt(int column) => 1 + column / 3;

        private static TalentSlotDef S(string id, TalentBranch b, int column, string[] options, params string[] links) =>
            new TalentSlotDef { Id = id, Branch = b, Column = column, Cost = CostAt(column), Options = options, Links = links };
        private static TalentSlotDef Minor(string id, TalentBranch b, int column, string talent, params string[] links)
        {
            var s = S(id, b, column, O(talent), links);
            s.Minor = true;
            return s;
        }
        private static string[] O(params string[] ids) => ids;

        public const string Root = "root";

        /// <summary>
        /// The tree, as drawn: More HP leads to three branches of nine. Columns 3 and 7 are rolled per run and also link
        /// up and down to the branches beside them.
        /// </summary>
        public static readonly TalentSlotDef[] Slots =
        {
            S(Root, TalentBranch.Root, 0, O("more_hp"), "bows_1", "blades_1", "shields_1"),

            S("bows_1", TalentBranch.Bows, 1, O("quickdraw"), "bows_2"),
            Minor("bows_2", TalentBranch.Bows, 2, "crit_chance", "bows_3"),
            S("bows_3", TalentBranch.Bows, 3, O("eagle_eye", "heavy_draw", "steady_aim"), "bows_4", "blades_3"),
            Minor("bows_4", TalentBranch.Bows, 4, "grid_tile_1", "bows_5"),
            Minor("bows_5", TalentBranch.Bows, 5, "attack_speed_1", "bows_6"),
            Minor("bows_6", TalentBranch.Bows, 6, "attack_speed_2", "bows_7"),
            S("bows_7", TalentBranch.Bows, 7, O("pinning_shot", "volley", "covering_fire"), "bows_8", "blades_7"),
            S("bows_8", TalentBranch.Bows, 8, O("deadeye"), "bows_9"),
            Minor("bows_9", TalentBranch.Bows, 9, "double_strike"),

            S("blades_1", TalentBranch.Blades, 1, O("blade_damage"), "blades_2"),
            Minor("blades_2", TalentBranch.Blades, 2, "weapon_damage", "blades_3"),
            S("blades_3", TalentBranch.Blades, 3, O("keen_edge", "shield_drill", "armour_drill"), "blades_4", "shields_3"),
            Minor("blades_4", TalentBranch.Blades, 4, "grid_tile_2", "blades_5"),
            Minor("blades_5", TalentBranch.Blades, 5, "crit_damage_1", "blades_6"),
            Minor("blades_6", TalentBranch.Blades, 6, "crit_damage_2", "blades_7"),
            S("blades_7", TalentBranch.Blades, 7, O("martial_law", "parry", "shield_breaker"), "blades_8", "shields_7"),
            S("blades_8", TalentBranch.Blades, 8, O("dancing_blades"), "blades_9"),
            Minor("blades_9", TalentBranch.Blades, 9, "stunning_crits"),

            S("shields_1", TalentBranch.Shields, 1, O("shield_gain"), "shields_2"),
            Minor("shields_2", TalentBranch.Shields, 2, "more_hp_2", "shields_3"),
            S("shields_3", TalentBranch.Shields, 3, O("thorns", "bristling_guard", "cleansing_guard"), "shields_4"),
            Minor("shields_4", TalentBranch.Shields, 4, "grid_tile_3", "shields_5"),
            Minor("shields_5", TalentBranch.Shields, 5, "free_healing", "shields_6"),
            Minor("shields_6", TalentBranch.Shields, 6, "second_wind", "shields_7"),
            S("shields_7", TalentBranch.Shields, 7, O("warded_shield", "tempered_shield", "concussive_guard"), "shields_8"),
            S("shields_8", TalentBranch.Shields, 8, O("shield_wall"), "shields_9"),
            Minor("shields_9", TalentBranch.Shields, 9, "lifesteal"),
        };

        public static TalentDef Get(string id) => All.FirstOrDefault(t => t.Id == id);
        public static TalentSlotDef Slot(string id) => Slots.FirstOrDefault(s => s.Id == id);
        public static TalentSlotDef SlotOf(string talentId) => Slots.FirstOrDefault(s => s.Options.Contains(talentId));

        /// <summary>
        /// Talents that work against each other, so a run never offers both. Add a pair here to keep two rolled talents
        /// apart. Every roll must leave each slot an option, and a slot's only option can't be opposed (TalentTests checks both).
        /// </summary>
        public static readonly (string a, string b)[] Opposed =
        {
            ("steady_aim", "volley"), // exactly one Ranged weapon, against several side by side
        };

        public static bool AreOpposed(string x, string y) => Opposed.Any(p => (p.a == x && p.b == y) || (p.a == y && p.b == x));

        /// <summary>
        /// The talent each slot holds for a run, in slot order. Fixed by the run's seed. A pick opposed to one already
        /// made is drawn again from the slot's other options.
        /// </summary>
        public static List<string> Roll(uint seed)
        {
            var picked = new List<string>();
            foreach (var slot in Slots)
            {
                if (slot.Options.Length == 1) { picked.Add(slot.Options[0]); continue; }
                var rng = new Rng(Seeds.Derive(seed, "talent", slot.Id));
                var pick = rng.Pick(slot.Options.ToList());
                if (picked.Any(p => AreOpposed(p, pick)))
                    pick = rng.Pick(slot.Options.Where(o => !picked.Any(p => AreOpposed(p, o))).ToList());
                picked.Add(pick);
            }
            return picked;
        }

        public enum Failure { None, Unknown, Owned, Locked, Xp }

        /// <summary>Slots the owned talents have filled.</summary>
        private static HashSet<string> OwnedSlots(IEnumerable<string> owned) =>
            new HashSet<string>(owned.Select(id => SlotOf(id)?.Id).Where(id => id != null));

        /// <summary>A slot is open when it's the root or linked, in either direction, to an owned talent.</summary>
        public static bool IsOpen(string slotId, IEnumerable<string> owned)
        {
            if (slotId == Root) return true;
            var have = OwnedSlots(owned);
            var slot = Slot(slotId);
            return slot != null && (slot.Links.Any(have.Contains) || Slots.Any(s => have.Contains(s.Id) && s.Links.Contains(slotId)));
        }

        public static Failure CanLearn(string talentId, ICollection<string> offered, ICollection<string> owned, int xp)
        {
            var slot = SlotOf(talentId);
            if (slot == null || !offered.Contains(talentId)) return Failure.Unknown;
            if (owned.Contains(talentId)) return Failure.Owned;
            if (!IsOpen(slot.Id, owned)) return Failure.Locked;
            return xp < slot.Cost ? Failure.Xp : Failure.None;
        }

        public static TalentMods ForBattle(IEnumerable<string> owned)
        {
            var m = new TalentMods();
            foreach (var id in owned ?? Enumerable.Empty<string>())
                switch (id)
                {
                    case "more_hp": m.MaxHp += 15; break;
                    case "more_hp_2": m.MaxHp += 15; break;
                    case "quickdraw": m.RangedSpeedPct = 20; break;
                    case "eagle_eye": m.RangedCritPct = 20; break;
                    case "heavy_draw": m.RangedDamage = 3; break;
                    case "steady_aim": m.SteadyAimPct = 50; break;
                    case "pinning_shot": m.PinningSlowMs = 2000; break;
                    case "volley": m.VolleyChargeMs = 500; break;
                    case "covering_fire": m.CoveringFireBlock = 3; break;
                    case "deadeye": m.Deadeye = true; break;
                    case "blade_damage": m.BladeDamage = 2; break;
                    case "keen_edge": m.BladeCritPct = 20; break;
                    case "shield_drill": m.WeaponHastesShieldsMs = 500; break;
                    case "armour_drill": m.PhysicalHastesDefensiveMs = 500; break;
                    case "martial_law": m.MartialLawMs = 1000; break;
                    case "parry": m.WeaponBlock = 2; break;
                    case "shield_breaker": m.PhysicalBreaksBlock = true; break;
                    case "dancing_blades": m.DancingBladesMs = 500; break;
                    case "shield_gain": m.BlockGain = 2; break;
                    case "thorns": m.Thorns = 3; break;
                    case "bristling_guard": m.DamagePerDefensive = 1; break;
                    case "cleansing_guard": m.ShieldCleanse = 5; break;
                    case "warded_shield": m.HalfElementalToBlock = true; break;
                    case "tempered_shield": m.HalfPhysicalToBlock = true; break;
                    case "concussive_guard": m.ShieldSlowMs = 500; break;
                    case "shield_wall": m.ShieldWallPct = 50; break;
                    case "crit_chance": m.WeaponCritPct = 5; break;
                    case "attack_speed_1": case "attack_speed_2": m.WeaponSpeedPct += 5; break;
                    case "double_strike": m.DoubleStrikePct = 10; break;
                    case "weapon_damage": m.WeaponDamage = 1; break;
                    case "crit_damage_1": case "crit_damage_2": m.CritDamagePct += 10; break;
                    case "stunning_crits": m.CritStunMs = 1000; break;
                    case "grid_tile_1": case "grid_tile_2": case "grid_tile_3": m.GridTiles += 1; break;
                    case "free_healing": m.FreeMerchantHeal = true; break;
                    case "second_wind": m.PostWinHealPct = 10; break;
                    case "lifesteal": m.LifestealPct = 5; break;
                }
            return m;
        }

        /// <summary>
        /// Whether a talent does anything with this grid, and if not, what it's missing. Talents that only need the
        /// enemy to do something (Thorns, the halved Block damage) count as working.
        /// </summary>
        public static (bool active, string why) Status(string id, ItemGrid grid, DefLookup getDef)
        {
            var defs = (grid?.items ?? new List<PlacedItem>()).Select(p => getDef(p.defId)).Where(d => d != null).ToList();
            int ranged = defs.Count(d => d.DealsDamage && d.HasTag(Tag.Ranged)), blades = defs.Count(d => d.DealsDamage && d.HasTag(Tag.Slashing));
            bool Shields() => defs.Any(d => d.HasTag(Tag.Shield) && d.Cooldown > 0);
            (bool, string) Need(bool ok, string what) => (ok, ok ? null : what);
            switch (id)
            {
                case "quickdraw": case "eagle_eye": case "heavy_draw": case "covering_fire": case "pinning_shot": case "deadeye":
                    return Need(ranged > 0, "Needs a Ranged weapon.");
                case "steady_aim": return Need(ranged == 1, $"Needs exactly one Ranged weapon; you have {ranged}.");
                case "volley": return Need(ranged > 0 && defs.Count(d => d.HasTag(Tag.Ranged) && d.Cooldown > 0) > 1, "Needs two Ranged items next to each other.");
                case "blade_damage": case "keen_edge": return Need(blades > 0, "Needs a Slashing weapon.");
                case "dancing_blades": return Need(blades > 1, "Needs two Slashing weapons next to each other.");
                case "shield_drill": case "cleansing_guard": case "concussive_guard": return Need(Shields(), "Needs a Shield item.");
                case "armour_drill":
                    return Need(defs.Any(d => d.HasTag(Tag.Defensive) && d.Cooldown > 0) && defs.Any(d => d.DealsDamage && TagRules.IsPhysicalHit(d)),
                        "Needs a Physical weapon and a Defensive item with a cooldown.");
                case "martial_law":
                    if (defs.Any(TagRules.IsElementalHit)) return (false, "Off while you have an Elemental or Nature item.");
                    return Need(defs.Any(d => !d.DealsDamage && d.Cooldown > 0), "Needs a non-weapon item that fires.");
                case "shield_breaker": return Need(defs.Any(d => d.DealsDamage && TagRules.IsPhysicalHit(d)), "Needs a Physical weapon.");
                case "shield_gain": case "bristling_guard": return Need(defs.Any(d => d.HasTag(Tag.Defensive)), "Needs a Defensive item.");
                case "shield_wall": return Need(defs.Count(d => d.HasTag(Tag.Defensive)) > 1, "Needs two Defensive items next to each other.");
                case "crit_chance": case "attack_speed_1": case "attack_speed_2": case "weapon_damage": case "double_strike": case "lifesteal":
                case "crit_damage_1": case "crit_damage_2": case "stunning_crits":
                    return Need(defs.Any(d => d.DealsDamage), "Needs a weapon.");
                default: return (true, null);
            }
        }
    }
}

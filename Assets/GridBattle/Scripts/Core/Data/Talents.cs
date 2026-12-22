// The run's skill tree (design note 27): 13 slots, bought with XP earned from fights and lost when the run ends.
// The six middle slots each have three possible talents; one is picked at random when the run starts.
using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>Only for colour and layout; what opens what is set by <see cref="TalentSlotDef.Opens"/>.</summary>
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
        /// <summary>Slots this one's arrows point to. The vertical links between branches point both ways.</summary>
        public string[] Opens;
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
        };

        private static TalentSlotDef S(string id, TalentBranch b, int column, int cost, string[] options, params string[] opens) =>
            new TalentSlotDef { Id = id, Branch = b, Column = column, Cost = cost, Options = options, Opens = opens };
        private static string[] O(params string[] ids) => ids;

        public const string Root = "root";

        /// <summary>The tree, as drawn: More HP opens three branches; the two random columns also link up and down.</summary>
        public static readonly TalentSlotDef[] Slots =
        {
            S(Root, TalentBranch.Root, 0, 1, O("more_hp"), "bows_1", "blades_1", "shields_1"),

            S("bows_1", TalentBranch.Bows, 1, 1, O("quickdraw"), "bows_2"),
            S("bows_2", TalentBranch.Bows, 2, 2, O("eagle_eye", "heavy_draw", "steady_aim"), "bows_3", "blades_2"),
            S("bows_3", TalentBranch.Bows, 3, 2, O("pinning_shot", "volley", "covering_fire"), "bows_4", "blades_3"),
            S("bows_4", TalentBranch.Bows, 4, 3, O("deadeye")),

            S("blades_1", TalentBranch.Blades, 1, 1, O("blade_damage"), "blades_2"),
            S("blades_2", TalentBranch.Blades, 2, 2, O("keen_edge", "shield_drill", "armour_drill"), "blades_3", "bows_2", "shields_2"),
            S("blades_3", TalentBranch.Blades, 3, 2, O("martial_law", "parry", "shield_breaker"), "blades_4", "bows_3", "shields_3"),
            S("blades_4", TalentBranch.Blades, 4, 3, O("dancing_blades")),

            S("shields_1", TalentBranch.Shields, 1, 1, O("shield_gain"), "shields_2"),
            S("shields_2", TalentBranch.Shields, 2, 2, O("thorns", "bristling_guard", "cleansing_guard"), "shields_3", "blades_2"),
            S("shields_3", TalentBranch.Shields, 3, 2, O("warded_shield", "tempered_shield", "concussive_guard"), "shields_4", "blades_3"),
            S("shields_4", TalentBranch.Shields, 4, 3, O("shield_wall")),
        };

        public static TalentDef Get(string id) => All.FirstOrDefault(t => t.Id == id);
        public static TalentSlotDef Slot(string id) => Slots.FirstOrDefault(s => s.Id == id);
        public static TalentSlotDef SlotOf(string talentId) => Slots.FirstOrDefault(s => s.Options.Contains(talentId));

        /// <summary>The talent each slot holds for a run, in slot order. Fixed by the run's seed.</summary>
        public static List<string> Roll(uint seed) =>
            Slots.Select(s => s.Options.Length == 1 ? s.Options[0] : new Rng(Seeds.Derive(seed, "talent", s.Id)).Pick(s.Options.ToList())).ToList();

        public enum Failure { None, Unknown, Owned, Locked, Xp }

        /// <summary>Slots the owned talents have filled.</summary>
        private static HashSet<string> OwnedSlots(IEnumerable<string> owned) =>
            new HashSet<string>(owned.Select(id => SlotOf(id)?.Id).Where(id => id != null));

        /// <summary>A slot is open when it's the root or an owned talent's arrow points to it.</summary>
        public static bool IsOpen(string slotId, IEnumerable<string> owned)
        {
            if (slotId == Root) return true;
            var have = OwnedSlots(owned);
            return Slots.Any(s => have.Contains(s.Id) && s.Opens.Contains(slotId));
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
                    case "more_hp": m.MaxHp = 15; break;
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
                default: return (true, null);
            }
        }
    }
}

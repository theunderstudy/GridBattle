// Tag synergies (design note 23): bonuses that switch on while the grid holds enough items with a tag. An item
// counts once for each tag it lists; nothing is implied. Higher bonuses in a row add to the lower ones.
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    public sealed class SynergyDef
    {
        public string Id;
        public Tag Tag;
        /// <summary>Items with the tag needed (the chart's column, 1–6).</summary>
        public int Count;
        public string Text;
        /// <summary>Shown but does nothing yet (it needs a system the game doesn't have).</summary>
        public bool Inert;
    }

    /// <summary>One synergy against a grid: whether it's on, and the tag count it was checked against.</summary>
    public struct SynergyStatus
    {
        public SynergyDef Def;
        public int Have;
        public bool Active => Have >= Def.Count;
    }

    /// <summary>Every active synergy for one battle, resolved to numbers. "Weapon" = an item that deals damage.</summary>
    public sealed class SynergyMods
    {
        public bool HealReducesBleed, HealReducesPoison, ElementalTwice;
        public int NatureHeal, NaturePoison;
        public bool HalfFreeze;
        public int FireBurn;
        public int IceFreezeBlock, IceBreakFreezeMs;
        public int LightningSpeedPct, AllSpeedPct;
        public bool SulphurTriggersDemonic;
        public int MeleeBlock;
        public bool ShieldArmourShared;
        public int BlockPerShield;
        public bool ReflectBlocked;
        public int PhysicalReduction, ElementalReduction;
        public int PhysicalCritPct, RangedCritPct;
        public bool PhysicalTwice;
        public bool PiercingHalfPierce, PhysicalHalfPierce;
        public bool BluntPerSlow;
        public int PhysicalCritSlowMs;
        public int SlashingBleed;
        public bool PhysicalPerBleed;
        public int HolyFreezeMs;
        public bool DemonicDouble;
    }

    public static class Synergies
    {
        public const int MaxCount = 6;

        private static SynergyDef S(string id, Tag tag, int count, string text, bool inert = false) =>
            new SynergyDef { Id = id, Tag = tag, Count = count, Text = text, Inert = inert };

        /// <summary>The chart, in row order (TagRules.All) and then by count.</summary>
        public static readonly SynergyDef[] All =
        {
            S("elemental_2", Tag.Elemental, 2, "Healing reduces your Bleed."),
            S("elemental_4", Tag.Elemental, 4, "Healing reduces your Poison."),
            S("elemental_6", Tag.Elemental, 6, "Your Burn, Poison, Slow and Freeze are applied twice."),
            S("nature_2", Tag.Nature, 2, "Each time a Nature item triggers, heal 2."),
            S("nature_4", Tag.Nature, 4, "Each time an enemy weapon fires, that enemy gets 1 Poison."),
            S("fire_2", Tag.Fire, 2, "Freeze on your items lasts half as long."),
            S("fire_4", Tag.Fire, 4, "Fire items apply +2 Burn."),
            S("ice_2", Tag.Ice, 2, "Gain 2 Block each time you Freeze an enemy item."),
            S("ice_4", Tag.Ice, 4, "When your Block breaks, Freeze a random enemy item for 1s."),
            S("lightning_2", Tag.Lightning, 2, "Lightning items charge 15% faster."),
            S("lightning_4", Tag.Lightning, 4, "All your items charge 10% faster (Lightning items too)."),
            S("sulphur_3", Tag.Sulphur, 3, "Demonic weapons ignore Holy resistance. (No effect yet: there are no resistances.)", inert: true),
            S("sulphur_5", Tag.Sulphur, 5, "When a Sulphur item triggers, adjacent Demonic weapons fire too."),
            S("defensive_2", Tag.Defensive, 2, "Each time a melee weapon fires, gain 1 Block."),
            S("defensive_6", Tag.Defensive, 6, "Shield items count as Armour items for triggers, and Armour items as Shield items."),
            S("shield_2", Tag.Shield, 2, "Start each battle with 3 Block for each Shield item."),
            S("shield_4", Tag.Shield, 4, "When your Block stops an enemy hit, deal the blocked damage back."),
            S("armour_2", Tag.Armour, 2, "Take 2 less damage from Physical hits."),
            S("armour_4", Tag.Armour, 4, "Take 2 less damage from Elemental hits."),
            S("physical_2", Tag.Physical, 2, "Physical items get +10% crit chance."),
            S("physical_4", Tag.Physical, 4, "Physical items get another +10% crit chance (+20% in all)."),
            S("ranged_2", Tag.Ranged, 2, "Ranged weapons get +20% crit chance."),
            S("ranged_5", Tag.Ranged, 5, "Physical weapons fire twice."),
            S("piercing_2", Tag.Piercing, 2, "Half of Piercing damage ignores Block."),
            S("piercing_5", Tag.Piercing, 5, "Half of Physical damage ignores Block."),
            S("blunt_2", Tag.Blunt, 2, "Blunt weapons deal +1 damage per second of Slow on enemy items."),
            S("blunt_5", Tag.Blunt, 5, "Physical crits Slow a random enemy item for 1s."),
            S("slashing_2", Tag.Slashing, 2, "Slashing weapons apply 1 Bleed."),
            S("slashing_5", Tag.Slashing, 5, "Physical weapons deal +1 damage per 2 enemy Bleed."),
            S("holy_2", Tag.Holy, 2, "Each time a Holy item triggers, Freeze a random enemy item for 0.5s."),
            S("demonic_4", Tag.Demonic, 4, "Demonic items deal double damage."),
        };

        public static SynergyDef Get(string id) => All.FirstOrDefault(s => s.Id == id);

        /// <summary>Items per tag on the grid. Each item counts once for each tag it lists.</summary>
        public static Dictionary<Tag, int> Counts(ItemGrid grid, DefLookup getDef)
        {
            var counts = TagRules.All.ToDictionary(t => t, t => 0);
            foreach (var p in grid?.items ?? new List<PlacedItem>())
            {
                var d = getDef(p.defId);
                if (d?.Tags == null) continue;
                foreach (var t in d.Tags.Distinct())
                    if (counts.ContainsKey(t)) counts[t]++;
            }
            return counts;
        }

        public static List<SynergyStatus> Status(ItemGrid grid, DefLookup getDef)
        {
            var counts = Counts(grid, getDef);
            return All.Select(s => new SynergyStatus { Def = s, Have = counts[s.Tag] }).ToList();
        }

        public static List<SynergyDef> Active(ItemGrid grid, DefLookup getDef) =>
            Status(grid, getDef).Where(s => s.Active).Select(s => s.Def).ToList();

        public static SynergyMods ForBattle(ItemGrid grid, DefLookup getDef)
        {
            var m = new SynergyMods();
            foreach (var s in Active(grid, getDef))
            {
                switch (s.Id)
                {
                    case "elemental_2": m.HealReducesBleed = true; break;
                    case "elemental_4": m.HealReducesPoison = true; break;
                    case "elemental_6": m.ElementalTwice = true; break;
                    case "nature_2": m.NatureHeal = 2; break;
                    case "nature_4": m.NaturePoison = 1; break;
                    case "fire_2": m.HalfFreeze = true; break;
                    case "fire_4": m.FireBurn = 2; break;
                    case "ice_2": m.IceFreezeBlock = 2; break;
                    case "ice_4": m.IceBreakFreezeMs = 1000; break;
                    case "lightning_2": m.LightningSpeedPct = 15; break;
                    case "lightning_4": m.AllSpeedPct = 10; break;
                    case "sulphur_5": m.SulphurTriggersDemonic = true; break;
                    case "defensive_2": m.MeleeBlock = 1; break;
                    case "defensive_6": m.ShieldArmourShared = true; break;
                    case "shield_2": m.BlockPerShield = 3; break;
                    case "shield_4": m.ReflectBlocked = true; break;
                    case "armour_2": m.PhysicalReduction = 2; break;
                    case "armour_4": m.ElementalReduction = 2; break;
                    case "physical_2": m.PhysicalCritPct += 10; break;
                    case "physical_4": m.PhysicalCritPct += 10; break;
                    case "ranged_2": m.RangedCritPct = 20; break;
                    case "ranged_5": m.PhysicalTwice = true; break;
                    case "piercing_2": m.PiercingHalfPierce = true; break;
                    case "piercing_5": m.PhysicalHalfPierce = true; break;
                    case "blunt_2": m.BluntPerSlow = true; break;
                    case "blunt_5": m.PhysicalCritSlowMs = 1000; break;
                    case "slashing_2": m.SlashingBleed = 1; break;
                    case "slashing_5": m.PhysicalPerBleed = true; break;
                    case "holy_2": m.HolyFreezeMs = 500; break;
                    case "demonic_4": m.DemonicDouble = true; break;
                }
            }
            return m;
        }

        /// <summary>A weapon that isn't Ranged and has Physical, Blunt, Slashing or Piercing.</summary>
        public static bool IsMelee(ItemDef d) =>
            d.DealsDamage && !d.HasTag(Tag.Ranged) &&
            (d.HasTag(Tag.Physical) || d.HasTag(Tag.Blunt) || d.HasTag(Tag.Slashing) || d.HasTag(Tag.Piercing));

        /// <summary>Hits from items with Physical, Ranged, Blunt, Slashing or Piercing are Physical hits.</summary>
        public static bool IsPhysicalHit(ItemDef d) =>
            d.HasTag(Tag.Physical) || d.HasTag(Tag.Ranged) || d.HasTag(Tag.Blunt) || d.HasTag(Tag.Slashing) || d.HasTag(Tag.Piercing);

        /// <summary>Hits from items with Elemental, Fire, Ice, Lightning, Nature or Sulphur are Elemental hits.</summary>
        public static bool IsElementalHit(ItemDef d) =>
            d.HasTag(Tag.Elemental) || d.HasTag(Tag.Fire) || d.HasTag(Tag.Ice) || d.HasTag(Tag.Lightning) || d.HasTag(Tag.Nature) || d.HasTag(Tag.Sulphur);
    }
}

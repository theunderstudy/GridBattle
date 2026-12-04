using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>One-shot shop goods, used from the board screen between fights (not grid items).</summary>
    public sealed class ConsumableDef
    {
        public string Id;
        public string Name;
        public int Price;
        public string Description;
        /// <summary>HP healed now (0 = none).</summary>
        public int Heal;
        /// <summary>Buffs for the next fight (null = none).</summary>
        public FighterBuffs Buffs;
    }

    public static class Consumables
    {
        public static readonly ConsumableDef[] All =
        {
            new ConsumableDef { Id = "healing_draught", Name = "Healing Draught", Price = 4, Description = "Heal 30 HP now.", Heal = 30 },
            new ConsumableDef { Id = "whetting_oil", Name = "Whetting Oil", Price = 5, Description = "Next fight: Weapons deal +3 damage.",
                Buffs = new FighterBuffs { weaponDamage = 3 } },
            new ConsumableDef { Id = "iron_tonic", Name = "Iron Tonic", Price = 4, Description = "Next fight: start with 25 Shield.",
                Buffs = new FighterBuffs { startShield = 25 } },
            new ConsumableDef { Id = "quicksilver", Name = "Quicksilver", Price = 6, Description = "Next fight: all items charge 20% faster.",
                Buffs = new FighterBuffs { chargeSpeedPct = 20 } },
        };

        public static ConsumableDef Get(string id) =>
            All.FirstOrDefault(c => c.Id == id) ?? throw new ArgumentException($"Unknown consumable: {id}");

        public static FighterBuffs Merge(FighterBuffs a, FighterBuffs b) => new FighterBuffs
        {
            weaponDamage = (a?.weaponDamage ?? 0) + (b?.weaponDamage ?? 0),
            startShield = (a?.startShield ?? 0) + (b?.startShield ?? 0),
            chargeSpeedPct = (a?.chargeSpeedPct ?? 0) + (b?.chargeSpeedPct ?? 0),
        };

        public static string Describe(FighterBuffs b)
        {
            var parts = new List<string>();
            if (b.weaponDamage != 0) parts.Add($"+{b.weaponDamage} weapon dmg");
            if (b.startShield != 0) parts.Add($"{b.startShield} starting Shield");
            if (b.chargeSpeedPct != 0) parts.Add($"+{b.chargeSpeedPct}% charge speed");
            return string.Join(", ", parts);
        }
    }
}

namespace GridBattle
{
    public enum UpgradeId { Vigor, Purse, Bench, Recovery, Bounty, BroadShoulders }

    public sealed class UpgradeDef
    {
        public UpgradeId Id;
        public string Name;
        /// <summary>Describes one level.</summary>
        public string PerLevel;
        /// <summary>Cost of each level, in order. Length = max level.</summary>
        public int[] Costs;
    }

    /// <summary>The one playable character's starting gear (fits the starting 3×3 grid).</summary>
    public sealed class KitDef
    {
        public string Id;
        public string Name;
        public string Description;
        public PlacedItem[] Items;
    }

    /// <summary>
    /// A starting-gear slot on the landing screen. Each slot sits at a fixed spot in the 3×3 starting grid;
    /// options with a cost must be unlocked with Renown first. An empty id ("") means the slot is left empty.
    /// </summary>
    public sealed class GearSlotDef
    {
        public string Name;
        public int X, Y;
        /// <summary>Item ids; the first is the free default.</summary>
        public string[] Options;
        /// <summary>Renown to unlock each option (0 = free from the start).</summary>
        public int[] Costs;

        public int CostOf(string id)
        {
            int i = System.Array.IndexOf(Options, id);
            return i < 0 ? 0 : Costs[i];
        }
    }

    /// <summary>Between-run progression content: permanent upgrades and item unlocks. Costs are in Renown,
    /// earned at the end of every run (win or lose).</summary>
    public static class MetaData
    {
        public static readonly UpgradeDef[] Upgrades =
        {
            new UpgradeDef { Id = UpgradeId.Vigor, Name = "Vigor", PerLevel = "+10 Max HP", Costs = new[] { 10, 15, 20, 30, 40 } },
            new UpgradeDef { Id = UpgradeId.Purse, Name = "Coin Purse", PerLevel = "+4 starting gold", Costs = new[] { 8, 12, 18 } },
            new UpgradeDef { Id = UpgradeId.Bench, Name = "Pack Mule", PerLevel = "+1 bench column", Costs = new[] { 15, 30 } },
            new UpgradeDef { Id = UpgradeId.Recovery, Name = "Field Medic", PerLevel = "+5% heal after each win", Costs = new[] { 12, 25 } },
            new UpgradeDef { Id = UpgradeId.Bounty, Name = "Bounty Hunter", PerLevel = "+1 gold per win", Costs = new[] { 10, 20, 30 } },
            new UpgradeDef { Id = UpgradeId.BroadShoulders, Name = "Broad Shoulders", PerLevel = "Start runs with a 4×3 grid", Costs = new[] { 120 } },
        };

        public static UpgradeDef Upgrade(UpgradeId id)
        {
            foreach (var u in Upgrades) if (u.Id == id) return u;
            return null;
        }

        /// <summary>The Warrior: the only playable character.</summary>
        public static readonly KitDef Warrior = new KitDef
        {
            Id = "warrior",
            Name = "Warrior",
            Description = "A basic sword and shield. Steady and forgiving.",
            Items = new[] { new PlacedItem("iron_sword", 0, 0), new PlacedItem("buckler", 1, 0) },
        };

        /// <summary>
        /// Weapon (1×3 at the left), off-hand (up to 2×2), trinket (1×1). Only the basic sword and shield are free;
        /// everything else is bought with Renown on the landing screen. The trinket slot starts empty.
        /// </summary>
        public static readonly GearSlotDef[] GearSlots =
        {
            new GearSlotDef { Name = "Weapon", X = 0, Y = 0,
                Options = new[] { "iron_sword", "spear", "shortbow", "blood_blade" }, Costs = new[] { 0, 10, 10, 25 } },
            new GearSlotDef { Name = "Off-hand", X = 1, Y = 0,
                Options = new[] { "buckler", "wooden_shield", "spiked_shield", "aegis" }, Costs = new[] { 0, 8, 15, 30 } },
            new GearSlotDef { Name = "Trinket", X = 1, Y = 2,
                Options = new[] { "", "whetstone", "lucky_charm", "healing_potion", "iron_helm", "fire_bomb", "mend_ring" },
                Costs = new[] { 0, 6, 8, 8, 8, 12, 20 } },
        };

        /// <summary>Items that start locked out of the shop and the general loot table. Enemies may still drop them.</summary>
        public static readonly (string itemId, int cost)[] ItemUnlocks =
        {
            ("fire_bomb", 10),
            ("blood_blade", 15),
            ("spiked_shield", 15),
            ("war_totem", 15),
            ("mend_ring", 20),
            ("dragonbone_bow", 30),
            ("aegis", 30),
        };

        public const int RenownPerFight = 2;
        public const int RenownPerElite = 4;
        public const int RenownPerBoss = 10;
        public const int RenownVictory = 30;
    }
}

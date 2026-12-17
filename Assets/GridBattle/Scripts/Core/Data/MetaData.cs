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

    /// <summary>An item that starts locked: crafted from materials on the landing screen, then owned for good.</summary>
    public sealed class UnlockDef
    {
        public string ItemId;
        /// <summary>Materials to craft it, indexed by Material.</summary>
        public int[] Cost;
        /// <summary>Also kept out of shops and the general loot table until crafted (enemies may still drop it).</summary>
        public bool PoolLocked;

        public UnlockDef(string itemId, int[] cost, bool poolLocked = false)
        {
            ItemId = itemId;
            Cost = cost;
            PoolLocked = poolLocked;
        }
    }

    /// <summary>Between-run progression content: Renown upgrades, and items crafted from materials.</summary>
    public static class MetaData
    {
        public static readonly UpgradeDef[] Upgrades =
        {
            new UpgradeDef { Id = UpgradeId.Vigor, Name = "Vigor", PerLevel = "+10 Max HP", Costs = new[] { 7, 15, 20, 30, 40 } },
            new UpgradeDef { Id = UpgradeId.Purse, Name = "Coin Purse", PerLevel = "+4 starting gold", Costs = new[] { 5, 12, 18 } },
            new UpgradeDef { Id = UpgradeId.Bench, Name = "Pack Mule", PerLevel = "+1 bench column", Costs = new[] { 12, 30 } },
            new UpgradeDef { Id = UpgradeId.Recovery, Name = "Field Medic", PerLevel = "+5% heal after each win", Costs = new[] { 9, 25 } },
            new UpgradeDef { Id = UpgradeId.Bounty, Name = "Bounty Hunter", PerLevel = "+1 gold per win", Costs = new[] { 7, 20, 30 } },
            new UpgradeDef { Id = UpgradeId.BroadShoulders, Name = "Broad Shoulders", PerLevel = "Start runs with a 4×3 grid", Costs = new[] { 117 } },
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

        /// <summary>Owned from the start.</summary>
        public static readonly string[] FreeItems = { "iron_sword", "buckler" };

        /// <summary>A new profile's starting grid: the basic sword and shield.</summary>
        public static readonly PlacedItem[] DefaultStartGrid = { new PlacedItem("iron_sword", 0, 0), new PlacedItem("buckler", 1, 0) };

        /// <summary>The landing-screen backpack: owned items not in the starting grid.</summary>
        public const int BackpackWidth = 6, BackpackHeight = 6;

        /// <summary>
        /// Everything that can be crafted on the landing screen, in workshop order. Crafted items go in the backpack
        /// and can be dragged into the starting grid. Empty for now: the Warrior starts with only the basic sword and
        /// shield, whose upgrade trees come later. Tests swap in their own list with <see cref="LoadUnlocks"/>.
        /// </summary>
        public static UnlockDef[] Unlocks { get; private set; } = DefaultUnlocks();

        private static UnlockDef[] DefaultUnlocks() => new UnlockDef[0];

        public static void LoadUnlocks(UnlockDef[] unlocks) => Unlocks = unlocks ?? new UnlockDef[0];
        public static void ResetUnlocks() => Unlocks = DefaultUnlocks();

        public static UnlockDef Unlock(string itemId)
        {
            foreach (var u in Unlocks) if (u.ItemId == itemId) return u;
            return null;
        }

        /// <summary>
        /// Materials to raise an owned weapon to level 2, then level 3 (ItemLevels.MaxLevel). The run then starts
        /// with the weapon at that level. Index 0 is the cost of level 2.
        /// </summary>
        public static readonly int[][] GearUpgradeCosts = { Materials.Of(2, 2, 1), Materials.Of(3, 3, 2, 1) };

        /// <summary>Renown each weapon upgrade costs on top of its materials (same order as GearUpgradeCosts).</summary>
        public static readonly int[] GearUpgradeRenown = { 5, 12 };

        public const int RenownPerFight = 1;
        public const int RenownPerElite = 2;
        public const int RenownPerBoss = 5;
        public const int RenownVictory = 15;
    }
}

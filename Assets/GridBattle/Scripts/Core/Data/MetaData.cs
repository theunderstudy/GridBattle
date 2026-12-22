using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>The one playable character's starting gear (fits the starting 3×3 grid).</summary>
    public sealed class KitDef
    {
        public string Id;
        public string Name;
        public string Description;
        public PlacedItem[] Items;
    }

    public enum UnlockKind { GridCell, StartWeapon, StartItem, BonusXp, PowerItem, BenchRow, BenchColumn, LootReroll }

    /// <summary>Something Renown buys at camp. Every unlock costs <see cref="MetaData.UnlockCost"/>, in any order.</summary>
    public sealed class UnlockDef
    {
        public string Id;
        public UnlockKind Kind;
        public string Name;
        public string Text;
        /// <summary>The item it unlocks (starting gear and power items).</summary>
        public string ItemId;
        /// <summary>How many times it can be bought.</summary>
        public int Max = 1;
    }

    /// <summary>Between-run progression content: the Pilgrim, the camp layout and what Renown unlocks (design note 27).</summary>
    public static class MetaData
    {
        /// <summary>The Pilgrim: the only playable character. Dante's kit for the descent.</summary>
        public static readonly KitDef Pilgrim = new KitDef
        {
            Id = "pilgrim",
            Name = "Pilgrim",
            Description = "One weapon and one shield or trinket. Steady and forgiving.",
            Items = new[] { new PlacedItem("pilgrims_staff", 0, 0), new PlacedItem("pilgrims_buckler", 1, 0) },
        };

        /// <summary>Owned from the start.</summary>
        public static readonly string[] FreeItems = { "pilgrims_staff", "pilgrims_buckler", "rags" };

        /// <summary>A new profile's starting grid: the Pilgrim's kit.</summary>
        public static readonly PlacedItem[] DefaultStartGrid = Pilgrim.Items;

        /// <summary>The landing-screen backpack: owned items not in the starting grid.</summary>
        public const int BackpackWidth = 6, BackpackHeight = 6;

        // ---- Renown ----

        /// <summary>The one price every unlock has.</summary>
        public const int UnlockCost = 10;
        /// <summary>Renown for each fight won, extra for each elite, and extra for beating Lucifer (times the adventure's multiplier).</summary>
        public const int RenownPerFight = 1, RenownPerElite = 1, RenownForWin = 5;
        /// <summary>Chance of 1 bonus XP per fight once Quick Study is unlocked.</summary>
        public const int BonusXpPct = 30;
        public const string GridCell = "grid_cell", QuickStudy = "quick_study",
            BenchRow = "bench_row", BenchColumn = "bench_column", LootReroll = "loot_reroll";

        private static UnlockDef Gear(UnlockKind kind, string item) => new UnlockDef { Id = "start_" + item, Kind = kind, ItemId = item };
        private static UnlockDef Power(string item) => new UnlockDef { Id = "power_" + item, Kind = UnlockKind.PowerItem, ItemId = item };

        public static readonly UnlockDef[] Unlocks =
        {
            new UnlockDef { Id = GridCell, Kind = UnlockKind.GridCell, Name = "Grid slot", Max = 3,
                Text = "Opens one more cell of a 4th column in your starting grid, from the top down." },
            new UnlockDef { Id = QuickStudy, Kind = UnlockKind.BonusXp, Name = "Quick Study",
                Text = "Each fight you win has a 30% chance to give 1 bonus XP." },
            new UnlockDef { Id = BenchRow, Kind = UnlockKind.BenchRow, Name = "Deeper bench",
                Text = "One more row of bench space on every run." },
            new UnlockDef { Id = BenchColumn, Kind = UnlockKind.BenchColumn, Name = "Wider bench",
                Text = "One more column of bench space on every run." },
            new UnlockDef { Id = LootReroll, Kind = UnlockKind.LootReroll, Name = "Reward reroll", Max = 3,
                Text = "Swap a fight's rewards for new ones, one more time. Rest sites refill your rerolls." },

            Gear(UnlockKind.StartWeapon, "legion_gladius"),
            Gear(UnlockKind.StartWeapon, "hunters_bow"),
            Gear(UnlockKind.StartWeapon, "thorn_of_the_dark_wood"),
            Gear(UnlockKind.StartWeapon, "tomb_brand"),
            Gear(UnlockKind.StartItem, "roman_scutum"),
            Gear(UnlockKind.StartItem, "centurion_helm"),
            Gear(UnlockKind.StartItem, "hunters_quiver"),
            Gear(UnlockKind.StartItem, "whetstone"),
            Gear(UnlockKind.StartItem, "virgils_laurel"),

            Power("lucias_light"),
            Power("beatrices_veil"),
            Power("medusas_gaze"),
            Power("furys_lash"),
            Power("capaneus_blade"),
            Power("breath_of_lucifer"),
            Power("crown_of_three_faces"),
            Power("ray_of_the_empyrean"),
        };

        public static UnlockDef Unlock(string id) => Unlocks.FirstOrDefault(u => u.Id == id);
    }
}

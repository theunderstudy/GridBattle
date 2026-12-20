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

    /// <summary>Between-run progression content: the Pilgrim and the camp layout.</summary>
    public static class MetaData
    {
        /// <summary>The Pilgrim: the only playable character. Dante's kit for the descent.</summary>
        public static readonly KitDef Pilgrim = new KitDef
        {
            Id = "pilgrim",
            Name = "Pilgrim",
            Description = "A Pilgrim's Staff and Buckler, with Virgil's Laurel to lean on. Steady and forgiving.",
            Items = new[] { new PlacedItem("pilgrims_staff", 0, 0), new PlacedItem("pilgrims_buckler", 1, 0), new PlacedItem("virgils_laurel", 1, 2) },
        };

        /// <summary>Owned from the start.</summary>
        public static readonly string[] FreeItems = { "pilgrims_staff", "pilgrims_buckler", "virgils_laurel" };

        /// <summary>A new profile's starting grid: the Pilgrim's kit.</summary>
        public static readonly PlacedItem[] DefaultStartGrid =
            { new PlacedItem("pilgrims_staff", 0, 0), new PlacedItem("pilgrims_buckler", 1, 0), new PlacedItem("virgils_laurel", 1, 2) };

        /// <summary>The landing-screen backpack: owned items not in the starting grid.</summary>
        public const int BackpackWidth = 6, BackpackHeight = 6;

    }
}

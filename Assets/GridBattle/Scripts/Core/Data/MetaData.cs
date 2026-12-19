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

    /// <summary>Between-run progression content: the Warrior and the camp layout.</summary>
    public static class MetaData
    {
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

    }
}

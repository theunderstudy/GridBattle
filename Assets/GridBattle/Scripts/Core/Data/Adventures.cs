using System;
using System.Linq;

namespace GridBattle
{
    /// <summary>A destination picked on the landing screen. Each one is a map with its own enemies; only the Inferno is built so far.</summary>
    public sealed class AdventureDef
    {
        public string Id;
        public string Name;
        public string Description;
        /// <summary>One name per act, shown on the map.</summary>
        public string[] ActNames;
    }

    public static class Adventures
    {
        public const string Inferno = "inferno";

        public static readonly AdventureDef[] All =
        {
            new AdventureDef
            {
                Id = Inferno,
                Name = "The Inferno",
                Description = "Lost in the dark wood, you follow Virgil down through the nine circles of Hell. Lucifer waits in the ice at the bottom.",
                ActNames = new[] { "The Inferno" },
            },
        };

        public static AdventureDef Get(string id) =>
            All.FirstOrDefault(a => a.Id == id) ?? All[0];

        public static string ActName(string adventureId, int act)
        {
            var names = Get(adventureId).ActNames;
            return act >= 1 && act <= names.Length ? names[act - 1] : "";
        }
    }
}

using System;
using System.Linq;

namespace GridBattle
{
    /// <summary>A destination picked on the landing screen. Each one is a three-act map with its own enemies.</summary>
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
        public const string Forest = "forest";

        public static readonly AdventureDef[] All =
        {
            new AdventureDef
            {
                Id = Forest,
                Name = "The Forest",
                Description = "Wolves, old trees and stranger things live under the canopy. Fight your way to the Heartwood.",
                ActNames = new[] { "Forest Edge", "Deep Woods", "Heartwood" },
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

using System;
using System.Linq;

namespace GridBattle
{
    /// <summary>A destination picked on the landing screen. Act 2 is the same descent with stronger enemies, unlocked by beating Act 1.</summary>
    public sealed class AdventureDef
    {
        public string Id;
        public string Name;
        public string Description;
        /// <summary>One name per act, shown on the map.</summary>
        public string[] ActNames;
        /// <summary>
        /// + % on every enemy's HP (fixed HP included) and on every hit they land, on top of the usual scaling. It grows
        /// evenly from the first step to the last.
        /// </summary>
        public int EnemyPctFirst, EnemyPctLast;
        /// <summary>Renown earned is multiplied by this.</summary>
        public int RenownMultiplier = 1;
        /// <summary>The adventure that must be beaten first; empty = open from the start.</summary>
        public string UnlockedBy = "";
    }

    public static class Adventures
    {
        public const string Inferno = "inferno", InfernoAct2 = "inferno_2";

        public static readonly AdventureDef[] All =
        {
            new AdventureDef
            {
                Id = Inferno,
                Name = "The Inferno",
                Description = "Lost in the dark wood, you follow Virgil down through the nine circles of Hell. Lucifer waits in the ice at the bottom.",
                ActNames = new[] { "Act 1" },
            },
            new AdventureDef
            {
                Id = InfernoAct2,
                Name = "The Inferno, Again",
                Description = "The same descent, twice as hard: every enemy has more HP and hits harder, and it gets worse the deeper you go. Pays double Renown.",
                ActNames = new[] { "Act 2" },
                // HP and damage multiply: +5% to both is a fight 1.1 times as hard, +40% (halfway down) 2 times, +75% (Lucifer) 3 times; twice as hard on average.
                EnemyPctFirst = 5, EnemyPctLast = 75, RenownMultiplier = 2,
                UnlockedBy = Inferno,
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

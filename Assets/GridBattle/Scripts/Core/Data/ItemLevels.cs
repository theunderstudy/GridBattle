using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>
    /// Item levels. Two copies of the same item at the same level merge into one of the next level, which has
    /// double the previous level's numbers (damage, shield, heal, burn, poison, durations, percentages, Max HP)
    /// and is worth double. Cooldown, size and tags never change.
    /// </summary>
    public static class ItemLevels
    {
        public const int MaxLevel = 3;

        public static int Clamp(int level) => Math.Max(1, Math.Min(MaxLevel, level));

        /// <summary>2^(level-1): 1, 2, 4.</summary>
        public static int Multiplier(int level) => 1 << (Clamp(level) - 1);

        private static readonly Dictionary<(string, int), ItemDef> Cache = new Dictionary<(string, int), ItemDef>();

        internal static void ClearCache() { lock (Cache) Cache.Clear(); }

        /// <summary>The definition with this level's numbers. Level 1 returns the base definition itself.</summary>
        public static ItemDef ForLevel(ItemDef def, int level)
        {
            level = Clamp(level);
            if (level == 1) return def;
            lock (Cache)
            {
                if (Cache.TryGetValue((def.Id, level), out var cached)) return cached;
                int m = Multiplier(level);
                var scaled = new ItemDef
                {
                    Id = def.Id,
                    Name = def.Name,
                    W = def.W,
                    H = def.H,
                    Tags = def.Tags,
                    Rarity = def.Rarity,
                    Cooldown = def.Cooldown,
                    Effects = def.Effects.Select(e => new Effect
                    {
                        Trigger = e.Trigger,
                        Action = Scale(e.Action, m),
                        Target = e.Target,
                        TargetTag = e.TargetTag,
                        TargetTag2 = e.TargetTag2,
                        AdjacentTag = e.AdjacentTag,
                        ExcludeTag = e.ExcludeTag,
                        TriggerTag = e.TriggerTag,
                        TriggerTag2 = e.TriggerTag2,
                        Threshold = e.Threshold,
                        OnlyWeapons = e.OnlyWeapons,
                    }).ToArray(),
                    UsesPerBattle = def.UsesPerBattle,
                    Consumable = def.Consumable,
                    Price = def.Price * m,
                    MinAct = def.MinAct,
                    MinCircle = def.MinCircle,
                    Exclusive = def.Exclusive,
                    ShopCircle = def.ShopCircle,
                    // The base text quotes level-1 numbers; the UI lists the scaled effects instead.
                    Description = "",
                };
                Cache[(def.Id, level)] = scaled;
                return scaled;
            }
        }

        public static ItemDef ForItem(PlacedItem p, DefLookup getDef) => ForLevel(getDef(p.defId), p.Level);

        private static GameAction Scale(GameAction a, int m) => a == null ? null : new GameAction
        {
            Type = a.Type,
            Amount = a.Amount * m,
            Ms = a.Ms * m,
            Pct = a.Pct * m,
            Pierce = a.Pierce,
            Granted = Scale(a.Granted, m),
            GrantedTarget = a.GrantedTarget,
        };
    }
}

// Between-run progression: Renown, permanent upgrades and item unlocks.
// Pure functions over a serialisable MetaState, like Run.
using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    [Serializable]
    public class UpgradeLevel
    {
        public UpgradeId id;
        public int level;
    }

    [Serializable]
    public class MetaStats
    {
        public int runs, wins, bestAct, totalRenown;
    }

    [Serializable]
    public class MetaState
    {
        public int version;
        public int renown;
        public List<UpgradeLevel> upgrades = new List<UpgradeLevel>();
        /// <summary>Unlocked item ids (from MetaData.ItemUnlocks).</summary>
        public List<string> items = new List<string>();
        public MetaStats stats = new MetaStats();

        public MetaState Clone() => new MetaState
        {
            version = version,
            renown = renown,
            upgrades = upgrades.Select(u => new UpgradeLevel { id = u.id, level = u.level }).ToList(),
            items = items.ToList(),
            stats = new MetaStats { runs = stats.runs, wins = stats.wins, bestAct = stats.bestAct, totalRenown = stats.totalRenown },
        };
    }

    public enum MetaFailure { None, Renown, Maxed, Owned, Locked }

    public static class Meta
    {
        public const int Version = 2;

        public static MetaState New() => new MetaState { version = Version };

        public static int Level(MetaState meta, UpgradeId id) => meta.upgrades.FirstOrDefault(u => u.id == id)?.level ?? 0;

        /// <summary>Cost of the next level, or null when maxed.</summary>
        public static int? NextUpgradeCost(MetaState meta, UpgradeId id)
        {
            var def = MetaData.Upgrade(id);
            int lv = Level(meta, id);
            return lv < def.Costs.Length ? def.Costs[lv] : (int?)null;
        }

        public static (MetaState meta, MetaFailure error) BuyUpgrade(MetaState meta, UpgradeId id)
        {
            var cost = NextUpgradeCost(meta, id);
            if (cost == null) return (meta, MetaFailure.Maxed);
            if (meta.renown < cost.Value) return (meta, MetaFailure.Renown);
            var next = meta.Clone();
            next.renown -= cost.Value;
            var entry = next.upgrades.FirstOrDefault(u => u.id == id);
            if (entry == null) next.upgrades.Add(new UpgradeLevel { id = id, level = 1 });
            else entry.level++;
            return (next, MetaFailure.None);
        }

        public static (MetaState meta, MetaFailure error) UnlockItem(MetaState meta, string itemId)
        {
            var entry = MetaData.ItemUnlocks.FirstOrDefault(u => u.itemId == itemId);
            if (entry.itemId == null) return (meta, MetaFailure.Locked);
            if (meta.items.Contains(itemId)) return (meta, MetaFailure.Owned);
            if (meta.renown < entry.cost) return (meta, MetaFailure.Renown);
            var next = meta.Clone();
            next.renown -= entry.cost;
            next.items.Add(itemId);
            return (next, MetaFailure.None);
        }

        /// <summary>Item ids available in the shop / general loot table for this profile.</summary>
        public static List<string> ItemPool(MetaState meta, IEnumerable<ItemDef> all)
        {
            var locked = new HashSet<string>(MetaData.ItemUnlocks.Select(u => u.itemId).Where(id => !meta.items.Contains(id)));
            return all.Where(d => !locked.Contains(d.Id)).Select(d => d.Id).ToList();
        }

        /// <summary>Everything a new run takes from the profile. Captured at run start; meta changes never affect a live run.</summary>
        public static RunSetup RunSetup(MetaState meta, IEnumerable<ItemDef> all) => new RunSetup
        {
            Kit = MetaData.Warrior.Items,
            BaseMaxHp = Run.BaseMaxHp + 10 * Level(meta, UpgradeId.Vigor),
            StartGold = Run.StartGold + 4 * Level(meta, UpgradeId.Purse),
            BenchWidth = Run.BenchWidth + Level(meta, UpgradeId.Bench),
            GridWidth = 3 + Level(meta, UpgradeId.BroadShoulders),
            PostWinHeal = Math.Round((Run.PostWinHeal + 0.05 * Level(meta, UpgradeId.Recovery)) * 100) / 100,
            GoldPerWinBonus = Level(meta, UpgradeId.Bounty),
            ItemPool = ItemPool(meta, all),
        };

        public static int RenownForRun(RunState run)
        {
            var s = run.stats;
            return s.fightsWon * MetaData.RenownPerFight
                   + s.elitesWon * MetaData.RenownPerElite
                   + s.bossesWon * MetaData.RenownPerBoss
                   + (run.phase == RunPhase.Won ? MetaData.RenownVictory : 0);
        }

        /// <summary>Pay out a finished run exactly once. Calling it again on a settled run changes nothing.</summary>
        public static (MetaState meta, RunState run) SettleRun(MetaState meta, RunState run)
        {
            if (run.settled || !Run.IsOver(run)) return (meta, run);
            int earned = RenownForRun(run);
            var r = run.Clone();
            r.settled = true;
            r.renownEarned = earned;
            var m = meta.Clone();
            m.renown += earned;
            m.stats.runs++;
            if (run.phase == RunPhase.Won) m.stats.wins++;
            m.stats.bestAct = Math.Max(m.stats.bestAct, run.act);
            m.stats.totalRenown += earned;
            return (m, r);
        }
    }
}

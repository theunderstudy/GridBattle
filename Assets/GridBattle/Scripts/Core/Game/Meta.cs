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
        /// <summary>Chosen starting item per MetaData.GearSlots entry; missing or invalid entries use the slot default.</summary>
        public List<string> gear = new List<string>();
        /// <summary>Gear options bought with Renown (MetaData.GearSlots).</summary>
        public List<string> gearUnlocks = new List<string>();

        public MetaState Clone() => new MetaState
        {
            version = version,
            renown = renown,
            upgrades = upgrades.Select(u => new UpgradeLevel { id = u.id, level = u.level }).ToList(),
            items = items.ToList(),
            gear = (gear ?? new List<string>()).ToList(),
            gearUnlocks = (gearUnlocks ?? new List<string>()).ToList(),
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

        /// <summary>A gear option is usable if it's free or the profile has bought it.</summary>
        public static bool GearAvailable(MetaState meta, int slot, string itemId) =>
            MetaData.GearSlots[slot].CostOf(itemId) == 0 || (meta.gearUnlocks?.Contains(itemId) ?? false);

        public static (MetaState meta, MetaFailure error) UnlockGear(MetaState meta, int slot, string itemId)
        {
            if (slot < 0 || slot >= MetaData.GearSlots.Length || !MetaData.GearSlots[slot].Options.Contains(itemId)) return (meta, MetaFailure.Locked);
            if (GearAvailable(meta, slot, itemId)) return (meta, MetaFailure.Owned);
            int cost = MetaData.GearSlots[slot].CostOf(itemId);
            if (meta.renown < cost) return (meta, MetaFailure.Renown);
            var next = meta.Clone();
            next.renown -= cost;
            next.gearUnlocks.Add(itemId);
            return SelectGear(next, slot, itemId);
        }

        public static string Gear(MetaState meta, int slot)
        {
            var def = MetaData.GearSlots[slot];
            string pick = meta.gear != null && slot < meta.gear.Count ? meta.gear[slot] : null;
            return pick != null && def.Options.Contains(pick) && GearAvailable(meta, slot, pick) ? pick : def.Options[0];
        }

        public static (MetaState meta, MetaFailure error) SelectGear(MetaState meta, int slot, string itemId)
        {
            if (slot < 0 || slot >= MetaData.GearSlots.Length || !MetaData.GearSlots[slot].Options.Contains(itemId)) return (meta, MetaFailure.Locked);
            if (!GearAvailable(meta, slot, itemId)) return (meta, MetaFailure.Locked);
            var next = meta.Clone();
            while (next.gear.Count < MetaData.GearSlots.Length) next.gear.Add(null);
            next.gear[slot] = itemId;
            return (next, MetaFailure.None);
        }

        /// <summary>The starting grid built from the chosen gear.</summary>
        public static PlacedItem[] Kit(MetaState meta) =>
            MetaData.GearSlots.Select((s, i) => new PlacedItem(Gear(meta, i), s.X, s.Y)).Where(p => !string.IsNullOrEmpty(p.defId)).ToArray();

        /// <summary>Item ids available in the shop / general loot table for this profile.</summary>
        public static List<string> ItemPool(MetaState meta, IEnumerable<ItemDef> all)
        {
            var locked = new HashSet<string>(MetaData.ItemUnlocks.Select(u => u.itemId).Where(id => !meta.items.Contains(id)));
            return all.Where(d => !locked.Contains(d.Id)).Select(d => d.Id).ToList();
        }

        /// <summary>Everything a new run takes from the profile. Captured at run start; meta changes never affect a live run.</summary>
        public static RunSetup RunSetup(MetaState meta, IEnumerable<ItemDef> all, string adventure = null) => new RunSetup
        {
            Kit = Kit(meta),
            Adventure = adventure ?? Adventures.Forest,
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

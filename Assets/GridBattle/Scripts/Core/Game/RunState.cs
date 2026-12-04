using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    public enum NodeType { Fight, Elite, Boss, Rest, Shop }

    public enum RunPhase { Map, Grow, Loot, Shop, Dead, Won }

    [Serializable]
    public class MapNode
    {
        public string id;
        public NodeType type;
        /// <summary>Empty for rest/shop nodes.</summary>
        public string enemyId = "";

        public bool HasEnemy => !string.IsNullOrEmpty(enemyId);
        public MapNode Clone() => new MapNode { id = id, type = type, enemyId = enemyId };
    }

    [Serializable]
    public class MapStep
    {
        public List<MapNode> choices = new List<MapNode>();
        public MapStep Clone() => new MapStep { choices = choices.Select(c => c.Clone()).ToList() };
    }

    [Serializable]
    public class RunStats
    {
        public int fightsWon, elitesWon, bossesWon, rests, goldEarned;
        public RunStats Clone() => (RunStats)MemberwiseClone();
    }

    [Serializable]
    public class ShopItem
    {
        public string defId;
        public int price;
        public bool sold;
        public ShopItem Clone() => (ShopItem)MemberwiseClone();
    }

    [Serializable]
    public class ShopConsumable
    {
        public string id;
        public int price;
        public bool sold;
        public ShopConsumable Clone() => (ShopConsumable)MemberwiseClone();
    }

    [Serializable]
    public class ShopState
    {
        public string nodeId;
        public List<ShopItem> items = new List<ShopItem>();
        public List<ShopConsumable> consumables = new List<ShopConsumable>();
        public int rerolls;
        public bool healUsed;

        public ShopState Clone() => new ShopState
        {
            nodeId = nodeId,
            items = items.Select(i => i.Clone()).ToList(),
            consumables = consumables.Select(c => c.Clone()).ToList(),
            rerolls = rerolls,
            healUsed = healUsed,
        };
    }

    [Serializable]
    public class RunMods
    {
        /// <summary>Fraction of max HP healed after each win.</summary>
        public double postWinHeal;
        /// <summary>Extra gold per win.</summary>
        public int goldPerWinBonus;
        public RunMods Clone() => (RunMods)MemberwiseClone();
    }

    /// <summary>A whole run. Serialisable with JsonUtility, so "no value" is an empty list/string rather than null.</summary>
    [Serializable]
    public class RunState
    {
        public int version;
        public uint seed;
        public int act;  // 1-based
        public int step; // 0-based within act
        public int hp;
        public int baseMaxHp;
        public BoardState board;
        /// <summary>All steps of all acts, flattened: index = (act - 1) * StepsPerAct + step.</summary>
        public List<MapStep> map = new List<MapStep>();
        public RunPhase phase;
        /// <summary>Offers while phase is Loot or Grow; empty otherwise.</summary>
        public List<LootOffer> loot = new List<LootOffer>();
        public int gold;
        /// <summary>Only meaningful while phase is Shop.</summary>
        public ShopState shop;
        /// <summary>Consumable ids held (max MaxConsumables).</summary>
        public List<string> consumables = new List<string>();
        /// <summary>Buffs queued for the next fight (from consumables).</summary>
        public FighterBuffs buffs = new FighterBuffs();
        public RunStats stats = new RunStats();
        /// <summary>Name of the enemy that ended the run.</summary>
        public string killedBy = "";
        public RunMods mods = new RunMods();
        /// <summary>Item ids allowed in this run's shop and general loot table (empty = every item).</summary>
        public List<string> itemPool = new List<string>();
        /// <summary>Set once the run's Renown has been paid out to the profile.</summary>
        public bool settled;
        public int renownEarned;

        public bool HasShop => phase == RunPhase.Shop && shop != null && shop.items != null && !string.IsNullOrEmpty(shop.nodeId);

        public RunState Clone() => new RunState
        {
            version = version,
            seed = seed,
            act = act,
            step = step,
            hp = hp,
            baseMaxHp = baseMaxHp,
            board = board.Clone(),
            map = map.Select(s => s.Clone()).ToList(),
            phase = phase,
            loot = loot.Select(l => l.Clone()).ToList(),
            gold = gold,
            shop = shop?.Clone(),
            consumables = consumables.ToList(),
            buffs = buffs.Clone(),
            stats = stats.Clone(),
            killedBy = killedBy,
            mods = mods.Clone(),
            itemPool = itemPool.ToList(),
            settled = settled,
            renownEarned = renownEarned,
        };
    }

    /// <summary>What a new run takes from the between-run profile.</summary>
    public sealed class RunSetup
    {
        public PlacedItem[] Kit;
        public int BaseMaxHp;
        public int StartGold;
        public int BenchWidth;
        public int GridWidth;
        public double PostWinHeal;
        public int GoldPerWinBonus;
        /// <summary>Null = every item.</summary>
        public List<string> ItemPool;
    }
}

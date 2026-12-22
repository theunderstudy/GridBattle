using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    public enum NodeType { Fight, Elite, Boss, Rest, Shop }

    /// <summary>Grow is no longer entered (growth is automatic); kept so saved phase numbers still line up.</summary>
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
    public class ShopState
    {
        public string nodeId;
        public List<ShopItem> items = new List<ShopItem>();
        /// <summary>Unused: shop rerolls were removed. Kept so older saves still load.</summary>
        public int rerolls;
        public bool healUsed;

        public ShopState Clone() => new ShopState
        {
            nodeId = nodeId,
            items = items.Select(i => i.Clone()).ToList(),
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
        /// <summary>Chance (0..100) of 1 bonus XP from each fight.</summary>
        public int bonusXpPct;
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
        /// <summary>Index of the node taken on the previous map step (-1 = none yet). Limits which nodes are reachable now.</summary>
        public int lastChoice = -1;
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
        public RunStats stats = new RunStats();
        /// <summary>Name of the enemy that ended the run.</summary>
        public string killedBy = "";
        public RunMods mods = new RunMods();
        /// <summary>Which adventure this run is on (Adventures.All).</summary>
        public string adventure = Adventures.Inferno;
        /// <summary>Item ids allowed in this run's shop and general loot table (empty = every item).</summary>
        public List<string> itemPool = new List<string>();
        /// <summary>Enemy-only and Divine items the profile added to this run's rewards and merchants.</summary>
        public List<string> powerItems = new List<string>();
        /// <summary>XP to spend on talents, and all the XP earned this run.</summary>
        public int xp, xpEarned;
        /// <summary>XP from the last fight, bonus included, for the reward screen; and whether the bonus came up.</summary>
        public int lastXp;
        public bool lastXpBonus;
        /// <summary>The talent each slot of the tree holds this run (<see cref="Talents.Slots"/> order).</summary>
        public List<string> talentsOffered = new List<string>();
        /// <summary>Ids of the talents learned.</summary>
        public List<string> talents = new List<string>();
        /// <summary>Renown this run paid out, once settled.</summary>
        public int renownEarned;
        /// <summary>Reward rerolls left, and what a rest site refills them to.</summary>
        public int rerolls, maxRerolls;
        /// <summary>Set once the run's stats have been banked in the profile.</summary>
        public bool settled;
        /// <summary>Consumables used up in the last fight (names), for the recap.</summary>
        public List<string> lastConsumed = new List<string>();

        public bool HasShop => phase == RunPhase.Shop && shop != null && shop.items != null && !string.IsNullOrEmpty(shop.nodeId);

        public RunState Clone() => new RunState
        {
            version = version,
            seed = seed,
            act = act,
            step = step,
            lastChoice = lastChoice,
            hp = hp,
            baseMaxHp = baseMaxHp,
            board = board.Clone(),
            map = map.Select(s => s.Clone()).ToList(),
            phase = phase,
            loot = loot.Select(l => l.Clone()).ToList(),
            gold = gold,
            shop = shop?.Clone(),
            stats = stats.Clone(),
            killedBy = killedBy,
            mods = mods.Clone(),
            adventure = adventure,
            itemPool = itemPool.ToList(),
            powerItems = powerItems.ToList(),
            xp = xp,
            xpEarned = xpEarned,
            lastXp = lastXp,
            lastXpBonus = lastXpBonus,
            talentsOffered = talentsOffered.ToList(),
            talents = talents.ToList(),
            renownEarned = renownEarned,
            settled = settled,
            rerolls = rerolls,
            maxRerolls = maxRerolls,
            lastConsumed = new List<string>(lastConsumed ?? new List<string>()),
        };
    }

    /// <summary>What a new run takes from the between-run profile.</summary>
    public sealed class RunSetup
    {
        public PlacedItem[] Kit;
        public int BaseMaxHp;
        public int StartGold;
        public int BenchWidth;
        public int BenchHeight = Board.GridHeight;
        /// <summary>Reward rerolls the run starts with and gets back at each rest site.</summary>
        public int LootRerolls;
        public int GridWidth;
        /// <summary>Single cells unlocked in a 4th column (0–3).</summary>
        public int ExtraCells;
        public int BonusXpPct;
        /// <summary>Enemy-only items added to the general rewards; null = none.</summary>
        public List<string> PowerItems;
        public double PostWinHeal;
        public int GoldPerWinBonus;
        /// <summary>Null = every item.</summary>
        public List<string> ItemPool;
        /// <summary>Adventure id; null = the Inferno.</summary>
        public string Adventure;
    }
}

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
        public RunMods Clone() => (RunMods)MemberwiseClone();
    }

    /// <summary>A skill tree node owned this run and its tier.</summary>
    [Serializable]
    public class SkillRank
    {
        public string id;
        public int rank;
        public SkillRank Clone() => (SkillRank)MemberwiseClone();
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
        /// <summary>Camp upgrade trees, fixed when the run started.</summary>
        public List<GearMods> gear = new List<GearMods>();
        /// <summary>Which adventure this run is on (Adventures.All).</summary>
        public string adventure = Adventures.Forest;
        /// <summary>Item ids allowed in this run's shop and general loot table (empty = every item).</summary>
        public List<string> itemPool = new List<string>();
        /// <summary>Set once the run's materials and stats have been banked in the profile.</summary>
        public bool settled;
        /// <summary>Crafting materials won this run (indexed by Material); paid to the profile when the run ends.</summary>
        public int[] materials = Materials.Empty();
        /// <summary>Materials from the last win, shown with its rewards.</summary>
        public int[] lastMaterials = Materials.Empty();
        /// <summary>Consumables used up in the last fight (names), for the recap.</summary>
        public List<string> lastConsumed = new List<string>();
        /// <summary>Unspent XP. Earned by winning fights, spent on the skill tree; the tree resets every run.</summary>
        public int xp;
        public int xpEarned;
        /// <summary>XP from the last win, shown with its rewards.</summary>
        public int lastXp;
        public List<SkillRank> skills = new List<SkillRank>();

        public Dictionary<string, int> SkillRanks() =>
            (skills ?? new List<SkillRank>()).Where(s => s != null && !string.IsNullOrEmpty(s.id)).GroupBy(s => s.id).ToDictionary(g => g.Key, g => g.Max(s => s.rank));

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
            gear = (gear ?? new List<GearMods>()).Select(g => g.Clone()).ToList(),
            adventure = adventure,
            itemPool = itemPool.ToList(),
            settled = settled,
            materials = Materials.Normalize(materials),
            lastMaterials = Materials.Normalize(lastMaterials),
            lastConsumed = new List<string>(lastConsumed ?? new List<string>()),
            xp = xp,
            xpEarned = xpEarned,
            lastXp = lastXp,
            skills = (skills ?? new List<SkillRank>()).Select(s => s.Clone()).ToList(),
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
        /// <summary>Upgrade trees bought at camp (null = none).</summary>
        public List<GearMods> Gear;
        /// <summary>Adventure id; null = the Forest.</summary>
        public string Adventure;
    }
}

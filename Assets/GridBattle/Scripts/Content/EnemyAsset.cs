using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GridBattle.Content
{
    [Serializable]
    public class PlacedItemData
    {
        public ItemAsset item;
        public int x, y;
    }

    /// <summary>A handcrafted enemy grid for one width (the grid is always 3 rows high).</summary>
    [Serializable]
    public class LoadoutData
    {
        [Min(1)] public int width = 3;
        public List<PlacedItemData> items = new List<PlacedItemData>();
    }

    /// <summary>An encounter as a data asset: who it is, where it appears and its grid per width.</summary>
    [CreateAssetMenu(menuName = "GridBattle/Encounter", fileName = "NewEncounter")]
    public class EnemyAsset : ScriptableObject
    {
        [Tooltip("Stable id used by saves and the map. Don't rename after shipping.")]
        public string id;
        public string displayName;
        public EnemyTier tier;
        [Tooltip("Acts this enemy can appear in")] public int[] acts = { 1 };
        [Tooltip("Circle of the Inferno it guards (0 = the dark wood); the map picks enemies by circle")] [Range(0, 9)] public int circle;
        [Tooltip("Shown on the path card as \"Drops: …\"")] public string theme;
        [Tooltip("Items used to generate grids for widths without a handcrafted loadout")]
        public List<ItemAsset> pool = new List<ItemAsset>();
        public List<LoadoutData> loadouts = new List<LoadoutData>();
        [Tooltip("Always offered in the loot after beating this enemy (event rewards)")]
        public List<ItemAsset> extraLoot = new List<ItemAsset>();
        [Tooltip("Primitive model used in the battle scene")] public BodyType body;
        [Tooltip("Fixed HP. 0 = scale with the map (grows each step, × tier). On a group it replaces the members' summed HP.")]
        [Min(0)] public int hp;
        [Tooltip("Group encounter: these enemies fight together (repeats allowed), each with its own grid, sharing one HP pool. Leave empty for a single enemy.")]
        public List<EnemyAsset> members = new List<EnemyAsset>();

        public LoadoutData Loadout(int width) => loadouts.FirstOrDefault(l => l.width == width);

        public EnemyDef ToDef()
        {
            var e = new EnemyDef
            {
                Id = id, Name = displayName, Tier = tier, Acts = (acts ?? Array.Empty<int>()).ToArray(), Circle = circle, Theme = theme,
                Pool = pool.Where(p => p != null).Select(p => p.id).ToArray(),
                ExtraLoot = (extraLoot ?? new List<ItemAsset>()).Where(p => p != null).Select(p => p.id).ToArray(),
                Body = body,
                Hp = hp,
                Members = (members ?? new List<EnemyAsset>()).Where(m => m != null).Select(m => m.id).ToArray(),
            };
            foreach (var l in loadouts)
                e.Loadouts[l.width] = l.items.Where(p => p.item != null).Select(p => new PlacedItem(p.item.id, p.x, p.y)).ToArray();
            return e;
        }

        /// <param name="enemy">Finds the asset for a member id (groups only).</param>
        public void CopyFrom(EnemyDef d, Func<string, ItemAsset> item, Func<string, EnemyAsset> enemy = null)
        {
            id = d.Id; displayName = d.Name; tier = d.Tier; acts = d.Acts.ToArray(); circle = d.Circle; theme = d.Theme; body = d.Body; hp = d.Hp;
            members = enemy == null ? new List<EnemyAsset>() : (d.Members ?? Array.Empty<string>()).Select(enemy).ToList();
            pool = d.Pool.Select(item).ToList();
            extraLoot = (d.ExtraLoot ?? Array.Empty<string>()).Select(item).ToList();
            loadouts = d.Loadouts.OrderBy(kv => kv.Key).Select(kv => new LoadoutData
            {
                width = kv.Key,
                items = kv.Value.Select(p => new PlacedItemData { item = item(p.defId), x = p.x, y = p.y }).ToList(),
            }).ToList();
        }
    }
}

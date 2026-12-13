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
        [Tooltip("Shown on the path card as \"Drops: …\"")] public string theme;
        [Tooltip("Items used to generate grids for widths without a handcrafted loadout")]
        public List<ItemAsset> pool = new List<ItemAsset>();
        public List<LoadoutData> loadouts = new List<LoadoutData>();

        public LoadoutData Loadout(int width) => loadouts.FirstOrDefault(l => l.width == width);

        public EnemyDef ToDef()
        {
            var e = new EnemyDef
            {
                Id = id, Name = displayName, Tier = tier, Acts = (acts ?? Array.Empty<int>()).ToArray(), Theme = theme,
                Pool = pool.Where(p => p != null).Select(p => p.id).ToArray(),
            };
            foreach (var l in loadouts)
                e.Loadouts[l.width] = l.items.Where(p => p.item != null).Select(p => new PlacedItem(p.item.id, p.x, p.y)).ToArray();
            return e;
        }

        public void CopyFrom(EnemyDef d, Func<string, ItemAsset> item)
        {
            id = d.Id; displayName = d.Name; tier = d.Tier; acts = d.Acts.ToArray(); theme = d.Theme;
            pool = d.Pool.Select(item).ToList();
            loadouts = d.Loadouts.OrderBy(kv => kv.Key).Select(kv => new LoadoutData
            {
                width = kv.Key,
                items = kv.Value.Select(p => new PlacedItemData { item = item(p.defId), x = p.x, y = p.y }).ToList(),
            }).ToList();
        }
    }
}

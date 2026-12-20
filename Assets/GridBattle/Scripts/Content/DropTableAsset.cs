using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GridBattle.Content
{
    /// <summary>One band of the player's drop table: the circles it covers, its rarity weights and its items.</summary>
    [Serializable]
    public class DropBandData
    {
        public string label = "";
        [Tooltip("First circle this band applies to (0 = the dark wood)")] [Range(0, 9)] public int minCircle;
        [Tooltip("Last circle this band applies to (9 = Cocytus)")] [Range(0, 9)] public int maxCircle;
        [Tooltip("Rarity weights; only the ratio matters")] [Min(0)] public int common = 80;
        [Min(0)] public int rare = 20;
        [Min(0)] public int epic;
        [Min(0)] public int legendary;
        [Tooltip("Items on offer in this band (general loot slots and the merchant)")] public List<ItemAsset> items = new List<ItemAsset>();

        public int[] Weights => new[] { common, rare, epic, legendary };

        public DropBandDef ToDef() => new DropBandDef
        {
            Label = label ?? "", MinCircle = minCircle, MaxCircle = maxCircle, Weights = Weights,
            Items = (items ?? new List<ItemAsset>()).Where(i => i != null).Select(i => i.id).ToArray(),
        };

        public static DropBandData From(DropBandDef d, Func<string, ItemAsset> item)
        {
            var w = d.Weights != null && d.Weights.Length == DropTables.Rarities ? d.Weights : new[] { 1, 0, 0, 0 };
            return new DropBandData
            {
                label = d.Label, minCircle = d.MinCircle, maxCircle = d.MaxCircle,
                common = w[0], rare = w[1], epic = w[2], legendary = w[3],
                items = d.Items.Select(item).Where(a => a != null).ToList(),
            };
        }
    }

    /// <summary>The player's drop table. Edit it with GridBattle › Drop Table.</summary>
    [CreateAssetMenu(menuName = "GridBattle/Drop Table", fileName = "DropTable")]
    public class DropTableAsset : ScriptableObject
    {
        public List<DropBandData> bands = new List<DropBandData>();

        public List<DropBandDef> ToDefs() => bands.Select(b => b.ToDef()).ToList();

        public void CopyFrom(IEnumerable<DropBandDef> defs, Func<string, ItemAsset> item) =>
            bands = defs.Select(d => DropBandData.From(d, item)).ToList();
    }
}

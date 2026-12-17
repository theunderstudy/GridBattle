using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GridBattle.Content
{
    /// <summary>One skill node as stored in the asset, with its position in the Skill Tree editor.</summary>
    [Serializable]
    public class SkillNodeData
    {
        [Tooltip("Stable id used by saves. Don't rename after shipping.")] public string id;
        public string displayName;
        public SkillBranch branch;
        public bool keystone;
        [Tooltip("XP for each rank. The number of entries is the number of ranks.")] public int[] costs = { 5 };
        public SkillEffect effect;
        [Tooltip("The effect's number at each tier (one per cost). Ms for charge and haste, % for percentages.")] public int[] values = { 1 };
        [Tooltip("{0} in the description is replaced by the tier's value.")] [TextArea(2, 4)] public string description;
        [Tooltip("Must be true to buy the node (only when buying)")] public SkillCondition condition;
        [Min(0)] public int conditionCount;
        [Tooltip("Every one of these must be owned before this node can be bought.")] public List<string> requires = new List<string>();
        [HideInInspector] public Vector2 position;

        public SkillNodeDef ToDef() => new SkillNodeDef
        {
            Id = id, Name = displayName, Branch = branch, Keystone = keystone, Description = description,
            Costs = (costs ?? Array.Empty<int>()).ToArray(), Effect = effect, Values = (values ?? Array.Empty<int>()).ToArray(),
            Condition = condition, ConditionCount = conditionCount, X = position.x, Y = position.y,
            Requires = (requires ?? new List<string>()).Where(r => !string.IsNullOrEmpty(r)).ToArray(),
        };

        public static SkillNodeData From(SkillNodeDef d) => new SkillNodeData
        {
            id = d.Id, displayName = d.Name, branch = d.Branch, keystone = d.Keystone, description = d.Description,
            costs = d.Costs.ToArray(), effect = d.Effect, values = d.Values.ToArray(), condition = d.Condition,
            conditionCount = d.ConditionCount, requires = d.Requires.ToList(), position = new Vector2(d.X, d.Y),
        };
    }

    /// <summary>The whole skill tree. Edit it with GridBattle › Skill Tree Editor.</summary>
    [CreateAssetMenu(menuName = "GridBattle/Skill Tree", fileName = "SkillTree")]
    public class SkillTreeAsset : ScriptableObject
    {
        public List<SkillNodeData> nodes = new List<SkillNodeData>();

        public List<SkillNodeDef> ToDefs() => nodes.Select(n => n.ToDef()).ToList();
    }
}

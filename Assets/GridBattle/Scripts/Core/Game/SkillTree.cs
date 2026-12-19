using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>The branches of the skill tree. Only used for colour and grouping; unlocking ignores them.</summary>
    public enum SkillBranch { Survival, Blades, Bows, Shields, Magic, Nature, Trinkets, Fortune, Growth }

    /// <summary>What a skill does. Its numbers per tier are the node's Values.</summary>
    public enum SkillEffect
    {
        None, MoreHp, ShieldGain, NaturalDamage, Duelist, ShieldCharge, KeenEdge, Thorns, BladeDamage,
        HealBetweenFights, Overrun, MartialLaw, DancingBlades, CallOfTheWild, Serrated, ShieldWall, Resources, BonusXp,
        // Bows (appended: assets store these as numbers).
        QuickDraw, EagleEye, HeavyDraw, PinningShot, Volley, SteadyAim, Deadeye, CoveringFire,
    }

    /// <summary>Something that must be true to buy a node (only when buying; the effect stays afterwards).</summary>
    public enum SkillCondition { None, NaturalWeapons, ShieldItems, Level2Blades, RangedWeapons, ShieldOrArmorItems }

    /// <summary>One node of the skill tree: XP cost per rank and the nodes that must be owned first.</summary>
    public sealed class SkillNodeDef
    {
        public string Id;
        public string Name;
        public SkillBranch Branch;
        public string Description;
        /// <summary>XP for each rank, in order. Its length is the number of ranks.</summary>
        public int[] Costs = { 5 };
        /// <summary>Every one of these must be owned (rank 1 or more) before this node can be bought.</summary>
        public string[] Requires = Array.Empty<string>();
        /// <summary>A keystone: a big, build-defining node at the end of a branch.</summary>
        public bool Keystone;
        public SkillEffect Effect;
        /// <summary>The effect's number at each tier (same length as Costs).</summary>
        public int[] Values = Array.Empty<int>();
        public SkillCondition Condition;
        public int ConditionCount;
        /// <summary>Position in the tree, for drawing.</summary>
        public float X, Y;

        public int MaxRank => Costs.Length;
        /// <summary>The effect's number at a rank (0 = not owned).</summary>
        public int ValueAt(int rank) => rank <= 0 || Values.Length == 0 ? 0 : Values[Math.Min(rank, Values.Length) - 1];
    }

    /// <summary>
    /// Skill tree rules. A node is unlocked when every node attached to it from above (its Requires) is owned.
    /// A node with an item condition (own 3 Shield items, ...) is also an entry point: once the condition is met
    /// it unlocks without its parents. From there the tree opens both ways: a node is also unlocked when a node
    /// below it (one that requires it) is owned. It can be bought when unlocked, not at its top rank, its
    /// condition met (first tier only) and there's enough XP for the next rank. Ranks are never refunded.
    /// </summary>
    public static class SkillTree
    {
        public enum Failure { None, Unknown, Maxed, Locked, Condition, Xp }

        public static int Rank(IReadOnlyDictionary<string, int> ranks, string id) =>
            ranks != null && id != null && ranks.TryGetValue(id, out var r) ? r : 0;

        /// <summary>
        /// Whether the node can be reached: every node it requires is owned, or it has an item condition that is
        /// met (an entry point), or a node that requires it is owned (moving back up from an entry point).
        /// </summary>
        /// <param name="tree">The whole tree, to find nodes that require this one. Defaults to <see cref="Skills.All"/>.</param>
        public static bool IsUnlocked(SkillNodeDef node, IReadOnlyDictionary<string, int> ranks, bool conditionMet = false, IReadOnlyList<SkillNodeDef> tree = null)
        {
            if (node.Requires.All(id => Rank(ranks, id) > 0)) return true;
            if (node.Condition != SkillCondition.None && conditionMet) return true;
            return (tree ?? Skills.All).Any(o => Rank(ranks, o.Id) > 0 && o.Requires.Contains(node.Id));
        }

        /// <summary>Unlocked only because its item condition is met (not through its parents or a node below it).</summary>
        public static bool IsEntryPoint(SkillNodeDef node, IReadOnlyDictionary<string, int> ranks, bool conditionMet, IReadOnlyList<SkillNodeDef> tree = null) =>
            node.Condition != SkillCondition.None && conditionMet && node.Requires.Length > 0
            && !node.Requires.All(id => Rank(ranks, id) > 0)
            && !(tree ?? Skills.All).Any(o => Rank(ranks, o.Id) > 0 && o.Requires.Contains(node.Id));

        /// <summary>XP for the next rank, or null when the node is at its top rank.</summary>
        public static int? NextCost(SkillNodeDef node, IReadOnlyDictionary<string, int> ranks)
        {
            int r = Rank(ranks, node.Id);
            return r < node.MaxRank ? node.Costs[r] : (int?)null;
        }

        public static Failure CanBuy(SkillNodeDef node, IReadOnlyDictionary<string, int> ranks, int xp, bool conditionMet = true, IReadOnlyList<SkillNodeDef> tree = null)
        {
            if (node == null) return Failure.Unknown;
            var cost = NextCost(node, ranks);
            if (cost == null) return Failure.Maxed;
            if (!IsUnlocked(node, ranks, conditionMet, tree)) return Failure.Locked;
            // The condition only gates the first tier: once bought, the node stays and can be raised.
            if (!conditionMet && Rank(ranks, node.Id) == 0) return Failure.Condition;
            if (xp < cost.Value) return Failure.Xp;
            return Failure.None;
        }

        /// <summary>Steps from the nearest starting node (a node with no requirements), by the shortest path.</summary>
        public static Dictionary<string, int> Depths(IReadOnlyList<SkillNodeDef> nodes)
        {
            var depth = nodes.Where(n => n.Requires.Length == 0).ToDictionary(n => n.Id, n => 0);
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (var n in nodes)
                {
                    var known = n.Requires.Where(depth.ContainsKey).Select(r => depth[r] + 1).ToList();
                    if (known.Count == 0) continue;
                    int d = known.Min();
                    if (!depth.TryGetValue(n.Id, out var old) || d < old) { depth[n.Id] = d; changed = true; }
                }
            }
            return depth;
        }

        /// <summary>XP per tier from distance to the start: 1 for the first two steps, 2 for the next two, then 3.</summary>
        public static int CostForDepth(int depth) => depth <= 1 ? 1 : depth <= 3 ? 2 : 3;

        /// <summary>Total XP to own every rank of every node.</summary>
        public static int TotalCost(IEnumerable<SkillNodeDef> nodes) => nodes.Sum(n => n.Costs.Sum());

        /// <summary>
        /// Problems with a tree: missing or duplicate ids, links to nodes that don't exist, nodes requiring
        /// themselves, cycles (which could never be unlocked), nodes without ranks, and costs below 1.
        /// </summary>
        public static List<string> Validate(IReadOnlyList<SkillNodeDef> nodes)
        {
            var problems = new List<string>();
            var byId = new Dictionary<string, SkillNodeDef>();
            foreach (var n in nodes)
            {
                if (string.IsNullOrWhiteSpace(n.Id)) { problems.Add($"\"{n.Name}\" has no id"); continue; }
                if (byId.ContainsKey(n.Id)) problems.Add($"Duplicate id \"{n.Id}\"");
                else byId[n.Id] = n;
                if (n.Costs.Length == 0) problems.Add($"{n.Id} has no ranks");
                if (n.Costs.Any(c => c < 1)) problems.Add($"{n.Id} has a rank costing less than 1 XP");
                if (n.Effect != SkillEffect.None && n.Values.Length != n.Costs.Length) problems.Add($"{n.Id} has {n.Costs.Length} costs but {n.Values.Length} values");
                foreach (var r in n.Requires)
                {
                    if (r == n.Id) problems.Add($"{n.Id} requires itself");
                    else if (!nodes.Any(o => o.Id == r)) problems.Add($"{n.Id} requires \"{r}\", which doesn't exist");
                }
            }
            // Cycle check: depth-first, 0 = unvisited, 1 = on the stack, 2 = done.
            var state = new Dictionary<string, int>();
            var reported = new HashSet<string>();
            void Visit(SkillNodeDef n, List<string> path)
            {
                state[n.Id] = 1;
                path.Add(n.Id);
                foreach (var r in n.Requires)
                {
                    if (r == n.Id || !byId.TryGetValue(r, out var p)) continue;
                    state.TryGetValue(r, out var s);
                    if (s == 1)
                    {
                        var loop = path.Skip(path.IndexOf(r)).ToList();
                        if (loop.All(reported.Add)) problems.Add("Cycle (can never be unlocked): " + string.Join(" → ", loop) + " → " + r);
                    }
                    else if (s == 0) Visit(p, path);
                }
                path.RemoveAt(path.Count - 1);
                state[n.Id] = 2;
            }
            foreach (var n in byId.Values)
                if (!state.ContainsKey(n.Id)) Visit(n, new List<string>());
            return problems;
        }
    }
}

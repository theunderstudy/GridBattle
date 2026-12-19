using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static GridBattle.UI.Ui;

namespace GridBattle.UI
{
    /// <summary>
    /// A starting item's camp upgrade tree, drawn in its forge tab: nodes on a small grid with arrows. The selected
    /// node's details and Buy button go in the landing screen's item details panel.
    /// </summary>
    public static class GearTreeView
    {
        private const float NodeW = 124, NodeH = 64, ColStep = 138, RowStep = 88;

        public static VisualElement Build(MetaState meta, string itemId, DefLookup getDef, string selected, Action<string> select)
        {
            var nodes = GearTrees.For(itemId);
            var root = El("gear-tree-block");
            root.Add(Lbl("Upgrades are kept between runs. Click one to see it in the details panel; it opens once everything pointing into it is owned.", "muted wrap forge-hint"));

            int cols = nodes.Max(n => n.Col) + 1, rows = nodes.Max(n => n.Row) + 1;
            var tree = El("gear-tree");
            tree.style.width = (cols - 1) * ColStep + NodeW;
            tree.style.height = (rows - 1) * RowStep + NodeH;
            var lines = new VisualElement { pickingMode = PickingMode.Ignore };
            lines.AddToClassList("skills-lines");
            lines.generateVisualContent += ctx => DrawArrows(ctx, meta, nodes);
            tree.Add(lines);

            foreach (var n in nodes)
            {
                int rank = Meta.GearRank(meta, n.Id);
                var state = Meta.CanBuyGearNode(meta, n.Id);
                string cls = rank >= n.MaxRank ? "maxed" : rank > 0 ? "owned" : !Meta.GearNodeOpen(meta, n) ? "locked" : "open";
                if (state == MetaFailure.None) cls += " buyable";
                string id = n.Id;
                var el = new Button(() => select(id)) { text = "" };
                el.AddToClassList("skill-node");
                el.AddToClassList("gear-node");
                foreach (var c in cls.Split(' ')) el.AddToClassList(c);
                if (n.Id == selected) el.AddToClassList("selected");
                el.style.left = n.Col * ColStep;
                el.style.top = n.Row * RowStep;
                el.Add(Lbl(n.Name, "skill-name"));
                el.Add(Lbl(rank >= n.MaxRank ? (n.MaxRank > 1 ? "Max" : "Owned") : rank > 0 ? $"Tier {rank}/{n.MaxRank}" : n.MaxRank > 1 ? $"{n.MaxRank} tiers" : "", "skill-sub"));
                if (n.MaxRank > 1)
                {
                    var pips = El("skill-pips");
                    for (int r = 1; r <= n.MaxRank; r++) pips.Add(El("skill-pip" + (r <= rank ? " on" : "")));
                    el.Add(pips);
                }
                tree.Add(el);
            }
            root.Add(El("gear-tree-wrap", tree));
            return root;
        }

        /// <summary>The selected node in the item details panel: what it does now and next, what it needs, its cost and Buy.</summary>
        public static void Details(VisualElement d, MetaState meta, GearNodeDef n, DefLookup getDef, Action<string> buy)
        {
            int rank = Meta.GearRank(meta, n.Id);
            d.Add(El("d-title", Lbl(n.Name, "d-name"), Lbl(getDef(n.ItemId).Name + " upgrade", "muted")));
            d.Add(Lbl(n.MaxRank > 1 ? $"Tier {rank} of {n.MaxRank}" : rank > 0 ? "Owned" : "Not owned", "muted"));
            if (rank > 0) d.Add(Lbl("Now: " + GearTrees.Describe(n, rank), "wrap skill-now"));
            if (rank < n.MaxRank) d.Add(Lbl((rank > 0 ? "Next: " : "") + GearTrees.Describe(n, rank + 1), "wrap skill-next"));
            foreach (var p in n.Parents)
            {
                bool ok = Meta.GearRank(meta, p) > 0;
                d.Add(Lbl((ok ? "✓ " : "✗ ") + "Needs " + GearTrees.Get(p).Name, "skill-req" + (ok ? " ok" : "")));
            }
            var cost = Meta.NextGearNodeCost(meta, n);
            if (cost == null) return;
            string id = n.Id;
            var btn = Btn(rank > 0 ? $"Upgrade to tier {rank + 1}" : "Buy", "primary gear-upgrade", () => buy(id));
            btn.SetEnabled(Meta.CanBuyGearNode(meta, n.Id) == MetaFailure.None);
            d.Add(btn);
            d.Add(El("gear-upgrade-cost", Lbl("Costs", "muted"), Panels.MaterialRow(cost, null)));
        }

        private static void DrawArrows(MeshGenerationContext ctx, MetaState meta, List<GearNodeDef> nodes)
        {
            var p = ctx.painter2D;
            foreach (var to in nodes)
                foreach (var id in to.Parents)
                {
                    var from = nodes.FirstOrDefault(n => n.Id == id);
                    if (from == null) continue;
                    Vector2 a, b;
                    if (from.Row == to.Row)
                    {
                        // Sideways: right edge to left edge.
                        bool right = to.Col > from.Col;
                        float y = from.Row * RowStep + NodeH / 2;
                        a = new Vector2(from.Col * ColStep + (right ? NodeW + 2 : -2), y);
                        b = new Vector2(to.Col * ColStep + (right ? -2 : NodeW + 2), y);
                    }
                    else
                    {
                        a = new Vector2(from.Col * ColStep + NodeW / 2, from.Row * RowStep + NodeH + 2);
                        b = new Vector2(to.Col * ColStep + NodeW / 2, to.Row * RowStep - 2);
                    }
                    bool lit = Meta.GearRank(meta, from.Id) > 0;
                    var dir = (b - a).normalized;
                    var side = new Vector2(-dir.y, dir.x);
                    var col = lit ? new Color(0.94f, 0.71f, 0.29f) : new Color(0.4f, 0.42f, 0.48f);
                    p.strokeColor = col; p.fillColor = col; p.lineWidth = lit ? 3 : 2;
                    p.BeginPath(); p.MoveTo(a); p.LineTo(b - dir * 9); p.Stroke();
                    p.BeginPath(); p.MoveTo(b); p.LineTo(b - dir * 11 + side * 5); p.LineTo(b - dir * 11 - side * 5); p.ClosePath(); p.Fill();
                }
        }
    }
}

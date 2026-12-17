using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static GridBattle.UI.Ui;

namespace GridBattle.UI
{
    /// <summary>
    /// The run's skill tree, drawn in the overlay: the tree on the left (nodes where the editor placed them,
    /// arrows from each node to what it opens), the selected node's details and Buy button on the right.
    /// </summary>
    public static class SkillPanel
    {
        public sealed class Handlers
        {
            public Action<string> Select, Buy;
            public Action Close;
        }

        private const float NodeW = 160, NodeH = 72;

        public static readonly Dictionary<SkillBranch, Color> BranchColors = new Dictionary<SkillBranch, Color>
        {
            { SkillBranch.Survival, new Color32(0xe0, 0x6a, 0x6a, 255) },
            { SkillBranch.Blades, new Color32(0x9b, 0x8c, 0xf0, 255) },
            { SkillBranch.Bows, new Color32(0x5c, 0xc0, 0x6a, 255) },
            { SkillBranch.Shields, new Color32(0x5a, 0xa8, 0xf0, 255) },
            { SkillBranch.Magic, new Color32(0xf0, 0x8a, 0x3c, 255) },
            { SkillBranch.Nature, new Color32(0x2f, 0xb8, 0x9a, 255) },
            { SkillBranch.Trinkets, new Color32(0xe8, 0xd0, 0x4a, 255) },
            { SkillBranch.Fortune, new Color32(0xd9, 0xa4, 0x41, 255) },
            { SkillBranch.Growth, new Color32(0x9a, 0x9e, 0xaa, 255) },
        };

        /// <summary>Whether any node can be bought right now (for the button highlight).</summary>
        public static bool AnyAffordable(RunState run, DefLookup getDef) =>
            Skills.All.Any(n => Run.CanBuySkill(run, n.Id, getDef) == SkillTree.Failure.None);

        public static void Show(VisualElement overlay, RunState run, string selected, DefLookup getDef, Handlers h)
        {
            overlay.Clear();
            Ui.Show(overlay, true);
            var modal = El("modal skills");
            var ranks = run.SkillRanks();

            var head = El("skills-head", Lbl("Skill tree", "modal-title skills-title"),
                Lbl("Resets every run. Win fights for XP; a skill opens once everything pointing into it is owned.", "muted skills-sub"));
            head.Add(El("spacer"));
            head.Add(Lbl($"{run.xp} XP", "skills-xp" + (run.xp > 0 ? " has" : "")));
            head.Add(Btn("Close", "skills-close", () => h.Close()));
            modal.Add(head);

            var body = El("skills-body");
            var canvas = El("skills-canvas");
            var content = new VisualElement { pickingMode = PickingMode.Ignore };
            content.AddToClassList("skills-content");
            canvas.Add(content);
            var nodes = Skills.All;
            float maxX = nodes.Count > 0 ? nodes.Max(n => n.X) : 0, maxY = nodes.Count > 0 ? nodes.Max(n => n.Y) : 0;
            float minX = nodes.Count > 0 ? nodes.Min(n => n.X) : 0, minY = nodes.Count > 0 ? nodes.Min(n => n.Y) : 0;
            float w = maxX - minX + NodeW, hgt = maxY - minY + NodeH;
            content.style.width = w;
            content.style.height = hgt;

            var lines = new VisualElement { pickingMode = PickingMode.Ignore };
            lines.AddToClassList("skills-lines");
            lines.generateVisualContent += ctx => DrawArrows(ctx, nodes, ranks, minX, minY);
            content.Add(lines);

            foreach (var n in nodes)
            {
                int rank = SkillTree.Rank(ranks, n.Id);
                var state = Run.CanBuySkill(run, n.Id, getDef);
                string cls = rank >= n.MaxRank ? "maxed" : rank > 0 ? "owned" : !SkillTree.IsUnlocked(n, ranks) ? "locked"
                    : state == SkillTree.Failure.Condition ? "blocked" : "open";
                if (state == SkillTree.Failure.None) cls += " buyable";
                var el = new Button(() => h.Select(n.Id)) { text = "" };
                el.AddToClassList("skill-node");
                foreach (var c in cls.Split(' ')) el.AddToClassList(c);
                if (n.Id == selected) el.AddToClassList("selected");
                el.style.left = n.X - minX;
                el.style.top = n.Y - minY;
                var col = BranchColors[n.Branch];
                el.style.borderLeftColor = col;
                el.Add(Lbl(n.Name, "skill-name"));
                var cost = SkillTree.NextCost(n, ranks);
                string sub = rank >= n.MaxRank ? (n.MaxRank > 1 ? $"Tier {rank}/{n.MaxRank} · max" : "Owned")
                    : (n.MaxRank > 1 ? $"Tier {rank}/{n.MaxRank} · " : "") + $"{cost} XP";
                el.Add(Lbl(sub, "skill-sub"));
                if (n.MaxRank > 1)
                {
                    var pips = El("skill-pips");
                    for (int r = 1; r <= n.MaxRank; r++) pips.Add(El("skill-pip" + (r <= rank ? " on" : "")));
                    el.Add(pips);
                }
                content.Add(el);
            }

            // Fit the tree to the space it gets.
            canvas.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var r = canvas.contentRect;
                if (r.width < 10 || r.height < 10) return;
                float s = Mathf.Min(1f, Mathf.Min(r.width / w, r.height / hgt));
                content.style.scale = new Scale(new Vector3(s, s, 1));
                content.style.left = (r.width - w * s) / 2;
                content.style.top = (r.height - hgt * s) / 2;
            });
            body.Add(canvas);
            body.Add(Details(run, selected, getDef, h));
            modal.Add(body);
            overlay.Add(modal);
        }

        private static void DrawArrows(MeshGenerationContext ctx, IReadOnlyList<SkillNodeDef> nodes, IReadOnlyDictionary<string, int> ranks, float minX, float minY)
        {
            var p = ctx.painter2D;
            Vector2 Centre(SkillNodeDef n) => new Vector2(n.X - minX + NodeW / 2, n.Y - minY + NodeH / 2);
            Vector2 Edge(SkillNodeDef n, Vector2 towards)
            {
                var c = Centre(n);
                var d = towards - c;
                if (d.sqrMagnitude < 0.01f) return c;
                float tx = Mathf.Abs(d.x) > 0.001f ? (NodeW / 2 + 3) / Mathf.Abs(d.x) : float.MaxValue;
                float ty = Mathf.Abs(d.y) > 0.001f ? (NodeH / 2 + 3) / Mathf.Abs(d.y) : float.MaxValue;
                return c + d * Mathf.Min(tx, ty);
            }
            foreach (var to in nodes)
                foreach (var id in to.Requires)
                {
                    var from = nodes.FirstOrDefault(n => n.Id == id);
                    if (from == null) continue;
                    bool lit = SkillTree.Rank(ranks, from.Id) > 0;
                    var a = Edge(from, Centre(to));
                    var b = Edge(to, Centre(from));
                    var dir = (b - a).normalized;
                    var side = new Vector2(-dir.y, dir.x);
                    var col = lit ? new Color(0.94f, 0.71f, 0.29f) : new Color(0.4f, 0.42f, 0.48f);
                    p.strokeColor = col; p.fillColor = col; p.lineWidth = lit ? 3 : 2;
                    p.BeginPath(); p.MoveTo(a); p.LineTo(b - dir * 9); p.Stroke();
                    p.BeginPath(); p.MoveTo(b); p.LineTo(b - dir * 12 + side * 6); p.LineTo(b - dir * 12 - side * 6); p.ClosePath(); p.Fill();
                }
        }

        private static VisualElement Details(RunState run, string selected, DefLookup getDef, Handlers h)
        {
            var d = El("skills-details");
            var n = selected != null ? Skills.Get(selected) : null;
            if (n == null)
            {
                d.Add(Lbl("Skills", "d-title"));
                d.Add(Lbl("Click a skill to see what it does. Gold arrows lead from skills you own.", "muted wrap"));
                d.Add(Lbl($"XP earned this run: {run.xpEarned}", "muted wrap skills-earned"));
                return d;
            }
            var ranks = run.SkillRanks();
            int rank = SkillTree.Rank(ranks, n.Id);
            var title = Lbl(n.Name, "d-title");
            title.style.color = BranchColors[n.Branch];
            d.Add(title);
            d.Add(Lbl(n.MaxRank > 1 ? $"Tier {rank} of {n.MaxRank}" : rank > 0 ? "Owned" : "Not owned", "muted"));
            if (rank > 0) d.Add(Lbl("Now: " + Skills.Describe(n, rank), "wrap skill-now"));
            if (rank < n.MaxRank) d.Add(Lbl((rank > 0 ? "Next: " : "") + Skills.Describe(n, rank + 1), "wrap skill-next"));

            if (n.Requires.Length > 0)
            {
                d.Add(Lbl("NEEDS", "zone-label"));
                foreach (var id in n.Requires)
                {
                    var req = Skills.Get(id);
                    bool ok = SkillTree.Rank(ranks, id) > 0;
                    d.Add(Lbl((ok ? "✓ " : "✗ ") + (req?.Name ?? id), ok ? "skill-req ok" : "skill-req"));
                }
            }
            string cond = Skills.ConditionText(n);
            if (cond.Length > 0 && rank == 0)
            {
                bool ok = Skills.ConditionMet(n, run.board, getDef);
                d.Add(Lbl("TO UNLOCK", "zone-label"));
                d.Add(Lbl((ok ? "✓ " : "✗ ") + cond, ok ? "skill-req ok" : "skill-req"));
            }

            var err = Run.CanBuySkill(run, n.Id, getDef);
            var cost = SkillTree.NextCost(n, ranks);
            if (cost != null)
            {
                var buy = Btn(rank > 0 ? $"Upgrade · {cost} XP" : $"Learn · {cost} XP", "primary skills-buy", () => h.Buy(n.Id));
                buy.SetEnabled(err == SkillTree.Failure.None);
                d.Add(buy);
                string why = err == SkillTree.Failure.Locked ? "Own every skill it needs first."
                    : err == SkillTree.Failure.Condition ? "The unlock condition isn't met yet."
                    : err == SkillTree.Failure.Xp ? $"Needs {cost} XP; you have {run.xp}." : "";
                if (why.Length > 0) d.Add(Lbl(why, "muted wrap"));
            }
            return d;
        }
    }
}

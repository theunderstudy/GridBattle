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
        private const float MaxZoom = 1.6f, ZoomStep = 1.2f, FramePad = 60;

        /// <summary>
        /// Pan and zoom, kept across re-renders (every click rebuilds the panel). Reset by <see cref="ResetView"/>
        /// when the tree is opened, which frames the starting skills (or the given one).
        /// </summary>
        private static bool _viewSet;
        private static float _zoom = 1;
        private static Vector2 _offset;
        private static string _focus;

        public static void ResetView(string focus = null)
        {
            _viewSet = false;
            _focus = focus;
        }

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
                Lbl("Resets every run. Win fights for XP; a skill opens once everything pointing into it is owned. Skills with an item requirement open as soon as you own the items.", "muted skills-sub"));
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
                bool condOk = Skills.ConditionMet(n, run.board, getDef);
                string cls = rank >= n.MaxRank ? "maxed" : rank > 0 ? "owned" : !SkillTree.IsUnlocked(n, ranks, condOk) ? "locked"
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
                // Entry point (an item requirement and skills above it): a small diamond in the corner, brighter
                // when you own the items.
                if (n.Condition != SkillCondition.None && n.Requires.Length > 0)
                {
                    el.AddToClassList("entry");
                    if (condOk) el.AddToClassList("entry-ready");
                    var mark = Lbl("◆", "skill-entry-mark");
                    mark.pickingMode = PickingMode.Ignore;
                    el.Add(mark);
                    el.tooltip = "Entry point: " + Skills.ConditionText(n) + (condOk ? " ✓" : "");
                }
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

            // ---- pan (drag anywhere) and zoom (wheel, or the buttons) ----
            content.style.transformOrigin = new TransformOrigin(0, 0, 0);
            float FitAll(Rect r) => Mathf.Min(r.width / (w + FramePad), r.height / (hgt + FramePad));
            float MinZoom(Rect r) => Mathf.Min(1f, FitAll(r)) * 0.9f;
            void Apply()
            {
                var r = canvas.contentRect;
                // Keep at least part of the tree on screen.
                const float keep = 120;
                _offset.x = Mathf.Clamp(_offset.x, keep - w * _zoom, r.width - keep);
                _offset.y = Mathf.Clamp(_offset.y, keep - hgt * _zoom, r.height - keep);
                content.style.scale = new Scale(new Vector3(_zoom, _zoom, 1));
                content.style.left = _offset.x;
                content.style.top = _offset.y;
            }
            void Frame(Rect r, IEnumerable<SkillNodeDef> show)
            {
                var list = show.ToList();
                if (list.Count == 0) list = nodes.ToList();
                float x0 = list.Min(n => n.X) - minX, y0 = list.Min(n => n.Y) - minY;
                float x1 = list.Max(n => n.X) - minX + NodeW, y1 = list.Max(n => n.Y) - minY + NodeH;
                _zoom = Mathf.Clamp(Mathf.Min(r.width / (x1 - x0 + FramePad * 2), r.height / (y1 - y0 + FramePad * 2)), MinZoom(r), MaxZoom);
                _offset = new Vector2(r.width / 2 - (x0 + x1) / 2 * _zoom, r.height / 2 - (y0 + y1) / 2 * _zoom);
            }
            void ZoomAt(Vector2 at, float factor)
            {
                var r = canvas.contentRect;
                float z = Mathf.Clamp(_zoom * factor, MinZoom(r), MaxZoom);
                _offset = at - (at - _offset) * (z / _zoom);
                _zoom = z;
                Apply();
            }
            canvas.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var r = canvas.contentRect;
                if (r.width < 10 || r.height < 10) return;
                if (!_viewSet)
                {
                    _viewSet = true;
                    var focus = _focus != null ? nodes.FirstOrDefault(n => n.Id == _focus) : null;
                    if (focus != null)
                    {
                        // The chosen skill and what's around it.
                        Frame(r, nodes.Where(n => n == focus || focus.Requires.Contains(n.Id) || n.Requires.Contains(focus.Id)));
                    }
                    else
                    {
                        // Zoomed in on the start of the tree: More HP (the first root) and the skills it opens.
                        var start = nodes.FirstOrDefault(n => n.Requires.Length == 0);
                        if (start != null) Frame(r, nodes.Where(n => n == start || n.Requires.Contains(start.Id)));
                    }
                }
                Apply();
            });
            canvas.RegisterCallback<WheelEvent>(e =>
            {
                if (Mathf.Abs(e.delta.y) < 0.01f) return;
                ZoomAt(canvas.WorldToLocal(e.mousePosition), e.delta.y > 0 ? 1 / ZoomStep : ZoomStep);
                e.StopPropagation();
            });
            // Dragging starts after a few pixels, so a click on a skill still selects it.
            bool pressing = false, dragging = false;
            Vector2 downAt = default, startOffset = default;
            canvas.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                pressing = true; dragging = false;
                downAt = e.position; startOffset = _offset;
            }, TrickleDown.TrickleDown);
            canvas.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!pressing) return;
                var d = (Vector2)e.position - downAt;
                if (!dragging && d.magnitude > 6)
                {
                    dragging = true;
                    canvas.CapturePointer(e.pointerId);
                    canvas.AddToClassList("dragging");
                }
                if (!dragging) return;
                _offset = startOffset + d;
                Apply();
                e.StopPropagation();
            }, TrickleDown.TrickleDown);
            void EndDrag(int pointerId)
            {
                pressing = false;
                if (!dragging) return;
                dragging = false;
                canvas.RemoveFromClassList("dragging");
                if (canvas.HasPointerCapture(pointerId)) canvas.ReleasePointer(pointerId);
            }
            canvas.RegisterCallback<PointerUpEvent>(e => EndDrag(e.pointerId), TrickleDown.TrickleDown);
            canvas.RegisterCallback<PointerCaptureOutEvent>(e => { pressing = false; dragging = false; canvas.RemoveFromClassList("dragging"); });

            Vector2 Middle() => canvas.contentRect.size / 2;
            var tools = El("skills-tools",
                Btn("−", "skills-tool", () => ZoomAt(Middle(), 1 / ZoomStep)),
                Btn("+", "skills-tool", () => ZoomAt(Middle(), ZoomStep)),
                Btn("Fit", "skills-tool", () => { var r = canvas.contentRect; Frame(r, nodes); Apply(); }));
            canvas.Add(tools);
            canvas.Add(Lbl("Drag to move · scroll to zoom", "muted skills-hint"));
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
                    // A plain line between the two nodes: links work both ways now (entry points), so no arrowheads.
                    bool bothOwned = lit && SkillTree.Rank(ranks, to.Id) > 0;
                    lit |= SkillTree.Rank(ranks, to.Id) > 0;
                    var a = Edge(from, Centre(to));
                    var b = Edge(to, Centre(from));
                    var col = lit ? new Color(0.94f, 0.71f, 0.29f, bothOwned ? 1f : 0.7f) : new Color(0.4f, 0.42f, 0.48f);
                    p.strokeColor = col; p.lineWidth = lit ? 3 : 2;
                    p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
                }
        }

        private static VisualElement Details(RunState run, string selected, DefLookup getDef, Handlers h)
        {
            var d = El("skills-details");
            var n = selected != null ? Skills.Get(selected) : null;
            if (n == null)
            {
                d.Add(Lbl("Skills", "d-title"));
                d.Add(Lbl("Click a skill to see what it does. Gold lines lead from skills you own.", "muted wrap"));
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
                if (n.Requires.Length > 0)
                    d.Add(Lbl(SkillTree.IsEntryPoint(n, ranks, ok)
                        ? "Entry point: you have the items, so you can learn it without the skills above, then work back into the tree from here."
                        : "Entry point: with these items you can learn it without the skills it needs.", "muted wrap"));
            }

            var err = Run.CanBuySkill(run, n.Id, getDef);
            var cost = SkillTree.NextCost(n, ranks);
            if (cost != null)
            {
                var buy = Btn(rank > 0 ? $"Upgrade · {cost} XP" : $"Learn · {cost} XP", "primary skills-buy", () => h.Buy(n.Id));
                buy.SetEnabled(err == SkillTree.Failure.None);
                d.Add(buy);
                string why = err == SkillTree.Failure.Locked ? "Own every skill it needs, or a skill linked below it, first."
                    : err == SkillTree.Failure.Condition ? "The unlock condition isn't met yet."
                    : err == SkillTree.Failure.Xp ? $"Needs {cost} XP; you have {run.xp}." : "";
                if (why.Length > 0) d.Add(Lbl(why, "muted wrap"));
            }
            return d;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static GridBattle.UI.Ui;

namespace GridBattle.UI
{
    /// <summary>
    /// The run's talent tree, drawn in the overlay: More HP on the left opening three branches (bows, blades,
    /// shields), with lines linking each talent to its neighbours; the small steps are drawn smaller. The selected talent and its Learn button sit below.
    /// </summary>
    public static class TalentPanel
    {
        public sealed class Handlers
        {
            public Action<string> Select, Learn;
            public Action Close;
        }

        private const float NodeW = 156, NodeH = 144, MinorW = 112, MinorH = 144, GapX = 18, GapY = 28;
        private const int Rows = 3;
        private const float TreeH = Rows * NodeH + (Rows - 1) * GapY;

        /// <summary>Column widths, left to right: narrow for the root and the small steps.</summary>
        private static readonly float[] ColumnW = Talents.Slots.GroupBy(s => s.Column).OrderBy(g => g.Key).Select(g => g.Max(WidthOf)).ToArray();
        private static readonly float TreeW = ColumnW.Sum() + (ColumnW.Length - 1) * GapX;
        private static bool Small(TalentSlotDef s) => s.Minor || s.Id == Talents.Root;
        private static float WidthOf(TalentSlotDef s) => Small(s) ? MinorW : NodeW;

        public static string BranchName(TalentBranch b) => b == TalentBranch.Root ? "Talent" : b + " talent";

        public static string Initials(string name)
        {
            var words = name.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);
            return words.Length >= 2 ? $"{char.ToUpperInvariant(words[0][0])}{char.ToUpperInvariant(words[1][0])}" : name.Substring(0, Math.Min(2, name.Length));
        }

        private static int RowOf(TalentBranch b) => b == TalentBranch.Bows ? 0 : b == TalentBranch.Shields ? 2 : 1;
        private static Rect RectOf(TalentSlotDef s)
        {
            float h = Small(s) ? MinorH : NodeH;
            return new Rect(ColumnW.Take(s.Column).Sum() + s.Column * GapX, RowOf(s.Branch) * (NodeH + GapY) + (NodeH - h) / 2, WidthOf(s), h);
        }

        public static void Show(VisualElement overlay, RunState run, string selected, DefLookup getDef, Handlers h)
        {
            overlay.Clear();
            Ui.Show(overlay, true);
            var modal = El("modal skills talents");

            var head = El("skills-head", Lbl("Talents", "modal-title skills-title"),
                Lbl("Win fights for XP: 1 for a fight, 2 for an elite. Learn anything linked to a talent you own. Two talents in each branch change every run, and all of them reset when it ends.", "muted skills-sub"));
            head.Add(El("spacer"));
            head.Add(Lbl($"{run.xp} XP", "skills-xp" + (run.xp > 0 ? " has" : "")));
            head.Add(Btn("Close  ✕", "skills-close", () => h.Close()));
            modal.Add(head);

            var canvas = El("skills-canvas");
            var content = El("skills-content");
            content.pickingMode = PickingMode.Ignore;
            content.style.width = TreeW;
            content.style.height = TreeH;
            content.style.transformOrigin = new TransformOrigin(0, 0, 0);
            canvas.Add(content);

            var lines = El("skills-lines");
            lines.pickingMode = PickingMode.Ignore;
            var ownedSlots = new HashSet<string>(run.talents.Select(id => Talents.SlotOf(id)?.Id));
            lines.generateVisualContent += ctx => DrawLinks(ctx, ownedSlots);
            content.Add(lines);

            for (int i = 0; i < Talents.Slots.Length && i < run.talentsOffered.Count; i++)
            {
                var slot = Talents.Slots[i];
                string id = run.talentsOffered[i];
                var t = Talents.Get(id);
                var can = Run.CanLearn(run, id);
                string state = can == Talents.Failure.Owned ? "owned" : can == Talents.Failure.None ? "buyable" : can == Talents.Failure.Xp ? "open" : "locked";
                var node = new Button(() => h.Select(id)) { text = "" };
                AddClasses(node, "skill-node talent-node " + (Small(slot) ? "minor " : "") + "branch-" + slot.Look.ToString().ToLowerInvariant() + " " + state + (id == selected ? " selected" : ""));
                var r = RectOf(slot);
                node.style.left = r.x;
                node.style.top = r.y;
                node.style.width = r.width;
                node.style.height = r.height;
                // Small nodes are too narrow for the name and cost side by side, so their cost goes at the bottom.
                var cost = Lbl(can == Talents.Failure.Owned ? "✓" : $"{slot.Cost} XP", "talent-cost");
                node.Add(El("talent-head", Lbl(t.Name, "skill-name"), Small(slot) ? null : cost));
                node.Add(Lbl(t.Text, "talent-text wrap"));
                if (Small(slot)) node.Add(cost);
                foreach (var c in node.Children()) c.pickingMode = PickingMode.Ignore;
                content.Add(node);
            }

            // Fit the whole tree, centred.
            canvas.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var c = canvas.contentRect;
                if (c.width < 10 || c.height < 10) return;
                float z = Mathf.Min(1.25f, (c.width - 32) / TreeW, (c.height - 32) / TreeH);
                content.style.scale = new Scale(new Vector3(z, z, 1));
                content.style.left = (c.width - TreeW * z) / 2;
                content.style.top = (c.height - TreeH * z) / 2;
            });
            modal.Add(canvas);
            modal.Add(Details(run, selected, getDef, h));
            overlay.Add(modal);
        }

        private static void DrawLinks(MeshGenerationContext ctx, HashSet<string> ownedSlots)
        {
            var p = ctx.painter2D;
            foreach (var from in Talents.Slots)
                foreach (var id in from.Links)
                {
                    var to = Talents.Slot(id);
                    Rect a = RectOf(from), b = RectOf(to);
                    bool vertical = from.Column == to.Column;
                    bool lit = ownedSlots.Contains(from.Id) || ownedSlots.Contains(to.Id);
                    p.strokeColor = lit ? new Color(0.94f, 0.71f, 0.29f) : new Color(0.42f, 0.44f, 0.51f);
                    p.lineWidth = lit ? 3 : 2;
                    p.BeginPath();
                    p.MoveTo(vertical ? new Vector2(a.center.x, a.yMax) : new Vector2(a.xMax, a.center.y));
                    p.LineTo(vertical ? new Vector2(b.center.x, b.yMin) : new Vector2(b.xMin, b.center.y));
                    p.Stroke();
                }
        }

        private static VisualElement Details(RunState run, string selected, DefLookup getDef, Handlers h)
        {
            var box = El("talent-details");
            var t = selected != null ? Talents.Get(selected) : null;
            if (t == null)
            {
                box.Add(Lbl("Click a talent to see it here.", "muted wrap"));
                return box;
            }
            var slot = Talents.SlotOf(selected);
            var text = El("talent-details-text", Lbl(t.Name, "talent-title branch-text-" + slot.Look.ToString().ToLowerInvariant()), Lbl(t.Text, "wrap skill-next"));
            if (slot.Options.Length > 1)
                text.Add(Lbl("Rolled for this run. It could have been " + string.Join(" or ", slot.Options.Where(o => o != selected).Select(o => Talents.Get(o).Name)) + ".", "muted wrap talent-rolled"));
            var (active, why) = Talents.Status(selected, run.board.grid, getDef);
            if (!active) text.Add(Lbl(why, "wrap skill-status off"));
            box.Add(text);

            var can = Run.CanLearn(run, selected);
            if (can == Talents.Failure.Owned) { box.Add(Lbl("✓ Learned", "talent-learned")); return box; }
            var buy = Btn($"Learn · {slot.Cost} XP", "primary talent-learn", () => h.Learn(selected));
            buy.SetEnabled(can == Talents.Failure.None);
            string need = can == Talents.Failure.Locked ? "Learn a talent linked to it first."
                : can == Talents.Failure.Xp ? $"{slot.Cost - run.xp} more XP needed." : "";
            box.Add(El("talent-buy", buy, Lbl(need, "muted talent-need")));
            return box;
        }
    }
}

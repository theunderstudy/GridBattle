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
    /// shields), with arrows showing what each talent opens. The selected talent and its Learn button sit below.
    /// </summary>
    public static class TalentPanel
    {
        public sealed class Handlers
        {
            public Action<string> Select, Learn;
            public Action Close;
        }

        private const float NodeW = 208, NodeH = 114, GapX = 48, GapY = 40;
        private const int Columns = 5, Rows = 3;
        private const float TreeW = Columns * NodeW + (Columns - 1) * GapX, TreeH = Rows * NodeH + (Rows - 1) * GapY;

        public static string BranchName(TalentBranch b) => b == TalentBranch.Root ? "Talent" : b + " talent";

        public static string Initials(string name)
        {
            var words = name.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);
            return words.Length >= 2 ? $"{char.ToUpperInvariant(words[0][0])}{char.ToUpperInvariant(words[1][0])}" : name.Substring(0, Math.Min(2, name.Length));
        }

        private static int RowOf(TalentBranch b) => b == TalentBranch.Bows ? 0 : b == TalentBranch.Shields ? 2 : 1;
        private static Rect RectOf(TalentSlotDef s) => new Rect(s.Column * (NodeW + GapX), RowOf(s.Branch) * (NodeH + GapY), NodeW, NodeH);

        public static void Show(VisualElement overlay, RunState run, string selected, DefLookup getDef, Handlers h)
        {
            overlay.Clear();
            Ui.Show(overlay, true);
            var modal = El("modal skills talents");

            var head = El("skills-head", Lbl("Talents", "modal-title skills-title"),
                Lbl("Win fights for XP: 1 for a fight, 2 for an elite. Learn anything an arrow from an owned talent points to. The middle talents change every run, and all of them reset when it ends.", "muted skills-sub"));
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
            lines.generateVisualContent += ctx => DrawArrows(ctx, ownedSlots);
            content.Add(lines);

            for (int i = 0; i < Talents.Slots.Length && i < run.talentsOffered.Count; i++)
            {
                var slot = Talents.Slots[i];
                string id = run.talentsOffered[i];
                var t = Talents.Get(id);
                var can = Run.CanLearn(run, id);
                string state = can == Talents.Failure.Owned ? "owned" : can == Talents.Failure.None ? "buyable" : can == Talents.Failure.Xp ? "open" : "locked";
                var node = new Button(() => h.Select(id)) { text = "" };
                AddClasses(node, "skill-node talent-node branch-" + slot.Branch.ToString().ToLowerInvariant() + " " + state + (id == selected ? " selected" : ""));
                var r = RectOf(slot);
                node.style.left = r.x;
                node.style.top = r.y;
                node.style.width = r.width;
                node.style.height = r.height;
                node.Add(El("talent-head", Lbl(t.Name, "skill-name"), Lbl(can == Talents.Failure.Owned ? "✓" : $"{slot.Cost} XP", "talent-cost")));
                node.Add(Lbl(t.Text, "talent-text wrap"));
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

        private static void DrawArrows(MeshGenerationContext ctx, HashSet<string> ownedSlots)
        {
            var p = ctx.painter2D;
            foreach (var from in Talents.Slots)
                foreach (var id in from.Opens)
                {
                    var to = Talents.Slot(id);
                    Rect a = RectOf(from), b = RectOf(to);
                    bool vertical = from.Column == to.Column;
                    if (vertical && a.y > b.y) continue; // the two-way links are drawn once, with a head at each end
                    bool lit = ownedSlots.Contains(from.Id) || (vertical && ownedSlots.Contains(to.Id));
                    var start = vertical ? new Vector2(a.center.x, a.yMax + 4) : new Vector2(a.xMax + 4, a.center.y);
                    var end = vertical ? new Vector2(b.center.x, b.yMin - 4) : new Vector2(b.xMin - 4, b.center.y);
                    var col = lit ? new Color(0.94f, 0.71f, 0.29f) : new Color(0.42f, 0.44f, 0.51f);
                    var dir = (end - start).normalized;
                    p.strokeColor = col;
                    p.fillColor = col;
                    p.lineWidth = lit ? 3 : 2;
                    p.BeginPath();
                    p.MoveTo(vertical ? start + dir * 8 : start);
                    p.LineTo(end - dir * 8);
                    p.Stroke();
                    Head(p, end, dir);
                    if (vertical) Head(p, start, -dir);
                }
        }

        private static void Head(Painter2D p, Vector2 tip, Vector2 dir)
        {
            var side = new Vector2(-dir.y, dir.x);
            p.BeginPath();
            p.MoveTo(tip);
            p.LineTo(tip - dir * 11 + side * 6);
            p.LineTo(tip - dir * 11 - side * 6);
            p.ClosePath();
            p.Fill();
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
            var text = El("talent-details-text", Lbl(t.Name, "talent-title branch-text-" + slot.Branch.ToString().ToLowerInvariant()), Lbl(t.Text, "wrap skill-next"));
            if (slot.Options.Length > 1)
                text.Add(Lbl("Rolled for this run. It could have been " + string.Join(" or ", slot.Options.Where(o => o != selected).Select(o => Talents.Get(o).Name)) + ".", "muted wrap talent-rolled"));
            var (active, why) = Talents.Status(selected, run.board.grid, getDef);
            if (!active) text.Add(Lbl(why, "wrap skill-status off"));
            box.Add(text);

            var can = Run.CanLearn(run, selected);
            if (can == Talents.Failure.Owned) { box.Add(Lbl("✓ Learned", "talent-learned")); return box; }
            var buy = Btn($"Learn · {slot.Cost} XP", "primary talent-learn", () => h.Learn(selected));
            buy.SetEnabled(can == Talents.Failure.None);
            string need = can == Talents.Failure.Locked ? "Learn a talent that points to it first."
                : can == Talents.Failure.Xp ? $"{slot.Cost - run.xp} more XP needed." : "";
            box.Add(El("talent-buy", buy, Lbl(need, "muted talent-need")));
            return box;
        }
    }
}

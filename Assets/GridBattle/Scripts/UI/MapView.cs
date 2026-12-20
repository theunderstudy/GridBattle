using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static GridBattle.UI.Ui;

namespace GridBattle.UI
{
    /// <summary>
    /// PC map: the current step's choices sit at the bottom, and every later step stacks above it, running off
    /// the top of the screen. Dashed lines join each row to the next. Any node can be clicked for its details;
    /// only the current row can be travelled to.
    /// </summary>
    public sealed class MapView
    {
        public readonly VisualElement Root;
        private readonly VisualElement _rows;
        private readonly Lines _lines;
        /// <summary>Node circles per map row, bottom (current step) first, for drawing the lines.</summary>
        private readonly List<List<VisualElement>> _nodeRows = new List<List<VisualElement>>();
        /// <summary>Per drawn row: which nodes can be reached (current row only; null for later rows).</summary>
        private readonly List<List<bool>> _reachable = new List<List<bool>>();

        public MapView()
        {
            Root = El("map");
            _lines = new Lines(this);
            Root.Add(_lines);
            _rows = El("map-rows");
            Root.Add(_rows);
            _rows.RegisterCallback<GeometryChangedEvent>(_ => _lines.MarkDirtyRepaint());
            // Mouse wheel scrolls the map to reveal later steps above the top edge.
            Root.RegisterCallback<WheelEvent>(e =>
            {
                SetScroll(_scroll - e.delta.y * 40f);
                e.StopPropagation();
            });
        }

        private const float BottomPad = 8f;
        private float _scroll;
        private int _lastCurrent = -1;

        private void SetScroll(float value)
        {
            float overflow = _rows.layout.height - Root.layout.height + BottomPad * 2;
            float max = float.IsNaN(overflow) ? 0 : Mathf.Max(0, overflow);
            _scroll = Mathf.Clamp(value, 0, max);
            _rows.style.bottom = BottomPad - _scroll;
        }

        /// <param name="selStep">Selected node's map index (act-1)*StepsPerAct+step.</param>
        public void Render(RunState run, int selStep, int selIndex, Action<int, int> onSelect)
        {
            _rows.Clear();
            _nodeRows.Clear();
            _reachable.Clear();
            int current = (run.act - 1) * Run.StepsPerAct + run.step;
            if (current != _lastCurrent)
            {
                _lastCurrent = current;
                SetScroll(0);
            }
            for (int gs = current; gs < run.map.Count; gs++)
            {
                int act = gs / Run.StepsPerAct + 1;
                int stepInAct = gs % Run.StepsPerAct;
                // A heading wherever the descent reaches a new circle (or a new act).
                string label = Run.Template(act, stepInAct).Label;
                bool newCircle = gs == 0 || Run.CircleOf(act, stepInAct) != Run.CircleOf((gs - 1) / Run.StepsPerAct + 1, (gs - 1) % Run.StepsPerAct);
                if (gs != current && (stepInAct == 0 || newCircle)) _rows.Add(Lbl(label.ToUpperInvariant(), "map-act"));

                var row = El("map-row" + (gs == current ? " current" : ""));
                var circles = new List<VisualElement>();
                var choices = run.map[gs].choices;
                for (int i = 0; i < choices.Count; i++)
                {
                    var node = choices[i];
                    int step = gs, index = i;
                    var wrap = El("map-node-wrap");
                    var circle = Btn(Visuals.NodeGlyph(node.type), "map-node type-" + node.type.ToString().ToLowerInvariant(), () => onSelect(step, index));
                    if (gs == selStep && i == selIndex) circle.AddToClassList("selected");
                    if (gs == current && !Run.CanReach(run, i)) wrap.AddToClassList("unreachable");
                    wrap.Add(circle);
                    wrap.Add(Lbl(NodeName(node), "map-node-name"));
                    row.Add(wrap);
                    circles.Add(circle);
                }
                _nodeRows.Add(circles);
                _reachable.Add(gs == current ? Enumerable.Range(0, choices.Count).Select(k => Run.CanReach(run, k)).ToList() : null);
                _rows.Add(row);
            }
            _lines.MarkDirtyRepaint();
        }

        public static string NodeName(MapNode node)
        {
            switch (node.type)
            {
                case NodeType.Rest: return "Rest";
                case NodeType.Shop: return "Merchant";
                default: return node.HasEnemy ? Enemies.Get(node.enemyId).Name : node.type.ToString();
            }
        }

        /// <summary>Dashed connections between consecutive rows, drawn behind the nodes.</summary>
        private sealed class Lines : VisualElement
        {
            private readonly MapView _map;

            public Lines(MapView map)
            {
                _map = map;
                AddToClassList("map-lines");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            private void Draw(MeshGenerationContext ctx)
            {
                var p = ctx.painter2D;
                p.lineWidth = 2f;
                p.lineCap = LineCap.Round;
                for (int r = 0; r + 1 < _map._nodeRows.Count; r++)
                {
                    bool fromCurrent = r == 0;
                    p.strokeColor = fromCurrent ? new Color(0.94f, 0.71f, 0.29f, 0.55f) : new Color(0.75f, 0.78f, 0.88f, 0.22f);
                    var fromRow = _map._nodeRows[r];
                    var toRow = _map._nodeRows[r + 1];
                    for (int ia = 0; ia < fromRow.Count; ia++)
                    for (int ib = 0; ib < toRow.Count; ib++)
                    {
                        if (!Run.Connected(ia, fromRow.Count, ib, toRow.Count)) continue;
                        // From the current row, only paths you can still take.
                        if (fromCurrent && _map._reachable[0] != null && !_map._reachable[0][ia]) continue;
                        var a = fromRow[ia];
                        var b = toRow[ib];
                        var ba = a.worldBound;
                        var bb = b.worldBound;
                        if (float.IsNaN(ba.width) || float.IsNaN(bb.width) || ba.width <= 0 || bb.width <= 0) continue;
                        Vector2 from = this.WorldToLocal(new Vector2(ba.center.x, ba.yMin));
                        Vector2 to = this.WorldToLocal(new Vector2(bb.center.x, bb.yMax));
                        Dashed(p, from, to, 6f, 6f);
                    }
                }
            }

            private static void Dashed(Painter2D p, Vector2 from, Vector2 to, float dash, float gap)
            {
                float len = Vector2.Distance(from, to);
                if (len < 1f) return;
                var dir = (to - from) / len;
                p.BeginPath();
                for (float d = 4f; d < len - 4f; d += dash + gap)
                {
                    p.MoveTo(from + dir * d);
                    p.LineTo(from + dir * Mathf.Min(d + dash, len - 4f));
                }
                p.Stroke();
            }
        }
    }
}

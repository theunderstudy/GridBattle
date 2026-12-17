using System;
using System.Collections.Generic;
using System.Linq;
using GridBattle.Content;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GridBattle.EditorTools
{
    /// <summary>
    /// A simple node graph editor for the skill tree. Arrows run from a node to the nodes it unlocks; a node
    /// can only be bought once every node with an arrow into it is owned.
    ///
    /// Canvas: drag a node to move it. Drag from the dot under a node onto another node to add an arrow.
    /// Click an arrow to select it. Delete removes the selected node or arrow. Drag empty space (or middle-drag)
    /// to pan, scroll to zoom, F to frame everything. Right-click for create, duplicate and delete.
    /// Right panel: the selected node's fields. Everything supports Undo.
    /// </summary>
    public class SkillTreeEditorWindow : EditorWindow
    {
        public const string AssetPath = ContentExporter.Root + "/SkillTree.asset";
        private const float NodeW = 170, NodeH = 58, PortR = 6, Snap = 10;

        public static readonly Dictionary<SkillBranch, Color> BranchColors = new Dictionary<SkillBranch, Color>
        {
            { SkillBranch.Survival, new Color32(0xe0, 0x5a, 0x5a, 255) },
            { SkillBranch.Blades, new Color32(0x9b, 0x7c, 0xf0, 255) },
            { SkillBranch.Bows, new Color32(0x5c, 0xc0, 0x6a, 255) },
            { SkillBranch.Shields, new Color32(0x4a, 0xa3, 0xf0, 255) },
            { SkillBranch.Magic, new Color32(0xf0, 0x8a, 0x3c, 255) },
            { SkillBranch.Nature, new Color32(0x2f, 0xb8, 0x9a, 255) },
            { SkillBranch.Trinkets, new Color32(0xe8, 0xd0, 0x4a, 255) },
            { SkillBranch.Fortune, new Color32(0xd9, 0xa4, 0x41, 255) },
            { SkillBranch.Growth, new Color32(0x9a, 0x9e, 0xaa, 255) },
        };

        private SkillTreeAsset _tree;
        [SerializeField] private Vector2 _pan = new Vector2(40, 40);
        [SerializeField] private float _zoom = 1;
        [SerializeField] private int _selected = -1;
        // Selected arrow: _edgeTo requires _edgeFrom.
        [SerializeField] private string _edgeFrom, _edgeTo;

        private VisualElement _view, _content, _edges, _inspector;
        private Label _stats;
        private readonly List<VisualElement> _nodeEls = new List<VisualElement>();

        private enum Drag { None, Pan, Move, Link }
        private Drag _drag;
        private Vector2 _dragStart, _dragOrigin, _linkEnd;
        private int _dragNode = -1;
        private bool _dragRecorded;

        [MenuItem("GridBattle/Skill Tree Editor %#k")]
        public static void Open() => GetWindow<SkillTreeEditorWindow>("Skill Tree");

        private void OnEnable() => Undo.undoRedoPerformed += OnUndoRedo;
        private void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;

        private void OnUndoRedo()
        {
            if (_view == null || _tree == null) return;
            if (_selected >= _tree.nodes.Count) _selected = -1;
            RebuildNodes();
            RenderInspector();
        }

        // ------------------------------------------------------------------ setup

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            _tree = LoadOrNull();
            if (_tree == null)
            {
                root.style.paddingLeft = root.style.paddingTop = 12;
                root.Add(new HelpBox("There's no skill tree asset yet.", HelpBoxMessageType.Info));
                root.Add(new Button(() => { CreateAsset(); CreateGUI(); }) { text = "Create skill tree" });
                return;
            }

            var bar = new Toolbar();
            bar.Add(new ToolbarButton(() => AddNode(ViewCentre())) { text = "Add node" });
            bar.Add(new ToolbarButton(FrameAll) { text = "Frame all (F)" });
            bar.Add(new ToolbarSpacer { flex = true });
            _stats = new Label { style = { unityTextAlign = TextAnchor.MiddleRight, marginRight = 8 } };
            bar.Add(_stats);
            bar.Add(new ToolbarButton(() => { Selection.activeObject = _tree; EditorGUIUtility.PingObject(_tree); }) { text = "Asset" });
            root.Add(bar);

            var split = new TwoPaneSplitView(1, 330, TwoPaneSplitViewOrientation.Horizontal);
            root.Add(split);

            _view = new VisualElement { focusable = true, style = { flexGrow = 1, overflow = Overflow.Hidden, backgroundColor = new Color(0.13f, 0.135f, 0.15f) } };
            _view.generateVisualContent += DrawGrid;
            _content = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0, top = 0, width = 1, height = 1, transformOrigin = new TransformOrigin(0, 0) } };
            _edges = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0, top = 0, width = 1, height = 1 } };
            _edges.generateVisualContent += DrawEdges;
            _content.Add(_edges);
            _view.Add(_content);
            _view.Add(new Label("Drag a node's dot onto another node to add an arrow · Delete removes · Scroll to zoom · Right-click for more")
            {
                pickingMode = PickingMode.Ignore,
                style = { position = Position.Absolute, left = 8, bottom = 6, fontSize = 11, color = new Color(0.6f, 0.62f, 0.68f) }
            });
            split.Add(_view);

            _inspector = new ScrollView { style = { paddingLeft = 8, paddingRight = 8, paddingTop = 6 } };
            split.Add(_inspector);

            _view.RegisterCallback<PointerDownEvent>(OnPointerDown);
            _view.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            _view.RegisterCallback<PointerUpEvent>(OnPointerUp);
            _view.RegisterCallback<WheelEvent>(OnWheel);
            _view.RegisterCallback<KeyDownEvent>(OnKey);

            RebuildNodes();
            ApplyTransform();
            RenderInspector();
        }

        private static SkillTreeAsset LoadOrNull()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(ContentExporter.DatabasePath);
            if (db != null && db.skillTree != null) return db.skillTree;
            return AssetDatabase.LoadAssetAtPath<SkillTreeAsset>(AssetPath);
        }

        private static void CreateAsset()
        {
            var tree = CreateInstance<SkillTreeAsset>();
            AssetDatabase.CreateAsset(tree, AssetPath);
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(ContentExporter.DatabasePath);
            if (db != null) { db.skillTree = tree; EditorUtility.SetDirty(db); }
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ nodes

        private void RebuildNodes()
        {
            foreach (var el in _nodeEls) el.RemoveFromHierarchy();
            _nodeEls.Clear();
            for (int i = 0; i < _tree.nodes.Count; i++)
            {
                var el = NodeElement(_tree.nodes[i], i == _selected);
                _content.Add(el);
                _nodeEls.Add(el);
            }
            _edges.MarkDirtyRepaint();
            var defs = _tree.ToDefs();
            var problems = SkillTree.Validate(defs);
            _stats.text = $"{defs.Count} nodes · {SkillTree.TotalCost(defs):N0} XP to own all" + (problems.Count > 0 ? $" · ⚠ {problems.Count} problem{(problems.Count == 1 ? "" : "s")}" : "");
            _stats.style.color = problems.Count > 0 ? new Color(1f, 0.7f, 0.3f) : StyleKeyword.Null;
            _stats.tooltip = string.Join("\n", problems);
        }

        private VisualElement NodeElement(SkillNodeData n, bool selected)
        {
            var c = BranchColors[n.branch];
            var el = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                style =
                {
                    position = Position.Absolute, left = n.position.x, top = n.position.y, width = NodeW, height = NodeH,
                    backgroundColor = new Color(c.r * 0.28f, c.g * 0.28f, c.b * 0.28f),
                    borderTopLeftRadius = 7, borderTopRightRadius = 7, borderBottomLeftRadius = 7, borderBottomRightRadius = 7,
                    paddingLeft = 6, paddingRight = 6, paddingTop = 5, alignItems = Align.Center,
                }
            };
            float bw = selected ? 3 : n.keystone ? 2.5f : 1.5f;
            var bc = selected ? new Color(1f, 0.85f, 0.3f) : c;
            el.style.borderTopWidth = el.style.borderBottomWidth = el.style.borderLeftWidth = el.style.borderRightWidth = bw;
            el.style.borderTopColor = el.style.borderBottomColor = el.style.borderLeftColor = el.style.borderRightColor = bc;

            bool root = n.requires == null || n.requires.Count == 0;
            string mark = n.keystone ? "◆ " : root ? "★ " : "";
            el.Add(new Label(mark + (string.IsNullOrEmpty(n.displayName) ? n.id : n.displayName))
            {
                pickingMode = PickingMode.Ignore,
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 12, color = Color.white, overflow = Overflow.Hidden, maxWidth = NodeW - 12 }
            });
            var costs = n.costs ?? Array.Empty<int>();
            el.Add(new Label(costs.Length == 1 ? $"{costs[0]} XP" : $"{costs.Length} ranks · {string.Join("/", costs)} XP")
                { pickingMode = PickingMode.Ignore, style = { fontSize = 10, color = new Color(0.82f, 0.84f, 0.88f) } });
            el.Add(new Label(n.branch.ToString()) { pickingMode = PickingMode.Ignore, style = { fontSize = 9, color = c } });

            var port = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                tooltip = "Drag onto a node to make it require this one",
                style =
                {
                    position = Position.Absolute, left = NodeW / 2 - PortR - bw, bottom = -PortR - bw, width = PortR * 2, height = PortR * 2,
                    backgroundColor = c, borderTopLeftRadius = PortR, borderTopRightRadius = PortR, borderBottomLeftRadius = PortR, borderBottomRightRadius = PortR,
                }
            };
            el.Add(port);
            return el;
        }

        private int NodeAt(Vector2 p)
        {
            for (int i = _tree.nodes.Count - 1; i >= 0; i--)
                if (new Rect(_tree.nodes[i].position, new Vector2(NodeW, NodeH)).Contains(p)) return i;
            return -1;
        }

        private int PortAt(Vector2 p)
        {
            for (int i = _tree.nodes.Count - 1; i >= 0; i--)
                if (Vector2.Distance(p, Port(_tree.nodes[i])) <= PortR + 4 / _zoom) return i;
            return -1;
        }

        private static Vector2 Port(SkillNodeData n) => n.position + new Vector2(NodeW / 2, NodeH);
        private static Vector2 Centre(SkillNodeData n) => n.position + new Vector2(NodeW / 2, NodeH / 2);

        /// <summary>Where the line from the centre towards <paramref name="towards"/> leaves the node's box.</summary>
        private static Vector2 Edge(SkillNodeData n, Vector2 towards)
        {
            var c = Centre(n);
            var d = towards - c;
            if (d.sqrMagnitude < 0.01f) return c;
            float tx = Mathf.Abs(d.x) > 0.001f ? (NodeW / 2 + 4) / Mathf.Abs(d.x) : float.MaxValue;
            float ty = Mathf.Abs(d.y) > 0.001f ? (NodeH / 2 + 4) / Mathf.Abs(d.y) : float.MaxValue;
            return c + d * Mathf.Min(tx, ty);
        }

        private SkillNodeData Find(string id) => _tree.nodes.FirstOrDefault(n => n.id == id);

        // ------------------------------------------------------------------ drawing

        private void DrawGrid(MeshGenerationContext ctx)
        {
            var r = _view.contentRect;
            var p = ctx.painter2D;
            float step = 50 * _zoom;
            if (step < 12) return;
            p.strokeColor = new Color(1, 1, 1, 0.04f);
            p.lineWidth = 1;
            p.BeginPath();
            for (float x = _pan.x % step; x < r.width; x += step) { p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x, r.height)); }
            for (float y = _pan.y % step; y < r.height; y += step) { p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(r.width, y)); }
            p.Stroke();
        }

        private void DrawEdges(MeshGenerationContext ctx)
        {
            if (_tree == null) return;
            var p = ctx.painter2D;
            foreach (var to in _tree.nodes)
            {
                if (to.requires == null) continue;
                foreach (var fromId in to.requires)
                {
                    var from = Find(fromId);
                    if (from == null) continue;
                    bool sel = fromId == _edgeFrom && to.id == _edgeTo;
                    var a = Edge(from, Centre(to));
                    var b = Edge(to, Centre(from));
                    var col = sel ? new Color(1f, 0.85f, 0.3f) : BranchColors[from.branch];
                    Arrow(p, a, b, col, sel ? 3.5f : 2f);
                }
            }
            if (_drag == Drag.Link && _dragNode >= 0)
                Arrow(p, Port(_tree.nodes[_dragNode]), _linkEnd, new Color(1, 1, 1, 0.8f), 2f);
        }

        private static void Arrow(Painter2D p, Vector2 a, Vector2 b, Color col, float width)
        {
            var dir = (b - a).normalized;
            if (dir == Vector2.zero) return;
            var side = new Vector2(-dir.y, dir.x);
            p.strokeColor = col;
            p.fillColor = col;
            p.lineWidth = width;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b - dir * 8);
            p.Stroke();
            p.BeginPath();
            p.MoveTo(b);
            p.LineTo(b - dir * 11 + side * 6);
            p.LineTo(b - dir * 11 - side * 6);
            p.ClosePath();
            p.Fill();
        }

        private void ApplyTransform()
        {
            _content.style.translate = new Translate(_pan.x, _pan.y);
            _content.style.scale = new Scale(new Vector3(_zoom, _zoom, 1));
            _view.MarkDirtyRepaint();
        }

        // ------------------------------------------------------------------ input

        private Vector2 ToContent(Vector2 local) => (local - _pan) / _zoom;
        private Vector2 ViewCentre() => ToContent(_view.contentRect.size / 2) - new Vector2(NodeW / 2, NodeH / 2);

        private void OnPointerDown(PointerDownEvent e)
        {
            _view.Focus();
            var p = ToContent(e.localPosition);
            if (e.button == 2 || (e.button == 0 && e.altKey)) { BeginPan(e); return; }
            if (e.button == 1) { ContextMenu(p); e.StopPropagation(); return; }
            if (e.button != 0) return;

            int port = PortAt(p);
            if (port >= 0)
            {
                _drag = Drag.Link; _dragNode = port; _linkEnd = p;
                _view.CapturePointer(e.pointerId);
                return;
            }
            int node = NodeAt(p);
            if (node >= 0)
            {
                SelectNode(node);
                _drag = Drag.Move; _dragNode = node; _dragStart = p; _dragOrigin = _tree.nodes[node].position; _dragRecorded = false;
                _view.CapturePointer(e.pointerId);
                return;
            }
            var edge = EdgeAt(p);
            if (edge.HasValue) { SelectEdge(edge.Value.from, edge.Value.to); return; }
            SelectNode(-1);
            BeginPan(e);
        }

        private void BeginPan(IPointerEvent e)
        {
            _drag = Drag.Pan; _dragStart = e.localPosition; _dragOrigin = _pan;
            _view.CapturePointer(e.pointerId);
        }

        private void OnPointerMove(PointerMoveEvent e)
        {
            if (_drag == Drag.None) return;
            var p = ToContent(e.localPosition);
            switch (_drag)
            {
                case Drag.Pan:
                    _pan = _dragOrigin + ((Vector2)e.localPosition - _dragStart);
                    ApplyTransform();
                    break;
                case Drag.Move:
                    if (!_dragRecorded) { Undo.RecordObject(_tree, "Move skill node"); _dragRecorded = true; }
                    var pos = _dragOrigin + (p - _dragStart);
                    if (!e.shiftKey) pos = new Vector2(Mathf.Round(pos.x / Snap) * Snap, Mathf.Round(pos.y / Snap) * Snap);
                    _tree.nodes[_dragNode].position = pos;
                    _nodeEls[_dragNode].style.left = pos.x;
                    _nodeEls[_dragNode].style.top = pos.y;
                    _edges.MarkDirtyRepaint();
                    break;
                case Drag.Link:
                    _linkEnd = p;
                    _edges.MarkDirtyRepaint();
                    break;
            }
        }

        private void OnPointerUp(PointerUpEvent e)
        {
            if (_drag == Drag.None) return;
            var p = ToContent(e.localPosition);
            if (_drag == Drag.Move && _dragRecorded) EditorUtility.SetDirty(_tree);
            if (_drag == Drag.Link)
            {
                int target = NodeAt(p);
                if (target >= 0 && target != _dragNode) Link(_dragNode, target);
            }
            _drag = Drag.None;
            _dragNode = -1;
            _view.ReleasePointer(e.pointerId);
            _edges.MarkDirtyRepaint();
        }

        private void OnWheel(WheelEvent e)
        {
            float old = _zoom;
            _zoom = Mathf.Clamp(_zoom * (e.delta.y > 0 ? 0.9f : 1.1f), 0.25f, 2f);
            // Keep the point under the cursor still.
            Vector2 m = e.localMousePosition;
            _pan = m - (m - _pan) * (_zoom / old);
            ApplyTransform();
            e.StopPropagation();
        }

        private void OnKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace)
            {
                if (_edgeFrom != null) RemoveEdge(_edgeFrom, _edgeTo);
                else if (_selected >= 0) DeleteNode(_selected);
                e.StopPropagation();
            }
            else if (e.keyCode == KeyCode.F) { FrameAll(); e.StopPropagation(); }
            else if (e.keyCode == KeyCode.D && (e.ctrlKey || e.commandKey) && _selected >= 0) { DuplicateNode(_selected); e.StopPropagation(); }
        }

        private (string from, string to)? EdgeAt(Vector2 p)
        {
            float best = 7 / _zoom;
            (string, string)? hit = null;
            foreach (var to in _tree.nodes)
                foreach (var fromId in to.requires ?? new List<string>())
                {
                    var from = Find(fromId);
                    if (from == null) continue;
                    var a = Edge(from, Centre(to));
                    var b = Edge(to, Centre(from));
                    float d = DistToSegment(p, a, b);
                    if (d < best) { best = d; hit = (fromId, to.id); }
                }
            return hit;
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 0.0001f ? 0 : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        private void ContextMenu(Vector2 p)
        {
            var menu = new GenericMenu();
            int node = NodeAt(p);
            if (node >= 0)
            {
                SelectNode(node);
                menu.AddItem(new GUIContent("Duplicate"), false, () => DuplicateNode(node));
                menu.AddItem(new GUIContent("Remove arrows in"), false, () => ClearLinks(node, true, false));
                menu.AddItem(new GUIContent("Remove arrows out"), false, () => ClearLinks(node, false, true));
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("Delete"), false, () => DeleteNode(node));
            }
            else
            {
                var edge = EdgeAt(p);
                if (edge.HasValue)
                {
                    SelectEdge(edge.Value.from, edge.Value.to);
                    menu.AddItem(new GUIContent("Delete arrow"), false, () => RemoveEdge(edge.Value.from, edge.Value.to));
                }
                else
                {
                    var at = p - new Vector2(NodeW / 2, NodeH / 2);
                    foreach (SkillBranch b in Enum.GetValues(typeof(SkillBranch)))
                    {
                        var branch = b;
                        menu.AddItem(new GUIContent("Create node/" + branch), false, () => AddNode(at, branch));
                    }
                    menu.AddItem(new GUIContent("Frame all"), false, FrameAll);
                }
            }
            menu.ShowAsContext();
        }

        // ------------------------------------------------------------------ edits

        private void SelectNode(int i)
        {
            _edgeFrom = _edgeTo = null;
            if (_selected == i) { _edges.MarkDirtyRepaint(); return; }
            _selected = i;
            RebuildNodes();
            RenderInspector();
        }

        private void SelectEdge(string from, string to)
        {
            _selected = -1;
            _edgeFrom = from; _edgeTo = to;
            RebuildNodes();
            RenderInspector();
        }

        private void AddNode(Vector2 at, SkillBranch branch = SkillBranch.Survival)
        {
            Undo.RecordObject(_tree, "Add skill node");
            string id = UniqueId("new_skill");
            _tree.nodes.Add(new SkillNodeData { id = id, displayName = "New skill", branch = branch, costs = new[] { 10 }, position = SnapPos(at) });
            EditorUtility.SetDirty(_tree);
            _selected = _tree.nodes.Count - 1;
            _edgeFrom = _edgeTo = null;
            RebuildNodes();
            RenderInspector();
        }

        private void DuplicateNode(int i)
        {
            var src = _tree.nodes[i];
            Undo.RecordObject(_tree, "Duplicate skill node");
            var copy = JsonUtility.FromJson<SkillNodeData>(JsonUtility.ToJson(src));
            copy.id = UniqueId(src.id);
            copy.displayName = src.displayName + " (copy)";
            copy.position = src.position + new Vector2(30, 30);
            _tree.nodes.Add(copy);
            EditorUtility.SetDirty(_tree);
            _selected = _tree.nodes.Count - 1;
            RebuildNodes();
            RenderInspector();
        }

        private void DeleteNode(int i)
        {
            var id = _tree.nodes[i].id;
            Undo.RecordObject(_tree, "Delete skill node");
            _tree.nodes.RemoveAt(i);
            foreach (var n in _tree.nodes) n.requires?.RemoveAll(r => r == id);
            EditorUtility.SetDirty(_tree);
            _selected = -1;
            RebuildNodes();
            RenderInspector();
        }

        private void Link(int from, int to)
        {
            var f = _tree.nodes[from];
            var t = _tree.nodes[to];
            t.requires ??= new List<string>();
            if (t.requires.Contains(f.id)) return;
            // Refuse arrows that would make a loop: such nodes could never be bought.
            var test = _tree.ToDefs();
            test[to].Requires = test[to].Requires.Concat(new[] { f.id }).ToArray();
            if (SkillTree.Validate(test).Any(pr => pr.StartsWith("Cycle")))
            {
                ShowNotification(new GUIContent("That arrow would make a loop"));
                return;
            }
            Undo.RecordObject(_tree, "Add skill arrow");
            t.requires.Add(f.id);
            EditorUtility.SetDirty(_tree);
            SelectEdge(f.id, t.id);
        }

        private void RemoveEdge(string from, string to)
        {
            var t = Find(to);
            if (t == null) return;
            Undo.RecordObject(_tree, "Remove skill arrow");
            t.requires.Remove(from);
            EditorUtility.SetDirty(_tree);
            _edgeFrom = _edgeTo = null;
            RebuildNodes();
            RenderInspector();
        }

        private void ClearLinks(int i, bool incoming, bool outgoing)
        {
            var n = _tree.nodes[i];
            Undo.RecordObject(_tree, "Remove skill arrows");
            if (incoming) n.requires?.Clear();
            if (outgoing) foreach (var o in _tree.nodes) o.requires?.RemoveAll(r => r == n.id);
            EditorUtility.SetDirty(_tree);
            RebuildNodes();
            RenderInspector();
        }

        private void RenameId(SkillNodeData n, string newId)
        {
            newId = (newId ?? "").Trim();
            if (newId.Length == 0 || newId == n.id) return;
            if (Find(newId) != null) { ShowNotification(new GUIContent($"\"{newId}\" is already used")); RenderInspector(); return; }
            Undo.RecordObject(_tree, "Rename skill node");
            foreach (var o in _tree.nodes)
                if (o.requires != null) for (int k = 0; k < o.requires.Count; k++) if (o.requires[k] == n.id) o.requires[k] = newId;
            n.id = newId;
            EditorUtility.SetDirty(_tree);
            RebuildNodes();
            RenderInspector();
        }

        private string UniqueId(string baseId)
        {
            string id = baseId;
            for (int k = 2; Find(id) != null; k++) id = baseId + "_" + k;
            return id;
        }

        private static Vector2 SnapPos(Vector2 p) => new Vector2(Mathf.Round(p.x / Snap) * Snap, Mathf.Round(p.y / Snap) * Snap);

        private void FrameAll()
        {
            if (_tree.nodes.Count == 0 || _view == null) return;
            var min = new Vector2(_tree.nodes.Min(n => n.position.x), _tree.nodes.Min(n => n.position.y));
            var max = new Vector2(_tree.nodes.Max(n => n.position.x) + NodeW, _tree.nodes.Max(n => n.position.y) + NodeH);
            var size = _view.contentRect.size;
            if (size.x < 10 || size.y < 10) return;
            _zoom = Mathf.Clamp(Mathf.Min((size.x - 60) / (max.x - min.x), (size.y - 60) / (max.y - min.y)), 0.25f, 1.5f);
            _pan = size / 2 - (min + max) / 2 * _zoom;
            ApplyTransform();
        }

        // ------------------------------------------------------------------ inspector

        private void RenderInspector()
        {
            if (_inspector == null) return;
            _inspector.Clear();

            if (_edgeFrom != null)
            {
                var f = Find(_edgeFrom); var t = Find(_edgeTo);
                _inspector.Add(Title("Arrow"));
                _inspector.Add(new Label($"{f?.displayName ?? _edgeFrom}  →  {t?.displayName ?? _edgeTo}") { style = { marginBottom = 4 } });
                _inspector.Add(Muted($"{t?.displayName} can only be bought once {f?.displayName} is owned (along with anything else pointing into it)."));
                _inspector.Add(new Button(() => RemoveEdge(_edgeFrom, _edgeTo)) { text = "Delete arrow" });
                return;
            }

            if (_selected < 0 || _selected >= _tree.nodes.Count)
            {
                _inspector.Add(Title("Skill tree"));
                _inspector.Add(Muted("Click a node to edit it. Arrows run from a node to the nodes it unlocks; a node needs every node pointing into it to be owned first. ★ = starting node (nothing points in), ◆ = keystone."));
                var problems = SkillTree.Validate(_tree.ToDefs());
                if (problems.Count == 0) _inspector.Add(new HelpBox("No problems found.", HelpBoxMessageType.Info));
                else foreach (var pr in problems) _inspector.Add(new HelpBox(pr, HelpBoxMessageType.Warning));
                _inspector.Add(Title("Branches"));
                foreach (SkillBranch b in Enum.GetValues(typeof(SkillBranch)))
                {
                    var defs = _tree.nodes.Where(n => n.branch == b).ToList();
                    _inspector.Add(new Label($"{b}: {defs.Count} nodes · {defs.Sum(n => (n.costs ?? Array.Empty<int>()).Sum())} XP") { style = { color = BranchColors[b] } });
                }
                return;
            }

            var node = _tree.nodes[_selected];
            int index = _selected;
            var so = new SerializedObject(_tree);
            var prop = so.FindProperty("nodes").GetArrayElementAtIndex(index);

            _inspector.Add(Title(string.IsNullOrEmpty(node.displayName) ? node.id : node.displayName));
            var idField = new TextField("Id") { value = node.id, isDelayed = true, tooltip = "Stable id used by saves. Renaming updates every arrow." };
            idField.RegisterValueChangedCallback(e => RenameId(node, e.newValue));
            _inspector.Add(idField);

            var fields = new VisualElement();
            foreach (var name in new[] { "displayName", "branch", "keystone", "effect", "costs", "values", "description", "condition", "conditionCount" })
                fields.Add(new PropertyField(prop.FindPropertyRelative(name)));
            fields.Bind(so);
            // Name, branch, keystone and cost edits show on the canvas straight away. The tracker lives on this
            // container so it goes away with it when the panel is redrawn.
            fields.TrackSerializedObjectValue(so, _ => RebuildNodes());
            _inspector.Add(fields);

            _inspector.Add(Title("Requires (all of these)"));
            if (node.requires == null || node.requires.Count == 0) _inspector.Add(Muted("Nothing: this is a starting node."));
            else
                foreach (var r in node.requires.ToList())
                {
                    var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                    var other = Find(r);
                    row.Add(new Label(other != null ? $"{other.displayName}  ({r})" : $"{r}  (missing)") { style = { flexGrow = 1, color = other != null ? BranchColors[other.branch] : Color.red } });
                    string rr = r;
                    row.Add(new Button(() => RemoveEdge(rr, node.id)) { text = "×", tooltip = "Remove this arrow" });
                    _inspector.Add(row);
                }
            var choices = _tree.nodes.Where(o => o != node && !(node.requires?.Contains(o.id) ?? false)).OrderBy(o => o.branch).ThenBy(o => o.displayName).ToList();
            if (choices.Count > 0)
            {
                var add = new PopupField<string>("Add requirement", new List<string> { "—" }.Concat(choices.Select(o => $"{o.branch}/{o.displayName}")).ToList(), 0);
                add.RegisterValueChangedCallback(e =>
                {
                    int k = add.index - 1;
                    if (k >= 0) Link(_tree.nodes.IndexOf(choices[k]), index);
                    _selected = index;
                    _edgeFrom = _edgeTo = null;
                    RebuildNodes();
                    RenderInspector();
                });
                _inspector.Add(add);
            }

            var unlocks = _tree.nodes.Where(o => o.requires != null && o.requires.Contains(node.id)).ToList();
            _inspector.Add(Title("Unlocks"));
            _inspector.Add(unlocks.Count == 0 ? Muted("Nothing.") : new Label(string.Join(", ", unlocks.Select(o => o.displayName))) { style = { whiteSpace = WhiteSpace.Normal } });

            _inspector.Add(new Button(() => DeleteNode(index)) { text = "Delete node", style = { marginTop = 12 } });
        }

        private static Label Title(string text) => new Label(text) { style = { fontSize = 14, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 10, marginBottom = 4 } };
        private static Label Muted(string text) => new Label(text) { style = { whiteSpace = WhiteSpace.Normal, color = new Color(0.68f, 0.7f, 0.75f), marginBottom = 6 } };
    }
}

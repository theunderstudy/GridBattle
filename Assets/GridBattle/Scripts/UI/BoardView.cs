using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GridBattle.UI
{
    /// <summary>Renders the character grid and bench, and handles pointer drag and drop (mouse and touch).</summary>
    public sealed class BoardView
    {
        public event Action<MoveResult> Moved;
        public event Action<ItemRef?> Selected;

        private readonly VisualElement _grid;
        private readonly VisualElement _bench;
        private readonly VisualElement _dragLayer;
        private readonly DefLookup _getDef;
        private readonly Dictionary<ItemRef, Tile> _tiles = new Dictionary<ItemRef, Tile>();

        /// <summary>The rule for moving an item; the camp swaps in one that keeps the starting grid legal.</summary>
        public Func<BoardState, ItemRef, ContainerId, int, int, DefLookup, MoveResult> Move = Board.TryMove;

        private BoardState _state;
        private ItemRef? _selected;
        private float _cell = 64;

        public BoardView(VisualElement grid, VisualElement bench, VisualElement dragLayer, DefLookup getDef)
        {
            _grid = grid;
            _bench = bench;
            _dragLayer = dragLayer;
            _getDef = getDef;
            // Tapping empty space clears the selection.
            foreach (var c in new[] { grid, bench })
                c.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.target is VisualElement t && (t == c || t.ClassListContains("cell"))) Selected?.Invoke(null);
                });
        }

        public VisualElement ContainerEl(ContainerId id) => id == ContainerId.Grid ? _grid : _bench;
        public BoardState State => _state;
        public float Cell => _cell;
        private LoadoutPreview _gridPreview;

        /// <param name="gridPreview">Effective stats of the grid items (bonus damage on badges); optional.</param>
        public void Render(BoardState state, ItemRef? selected, float cell, LoadoutPreview gridPreview = null)
        {
            _gridPreview = gridPreview;
            _state = state;
            _selected = selected;
            _cell = cell;
            _tiles.Clear();
            RenderContainer(ContainerId.Grid);
            RenderContainer(ContainerId.Bench);
            ApplySelectionHighlights();
        }

        private void RenderContainer(ContainerId id)
        {
            var el = ContainerEl(id);
            var g = _state.Get(id);
            GridDraw.Cells(el, g, _cell);
            for (int i = 0; i < g.items.Count; i++)
            {
                var p = g.items[i];
                var r = new ItemRef(id, i);
                var preview = id == ContainerId.Grid && _gridPreview != null && i < _gridPreview.Items.Count ? _gridPreview.Items[i] : null;
                var tile = new Tile(ItemLevels.ForItem(p, _getDef), p.x, p.y, _cell, -1, p.Level, preview);
                tile.Root.AddManipulator(new TileDragger(this, r));
                _tiles[r] = tile;
                el.Add(tile.Root);
            }
        }

        private void ApplySelectionHighlights()
        {
            foreach (var t in _tiles.Values)
            {
                t.Root.RemoveFromClassList("selected");
                t.Root.RemoveFromClassList("adjacent");
            }
            if (_selected == null) return;
            var sel = _selected.Value;
            var item = Board.GetItem(_state, sel);
            if (item == null || !_tiles.TryGetValue(sel, out var tile)) return;
            tile.Root.AddToClassList("selected");
            if (sel.Container != ContainerId.Grid) return;
            var r = GridMath.RectOf(item, _getDef);
            for (int i = 0; i < _state.grid.items.Count; i++)
                if (i != sel.Index && GridMath.Adjacent(r, GridMath.RectOf(_state.grid.items[i], _getDef)))
                    _tiles[new ItemRef(ContainerId.Grid, i)].Root.AddToClassList("adjacent");
        }

        // ---------------- drag & drop ----------------

        // Clicking the selected item keeps it selected; click an empty cell to deselect.
        internal void Tap(ItemRef r) => Selected?.Invoke(r);

        internal void Drop(MoveResult result) => Moved?.Invoke(result);

        internal VisualElement DragLayer => _dragLayer;
        internal DefLookup GetDef => _getDef;

        internal struct DropTarget
        {
            public ContainerId Container;
            public int X, Y;
            public MoveResult Result;
        }

        /// <summary>Which container/cell a dragged item's top-left would snap to, or null when off both containers.</summary>
        internal DropTarget? FindTarget(ItemRef r, Vector2 pointer, Vector2 grabOffset)
        {
            var item = Board.GetItem(_state, r);
            return FindTarget(_getDef(item.defId), pointer, grabOffset, (cid, x, y) => Move(_state, r, cid, x, y, _getDef));
        }

        /// <summary>Drop target for an item that isn't on the board yet (a reward being dragged in).</summary>
        internal DropTarget? FindNewTarget(string defId, Vector2 pointer, Vector2 grabOffset) =>
            FindTarget(_getDef(defId), pointer, grabOffset, (cid, x, y) => Board.AddAt(_state, cid, defId, x, y, _getDef));

        private DropTarget? FindTarget(ItemDef def, Vector2 pointer, Vector2 grabOffset, Func<ContainerId, int, int, MoveResult> attempt)
        {
            foreach (var cid in new[] { ContainerId.Grid, ContainerId.Bench })
            {
                var el = ContainerEl(cid);
                var rect = el.worldBound;
                // A container that isn't on screen (e.g. the starting grid while the forge menu covers it) takes no drops.
                if (el.panel == null || float.IsNaN(rect.width) || rect.width <= 0) continue;
                var g = _state.Get(cid);
                float pad = _cell / 2; // forgiving edges: half a cell
                if (pointer.x < rect.xMin - pad || pointer.x > rect.xMax + pad || pointer.y < rect.yMin - pad || pointer.y > rect.yMax + pad) continue;
                // Convert to the container's local space (handles panel scaling).
                var local = el.WorldToLocal(pointer - grabOffset);
                int x = Mathf.Clamp(Mathf.RoundToInt((local.x - 2) / _cell), 0, g.width - def.W);
                int y = Mathf.Clamp(Mathf.RoundToInt((local.y - 2) / _cell), 0, g.height - def.H);
                return new DropTarget { Container = cid, X = x, Y = y, Result = attempt(cid, x, y) };
            }
            return null;
        }

        internal void ShowPreview(DropTarget t, ItemDef def)
        {
            ClearPreview();
            var el = ContainerEl(t.Container);
            var outline = Ui.El("drop-preview " + (t.Result != null ? "valid" : "invalid"));
            outline.pickingMode = PickingMode.Ignore;
            Ui.SetRect(outline, t.X, t.Y, def.W, def.H, _cell);
            el.Add(outline);

            // Show which grid items would be adjacent after the drop.
            if (t.Result == null || t.Container != ContainerId.Grid) return;
            var g = t.Result.State.grid;
            var moved = g.items[t.Result.Ref.Index];
            var mr = GridMath.RectOf(moved, _getDef);
            for (int i = 0; i < g.items.Count; i++)
            {
                if (i == t.Result.Ref.Index) continue;
                var r = GridMath.RectOf(g.items[i], _getDef);
                if (!GridMath.Adjacent(mr, r)) continue;
                var hint = Ui.El("adj-hint");
                hint.pickingMode = PickingMode.Ignore;
                Ui.SetRect(hint, r.X, r.Y, r.W, r.H, _cell);
                el.Add(hint);
            }
        }

        internal void ClearPreview()
        {
            foreach (var c in new[] { _grid, _bench })
                c.Query(className: "drop-preview").ToList().ForEach(e => e.RemoveFromHierarchy());
            foreach (var c in new[] { _grid, _bench })
                c.Query(className: "adj-hint").ToList().ForEach(e => e.RemoveFromHierarchy());
        }
    }

    /// <summary>Tap to select, drag past a small threshold to move. Works for mouse and touch.</summary>
    internal sealed class TileDragger : PointerManipulator
    {
        private const float DragThreshold = 6f;
        private readonly BoardView _view;
        private readonly ItemRef _ref;
        private int _pointerId = -1;
        private Vector2 _start;
        private Vector2 _grab;
        private bool _active;
        private VisualElement _ghost;
        private BoardView.DropTarget? _target;

        public TileDragger(BoardView view, ItemRef r)
        {
            _view = view;
            _ref = r;
            activators.Add(new ManipulatorActivationFilter { button = MouseButton.LeftMouse });
        }

        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerDownEvent>(OnDown);
            target.RegisterCallback<PointerMoveEvent>(OnMove);
            target.RegisterCallback<PointerUpEvent>(OnUp);
            target.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<PointerDownEvent>(OnDown);
            target.UnregisterCallback<PointerMoveEvent>(OnMove);
            target.UnregisterCallback<PointerUpEvent>(OnUp);
            target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        private void OnDown(PointerDownEvent e)
        {
            if (_pointerId >= 0 || !CanStartManipulation(e)) return;
            _pointerId = e.pointerId;
            _start = e.position;
            _grab = (Vector2)e.position - target.worldBound.position;
            _active = false;
            target.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (e.pointerId != _pointerId || !target.HasPointerCapture(e.pointerId)) return;
            Vector2 p = e.position;
            if (!_active)
            {
                if ((p - _start).magnitude < DragThreshold) return;
                BeginDrag();
            }
            var local = _view.DragLayer.WorldToLocal(p - _grab);
            _ghost.style.left = local.x;
            _ghost.style.top = local.y;

            var t = _view.FindTarget(_ref, p, _grab);
            bool same = t.HasValue && _target.HasValue && t.Value.Container == _target.Value.Container && t.Value.X == _target.Value.X && t.Value.Y == _target.Value.Y;
            if (same) return;
            _target = t;
            if (t.HasValue) _view.ShowPreview(t.Value, _view.GetDef(Board.GetItem(_view.State, _ref).defId));
            else _view.ClearPreview();
            e.StopPropagation();
        }

        private void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != _pointerId) return;
            bool wasActive = _active;
            var result = _target?.Result;
            End();
            e.StopPropagation();
            if (!wasActive) _view.Tap(_ref);
            else if (result != null) _view.Drop(result);
            // Invalid drop: nothing changes; the tile reappears where it was.
        }

        private void OnCaptureOut(PointerCaptureOutEvent e)
        {
            if (_pointerId >= 0) End();
        }

        private void BeginDrag()
        {
            _active = true;
            var item = Board.GetItem(_view.State, _ref);
            _ghost = new Tile(ItemLevels.ForItem(item, _view.GetDef), 0, 0, _view.Cell, -1, item.Level).Root;
            _ghost.AddToClassList("ghost");
            _ghost.pickingMode = PickingMode.Ignore;
            _ghost.usageHints = UsageHints.DynamicTransform;
            _view.DragLayer.Add(_ghost);
            target.AddToClassList("dragging");
        }

        private void End()
        {
            int id = _pointerId;
            _pointerId = -1;
            _active = false;
            _target = null;
            _ghost?.RemoveFromHierarchy();
            _ghost = null;
            target.RemoveFromClassList("dragging");
            _view.ClearPreview();
            if (id >= 0 && target.HasPointerCapture(id)) target.ReleasePointer(id);
        }
    }

    /// <summary>
    /// Drags a reward tile onto the board: tap to inspect, drag past a small threshold to place it where it's
    /// dropped (grid or bench). Works for mouse and touch.
    /// </summary>
    public sealed class RewardDragger : PointerManipulator
    {
        private const float DragThreshold = 6f;
        private readonly BoardView _view;
        private readonly string _defId;
        private readonly Action _onTap;
        private readonly Action<ContainerId, int, int> _onDrop;
        private int _pointerId = -1;
        private Vector2 _start;
        private Vector2 _grab;
        private bool _active;
        private VisualElement _ghost;
        private BoardView.DropTarget? _target;

        public RewardDragger(BoardView view, string defId, Action onTap, Action<ContainerId, int, int> onDrop)
        {
            _view = view;
            _defId = defId;
            _onTap = onTap;
            _onDrop = onDrop;
            activators.Add(new ManipulatorActivationFilter { button = MouseButton.LeftMouse });
        }

        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerDownEvent>(OnDown);
            target.RegisterCallback<PointerMoveEvent>(OnMove);
            target.RegisterCallback<PointerUpEvent>(OnUp);
            target.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<PointerDownEvent>(OnDown);
            target.UnregisterCallback<PointerMoveEvent>(OnMove);
            target.UnregisterCallback<PointerUpEvent>(OnUp);
            target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        private void OnDown(PointerDownEvent e)
        {
            if (_pointerId >= 0 || !CanStartManipulation(e)) return;
            _pointerId = e.pointerId;
            _start = e.position;
            _active = false;
            target.CapturePointer(e.pointerId);
            e.StopPropagation();
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (e.pointerId != _pointerId || !target.HasPointerCapture(e.pointerId)) return;
            Vector2 p = e.position;
            if (!_active)
            {
                if ((p - _start).magnitude < DragThreshold) return;
                BeginDrag(p);
            }
            var local = _view.DragLayer.WorldToLocal(p - _grab);
            _ghost.style.left = local.x;
            _ghost.style.top = local.y;

            var t = _view.FindNewTarget(_defId, p, _grab);
            bool same = t.HasValue && _target.HasValue && t.Value.Container == _target.Value.Container && t.Value.X == _target.Value.X && t.Value.Y == _target.Value.Y;
            if (same) return;
            _target = t;
            if (t.HasValue) _view.ShowPreview(t.Value, _view.GetDef(_defId));
            else _view.ClearPreview();
            e.StopPropagation();
        }

        private void OnUp(PointerUpEvent e)
        {
            if (e.pointerId != _pointerId) return;
            bool wasActive = _active;
            var t = _target;
            End();
            e.StopPropagation();
            if (!wasActive) _onTap();
            else if (t.HasValue && t.Value.Result != null) _onDrop(t.Value.Container, t.Value.X, t.Value.Y);
            // Dropped off the board or on an invalid spot: the reward stays on offer.
        }

        private void OnCaptureOut(PointerCaptureOutEvent e)
        {
            if (_pointerId >= 0) End();
        }

        private void BeginDrag(Vector2 pointer)
        {
            _active = true;
            // The ghost is drawn at the board's cell size; keep the pointer at the same relative spot on it.
            var b = target.worldBound;
            float scale = b.width > 0 ? _view.Cell * _view.GetDef(_defId).W / b.width : 1;
            _grab = (pointer - b.position) * scale;
            _ghost = new Tile(_view.GetDef(_defId), 0, 0, _view.Cell).Root;
            _ghost.AddToClassList("ghost");
            _ghost.pickingMode = PickingMode.Ignore;
            _ghost.usageHints = UsageHints.DynamicTransform;
            _view.DragLayer.Add(_ghost);
            target.AddToClassList("dragging");
        }

        private void End()
        {
            int id = _pointerId;
            _pointerId = -1;
            _active = false;
            _target = null;
            _ghost?.RemoveFromHierarchy();
            _ghost = null;
            target.RemoveFromClassList("dragging");
            _view.ClearPreview();
            if (id >= 0 && target.HasPointerCapture(id)) target.ReleasePointer(id);
        }
    }
}

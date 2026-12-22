using System.Collections.Generic;
using System.Linq;
using GridBattle.Content;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GridBattle.EditorTools
{
    /// <summary>
    /// Browse every encounter's grids and edit them. Left: encounters. Centre: the selected encounter's
    /// fields and one grid per width. Right: item palette and the inspector of the selected item.
    /// Pick an item in the palette, then click a cell to place it. Drag placed items to move them;
    /// right-click or Delete removes. Esc drops the brush. Everything supports Undo.
    /// </summary>
    public class EncounterEditorWindow : EditorWindow
    {
        private const float Cell = 54;
        private const int Rows = 3;

        private GameDatabase _db;
        private EnemyAsset _enemy;
        private ItemAsset _brush;
        private ItemAsset _inspected;
        private LoadoutData _selLoadout;
        private PlacedItemData _selItem;

        private ListView _list;
        private ToolbarSearchField _listSearch;
        private Label _problems;
        private ScrollView _detail;
        private ListView _palette;
        private ToolbarSearchField _paletteSearch;
        private const string AllTypes = "All types";
        private string _typeFilter = AllTypes;
        private VisualElement _inspector;
        private Label _brushLabel;
        private readonly List<EnemyAsset> _shownEnemies = new List<EnemyAsset>();
        private readonly List<ItemAsset> _shownItems = new List<ItemAsset>();

        [MenuItem("GridBattle/Encounter Editor %#e")]
        public static void Open() => GetWindow<EncounterEditorWindow>("Encounter Editor");

        public static void Open(EnemyAsset enemy)
        {
            var w = GetWindow<EncounterEditorWindow>("Encounter Editor");
            w.Select(enemy);
        }

        [OnOpenAsset]
        private static bool OnOpen(int instanceId, int line)
        {
            if (EditorUtility.InstanceIDToObject(instanceId) is EnemyAsset e) { Open(e); return true; }
            return false;
        }

        private void OnEnable() => Undo.undoRedoPerformed += OnUndoRedo;
        private void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;

        private void OnUndoRedo()
        {
            if (rootVisualElement == null) return;
            RefreshList();
            RenderDetail();
        }

        // ------------------------------------------------------------------ layout

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            _db = AssetDatabase.LoadAssetAtPath<GameDatabase>(ContentExporter.DatabasePath) ?? GameDatabase.Load();
            if (_db == null)
            {
                root.style.paddingLeft = root.style.paddingTop = 12;
                root.Add(new HelpBox("There's no GameDatabase yet. Create the item and encounter assets from the built-in content?", HelpBoxMessageType.Info));
                root.Add(new Button(() => { ContentExporter.Export(); CreateGUI(); }) { text = "Create content assets" });
                return;
            }

            var toolbar = new Toolbar();
            toolbar.Add(new ToolbarButton(NewEncounter) { text = "New encounter" });
            toolbar.Add(new ToolbarButton(DuplicateEncounter) { text = "Duplicate" });
            toolbar.Add(new ToolbarButton(DeleteEncounter) { text = "Delete" });
            toolbar.Add(new ToolbarSpacer { flex = true });
            _problems = new Label { style = { unityTextAlign = TextAnchor.MiddleRight, marginRight = 8 } };
            toolbar.Add(_problems);
            toolbar.Add(new ToolbarButton(() => Selection.activeObject = _db) { text = "Database" });
            root.Add(toolbar);

            var outer = new TwoPaneSplitView(0, 250, TwoPaneSplitViewOrientation.Horizontal);
            var inner = new TwoPaneSplitView(1, 320, TwoPaneSplitViewOrientation.Horizontal);
            root.Add(outer);

            // encounters
            var left = new VisualElement();
            _listSearch = new ToolbarSearchField { style = { width = StyleKeyword.Auto } };
            _listSearch.RegisterValueChangedCallback(_ => RefreshList());
            left.Add(_listSearch);
            _list = new ListView
            {
                fixedItemHeight = 22,
                selectionType = SelectionType.Single,
                makeItem = () => new Label { style = { unityTextAlign = TextAnchor.MiddleLeft, paddingLeft = 6 } },
                bindItem = (el, i) =>
                {
                    var e = _shownEnemies[i];
                    var problems = Problems(e);
                    var l = (Label)el;
                    l.text = $"{(problems.Count > 0 ? "⚠ " : "")}C{e.circle} · {TierTag(e.tier)} · {e.displayName}";
                    l.style.color = problems.Count > 0 ? new Color(1f, .55f, .45f) : (e.tier == EnemyTier.Boss ? new Color(1f, .8f, .4f) : StyleKeyword.Null);
                    l.tooltip = problems.Count > 0 ? string.Join("\n", problems) : e.id;
                },
                style = { flexGrow = 1 },
            };
            _list.selectionChanged += sel =>
            {
                var e = sel.OfType<EnemyAsset>().FirstOrDefault();
                if (e != null && e != _enemy) { _enemy = e; _selItem = null; _selLoadout = null; RenderDetail(); }
            };
            left.Add(_list);
            outer.Add(left);
            outer.Add(inner);

            // detail
            _detail = new ScrollView(ScrollViewMode.Vertical);
            _detail.contentContainer.style.paddingLeft = _detail.contentContainer.style.paddingRight = 10;
            _detail.contentContainer.style.paddingTop = 8;
            _detail.focusable = true;
            _detail.RegisterCallback<KeyDownEvent>(OnKey);
            inner.Add(_detail);

            // palette + item inspector
            var right = new VisualElement();
            var paletteHead = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            _paletteSearch = new ToolbarSearchField { style = { flexGrow = 1, width = StyleKeyword.Auto } };
            _paletteSearch.RegisterValueChangedCallback(_ => RefreshPalette());
            paletteHead.Add(_paletteSearch);
            var typeChoices = new List<string> { AllTypes };
            typeChoices.AddRange(System.Enum.GetNames(typeof(Tag)));
            var typeFilter = new DropdownField(typeChoices, typeChoices.Contains(_typeFilter) ? _typeFilter : AllTypes)
                { tooltip = "Show only items with this tag", style = { width = 100, marginLeft = 0, marginRight = 2 } };
            typeFilter.RegisterValueChangedCallback(e => { _typeFilter = e.newValue; RefreshPalette(); });
            paletteHead.Add(typeFilter);
            paletteHead.Add(new Button(NewItem) { text = "New item" });
            right.Add(paletteHead);
            _brushLabel = new Label { style = { paddingLeft = 6, paddingTop = 2, paddingBottom = 2, whiteSpace = WhiteSpace.Normal } };
            right.Add(_brushLabel);
            _palette = new ListView
            {
                fixedItemHeight = 26,
                selectionType = SelectionType.Single,
                makeItem = MakePaletteRow,
                bindItem = (el, i) => BindPaletteRow(el, _shownItems[i]),
                style = { height = new Length(45, LengthUnit.Percent), flexShrink = 0 },
            };
            _palette.selectionChanged += sel =>
            {
                var it = sel.OfType<ItemAsset>().FirstOrDefault();
                if (it == null) return;
                _brush = it;
                ShowInspector(it);
                UpdateBrushLabel();
            };
            right.Add(_palette);
            var inspScroll = new ScrollView { style = { flexGrow = 1, borderTopWidth = 1, borderTopColor = new Color(0, 0, 0, .4f) } };
            _inspector = new VisualElement { style = { paddingLeft = 4, paddingRight = 4 } };
            inspScroll.Add(_inspector);
            right.Add(inspScroll);
            inner.Add(right);

            rootVisualElement.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);

            RefreshList();
            RefreshPalette();
            UpdateBrushLabel();
            if (_enemy == null && _shownEnemies.Count > 0) Select(_shownEnemies[0]);
            else RenderDetail();
        }

        private void Select(EnemyAsset e)
        {
            _enemy = e;
            _selItem = null;
            _selLoadout = null;
            if (_list == null) return;
            if (!_shownEnemies.Contains(e)) { _listSearch.value = ""; RefreshList(); }
            int i = _shownEnemies.IndexOf(e);
            if (i >= 0) { _list.SetSelectionWithoutNotify(new[] { i }); _list.ScrollToItem(i); }
            RenderDetail();
        }

        private void RefreshList()
        {
            if (_list == null || _db == null) return;
            string q = _listSearch.value?.Trim().ToLowerInvariant() ?? "";
            _shownEnemies.Clear();
            _shownEnemies.AddRange(_db.enemies.Where(e => e != null)
                .Where(e => q.Length == 0 || (e.displayName ?? "").ToLowerInvariant().Contains(q) || (e.id ?? "").Contains(q))
                .OrderBy(e => e.acts != null && e.acts.Length > 0 ? e.acts.Min() : 99).ThenBy(e => e.circle).ThenBy(e => e.tier));
            _list.itemsSource = _shownEnemies;
            _list.RefreshItems();
            int sel = _shownEnemies.IndexOf(_enemy);
            if (sel >= 0) _list.SetSelectionWithoutNotify(new[] { sel });
            int bad = _db.enemies.Count(e => e != null && Problems(e).Count > 0);
            _problems.text = bad == 0 ? $"{_db.enemies.Count} encounters · all grids valid" : $"⚠ {bad} encounter(s) with problems";
            _problems.style.color = bad == 0 ? new Color(.55f, .85f, .55f) : new Color(1f, .55f, .45f);
        }

        private void RefreshPalette()
        {
            if (_palette == null || _db == null) return;
            string q = _paletteSearch.value?.Trim().ToLowerInvariant() ?? "";
            bool byType = System.Enum.TryParse(_typeFilter, out Tag type);
            _shownItems.Clear();
            _shownItems.AddRange(_db.items.Where(i => i != null)
                .Where(i => !byType || (i.tags ?? new Tag[0]).Contains(type))
                .Where(i => q.Length == 0 || (i.displayName ?? "").ToLowerInvariant().Contains(q) || (i.id ?? "").Contains(q) ||
                            (i.tags ?? new Tag[0]).Any(t => t.ToString().ToLowerInvariant() == q)));
            _palette.itemsSource = _shownItems;
            _palette.RefreshItems();
        }

        private static VisualElement MakePaletteRow()
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 4 } };
            row.Add(new Label { name = "glyph", style = { width = 22, height = 20, unityTextAlign = TextAnchor.MiddleCenter, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 10, marginRight = 6, borderTopLeftRadius = 3, borderTopRightRadius = 3, borderBottomLeftRadius = 3, borderBottomRightRadius = 3 } });
            row.Add(new Label { name = "name", style = { flexGrow = 1 } });
            row.Add(new Label { name = "meta", style = { color = new Color(.6f, .6f, .6f), marginRight = 6 } });
            return row;
        }

        private static void BindPaletteRow(VisualElement row, ItemAsset it)
        {
            var g = row.Q<Label>("glyph");
            g.text = Glyph(it);
            g.style.backgroundColor = CategoryColor(it);
            row.Q<Label>("name").text = it.displayName;
            row.Q<Label>("meta").text = $"{it.width}×{it.height} · {it.rarity}";
            row.Q<Label>("name").style.color = RarityColor(it.rarity);
            row.tooltip = it.description;
        }

        private void UpdateBrushLabel()
        {
            if (_brushLabel == null) return;
            _brushLabel.text = _brush == null
                ? "Pick an item to paint it onto a grid."
                : $"Brush: <b>{_brush.displayName}</b> ({_brush.width}×{_brush.height}). Click a cell to place · Esc to stop.";
        }

        private void ShowInspector(ItemAsset item)
        {
            _inspected = item;
            _inspector.Clear();
            if (item == null) return;
            _inspector.Add(new Label(item.displayName) { style = { fontSize = 14, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 6 } });
            var insp = new InspectorElement(item);
            // Item edits (size, name, tags) show up on the grids straight away.
            insp.TrackSerializedObjectValue(new SerializedObject(item), _ => { RenderDetail(); _palette.RefreshItems(); RefreshList(); });
            _inspector.Add(insp);
        }

        // ------------------------------------------------------------------ encounter detail

        private void RenderDetail()
        {
            if (_detail == null) return;
            float scroll = _detail.scrollOffset.y;
            _detail.Clear();
            if (_enemy == null) { _detail.Add(new Label("Select an encounter.")); return; }

            var so = new SerializedObject(_enemy);
            var head = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 6 } };
            head.Add(new Label(_enemy.displayName) { style = { fontSize = 18, unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1 } });
            head.Add(new Button(() => EditorGUIUtility.PingObject(_enemy)) { text = "Ping asset" });
            _detail.Add(head);

            var fields = new VisualElement();
            var hpHint = new Label { style = { color = new Color(.6f, .6f, .6f), marginLeft = 4, marginBottom = 4, whiteSpace = WhiteSpace.Normal } };
            foreach (var p in new[] { "id", "displayName", "tier", "hp", "acts", "circle", "theme", "body", "members", "pool", "extraLoot" })
            {
                fields.Add(new PropertyField(so.FindProperty(p)));
                if (p == "hp") fields.Add(hpHint);
            }
            fields.Bind(so);
            UpdateHpHint(hpHint);
            fields.TrackSerializedObjectValue(so, _ => { RefreshList(); UpdateHpHint(hpHint); });
            _detail.Add(fields);

            var gridsHead = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 14, marginBottom = 4 } };
            gridsHead.Add(new Label("GRIDS") { style = { unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1, color = new Color(.7f, .7f, .7f) } });
            var widthField = new IntegerField("Add width") { value = NextWidth(), style = { width = 150 } };
            widthField.labelElement.style.minWidth = 70;
            gridsHead.Add(widthField);
            gridsHead.Add(new Button(() => AddLoadout(widthField.value)) { text = "Add grid" });
            _detail.Add(gridsHead);
            _detail.Add(new Label("Widths with no grid here are generated from the Pool at runtime.")
                { style = { color = new Color(.6f, .6f, .6f), marginBottom = 6, whiteSpace = WhiteSpace.Normal } });

            foreach (var l in _enemy.loadouts.OrderBy(l => l.width))
                _detail.Add(LoadoutBlock(l));

            _detail.schedule.Execute(() => _detail.scrollOffset = new Vector2(0, scroll));
        }

        /// <summary>What HP this encounter fights with: fixed, or what the map's scaling gives it at its circle.</summary>
        private void UpdateHpHint(Label hint)
        {
            if (_enemy == null) return;
            int Scaled(EnemyAsset e) => e.hp > 0 ? e.hp : Run.ScaledEnemyHp(e.circle, e.tier);
            var members = (_enemy.members ?? new List<EnemyAsset>()).Where(m => m != null).ToList();
            if (_enemy.hp > 0)
                hint.text = members.Count > 0 ? $"Fixed: the group shares {_enemy.hp} HP." : $"Fixed: always {_enemy.hp} HP.";
            else if (members.Count > 0)
                hint.text = $"0 = the members' HP added up: about {members.Sum(m => Scaled(m))} at circle {_enemy.circle} ({string.Join(" + ", members.Select(m => Scaled(m)))}).";
            else
                hint.text = $"0 = scales with the map: about {Run.ScaledEnemyHp(_enemy.circle, _enemy.tier)} at circle {_enemy.circle}, +{Run.EnemyHpPerEarlyStep} per row for the first {Run.EarlyHpRows} rows, +{Run.EnemyHpPerStep} after, all ×{Run.EnemyHpGrowthPct / 100f:0.##} ({_enemy.tier}: ×{(_enemy.tier == EnemyTier.Normal ? "1" : _enemy.tier == EnemyTier.Elite ? "1.3" : "1.5")}).";
        }

        private int NextWidth()
        {
            for (int w = 3; w <= 8; w++) if (_enemy.Loadout(w) == null) return w;
            return 3;
        }

        private VisualElement LoadoutBlock(LoadoutData l)
        {
            var block = new VisualElement
            {
                style =
                {
                    marginBottom = 12, paddingLeft = 8, paddingRight = 8, paddingTop = 6, paddingBottom = 8,
                    backgroundColor = new Color(0, 0, 0, .15f), borderTopLeftRadius = 6, borderTopRightRadius = 6,
                    borderBottomLeftRadius = 6, borderBottomRightRadius = 6,
                }
            };
            var head = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 6 } };
            head.Add(new Label($"{l.width} × {Rows}") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginRight = 10 } });
            var problems = LoadoutProblems(l);
            head.Add(new Label(problems.Count == 0 ? $"✓ {l.items.Count} items" : "⚠ " + string.Join(" · ", problems))
            {
                style = { color = problems.Count == 0 ? new Color(.55f, .85f, .55f) : new Color(1f, .55f, .45f), flexGrow = 1, whiteSpace = WhiteSpace.Normal }
            });
            head.Add(new Button(() => Edit("Clear grid", () => l.items.Clear())) { text = "Clear" });
            head.Add(new Button(() =>
            {
                if (EditorUtility.DisplayDialog("Remove grid", $"Remove the {l.width}-wide grid from {_enemy.displayName}?", "Remove", "Cancel"))
                    Edit("Remove grid", () => _enemy.loadouts.Remove(l));
            }) { text = "Remove" });
            block.Add(head);

            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexStart } };
            row.Add(Grid(l));
            row.Add(Summary(l));
            block.Add(row);
            return block;
        }

        private VisualElement Summary(LoadoutData l)
        {
            var defs = l.items.Where(p => p.item != null).Select(p => p.item).ToList();
            int dmg = defs.Sum(d => d.effects.Where(e => e.trigger == Trigger.OnFire && e.action == ActionType.Damage).Sum(e => e.amount));
            int shield = defs.Sum(d => d.effects.Where(e => e.action == ActionType.Shield).Sum(e => e.amount));
            int heal = defs.Sum(d => d.effects.Where(e => e.action == ActionType.Heal).Sum(e => e.amount));
            int used = l.items.Where(p => p.item != null).Sum(p => p.item.width * p.item.height);
            var s = new VisualElement { style = { marginLeft = 12, flexShrink = 1 } };
            void Line(string t) => s.Add(new Label(t) { style = { color = new Color(.75f, .75f, .75f) } });
            Line($"Cells used: {used}/{l.width * Rows}");
            Line($"Damage per cycle: {dmg}");
            if (shield > 0) Line($"Block: {shield}");
            if (heal > 0) Line($"Heal: {heal}");
            foreach (var p in l.items.Where(p => p.item != null))
                s.Add(new Label($"• {p.item.displayName} @ {p.x},{p.y}") { style = { color = new Color(.6f, .6f, .6f), fontSize = 10 } });
            return s;
        }

        // ------------------------------------------------------------------ grid

        private VisualElement Grid(LoadoutData l)
        {
            var grid = new VisualElement
            {
                focusable = true,
                style =
                {
                    width = l.width * Cell, height = Rows * Cell, flexShrink = 0, position = Position.Relative,
                    backgroundColor = new Color(.09f, .1f, .13f),
                    borderTopWidth = 1, borderBottomWidth = 1, borderLeftWidth = 1, borderRightWidth = 1,
                    borderTopColor = new Color(.3f, .3f, .35f), borderBottomColor = new Color(.3f, .3f, .35f),
                    borderLeftColor = new Color(.3f, .3f, .35f), borderRightColor = new Color(.3f, .3f, .35f),
                }
            };
            for (int y = 0; y < Rows; y++)
                for (int x = 0; x < l.width; x++)
                    grid.Add(Box(x * Cell + 1, y * Cell + 1, Cell - 2, Cell - 2, new Color(.14f, .15f, .19f)));

            foreach (var p in l.items)
            {
                bool bad = p.item == null || !InBounds(l, p.item, p.x, p.y) || Overlaps(l, p, p.item, p.x, p.y);
                if (p.item == null) { grid.Add(Box(p.x * Cell + 2, p.y * Cell + 2, Cell - 4, Cell - 4, new Color(.5f, .1f, .1f))); continue; }
                var box = Box(p.x * Cell + 2, p.y * Cell + 2, p.item.width * Cell - 4, p.item.height * Cell - 4, CategoryColor(p.item));
                box.style.borderTopLeftRadius = box.style.borderTopRightRadius = box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = 6;
                Color edge = p == _selItem ? new Color(1f, .82f, .3f) : bad ? new Color(1f, .3f, .3f) : RarityColor(p.item.rarity);
                float bw = p == _selItem || bad ? 3 : 2;
                box.style.borderTopWidth = box.style.borderBottomWidth = box.style.borderLeftWidth = box.style.borderRightWidth = bw;
                box.style.borderTopColor = box.style.borderBottomColor = box.style.borderLeftColor = box.style.borderRightColor = edge;
                box.style.justifyContent = Justify.Center;
                box.style.alignItems = Align.Center;
                box.Add(new Label(Glyph(p.item)) { pickingMode = PickingMode.Ignore, style = { fontSize = 16, unityFontStyleAndWeight = FontStyle.Bold, color = Color.white } });
                box.Add(new Label(p.item.displayName)
                {
                    pickingMode = PickingMode.Ignore,
                    style = { fontSize = 9, color = new Color(1, 1, 1, .85f), whiteSpace = WhiteSpace.Normal, unityTextAlign = TextAnchor.MiddleCenter, maxWidth = p.item.width * Cell - 8 }
                });
                box.tooltip = $"{p.item.displayName} ({p.item.width}×{p.item.height})\n{p.item.description}";
                grid.Add(box);
            }

            var ghost = Box(0, 0, Cell, Cell, Color.clear);
            ghost.style.display = DisplayStyle.None;
            ghost.style.borderTopWidth = ghost.style.borderBottomWidth = ghost.style.borderLeftWidth = ghost.style.borderRightWidth = 2;
            grid.Add(ghost);

            PlacedItemData dragging = null;
            Vector2Int grabOffset = default;

            Vector2Int CellAt(Vector2 local) => new Vector2Int(Mathf.FloorToInt(local.x / Cell), Mathf.FloorToInt(local.y / Cell));

            void ShowGhost(ItemAsset item, int x, int y, PlacedItemData ignore)
            {
                bool ok = InBounds(l, item, x, y) && !Overlaps(l, ignore, item, x, y);
                var c = ok ? new Color(.4f, 1f, .5f) : new Color(1f, .35f, .35f);
                ghost.style.left = x * Cell + 1;
                ghost.style.top = y * Cell + 1;
                ghost.style.width = item.width * Cell - 2;
                ghost.style.height = item.height * Cell - 2;
                ghost.style.backgroundColor = new Color(c.r, c.g, c.b, .18f);
                ghost.style.borderTopColor = ghost.style.borderBottomColor = ghost.style.borderLeftColor = ghost.style.borderRightColor = c;
                ghost.style.display = DisplayStyle.Flex;
            }

            grid.RegisterCallback<PointerMoveEvent>(e =>
            {
                var c = CellAt(e.localPosition);
                if (dragging != null) ShowGhost(dragging.item, c.x - grabOffset.x, c.y - grabOffset.y, dragging);
                else if (_brush != null) ShowGhost(_brush, c.x, c.y, null);
                else ghost.style.display = DisplayStyle.None;
            });
            grid.RegisterCallback<PointerLeaveEvent>(_ => { if (dragging == null) ghost.style.display = DisplayStyle.None; });
            grid.RegisterCallback<PointerDownEvent>(e =>
            {
                grid.Focus();
                var c = CellAt(e.localPosition);
                var hit = ItemAt(l, c.x, c.y);
                if (e.button == 1)
                {
                    if (hit != null) Edit("Remove item", () => l.items.Remove(hit));
                    else if (_brush != null) { _brush = null; _palette.ClearSelection(); UpdateBrushLabel(); ghost.style.display = DisplayStyle.None; }
                    e.StopPropagation();
                    return;
                }
                if (e.button != 0) return;
                if (hit != null && (_brush == null || e.altKey || !InBounds(l, _brush, c.x, c.y) || Overlaps(l, null, _brush, c.x, c.y)))
                {
                    _selLoadout = l;
                    _selItem = hit;
                    if (hit.item != null) ShowInspector(hit.item);
                    grabOffset = new Vector2Int(c.x - hit.x, c.y - hit.y);
                    if (hit.item != null) { dragging = hit; grid.CapturePointer(e.pointerId); }
                    else RenderDetail();
                }
                else if (_brush != null && InBounds(l, _brush, c.x, c.y) && !Overlaps(l, null, _brush, c.x, c.y))
                {
                    var placed = new PlacedItemData { item = _brush, x = c.x, y = c.y };
                    _selLoadout = l;
                    _selItem = placed;
                    Edit("Place item", () => l.items.Add(placed));
                }
                e.StopPropagation();
            });
            grid.RegisterCallback<PointerUpEvent>(e =>
            {
                if (dragging == null) return;
                grid.ReleasePointer(e.pointerId);
                var c = CellAt(e.localPosition);
                int nx = c.x - grabOffset.x, ny = c.y - grabOffset.y;
                var d = dragging;
                dragging = null;
                ghost.style.display = DisplayStyle.None;
                if ((nx != d.x || ny != d.y) && InBounds(l, d.item, nx, ny) && !Overlaps(l, d, d.item, nx, ny))
                    Edit("Move item", () => { d.x = nx; d.y = ny; });
                else RenderDetail(); // just a click: redraw to show the selection
            });
            return grid;
        }

        private static VisualElement Box(float x, float y, float w, float h, Color c) => new VisualElement
        {
            pickingMode = PickingMode.Ignore,
            style = { position = Position.Absolute, left = x, top = y, width = w, height = h, backgroundColor = c }
        };

        private void OnKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Escape && _brush != null)
            {
                _brush = null;
                _palette.ClearSelection();
                UpdateBrushLabel();
                e.StopPropagation();
            }
            else if ((e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace) && _selItem != null && _selLoadout != null &&
                     !IsTyping(e.target as VisualElement))
            {
                var (l, p) = (_selLoadout, _selItem);
                _selItem = null;
                Edit("Remove item", () => l.items.Remove(p));
                e.StopPropagation();
            }
        }

        // Don't treat Delete in a text box as "remove item".
        private static bool IsTyping(VisualElement target)
        {
            for (var el = target; el != null; el = el.parent)
                if (el is TextField || el is IntegerField || el is FloatField || el is ToolbarSearchField || el is PropertyField) return true;
            return false;
        }

        // ------------------------------------------------------------------ edits

        private void Edit(string undoName, System.Action change)
        {
            Undo.RecordObject(_enemy, undoName);
            change();
            EditorUtility.SetDirty(_enemy);
            RefreshList();
            RenderDetail();
        }

        private void AddLoadout(int width)
        {
            if (width < 1 || width > 12) { EditorUtility.DisplayDialog("Add grid", "Width must be between 1 and 12.", "OK"); return; }
            if (_enemy.Loadout(width) != null) { EditorUtility.DisplayDialog("Add grid", $"{_enemy.displayName} already has a {width}-wide grid.", "OK"); return; }
            Edit("Add grid", () => _enemy.loadouts.Add(new LoadoutData { width = width }));
        }

        private void NewEncounter()
        {
            ContentExporter.EnsureFolder(ContentExporter.EncounterFolder);
            string id = UniqueId("new_encounter", _db.enemies.Where(e => e != null).Select(e => e.id));
            var e = CreateInstance<EnemyAsset>();
            e.id = id;
            e.displayName = "New Encounter";
            e.theme = "Odds & ends";
            e.loadouts.Add(new LoadoutData { width = 3 });
            AddToDatabase(e, $"{ContentExporter.EncounterFolder}/{id}.asset", "New encounter");
            Select(e);
        }

        private void DuplicateEncounter()
        {
            if (_enemy == null) return;
            ContentExporter.EnsureFolder(ContentExporter.EncounterFolder);
            var e = Instantiate(_enemy);
            e.id = UniqueId(_enemy.id, _db.enemies.Where(x => x != null).Select(x => x.id));
            e.displayName = _enemy.displayName + " (copy)";
            AddToDatabase(e, $"{ContentExporter.EncounterFolder}/{e.id}.asset", "Duplicate encounter");
            Select(e);
        }

        private void DeleteEncounter()
        {
            if (_enemy == null) return;
            if (!EditorUtility.DisplayDialog("Delete encounter",
                    $"Remove {_enemy.displayName} from the database and move its asset to the trash?", "Delete", "Cancel")) return;
            var path = AssetDatabase.GetAssetPath(_enemy);
            Undo.RecordObject(_db, "Delete encounter");
            _db.enemies.Remove(_enemy);
            EditorUtility.SetDirty(_db);
            AssetDatabase.SaveAssets();
            AssetDatabase.MoveAssetToTrash(path);
            _enemy = null;
            RefreshList();
            if (_shownEnemies.Count > 0) Select(_shownEnemies[0]); else RenderDetail();
        }

        private void NewItem()
        {
            ContentExporter.EnsureFolder(ContentExporter.ItemFolder);
            string id = UniqueId("new_item", _db.items.Where(i => i != null).Select(i => i.id));
            var it = CreateInstance<ItemAsset>();
            it.id = id;
            it.displayName = "New Item";
            it.cooldownMs = 4000;
            it.description = "Deal 5 damage.";
            it.effects.Add(new EffectData { trigger = Trigger.OnFire, action = ActionType.Damage, amount = 5 });
            AssetDatabase.CreateAsset(it, $"{ContentExporter.ItemFolder}/{id}.asset");
            Undo.RecordObject(_db, "New item");
            _db.items.Add(it);
            EditorUtility.SetDirty(_db);
            AssetDatabase.SaveAssets();
            _paletteSearch.value = "";
            RefreshPalette();
            int i = _shownItems.IndexOf(it);
            _palette.SetSelection(i);
            _palette.ScrollToItem(i);
        }

        private void AddToDatabase(EnemyAsset e, string path, string undoName)
        {
            AssetDatabase.CreateAsset(e, AssetDatabase.GenerateUniqueAssetPath(path));
            Undo.RecordObject(_db, undoName);
            _db.enemies.Add(e);
            EditorUtility.SetDirty(_db);
            AssetDatabase.SaveAssets();
            _listSearch.value = "";
            RefreshList();
        }

        private static string UniqueId(string baseId, IEnumerable<string> taken)
        {
            var set = new HashSet<string>(taken);
            if (!set.Contains(baseId)) return baseId;
            for (int n = 2; ; n++) if (!set.Contains($"{baseId}_{n}")) return $"{baseId}_{n}";
        }

        // ------------------------------------------------------------------ validation

        private static bool InBounds(LoadoutData l, ItemAsset it, int x, int y) =>
            it != null && x >= 0 && y >= 0 && x + it.width <= l.width && y + it.height <= Rows;

        private static bool Overlaps(LoadoutData l, PlacedItemData ignore, ItemAsset it, int x, int y)
        {
            foreach (var o in l.items)
            {
                if (o == ignore || o.item == null) continue;
                if (x < o.x + o.item.width && o.x < x + it.width && y < o.y + o.item.height && o.y < y + it.height) return true;
            }
            return false;
        }

        private static PlacedItemData ItemAt(LoadoutData l, int x, int y) =>
            l.items.LastOrDefault(p => p.item != null && x >= p.x && x < p.x + p.item.width && y >= p.y && y < p.y + p.item.height)
            ?? l.items.FirstOrDefault(p => p.item == null && p.x == x && p.y == y);

        private static List<string> LoadoutProblems(LoadoutData l)
        {
            var list = new List<string>();
            if (l.items.Any(p => p.item == null)) list.Add("missing item reference");
            if (l.items.Any(p => p.item != null && !InBounds(l, p.item, p.x, p.y))) list.Add("item outside the grid");
            if (l.items.Any(p => p.item != null && Overlaps(l, p, p.item, p.x, p.y))) list.Add("items overlap");
            if (!l.items.Any(p => p.item != null && TagRules.DealsDamage(p.item.ToDef()))) list.Add("nothing that deals damage");
            return list;
        }

        private static List<string> Problems(EnemyAsset e)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(e.id)) list.Add("missing id");
            if (e.acts == null || e.acts.Length == 0) list.Add("no acts");
            if (e.loadouts.Count == 0 && e.pool.Count(p => p != null) == 0) list.Add("no grids and an empty pool");
            if (e.loadouts.GroupBy(l => l.width).Any(g => g.Count() > 1)) list.Add("two grids with the same width");
            foreach (var l in e.loadouts)
                foreach (var p in LoadoutProblems(l)) list.Add($"{l.width}-wide: {p}");
            return list;
        }

        // ------------------------------------------------------------------ looks

        private static string TierTag(EnemyTier t) => t == EnemyTier.Normal ? "N" : t == EnemyTier.Elite ? "Elite" : "BOSS";

        private static string Glyph(ItemAsset it)
        {
            var words = (it.displayName ?? "?").Split(' ').Where(w => w.Length > 0).ToArray();
            if (words.Length == 0) return "?";
            return words.Length == 1 ? words[0].Substring(0, Mathf.Min(2, words[0].Length)) : $"{words[0][0]}{words[1][0]}";
        }

        private static Color CategoryColor(ItemAsset it)
        {
            var tags = it.tags ?? new Tag[0];
            var fam = tags.Select(TagRules.Family).ToList();
            if (fam.Contains("Defensive")) return new Color(.2f, .3f, .45f);
            if (fam.Contains("Divine")) return new Color(.42f, .36f, .18f);
            if (fam.Contains("Elemental")) return new Color(.18f, .35f, .42f);
            if (fam.Contains("Physical")) return new Color(.45f, .2f, .2f);
            return new Color(.34f, .24f, .45f);
        }

        private static Color RarityColor(Rarity r)
        {
            switch (r)
            {
                case Rarity.Rare: return new Color(.45f, .7f, 1f);
                case Rarity.Epic: return new Color(.8f, .5f, 1f);
                case Rarity.Legendary: return new Color(1f, .75f, .3f);
                default: return new Color(.75f, .75f, .75f);
            }
        }
    }

    /// <summary>Adds an "Open in Encounter Editor" button to encounter assets.</summary>
    [CustomEditor(typeof(EnemyAsset))]
    public class EnemyAssetEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            root.Add(new Button(() => EncounterEditorWindow.Open((EnemyAsset)target)) { text = "Open in Encounter Editor", style = { height = 26, marginBottom = 6 } });
            InspectorElement.FillDefaultInspector(root, serializedObject, this);
            return root;
        }
    }
}

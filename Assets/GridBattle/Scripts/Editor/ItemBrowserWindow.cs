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
    /// Every item in the GameDatabase as a grid of cards, grouped by rarity (Common first). Cards are drawn at
    /// the item's size in cells. Filter by type, rarity and tags; click a card to edit the item in the details
    /// panel on the right. Edits apply to the asset straight away and support Undo. The Drop Table window
    /// (GridBattle › Drop Table) uses the same cards to edit what drops in each circle.
    /// </summary>
    public class ItemBrowserWindow : EditorWindow
    {
        /// <summary>How an item behaves, for the Type filter. Tags are filtered separately.</summary>
        private enum ItemKind { All, Active, Passive, Consumable, Exclusive, InDropTable, NotInDropTable }

        private static readonly string[] KindLabels = { "All types", "Active (has a cooldown)", "Passive (no cooldown)", "Consumable", "Exclusive (elite/boss/event/teaser)", "In the player drop table", "Not in the player drop table" };
        private GameDatabase _db;
        private DropTableAsset _table;
        [SerializeField] private string _selectedId;
        [SerializeField] private int _kind;
        [SerializeField] private int _rarity = -1; // -1 = all
        [SerializeField] private List<Tag> _tags = new List<Tag>();
        [SerializeField] private bool _matchAnyTag;
        [SerializeField] private string _search = "";

        private ScrollView _grid;
        private VisualElement _details;
        private Label _count;
        private readonly Dictionary<Tag, ToolbarToggle> _tagToggles = new Dictionary<Tag, ToolbarToggle>();

        [MenuItem("GridBattle/Item Browser %#i")]
        public static void Open() => GetWindow<ItemBrowserWindow>("Item Browser");

        private void OnEnable() => Undo.undoRedoPerformed += Refresh;
        private void OnDisable() => Undo.undoRedoPerformed -= Refresh;
        private void OnProjectChange() => Refresh();

        private void Refresh()
        {
            if (_grid == null) return;
            RenderGrid();
            RenderDetails();
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            _db = AssetDatabase.LoadAssetAtPath<GameDatabase>(ContentExporter.DatabasePath) ?? GameDatabase.Load();
            _table = _db != null && _db.dropTable != null ? _db.dropTable : AssetDatabase.LoadAssetAtPath<DropTableAsset>(ContentExporter.DropTablePath);
            if (_db == null)
            {
                root.style.paddingLeft = root.style.paddingTop = 12;
                root.Add(new HelpBox("There's no GameDatabase yet. Open the Encounter Editor to create the content assets.", HelpBoxMessageType.Info));
                return;
            }

            // Row 1: search, type, rarity, count.
            var bar = new Toolbar();
            var search = new ToolbarSearchField { value = _search, style = { width = 180 } };
            search.RegisterValueChangedCallback(e => { _search = e.newValue ?? ""; RenderGrid(); });
            bar.Add(search);

            var kind = new ToolbarMenu { text = KindLabels[_kind] };
            for (int i = 0; i < KindLabels.Length; i++)
            {
                int k = i;
                kind.menu.AppendAction(KindLabels[k], _ => { _kind = k; kind.text = KindLabels[k]; RenderGrid(); },
                    _ => _kind == k ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }
            bar.Add(kind);

            string RarityText() => _rarity < 0 ? "All rarities" : ((Rarity)_rarity).ToString();
            var rarity = new ToolbarMenu { text = RarityText() };
            rarity.menu.AppendAction("All rarities", _ => { _rarity = -1; rarity.text = RarityText(); RenderGrid(); },
                _ => _rarity < 0 ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
            {
                var rr = r;
                rarity.menu.AppendAction(rr.ToString(), _ => { _rarity = (int)rr; rarity.text = RarityText(); RenderGrid(); },
                    _ => _rarity == (int)rr ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }
            bar.Add(rarity);

            bar.Add(new ToolbarSpacer { flex = true });
            _count = new Label { style = { unityTextAlign = TextAnchor.MiddleRight, marginRight = 8 } };
            bar.Add(_count);
            bar.Add(new ToolbarButton(ClearFilters) { text = "Clear filters" });
            root.Add(bar);

            // Row 2: tag toggles.
            var tagBar = new Toolbar();
            tagBar.Add(new Label("Tags:") { style = { unityTextAlign = TextAnchor.MiddleLeft, marginLeft = 4, marginRight = 4 } });
            _tagToggles.Clear();
            foreach (Tag t in Enum.GetValues(typeof(Tag)))
            {
                var tag = t;
                var toggle = new ToolbarToggle { text = tag.ToString(), value = _tags.Contains(tag) };
                toggle.RegisterValueChangedCallback(e =>
                {
                    if (e.newValue) { if (!_tags.Contains(tag)) _tags.Add(tag); }
                    else _tags.Remove(tag);
                    RenderGrid();
                });
                _tagToggles[tag] = toggle;
                tagBar.Add(toggle);
            }
            tagBar.Add(new ToolbarSpacer { flex = true });
            var any = new ToolbarToggle { text = "Match any tag", value = _matchAnyTag, tooltip = "Off: items must have every selected tag. On: any one of them." };
            any.RegisterValueChangedCallback(e => { _matchAnyTag = e.newValue; RenderGrid(); });
            tagBar.Add(any);
            root.Add(tagBar);

            var split = new TwoPaneSplitView(1, 360, TwoPaneSplitViewOrientation.Horizontal);
            _grid = new ScrollView(ScrollViewMode.Vertical) { style = { paddingLeft = 8, paddingRight = 8, paddingTop = 4 } };
            _details = new ScrollView(ScrollViewMode.Vertical) { style = { paddingLeft = 8, paddingRight = 8, paddingTop = 6 } };
            split.Add(_grid);
            split.Add(_details);
            root.Add(split);

            RenderGrid();
            RenderDetails();
        }

        private void ClearFilters()
        {
            _kind = 0; _rarity = -1; _tags.Clear(); _search = ""; _matchAnyTag = false;
            CreateGUI();
        }

        // ------------------------------------------------------------------ filtering

        private bool Matches(ItemAsset it)
        {
            if (_rarity >= 0 && (int)it.rarity != _rarity) return false;
            switch ((ItemKind)_kind)
            {
                case ItemKind.Active: if (it.cooldownMs <= 0) return false; break;
                case ItemKind.Passive: if (it.cooldownMs > 0) return false; break;
                case ItemKind.Consumable: if (!it.consumable) return false; break;
                case ItemKind.Exclusive: if (it.exclusive == Exclusivity.None && it.shopCircle < 0) return false; break;
                case ItemKind.InDropTable: if (BandsWith(it).Count == 0) return false; break;
                case ItemKind.NotInDropTable: if (BandsWith(it).Count > 0) return false; break;
            }
            var tags = it.tags ?? Array.Empty<Tag>();
            if (_tags.Count > 0 && !(_matchAnyTag ? _tags.Any(tags.Contains) : _tags.All(tags.Contains))) return false;
            if (_search.Length > 0
                && (it.displayName ?? "").IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0
                && (it.id ?? "").IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }

        // ------------------------------------------------------------------ grid

        private void RenderGrid()
        {
            if (_grid == null || _db == null) return;
            float scroll = _grid.scrollOffset.y;
            _grid.Clear();
            var all = _db.items.Where(i => i != null).ToList();
            var shown = all.Where(Matches).ToList();
            _count.text = $"{shown.Count} of {all.Count} items";

            foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
            {
                var group = shown.Where(i => i.rarity == r)
                    .OrderBy(i => i.width * i.height).ThenBy(i => i.displayName, StringComparer.OrdinalIgnoreCase).ToList();
                if (group.Count == 0) continue;
                _grid.Add(ItemCards.Heading(r, $"{r}  ·  {group.Count}"));
                var row = ItemCards.Row();
                foreach (var it in group)
                {
                    var bands = BandsWith(it);
                    row.Add(ItemCards.Card(it, it.id == _selectedId, () => Select(it), null,
                        bands.Count > 0 ? "▼ " + CircleRanges(bands) : null,
                        bands.Count > 0 ? "In the player drop table: " + string.Join(", ", bands.Select(b => $"{BandName(b)} (circles {b.minCircle}–{b.maxCircle})")) : null));
                }
                _grid.Add(row);
            }
            if (shown.Count == 0) _grid.Add(new HelpBox("No items match these filters.", HelpBoxMessageType.None));
            _grid.schedule.Execute(() => _grid.scrollOffset = new Vector2(0, scroll));
        }

        // ------------------------------------------------------------------ drop table

        private List<DropBandData> BandsWith(ItemAsset it) =>
            _table == null ? new List<DropBandData>() : _table.bands.Where(b => b.items.Contains(it)).ToList();

        private string BandName(DropBandData b) => string.IsNullOrEmpty(b.label) ? $"Band {_table.bands.IndexOf(b) + 1}" : b.label;

        /// <summary>"0–5, 8–9": the circles these bands cover, with touching bands merged.</summary>
        private static string CircleRanges(IEnumerable<DropBandData> bands)
        {
            var parts = new List<string>();
            int? from = null, to = null;
            foreach (var b in bands.OrderBy(b => b.minCircle))
            {
                if (from != null && b.minCircle <= to + 1) { to = Math.Max(to.Value, b.maxCircle); continue; }
                if (from != null) parts.Add(from == to ? $"{from}" : $"{from}–{to}");
                from = b.minCircle; to = b.maxCircle;
            }
            if (from != null) parts.Add(from == to ? $"{from}" : $"{from}–{to}");
            return string.Join(", ", parts);
        }

        private void SetInBand(DropBandData b, ItemAsset it, bool on)
        {
            if (on == b.items.Contains(it)) return;
            Undo.RecordObject(_table, on ? $"Add {it.displayName} to {BandName(b)}" : $"Remove {it.displayName} from {BandName(b)}");
            if (on) b.items.Add(it); else b.items.Remove(it);
            EditorUtility.SetDirty(_table);
            Refresh();
        }

        // ------------------------------------------------------------------ details

        private void Select(ItemAsset it)
        {
            _selectedId = it.id;
            RenderGrid();
            RenderDetails();
        }

        private void RenderDetails()
        {
            if (_details == null) return;
            _details.Clear();
            var it = _db.items.FirstOrDefault(i => i != null && i.id == _selectedId);
            if (it == null) { _details.Add(new Label("Click an item to edit it.") { style = { marginTop = 6, color = new Color(0.7f, 0.72f, 0.78f) } }); return; }

            var head = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 4 } };
            head.Add(new Label(it.displayName) { style = { fontSize = 15, unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1 } });
            head.Add(new Button(() => { EditorGUIUtility.PingObject(it); Selection.activeObject = it; }) { text = "Show asset" });
            _details.Add(head);
            _details.Add(new Label($"{it.rarity} · {it.width}×{it.height} · {string.Join(", ", it.tags ?? Array.Empty<Tag>())}")
                { style = { color = ItemCards.ColorOf(it.rarity), marginBottom = 6 } });
            RenderDropTableRow(it);

            var so = new SerializedObject(it);
            var insp = new InspectorElement(so);
            // Name, size, rarity and tag edits show on the grid straight away.
            insp.TrackSerializedObjectValue(so, _ => { _selectedId = it.id; RenderGrid(); });
            _details.Add(insp);
        }

        /// <summary>Which drop-table bands offer the item, as toggles, with its chance per loot slot in each.</summary>
        private void RenderDropTableRow(ItemAsset it)
        {
            var box = new VisualElement
            {
                style =
                {
                    marginBottom = 8, paddingLeft = 8, paddingRight = 8, paddingTop = 6, paddingBottom = 6,
                    backgroundColor = new Color(0.15f, 0.16f, 0.19f),
                    borderTopLeftRadius = 6, borderTopRightRadius = 6, borderBottomLeftRadius = 6, borderBottomRightRadius = 6,
                }
            };
            var head = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            head.Add(new Label("Player drop table") { style = { unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1 } });
            head.Add(new Button(DropTableWindow.Open) { text = "Open Drop Table" });
            box.Add(head);
            if (_table == null)
            {
                box.Add(new Label("No drop table asset yet (open the Drop Table window to create one).") { style = { color = new Color(0.7f, 0.72f, 0.78f), whiteSpace = WhiteSpace.Normal } });
                _details.Add(box);
                return;
            }
            var bands = BandsWith(it);
            bool general = it.exclusive == Exclusivity.None && it.shopCircle < 0;
            string status = bands.Count == 0
                ? (general ? "Not offered anywhere: it never drops from the general table." : "Not in the table (exclusive gear or a merchant special; it comes from boards, events or the shop).")
                : $"Offered in circles {CircleRanges(bands)}.";
            box.Add(new Label(status) { style = { color = bands.Count == 0 && general ? new Color(1f, 0.72f, 0.3f) : new Color(0.7f, 0.72f, 0.78f), whiteSpace = WhiteSpace.Normal, marginBottom = 4 } });
            var def = it.ToDef();
            ItemDef Def(string id) => _db.items.FirstOrDefault(i => i != null && i.id == id)?.ToDef();
            foreach (var b in _table.bands)
            {
                var band = b;
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                var t = new Toggle($"{BandName(b)}  ·  circles {b.minCircle}–{b.maxCircle}") { value = b.items.Contains(it), style = { flexGrow = 1 } };
                t.RegisterValueChangedCallback(e => SetInBand(band, it, e.newValue));
                row.Add(t);
                if (b.items.Contains(it))
                {
                    double chance = DropTables.ChancePerSlot(b.ToDef(), def, Def);
                    row.Add(new Label(chance > 0 ? $"{chance * 100:0.0}% per slot" : "weight 0, never drops") { style = { color = chance > 0 ? new Color(0.7f, 0.72f, 0.78f) : new Color(1f, 0.72f, 0.3f), fontSize = 10 } });
                }
                box.Add(row);
            }
            _details.Add(box);
        }
    }
}

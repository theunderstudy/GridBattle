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
    /// The player's drop table (Data/DropTable.asset): one section per band of circles, each with its rarity
    /// weights and the items it offers as cards (grouped by rarity, with each item's chance per loot slot).
    /// Click a band header to edit its circles and weights, click a card to edit the item, right-click a card
    /// to remove it or move it to another band. Edits apply to the assets straight away and support Undo.
    /// </summary>
    public class DropTableWindow : EditorWindow
    {
        private static readonly Color Muted = new Color(0.7f, 0.72f, 0.78f), Warn = new Color(1f, 0.72f, 0.3f), Gold = new Color(1f, 0.85f, 0.3f);

        private GameDatabase _db;
        private DropTableAsset _table;
        [SerializeField] private string _selectedId;
        [SerializeField] private int _selectedBand = -1;
        [SerializeField] private int _rarity = -1; // -1 = all
        [SerializeField] private string _search = "";
        [SerializeField] private bool _showEveryItem;

        private ScrollView _bands;
        private VisualElement _details;
        private Label _count, _problems;

        [MenuItem("GridBattle/Drop Table %#d")]
        public static void Open() => GetWindow<DropTableWindow>("Drop Table");

        private void OnEnable() => Undo.undoRedoPerformed += Refresh;
        private void OnDisable() => Undo.undoRedoPerformed -= Refresh;
        private void OnProjectChange() => Refresh();

        private void Refresh()
        {
            if (_bands == null || _table == null) return;
            RenderBands();
            RenderDetails();
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            _db = AssetDatabase.LoadAssetAtPath<GameDatabase>(ContentExporter.DatabasePath) ?? GameDatabase.Load();
            _table = _db != null && _db.dropTable != null ? _db.dropTable : AssetDatabase.LoadAssetAtPath<DropTableAsset>(ContentExporter.DropTablePath);
            if (_db == null || _db.items.Count == 0)
            {
                root.style.paddingLeft = root.style.paddingTop = 12;
                root.Add(new HelpBox("There's no GameDatabase yet. Open the Encounter Editor to create the content assets.", HelpBoxMessageType.Info));
                return;
            }
            if (_table == null)
            {
                root.style.paddingLeft = root.style.paddingTop = 12;
                root.Add(new HelpBox("There's no drop table asset yet.", HelpBoxMessageType.Info));
                root.Add(new Button(() => { ContentExporter.LoadOrCreateDropTable(); CreateGUI(); }) { text = "Create it from the built-in table", style = { alignSelf = Align.FlexStart } });
                return;
            }

            var bar = new Toolbar();
            var search = new ToolbarSearchField { value = _search, style = { width = 180 } };
            search.RegisterValueChangedCallback(e => { _search = e.newValue ?? ""; RenderBands(); });
            bar.Add(search);
            string RarityText() => _rarity < 0 ? "All rarities" : ((Rarity)_rarity).ToString();
            var rarity = new ToolbarMenu { text = RarityText() };
            rarity.menu.AppendAction("All rarities", _ => { _rarity = -1; rarity.text = RarityText(); RenderBands(); },
                _ => _rarity < 0 ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
            {
                var rr = r;
                rarity.menu.AppendAction(rr.ToString(), _ => { _rarity = (int)rr; rarity.text = RarityText(); RenderBands(); },
                    _ => _rarity == (int)rr ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            }
            bar.Add(rarity);
            var every = new ToolbarToggle { text = "Show items not in the band", value = _showEveryItem, tooltip = "Also draw, greyed out, the general items a band doesn't offer, so they can be added with a click." };
            every.RegisterValueChangedCallback(e => { _showEveryItem = e.newValue; RenderBands(); });
            bar.Add(every);
            bar.Add(new ToolbarSpacer { flex = true });
            _count = new Label { style = { unityTextAlign = TextAnchor.MiddleRight, marginRight = 8 } };
            bar.Add(_count);
            bar.Add(new ToolbarButton(AddBand) { text = "Add band" });
            bar.Add(new ToolbarButton(Rebuild) { text = "Rebuild from built-in" });
            bar.Add(new ToolbarButton(() => { EditorGUIUtility.PingObject(_table); Selection.activeObject = _table; }) { text = "Show asset" });
            root.Add(bar);

            _problems = new Label { style = { color = Warn, whiteSpace = WhiteSpace.Normal, paddingLeft = 8, paddingRight = 8, paddingTop = 4 } };
            root.Add(_problems);

            var split = new TwoPaneSplitView(1, 380, TwoPaneSplitViewOrientation.Horizontal);
            _bands = new ScrollView(ScrollViewMode.Vertical) { style = { paddingLeft = 8, paddingRight = 8, paddingTop = 4 } };
            _details = new ScrollView(ScrollViewMode.Vertical) { style = { paddingLeft = 8, paddingRight = 8, paddingTop = 6 } };
            split.Add(_bands);
            split.Add(_details);
            root.Add(split);

            RenderBands();
            RenderDetails();
        }

        // ------------------------------------------------------------------ data helpers

        private IEnumerable<ItemAsset> AllItems => _db.items.Where(i => i != null);
        private ItemAsset FindItem(string id) => AllItems.FirstOrDefault(i => i.id == id);
        private ItemDef DefOf(string id) => FindItem(id)?.ToDef();

        /// <summary>Items a band could offer: not elite/boss/event/teaser gear and not a merchant special.</summary>
        private IEnumerable<ItemAsset> GeneralItems => AllItems.Where(i => i.exclusive == Exclusivity.None && i.shopCircle < 0);

        private static string BandName(DropBandData b, int i) => string.IsNullOrEmpty(b.label) ? $"Band {i + 1}" : b.label;
        private static string Circles(DropBandData b) => b.minCircle == b.maxCircle ? $"Circle {b.minCircle}" : $"Circles {b.minCircle}–{b.maxCircle}";

        private bool Matches(ItemAsset it)
        {
            if (_rarity >= 0 && (int)it.rarity != _rarity) return false;
            if (_search.Length > 0
                && (it.displayName ?? "").IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0
                && (it.id ?? "").IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }

        private void Record(string what)
        {
            Undo.RecordObject(_table, what);
            EditorUtility.SetDirty(_table);
        }

        private void AddBand()
        {
            Record("Add drop band");
            int next = _table.bands.Count == 0 ? 0 : Mathf.Min(9, _table.bands.Max(b => b.maxCircle) + 1);
            _table.bands.Add(new DropBandData { label = "New band", minCircle = next, maxCircle = next, common = 50, rare = 40, epic = 10 });
            _selectedBand = _table.bands.Count - 1;
            _selectedId = null;
            Refresh();
        }

        private void RemoveBand(int i)
        {
            if (!EditorUtility.DisplayDialog("Remove band", $"Remove \"{BandName(_table.bands[i], i)}\" and its {_table.bands[i].items.Count} items from the table?", "Remove", "Cancel")) return;
            Record("Remove drop band");
            _table.bands.RemoveAt(i);
            _selectedBand = -1;
            Refresh();
        }

        private void Rebuild()
        {
            if (!EditorUtility.DisplayDialog("Rebuild drop table", "Replace every band with the built-in table from DropTables.cs?\n\nYour edits to the bands will be lost (items themselves are untouched).", "Rebuild", "Cancel")) return;
            Record("Rebuild drop table");
            _table.CopyFrom(DropTables.Defaults, FindItem);
            Refresh();
        }

        private void AddToBand(int i, ItemAsset it)
        {
            if (_table.bands[i].items.Contains(it)) return;
            Record($"Add {it.displayName} to band");
            _table.bands[i].items.Add(it);
            Refresh();
        }

        private void RemoveFromBand(int i, ItemAsset it)
        {
            Record($"Remove {it.displayName} from band");
            _table.bands[i].items.Remove(it);
            Refresh();
        }

        private void MoveBand(int i, int dir)
        {
            int j = i + dir;
            if (j < 0 || j >= _table.bands.Count) return;
            Record("Reorder drop bands");
            (_table.bands[i], _table.bands[j]) = (_table.bands[j], _table.bands[i]);
            if (_selectedBand == i) _selectedBand = j; else if (_selectedBand == j) _selectedBand = i;
            Refresh();
        }

        // ------------------------------------------------------------------ bands

        private void RenderBands()
        {
            if (_bands == null || _table == null) return;
            float scroll = _bands.scrollOffset.y;
            _bands.Clear();
            var defs = _table.ToDefs();
            var problems = DropTables.Validate(defs, DefOf);
            _problems.text = problems.Count == 0 ? "" : "⚠ " + string.Join("   ·   ", problems);
            _problems.style.display = problems.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            int general = GeneralItems.Count(), listed = GeneralItems.Count(g => _table.bands.Any(b => b.items.Contains(g)));
            _count.text = $"{_table.bands.Count} bands · {listed} of {general} general items offered somewhere";

            for (int i = 0; i < _table.bands.Count; i++) _bands.Add(BandSection(i, defs[i]));
            if (_table.bands.Count == 0) _bands.Add(new HelpBox("No bands. Add one, or rebuild the table from the built-in one.", HelpBoxMessageType.None));
            _bands.schedule.Execute(() => _bands.scrollOffset = new Vector2(0, scroll));
        }

        private VisualElement BandSection(int i, DropBandDef def)
        {
            var b = _table.bands[i];
            bool selected = _selectedBand == i && _selectedId == null;
            var section = new VisualElement { style = { marginBottom = 14 } };

            var head = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 8, paddingRight = 6, paddingTop = 5, paddingBottom = 5,
                    backgroundColor = selected ? new Color(0.24f, 0.22f, 0.13f) : new Color(0.15f, 0.16f, 0.19f),
                    borderTopLeftRadius = 6, borderTopRightRadius = 6, borderBottomLeftRadius = 6, borderBottomRightRadius = 6,
                    borderLeftWidth = 3, borderLeftColor = selected ? Gold : new Color(0.35f, 0.38f, 0.45f),
                }
            };
            head.Add(new Label(BandName(b, i)) { style = { fontSize = 14, unityFontStyleAndWeight = FontStyle.Bold } });
            head.Add(new Label($"{Circles(b)}  ·  {b.items.Count(x => x != null)} items") { style = { marginLeft = 10, color = Muted } });
            int total = Mathf.Max(1, b.common + b.rare + b.epic + b.legendary);
            var chips = new VisualElement { style = { flexDirection = FlexDirection.Row, marginLeft = 12 } };
            var w = b.Weights;
            foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
            {
                int pct = Mathf.RoundToInt(100f * w[(int)r] / total);
                chips.Add(new Label($"{r} {pct}%") { style = { color = w[(int)r] > 0 ? ItemCards.ColorOf(r) : new Color(0.4f, 0.42f, 0.48f), marginRight = 8, fontSize = 11 } });
            }
            head.Add(chips);
            head.Add(new VisualElement { style = { flexGrow = 1 } });

            var add = new ToolbarMenu { text = "+ Add item", style = { marginRight = 4 } };
            foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
            {
                foreach (var it in GeneralItems.Where(g => g.rarity == r && !b.items.Contains(g)).OrderBy(g => g.displayName, StringComparer.OrdinalIgnoreCase))
                {
                    var item = it;
                    add.menu.AppendAction($"{r}/{it.displayName}  (from circle {it.minCircle})", _ => AddToBand(i, item));
                }
            }
            add.menu.AppendSeparator();
            add.menu.AppendAction("Every general item unlocked by this band's last circle", _ =>
            {
                Record("Fill band");
                foreach (var it in GeneralItems.Where(g => g.minCircle <= b.maxCircle && !b.items.Contains(g))) b.items.Add(it);
                Refresh();
            });
            head.Add(add);
            head.Add(new Button(() => MoveBand(i, -1)) { text = "▲", tooltip = "Move up", style = { width = 24 } });
            head.Add(new Button(() => MoveBand(i, 1)) { text = "▼", tooltip = "Move down", style = { width = 24 } });
            head.RegisterCallback<ClickEvent>(e => { if (e.target == head || e.target is Label) SelectBand(i); });
            section.Add(head);

            var items = b.items.Where(x => x != null).ToList();
            // What the band is made of: parent tags in bold, sub-tags after them.
            var tags = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 4, marginLeft = 8 } };
            tags.Add(new Label("Tags") { style = { color = Muted, fontSize = 10, marginRight = 6 } });
            tags.Add(ItemCards.TagSummary(items));
            section.Add(tags);
            var shown = items.Where(Matches).ToList();
            var band = def;
            foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
            {
                var group = shown.Where(x => x.rarity == r).OrderBy(x => x.width * x.height).ThenBy(x => x.displayName, StringComparer.OrdinalIgnoreCase).ToList();
                var missing = _showEveryItem && (_rarity < 0 || _rarity == (int)r)
                    ? GeneralItems.Where(g => g.rarity == r && !items.Contains(g) && Matches(g)).OrderBy(g => g.minCircle).ThenBy(g => g.displayName).ToList()
                    : new List<ItemAsset>();
                if (group.Count == 0 && missing.Count == 0) continue;
                int share = Mathf.RoundToInt(100f * w[(int)r] / total);
                string headText = group.Count == 0 ? $"{r}  ·  none in this band" : $"{r}  ·  {group.Count}  ·  {share}% of slots";
                if (w[(int)r] == 0 && group.Count > 0) headText += "  ·  weight 0, never drops here";
                section.Add(ItemCards.Heading(r, headText));
                var row = ItemCards.Row();
                foreach (var it in group)
                {
                    var item = it;
                    double chance = DropTables.ChancePerSlot(band, item.ToDef(), DefOf);
                    var card = ItemCards.Card(item, item.id == _selectedId, () => SelectItem(item, i), chance > 0 ? $"{chance * 100:0.0}% per slot" : "never");
                    card.AddManipulator(new ContextualMenuManipulator(menu =>
                    {
                        menu.menu.AppendAction($"Remove from {BandName(b, i)}", _ => RemoveFromBand(i, item));
                        for (int j = 0; j < _table.bands.Count; j++)
                        {
                            int target = j;
                            if (target == i) continue;
                            menu.menu.AppendAction($"Also offer in/{BandName(_table.bands[target], target)}", _ => AddToBand(target, item),
                                _ => _table.bands[target].items.Contains(item) ? DropdownMenuAction.Status.Disabled : DropdownMenuAction.Status.Normal);
                        }
                        menu.menu.AppendSeparator();
                        menu.menu.AppendAction("Show asset", _ => { EditorGUIUtility.PingObject(item); Selection.activeObject = item; });
                    }));
                    var x = new Button(() => RemoveFromBand(i, item))
                    {
                        text = "✕", tooltip = "Remove from this band",
                        style = { position = Position.Absolute, top = -2, right = -2, width = 16, height = 16, fontSize = 9, paddingLeft = 0, paddingRight = 0, paddingTop = 0, paddingBottom = 0, marginLeft = 0, marginRight = 0, marginTop = 0, marginBottom = 0 }
                    };
                    card.Add(x);
                    row.Add(card);
                }
                foreach (var it in missing)
                {
                    var item = it;
                    var card = ItemCards.Card(item, false, () => AddToBand(i, item), $"click to add · circle {item.minCircle}+");
                    card.style.opacity = 0.4f;
                    card.tooltip = "Not offered in this band. Click to add it.\n" + card.tooltip;
                    row.Add(card);
                }
                section.Add(row);
            }
            if (items.Count == 0 && !_showEveryItem) section.Add(new Label("No items. Use + Add item, or turn on \"Show items not in the band\" and click the ones you want.") { style = { color = Muted, marginTop = 6, marginLeft = 4 } });
            return section;
        }

        // ------------------------------------------------------------------ details

        private void SelectBand(int i)
        {
            _selectedBand = i;
            _selectedId = null;
            Refresh();
        }

        private void SelectItem(ItemAsset it, int band)
        {
            _selectedId = it.id;
            _selectedBand = band;
            Refresh();
        }

        private void RenderDetails()
        {
            if (_details == null) return;
            _details.Clear();
            var it = _selectedId != null ? FindItem(_selectedId) : null;
            if (it != null) { RenderItemDetails(it); return; }
            if (_selectedBand >= 0 && _selectedBand < _table.bands.Count) { RenderBandDetails(_selectedBand); return; }
            _details.Add(new Label("Click a band header to edit its circles and weights, or a card to edit the item.") { style = { marginTop = 6, color = Muted, whiteSpace = WhiteSpace.Normal } });
            RenderTableSummary();
        }

        /// <summary>The whole table at a glance: every band's tag make-up, then the tags of everything offered anywhere.</summary>
        private void RenderTableSummary()
        {
            _details.Add(new Label("Tags by band") { style = { fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 14, marginBottom = 4 } });
            for (int i = 0; i < _table.bands.Count; i++)
            {
                var b = _table.bands[i];
                int band = i;
                var head = new Label($"{BandName(b, i)}  ·  {Circles(b)}  ·  {b.items.Count(x => x != null)} items") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 8, marginBottom = 2 } };
                head.RegisterCallback<ClickEvent>(_ => SelectBand(band));
                _details.Add(head);
                _details.Add(ItemCards.TagSummary(b.items.Where(x => x != null)));
            }
            var all = _table.bands.SelectMany(b => b.items).Where(x => x != null).Distinct().ToList();
            _details.Add(new Label($"Everything offered somewhere  ·  {all.Count} items") { style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 12, marginBottom = 2 } });
            _details.Add(ItemCards.TagSummary(all));
            var never = GeneralItems.Where(g => !all.Contains(g)).ToList();
            if (never.Count > 0)
                _details.Add(new Label($"General items in no band: {string.Join(", ", never.Select(n => n.displayName))}") { style = { color = Warn, whiteSpace = WhiteSpace.Normal, marginTop = 8 } });
        }

        private void RenderBandDetails(int i)
        {
            var b = _table.bands[i];
            var head = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 4 } };
            head.Add(new Label(BandName(b, i)) { style = { fontSize = 15, unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1 } });
            head.Add(new Button(() => RemoveBand(i)) { text = "Remove band" });
            _details.Add(head);
            _details.Add(new Label($"{Circles(b)}  ·  {b.items.Count(x => x != null)} items") { style = { color = Muted, marginBottom = 6 } });

            var so = new SerializedObject(_table);
            var band = so.FindProperty("bands").GetArrayElementAtIndex(i);
            foreach (var field in new[] { "label", "minCircle", "maxCircle", "common", "rare", "epic", "legendary" })
            {
                var pf = new PropertyField(band.FindPropertyRelative(field));
                pf.Bind(so);
                _details.Add(pf);
            }
            // Circle and weight edits redraw the sections straight away (the asset changes through the SerializedObject, with Undo).
            _details.TrackSerializedObjectValue(so, _ => RenderBands());

            _details.Add(new Label("What each rarity gets") { style = { fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 12, marginBottom = 4 } });
            var def = b.ToDef();
            int total = Mathf.Max(1, def.Weights.Sum());
            foreach (Rarity r in Enum.GetValues(typeof(Rarity)))
            {
                var ofRarity = b.items.Where(x => x != null && x.rarity == r).ToList();
                int weight = def.Weights[(int)r];
                string line = $"{r}: {weight} weight → {100f * weight / total:0}% of slots, {ofRarity.Count} items";
                if (ofRarity.Count > 0 && weight > 0) line += $", about {100.0 * weight / total / ofRarity.Count:0.0}% each";
                else if (ofRarity.Count > 0) line += " — weight 0, they never drop here";
                else if (weight > 0) line += " — no items, the weight falls to the next rarity down";
                _details.Add(new Label(line) { style = { color = ofRarity.Count > 0 && weight > 0 ? ItemCards.ColorOf(r) : Warn, whiteSpace = WhiteSpace.Normal, marginBottom = 2 } });
            }
            _details.Add(new Label("Tags") { style = { fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, marginTop = 12, marginBottom = 4 } });
            _details.Add(new Label("Items carrying each tag, and the share of loot slots those items take together.") { style = { color = Muted, fontSize = 10, whiteSpace = WhiteSpace.Normal, marginBottom = 4 } });
            var items = b.items.Where(x => x != null).ToList();
            double TagShare(Tag t) => items.Where(x => TagRules.HasTag(x.tags ?? Array.Empty<Tag>(), t)).Sum(x => DropTables.ChancePerSlot(def, x.ToDef(), DefOf));
            _details.Add(ItemCards.TagSummary(items, t => $" · {TagShare(t) * 100:0}%"));
            var missing = GeneralItems.Where(g => g.minCircle <= b.maxCircle && !b.items.Contains(g)).ToList();
            if (missing.Count > 0)
                _details.Add(new Label($"Unlocked by circle {b.maxCircle} but not offered here: {string.Join(", ", missing.Select(m => m.displayName))}")
                    { style = { color = Muted, whiteSpace = WhiteSpace.Normal, marginTop = 8 } });
        }

        private void RenderItemDetails(ItemAsset it)
        {
            var head = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginBottom = 4 } };
            head.Add(new Label(it.displayName) { style = { fontSize = 15, unityFontStyleAndWeight = FontStyle.Bold, flexGrow = 1 } });
            head.Add(new Button(() => { EditorGUIUtility.PingObject(it); Selection.activeObject = it; }) { text = "Show asset" });
            _details.Add(head);
            _details.Add(new Label($"{it.rarity} · {it.width}×{it.height} · {string.Join(", ", it.tags ?? Array.Empty<Tag>())}")
                { style = { color = ItemCards.ColorOf(it.rarity), marginBottom = 6 } });

            // Which bands offer it: one toggle per band.
            var bands = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 8 } };
            bands.Add(new Label("Offered in:") { style = { color = Muted, marginRight = 6, unityTextAlign = TextAnchor.MiddleLeft } });
            for (int i = 0; i < _table.bands.Count; i++)
            {
                int band = i;
                var b = _table.bands[i];
                var t = new Toggle(BandName(b, i)) { value = b.items.Contains(it), style = { marginRight = 10 } };
                t.RegisterValueChangedCallback(e => { if (e.newValue) AddToBand(band, it); else RemoveFromBand(band, it); });
                bands.Add(t);
            }
            _details.Add(bands);
            if (it.exclusive != Exclusivity.None || it.shopCircle >= 0)
                _details.Add(new HelpBox("This item is exclusive gear or a merchant special; the loot roll never takes it from the general table even if a band lists it.", HelpBoxMessageType.Warning));

            var so = new SerializedObject(it);
            var insp = new InspectorElement(so);
            insp.TrackSerializedObjectValue(so, _ => { _selectedId = it.id; RenderBands(); });
            _details.Add(insp);
        }
    }
}

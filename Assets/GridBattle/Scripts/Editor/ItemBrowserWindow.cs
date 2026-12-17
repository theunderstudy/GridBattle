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
    /// panel on the right. Edits apply to the asset straight away and support Undo.
    /// </summary>
    public class ItemBrowserWindow : EditorWindow
    {
        /// <summary>How an item behaves, for the Type filter. Tags are filtered separately.</summary>
        private enum ItemKind { All, Active, Passive, Consumable, BossOnly }

        private static readonly string[] KindLabels = { "All types", "Active (has a cooldown)", "Passive (no cooldown)", "Consumable", "Boss only" };
        private const float Cell = 30, Gap = 4;

        private static readonly Dictionary<Rarity, Color> RarityColors = new Dictionary<Rarity, Color>
        {
            { Rarity.Common, new Color32(0x8c, 0x90, 0xa0, 255) },
            { Rarity.Rare, new Color32(0x4a, 0xa3, 0xf0, 255) },
            { Rarity.Epic, new Color32(0xb4, 0x6c, 0xf0, 255) },
            { Rarity.Legendary, new Color32(0xf0, 0xb5, 0x4a, 255) },
        };

        private GameDatabase _db;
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
                case ItemKind.BossOnly: if (!it.bossOnly) return false; break;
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
                var head = new Label($"{r}  ·  {group.Count}")
                {
                    style =
                    {
                        fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, color = RarityColors[r],
                        marginTop = 10, marginBottom = 4, paddingBottom = 2,
                        borderBottomWidth = 1, borderBottomColor = new Color(RarityColors[r].r, RarityColors[r].g, RarityColors[r].b, 0.4f),
                    }
                };
                _grid.Add(head);
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.FlexEnd } };
                foreach (var it in group) row.Add(Card(it));
                _grid.Add(row);
            }
            if (shown.Count == 0) _grid.Add(new HelpBox("No items match these filters.", HelpBoxMessageType.None));
            _grid.schedule.Execute(() => _grid.scrollOffset = new Vector2(0, scroll));
        }

        private VisualElement Card(ItemAsset it)
        {
            var color = RarityColors.TryGetValue(it.rarity, out var c) ? c : Color.gray;
            bool selected = it.id == _selectedId;
            float w = Mathf.Max(1, it.width) * Cell * 2 + (it.width - 1) * Gap, h = Mathf.Max(1, it.height) * Cell * 2 + (it.height - 1) * Gap;
            var card = new VisualElement
            {
                tooltip = $"{it.displayName} ({it.id})\n{it.width}×{it.height} · {string.Join(", ", it.tags ?? Array.Empty<Tag>())}\n{it.description}",
                style =
                {
                    width = w, height = h, marginRight = 6, marginBottom = 6, paddingLeft = 3, paddingRight = 3, paddingTop = 3, paddingBottom = 3,
                    backgroundColor = selected ? new Color(0.24f, 0.22f, 0.13f) : new Color(0.17f, 0.18f, 0.21f),
                    borderTopLeftRadius = 6, borderTopRightRadius = 6, borderBottomLeftRadius = 6, borderBottomRightRadius = 6,
                    alignItems = Align.Center, justifyContent = Justify.SpaceBetween,
                }
            };
            float bw = selected ? 3 : 2;
            var bc = selected ? new Color(1f, 0.85f, 0.3f) : color;
            card.style.borderTopWidth = card.style.borderBottomWidth = card.style.borderLeftWidth = card.style.borderRightWidth = bw;
            card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor = bc;

            bool small = it.width == 1 || it.height == 1;
            card.Add(new Label(it.displayName)
            {
                style = { fontSize = small ? 9 : 10, unityFontStyleAndWeight = FontStyle.Bold, whiteSpace = WhiteSpace.Normal, unityTextAlign = TextAnchor.UpperCenter, overflow = Overflow.Hidden, maxHeight = 26 }
            });
            card.Add(new Label(Initials(it.displayName)) { style = { fontSize = small ? 16 : 22, unityFontStyleAndWeight = FontStyle.Bold, color = color } });
            var info = it.cooldownMs > 0 ? $"{it.cooldownMs / 1000f:0.#}s" : "passive";
            if (it.consumable) info += " · used up";
            card.Add(new Label($"{info} · {it.price}g") { style = { fontSize = 9, color = new Color(0.7f, 0.72f, 0.78f) } });

            card.RegisterCallback<ClickEvent>(_ => Select(it));
            card.RegisterCallback<MouseEnterEvent>(_ => { if (!selected) card.style.backgroundColor = new Color(0.21f, 0.22f, 0.26f); });
            card.RegisterCallback<MouseLeaveEvent>(_ => { if (!selected) card.style.backgroundColor = new Color(0.17f, 0.18f, 0.21f); });
            return card;
        }

        private static string Initials(string name)
        {
            var words = (name ?? "?").Split(new[] { ' ', '-', '\'' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return "?";
            if (words.Length == 1) return words[0].Length > 1 ? words[0].Substring(0, 2) : words[0];
            return string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0])));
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
                { style = { color = RarityColors[it.rarity], marginBottom = 6 } });

            var so = new SerializedObject(it);
            var insp = new InspectorElement(so);
            // Name, size, rarity and tag edits show on the grid straight away.
            insp.TrackSerializedObjectValue(so, _ => { _selectedId = it.id; RenderGrid(); });
            _details.Add(insp);
        }
    }
}

using System;
using System.Linq;
using UnityEngine.UIElements;
using static GridBattle.UI.Ui;

namespace GridBattle.UI
{
    /// <summary>Camp overlay: everything Renown can unlock, all at one price, in any order.</summary>
    public static class UnlockPanel
    {
        public sealed class Handlers
        {
            public Action<string> Select, Buy;
            public Action Close;
        }

        private static readonly (string title, UnlockKind[] kinds)[] Sections =
        {
            ("The Pilgrim", new[] { UnlockKind.GridCell, UnlockKind.BonusXp, UnlockKind.BenchRow, UnlockKind.BenchColumn, UnlockKind.LootReroll }),
            ("Starting weapons", new[] { UnlockKind.StartWeapon }),
            ("Starting shields and trinkets", new[] { UnlockKind.StartItem }),
            ("Powerful items: adds them to your rewards and merchants", new[] { UnlockKind.PowerItem }),
        };

        /// <summary>Kept across re-renders, so buying something low in the list doesn't jump back to the top.</summary>
        private static float _scrollY;

        private static ItemDef ItemOf(UnlockDef u, DefLookup getDef) => u.ItemId != null && Items.Exists(u.ItemId) ? getDef(u.ItemId) : null;

        public static void Show(VisualElement overlay, MetaState meta, string selected, DefLookup getDef, Handlers h)
        {
            overlay.Clear();
            Ui.Show(overlay, true);
            var modal = El("modal skills unlocks");
            var head = El("skills-head", Lbl("Unlocks", "modal-title skills-title"),
                Lbl($"Everything costs {MetaData.UnlockCost} Renown and is kept for good. Every run earns Renown, won or lost: 1 for each fight won, 1 more for an elite, {MetaData.RenownForWin} for beating Lucifer.", "muted skills-sub"));
            head.Add(El("spacer"));
            head.Add(Lbl($"{meta.renown} Renown", "skills-xp" + (meta.renown >= MetaData.UnlockCost ? " has" : "")));
            head.Add(Btn("Close  ✕", "skills-close", () => { _scrollY = 0; h.Close(); }));
            modal.Add(head);

            var body = El("skills-body");
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("unlock-list");
            foreach (var (title, kinds) in Sections)
            {
                scroll.Add(Lbl(title, "forge-cat"));
                var row = El("unlock-row");
                foreach (var u in MetaData.Unlocks.Where(x => kinds.Contains(x.Kind)))
                {
                    var item = ItemOf(u, getDef);
                    int have = Meta.UnlockCount(meta, u.Id);
                    bool maxed = Meta.IsMaxed(meta, u);
                    string id = u.Id;
                    var card = new Button(() => h.Select(id)) { text = "" };
                    AddClasses(card, "unlock-card " + (maxed ? "owned" : Meta.CanUnlock(meta, u) ? "buyable" : "open") + (selected == id ? " selected" : ""));
                    card.Add(Lbl(item?.Name ?? u.Name, "unlock-name" + (item != null ? " " + Visuals.RarityClass(item.Rarity) : "")));
                    card.Add(Lbl(item?.Description ?? u.Text, "unlock-text wrap"));
                    string price = maxed ? "✓ Unlocked" : $"{MetaData.UnlockCost} Renown";
                    card.Add(Lbl(u.Max > 1 ? $"{have} of {u.Max}" + (maxed ? "" : " · " + price) : price, "unlock-cost"));
                    foreach (var c in card.Children()) c.pickingMode = PickingMode.Ignore;
                    row.Add(card);
                }
                scroll.Add(row);
            }
            float y = _scrollY;
            bool restored = false;
            scroll.contentContainer.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (restored) return;
                restored = true;
                scroll.verticalScroller.value = y;
                scroll.verticalScroller.valueChanged += v => _scrollY = v;
            });
            body.Add(scroll);
            body.Add(Details(meta, selected, getDef, h));
            modal.Add(body);
            overlay.Add(modal);
        }

        private static VisualElement Details(MetaState meta, string selected, DefLookup getDef, Handlers h)
        {
            var d = El("skills-details");
            var u = selected != null ? MetaData.Unlock(selected) : null;
            if (u == null)
            {
                d.Add(Lbl("Pick an unlock", "d-title"));
                d.Add(Lbl("Click one to see it here, then unlock it. Any order works.", "muted wrap"));
                return d;
            }
            var item = ItemOf(u, getDef);
            if (item != null)
            {
                var box = El("details unlock-item");
                Panels.ItemDetails(box, item, null, u.Kind == UnlockKind.PowerItem ? "Can turn up as a reward or at a merchant on every run after this."
                    : u.Kind == UnlockKind.StartWeapon ? "Goes to your backpack as another starting weapon." : "Goes to your backpack as another shield or trinket to start with.");
                d.Add(box);
            }
            else
            {
                d.Add(Lbl(u.Name, "d-title"));
                d.Add(Lbl(u.Text, "wrap skill-next"));
            }
            if (Meta.IsMaxed(meta, u)) { d.Add(Lbl("✓ Unlocked", "talent-learned")); return d; }
            var buy = Btn($"Unlock · {MetaData.UnlockCost} Renown", "primary skills-buy", () => h.Buy(u.Id));
            bool can = Meta.CanUnlock(meta, u);
            buy.SetEnabled(can);
            d.Add(buy);
            if (!can) d.Add(Lbl($"{MetaData.UnlockCost - meta.renown} more Renown needed.", "muted wrap"));
            return d;
        }
    }
}

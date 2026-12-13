using UnityEngine.UIElements;

namespace GridBattle.UI
{
    /// <summary>An item tile: shared by the board editor, mini previews and the battle view.</summary>
    public sealed class Tile
    {
        public readonly VisualElement Root;
        /// <summary>Charge overlay; null for items without a cooldown.</summary>
        public readonly VisualElement Fill;

        /// <param name="def">The item's definition at its level (ItemLevels.ForItem).</param>
        /// <param name="preview">Effective stats in a loadout, for bonus damage; null shows base numbers.</param>
        public Tile(ItemDef def, int x, int y, float cell, int cooldownMs = -1, int level = 1, ItemPreview preview = null)
        {
            // Board tiles show the cooldown after neighbours' charge-speed passives.
            if (cooldownMs < 0) cooldownMs = preview != null && preview.EffectiveCooldown > 0 ? preview.EffectiveCooldown : def.Cooldown;
            bool fasterCd = def.Cooldown > 0 && cooldownMs > 0 && cooldownMs < def.Cooldown;
            Root = Ui.El($"item {Visuals.CatClass(def)} {Visuals.RarityClass(def.Rarity)}");
            if (def.W == 1 && def.H == 1) Root.AddToClassList("small");
            Ui.SetRect(Root, x, y, def.W, def.H, cell);
            Root.tooltip = def.Name;

            if (def.Cooldown > 0)
            {
                Fill = Ui.El("charge");
                Fill.pickingMode = PickingMode.Ignore;
                Root.Insert(0, Fill);
            }
            var icon = Ui.Lbl(Visuals.Glyph(def), "icon");
            var name = Ui.Lbl(def.Name, "name");
            icon.pickingMode = PickingMode.Ignore;
            name.pickingMode = PickingMode.Ignore;
            Root.Add(icon);
            Root.Add(name);
            if (cooldownMs > 0)
            {
                var cd = Ui.Lbl(Ui.Seconds(cooldownMs), fasterCd ? "cd buffed" : "cd");
                cd.pickingMode = PickingMode.Ignore;
                Root.Add(cd);
                Root.AddToClassList("has-cd");
            }

            // Stat badges along the top edge, always visible.
            var badges = Ui.El("stat-badges");
            badges.pickingMode = PickingMode.Ignore;
            foreach (var sb in Visuals.StatBadges(def, preview))
            {
                var badge = Ui.Lbl(sb.Text, "stat-badge " + sb.Kind + (sb.Buffed ? " buffed" : ""));
                badge.pickingMode = PickingMode.Ignore;
                badges.Add(badge);
            }
            if (badges.childCount > 0) Root.Add(badges);

            // Level pips, bottom right.
            var pips = Ui.El("level-pips");
            pips.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < ItemLevels.MaxLevel; i++)
            {
                var pip = Ui.El(i < level ? "level-pip on" : "level-pip");
                pip.pickingMode = PickingMode.Ignore;
                pips.Add(pip);
            }
            Root.Add(pips);
            if (level > 1) Root.AddToClassList("leveled");
            Root.tooltip = level > 1 ? $"{def.Name} (level {level})" : def.Name;
        }

        /// <summary>0..1 charge fraction.</summary>
        public void SetCharge(float frac)
        {
            if (Fill == null) return;
            Fill.style.height = Length.Percent(UnityEngine.Mathf.Clamp01(frac) * 100f);
        }
    }

    public static class GridDraw
    {
        /// <summary>Size a container for a grid and fill it with background cells.</summary>
        public static void Cells(VisualElement container, int width, int height, float cell)
        {
            container.Clear();
            container.style.width = width * cell + 4; // + border
            container.style.height = height * cell + 4;
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    var c = Ui.El("cell");
                    Ui.SetRect(c, x, y, 1, 1, cell);
                    container.Add(c);
                }
        }

        /// <summary>Read-only grid preview. onTap gets the item index.</summary>
        public static VisualElement Mini(ItemGrid grid, DefLookup getDef, float cell, System.Action<int> onTap = null)
        {
            var c = Ui.El("container mini");
            Cells(c, grid.width, grid.height, cell);
            for (int i = 0; i < grid.items.Count; i++)
            {
                var p = grid.items[i];
                var t = new Tile(ItemLevels.ForItem(p, getDef), p.x, p.y, cell, -1, p.Level);
                int index = i;
                if (onTap != null) t.Root.RegisterCallback<ClickEvent>(_ => onTap(index));
                c.Add(t.Root);
            }
            return c;
        }
    }
}

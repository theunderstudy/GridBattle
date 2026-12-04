using UnityEngine.UIElements;

namespace GridBattle.UI
{
    /// <summary>An item tile: shared by the board editor, mini previews and the battle view.</summary>
    public sealed class Tile
    {
        public readonly VisualElement Root;
        /// <summary>Charge overlay; null for items without a cooldown.</summary>
        public readonly VisualElement Fill;

        public Tile(ItemDef def, int x, int y, float cell, int cooldownMs = -1)
        {
            if (cooldownMs < 0) cooldownMs = def.Cooldown;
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
                var cd = Ui.Lbl(Ui.Seconds(cooldownMs), "cd");
                cd.pickingMode = PickingMode.Ignore;
                Root.Add(cd);
            }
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
                var t = new Tile(getDef(p.defId), p.x, p.y, cell);
                int index = i;
                if (onTap != null) t.Root.RegisterCallback<ClickEvent>(_ => onTap(index));
                c.Add(t.Root);
            }
            return c;
        }
    }
}

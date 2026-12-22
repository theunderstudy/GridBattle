using System;
using UnityEngine.UIElements;

namespace GridBattle.UI
{
    /// <summary>An item tile: shared by the board editor, mini previews and the battle view.</summary>
    public sealed class Tile
    {
        public readonly VisualElement Root;
        /// <summary>Charge overlay; null for items without a cooldown.</summary>
        public readonly VisualElement Fill;
        public readonly ItemDef Def;
        public readonly ItemPreview Preview;
        public readonly int Level;

        /// <summary>Mouse hover over any tile (not touch, not while a button is held): the controller previews it in the details panel.</summary>
        public static Action<Tile> Hovered;
        public static Action<Tile> Unhovered;

        /// <param name="def">The item's definition at its level (ItemLevels.ForItem).</param>
        /// <param name="preview">Effective stats in a loadout, for bonus damage; null shows base numbers.</param>
        public Tile(ItemDef def, int x, int y, float cell, int cooldownMs = -1, int level = 1, ItemPreview preview = null, bool square = false, bool upgrades = false)
        {
            // Board tiles show the cooldown after neighbours' charge-speed passives.
            if (cooldownMs < 0) cooldownMs = preview != null && preview.EffectiveCooldown > 0 ? preview.EffectiveCooldown : def.Cooldown;
            bool fasterCd = def.Cooldown > 0 && cooldownMs > 0 && cooldownMs < def.Cooldown;
            Root = Ui.El($"item {Visuals.CatClass(def)} {Visuals.RarityClass(def.Rarity)}");
            Def = def; Preview = preview; Level = level;
            Root.RegisterCallback<PointerEnterEvent>(e => { if (e.pointerType == PointerType.mouse && e.pressedButtons == 0) Hovered?.Invoke(this); });
            Root.RegisterCallback<PointerLeaveEvent>(e => { if (e.pointerType == PointerType.mouse) Unhovered?.Invoke(this); });
            // square: a one-cell card regardless of the item's footprint (gear picker).
            // One cell tall (1x1, 2x1): compact header so the initials fit.
            bool small = square || def.H == 1;
            if (small) Root.AddToClassList("small");
            Ui.SetRect(Root, x, y, square ? 1 : def.W, square ? 1 : def.H, cell);
            Root.tooltip = def.Name;

            if (def.Cooldown > 0)
            {
                Fill = Ui.El("charge");
                Fill.pickingMode = PickingMode.Ignore;
                Root.Insert(0, Fill);
            }
            // Header: the name in small text, then the damage/effect badges under it.
            var head = Ui.El("head");
            head.pickingMode = PickingMode.Ignore;
            var name = Ui.Lbl(def.Name, "name");
            name.pickingMode = PickingMode.Ignore;
            head.Add(name);
            Root.Add(head);
            var icon = Ui.Lbl(Visuals.Glyph(def), "icon");
            icon.pickingMode = PickingMode.Ignore;
            Root.Add(icon);

            // Stat badges under the name, always visible.
            var badges = Ui.El("stat-badges");
            badges.pickingMode = PickingMode.Ignore;
            foreach (var sb in Visuals.StatBadges(def, preview))
            {
                var badge = Ui.Lbl(sb.Text, "stat-badge " + sb.Kind + (sb.Buffed ? " buffed" : ""));
                badge.pickingMode = PickingMode.Ignore;
                badges.Add(badge);
            }
            // Cooldown: bottom-left tab; on 1x1 tiles it joins the badge row so the initials fit.
            if (cooldownMs > 0)
            {
                var cd = Ui.Lbl(Ui.Seconds(cooldownMs), (fasterCd ? "cd buffed" : "cd") + (small ? " inline" : ""));
                cd.pickingMode = PickingMode.Ignore;
                if (small) badges.Add(cd); else Root.Add(cd);
                Root.AddToClassList("has-cd");
            }
            if (badges.childCount > 0) head.Add(badges);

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
            // ^^: taking this item merges it into one you own (level up).
            if (upgrades)
            {
                var up = Ui.Lbl("^^", "upgrade-mark");
                up.pickingMode = PickingMode.Ignore;
                Root.Add(up);
                Root.AddToClassList("upgrades");
            }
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
        public static void Cells(VisualElement container, ItemGrid grid, float cell)
        {
            Cells(container, grid.width, grid.height, cell);
            // Closed cells (a partly unlocked column) read as gaps: nothing can go there.
            for (int x = 0, i = 0; x < grid.width; x++)
                for (int y = 0; y < grid.height; y++, i++)
                    if (grid.IsClosed(x, y)) container[i].AddToClassList("closed");
        }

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
            Cells(c, grid, cell);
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

        /// <summary>
        /// An enemy's grid for previews. A group encounter shows each member's own grid, labelled, side by side;
        /// onTap gets the index into the combined grid either way.
        /// </summary>
        public static VisualElement EnemyMini(FighterInput enemy, DefLookup getDef, float cell, System.Action<int> onTap = null)
        {
            var members = enemy.Members;
            if (members == null || members.Length <= 1) return Mini(enemy.Grid, getDef, cell, onTap);
            var row = Ui.El("enemy-group");
            foreach (var m in members)
            {
                var c = Ui.El("container mini");
                Cells(c, m.Width, enemy.Grid.height, cell);
                for (int i = 0; i < enemy.Grid.items.Count; i++)
                {
                    var p = enemy.Grid.items[i];
                    if (!m.Owns(p)) continue;
                    var t = new Tile(ItemLevels.ForItem(p, getDef), p.x - m.X0, p.y, cell, -1, p.Level);
                    int index = i;
                    if (onTap != null) t.Root.RegisterCallback<ClickEvent>(_ => onTap(index));
                    c.Add(t.Root);
                }
                row.Add(Ui.El("enemy-group-member", Ui.Lbl(m.Name, "muted enemy-group-name"), c));
            }
            return row;
        }
    }
}

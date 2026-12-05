using System;
using System.Globalization;
using UnityEngine.UIElements;

namespace GridBattle.UI
{
    /// <summary>Small element factories so view code reads like the layout it builds.</summary>
    public static class Ui
    {
        public static VisualElement El(string classes = null, params VisualElement[] children)
        {
            var e = new VisualElement();
            AddClasses(e, classes);
            foreach (var c in children) e.Add(c);
            return e;
        }

        public static Label Lbl(string text, string classes = null)
        {
            var l = new Label(text);
            AddClasses(l, classes);
            return l;
        }

        public static Button Btn(string text, string classes, Action onClick)
        {
            var b = new Button(onClick) { text = text };
            AddClasses(b, classes);
            return b;
        }

        public static void AddClasses(VisualElement e, string classes)
        {
            if (string.IsNullOrEmpty(classes)) return;
            foreach (var c in classes.Split(' ', StringSplitOptions.RemoveEmptyEntries)) e.AddToClassList(c);
        }

        public static void Show(VisualElement e, bool show) => e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;

        public static void SetRect(VisualElement e, int x, int y, int w, int h, float cell)
        {
            e.style.left = x * cell;
            e.style.top = y * cell;
            e.style.width = w * cell;
            e.style.height = h * cell;
        }

        /// <summary>"4s" / "2.5s".</summary>
        public static string Seconds(int ms)
        {
            double s = ms / 1000.0;
            return Math.Abs(s - Math.Round(s)) < 1e-9
                ? ((int)Math.Round(s)).ToString(CultureInfo.InvariantCulture) + "s"
                : s.ToString("0.0", CultureInfo.InvariantCulture) + "s";
        }

        /// <summary>Rerun a USS transition: remove the class now, add it next frame, remove it after holdMs.</summary>
        public static void Pulse(VisualElement e, string cls, long holdMs = 140)
        {
            e.RemoveFromClassList(cls);
            e.schedule.Execute(() => e.AddToClassList(cls)).ExecuteLater(1);
            e.schedule.Execute(() => e.RemoveFromClassList(cls)).ExecuteLater(holdMs);
        }
    }

    public enum Category { Weapon, Shield, Jewelry, Potion, Armor }

    /// <summary>Placeholder visuals: a short glyph per item on a tile coloured by category. Swap for real art later.</summary>
    public static class Visuals
    {
        public static Category CategoryOf(ItemDef d)
        {
            if (d.HasTag(Tag.Weapon)) return Category.Weapon;
            if (d.HasTag(Tag.Shield)) return Category.Shield;
            if (d.HasTag(Tag.Potion)) return Category.Potion;
            if (d.HasTag(Tag.Armor)) return Category.Armor;
            return Category.Jewelry;
        }

        public static string CatClass(ItemDef d) => "cat-" + CategoryOf(d).ToString().ToLowerInvariant();
        public static string RarityClass(Rarity r) => "rarity-" + r.ToString().ToLowerInvariant();

        /// <summary>Two-letter monogram from the item name ("Iron Sword" → "IS", "Dagger" → "Da").</summary>
        public static string Glyph(ItemDef d)
        {
            var words = d.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length >= 2) return (words[0].Substring(0, 1) + words[words.Length - 1].Substring(0, 1)).ToUpperInvariant();
            return words[0].Length >= 2 ? words[0].Substring(0, 2) : words[0];
        }

        public static string NodeGlyph(NodeType t)
        {
            switch (t)
            {
                case NodeType.Fight: return "⚔";
                case NodeType.Elite: return "☠";
                case NodeType.Boss: return "♛";
                case NodeType.Rest: return "☀";
                default: return "$";
            }
        }

        /// <summary>
        /// The numbers to print on a tile: what the item does each time it triggers (damage includes bonus
        /// damage from neighbours), as (text, css kind) pairs. Passive auras print nothing.
        /// </summary>
        public static System.Collections.Generic.List<(string text, string kind)> StatBadges(ItemDef def, ItemPreview p)
        {
            var list = new System.Collections.Generic.List<(string, string)>();
            foreach (var e in def.Effects)
            {
                if (e.Trigger == Trigger.Passive) continue;
                var a = e.Action;
                switch (a.Type)
                {
                    case ActionType.Damage: list.Add(((a.Amount + (p?.BonusDamage ?? 0)).ToString(), "dmg")); break;
                    case ActionType.Shield: list.Add((a.Amount.ToString(), "shield")); break;
                    case ActionType.Heal: list.Add((a.Amount.ToString(), "heal")); break;
                    case ActionType.Burn: list.Add((a.Amount.ToString(), "burn")); break;
                    case ActionType.Poison: list.Add((a.Amount.ToString(), "poison")); break;
                    case ActionType.Haste:
                    case ActionType.Slow:
                    case ActionType.Freeze:
                    case ActionType.Charge: list.Add((Ui.Seconds(a.Ms), "time")); break;
                }
            }
            if (list.Count == 0)
                foreach (var e in def.Effects)
                {
                    var a = e.Action;
                    if (a.Type == ActionType.MaxHp) list.Add(("+" + a.Amount, "heal"));
                    else if (a.Type == ActionType.BonusDamage) list.Add(("+" + a.Amount, "dmg"));
                    else if (a.Type == ActionType.Crit) list.Add((a.Pct + "%", "dmg"));
                    else if (a.Type == ActionType.ChargeSpeed) list.Add((a.Pct + "%", "time"));
                    else if (a.Type == ActionType.GrantOnFire && a.Granted != null && a.Granted.Amount > 0)
                        list.Add(("+" + a.Granted.Amount, a.Granted.Type == ActionType.Burn ? "burn" : a.Granted.Type == ActionType.Poison ? "poison" : a.Granted.Type == ActionType.Shield ? "shield" : "dmg"));
                }
            return list.Count > 3 ? list.GetRange(0, 3) : list;
        }

        /// <summary>True when adding this item would merge it with a level-1 copy already on the board.</summary>
        public static bool WouldMerge(BoardState board, string defId) =>
            board.grid.items.Exists(p => p.defId == defId && p.Level == 1) ||
            board.bench.items.Exists(p => p.defId == defId && p.Level == 1);

        public static string DescribeAction(GameAction a)
        {
            switch (a.Type)
            {
                case ActionType.Damage: return $"Deal {a.Amount} damage";
                case ActionType.Shield: return $"Gain {a.Amount} Shield";
                case ActionType.Heal: return $"Heal {a.Amount}";
                case ActionType.Cleanse: return "Remove all Burn and Poison";
                case ActionType.Burn: return $"Apply {a.Amount} Burn";
                case ActionType.Poison: return $"Apply {a.Amount} Poison";
                case ActionType.Haste: return $"Haste for {Ui.Seconds(a.Ms)}";
                case ActionType.Slow: return $"Slow for {Ui.Seconds(a.Ms)}";
                case ActionType.Freeze: return $"Freeze for {Ui.Seconds(a.Ms)}";
                case ActionType.Charge: return $"Charge {Ui.Seconds(a.Ms)}";
                case ActionType.BonusDamage: return $"+{a.Amount} damage";
                case ActionType.ChargeSpeed: return $"+{a.Pct}% charge speed";
                case ActionType.Crit: return $"+{a.Pct}% crit chance";
                case ActionType.MaxHp: return $"+{a.Amount} Max HP";
                case ActionType.GrantOnFire: return DescribeAction(a.Granted);
                default: return a.Type.ToString();
            }
        }

        public static string TriggerLabel(Trigger t)
        {
            switch (t)
            {
                case Trigger.OnFire: return "ON FIRE";
                case Trigger.OnBattleStart: return "BATTLE START";
                case Trigger.OnAdjacentFire: return "NEIGHBOUR FIRES";
                case Trigger.OnLowHP: return "LOW HP";
                default: return "PASSIVE";
            }
        }
    }
}

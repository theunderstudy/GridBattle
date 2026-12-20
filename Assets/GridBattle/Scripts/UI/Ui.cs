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

        /// <summary>Keep toggling a class every periodMs, so a USS transition on it breathes (stops with the element).</summary>
        public static void Breathe(VisualElement e, string cls = "glow", long periodMs = 700) =>
            e.schedule.Execute(() => e.ToggleInClassList(cls)).Every(periodMs);
    }

    /// <summary>Tile colour: the item's first parent category (Physical, Elemental, Divine, Defensive).</summary>
    public enum Category { Physical, Elemental, Divine, Defensive }

    /// <summary>Placeholder visuals: a short glyph per item on a tile coloured by category. Swap for real art later.</summary>
    public static class Visuals
    {
        public static Category CategoryOf(ItemDef d)
        {
            var parents = TagRules.ParentsOf(d.Tags);
            if (parents.Count == 0) return Category.Physical;
            switch (parents[0])
            {
                case Tag.Elemental: return Category.Elemental;
                case Tag.Divine: return Category.Divine;
                case Tag.Defensive: return Category.Defensive;
                default: return Category.Physical;
            }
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

        public struct StatBadge
        {
            public string Text;
            public string Kind;
            /// <summary>Raised by a neighbour's passive (bonus damage, granted burn, ...).</summary>
            public bool Buffed;
        }

        private static string KindOf(ActionType t)
        {
            switch (t)
            {
                case ActionType.Damage:
                case ActionType.Shatter: return "dmg";
                case ActionType.Shield: return "shield";
                case ActionType.Heal:
                case ActionType.HealPerBleed: return "heal";
                case ActionType.Burn: return "burn";
                case ActionType.Poison: return "poison";
                case ActionType.Bleed: return "bleed";
                case ActionType.Haste:
                case ActionType.Slow:
                case ActionType.Freeze:
                case ActionType.Charge: return "time";
                default: return null;
            }
        }

        private static bool IsTime(ActionType t) =>
            t == ActionType.Haste || t == ActionType.Slow || t == ActionType.Freeze || t == ActionType.Charge;

        /// <summary>
        /// The numbers to print on a tile: what the item does each time it triggers, including what neighbours'
        /// passives add (bonus damage, effects granted on fire). Boosted numbers are flagged. Items that only
        /// have passives show what they give instead.
        /// </summary>
        public static System.Collections.Generic.List<StatBadge> StatBadges(ItemDef def, ItemPreview p)
        {
            // Sum per action type so "deal 4 + apply 3 burn" plus a granted "+2 burn" reads 4 / 5.
            var order = new System.Collections.Generic.List<ActionType>();
            var amount = new System.Collections.Generic.Dictionary<ActionType, int>();
            var buffed = new System.Collections.Generic.HashSet<ActionType>();
            void Add(GameAction a, bool fromBonus)
            {
                if (a == null) return;
                if (a.Type == ActionType.GrantOnFire) { Add(a.Granted, fromBonus); return; }
                if (KindOf(a.Type) == null) return;
                int v = IsTime(a.Type) ? a.Ms : a.Amount;
                if (!amount.ContainsKey(a.Type)) { order.Add(a.Type); amount[a.Type] = 0; }
                amount[a.Type] += v;
                if (fromBonus) buffed.Add(a.Type);
            }

            foreach (var e in def.Effects)
                if (e.Trigger != Trigger.Passive) Add(e.Action, false);
            if (p != null)
            {
                foreach (var x in p.ExtraOnFire) Add(x.Action, true);
                if (p.BonusDamage != 0 && amount.ContainsKey(ActionType.Damage))
                {
                    amount[ActionType.Damage] += p.BonusDamage;
                    buffed.Add(ActionType.Damage);
                }
                if (p.DamagePct != 0 && amount.ContainsKey(ActionType.Damage))
                {
                    amount[ActionType.Damage] = JsMath.Round(amount[ActionType.Damage] * (100 + p.DamagePct) / 100.0);
                    buffed.Add(ActionType.Damage);
                }
                if ((p.BonusShield != 0 || p.ShieldPct != 0) && amount.ContainsKey(ActionType.Shield))
                {
                    amount[ActionType.Shield] = JsMath.Round((amount[ActionType.Shield] + p.BonusShield) * (100 + p.ShieldPct) / 100.0);
                    buffed.Add(ActionType.Shield);
                }
            }

            var list = new System.Collections.Generic.List<StatBadge>();
            foreach (var t in order)
                list.Add(new StatBadge
                {
                    Text = IsTime(t) ? Ui.Seconds(amount[t]) : amount[t].ToString(),
                    Kind = KindOf(t),
                    Buffed = buffed.Contains(t),
                });

            if (list.Count == 0)
                foreach (var e in def.Effects)
                {
                    var a = e.Action;
                    if (a.Type == ActionType.MaxHp) list.Add(new StatBadge { Text = "+" + a.Amount, Kind = "heal" });
                    else if (a.Type == ActionType.BonusDamage || a.Type == ActionType.FadingBonusDamage) list.Add(new StatBadge { Text = "+" + a.Amount, Kind = "dmg" });
                    else if (a.Type == ActionType.Crit) list.Add(new StatBadge { Text = a.Pct + "%", Kind = "dmg" });
                    else if (a.Type == ActionType.ChargeSpeed) list.Add(new StatBadge { Text = a.Pct + "%", Kind = "time" });
                    else if (a.Type == ActionType.GrantOnFire && a.Granted != null && a.Granted.Amount > 0)
                        list.Add(new StatBadge { Text = "+" + a.Granted.Amount, Kind = KindOf(a.Granted.Type) ?? "dmg" });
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
                case ActionType.Damage: return a.Pierce ? $"Deal {a.Amount} damage that ignores Shield" : $"Deal {a.Amount} damage";
                case ActionType.Shatter: return $"Shatter {a.Amount} enemy Shield";
                case ActionType.Shield: return $"Gain {a.Amount} Shield";
                case ActionType.Heal: return $"Heal {a.Amount}";
                case ActionType.Cleanse: return "Remove all Burn and Poison";
                case ActionType.Burn: return $"Apply {a.Amount} Burn";
                case ActionType.Poison: return $"Apply {a.Amount} Poison";
                case ActionType.Bleed: return $"Apply {a.Amount} Bleed";
                case ActionType.Haste: return $"Haste for {Ui.Seconds(a.Ms)}";
                case ActionType.Slow: return $"Slow for {Ui.Seconds(a.Ms)}";
                case ActionType.Freeze: return $"Freeze for {Ui.Seconds(a.Ms)}";
                case ActionType.Charge: return $"Charge {Ui.Seconds(a.Ms)}";
                case ActionType.BonusDamage: return $"+{a.Amount} damage";
                case ActionType.ChargeSpeed: return $"+{a.Pct}% charge speed";
                case ActionType.Crit: return $"+{a.Pct}% crit chance";
                case ActionType.MaxHp: return $"+{a.Amount} Max HP";
                case ActionType.GrantOnFire: return DescribeAction(a.Granted);
                case ActionType.HealPerBleed: return $"Heal {a.Amount} per enemy Bleed";
                case ActionType.FadingBonusDamage: return $"+{a.Amount} damage, -1 per fire";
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
                case Trigger.OnAllyTrigger: return "ALLY TRIGGERS";
                case Trigger.OnEnemyFire: return "ENEMY FIRES";
                default: return "PASSIVE";
            }
        }
    }
}

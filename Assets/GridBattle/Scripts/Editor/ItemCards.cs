using System;
using System.Collections.Generic;
using System.Linq;
using GridBattle.Content;
using UnityEngine;
using UnityEngine.UIElements;

namespace GridBattle.EditorTools
{
    /// <summary>Item cards as drawn by the Item Browser and the Drop Table windows: the item's size in cells, coloured by rarity.</summary>
    public static class ItemCards
    {
        public const float Cell = 30, Gap = 4;

        public static readonly Dictionary<Rarity, Color> RarityColors = new Dictionary<Rarity, Color>
        {
            { Rarity.Common, new Color32(0x8c, 0x90, 0xa0, 255) },
            { Rarity.Rare, new Color32(0x4a, 0xa3, 0xf0, 255) },
            { Rarity.Epic, new Color32(0xb4, 0x6c, 0xf0, 255) },
            { Rarity.Legendary, new Color32(0xf0, 0xb5, 0x4a, 255) },
        };

        public static Color ColorOf(Rarity r) => RarityColors.TryGetValue(r, out var c) ? c : Color.gray;

        private static readonly Color Plain = new Color(0.17f, 0.18f, 0.21f), Hover = new Color(0.21f, 0.22f, 0.26f), Picked = new Color(0.24f, 0.22f, 0.13f);

        /// <summary>A rarity group heading, as the browser draws it.</summary>
        public static Label Heading(Rarity r, string text)
        {
            var c = ColorOf(r);
            return new Label(text)
            {
                style =
                {
                    fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, color = c,
                    marginTop = 10, marginBottom = 4, paddingBottom = 2,
                    borderBottomWidth = 1, borderBottomColor = new Color(c.r, c.g, c.b, 0.4f),
                }
            };
        }

        /// <summary>A wrapping row of cards.</summary>
        public static VisualElement Row() => new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.FlexEnd } };

        /// <summary>
        /// One card. <paramref name="footer"/> replaces the default "cooldown · price" line when given; <paramref name="badge"/>
        /// is a small mark in the top-left corner (the Item Browser uses it for the drop table's circles).
        /// </summary>
        public static VisualElement Card(ItemAsset it, bool selected, Action onClick, string footer = null, string badge = null, string badgeTooltip = null)
        {
            var color = ColorOf(it.rarity);
            float w = Mathf.Max(1, it.width) * Cell * 2 + (it.width - 1) * Gap, h = Mathf.Max(1, it.height) * Cell * 2 + (it.height - 1) * Gap;
            var card = new VisualElement
            {
                tooltip = $"{it.displayName} ({it.id})\n{it.width}×{it.height} · {string.Join(", ", it.tags ?? Array.Empty<Tag>())}\n{it.description}",
                style =
                {
                    width = w, height = h, marginRight = 6, marginBottom = 6, paddingLeft = 3, paddingRight = 3, paddingTop = 3, paddingBottom = 3,
                    backgroundColor = selected ? Picked : Plain,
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
            if (footer == null)
            {
                footer = it.cooldownMs > 0 ? $"{it.cooldownMs / 1000f:0.#}s" : "passive";
                if (it.consumable) footer += " · used up";
                footer += $" · {it.price}g";
            }
            card.Add(new Label(footer) { style = { fontSize = 9, color = new Color(0.7f, 0.72f, 0.78f), unityTextAlign = TextAnchor.MiddleCenter } });

            if (!string.IsNullOrEmpty(badge))
            {
                card.style.paddingTop = 13; // room for the badge above the name
                card.Add(new Label(badge)
                {
                    tooltip = badgeTooltip ?? badge,
                    style =
                    {
                        position = Position.Absolute, top = -1, left = -1, fontSize = 8, paddingLeft = 3, paddingRight = 3, paddingTop = 1, paddingBottom = 1,
                        color = new Color(0.95f, 0.9f, 0.7f), backgroundColor = new Color(0.35f, 0.3f, 0.12f),
                        borderTopLeftRadius = 5, borderBottomRightRadius = 5,
                    }
                });
            }
            card.RegisterCallback<ClickEvent>(_ => onClick?.Invoke());
            card.RegisterCallback<MouseEnterEvent>(_ => { if (!selected) card.style.backgroundColor = Hover; });
            card.RegisterCallback<MouseLeaveEvent>(_ => { if (!selected) card.style.backgroundColor = Plain; });
            return card;
        }

        /// <summary>How many of the items carry each tag (a sub-tag counts for its parent), in enum order, zero counts left out.</summary>
        public static List<(Tag tag, int count)> TagCounts(IEnumerable<ItemAsset> items)
        {
            var list = items.Select(i => i.tags ?? Array.Empty<Tag>()).ToList();
            var result = new List<(Tag, int)>();
            foreach (Tag t in Enum.GetValues(typeof(Tag)))
            {
                int n = list.Count(tags => TagRules.HasTag(tags, t));
                if (n > 0) result.Add((t, n));
            }
            return result;
        }

        /// <summary>A wrapping row of tag chips: parents bold, their sub-tags after them. <paramref name="extra"/> adds text after a tag's count (e.g. a share of slots).</summary>
        public static VisualElement TagSummary(IEnumerable<ItemAsset> items, Func<Tag, string> extra = null)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, alignItems = Align.Center } };
            var counts = TagCounts(items);
            if (counts.Count == 0) { row.Add(new Label("no tags") { style = { fontSize = 10, color = new Color(0.5f, 0.52f, 0.58f) } }); return row; }
            foreach (var (tag, n) in counts)
            {
                bool parent = TagRules.ParentOf(tag) == null;
                var chip = new Label($"{tag} {n}{extra?.Invoke(tag)}")
                {
                    tooltip = parent ? $"{n} items are {tag} (by that tag or one of its sub-tags)" : $"{n} items are tagged {tag}",
                    style =
                    {
                        fontSize = parent ? 11 : 10, unityFontStyleAndWeight = parent ? FontStyle.Bold : FontStyle.Normal,
                        color = parent ? new Color(0.9f, 0.9f, 0.92f) : new Color(0.68f, 0.7f, 0.76f),
                        marginLeft = parent ? 10 : 2, marginRight = 2, marginBottom = 2, paddingLeft = 5, paddingRight = 5, paddingTop = 1, paddingBottom = 1,
                        backgroundColor = parent ? new Color(0.24f, 0.26f, 0.31f) : new Color(0.19f, 0.2f, 0.24f),
                        borderTopLeftRadius = 8, borderTopRightRadius = 8, borderBottomLeftRadius = 8, borderBottomRightRadius = 8,
                    }
                };
                row.Add(chip);
            }
            row.Children().First().style.marginLeft = 0;
            return row;
        }

        public static string Initials(string name)
        {
            var words = (name ?? "?").Split(new[] { ' ', '-', '\'' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return "?";
            if (words.Length == 1) return words[0].Length > 1 ? words[0].Substring(0, 2) : words[0];
            return string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0])));
        }
    }
}

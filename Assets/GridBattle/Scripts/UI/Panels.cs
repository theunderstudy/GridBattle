using System;
using System.Linq;
using UnityEngine.UIElements;
using static GridBattle.UI.Ui;

namespace GridBattle.UI
{
    /// <summary>Stateless builders for the side panels, overlays and full screens. Each one rebuilds its root.</summary>
    public static class Panels
    {
        // ---------------------------------------------------------------------------
        // Path
        // ---------------------------------------------------------------------------

        public sealed class PathHandlers
        {
            public Action<int> Select;
            public Action<MapNode> Go;
            public Action<FighterInput, int> InspectEnemyItem;
        }

        public static void Path(VisualElement root, RunState run, int selectedIndex, DefLookup getDef, float miniCell, PathHandlers h)
        {
            root.Clear();
            var step = Run.CurrentStep(run);
            if (step == null) return;

            var dots = El("path-dots");
            for (int i = 0; i < Run.StepsPerAct; i++)
            {
                var d = El("pdot" + (i < run.step ? " done" : i == run.step ? " now" : ""));
                if (i == Run.StepsPerAct - 1) d.AddToClassList("boss");
                dots.Add(d);
            }
            root.Add(El("row-between", Lbl($"Act {run.act} of {Run.Acts}", "title"), dots));

            bool locked = run.phase != RunPhase.Map;
            int sel = Math.Min(selectedIndex, step.choices.Count - 1);
            var enemies = step.choices.Select(n => n.HasEnemy ? Run.EnemyFor(run, n, getDef) : null).ToList();
            var choices = El("choices");
            for (int i = 0; i < step.choices.Count; i++)
            {
                var node = step.choices[i];
                int index = i;
                var card = Btn("", "choice type-" + node.type.ToString().ToLowerInvariant(), () => h.Select(index));
                if (i == sel) card.AddToClassList("selected");
                if (i < step.choices.Count - 1) card.AddToClassList("gap");
                card.SetEnabled(!locked);
                card.Add(Lbl(Visuals.NodeGlyph(node.type), "c-icon"));
                var body = El("c-body");
                if (node.type == NodeType.Rest)
                {
                    int max = Run.MaxHp(run, getDef);
                    int heal = Math.Min(JsMath.Round(max * Run.RestHeal), max - run.hp);
                    body.Add(Lbl("Rest", "c-name"));
                    body.Add(Lbl($"Heal 30% (+{heal} HP)", "c-sub"));
                }
                else if (node.type == NodeType.Shop)
                {
                    body.Add(Lbl("Merchant", "c-name"));
                    body.Add(Lbl("Buy items, heal, reroll", "c-sub"));
                }
                else
                {
                    var def = Enemies.Get(node.enemyId);
                    string tier = def.Tier == EnemyTier.Normal ? "" : def.Tier == EnemyTier.Elite ? "Elite · " : "Boss · ";
                    body.Add(Lbl(def.Name, "c-name"));
                    body.Add(Lbl($"{tier}Drops: {def.Theme}", "c-sub"));
                    body.Add(Lbl($"HP {enemies[i].Hp}", "c-hp"));
                }
                card.Add(body);
                choices.Add(card);
            }
            root.Add(choices);

            var chosen = step.choices[sel];
            var enemy = enemies[sel];
            if (enemy != null)
            {
                var prev = El("enemy-preview");
                prev.Add(Lbl($"{enemy.Name.ToUpperInvariant()}'S GEAR · TAP TO INSPECT", "zone-label"));
                prev.Add(GridDraw.Mini(enemy.Grid, getDef, miniCell, idx => h.InspectEnemyItem(enemy, idx)));
                root.Add(prev);
            }
            string label = chosen.type == NodeType.Rest ? "Rest" : chosen.type == NodeType.Shop ? "Visit merchant" : $"Fight {enemy?.Name}";
            var go = Btn(label, "primary go-btn", () => h.Go(chosen));
            go.SetEnabled(!locked);
            root.Add(go);
            if (locked) root.Add(Lbl("Choose your loot first.", "notice"));
        }

        // ---------------------------------------------------------------------------
        // Shop
        // ---------------------------------------------------------------------------

        public sealed class ShopHandlers
        {
            public Action<int> Inspect, BuyItem, BuyConsumable;
            public Action Heal, Reroll, Leave;
        }

        public static string ShopError(ShopFailure f)
        {
            switch (f)
            {
                case ShopFailure.Gold: return "Not enough gold.";
                case ShopFailure.Room: return "No room. Sell or move something first.";
                case ShopFailure.Sold: return "Already bought.";
                case ShopFailure.Full: return $"You can only carry {Run.MaxConsumables} consumables.";
                default: return "";
            }
        }

        public static void Shop(VisualElement root, RunState run, int? inspected, string message, DefLookup getDef, ShopHandlers h)
        {
            root.Clear();
            if (!run.HasShop) return;
            var shop = run.shop;
            root.Add(El("row-between", Lbl("Merchant", "title"), Lbl($"{run.gold} gold", "stat gold")));

            var items = El();
            for (int i = 0; i < shop.items.Count; i++)
            {
                var o = shop.items[i];
                var def = getDef(o.defId);
                int index = i;
                var card = El("shop-item " + Visuals.RarityClass(def.Rarity) + (o.sold ? " sold" : "") + (inspected == i ? " inspected" : ""));
                var info = Btn("", "si-info", () => h.Inspect(index));
                info.Add(Lbl(Visuals.Glyph(def), "l-icon " + Visuals.CatClass(def)));
                var meta = $"{def.Rarity} · {def.W}×{def.H}" + (Visuals.WouldMerge(run.board, o.defId) ? " · merges" : "");
                info.Add(El("sc-text", Lbl(def.Name, "si-name"), Lbl(meta, "si-meta rarity-label " + Visuals.RarityClass(def.Rarity))));
                var buy = Btn(o.sold ? "Sold" : $"{o.price} g", "si-buy", () => h.BuyItem(index));
                buy.SetEnabled(!o.sold && run.gold >= o.price);
                card.Add(info);
                card.Add(buy);
                items.Add(card);
            }
            root.Add(items);

            root.Add(Lbl($"CONSUMABLES ({run.consumables.Count}/{Run.MaxConsumables} CARRIED)", "zone-label"));
            var cons = El();
            for (int i = 0; i < shop.consumables.Count; i++)
            {
                var o = shop.consumables[i];
                var c = Consumables.Get(o.id);
                int index = i;
                var card = El("shop-con" + (o.sold ? " sold" : ""));
                card.Add(El("sc-text", Lbl(c.Name, "si-name"), Lbl(c.Description, "si-meta")));
                var buy = Btn(o.sold ? "Sold" : $"{o.price} g", "si-buy", () => h.BuyConsumable(index));
                buy.SetEnabled(!o.sold && run.gold >= o.price && run.consumables.Count < Run.MaxConsumables);
                card.Add(buy);
                cons.Add(card);
            }
            root.Add(cons);

            int max = Run.MaxHp(run, getDef);
            int healAmt = Math.Min(JsMath.Round(max * Run.HealServicePct), max - run.hp);
            int healCost = Run.HealServiceCost(run);
            var heal = Btn(shop.healUsed ? "Healed" : $"Heal +{healAmt} HP · {healCost} g", "svc", () => h.Heal());
            heal.SetEnabled(!shop.healUsed && run.gold >= healCost && healAmt > 0);
            var reroll = Btn($"Reroll items · {Run.RerollCost(shop)} g", "svc last", () => h.Reroll());
            reroll.SetEnabled(run.gold >= Run.RerollCost(shop));
            root.Add(El("services", heal, reroll));

            root.Add(Lbl(message, "shop-msg"));
            root.Add(Btn("Leave shop ▶", "primary go-btn", () => h.Leave()));
        }

        public static void ConsumablesBar(VisualElement root, RunState run, Action<int> onUse)
        {
            root.Clear();
            bool show = run.consumables.Count > 0 || run.buffs.Any;
            Show(root, show);
            if (!show) return;
            if (run.consumables.Count > 0)
            {
                root.Add(Lbl("CONSUMABLES · TAP TO USE", "zone-label"));
                var row = El("cons-row");
                for (int i = 0; i < run.consumables.Count; i++)
                {
                    var c = Consumables.Get(run.consumables[i]);
                    int index = i;
                    var b = Btn($"Use {c.Name}", "cons-chip", () => onUse(index));
                    b.tooltip = c.Description;
                    row.Add(b);
                }
                root.Add(row);
            }
            if (run.buffs.Any) root.Add(Lbl("Next fight: " + Consumables.Describe(run.buffs), "buff-line wrap"));
        }

        // ---------------------------------------------------------------------------
        // Item inspector
        // ---------------------------------------------------------------------------

        public static void Hint(VisualElement root)
        {
            root.Clear();
            root.Add(Lbl("Tap an item to inspect it. Drag items to rearrange your character and bench.", "muted wrap"));
        }

        /// <summary>Inspector for any item. p gives effective stats when the item sits in a grid.</summary>
        public static void ItemDetails(VisualElement root, ItemDef def, ItemPreview p, string note = null, int level = 1)
        {
            root.Clear();
            string rarity = level > 1 ? $"{def.Rarity} · Level {level}" : def.Rarity.ToString();
            var title = El(null, Lbl(def.Name, "d-name"), Lbl(rarity, "rarity-label " + Visuals.RarityClass(def.Rarity)));
            root.Add(El("d-head", Lbl(Visuals.Glyph(def), "d-icon " + Visuals.CatClass(def)), title));

            var chips = El("chips");
            chips.Add(Lbl($"{def.W}×{def.H}", "chip"));
            foreach (var t in def.Tags) chips.Add(Lbl(t.ToString(), "chip"));
            if (def.Cooldown > 0)
            {
                int eff = p?.EffectiveCooldown ?? def.Cooldown;
                var cd = Lbl($"Cooldown {Seconds(eff)}", "chip");
                if (eff != def.Cooldown) cd.AddToClassList("buffed");
                chips.Add(cd);
            }
            if (def.UsesPerBattle > 0) chips.Add(Lbl($"{def.UsesPerBattle}× per battle", "chip"));
            root.Add(chips);
            if (!string.IsNullOrEmpty(def.Description)) root.Add(Lbl(def.Description, "wrap"));
            if (level < ItemLevels.MaxLevel)
                root.Add(Lbl(level > 1 ? $"Merge with another level {level} {def.Name} for level {level + 1}: double stats."
                                       : $"Get another {def.Name} to merge them into level 2: double stats.", "d-note"));

            var list = El();
            foreach (var e in def.Effects)
            {
                string text = Visuals.DescribeAction(e.Action);
                var line = El("effect");
                if (e.Action.Type == ActionType.Damage && p != null && p.BonusDamage != 0)
                {
                    text = $"Deal {e.Action.Amount + p.BonusDamage} damage";
                    line.AddToClassList("buffed");
                }
                line.Add(Lbl(Visuals.TriggerLabel(e.Trigger), "trig"));
                line.Add(Lbl(text, "wrap"));
                list.Add(line);
            }
            if (p != null)
            {
                var bonuses = new System.Collections.Generic.List<string>();
                if (p.BonusDamage != 0) bonuses.Add($"+{p.BonusDamage} damage from neighbours");
                if (p.SpeedPct != 0) bonuses.Add($"+{p.SpeedPct}% charge speed from neighbours");
                int selfCrit = def.Effects.Where(e => e.Trigger == Trigger.Passive && e.Action.Type == ActionType.Crit &&
                                                     (e.Target == Target.ThisItem || e.Target == Target.Default)).Sum(e => e.Action.Pct);
                if (p.CritPct - selfCrit > 0) bonuses.Add($"+{p.CritPct - selfCrit}% crit from neighbours");
                foreach (var x in p.ExtraOnFire) bonuses.Add("Also: " + Visuals.DescribeAction(x.Action));
                foreach (var b in bonuses)
                {
                    var line = El("effect bonus");
                    line.Add(Lbl("BONUS", "trig"));
                    line.Add(Lbl(b, "wrap"));
                    list.Add(line);
                }
            }
            root.Add(list);

            if (note != null) root.Add(Lbl(note, "d-note"));
            else if (p != null && p.Adjacent.Count == 0 &&
                     def.Effects.Any(e => e.Target == Target.Adjacent || e.Trigger == Trigger.OnAdjacentFire))
                root.Add(Lbl("Nothing adjacent: its adjacency effects do nothing here.", "d-note"));
        }

        // ---------------------------------------------------------------------------
        // Overlays
        // ---------------------------------------------------------------------------

        private static VisualElement Modal(string classes = null)
        {
            var m = El("modal enter " + (classes ?? ""));
            m.schedule.Execute(() => m.RemoveFromClassList("enter")).ExecuteLater(16);
            return m;
        }

        public static void Grow(VisualElement overlay, Action<bool> onPick)
        {
            overlay.Clear();
            var card = Modal();
            card.Add(Lbl("Your character grows!", "modal-title"));
            card.Add(Lbl($"Add a column to your grid and gain +{Run.GrowthMaxHp} Max HP. Which side?", "modal-text"));
            card.Add(El("modal-row", Btn("◀ Left", "primary", () => onPick(true)), Btn("Right ▶", "primary last", () => onPick(false))));
            overlay.Add(card);
            Show(overlay, true);
        }

        public sealed class LootHandlers
        {
            /// <summary>Return false if the item didn't fit anywhere.</summary>
            public Func<int, bool> Take;
            public Action Skip, Rearrange;
        }

        public static void LootPick(VisualElement overlay, RunState run, DefLookup getDef, LootHandlers h)
        {
            overlay.Clear();
            var card = Modal("loot");
            card.Add(Lbl("Loot: choose one", "modal-title"));
            var msg = Lbl("", "loot-msg");
            var list = El("loot-cards");
            for (int i = 0; i < run.loot.Count; i++)
            {
                var o = run.loot[i];
                var def = getDef(o.defId);
                int index = i;
                var c = Btn("", "loot-card " + Visuals.RarityClass(def.Rarity) + (i == run.loot.Count - 1 ? " last" : ""), null);
                c.clicked += () =>
                {
                    if (!h.Take(index)) msg.text = "No room for that. Rearrange or discard something first.";
                };
                c.Add(Lbl(Visuals.Glyph(def), "l-icon " + Visuals.CatClass(def)));
                var body = El("l-body");
                body.Add(Lbl(def.Name, "l-name"));
                body.Add(Lbl($"{def.Rarity} · {def.W}×{def.H}", "rarity-label " + Visuals.RarityClass(def.Rarity)));
                body.Add(Lbl(def.Description, "l-desc"));
                if (Visuals.WouldMerge(run.board, o.defId)) body.Add(Lbl("MERGES WITH YOURS: LEVEL 2", "l-merge"));
                if (o.IsDrop) body.Add(Lbl($"DROPPED BY {o.droppedBy.ToUpperInvariant()}", "l-drop"));
                c.Add(body);
                list.Add(c);
            }
            card.Add(list);
            card.Add(msg);
            card.Add(El("modal-row", Btn("Rearrange first", null, () => h.Rearrange()),
                Btn($"Skip (+{Run.SkipLootGold} gold)", "last", () => h.Skip())));
            overlay.Add(card);
            Show(overlay, true);
        }

        public static void HideOverlay(VisualElement overlay)
        {
            overlay.Clear();
            Show(overlay, false);
        }

        // ---------------------------------------------------------------------------
        // Summary
        // ---------------------------------------------------------------------------

        public static void Summary(VisualElement root, RunState run, DefLookup getDef, float miniCell, Action onContinue)
        {
            root.Clear();
            bool won = run.phase == RunPhase.Won;
            var card = El("panel summary " + (won ? "win" : "lose"));
            card.Add(Lbl(won ? "Victory!" : "Defeated", "summary-title"));
            card.Add(Lbl(won ? "The Warlord has fallen. Your legend is complete."
                : $"Slain by {(string.IsNullOrEmpty(run.killedBy) ? "an enemy" : run.killedBy)} in Act {run.act}.", "muted wrap"));
            var stats = El("summary-stats");
            void Stat(string label, int value, bool last = false) =>
                stats.Add(El("sstat" + (last ? " last" : ""), Lbl(value.ToString(), "sv"), Lbl(label, "sl")));
            Stat("Fights won", run.stats.fightsWon);
            Stat("Elites", run.stats.elitesWon);
            Stat("Bosses", run.stats.bossesWon);
            Stat("Act reached", run.act, true);
            card.Add(stats);
            if (run.settled) card.Add(Lbl($"+{run.renownEarned} Renown", "summary-renown"));
            card.Add(Lbl("FINAL BUILD", "zone-label"));
            card.Add(GridDraw.Mini(run.board.grid, getDef, miniCell));
            card.Add(Btn("Continue to camp", "primary wide", onContinue));
            root.Add(card);
        }

        // ---------------------------------------------------------------------------
        // Camp (hub)
        // ---------------------------------------------------------------------------

        public sealed class HubHandlers
        {
            public Action Start, DevRenown;
            public Action<UpgradeId> BuyUpgrade;
            public Action<string> UnlockItem;
        }

        private static VisualElement Section(string title, string hint)
        {
            var s = El("panel");
            s.Add(El("section-head", Lbl(title, "section-title"), Lbl(hint, "muted")));
            return s;
        }

        public static void Hub(VisualElement root, MetaState meta, string message, DefLookup getDef, float miniCell, HubHandlers h)
        {
            root.Clear();
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("hub-scroll");
            var wrap = El("hub");

            wrap.Add(El("hub-head",
                El(null, Lbl("Camp", "hub-title"), Lbl("Spend Renown to grow stronger between runs.", "muted")),
                Lbl($"{meta.renown} Renown", "renown")));
            var s = meta.stats;
            wrap.Add(Lbl($"Runs {s.runs} · Wins {s.wins} · Best act {(s.bestAct > 0 ? s.bestAct.ToString() : "–")} · Renown earned {s.totalRenown}", "muted"));
            if (!string.IsNullOrEmpty(message)) wrap.Add(Lbl(message, "hub-msg"));

            var kit = MetaData.Warrior;
            var start = El("panel hub-start");
            start.Add(El("hs-info", Lbl("YOUR HERO", "hs-label"), Lbl(kit.Name, "hs-name"), Lbl(kit.Description, "muted wrap")));
            start.Add(GridDraw.Mini(new ItemGrid(3, 3, kit.Items), getDef, miniCell));
            start.Add(Btn("Begin run", "primary begin", () => h.Start()));
            wrap.Add(start);

            var ups = Section("Upgrades", "Permanent, apply to every run");
            foreach (var u in MetaData.Upgrades)
            {
                int lv = Meta.Level(meta, u.Id);
                var cost = Meta.NextUpgradeCost(meta, u.Id);
                var pips = El("pips");
                for (int i = 0; i < u.Costs.Length; i++) pips.Add(El("pip" + (i < lv ? " on" : "")));
                var id = u.Id;
                var btn = Btn(cost == null ? "Max" : $"{cost} R", "up-buy", () => h.BuyUpgrade(id));
                btn.SetEnabled(cost != null && meta.renown >= cost.Value);
                ups.Add(El("up-row", El("up-text", Lbl(u.Name, "up-name"), Lbl(u.PerLevel, "muted"), pips), btn));
            }
            wrap.Add(ups);

            var items = Section("Item unlocks", "Adds them to shops and loot");
            foreach (var (itemId, cost) in MetaData.ItemUnlocks)
            {
                var def = getDef(itemId);
                bool owned = meta.items.Contains(itemId);
                var btn = Btn(owned ? "Unlocked" : $"{cost} R", "up-buy", () => h.UnlockItem(itemId));
                btn.SetEnabled(!owned && meta.renown >= cost);
                items.Add(El("up-row " + Visuals.RarityClass(def.Rarity),
                    Lbl(Visuals.Glyph(def), "l-icon " + Visuals.CatClass(def)),
                    El("up-text", Lbl(def.Name, "up-name"), Lbl($"{def.Rarity} · {def.Description}", "muted wrap")),
                    btn));
            }
            wrap.Add(items);

            wrap.Add(Btn("Dev: +50 Renown", "dev-btn", () => h.DevRenown()));
            scroll.Add(wrap);
            root.Add(scroll);
        }
    }
}

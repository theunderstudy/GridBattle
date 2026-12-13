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

        /// <summary>
        /// PC encounter details for one map node (current row or a later one): who or what it is, HP, drops,
        /// the enemy's gear, and the travel button when it's on the current row.
        /// </summary>
        public static void Encounter(VisualElement root, RunState run, int mapIndex, int choice, DefLookup getDef, float miniCell, PathHandlers h)
        {
            root.Clear();
            if (mapIndex < 0 || mapIndex >= run.map.Count) return;
            var choices = run.map[mapIndex].choices;
            if (choices.Count == 0) return;
            var node = choices[Math.Max(0, Math.Min(choice, choices.Count - 1))];
            int current = (run.act - 1) * Run.StepsPerAct + run.step;
            int act = mapIndex / Run.StepsPerAct + 1, step = mapIndex % Run.StepsPerAct;
            bool isCurrent = mapIndex == current;

            var head = El("enc-head");
            head.Add(Lbl(Visuals.NodeGlyph(node.type), "map-node enc-icon type-" + node.type.ToString().ToLowerInvariant()));
            var title = El(null);
            head.Add(title);
            root.Add(head);

            FighterInput enemy = null;
            if (node.type == NodeType.Rest)
            {
                int max = Run.MaxHp(run, getDef);
                title.Add(Lbl("Rest", "title"));
                title.Add(Lbl(isCurrent ? $"Heal 30% of Max HP (+{Math.Min(JsMath.Round(max * Run.RestHeal), max - run.hp)} HP)" : "Heal 30% of Max HP", "muted wrap"));
            }
            else if (node.type == NodeType.Shop)
            {
                title.Add(Lbl("Merchant", "title"));
                title.Add(Lbl("Buy items, heal, reroll stock.", "muted wrap"));
            }
            else
            {
                var def = Enemies.Get(node.enemyId);
                // Later fights scale with the step they're on, so preview them as of that step.
                var at = run;
                if (!isCurrent)
                {
                    at = run.Clone();
                    at.act = act;
                    at.step = step;
                }
                enemy = Run.EnemyFor(at, node, getDef);
                string tier = def.Tier == EnemyTier.Normal ? "Fight" : def.Tier == EnemyTier.Elite ? "Elite" : "Boss";
                title.Add(Lbl(def.Name, "title"));
                title.Add(Lbl(tier, "enc-tier tier-" + def.Tier.ToString().ToLowerInvariant()));
                var stats = El("enc-stats");
                stats.Add(Lbl($"HP {enemy.Hp}", "chip enc-hp"));
                stats.Add(Lbl($"+{Run.GoldForWin(def.Tier, act) + (run.mods?.goldPerWinBonus ?? 0)} gold", "chip enc-gold"));
                root.Add(stats);
                var prev = El("enemy-preview");
                prev.Add(GridDraw.Mini(enemy.Grid, getDef, miniCell, idx => h.InspectEnemyItem(enemy, idx)));
                root.Add(prev);
            }

            if (isCurrent)
            {
                bool locked = run.phase != RunPhase.Map;
                bool reachable = Run.CanReach(run, node);
                string label = !reachable ? "Out of reach" : node.type == NodeType.Rest ? "Rest" : node.type == NodeType.Shop ? "Visit merchant" : $"Fight {enemy?.Name}";
                var go = Btn(label, "primary go-btn", () => h.Go(node));
                go.SetEnabled(!locked && reachable);
                root.Add(go);
                if (locked) root.Add(Lbl("Choose your loot first.", "notice"));
            }
        }

        /// <summary>PC character card: portrait, name, HP bar and the numbers that carry into the next fight.</summary>
        public static void CharacterInfo(VisualElement root, RunState run, DefLookup getDef)
        {
            root.Clear();
            var kit = MetaData.Warrior;
            int max = Run.MaxHp(run, getDef);
            int hp = Math.Max(0, run.hp);

            // Placeholder portrait until there's character art.
            var portrait = El("char-portrait", Lbl("⚔", "char-portrait-icon"));
            var who = El("char-who", Lbl(kit.Name, "char-name"), Lbl($"Act {run.act} · Step {run.step + 1} of {Run.StepsPerAct}", "muted char-sub"));
            root.Add(El("char-head", portrait, who));

            var bar = El("char-hp-bar");
            var fill = El("char-hp-fill");
            float frac = max > 0 ? (float)hp / max : 0;
            fill.style.width = Length.Percent(frac * 100f);
            fill.EnableInClassList("low", frac <= 0.3f);
            bar.Add(fill);
            bar.Add(Lbl($"{hp} / {max} HP", "char-hp-text"));
            root.Add(bar);

            var stats = El("char-stats");
            void Stat(string label, string value) => stats.Add(El("char-stat", Lbl(value, "char-stat-value"), Lbl(label, "char-stat-label")));
            Stat("GRID", $"{run.board.grid.width}×{run.board.grid.height}");
            Stat("ITEMS", run.board.grid.items.Count.ToString());
            Stat("WINS", run.stats.fightsWon.ToString());
            Stat("HEAL/WIN", $"{JsMath.Round((run.mods?.postWinHeal ?? Run.PostWinHeal) * 100)}%");
            root.Add(stats);
        }

        // ---------------------------------------------------------------------------
        // Shop
        // ---------------------------------------------------------------------------

        public sealed class ShopHandlers
        {
            public Action<int> Inspect, BuyItem;
            public Action Heal, Reroll, Leave;
        }

        public static string ShopError(ShopFailure f)
        {
            switch (f)
            {
                case ShopFailure.Gold: return "Not enough gold.";
                case ShopFailure.Room: return "No room. Sell or move something first.";
                case ShopFailure.Sold: return "Already bought.";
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

        /// <summary>
        /// PC merchant, shown in the map area: stock laid out as item tiles at their real size,
        /// each with its price underneath. Services go in the side panel. Click a tile to inspect it.
        /// </summary>
        public static void ShopPc(VisualElement root, VisualElement side, RunState run, int? inspected, string message, DefLookup getDef, float cell, ShopHandlers h)
        {
            root.Clear();
            if (!run.HasShop) return;
            var shop = run.shop;

            var head = El("shop-head", Lbl("$", "map-node type-shop enc-icon"),
                El("shop-title", Lbl("Merchant", "title"), Lbl("Click an item to inspect it. Bought items go to your bench.", "muted shop-sub")));
            head.Add(El("spacer"));
            head.Add(Btn("Leave merchant ▶", "primary shop-leave", () => h.Leave()));
            root.Add(head);

            var shelf = El("shop-shelf");
            for (int i = 0; i < shop.items.Count; i++)
            {
                var o = shop.items[i];
                var def = getDef(o.defId);
                int index = i;
                var slot = El("shop-slot" + (o.sold ? " sold" : "") + (inspected == i ? " inspected" : ""));
                var box = El("container mini shop-box");
                GridDraw.Cells(box, def.W, def.H, cell);
                var tile = new Tile(def, 0, 0, cell);
                tile.Root.RegisterCallback<ClickEvent>(_ => h.Inspect(index));
                box.Add(tile.Root);
                box.RegisterCallback<ClickEvent>(_ => h.Inspect(index));
                slot.Add(box);
                if (Visuals.WouldMerge(run.board, o.defId) && !o.sold) slot.Add(Lbl("MERGES", "shop-merge"));
                var buy = Btn(o.sold ? "Sold" : $"{o.price} g", "si-buy shop-price", () => h.BuyItem(index));
                buy.SetEnabled(!o.sold && run.gold >= o.price);
                slot.Add(buy);
                shelf.Add(slot);
            }
            root.Add(shelf);

            // Services go in the side panel, so the stock gets the full map area.
            side.Clear();
            int max = Run.MaxHp(run, getDef);
            int healAmt = Math.Min(JsMath.Round(max * Run.HealServicePct), max - run.hp);
            int healCost = Run.HealServiceCost(run);
            var heal = Btn(shop.healUsed ? "Healed" : $"Heal +{healAmt} HP · {healCost} g", "svc", () => h.Heal());
            heal.SetEnabled(!shop.healUsed && run.gold >= healCost && healAmt > 0);
            var reroll = Btn($"Reroll items · {Run.RerollCost(shop)} g", "svc last", () => h.Reroll());
            reroll.SetEnabled(run.gold >= Run.RerollCost(shop));
            side.Add(Lbl("SERVICES", "zone-label"));
            side.Add(El("services", heal, reroll));

            if (!string.IsNullOrEmpty(message)) root.Add(Lbl(message, "shop-msg"));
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
        /// <param name="headAction">Optional control anchored to the right of the name (the Sell button).</param>
        public static void ItemDetails(VisualElement root, ItemDef def, ItemPreview p, string note = null, int level = 1, VisualElement headAction = null)
        {
            root.Clear();
            string rarity = level > 1 ? $"{def.Rarity} · Level {level}" : def.Rarity.ToString();
            var title = El("d-title", Lbl(def.Name, "d-name"), Lbl(rarity, "rarity-label " + Visuals.RarityClass(def.Rarity)));
            var head = El("d-head", Lbl(Visuals.Glyph(def), "d-icon " + Visuals.CatClass(def)), title);
            if (headAction != null) head.Add(headAction);
            root.Add(head);

            var chips = El("chips");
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
            if (!string.IsNullOrEmpty(def.Description)) root.Add(Lbl(def.Description, "wrap d-desc"));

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
            public Action DevRenown;
            public Action<string> StartAdventure;
            public Action<int, string> SelectGear, UnlockGear;
            public Action<UpgradeId> BuyUpgrade;
            public Action<string> UnlockItem;
        }

        private static VisualElement Section(string title, string hint)
        {
            var s = El("panel");
            s.Add(El("section-head", Lbl(title, "section-title"), Lbl(hint, "muted")));
            return s;
        }

        /// <summary>
        /// Landing screen: pick starting gear (left), choose an adventure (centre), buy upgrades and unlocks (right).
        /// Stacks into one column in portrait.
        /// </summary>
        public static void Hub(VisualElement root, MetaState meta, string message, DefLookup getDef, float miniCell, HubHandlers h)
        {
            // Reuse the scroll view so re-rendering (picking gear, buying upgrades) keeps the scroll position.
            var scroll = root.Q<ScrollView>(className: "hub-scroll");
            if (scroll == null)
            {
                root.Clear();
                scroll = new ScrollView(ScrollViewMode.Vertical);
                scroll.AddToClassList("hub-scroll");
                root.Add(scroll);
            }
            else scroll.Clear();
            var wrap = El("hub landing");

            var st = meta.stats;
            wrap.Add(El("hub-head",
                El(null, Lbl("Grid Battle", "hub-title"),
                    Lbl($"Runs {st.runs} · Wins {st.wins} · Best act {(st.bestAct > 0 ? st.bestAct.ToString() : "–")}", "muted")),
                Lbl($"{meta.renown} Renown", "renown")));
            wrap.Add(Lbl(message ?? "", "hub-msg"));

            var cols = El("landing-cols");

            // ---- gear ----
            var gear = El("panel landing-col gear-col");
            var kit = MetaData.Warrior;
            gear.Add(Lbl("YOUR GEAR", "hs-label"));
            gear.Add(Lbl(kit.Name, "hs-name"));
            gear.Add(El("gear-preview", GridDraw.Mini(new ItemGrid(3, 3, Meta.Kit(meta)), getDef, Math.Max(miniCell, 44))));
            for (int slot = 0; slot < MetaData.GearSlots.Length; slot++)
            {
                var def = MetaData.GearSlots[slot];
                string chosen = Meta.Gear(meta, slot);
                gear.Add(Lbl(def.Name.ToUpperInvariant(), "zone-label gear-slot-label"));
                var row = El("gear-options");
                foreach (var id in def.Options)
                {
                    bool empty = string.IsNullOrEmpty(id);
                    var item = empty ? null : getDef(id);
                    bool available = Meta.GearAvailable(meta, slot, id);
                    int cost = def.CostOf(id);
                    int s2 = slot;
                    string itemId = id;
                    var b = Btn("", "gear-opt " + (empty ? "gear-empty" : Visuals.RarityClass(item.Rarity)) + (id == chosen ? " chosen" : "") + (available ? "" : " locked"),
                        () => { if (available) h.SelectGear(s2, itemId); else h.UnlockGear(s2, itemId); });
                    b.Add(Lbl(empty ? "–" : Visuals.Glyph(item), "gear-glyph " + (empty ? "" : Visuals.CatClass(item))));
                    b.Add(Lbl(empty ? "None" : item.Name, "gear-name"));
                    if (!available) b.Add(Lbl($"{cost} R", "gear-cost"));
                    b.tooltip = empty ? "Leave this slot empty." : item.Description;
                    if (!available) b.SetEnabled(meta.renown >= cost);
                    row.Add(b);
                }
                gear.Add(row);
                gear.Add(Lbl(string.IsNullOrEmpty(chosen) ? "Empty. Unlock a trinket with Renown." : getDef(chosen).Description, "gear-desc"));
            }
            cols.Add(gear);

            // ---- adventures ----
            var adv = El("landing-col adventure-col");
            adv.Add(Lbl("CHOOSE YOUR ADVENTURE", "hs-label adv-heading"));
            foreach (var a in Adventures.All)
            {
                string id = a.Id;
                var card = El("panel adventure-card available");
                card.Add(Lbl("♣", "adv-art"));
                card.Add(Lbl(a.Name, "adv-name"));
                card.Add(Lbl(string.Join("  ·  ", a.ActNames), "adv-acts"));
                card.Add(Lbl(a.Description, "muted wrap adv-desc"));
                card.Add(Btn("Embark ▶", "primary adv-go", () => h.StartAdventure(id)));
                adv.Add(card);
            }
            var soon = El("panel adventure-card soon");
            soon.Add(Lbl("?", "adv-art"));
            soon.Add(Lbl("More adventures", "adv-name"));
            soon.Add(Lbl("Coming soon.", "muted"));
            adv.Add(soon);
            cols.Add(adv);

            // ---- upgrades ----
            var right = El("landing-col upgrade-col");
            var ups = Section("Upgrades", "Permanent, apply to every run");
            foreach (var u in MetaData.Upgrades)
            {
                int lv = Meta.Level(meta, u.Id);
                var cost = Meta.NextUpgradeCost(meta, u.Id);
                var pips = El("pips");
                for (int i = 0; i < u.Costs.Length; i++) pips.Add(El("pip" + (i < lv ? " on" : "")));
                var uid = u.Id;
                var btn = Btn(cost == null ? "Max" : $"{cost} R", "up-buy", () => h.BuyUpgrade(uid));
                btn.SetEnabled(cost != null && meta.renown >= cost.Value);
                ups.Add(El("up-row", El("up-text", Lbl(u.Name, "up-name"), Lbl(u.PerLevel, "muted"), pips), btn));
            }
            right.Add(ups);

            var unlocks = Section("Item unlocks", "Adds them to shops and loot");
            foreach (var (itemId, cost) in MetaData.ItemUnlocks)
            {
                var def = getDef(itemId);
                bool owned = meta.items.Contains(itemId);
                var btn = Btn(owned ? "Unlocked" : $"{cost} R", "up-buy", () => h.UnlockItem(itemId));
                btn.SetEnabled(!owned && meta.renown >= cost);
                unlocks.Add(El("up-row " + Visuals.RarityClass(def.Rarity),
                    Lbl(Visuals.Glyph(def), "l-icon " + Visuals.CatClass(def)),
                    El("up-text", Lbl(def.Name, "up-name"), Lbl($"{def.Rarity} · {def.Description}", "muted wrap")),
                    btn));
            }
            right.Add(unlocks);
            right.Add(Btn("Dev: +50 Renown", "dev-btn", () => h.DevRenown()));
            cols.Add(right);

            wrap.Add(cols);
            scroll.Add(wrap);
        }
    }
}

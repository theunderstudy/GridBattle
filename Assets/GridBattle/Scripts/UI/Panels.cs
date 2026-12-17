using System.Collections.Generic;
using System;
using System.Linq;
using UnityEngine.UIElements;
using static GridBattle.UI.Ui;

namespace GridBattle.UI
{
    /// <summary>Stateless builders for the side panels, overlays and full screens. Each one rebuilds its root.</summary>
    public static class Panels
    {
        /// <summary>Size of the one-cell item tiles in the landing gear picker.</summary>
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
                    body.Add(Lbl("Buy items, heal", "c-sub"));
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
            var title = El("enc-title");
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
                title.Add(Lbl("Buy items and heal.", "muted wrap"));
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
                stats.Add(Lbl($"HP {Battle.Preview(enemy, getDef).MaxHp}", "chip enc-hp")); // full HP, item bonuses included
                stats.Add(Lbl($"+{Run.GoldForWin(def.Tier, act) + (run.mods?.goldPerWinBonus ?? 0)} gold", "chip enc-gold"));
                var possible = Materials.Possible(def.Id, def.Tier, act);
                foreach (var m in Materials.All)
                {
                    int n = Materials.Get(possible, m);
                    if (n <= 0) continue;
                    int pct = m == Material.Gem ? Materials.GemChance(def.Tier, act) : Materials.DropChance(def.Tier, act);
                    var chip = Lbl($"+{n} {Materials.Name(m, n)}" + (pct < 100 ? $" · {pct}%" : ""), "chip enc-mat mat-" + m.ToString().ToLowerInvariant());
                    chip.tooltip = pct < 100 ? $"{pct}% chance to drop on a win" : "Always drops on a win";
                    stats.Add(chip);
                }
                root.Add(stats);
                var prev = El("enemy-preview");
                prev.Add(GridDraw.Mini(enemy.Grid, getDef, miniCell, idx => h.InspectEnemyItem(enemy, idx)));
                root.Add(prev);
            }

            if (isCurrent)
            {
                bool locked = run.phase != RunPhase.Map;
                bool reachable = Run.CanReach(run, node);
                string label = !reachable ? "Out of reach" : node.type == NodeType.Rest ? "Rest ▶" : node.type == NodeType.Shop ? "Visit ▶" : "Fight ▶";
                // Sits in the header, to the right of the encounter's name.
                var go = Btn(label, "primary go-btn enc-go", () => h.Go(node));
                go.SetEnabled(!locked && reachable);
                head.Add(go);
                if (locked) root.Add(Lbl("Choose your loot first.", "notice"));
            }
        }

        /// <summary>A row of material chips ("2 Wood" "1 Metal"), or a muted note when the bag is empty.</summary>
        public static VisualElement MaterialRow(int[] bag, string classes, string emptyText = null, string prefix = "")
        {
            var row = El("mat-row " + (classes ?? ""));
            foreach (var m in Materials.All)
            {
                int n = Materials.Get(bag, m);
                if (n > 0) row.Add(Lbl($"{prefix}{n} {Materials.Name(m, n)}", "chip mat-chip mat-" + m.ToString().ToLowerInvariant()));
            }
            if (row.childCount == 0 && emptyText != null) row.Add(Lbl(emptyText, "muted"));
            return row;
        }

        /// <summary>A weapon upgrade's cost: a Renown chip, then the material chips.</summary>
        private static VisualElement UpgradeCostRow(MetaState meta, string id)
        {
            var row = MaterialRow(Meta.NextGearUpgradeCost(meta, id), null);
            int? renown = Meta.NextGearUpgradeRenown(meta, id);
            if (renown != null) row.Insert(0, Lbl($"{renown} Renown", "chip mat-chip mat-renown"));
            return row;
        }

        /// <summary>PC character card: portrait, name, HP bar and the numbers that carry into the next fight.</summary>
        public static void CharacterInfo(VisualElement root, RunState run, DefLookup getDef, Action openSkills = null)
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
            root.Add(MaterialRow(run.materials, "char-mats", "Materials this run: none yet"));
            if (openSkills != null)
            {
                bool ready = SkillPanel.AnyAffordable(run, getDef);
                var btn = Btn($"Skill tree · {run.xp} XP", "char-skills-btn" + (ready ? " ready" : ""), openSkills);
                btn.tooltip = ready ? "You can learn a skill" : "Win fights to earn XP";
                root.Add(El("char-skills", btn));
            }
        }

        // ---------------------------------------------------------------------------
        // Shop
        // ---------------------------------------------------------------------------

        public sealed class ShopHandlers
        {
            public Action<int> Inspect, BuyItem;
            public Action Heal, Leave;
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
            heal.AddToClassList("last");
            root.Add(El("services", heal));

            root.Add(Lbl(message, "shop-msg"));
            root.Add(Btn("Leave shop ▶", "primary go-btn", () => h.Leave()));
        }

        /// <summary>
        /// PC merchant, shown in the map area: stock laid out as item tiles at their real size,
        /// each with its price underneath. Services go in the side panel. Click a tile to inspect it.
        /// </summary>
        /// <summary>
        /// The largest cell size (up to <paramref name="cell"/>) that fits every shop item on one row. A slot is the
        /// tile (or the price button, if wider) plus its padding, border and margin.
        /// </summary>
        private static float ShelfCell(List<int> widths, float avail, float cell)
        {
            if (float.IsNaN(avail) || avail <= 0) return cell;
            const float chrome = 2 * 5 + 2 * 2 + 2 * 4, minSlot = 52;
            for (float c = cell; c > 28; c -= 1)
                if (widths.Sum(w => Math.Max(w * c + 4, minSlot) + chrome) <= avail - 8) return c;
            return 28;
        }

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
            cell = ShelfCell(shop.items.Select(o => getDef(o.defId).W).ToList(), root.contentRect.width, cell);
            for (int i = 0; i < shop.items.Count; i++)
            {
                var o = shop.items[i];
                var def = getDef(o.defId);
                int index = i;
                var slot = El("shop-slot" + (o.sold ? " sold" : "") + (inspected == i ? " inspected" : ""));
                var box = El("container mini shop-box");
                GridDraw.Cells(box, def.W, def.H, cell);
                var tile = new Tile(def, 0, 0, cell, upgrades: !o.sold && Visuals.WouldMerge(run.board, o.defId));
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
            heal.AddToClassList("last");
            side.Add(Lbl("SERVICES", "zone-label"));
            side.Add(El("services", heal));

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
            if (def.Consumable) chips.Add(Lbl("Used up when it fires", "chip"));
            else if (def.UsesPerBattle > 0) chips.Add(Lbl($"{def.UsesPerBattle}× per battle", "chip"));
            root.Add(chips);
            if (!string.IsNullOrEmpty(def.Description)) root.Add(Lbl(def.Description, "wrap d-desc"));

            var list = El();
            foreach (var e in def.Effects)
            {
                string text = Visuals.DescribeAction(e.Action);
                var line = El("effect");
                if (e.Action.Type == ActionType.Damage && p != null && (p.BonusDamage != 0 || p.DamagePct != 0))
                {
                    text = $"Deal {JsMath.Round((e.Action.Amount + p.BonusDamage) * (100 + p.DamagePct) / 100.0)} damage";
                    line.AddToClassList("buffed");
                }
                else if (e.Action.Type == ActionType.Shield && p != null && (p.BonusShield != 0 || p.ShieldPct != 0))
                {
                    text = $"Gain {JsMath.Round((e.Action.Amount + p.BonusShield) * (100 + p.ShieldPct) / 100.0)} Shield";
                    line.AddToClassList("buffed");
                }
                line.Add(Lbl(Visuals.TriggerLabel(e.Trigger), "trig"));
                line.Add(Lbl(text, "wrap"));
                list.Add(line);
            }
            if (p != null)
            {
                var bonuses = new System.Collections.Generic.List<string>();
                if (p.BonusDamage != 0) bonuses.Add($"+{p.BonusDamage} damage from neighbours and skills");
                if (p.DamagePct != 0) bonuses.Add($"+{p.DamagePct}% damage from skills");
                if (p.BonusShield != 0) bonuses.Add($"+{p.BonusShield} shield from skills");
                if (p.ShieldPct != 0) bonuses.Add($"+{p.ShieldPct}% shield from skills");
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
            public Action<int> Inspect, Take;
            public Action Pass;
            /// <summary>Makes a reward tile draggable onto the board (tap inspects it).</summary>
            public Func<int, IManipulator> Dragger;
        }

        /// <summary>Loot choice drawn in place (where the map was), not as a modal: the rewards sit on one
        /// grid as real-shaped tiles. Click to inspect in the item panel; Take adds it, or drag it onto the board.</summary>
        public static void LootInline(VisualElement root, RunState run, DefLookup getDef, float cell, int? inspected, string message, LootHandlers h)
        {
            root.Clear();
            var card = El("loot-inline");
            var take = Btn("Take", "primary loot-take", () => { if (inspected.HasValue) h.Take(inspected.Value); });
            take.SetEnabled(inspected.HasValue);
            if (inspected.HasValue) take.text = $"Take {getDef(run.loot[inspected.Value].defId).Name}";
            card.Add(El("loot-head", Lbl("Victory! Choose your reward", "loot-title"), El("spacer"), take,
                Btn("Pass", "loot-skip", () => h.Pass())));
            if (run.lastXp > 0)
                card.Add(Lbl($"+{run.lastXp} XP · {run.xp} to spend on the skill tree", "loot-xp"));
            if (!Materials.IsEmpty(run.lastMaterials))
                card.Add(El("loot-mats", Lbl("Materials found:", "muted"), MaterialRow(run.lastMaterials, null, null, "+")));
            if (run.lastConsumed != null && run.lastConsumed.Count > 0)
                card.Add(Lbl("Used up: " + string.Join(", ", run.lastConsumed), "loot-used"));
            card.Add(Lbl("Click a reward to inspect it, or drag it onto your grid or bench. ^^ upgrades an item you own.", "muted loot-sub"));

            // One grid, items side by side with a free column between them.
            int width = 0, height = 1;
            foreach (var o in run.loot)
            {
                var d = getDef(o.defId);
                width += d.W;
                height = Math.Max(height, d.H);
            }
            width += Math.Max(0, run.loot.Count - 1);
            height = Math.Max(height, 2);
            var grid = El("container loot-grid");
            GridDraw.Cells(grid, width, height, cell);
            int x = 0;
            for (int i = 0; i < run.loot.Count; i++)
            {
                var o = run.loot[i];
                var def = getDef(o.defId);
                var tile = new Tile(def, x, 0, cell, upgrades: Visuals.WouldMerge(run.board, o.defId));
                if (inspected == i) tile.Root.AddToClassList("selected");
                tile.Root.AddManipulator(h.Dragger(i));
                grid.Add(tile.Root);
                x += def.W + 1;
            }
            card.Add(El("loot-grid-wrap", grid));
            card.Add(Lbl(message ?? "", "loot-msg"));
            root.Add(card);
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
            if (run.settled && !Materials.IsEmpty(run.materials)) card.Add(MaterialRow(run.materials, "summary-mats", null, "+"));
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
            /// <summary>Erase all progress (Renown, materials, crafted items, upgrades, stats). Asked to confirm first.</summary>
            public Action ResetProgress;
            public Action<string> StartAdventure;
            public Action<UpgradeId> BuyUpgrade;
            /// <summary>Craft a locked item into the first free backpack spot; upgrade an owned weapon.</summary>
            public Action<string> Craft, UpgradeGear;
            /// <summary>Build a drag-and-drop view over the starting grid (Grid) and backpack (Bench) elements.</summary>
            public Func<VisualElement, VisualElement, BoardView> MakeBoard;
            /// <summary>Select a not-yet-crafted item (Craft tab) to show it in the details panel.</summary>
            public Action<string> SelectLocked;
            /// <summary>Open or close the forge menu; switch its tab; select an owned item by id (upgrade list).</summary>
            public Action ToggleForge;
            public Action<ForgeTab> SetForgeTab;
            public Action<string> SelectOwned;
        }

        public enum ForgeTab { Craft, Upgrade, Renown }

        /// <summary>What's selected on the landing screen: an owned item on the board, or a not-yet-crafted item in the forge.</summary>
        public sealed class HubSelection
        {
            public ItemRef? Owned;
            public string Locked;
        }

        /// <summary>Hub grid cell size: a 6-wide backpack fits the left column, and 1×1 tiles keep their initials.</summary>
        public const float HubCell = 52;

        private static VisualElement Section(string title, string hint)
        {
            var s = El("panel");
            s.Add(El("section-head", Lbl(title, "section-title"), Lbl(hint, "muted")));
            return s;
        }

        /// <summary>Small bar of what the profile holds: Renown, then each material (zeros dimmed). extra adds materials not yet banked (found this run).</summary>
        public static VisualElement Inventory(MetaState meta, int[] extra = null)
        {
            var bar = El("inventory-bar");
            bar.Add(Lbl($"{meta.renown} Renown", "inv-item inv-renown"));
            var bag = extra == null ? meta.materials : Materials.Add(meta.materials, extra);
            foreach (var m in Materials.All)
            {
                int n = Materials.Get(bag, m);
                bar.Add(Lbl($"{n} {Materials.Name(m, n)}", "inv-item mat-" + m.ToString().ToLowerInvariant() + (n == 0 ? " inv-zero" : "")));
            }
            return bar;
        }

        /// <summary>
        /// Landing screen. Left: inventory and the backpack of owned items. Centre: adventures, then the Warrior's
        /// starting grid; while the forge is open, the forge menu (Craft, Upgrade, Renown tabs) covers it. Right: the
        /// Forge button, then details of the selected item. Drag items between the backpack and starting grid.
        /// Stacks into one column in portrait.
        /// </summary>
        public static void Hub(VisualElement root, MetaState meta, string message, DefLookup getDef, HubSelection sel,
            bool forgeOpen, ForgeTab tab, HubHandlers h)
        {
            // Reuse the scroll view so re-rendering (dragging, crafting, upgrades) keeps the scroll position.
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

            // Only shown when there's something to say (e.g. "Not enough materials.").
            if (!string.IsNullOrEmpty(message)) wrap.Add(Lbl(message, "hub-msg"));

            var cols = El("landing-cols");
            var startEl = El("container start-grid");
            var packEl = El("container backpack-grid");

            // ---- backpack ----
            var left = El("panel landing-col gear-col");
            left.Add(Inventory(meta));
            left.Add(El("section-head", Lbl("Backpack", "section-title"), Lbl("Everything you own", "muted")));
            left.Add(El("hub-grid-wrap", packEl));
            cols.Add(left);

            // ---- adventures and the starting grid, or the forge menu over them ----
            // The starting grid is built either way so the board view has both containers; while the forge is open
            // it isn't attached, so nothing can be dropped onto it.
            var mid = El("landing-col adventure-col");
            var hero = El("panel start-panel");
            hero.Add(El("section-head", Lbl(MetaData.Warrior.Name, "hs-name"), Lbl("Starting grid: what you begin each run with", "muted")));
            hero.Add(El("hub-grid-wrap", startEl));
            cols.Add(mid);

            // ---- forge button, then item details ----
            var right = El("landing-col upgrade-col");
            var forgeBtn = Btn(forgeOpen ? "Close forge  ✕" : "⚒  Forge", "forge-btn" + (forgeOpen ? " open" : ""), () => h.ToggleForge());
            right.Add(forgeBtn);
            var details = El("panel details hub-details");
            right.Add(details);
            if (!forgeOpen)
            {
                right.Add(Btn("Dev: +50 Renown, +materials", "dev-btn", () => h.DevRenown()));
                right.Add(ResetRow(h));
            }
            cols.Add(right);

            // The board view renders both grids and handles dragging between them.
            var view = h.MakeBoard(startEl, packEl);

            if (!forgeOpen)
            {
                foreach (var a in Adventures.All)
                {
                    string id = a.Id;
                    var card = El("panel adventure-card available");
                    card.Add(Lbl("♣", "adv-art"));
                    card.Add(Lbl(a.Name, "adv-name"));
                    card.Add(Lbl(string.Join("  ·  ", a.ActNames), "adv-acts"));
                    card.Add(Lbl(a.Description, "muted wrap adv-desc"));
                    card.Add(Btn("Embark ▶", "primary adv-go", () => h.StartAdventure(id)));
                    mid.Add(card);
                }
                mid.Add(hero);
            }
            else mid.Add(Forge(meta, view, getDef, sel, tab, h));

            wrap.Add(cols);
            scroll.Add(wrap);

            HubDetails(details, meta, view.State, getDef, sel, h);
            // After a hover preview, the controller puts the selection's details back with this.
            details.userData = (Action)(() => HubDetails(details, meta, view.State, getDef, sel, h));
        }

        /// <summary>"Reset progress" that asks for a second click (with Cancel) before erasing anything.</summary>
        private static VisualElement ResetRow(HubHandlers h)
        {
            var row = El("reset-row");
            Button reset = null, cancel = null;
            Label warn = null;
            bool armed = false;
            reset = Btn("Reset progress", "reset-btn", () =>
            {
                if (armed) { h.ResetProgress(); return; }
                armed = true;
                reset.text = "Erase everything";
                reset.AddToClassList("confirm");
                Ui.Show(cancel, true);
                Ui.Show(warn, true);
            });
            cancel = Btn("Cancel", "reset-btn", () =>
            {
                armed = false;
                reset.text = "Reset progress";
                reset.RemoveFromClassList("confirm");
                Ui.Show(cancel, false);
                Ui.Show(warn, false);
            });
            warn = Lbl("Renown, materials, crafted items, upgrades and stats. This can't be undone.", "reset-warn");
            Ui.Show(cancel, false);
            Ui.Show(warn, false);
            row.Add(reset);
            row.Add(cancel);
            row.Add(warn);
            return row;
        }

        /// <summary>The forge menu: tabs for crafting new items, upgrading weapons, and Renown upgrades.</summary>
        private static VisualElement Forge(MetaState meta, BoardView view, DefLookup getDef, HubSelection sel, ForgeTab tab, HubHandlers h)
        {
            var forge = El("panel forge");
            var tabs = El("forge-tabs");
            foreach (ForgeTab t in Enum.GetValues(typeof(ForgeTab)))
            {
                var tt = t;
                string label = t == ForgeTab.Craft ? "Craft" : t == ForgeTab.Upgrade ? "Upgrade" : "Renown";
                tabs.Add(Btn(label, "forge-tab" + (t == tab ? " on" : ""), () => h.SetForgeTab(tt)));
            }
            forge.Add(tabs);
            var body = El("forge-body");
            forge.Add(body);

            if (tab == ForgeTab.Craft)
            {
                var craftable = Meta.Craftable(meta);
                body.Add(Lbl("Crafted items go into your backpack.", "muted wrap forge-hint"));
                if (craftable.Count == 0) { body.Add(Lbl(MetaData.Unlocks.Length == 0 ? "Nothing to craft yet." : "Everything is crafted.", "muted")); return forge; }
                // Grouped by category in a fixed order; cheapest first within each.
                foreach (var cat in CraftOrder)
                {
                    var items = craftable.Where(u => Visuals.CategoryOf(getDef(u.ItemId)) == cat.cat)
                        .OrderBy(u => u.Cost.Sum()).ThenBy(u => getDef(u.ItemId).Name).ToList();
                    if (items.Count == 0) continue;
                    body.Add(Lbl(cat.name, "forge-cat"));
                    foreach (var u in items)
                    {
                        var def = getDef(u.ItemId);
                        string id = u.ItemId;
                        bool afford = Materials.CanAfford(meta.materials, u.Cost);
                        var info = El("forge-up-text", El("forge-up-title", Lbl(def.Name, "up-name"), Lbl($"{def.W}×{def.H}", "muted")), MaterialRow(u.Cost, null));
                        var btn = Btn("Craft", "up-buy", () => h.Craft(id));
                        btn.SetEnabled(afford);
                        var row = El("up-row forge-up-row" + (afford ? " affordable" : ""), Lbl(Visuals.Glyph(def), "d-icon forge-up-icon " + Visuals.CatClass(def)), info, btn);
                        if (sel?.Locked == id) row.AddToClassList("selected");
                        row.RegisterCallback<ClickEvent>(e => { if (!(e.target is Button)) h.SelectLocked(id); });
                        body.Add(row);
                    }
                }
            }
            else if (tab == ForgeTab.Upgrade)
            {
                body.Add(Lbl("Upgraded weapons start every run at their new level.", "muted wrap forge-hint"));
                var weapons = Meta.Owned(meta).Where(id => Meta.Upgradable(id, getDef)).ToList();
                if (weapons.Count == 0) body.Add(Lbl("Craft a weapon first.", "muted"));
                foreach (var id in weapons)
                {
                    var def = getDef(id);
                    int lv = Meta.GearLevel(meta, id);
                    var cost = Meta.NextGearUpgradeCost(meta, id);
                    var pips = El("pips");
                    for (int i = 1; i < ItemLevels.MaxLevel; i++) pips.Add(El("pip" + (i < lv ? " on" : "")));
                    var info = El("forge-up-text", El("forge-up-title", Lbl(def.Name, "up-name"), Lbl(cost == null ? $"Level {lv} (max)" : $"Level {lv} → {lv + 1}", "muted"), pips));
                    var btn = Btn(cost == null ? "Max" : "Upgrade", "up-buy", () => h.UpgradeGear(id));
                    btn.SetEnabled(Meta.CanAffordGearUpgrade(meta, id));
                    if (cost != null) info.Add(UpgradeCostRow(meta, id));
                    var row = El("up-row forge-up-row", Lbl(Visuals.Glyph(def), "d-icon forge-up-icon " + Visuals.CatClass(def)), info, btn);
                    if (sel?.Owned.HasValue == true && Board.GetItem(view.State, sel.Owned.Value)?.defId == id) row.AddToClassList("selected");
                    row.RegisterCallback<ClickEvent>(e => { if (!(e.target is Button)) h.SelectOwned(id); });
                    body.Add(row);
                }
            }
            else
            {
                body.Add(Lbl("Permanent upgrades bought with Renown. They apply to every run.", "muted wrap forge-hint"));
                foreach (var u in MetaData.Upgrades)
                {
                    int lv = Meta.Level(meta, u.Id);
                    var cost = Meta.NextUpgradeCost(meta, u.Id);
                    var pips = El("pips");
                    for (int i = 0; i < u.Costs.Length; i++) pips.Add(El("pip" + (i < lv ? " on" : "")));
                    var uid = u.Id;
                    var btn = Btn(cost == null ? "Max" : $"{cost} R", "up-buy", () => h.BuyUpgrade(uid));
                    btn.SetEnabled(cost != null && meta.renown >= cost.Value);
                    body.Add(El("up-row", El("up-text", Lbl(u.Name, "up-name"), Lbl(u.PerLevel, "muted"), pips), btn));
                }
                body.Add(Btn("Dev: +50 Renown, +materials", "dev-btn", () => h.DevRenown()));
            }
            return forge;
        }

        private static readonly (Category cat, string name)[] CraftOrder =
        {
            (Category.Weapon, "Weapons"), (Category.Shield, "Shields"), (Category.Armor, "Armour"),
            (Category.Jewelry, "Trinkets"), (Category.Potion, "Potions"),
        };

        /// <summary>Details of the selected landing-screen item, with Upgrade (owned weapons) or Craft (locked items).</summary>
        private static void HubDetails(VisualElement root, MetaState meta, BoardState layout, DefLookup getDef, HubSelection sel, HubHandlers h)
        {
            root.Clear();
            var owned = sel?.Owned.HasValue == true ? Board.GetItem(layout, sel.Owned.Value) : null;
            if (owned != null)
            {
                string id = owned.defId;
                bool inGrid = sel.Owned.Value.Container == ContainerId.Grid;
                VisualElement action = null;
                int[] next = null;
                if (Meta.Upgradable(id, getDef))
                {
                    next = Meta.NextGearUpgradeCost(meta, id);
                    var up = Btn(next == null ? "Max level" : $"Upgrade to Lv {owned.Level + 1}", "gear-upgrade", () => h.UpgradeGear(id));
                    up.SetEnabled(Meta.CanAffordGearUpgrade(meta, id));
                    action = up;
                }
                ItemDetails(root, ItemLevels.ForItem(owned, getDef), null,
                    inGrid ? "In your starting grid." : "In your backpack. Drag it into your starting grid to take it on runs.", owned.Level, action);
                if (next != null) root.Add(El("gear-upgrade-cost", Lbl("Upgrade costs", "muted"), UpgradeCostRow(meta, id)));
                return;
            }
            var locked = sel?.Locked != null ? MetaData.Unlock(sel.Locked) : null;
            if (locked != null && !Meta.IsOwned(meta, locked.ItemId))
            {
                string id = locked.ItemId;
                var craft = Btn("Craft", "primary gear-upgrade", () => h.Craft(id));
                craft.SetEnabled(Materials.CanAfford(meta.materials, locked.Cost));
                ItemDetails(root, getDef(id), null, "Not crafted yet. Press Craft to make it; it goes into your backpack.", 1, craft);
                root.Add(El("gear-upgrade-cost", Lbl("Craft costs", "muted"), MaterialRow(locked.Cost, null)));
                return;
            }
            root.Add(Lbl("Item details", "section-title"));
            root.Add(Lbl("Click an item to see it here. Drag items between your backpack and starting grid.", "muted wrap hub-hint"));
        }
    }
}

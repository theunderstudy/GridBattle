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
            root.Add(El("row-between", Lbl(Run.StepLabel(run), "title"), dots));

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
                // Later fights scale with the step they're on, and are laid out for the grid you'll have by then.
                var at = isCurrent ? run : Run.AsOf(run, act, step);
                enemy = Run.EnemyFor(at, node, getDef);
                string tier = def.Tier == EnemyTier.Normal ? "Fight" : def.Tier == EnemyTier.Elite ? "Elite" : "Boss";
                title.Add(Lbl(def.Name, "title"));
                title.Add(Lbl(tier, "enc-tier tier-" + def.Tier.ToString().ToLowerInvariant()));
                var stats = El("enc-stats");
                stats.Add(Lbl($"HP {Battle.Preview(enemy, getDef).MaxHp}", "chip enc-hp")); // full HP, item bonuses included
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
                string label = !reachable ? "Out of reach" : node.type == NodeType.Rest ? "Rest ▶" : node.type == NodeType.Shop ? "Visit ▶" : "Fight ▶";
                // Sits in the header, to the right of the encounter's name.
                var go = Btn(label, "primary go-btn enc-go", () => h.Go(node));
                go.SetEnabled(!locked && reachable);
                head.Add(go);
                if (locked) root.Add(Lbl("Choose your loot first.", "notice"));
            }
        }

        /// <summary>
        /// The fight just won (shown while choosing the reward): the enemy as you fought it, marked Defeated, with
        /// what the win gave. Rebuilt from the run (previous map step and the node taken), so it survives a reload.
        /// False when there's no finished fight to show.
        /// </summary>
        public static bool Defeated(VisualElement root, RunState run, DefLookup getDef, float miniCell, PathHandlers h)
        {
            int prev = (run.act - 1) * Run.StepsPerAct + run.step - 1;
            if (run.phase != RunPhase.Loot || prev < 0 || prev >= run.map.Count) return false;
            var choices = run.map[prev].choices;
            if (run.lastChoice < 0 || run.lastChoice >= choices.Count || !choices[run.lastChoice].HasEnemy) return false;
            var node = choices[run.lastChoice];
            var def = Enemies.Get(node.enemyId);
            int act = prev / Run.StepsPerAct + 1;
            var at = run.Clone();
            at.act = act;
            at.step = prev % Run.StepsPerAct;
            var enemy = Run.EnemyFor(at, node, getDef);

            root.Clear();
            var head = El("enc-head");
            head.Add(Lbl(Visuals.NodeGlyph(node.type), "map-node enc-icon done type-" + node.type.ToString().ToLowerInvariant()));
            string tier = def.Tier == EnemyTier.Normal ? "Fight" : def.Tier == EnemyTier.Elite ? "Elite" : "Boss";
            head.Add(El("enc-title", Lbl(def.Name, "title"), Lbl($"✓ Defeated · {tier}", "enc-tier enc-defeated")));
            root.Add(head);
            var stats = El("enc-stats");
            stats.Add(Lbl($"+{Run.GoldForWin(def.Tier, act) + (run.mods?.goldPerWinBonus ?? 0)} gold", "chip enc-gold"));
            if (run.lastXp > 0) stats.Add(Lbl($"+{run.lastXp} XP", "chip enc-xp"));
            root.Add(stats);
            var grid = El("enemy-preview defeated");
            grid.Add(GridDraw.Mini(enemy.Grid, getDef, miniCell, idx => h.InspectEnemyItem(enemy, idx)));
            root.Add(grid);
            root.Add(Lbl("Choose your reward, then pick your next path.", "muted wrap enc-next"));
            return true;
        }

        /// <summary>PC character card: portrait, name, HP bar and the numbers that carry into the next fight.</summary>
        /// <summary>Character panel: portrait, HP, the skills learned this run, and the Skill tree button.
        /// openSkills opens the tree, with a skill selected when given its id.</summary>
        /// <summary>Mouse over / off a learned skill square in the character panel: the controller shows its details.</summary>
        public static Action<SkillNodeDef, int, string> SkillHovered;
        /// <summary>Mouse over a talent square in the character panel.</summary>
        public static Action<TalentStatus> TalentHovered;
        public static Action SkillUnhovered;

        private static string Initials(string name)
        {
            var words = name.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);
            return words.Length >= 2 ? $"{char.ToUpperInvariant(words[0][0])}{char.ToUpperInvariant(words[1][0])}" : name.Substring(0, Math.Min(2, name.Length));
        }

        /// <summary>A learned skill in the details panel: name, branch, tier and what it does at that tier.</summary>
        /// <param name="status">Whether it's working with your grid right now (conditional skills only).</param>
        public static void SkillDetails(VisualElement root, SkillNodeDef n, int rank, string status = null, bool active = true)
        {
            root.Clear();
            var icon = Lbl(Initials(n.Name), "d-icon");
            icon.style.backgroundColor = SkillPanel.BranchColors[n.Branch];
            string sub = n.Branch + " skill" + (n.MaxRank > 1 ? $" · Tier {rank}/{n.MaxRank}" : "");
            root.Add(El("d-head", icon, El("d-title", Lbl(n.Name, "d-name"), Lbl(sub, "rarity-label muted"))));
            root.Add(Lbl(Skills.Describe(n, rank), "wrap d-desc"));
            if (status != null) root.Add(Lbl(status, "wrap skill-status " + (active ? "on" : "off")));
            if (rank < n.MaxRank) root.Add(Lbl("Next tier: " + Skills.Describe(n, rank + 1), "muted wrap d-desc"));
            root.Add(Lbl("Click to open it in the skill tree.", "muted wrap"));
        }

        public static void CharacterInfo(VisualElement root, RunState run, DefLookup getDef, Action<string> openSkills = null)
        {
            root.Clear();
            var kit = MetaData.Pilgrim;
            int max = Run.MaxHp(run, getDef);
            int hp = Math.Max(0, run.hp);

            // Placeholder portrait until there's character art.
            var portrait = El("char-portrait", Lbl("⚔", "char-portrait-icon"));
            bool ready = openSkills != null && SkillPanel.AnyAffordable(run, getDef);
            if (ready)
            {
                // A badge on the portrait while there's a skill to learn; clicking the portrait opens the tree.
                var badge = Lbl("+", "char-portrait-badge");
                badge.tooltip = "You can learn a skill";
                portrait.Add(badge);
                Ui.Breathe(badge);
                portrait.RegisterCallback<ClickEvent>(_ => openSkills(null));
            }
            var who = El("char-who", Lbl(kit.Name, "char-name"), Lbl($"{Run.StepLabel(run)} · Step {run.step + 1} of {Run.StepsPerAct}", "muted char-sub"));
            root.Add(El("char-head", portrait, who));

            var bar = El("char-hp-bar");
            var fill = El("char-hp-fill");
            float frac = max > 0 ? (float)hp / max : 0;
            fill.style.width = Length.Percent(frac * 100f);
            fill.EnableInClassList("low", frac <= 0.3f);
            bar.Add(fill);
            bar.Add(Lbl($"{hp} / {max} HP", "char-hp-text"));
            root.Add(bar);

            // Skills learned this run, in tree order, as squares in rows: the first row at the bottom, filling left
            // to right. Each shows initials and tier; hovering shows the details, clicking opens it in the tree.
            var ranks = run.SkillRanks();
            // Skills that depend on your grid (Martial Law, Duelist, ...) go first, so they sit in the bottom row and
            // stay visible; each shows whether it's working right now.
            var owned = Skills.All.Where(n => ranks.TryGetValue(n.Id, out int r) && r > 0)
                .OrderByDescending(n => Skills.ActiveOn(n, run.board.grid, getDef).conditional).ToList();
            var list = El("char-skill-list");
            var squares = new List<VisualElement>();
            var talentSquares = new List<VisualElement>();
            // Loadout talents unlocked by Camp Level come first: always visible, lit only while the grid meets them.
            foreach (var ts in Talents.Status(run.board.grid, run.talentLevel, getDef).Where(t => t.Unlocked))
            {
                var tsq = El("char-skill-sq talent " + (ts.Active ? "active" : "inactive"));
                tsq.Add(Lbl(ts.Def.Short, "csq-glyph"));
                var tdot = El("csq-state");
                tdot.pickingMode = PickingMode.Ignore;
                tsq.Add(tdot);
                tsq.tooltip = ts.Def.Name + " · talent · " + (ts.Active ? "active" : "inactive");
                var cur = ts;
                tsq.RegisterCallback<PointerEnterEvent>(e => { if (e.pointerType == PointerType.mouse) TalentHovered?.Invoke(cur); });
                tsq.RegisterCallback<PointerLeaveEvent>(e => { if (e.pointerType == PointerType.mouse) SkillUnhovered?.Invoke(); });
                talentSquares.Add(tsq);
            }
            if (owned.Count == 0 && talentSquares.Count == 0)
                list.Add(Lbl("No skills yet. Win fights for XP, then learn skills from the tree.", "muted wrap char-skill-empty"));
            foreach (var n in owned)
            {
                int rank = ranks[n.Id];
                var sq = El("char-skill-sq");
                sq.style.borderLeftColor = sq.style.borderRightColor = sq.style.borderTopColor = sq.style.borderBottomColor = SkillPanel.BranchColors[n.Branch];
                sq.Add(Lbl(Initials(n.Name), "csq-glyph"));
                if (n.MaxRank > 1) sq.Add(Lbl($"{rank}/{n.MaxRank}", "csq-tier"));
                var (conditional, active, reason) = Skills.ActiveOn(n, run.board.grid, getDef);
                if (conditional)
                {
                    sq.AddToClassList(active ? "active" : "inactive");
                    var dot = El("csq-state");
                    dot.pickingMode = PickingMode.Ignore;
                    sq.Add(dot);
                }
                sq.tooltip = n.Name + (reason != null ? " · " + (active ? "active" : "inactive") : "");
                string id = n.Id;
                var node = n;
                if (openSkills != null) sq.RegisterCallback<ClickEvent>(_ => openSkills(id));
                sq.RegisterCallback<PointerEnterEvent>(e => { if (e.pointerType == PointerType.mouse) SkillHovered?.Invoke(node, rank, reason); });
                sq.RegisterCallback<PointerLeaveEvent>(e => { if (e.pointerType == PointerType.mouse) SkillUnhovered?.Invoke(); });
                squares.Add(sq);
            }
            if (squares.Count + talentSquares.Count > 0)
            {
                // Rows from the bottom: small talent squares first, then the skills above them.
                const float slot = 48, talentSlot = 30; // square + right margin
                float lastWidth = -1;
                void Rows(List<VisualElement> items, float w, float width)
                {
                    int perRow = float.IsNaN(width) || width < w ? 6 : Math.Max(1, (int)(width / w));
                    for (int r = 0; r * perRow < items.Count; r++)
                    {
                        var row = El("char-skill-row");
                        foreach (var sq in items.Skip(r * perRow).Take(perRow)) row.Add(sq);
                        list.Add(row);
                    }
                }
                void Layout(float width)
                {
                    if (Math.Abs(width - lastWidth) < 1) return;
                    lastWidth = width;
                    list.Clear();
                    Rows(talentSquares, talentSlot, width);
                    Rows(squares, slot, width);
                }
                Layout(root.contentRect.width);
                list.RegisterCallback<GeometryChangedEvent>(e => Layout(e.newRect.width));
            }
            root.Add(list);
            if (openSkills != null)
            {
                var btn = Btn(ready ? $"★ Learn a skill · {run.xp} XP" : $"Skill tree · {run.xp} XP",
                    "char-skills-btn" + (ready ? " ready" : ""), () => openSkills(null));
                btn.tooltip = ready ? "You can learn a skill" : "Win fights to earn XP";
                if (ready) Ui.Breathe(btn);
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
            if (def.Exclusive == Exclusivity.Teaser) chips.Add(Lbl("From beyond the Inferno", "chip buffed"));
            else if (def.Exclusive == Exclusivity.Elite) chips.Add(Lbl("Elite gear", "chip"));
            else if (def.Exclusive == Exclusivity.Boss) chips.Add(Lbl("Boss gear", "chip"));
            else if (def.Exclusive == Exclusivity.Event) chips.Add(Lbl("Event reward", "chip"));
            else if (def.Exclusive == Exclusivity.Signature) chips.Add(Lbl("Signature gear", "chip"));
            else if (def.ShopCircle >= 0) chips.Add(Lbl("Merchant special", "chip"));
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
                if (p.BonusDamage != 0) bonuses.Add($"+{p.BonusDamage} bonus damage");
                if (p.DamagePct != 0) bonuses.Add($"+{p.DamagePct}% damage from skills");
                if (p.BonusShield != 0) bonuses.Add($"+{p.BonusShield} bonus shield");
                if (p.ShieldPct != 0) bonuses.Add($"+{p.ShieldPct}% shield from skills");
                if (p.SpeedPct != 0) bonuses.Add($"+{p.SpeedPct}% charge speed");
                int selfCrit = def.Effects.Where(e => e.Trigger == Trigger.Passive && e.Action.Type == ActionType.Crit &&
                                                     (e.Target == Target.ThisItem || e.Target == Target.Default)).Sum(e => e.Action.Pct);
                if (p.CritPct - selfCrit > 0) bonuses.Add($"+{p.CritPct - selfCrit}% crit chance");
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
            {
                bool ready = SkillPanel.AnyAffordable(run, getDef);
                card.Add(Lbl($"+{run.lastXp} XP · {run.xp} to spend on the skill tree" + (ready ? " · ★ you can learn a skill!" : ""),
                    "loot-xp" + (ready ? " ready" : "")));
            }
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
            card.Add(Lbl(won ? "Lucifer lies frozen at the bottom of Hell. You climb out to see the stars again."
                : $"Slain by {(string.IsNullOrEmpty(run.killedBy) ? "an enemy" : run.killedBy)} in {Run.StepLabel(run)}.", "muted wrap"));
            var stats = El("summary-stats");
            void Stat(string label, int value, bool last = false) =>
                stats.Add(El("sstat" + (last ? " last" : ""), Lbl(value.ToString(), "sv"), Lbl(label, "sl")));
            Stat("Fights won", run.stats.fightsWon);
            Stat("Elites", run.stats.elitesWon);
            Stat("Bosses", run.stats.bossesWon);
            Stat("Circle reached", Run.CircleOf(run), true);
            card.Add(stats);
            if (run.xpEarned > 0) card.Add(Lbl($"+{run.xpEarned} XP towards your Camp Level", "summary-xp"));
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
            /// <summary>Erase all progress (Camp Level, layout, stats). Asked to confirm first.</summary>
            public Action ResetProgress;
            public Action<string> StartAdventure;
            /// <summary>Build a drag-and-drop view over the starting grid (Grid) and backpack (Bench) elements.</summary>
            public Func<VisualElement, VisualElement, BoardView> MakeBoard;
            /// <summary>Open or close the talents chart; select a talent in it.</summary>
            public Action ToggleTalents;
            public Action<string> SelectTalent;
            /// <summary>Dev: add lifetime XP.</summary>
            public Action DevXp;
        }

        /// <summary>What's selected on the landing screen: an owned item on the board, or a talent in the chart.</summary>
        public sealed class HubSelection
        {
            public ItemRef? Owned;
            public string Talent;
        }

        /// <summary>Hub grid cell size: a 6-wide backpack fits the left column, and 1×1 tiles keep their initials.</summary>
        public const float HubCell = 52;

        private static VisualElement Section(string title, string hint)
        {
            var s = El("panel");
            s.Add(El("section-head", Lbl(title, "section-title"), Lbl(hint, "muted")));
            return s;
        }

        /// <summary>Camp Level and lifetime XP, with progress to the next level.</summary>
        public static VisualElement CampBar(MetaState meta)
        {
            int lv = Meta.CampLevel(meta);
            int? next = Talents.NextLevelXp(meta.lifetimeXp);
            var bar = El("camp-bar");
            bar.Add(Lbl($"Camp Level {lv}", "camp-level"));
            var track = El("camp-xp-track");
            var fill = El("camp-xp-fill");
            int from = Talents.LevelXp[lv - 1];
            fill.style.width = Length.Percent(next == null ? 100f : 100f * (meta.lifetimeXp - from) / Math.Max(1, next.Value - from));
            track.Add(fill);
            bar.Add(track);
            bar.Add(Lbl(next == null ? $"{meta.lifetimeXp} XP · max" : $"{meta.lifetimeXp} / {next} XP", "muted camp-xp-text"));
            bar.tooltip = "Earn XP in runs to raise your Camp Level and unlock more talents.";
            return bar;
        }

        /// <summary>
        /// Landing screen. Left: Camp Level and the backpack of owned items. Centre: adventures, then the Pilgrim's
        /// starting grid; while the talents chart is open, it covers them. Right: the Talents button, then details
        /// of the selected item or talent. Drag items between the backpack and starting grid.
        /// Stacks into one column in portrait.
        /// </summary>
        public static void Hub(VisualElement root, MetaState meta, string message, DefLookup getDef, HubSelection sel,
            bool talentsOpen, HubHandlers h)
        {
            // Reuse the scroll view so re-rendering (dragging) keeps the scroll position.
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

            // Only shown when there's something to say.
            if (!string.IsNullOrEmpty(message)) wrap.Add(Lbl(message, "hub-msg"));

            var cols = El("landing-cols");
            var startEl = El("container start-grid");
            var packEl = El("container backpack-grid");

            // ---- backpack ----
            var left = El("panel landing-col gear-col");
            left.Add(CampBar(meta));
            left.Add(El("section-head", Lbl("Backpack", "section-title"), Lbl("Everything you own", "muted")));
            left.Add(El("hub-grid-wrap", packEl));
            cols.Add(left);

            // ---- adventures and the starting grid, or the talents chart over them ----
            // The starting grid is built either way so the board view has both containers; while the chart is open
            // it isn't attached, so nothing can be dropped onto it.
            var mid = El("landing-col adventure-col");
            var hero = El("panel start-panel");
            hero.Add(El("section-head", Lbl(MetaData.Pilgrim.Name, "hs-name"), Lbl("Starting grid: what you begin each run with", "muted")));
            hero.Add(El("hub-grid-wrap", startEl));
            cols.Add(mid);

            // ---- talents button, then details ----
            var right = El("landing-col upgrade-col");
            int lv = Meta.CampLevel(meta);
            var talentsBtn = Btn(talentsOpen ? "Close talents  ✕" : $"★  Talents · Camp Level {lv}", "forge-btn" + (talentsOpen ? " open" : ""), () => h.ToggleTalents());
            right.Add(talentsBtn);
            var details = El("panel details hub-details");
            right.Add(details);
            if (!talentsOpen)
            {
                right.Add(Btn("Dev: +10 XP", "dev-btn", () => h.DevXp()));
                right.Add(ResetRow(h));
            }
            cols.Add(right);

            // The board view renders both grids and handles dragging between them.
            var view = h.MakeBoard(startEl, packEl);

            if (!talentsOpen)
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
            else mid.Add(TalentChart(meta, view.State.grid, getDef, sel, h));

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
            warn = Lbl("Camp Level, layout and stats. This can't be undone.", "reset-warn");
            Ui.Show(cancel, false);
            Ui.Show(warn, false);
            row.Add(reset);
            row.Add(cancel);
            row.Add(warn);
            return row;
        }

        /// <summary>
        /// The talents chart: Camp Levels as columns, talent lines as rows (design note 20). Each card shows whether
        /// it's locked (Camp Level too low), on, or off for your starting grid.
        /// </summary>
        private static VisualElement TalentChart(MetaState meta, ItemGrid startGrid, DefLookup getDef, HubSelection sel, HubHandlers h)
        {
            int lv = Meta.CampLevel(meta);
            var chart = El("panel forge talent-chart");
            chart.Add(El("section-head", Lbl("Talents", "section-title"),
                Lbl("Free bonuses that turn on while your grid meets them. Camp Level unlocks each column.", "muted wrap")));
            var status = Talents.Status(startGrid, lv, getDef).ToDictionary(t => t.Def.Id);
            var head = El("talent-row talent-head");
            for (int c = 1; c <= Talents.MaxLevel; c++)
                head.Add(Lbl(c <= lv ? $"Level {c}" : $"Level {c} · {Talents.LevelXp[c - 1]} XP", "talent-col-head" + (c <= lv ? "" : " locked")));
            chart.Add(head);
            int rows = Talents.All.Max(t => t.Row) + 1;
            for (int r = 0; r < rows; r++)
            {
                var row = El("talent-row");
                for (int c = 0; c < Talents.MaxLevel; c++)
                {
                    var t = Talents.All.FirstOrDefault(x => x.Row == r && x.Col == c);
                    if (t == null) { row.Add(El("talent-card empty")); continue; }
                    row.Add(TalentCard(status[t.Id], sel?.Talent == t.Id, h.SelectTalent));
                }
                chart.Add(row);
            }
            chart.Add(Lbl("Checked against your starting grid here, and against your current grid during a run.", "muted wrap forge-hint"));
            return chart;
        }

        private static VisualElement TalentCard(TalentStatus s, bool selected, Action<string> select)
        {
            var t = s.Def;
            string state = !s.Unlocked ? "locked" : s.Active ? "active" : "inactive";
            var card = El("talent-card " + state + (selected ? " selected" : ""));
            var top = El("talent-card-top", Lbl(t.Name, "talent-name"));
            var dot = El("csq-state");
            dot.pickingMode = PickingMode.Ignore;
            top.Add(dot);
            card.Add(top);
            card.Add(Lbl(t.Condition, "muted wrap talent-cond"));
            card.Add(Lbl(t.Effect, "wrap talent-effect"));
            if (t.Parents.Length > 0) card.Add(Lbl("After " + string.Join(" + ", t.Parents.Select(p => Talents.Get(p).Name)), "muted wrap talent-after"));
            card.tooltip = s.Active ? "Active" : s.Reason;
            string id = t.Id;
            card.RegisterCallback<ClickEvent>(_ => select?.Invoke(id));
            return card;
        }

        /// <summary>A talent in a details panel: what it needs, what it does, and whether it's on.</summary>
        public static void TalentDetails(VisualElement root, TalentStatus s)
        {
            root.Clear();
            var t = s.Def;
            var icon = Lbl(Initials(t.Name), "d-icon talent-icon");
            root.Add(El("d-head", icon, El("d-title", Lbl(t.Name, "d-name"), Lbl($"Talent · Camp Level {t.Level}", "rarity-label muted"))));
            root.Add(Lbl(t.Effect + ".", "wrap d-desc"));
            root.Add(Lbl("Needs: " + t.Condition + (t.Parents.Length > 0 ? " (and " + string.Join(", ", t.Parents.Select(p => Talents.Get(p).Name)) + ")" : "") + ".", "muted wrap d-desc"));
            root.Add(Lbl(s.Active ? "Active with your grid." : "Inactive: " + s.Reason + ".", "wrap skill-status " + (s.Active ? "on" : "off")));
        }

        /// <summary>Details of the selected landing-screen item or talent.</summary>
        private static void HubDetails(VisualElement root, MetaState meta, BoardState layout, DefLookup getDef, HubSelection sel, HubHandlers h)
        {
            root.Clear();
            var owned = sel?.Owned.HasValue == true ? Board.GetItem(layout, sel.Owned.Value) : null;
            if (owned != null)
            {
                bool inGrid = sel.Owned.Value.Container == ContainerId.Grid;
                ItemDetails(root, ItemLevels.ForItem(owned, getDef), null,
                    inGrid ? "In your starting grid." : "In your backpack. Drag it into your starting grid to take it on runs.", owned.Level);
                return;
            }
            if (sel?.Talent != null)
            {
                var s = Talents.Status(layout.grid, Meta.CampLevel(meta), getDef).FirstOrDefault(t => t.Def.Id == sel.Talent);
                if (s.Def != null) { TalentDetails(root, s); return; }
            }
            root.Add(Lbl("Item details", "section-title"));
            root.Add(Lbl("Click an item to see it here. Drag items between your backpack and starting grid.", "muted wrap hub-hint"));
        }
    }
}

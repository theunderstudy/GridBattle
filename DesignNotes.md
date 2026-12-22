# Design notes and plan

A running log of design notes, with a plan for each and what it touches. **Nothing here is built until the plan is approved.** Once a note is built, its outcome moves into GDD.md and the note is marked done.

Status key: **Proposed** (waiting for approval) · **Approved** · **Built**

## Summary of changes

Notes 1–12 were approved and built on 2026-12-15 (note 5 with curve A, note 7 with option A). Open questions were left as is: Poison Vial is not Natural, the Healing Potion gets no buff, no other items are consumable, rewards are two everywhere, and Bounty Hunter is unchanged.

| # | Change | Status | Open questions |
|---|---|---|---|
| 1 | **Natural tag** on wild animal and plant items: Wolf Fang, Wolf Tail, Boar Tusk, Gnarled Branch, Oaken Club, Thick Bark, Tree Sap, Venom Sac, Root Snare, Heartwood, Phoenix Feather. Wolf Fang loses Blade. Dragonbone Bow stays un-tagged. New **Hunter's Trophy**: adjacent Natural weapons +3 damage; Dire Wolf and Werewolf use it instead of Whetstone. | Built | — |
| 2 | **Healing Potion is destroyed when used** (stays 1×1). Needs a new consumable-item feature: removed from your grid for the rest of that run once it triggers; an enemy's used potion can still drop. | Built | — |
| 3 | **Two reward choices** after a fight instead of three. | Built | — |
| 4 | **Economy and items:** no shop rerolls; gold per win −30% (base 4/7/10 → 3/5/7, per act +2 → +1); Wolf Tail 20% → 15%; Ring of Haste 2s → 1s haste. | Built | — |
| 5 | **Enemy HP scales more with depth**, and enemies start fights at full HP including +Max HP items (Amulet of Vigor, Heartwood). | Built (curve A) | — |
| 6 | **Horizontal items:** Root Snare, Wolf Tail and Wooden Shield become 2×1 (two wide, one tall). 11 enemy layouts re-designed. | Built | — |
| 7 | **Shield items gain 15% more shield.** | Built (option A) | — |
| 8 | **+1 to every shield value**, armour included. | Built | — |
| 9 | **Return to camp with nothing selected** in the item details panel, forge closed. | Built | — |
| 10 | **Weapon upgrades:** lower material costs, add a Renown cost. | Built | — |
| 11 | **The opening fight varies** instead of always being the Wolf. | Built | — |
| 12 | **Cheaper first Renown levels; merchant before the elites; rest before the boss.** | Built | — |
| 13 | **Skill tree replaces Renown.** Fights give XP; spend it on nodes in a web of 9 branches (47 nodes), built out from your 9-node sketch. Today's 6 Renown upgrades become nodes. | Proposed | Superseded by 13b (tree replaced). The editor and unlock rule stay. |
| 13b | **New skill tree (17 nodes) and XP from fights, with levelling up during the run.** Replaces the note 13 tree. Adds Bleed and a charge queue. | Built | Act 1 harder: playtest |
| 14 | **Fire vs shield, fire and heal enemies, six special items with encounters; starting items stripped to sword and shield.** Direct instructions, built as asked. | Built | Interpretations below |
| 15 | **Iron Sword upgrade tree** (7 nodes, bought at camp with materials) and **Buckler loses its charge.** Direct instruction, built as asked. | Built | Crit node is crit *chance*; upgrades apply to starting items only |
| 16 | **Buckler upgrade tree**, shaped like the sword's: 3 tiered roots, 2 middle nodes, a crossover and a trade-off capstone. Brings the removed charge back as a node. | Built | Built with the proposed answers |
| 17 | **Bow talents and new starting points in the skill tree.** Bows branch (8 nodes) from its own root, **Quick Draw**; skills with an item requirement (Shield Wall, Dancing Blades, Overrun, Volley) are **entry points** you can learn with just the items, then work back up the tree from. Fortune branch not built. 17 → 25 nodes. | Built (bows, entry points) | Fortune branch and a Magic root not built |
| 18 | **Bonus Shield Gain and Shield Wall work on Shield and Armor items** (Battle Standard included). Text uses the keywords Shield and Armor. **Iron Band works on all adjacent Melee weapons**, Blades included. | Built | — |
| 20 | **Loadout talents replace the camp upgrade trees.** A Camp Level (1–3) from lifetime XP unlocks passive talents that are on or off depending on what's in your grid; swapping weapons changes which ones you have. 12 talents in 4 lines (Shield, Sword, Sword & Board, Weapon variety). Sword and Buckler trees, materials, crafting and weapon levels removed. Pre-change commit tagged `gear-trees`. | Built | Balance pass not done |
| 23 | **Tag synergies replace all progression.** Your grid unlocks bonuses by how many items list a tag (only printed tags count), 30 bonuses across 16 tags (31 since Physical 4 was added on 2026-12-22). Removed Camp Level, loadout talents, the run skill tree, XP, the Divine and Pure tags and the default heal-reduces-Bleed. Shield points renamed Block. Synergies chart in camp and in runs. | Built | 2026-12-21 |
| 24 | **3D battle scene, hidden enemy grids, group encounters; PC only.** Fights play on a 3D stage of primitive models (player left beside their grid, enemies right). Enemy grids are hidden but fight as before; what they do shows on the models, and Freeze/Slow on them tints the model. Group encounters (Wolf Pack, Harpy Flock) give each enemy its own grid and one shared HP pool. Portrait/phone layout, safe areas and phone-only buttons removed. | Built | Balance of groups not tuned |
| 25 | **Tag Sim editor tool.** GridBattle > Tag Sim plays the adventure with a bot for every set of three tags (560 sets from 16 tags), the same few seeds per set. The bot ranks items by how many of its tags they list, buys tag items, rests and heals when low, swaps out low-priority items and packs its grid for the best total. Results: wins and steps by tag and by set, sortable; pick a set for its runs and a run for its steps and grid. | Built | 2026-12-22 |
| 26 | **Harder fights.** Two early fight rows (a second Dark Wood row, a Limbo row; 16 rows in all), enemy HP +5 per row for the first 6 rows then +15 per row (was +5 everywhere), map enemies deal +20% damage. | Built | Early rosters repeat; Wolf Pack the big wall |
| 27 | **Talent tree, Renown unlocks, Act 2 and prize weapons.** A talent tree learned with XP from fights replaces tag synergies (More HP, then bows, blades and shields; six of its slots are rolled each run). Runs start with one weapon and one shield or trinket. Renown is back and buys unlocks at one flat price. Beating Lucifer opens Act 2, the same descent about twice as hard. All 1x2 weapons and the Giant's Cudgel left the player pool and became stronger, rarer enemy drops. | Built | 2026-12-22; Act 2 only tested with the bot |
| 28 | **Bigger talent tree.** Each branch goes from 4 talents to 8, with small general bonuses between the main ones and a new last talent: Double Strike, Stunning Crits, Lifesteal. Links work both ways. Opposing talents never share a tree. | Built | 2026-12-22 |
| 29 | **The act is twice as long.** 32 rows instead of 16, with the same enemy HP growth per row. | Built | 2026-12-22; enemies repeat, more encounters would help |
| 30 | **Extra Tile talents; Act 2 hidden until earned.** Each branch gains a 2 XP talent that adds a tile to the grid. The Inferno, Again only shows at camp once the Inferno has been beaten. | Built | 2026-12-22 |
| 31 | **Difficulty scales 15% faster.** Enemy HP growth per row is 15% higher; the first fight is unchanged. | Built | 2026-12-22 |
| 32 | **22 new encounters and free lane changes.** Every circle has enough enemies that none repeats within a run, and rows of two always link both ways across. | Built | 2026-12-22; The Hypocrite, Bertran and the circle 9 normals are on the easy side |
| 33 | **Bench and reroll unlocks.** Renown buys a bench row, a bench column and up to three reward rerolls, refilled at rest sites. | Built | 2026-12-23; more unlocks to fill about 260 Renown |

**Bot runs before and after (8 seeds; the bot never shops, so this is rough):** fights won 28 → 29, gold left at death 155 → 135. Run strength looks similar for a bot that doesn't buy; the bigger effect will be on players who shop, merge and reroll. Needs a real playtest.

**Overall direction:** notes 2–4 all cut player power (fewer picks, less gold, no rerolls, single-use potion, weaker Wolf Tail and Ring of Haste). Several of these items are also used by enemies, so some enemies get a little weaker too. Next: play a few runs before tuning further.

---

## 1. Natural tag — Built (2026-12-15)

### Notes (as given)
- Add a **Natural** tag to items like Boar Tusk and Gnarled Branch.
- Some new things will interact with the Natural tag (details to come).

### What "Natural" means (proposed rule)
An item made from an animal or plant as found in the wild, not forged or brewed by people. This rule decides edge cases such as Wooden Shield (worked wood, so not Natural) and Tree Sap (raw sap, so Natural).

### Proposed item list

| Item | Current tags | After |
|---|---|---|
| Wolf Fang | Weapon, Blade | Weapon, Natural (**Blade removed**) |
| Wolf Tail | Jewelry | Jewelry, Natural |
| Boar Tusk | Weapon | Weapon, Natural |
| Gnarled Branch | Weapon | Weapon, Natural |
| Oaken Club | Weapon | Weapon, Natural |
| Thick Bark | Armor | Armor, Natural |
| Tree Sap | Potion | Potion, Natural |
| Venom Sac | Potion | Potion, Natural |
| Root Snare | Magic | Magic, Natural |
| Heartwood | Jewelry | Jewelry, Natural |
| Phoenix Feather | Jewelry | Jewelry, Natural (decided) |

Decided against: **Dragonbone Bow** (crafted, so not Natural).
Still open: **Poison Vial** (natural poison, but brewed in a vial like the other potions).

### How it works in the game
- **Tags are secondary to category.** An item's colour and category come from its first matching tag (Weapon, Shield, Potion, Armor, otherwise Jewelry). Natural is added alongside those, so no colours, categories or crafting groups change.
- **The engine already supports tag interactions.** Effects can target items with a tag (for example "adjacent Weapons charge 20% faster") or trigger when next to a tag (for example the Spear's "+4 if adjacent to a Shield"). Most Natural interactions need only new item data, no engine changes.
- Interactions the engine can't express today would need small engine work, and I'll flag each one when the notes come in. Examples: counting how many Natural items you have, or "when a Natural item fires".

### Implications
- **Data assets must change too.** The game loads items from the GameDatabase item assets, not the code defaults. Tags are stored there as numbers, so Natural is added as the last tag value; existing saved assets keep their meaning. Each listed item's asset gets the new tag, and the code defaults change to match.
- **Item details** will show a Natural chip, like Weapon or Blade.
- **Encounter Editor:** its item filter is by category, so it is unaffected. A tag filter could come later if it's useful.
- **Balance:** the tag alone changes nothing in fights. Any change comes from the items that interact with it.
- **Wolf Fang losing Blade does change fights.** The only Blade interaction in the game is Whetstone (+3 damage to adjacent Blades). Two enemies pair Wolf Fangs with a Whetstone: **Dire Wolf** (Act 2) and **Werewolf**. Their adjacent fangs lose +3 damage each, so both get weaker. Wolf and Alpha Wolf don't use Whetstones and are unaffected. Options: accept the nerf, swap their Whetstone for a Natural booster once one exists, or raise their fang damage. For players, Whetstone no longer helps a Wolf Fang. The bot snapshots will change and need regenerating.
- **Phoenix Feather** is an Epic that appears in Acts 2–3, so Natural interactions get a late-game payoff from it.
- **Tests:** adding the tag alone leaves fight results and the bot snapshots unchanged. New items do change shop and loot rolls, because those roll by list position, so the bot snapshots would need regenerating then. I'll add a test that every listed item carries the tag in both the code defaults and the data assets.
- **Who benefits:** Natural items come mostly from Forest enemies, so Natural interactions reward picking up Forest loot. This fits the current single adventure, but later adventures will need their own Natural items, or the tag will become Forest-only.
- **GDD:** add Natural to the tag list, with the rule above.

### Ideas for things that interact with Natural (to pick from or replace)
All of these fit the engine as it is unless marked otherwise.
- **Druid's Totem** (Jewelry, 1×2): adjacent Natural items charge 20% faster.
- **Moss Wrap** (Armor, 1×1): +3 Shield at battle start for each adjacent Natural item. *(Needs a small engine change: counts adjacent items.)*
- **Hunter's Trophy** (Jewelry, 1×1): adjacent Natural weapons deal +3 damage.
- **Wild Growth** (Epic): Natural items heal 2 when they fire. *(Needs a new trigger: "when an item with this tag fires".)*
- **Run Upgrade / Renown:** "Forager: Natural items cost 1 less gold in shops". *(Needs a shop price change.)*

### New item: Hunter's Trophy (decided: add a Natural weapon booster)
The Natural counterpart to Whetstone, replacing the Whetstone on Dire Wolf and Werewolf.

| | Whetstone (for comparison) | **Hunter's Trophy (proposed)** |
|---|---|---|
| Size | 1×1 | 1×1 |
| Tags | Jewelry | Jewelry, Natural |
| Rarity, price | Common, 3 gold | Common, 3 gold |
| Effect | Adjacent Blades deal +3 damage | **Adjacent Natural weapons deal +3 damage** |
| Where it comes from | Shops, loot, craftable (2 Metal) | Shops, loot (from Act 1), and dropped by enemies that carry it; craftable for 1 Wood, 1 Leather |

- **Dire Wolf and Werewolf** swap their Whetstone for a Hunter's Trophy in the same spot, so their fangs keep the +3 damage and their strength stays the same.
- **Engine:** an effect can only target items with one tag today. "Natural weapons" needs two (Natural and Weapon), so the effect gets a small extension to require both. Without it, the Trophy would also boost Root Snare, a Natural Magic item that deals damage.
- **Natural items get a reason to be grouped,** which is the first real use of the tag. Wolf Fang, Boar Tusk, Gnarled Branch and Oaken Club benefit.
- **Adding an item shifts shop and loot rolls,** because they roll by list position; the bot snapshots are regenerated anyway.

### Plan (once approved)
1. Add `Natural` to the tag list, appended last.
2. Tag the approved items in the code defaults and the data assets; remove Blade from Wolf Fang.
3. Extend item effects so they can require two tags. Add Hunter's Trophy (code, asset, forge recipe) and swap it into Dire Wolf and Werewolf.
4. Tests: the tag is on the right items in both places, and the Trophy boosts Natural weapons only.
5. Update the GDD.
6. Compile, run the tests, and check item details in Play mode.

### Open questions
1. Should Poison Vial be Natural?
2. Which interaction ideas, if any, should go ahead (or are yours coming in the next notes)?

### Decisions
- Wolf Fang: Blade tag removed; Natural added.
- Phoenix Feather: Natural.
- Dragonbone Bow: not Natural.
- Add an item that boosts Natural weapons (Hunter's Trophy, above); Dire Wolf and Werewolf use it instead of Whetstone.

---

## 2. Healing Potion is destroyed when used — Built (2026-12-15)

### Notes (as given)
- ~~Healing Potion should be a two-slot item.~~ Changed: keep it **one slot**, but it is **destroyed when it is used**.

### Proposed rule
When the Healing Potion triggers (below 40% HP, heal 25), it is used up: it is removed from your grid for the rest of the run. If it never triggers in a fight, you keep it.

### Implications
- **New engine feature: consumable items.** Nothing can be destroyed today. Items with "once per battle" just stop working until the next fight. This needs:
  - a **Consumable** flag on items (in the code defaults, the item assets and the Encounter Editor's item fields),
  - the fight to record which of your items were used up,
  - the run to remove those items from your grid after the fight.
- **Fight replay:** the potion should visibly shatter or fade when used, so you understand why it's gone afterwards. The end-of-fight recap can list "Used up: Healing Potion".
- **During the fight:** I propose it stays in place (greyed out) until the fight ends, rather than vanishing mid-fight. That way nothing shifts and adjacency bonuses don't change partway through. Healing Potion has no adjacency effects itself, but this keeps the rule simple for future consumables.
- **Starting gear (decided):** a used potion is lost for **that run only**. You still own it and it's back in your starting grid next run.
- **Enemies (decided):** an enemy's potion is used up in that fight only, since enemies are rebuilt each fight. A potion the enemy used **can still drop** as loot.
- **Power:** the potion becomes weaker (one use per run instead of one per fight), so it probably wants a buff or a lower price. Options: heal more (for example 40), cost less (2 gold instead of 3), or both.
- **Fire Bomb** is also a Potion (deals damage and Burn at battle start, every fight). It isn't once per battle today; it could become consumable too.
- **Other "once per battle" items** that could follow the same rule: **Phoenix Feather** (Legendary, below 25% HP heal 45) and **War Totem** (below 50% HP, haste all your items for 5s). I propose only the Healing Potion for now; the others stay once per battle.
- **Fights and tests:** the bot snapshots change, since a potion used in one fight is missing from later ones. Add tests: the potion is removed after it triggers, kept if it doesn't, and comes back next run when it's starting gear.
- **GDD:** add the Consumable rule and update the item.

### Plan (once approved)
1. Add the Consumable flag to item data (code, assets, Encounter Editor).
2. Fight: record which consumables triggered. Run: remove them from the grid after the fight.
3. Replay: grey out or shatter used consumables; list them in the end-of-fight recap.
4. Mark Healing Potion as Consumable and apply your chosen buff or price.
5. Tests, bot snapshots, GDD.

### Open questions
1. Should it get a buff to make up for being single use: heal 40, price 2 gold, or both?
2. Should any other once-per-battle items become consumable too?

### Decisions
- A used potion is lost for that run only.
- An enemy's used potion can still drop as loot.

---

## 3. Two reward choices instead of three — Built (2026-12-15)

### Notes (as given)
- Only give the player a choice of two items as a reward after a fight. At the moment it's too easy to build powerful boards.

### How rewards work today
After every won fight (except the final boss) you're offered **3 items** and take one (or Pass for nothing). Each offer has a chance to be a piece of the enemy's own gear (25% normal, 40% elite, 50% boss); otherwise it's rolled from the general table by act rarity. Bosses always include at least one of their own items.

### Proposed change
Offers go from 3 to **2**. Everything else stays: the same drop chances per offer, and bosses still guarantee one of their own items.

### Implications
- **Fewer good options per fight:** with 3 picks you can nearly always find something that fits your build. With 2, you'll more often take a weaker fit or Pass. That's the intended effect.
- **Enemy gear shows up less:** each offer rolls separately, so with one fewer offer you see the enemy's gear less often. For a normal fight, the chance of at least one enemy item drops from about 58% to 44%. Bosses are unaffected (still guaranteed).
- **Merging slows down:** taking a duplicate merges it into a higher level (the ^^ marker). Fewer offers means fewer duplicates, so items level up more slowly. This is probably a large part of the power reduction.
- **Shops are the other big power source**, with 5 items in stock and rerolls. If boards are still too strong after this, shop stock size or reroll cost are the next levers. I'd change one thing at a time so we can see what each does.
- **Material drops are separate** and unchanged.
- **Reward panel:** the loot grid sizes itself to the number of offers, so it shrinks to two items automatically. I'll check it still looks right.
- **Tests and snapshots:** one test expects 3 offers and changes to 2. Loot rolls change for every fight, so the bot snapshots need regenerating. The bot's results also give us a rough before-and-after measure of run strength (fights won, final board).

### Options to consider
- **Tier-based:** 2 for normal fights, 3 for elites and bosses. Normal fights get tighter, while elites stay worth the risk.
- **Just 2 everywhere** (as written in the note).

### Plan (once approved)
1. Change the offer count (or make it depend on tier, if you prefer).
2. Update the test, regenerate the bot snapshots, and report the bot's before-and-after results.
3. Check the reward panel in Play mode, and update the GDD.

### Open questions
1. 2 offers everywhere, or 2 for normal fights and 3 for elites and bosses?

---

## 4. Economy and item tuning — Built (2026-12-15)

### Notes (as given)
- Remove shop rerolls.
- Decrease gold gain by 30%.
- Change Wolf Tail to base 15%.
- Change Ring of Haste to 1s.

### Proposed changes

**Shop rerolls removed.** Each merchant's 5 items are fixed for that visit. The Reroll button goes. Buying, selling and the healer are unchanged.

**Gold from fights −30%,** rounded to whole gold:

| Win | Act 1 now → new | Act 2 now → new | Act 3 now → new |
|---|---|---|---|
| Normal | 4 → 3 | 6 → 4 | 8 → 5 |
| Elite | 7 → 5 | 9 → 6 | 11 → 7 |
| Boss | 10 → 7 | 12 → 8 | 14 → 9 |

That's base gold 4/7/10 → 3/5/7, and the per-act bonus 2 → 1. Overall it is about 30% less (from −25% to −37% per fight because of rounding).

**Wolf Tail:** adjacent Weapons charge **15%** faster (was 20%). Item levels double this, so Level 2 is 30% (was 40%) and Level 3 is 60% (was 80%).

**Ring of Haste:** haste adjacent items for **1s** (was 2s), every 5s. Level 2 is 2s and Level 3 is 4s. *(Assumption: "1s" means the haste duration. If you meant its cooldown, 5s → 1s, that would be a big buff instead.)*

### Implications
- **Together with note 3 (two rewards)** this is a large cut to player power: fewer picks, less gold and no rerolls. I'd suggest building notes 3 and 4 together and then looking at the bot's results and playing a run, rather than tuning each in isolation.
- **Less gold, same prices:** a normal Act 1 win now pays for about one common item (3 gold) instead of a bit more. Shop prices, the healer's cost, selling (half price) and starting gold (5) are unchanged. If the shop feels unaffordable, item prices are the next lever.
- **Renown upgrades:** Coin Purse (+4 starting gold per level) and Bounty Hunter (+1 gold per win per level) are unchanged, so they become relatively more valuable. Bounty Hunter at level 3 now nearly doubles an Act 1 normal win.
- **Enemies use these items too.** Wolf Tail appears in the wolf-themed enemies (Wolf, Alpha Wolf, Dire Wolf, Werewolf), and Ring of Haste in a few Act 2–3 layouts. Those enemies get slightly weaker, which partly offsets the player nerfs. I'll list the exact enemies when building.
- **Saves:** a run in progress keeps working. The shop's reroll counter is still stored, but nothing uses it.
- **Tests and snapshots:** the reroll tests are removed, the gold test values change, and the bot snapshots are regenerated.
- **GDD:** update gold, the shop and both items.

### Plan (once approved)
1. Remove rerolls (rules, shop UI, tests).
2. Change gold per win and per act.
3. Change Wolf Tail and Ring of Haste in the code defaults and item assets, including their descriptions.
4. Regenerate bot snapshots, run the tests, check the shop in Play mode, update the GDD.

### Open questions
1. Ring of Haste: is 1s the haste duration (my assumption) or the cooldown?
2. Should Bounty Hunter's +1 gold per win also be scaled down?

---

## 5. Enemy HP scales more with depth; enemies start at full HP — Built (2026-12-15)

### Notes (as given)
- Enemy HP should scale more the deeper you go.
- When enemies have increased HP, they start on the higher HP. For example, with Amulet of Vigor they start on full HP.

### How enemy HP works today
Enemy HP = (30 + 5 per step of the run) × tier (Normal 1, Elite 1.3, Boss 1.5) × an act multiplier. The act multiplier **shrinks** deeper in: 1 in Act 1, 0.75 in Act 2, 0.65 in Act 3. So HP grows steadily through Act 1, then drops at the start of Act 2 and grows slowly after that.

+Max HP items (Amulet of Vigor +20, Heartwood +25) raise an enemy's maximum HP but **not its starting HP**. An enemy with an Amulet starts the fight 20 HP below full, and only its healing can use that extra room. So these items do almost nothing for enemies today. (Your own +Max HP items already work properly: your HP tracks your full max between fights.)

### Proposed change 1: steeper HP curve
Three options. The numbers are normal-fight HP at the start of each act and boss HP at its end (before +Max HP items):

| Curve | Act 1 start | Act 1 boss | Act 2 start | Act 2 boss | Act 3 start | Act 3 boss |
|---|---|---|---|---|---|---|
| Current | 30 | 90 | 49 | 107 | 65 | 127 |
| **A: remove the act shrink** (×1 every act) | 30 | 90 | 65 | 142 | 100 | 195 |
| **B: grow per act** (×1, ×1.1, ×1.25) | 30 | 90 | 72 | 157 | 125 | 244 |

Act 1 is unchanged in both. I'd suggest **A** first: it's simple, and it already gives Act 3 about 50% more HP than now. B is the stronger option if A isn't enough.

### Proposed change 2: enemies start at full HP
After an enemy's +Max HP items apply, its starting HP is set to its full maximum. This applies to enemies only; your own HP carries over between fights as now.

### Implications
- **15 encounters carry Amulet of Vigor or Heartwood** (in their layouts or item pools) and get noticeably tougher. Examples: Tree Ent (the Act 1 boss, one Heartwood: 90 → 115 HP), Blighted Treant (Act 3, two Heartwoods: +50 HP), and Heartwood Ancient (the Act 3 boss, two Heartwoods and an Amulet: +70 HP). Combined with curve A, the Act 3 boss would start at about 265 HP instead of 127.
- **Healing items on enemies get weaker,** since they start full and there's less missing HP to heal early on.
- **Encounter preview:** the "HP" chip on the encounter card would show the enemy's real full HP (including items), so you know what you're fighting.
- **Balance direction:** this makes enemies tougher just after notes 2–4 made the player weaker, so the two pull the same way. Fights in Acts 2–3 will last noticeably longer; sudden death (which ends long fights) will kick in more often. I'd suggest playing a run after this lands before tuning further.
- **Tests and snapshots:** the HP test values and the bot snapshots change. Add a test that an enemy with an Amulet of Vigor starts at full HP, and one that the player's HP is unaffected.
- **GDD:** update the enemy HP formula.

### Plan (once approved)
1. Change the act multiplier to the chosen curve.
2. Fights: enemies start at their full max HP after item bonuses (player unchanged).
3. Encounter card: show the full HP.
4. Tests, bot snapshots (with before-and-after results), GDD.

### Decisions
- Curve A: the act reduction is removed.

### Result
Bot runs: only seed 2 changed. It now dies at the Act 1 boss (Tree Ent starts with its Heartwood's +25 HP) instead of reaching Act 2.

---

## 6. Horizontal items — Built (2026-12-15)

### Notes (as given)
- Change Root Snare to 2×1 horizontal.
- Suggest other items that would work well as horizontal items.

### Why horizontal shapes matter
Every item today is either square or tall (1×2, 1×3). Grids are always 3 rows tall and grow **wider** as the run goes on (3 → 6 columns), so tall items stack into columns and the puzzle is mostly "which columns". A horizontal item:
- **Takes width,** the grid's scarce, growing dimension, so it's a real trade-off early and easier later.
- **Changes who it touches.** Laid across the top or bottom of two tall weapons, a 2×1 touches both. That matters for adjacency items, such as boosters, Whetstone-style items and Battle Standard.
- **Fits the starting grid neatly:** with Iron Sword (1×3) and Buckler (2×2), the free space is exactly a 2×1 slot under the Buckler.

### Root Snare: 1×2 → 2×1
Effect unchanged (deal 4 damage and slow a random enemy item for 2s). It's a root lying along the ground, so the shape fits.

- **Enemy layouts:** Root Snare is in 6 encounter layouts and **5 break** as 2×1 (out of bounds or overlapping). They need re-laying out:
  - Tree Ent (Act 1 boss, both 3- and 4-wide layouts),
  - Druid,
  - Blighted Treant,
  - Heartwood Ancient (Act 3 boss).

  Hedge Witch's layout still fits. I'll move as little as possible and keep the same neighbours where they matter. Your edited encounters (Wolf, Giant Spider, Alpha Wolf) aren't affected.
- **Player saves:** a Root Snare in your backpack or starting grid that no longer fits is moved automatically.
- **Display:** a 2×1 tile is one cell tall, like 1×1 items, so its name and badges get the same compact layout. I'll check it in Play mode.
- **Tests and snapshots:** the layout validity tests catch anything missed. Bot snapshots change only if a bot run meets one of those enemies.

### Suggestions for more horizontal items
Ranked by how well the shape fits the item and how interesting it is to play. "Breaks" counts the enemy layouts that would need re-laying out.

| Item | Now | Proposed | Why it suits horizontal | Layouts that break |
|---|---|---|---|---|
| **Wolf Tail** | 1×2 | 2×1 | A tail lies flat. As a booster (adjacent weapons charge 15% faster), it can sit across the tops of two tall weapons and speed both, a nice placement puzzle. | 7 of 7 (all wolf enemies) |
| **Thick Bark** | 1×2 | 2×1 | A strip of bark armour. Armour lying along a row reads well and frees columns for weapons. | 6 of 7 |
| **Throwing Axes** | 1×2 | 2×1 | A row of axes on a belt. Makes a short weapon that competes for width rather than height. | 3 of 4 |
| **Dagger** | 1×2 | 2×1 | A blade lying flat. A quick Blade that fits under a shield, next to Whetstones above or below. | 6 of 7 (spider and rogue enemies) |
| **Boar Tusk** | 1×2 | 2×1 | A curved tusk; pairs with Root Snare as horizontal Natural items. | 2 of 2 (Wild Boar) |
| **Wooden Shield** | 1×2 | 2×1 | A shield worn on the arm. No enemy uses it, so it's free to change. | 0 |
| **Gnarled Branch** (bolder) | 1×3 | 3×1 | A fallen branch. A full-row weapon is a big commitment on a 3-wide grid but works later. It's a Natural weapon, so it fits under a Hunter's Trophy. | 3 of 3 |

Items I'd keep tall: bows, swords, spears and staffs (long and held upright), Quiver, Battle Standard, War Totem and Soul Lantern (all upright objects).

**My pick:** Root Snare plus **Wolf Tail and Wooden Shield**. Wolf Tail gives the clearest new placement puzzle, and Wooden Shield is free to change. Adding Throwing Axes or Dagger would give one horizontal weapon early in Act 1.

### Implications of adding several
- Each one means re-laying out the enemies that use it; the counts are in the table above.
- With several horizontal items, early grids get tighter: two 2×1 items can't both fit beside a sword and buckler on a 3×3 grid. That fits the recent goal of making boards harder to build.
- **Merging and loot** are unaffected (same item, same size at every level).

### Plan (once approved)
1. Change the chosen items' sizes in the code defaults and item assets.
2. Re-lay out every broken encounter, in the code defaults and the encounter assets, keeping neighbours where they matter.
3. Run the tests, regenerate bot snapshots if they change, and check the tiles in Play mode.
4. Update the GDD.

### Decision
Root Snare, **Wolf Tail** and **Wooden Shield** become 2×1. The rest stay as they are.

### Proposed enemy layouts
Wooden Shield isn't used by any enemy. Root Snare and Wolf Tail break 11 layouts (Hedge Witch's still fits). Simply nudging the item would leave the wolves' tails touching only one fang each, which makes them clearly weaker, so I've re-designed each by hand. I've kept the same items and the same count, with the tails touching as many fangs as before where possible.

Key: **F** Wolf Fang · **T T** Wolf Tail (2×1) · **R R** Root Snare (2×1) · **A** Amulet of Vigor · **H** Hunter's Trophy · **L** Lucky Charm · **B** Bear Claw (2×2) · **W** War Totem (1×2) · **P** Healing Potion · **C** Oaken Club (2×2) · **G** Gnarled Branch (1×3) · **S** Tree Sap · **Hw** Heartwood · **K** Thick Bark (1×2) · **M** Mending Ring · **Fr** Frost Ring · **Ho** Holy Water · **Ph** Phoenix Feather · **Cr** Crown of Kings · · empty

**Wolf** (Act 1, the opening fight; your edited version, 3 and 4 wide). The tail sits under both fangs, still touching both.
```
F  F  .        F  F  .  .
T  T  .        T  T  .  .
.  .  .        .  .  .  .
```

**Alpha Wolf** (elite; your edited version).
3 wide: the top tail touches 3 fangs and the bottom tail 2 (was 3 each).
```
T  T  F
F  F  F
T  T  A
```
5 wide: each tail touches 3 fangs (was 4 each).
```
F  F  .  F  F
T  T  .  T  T
F  .  .  .  F
```
6 wide: the tails touch 3, 4 and 2 fangs (was 4, 4 and 2).
```
T  T  F  T  T  F
F  F  .  F  F  .
T  T  .  .  .  .
```

**Dire Wolf** (Act 2, 5 wide). The tails touch 4 and 2 fangs (was 3 and 3). The Trophy now touches 3 fangs (was 2).
```
F  F  H  F  A
T  T  F  T  T
F  L  .  .  .
```

**Werewolf** (Act 3, 6 wide). The tails touch 3 and 2 weapons (was 4 and 3). The Trophy is unchanged.
```
B  B  T  T  F  W
B  B  F  T  T  W
P  H  F  .  .  A
```

**Tree Ent** (Act 1 boss). The Root Snare moves to the bottom row and the saps move up.
```
3 wide:          4 wide:
C  C  S          C  C  K  S
C  C  S          C  C  K  S
R  R  Hw         R  R  Hw S
```

**Druid** (5 wide). The Root Snare moves to the bottom, between the two branches. The Mending Ring moves up.
```
G  M  S  G  Fr
G  .  Hw G  Ho
G  R  R  G  .
```

**Blighted Treant** (6 wide). The Root Snare moves to the free space in the bottom row.
```
C  C  K  .  Sl Hw
C  C  K  .  Sl Pv
S  Vs Hw R  R  .
```
(Sl Soul Lantern · Pv Poison Vial · Vs Venom Sac)

**Heartwood Ancient** (Act 3 boss, 6 wide). The Root Snare moves into the bottom row. The Mending Ring and a sap move up.
```
C  C  C  C  M  Hw
C  C  C  C  S  Hw
Ph S  Cr R  R  A
```

**Overall:** each wolf keeps all its items. Alpha Wolf and Werewolf lose a little tail coverage, so they get slightly weaker, while Dire Wolf gets slightly stronger. The plant enemies keep the same items with only small moves.

**Code defaults:** the built-in layouts for Wolf and Alpha Wolf differ from your edited versions. The game plays your versions (in the encounter files), so those get the layouts above. I'll also fix the built-in versions so they stay valid.

### Result
- The three items are 2×1 in the code and the item files. All 11 enemy layouts are as drawn above, in both the code and the encounter files. The built-in Wolf and Alpha Wolf now match your edited versions, so only Giant Spider still differs.
- **One-row tiles** (1×1 and 2×1) use the compact header, so the initials fit.
- **Saves:** the backpack and starting grid already moved anything that no longer fits to a free backpack spot. A saved run with an overlap used to be thrown away on load; it's now repaired instead. Items that don't fit move to the bench, or to the grid if the bench is full.
- **Bot runs:** 5 of 8 changed. The bots now put a Wooden Shield or Wolf Tail in the 2×1 gap under the Buckler. Fights won across the 8 runs went from 28 to 26, and every run still ends in Act 1.

---

## 7. Shield items gain 15% more shield — Built (2026-12-15)

### Notes (as given)
- Increase shield items' shield gain by 15%.

### The items
| Item | Tag | Shield now | Cooldown | Other effect | Enemies that use it |
|---|---|---|---|---|---|
| Wooden Shield | Shield | 2 per fire | 5.3s | — | none |
| Buckler (starting item) | Shield | 3 per fire | 4.0s | Charge adjacent weapons 1s | none |
| Spiked Shield | Shield | 2 per fire | 5.3s | Deal 4 damage | Wild Hunt Knight |
| Aegis | Shield | 4 per fire | 5.3s | Charge adjacent weapons 1.5s | none |
| Mirror Shield | Shield | 5 per fire | 6.7s | Slow an enemy item 2s | none |
| Tower Shield | Shield | 9 per fire | 6.7s | — | Forest Troll |
| Iron Helm | Armour | 4 at battle start | — | — | 7 enemies |
| Thick Bark | Armour | 8 at battle start | — | — | 5 enemies |
| Battle Standard | Armour | 1 when an adjacent item fires | — | — | Wild Hunt Knight |

### The catch: small whole numbers
Shield amounts are whole numbers, and 15% of 2 or 3 rounds to nothing. Rounded, Wooden Shield, Buckler and Spiked Shield wouldn't change at all, while Aegis would get +25% (4 → 5). So a straight "×1.15" needs one of these approaches:

**A. Raise amounts, rounded to the nearest whole number.** Simple, and the item text stays exact. But small shields get nothing.
Wooden 2 → 2 · Buckler 3 → 3 · Spiked 2 → 2 · Aegis 4 → 5 (+25%) · Mirror 5 → 6 (+20%) · Tower 9 → 10 (+11%).

**B. Shorter cooldowns, 15% faster (recommended for the Shield-tagged items).** Amounts stay the same, and items fire 15% more often, which gives exactly +15% shield per second for every item at every level:
Wooden 5.3s → 4.6s · Buckler 4.0s → 3.5s · Spiked 5.3s → 4.6s · Aegis 5.3s → 4.6s · Mirror 6.7s → 5.8s · Tower 6.7s → 5.8s.
- Side effect: the items' other effects also happen 15% more often. That means Buckler and Aegis charge weapons more, Spiked Shield deals 15% more damage per second, and Mirror Shield slows more. That's a modest extra buff, mostly to Buckler in the starting kit.
- If you'd rather Spiked Shield's damage stayed level, it could instead be 3 Shield and 5 damage at 6.9s, which is +15% shield and −4% damage per second.

**C. An exact ×1.15 in the battle engine, with leftovers carried over.** Each gain adds 2.3, 3.45 and so on. Fractions are kept behind the scenes, and the shield you see goes up by whole points as they add up. It's exact without changing other effects, but the item text and tile badges would show "2" while really giving 2.3, which is less clear. It also needs a change in the battle engine.

### Armour that gives shield (Iron Helm, Thick Bark, Battle Standard)
These are tagged Armour, not Shield, and they have no cooldown, so B doesn't apply. Should they count?
- If yes, the nearest whole numbers are Iron Helm 4 → 5 (+25%) and Thick Bark 8 → 9 (+12.5%). Battle Standard (1 per adjacent fire) can't go up 15% in whole numbers; 1 → 2 would double it.
- These are common on enemies (Iron Helm on 7, Thick Bark on 5), so raising them makes those fights a bit harder.

### Implications
- **The player benefits most.** No enemy uses Wooden Shield, Buckler, Aegis or Mirror Shield. Only Spiked Shield (Wild Hunt Knight) and Tower Shield (Forest Troll) appear on enemies.
- **Starting kit:** the Buckler is in every starting grid, so B makes every run's opening fights a little easier. That partly offsets the recent difficulty increases (two loot offers, less gold, enemy HP curve A, horizontal items).
- **Levels:** levels multiply the amounts (×2 at level 2, ×4 at level 3), so A's rounding is multiplied too. With B, the +15% holds at every level.
- **Tests and snapshots:** a few tests that pin these numbers will need updating. Bot snapshots will change wherever a Buckler is involved, which is every run. I'll report the bots' fights won before and after.

### Plan (once approved)
1. Apply the chosen option to the items in the code defaults and the item files. The description text updates with them.
2. Update the tests that pin these numbers, and regenerate the bot snapshots.
3. Update the GDD.

### Decision
Option A: raise amounts, rounded to the nearest whole number. Only Shield-tagged items count; Iron Helm, Thick Bark and Battle Standard are unchanged.

### Result
- Aegis 4 → 5, Mirror Shield 5 → 6 and Tower Shield 9 → 10, with their descriptions, in both the code and the item files. Wooden Shield, Buckler and Spiked Shield round back to their current values.
- The balance test now encodes the rule: the Buckler rate, +20% for shields bigger than the Buckler, then +15%, rounded.
- **Enemies:** only Forest Troll (Tower Shield) gets stronger.
- **Bot runs:** unchanged. None of the 8 bots picks up Aegis, Mirror Shield or Tower Shield before dying in Act 1.

---

## 8. +1 to every shield value — Built (2026-12-15)

### Notes (as given)
- Increase all shield values by 1.

### What changed
"All" was taken literally: every item that gives shield, armour included. This comes on top of note 7.

| Item | Before | Now | Change |
|---|---|---|---|
| Wooden Shield | 2 per fire | 3 | +50% |
| Buckler (starting item) | 3 per fire | 4 | +33% |
| Spiked Shield | 2 per fire | 3 | +50% |
| Aegis | 5 per fire | 6 | +20% |
| Mirror Shield | 6 per fire | 7 | +17% |
| Tower Shield | 10 per fire | 11 | +10% |
| Iron Helm | 4 at battle start | 5 | +25% |
| Thick Bark | 8 at battle start | 9 | +13% |
| Battle Standard | 1 per adjacent fire | 2 | doubled |

### Implications
- **Small shields gain the most.** That's the part note 7's rounding missed, and the starting Buckler is now a third stronger.
- **Battle Standard doubles:** next to a few fast items it now gives a lot of shield. Worth watching.
- **Enemies get tougher too:** Iron Helm (7 enemies), Thick Bark (5), Spiked Shield, Tower Shield and Battle Standard (Wild Hunt Knight, Forest Troll).
- **Bot runs:** fights won went from 26 to 29 across the 8 runs (3 runs won one more fight), and every run still ends in Act 1.

### Also fixed
- The "Sudden death" banner stayed on screen after a fight, overlapping the result and the Continue button. It now clears as soon as the fight ends.

---

## 9. Return to camp with nothing selected — Built (2026-12-15)

### Notes (as given)
- When returning to camp, start with no item selected in the info panel.

### What happens now
The landing screen remembers its selection across a run. If you clicked an item (say, the Buckler or a craftable item in the forge) before pressing Embark, the item details panel is still showing it when you come back after the run, even though it has nothing to do with the run you just finished.

### Change
- On returning to camp (after a run ends, or after abandoning one), clear the selection, so the panel shows its "Item details" hint.
- Starting the game already opens camp with nothing selected, so that stays the same.
- Hover previews still work as normal.

### Related: the forge
The forge menu is also remembered: if it was open when you embarked, it's open again when you return. I'd suggest returning with the forge **closed** too, so camp always opens on the Forest card and your starting grid. That's a one-line addition.

### Implications
- UI only: no change to saves, balance, tests or bot runs.

### Plan (once approved)
1. Clear the camp selection (and close the forge, if wanted) when returning to camp.
2. Check it in Play mode.

### Decision and result
The forge closes on return too. Returning to camp (after a run ends or is abandoned) now clears the selection and closes the forge. Checked in Play mode: with Aegis selected and the forge open before returning, camp opened with the "Item details" hint, the Forge button and the Forest card.

---

## 10. Weapon upgrades cost less material, plus Renown — Built (2026-12-15)

### Notes (as given)
- Lower the resource cost on upgrades, but add a Renown cost.

### Now
Weapon upgrades (Forge → Upgrade, and the button in item details) cost materials only, the same for every weapon:

| Upgrade | Cost now |
|---|---|
| Level 1 → 2 | 3 Wood, 3 Metal, 2 Leather |
| Level 2 → 3 | 6 Wood, 6 Metal, 4 Leather, 1 Gem |

Renown currently buys only the Renown upgrades (Vigor 10–40, Coin Purse 8–18, Pack Mule 15–30, Field Medic 12–25, Bounty Hunter 10–30, Broad Shoulders 120). A run earns 1 per fight, 2 per elite, 5 per boss and 15 for winning, so an Act 1 death is about 3–6 Renown and a winning run about 40–60.

### Proposed
Materials roughly halved (Gem kept, since one is already the minimum), plus Renown:

| Upgrade | Proposed cost |
|---|---|
| Level 1 → 2 | 2 Wood, 2 Metal, 1 Leather **+ 5 Renown** |
| Level 2 → 3 | 3 Wood, 3 Metal, 2 Leather, 1 Gem **+ 12 Renown** |

- **Level 2** costs about one or two early runs' Renown, so it stays an early goal.
- **Level 3** costs about the same as a mid-level Renown upgrade, a real choice against Vigor or Bounty Hunter.

### Implications
- **Renown becomes contested.** Upgrading a weapon now competes with the Renown upgrades, which is the point of the change: materials stop being the only bottleneck.
- **Material drops stretch further.** With half the material cost, the same drops pay for about twice as many upgrades, but Renown limits the pace.
- **Existing profiles:** weapons already upgraded keep their level, with no refund or charge.
- **UI:**
  - The Forge's Upgrade rows and the item details "Upgrade costs" row show a Renown chip next to the materials.
  - The Upgrade button is greyed out when you're short of either.
  - Tooltips and error text say which one you're missing.
- **Tests:** add one for the Renown charge and the not-enough-Renown case.
- **Bot runs:** unchanged (bots don't use the camp).

### Plan (once approved)
1. Give each upgrade level a Renown cost alongside its materials, with the new numbers.
2. Charge both when upgrading, refusing the upgrade if you're short of either.
3. Show the Renown cost in the Forge Upgrade list and in item details, and check both in Play mode.
4. Add tests and update the GDD.

### Result
- Built with the proposed numbers: Level 2 costs 2 Wood, 2 Metal, 1 Leather + 5 Renown; Level 3 costs 3 Wood, 3 Metal, 2 Leather, 1 Gem + 12 Renown.
- Upgrading checks and charges both materials and Renown, and says "Not enough Renown." when that's what's missing.
- The Forge's Upgrade rows and the item details "Upgrade costs" row show a Renown chip first, then the materials. The Upgrade buttons are greyed out unless you can afford both.
- The upgrade test now covers the Renown charge and the not-enough-Renown case. Already-upgraded weapons keep their level.

---

## 11. The opening fight varies — Built (2026-12-15)

### Notes (as given)
- Don't always force the Wolf first.

### What changed
The first step is still a single, easy fight, but it's now picked at random per run from four openers: **Wolf, Poacher, Wild Boar and Old Tree**.

The starting kit (Iron Sword and Buckler, 100 HP) against each Act 1 normal enemy in the first fight, over 20 seeds:

| Enemy | Won | Average HP left |
|---|---|---|
| Wolf | 20/20 | 92 |
| Poacher | 20/20 | 89 |
| Old Tree | 20/20 | 76 |
| Wild Boar | 20/20 | 72 |
| Giant Spider | 20/20 | 56 |
| Outlaw | 20/20 | 54 |

Giant Spider and Outlaw are left out of the openers: since HP carries over, losing almost half of it in fight one is a harsh start. They still appear from the second step on.

### Details
- The opener has its own random stream, so the rest of a seed's map stays the same apart from small knock-on swaps in Act 1. For example, seed 5 now opens with Old Tree, and Wolf moves into its later Act 1 slot.
- The list is `Enemies.OpeningFights` in code. The Encounter Editor won't let you delete the last remaining opener.
- **Bot runs:** fights won went from 29 to 31 across the 8 runs. Seed 2 gets a gentler opener and now reaches Act 2.

---

## 12. Cheaper first Renown levels; merchant before the elites; rest before the boss — Built (2026-12-15)

### Notes (as given)
- Reduce first-level Renown costs by 3.
- Move the shop before the elite fight, so it can path to either elite.
- Add a rest site before the boss.

### Renown upgrades
The first level of each Renown upgrade costs 3 less. Later levels are unchanged.

| Upgrade | Level 1 before → now |
|---|---|
| Vigor | 10 → 7 |
| Coin Purse | 8 → 5 |
| Pack Mule | 15 → 12 |
| Field Medic | 12 → 9 |
| Bounty Hunter | 10 → 7 |
| Broad Shoulders (one level) | 120 → 117 |

Weapon upgrades' Renown (5 for Level 2, 12 for Level 3) stays as it is (decided).

### Map: end of each act
Before: … fights → 2 elites → merchant → boss (7 steps).
Now: … fights → **merchant** (one node, linked to both elites) → 2 elites → **rest site** → boss (8 steps).
- You shop before choosing an elite, so you can prepare for it. The rest site (heal 30% Max HP) comes right before the boss.
- **Enemy toughness unchanged:** enemy HP and grid fill are worked out on the old 7-step curve, with the merchant and elites counting as old step 5 and the rest site and boss as old step 7. Each fight has the same HP as before, and the tests check that elites and bosses do.
- **Saves:** the save version went up, so a run in progress from before this change is discarded on load. Your camp profile isn't affected.
- **Bot runs:** fights won went from 31 to 30 across the 8 runs. Most bots now die at the elite step, one step later in the act's numbering, with the same fights won. Seed 2 shops before the elites instead of after and now dies at the Act 1 boss instead of reaching Act 2.

---

## 13. Skill tree replaces Renown — Proposed (2026-12-17)

### Note (as given)
A skill tree replaces Renown. Fights give XP to spend on skill unlocks. Starting sketch (9 nodes):

- More HP → Heal between fights → Lifesteal when only one blade
- Bonus blade damage → Lifesteal when only one blade; → Double damage when only one blade; → Faster blades
- Bow damage → Faster bows → Faster blades; → Shields charge adjacent blades
- Bonus shield gain → Shields adjacent to each other give double shield → Shields charge adjacent blades

### How I read the sketch
- **Arrows point from a node to the nodes it unlocks.** Four nodes have nothing pointing in, so they're the starting points: More HP, Bonus blade damage, Bow damage and Bonus shield gain.
- **A node opens only when every node pointing into it is owned** (decided). Nodes with two arrows in, like Faster blades and Lifesteal, are crossroads that need both branches.
- **Colours are branches:** red = survival, purple = blade damage, green = speed and sustain, blue = shields.
- **"Only one blade" nodes are a build choice:** they reward one big blade over many small ones. I've added a matching node for the opposite build so both are viable.

### Proposed tree
Nine branches. Each has a starting node (★) and a keystone (◆), which is a big, build-defining node at the end. Bridge nodes (⇄) need the listed node from both branches, like Faster blades in your sketch. Your nodes are marked **(yours)**; today's Renown upgrades are marked *(was …)*.

XP costs are first guesses: starting nodes 5 per rank, middle nodes 10–25, keystones 40–50.

**Survival (red)**
| Node | Effect | Ranks · XP | Unlocked from |
|---|---|---|---|
| ★ More HP **(yours)** *(was Vigor)* | +10 Max HP per rank | 5 · 7/15/20/30/40 | start |
| Heal between fights **(yours)** *(was Field Medic)* | Heal 5% Max HP after each win per rank | 2 · 9/25 | More HP |
| ⇄ Lifesteal **(yours)** | Exactly one Blade on your grid: it heals you for 20% of its damage | 1 · 25 | Heal between fights and Bonus blade damage |
| Campfire | Rest sites heal 45% instead of 30% | 1 · 12 | Heal between fights |
| Second Wind | The first time each fight you drop below 30% HP, heal 15% Max HP | 1 · 20 | Heal between fights |
| ⇄ Iron Skin | Start each fight with shield equal to 5% Max HP | 1 · 20 | More HP and Bonus shield gain |
| ◆ Undying | Once per run, survive a killing blow on 1 HP | 1 · 50 | Second Wind |

**Blades (purple)**
| Node | Effect | Ranks · XP | Unlocked from |
|---|---|---|---|
| ★ Bonus blade damage **(yours)** | Blades +1 damage per rank | 3 · 5/10/15 | start |
| ◆ Duelist **(yours)** | Exactly one Blade: it deals +50% / +75% / +100% damage | 3 · 20/30/40 | Bonus blade damage |
| ⇄ Faster blades **(yours)** | Blades charge 10% faster | 1 · 15 | Bonus blade damage and Faster bows |
| Keen Edge | Blades +10% crit chance | 1 · 15 | Faster blades |
| Twin Blades | Two or more Blades: each Blade that fires hastes your other Blades by 0.3 s. The counter to Duelist. | 1 · 25 | Faster blades |
| ⇄ Serrated | Blade hits apply 1 Poison | 1 · 20 | Keen Edge and Venom |

**Bows (green)**
| Node | Effect | Ranks · XP | Unlocked from |
|---|---|---|---|
| ★ Bow damage **(yours)** | Ranged items +1 damage per rank | 3 · 5/10/15 | start |
| Faster bows **(yours)** | Ranged items charge 10% faster | 1 · 15 | Bow damage |
| Opening Volley | Ranged items start each fight 50% charged | 1 · 20 | Faster bows |
| ◆ Sniper | Exactly one Ranged item: +25% crit chance, and crits deal triple damage | 1 · 40 | Faster bows |
| Hunter's Eye | Ranged crits Slow the enemy for 1 s | 1 · 20 | Sniper |
| ⇄ Fletcher | Natural items next to a Ranged item give it +2 damage | 1 · 15 | Bow damage and Wild Growth |
| ⇄ Fire Arrows | Ranged hits apply 1 Burn | 1 · 20 | Faster bows and Kindling |

**Shields (blue)**
| Node | Effect | Ranks · XP | Unlocked from |
|---|---|---|---|
| ★ Bonus shield gain **(yours)** | Shield items +1 shield per rank | 3 · 5/10/15 | start |
| ◆ Shield Wall **(yours)** | Shield items next to another Shield item give +50% / +75% / +100% shield | 3 · 20/30/40 | Bonus shield gain |
| ⇄ Shield Bash **(yours)** | When a Shield item fires, adjacent Blades charge 0.5 s | 1 · 25 | Shield Wall and Faster bows |
| Plating | Armor items +2 shield | 1 · 12 | Bonus shield gain |
| Thorns | While you have shield, the enemy takes 2 damage each time it hits you | 1 · 25 | Plating |
| ⇄ Barkskin | Natural Shield and Armor items +2 shield | 1 · 15 | Plating and Wild Growth |

**Magic (orange)**
| Node | Effect | Ranks · XP | Unlocked from |
|---|---|---|---|
| ★ Kindling | Burn +1 per rank | 3 · 5/10/15 | start |
| Faster magic | Magic items charge 10% faster | 1 · 15 | Kindling |
| Frostbite | Freeze and Slow last 25% longer | 1 · 15 | Faster magic |
| ◆ Wildfire | Burn on the enemy never wears off below 1 | 1 · 45 | Faster magic |

**Nature (teal)**
| Node | Effect | Ranks · XP | Unlocked from |
|---|---|---|---|
| ★ Wild Growth | Natural items +1 to their main number (damage, shield or heal) per rank | 2 · 5/12 | start |
| Venom | Poison +1 per rank | 2 · 10/20 | Wild Growth |
| Regrowth | Natural items heal you 1 when they fire | 1 · 20 | Wild Growth |
| ◆ Overgrowth | Each Natural item on your grid gives every other Natural item +1 | 1 · 45 | Venom and Regrowth |

**Trinkets (yellow)**
| Node | Effect | Ranks · XP | Unlocked from |
|---|---|---|---|
| ★ Potency | Potions are 25% stronger | 1 · 8 | start |
| Refill | The first consumable you use each run comes back after the next fight | 1 · 25 | Potency |
| Polished | Jewelry passive bonuses +25% | 1 · 20 | Potency |
| ◆ Alchemist | Potions fire twice before they're used up | 1 · 45 | Refill |

**Fortune (gold)**
| Node | Effect | Ranks · XP | Unlocked from |
|---|---|---|---|
| ★ Coin Purse *(was Coin Purse)* | +4 starting gold per rank | 3 · 5/12/18 | start |
| Bounty Hunter *(was Bounty Hunter)* | +1 gold per win per rank | 3 · 7/20/30 | Coin Purse |
| Haggler | Merchant prices −1 (minimum 1) | 1 · 15 | Bounty Hunter |
| Salvager | Sell items for full price | 1 · 20 | Haggler |
| Keen Eye | A third loot choice after elites and bosses | 1 · 30 | Bounty Hunter |
| Scavenger | +10% material drop chance | 1 · 20 | Bounty Hunter |

**Growth (grey)**
| Node | Effect | Ranks · XP | Unlocked from |
|---|---|---|---|
| ★ Pack Mule *(was Pack Mule)* | +1 bench column per rank | 2 · 12/30 | start |
| ◆ Broad Shoulders *(was Broad Shoulders)* | Start runs with a 4×3 grid | 1 · 117 | Pack Mule |
| ⇄ Growth Spurt | Growing your grid after an elite also gives +10 Max HP | 1 · 20 | Pack Mule and More HP |

**Size:** 9 branches, 47 nodes and about 1,500 XP to own everything. For scale, today's Renown upgrades cost about 400 in total.

### XP
- **Fights give XP instead of Renown.** I suggest starting with today's Renown rates: 1 per fight, +2 per elite, +5 per boss, +15 for winning the run. A run that ends in Act 1 earns about 5, and a full win about 60.
- At those rates the full tree takes roughly 45–65 runs, and a first starting node is affordable after one or two runs. If that's too slow, double the rates rather than cutting costs, so the relative costs stay readable.
- XP is kept between runs, win or lose, like Renown now.

### What it touches
- **Meta:** Renown, the Renown upgrade list and the Forge's upgrades tab are replaced by XP and owned skill nodes. The profile save version goes up. Today's 6 upgrades map one-to-one onto nodes, so effects already in the game carry over.
- **Battle engine:** many effects fit what the engine already does: tag-filtered bonus damage, charge speed, crit, Max HP, haste, charging adjacent items. They'd be added as player-wide passives at battle start rather than as items. New mechanics needed:
  - Conditions on how many items with a tag are on the grid ("exactly one Blade", "two or more Blades").
  - Lifesteal.
  - Double shield for adjacent Shield items.
  - Effects on taking a hit (Thorns), below an HP threshold once per fight (Second Wind), and once per run (Undying).
  - Burn floor (Wildfire), Ranged items starting charged (Opening Volley), and triple crits (Sniper).
- **Run:** rest heal, merchant prices, sell price, a third loot choice, material drop chance, consumables returning, extra HP on growth.
- **UI:** a Skill Tree screen at camp. Nodes show as owned, available or locked, with lines between them, the XP balance and a hover/details panel like items have. The run summary shows XP earned instead of Renown.
- **Editor:** skill nodes as data assets (effect, ranks, costs, links, position on screen), plus a Skill Tree editor window like the Item Browser, so the tree can be laid out and tuned without code.
- **Enemies aren't affected.** Bot parity snapshots stay the same as long as the bot owns no skills.
- **Balance:** Duelist and Shield Wall are the strongest nodes, so they're tiered (+50% / +75% / +100%). At full rank, Oaken Club (16 damage) hits for 32 under Duelist.

### Suggested build order
1. **XP and the framework:** skill node data, XP replacing Renown, the 6 existing upgrades as nodes, and a basic tree screen. Plays the same as today.
2. **Your 9 nodes**, with the new mechanics they need: tag-count conditions, lifesteal, shield adjacency.
3. **The rest of the tree,** a branch at a time, each with tests.
4. **The Skill Tree editor**, then a tuning pass on costs and XP rates.

### Decisions (2026-12-17)
1. **Unlocking:** a node opens only when **every** node pointing into it is owned.
2. **Ranks:** multi-rank nodes stay.
3. **Respec:** none. Spent XP is permanent.
4. **XP rates:** today's Renown rates (1 per fight, +2 elite, +5 boss, +15 win).
5. **Weapon upgrades:** don't cost XP. They go back to materials only (Level 2: 2 Wood, 2 Metal, 1 Leather; Level 3: 3 Wood, 3 Metal, 2 Leather, 1 Gem), and the Renown chip in the Forge goes.
6. **Existing profiles are scrubbed:** the profile save version goes up and old profiles start fresh. That clears owned items, materials, weapon levels and the starting grid as well as Renown. No conversion.
7. **Duelist and Shield Wall are tiered:** 3 ranks, +50% / +75% / +100%, for 20/30/40 XP.

### Knock-on effects of "every arrow in"
- **Faster blades needs Faster bows.** A blade player must buy into bows (Bow damage, then Faster bows) before Faster blades, and Keen Edge, Twin Blades and Serrated sit behind it. That fits your sketch, where blades and bows meet in the middle, but it makes the blade branch past Duelist the most expensive to reach.
- **Other crossroads now need both sides:** Lifesteal (Heal between fights + Bonus blade damage), Iron Skin (More HP + Bonus shield gain), Shield Bash (Shield Wall + Faster bows), Fletcher, Fire Arrows, Barkskin, Serrated and Growth Spurt.
- If a branch should be reachable on its own, give it its own path to that node instead of a crossroads. I've kept the tree as drawn until you say otherwise.

### Status
- **Built (2026-12-17):** the tree as data and the Skill Tree editor.
  - The 47 nodes are stored in `Data/SkillTree.asset`, linked from the GameDatabase.
  - The unlock rule ("every attached node owned first"), ranks and XP costs are in `SkillTree.cs`, with tests.
  - Open the editor from **GridBattle › Skill Tree Editor** (Ctrl+Shift+K).
- **Not built:** XP replacing Renown, node effects in battle, the camp Skill Tree screen and the profile scrub. The game doesn't use the tree yet.

---

## 13b. New skill tree, XP from fights, levelling up during the run — Proposed (2026-12-18)

### Note (as given)
Scrap the existing tree and add this one. Fights give XP. You can level up during the run. Ask questions before implementing.

### The tree as I read it
Arrows go from a node to the nodes it opens. A node needs **every** node with an arrow into it (rule from note 13). **More HP is the only starting node.**

| Node | Note on the sketch | Needs (all of) |
|---|---|---|
| More HP | — | start |
| Bonus shield gain | — | More HP |
| Flat damage to natural items | — | More HP |
| Duelist | only one blade, increased damage | Bonus shield gain |
| Shields charge adjacent weapon | — | Duelist |
| Keen Edge | crit chance | Bonus shield gain |
| Thorns | — | Bonus shield gain **and** Flat damage to natural items |
| Bonus blade damage | flat damage bonus | Keen Edge |
| Heal between fights | — | Keen Edge |
| Overrun | requires 3 natural weapons | Keen Edge |
| Martial Law | (note too small to read) | Heal between fights |
| Dancing Blades | requires 2 level-2 blades; each blade hastes adjacent blades | Martial Law |
| Call of the Wild | damage equal to bleed | Heal between fights **and** Overrun |
| Serrated | all blades have bleed | Overrun **and** Thorns |
| Shield Wall | requires 3 shields | Thorns |
| Higher chance of resources | — | Flat damage to natural items |
| +1 XP from fights | — | Higher chance of resources |

**Gray notes are conditions:** the bonus only works while the condition holds (for example 3 Natural weapons on your grid). Yellow notes are effects.

### What changes from note 13
- The 47-node tree is deleted and replaced by these 17 nodes. The Skill Tree editor, the unlock rule and the tests stay.
- Bleed is new. The engine has Burn and Poison but no Bleed.

### Answers (2026-12-18)
- **The tree resets every run.** XP is earned in fights during the run and spent on nodes during it.
- **Node cost is 1–3 XP**, rising with distance from More HP.
- **Grey conditions only gate the unlock.** Once a node is bought its effect stays, even if the condition stops holding (for example Overrun after you sell a Natural weapon).
- **Martial Law:** while you have no Natural or Magic items, a non-weapon item firing charges a weapon.
- **Overrun:** + damage for every Natural item. Unlock needs 3 Natural weapons.
- **Bleed:** works like Poison, but each time the bleeding character heals, 15% of their Bleed is removed.
- **Dancing Blades:** unlock needs two Blades at level 2. Each Blade that fires hastes adjacent Blades 0.5 s.
- **Tiers** are added where they make sense.
- **Charge rework:** charge is applied at most once every 0.2 s. Extra charges queue, and queued charge carries over towards the next activation instead of being lost at full.
- **Tooth, claw and tusk items apply Bleed equal to their cooldown** for now: Wolf Fang (3 s → 3), Boar Tusk (3 s → 3), Bear Claw (4.5 s → 4 or 5).

### Final answers (2026-12-18)
- Martial Law charges a **random** weapon (1 s). Overrun's bonus goes to **all** weapons. Cleanse does **not** remove Bleed. Charge beyond what's needed to fire is **lost** (queued charges still count towards the next fire).
- Everything else uses the defaults proposed: XP 1/2/3 per fight/elite/boss; spend any time outside battle; Renown and camp upgrades stay (no profile wipe); tiers as in GDD 7b; Shield Wall +50/75/100%; Call of the Wild adds the enemy's Bleed to Natural weapon hits; Bear Claw 5 Bleed; Dancing Blades unlock counts grid and bench.

### Built (2026-12-18)
- 17-node tree in code (`Skills.cs`) and in `Data/SkillTree.asset`, editable in the Skill Tree editor (effect, values per tier, unlock condition are now fields).
- XP from wins, buying skills during the run (Skill tree button on the character panel opens an overlay), skill effects in battle and between fights.
- Bleed, the 0.2 s charge queue, and 1 Bleed per hit on Wolf Fang, Boar Tusk and Bear Claw. Bear Claw is now Natural in code too (matching your asset edit).
- Run saves from before this change are discarded (save version 7).

### Balance
- **First build:** Bleed matched cooldown (3 / 3 / 5). The starting kit lost to the Wolf and Wild Boar openers, and bot fights won fell from 30 to 2.
- **Now (2026-12-18):** **1 Bleed per hit** on Wolf Fang, Boar Tusk and Bear Claw. The kit beats all four openers:

  | Opener | HP left |
  |---|---|
  | Wolf | 38/100 |
  | Wild Boar | 2/100 |
  | Poacher | 88/100 |
  | Old Tree | 76/100 |

- **Bot runs:** fights won across 8 runs are 11 (30 before Bleed). Most bots die in the second fight, carrying low HP. The bot doesn't spend XP on skills, so real runs will be stronger, but Act 1 is clearly harder. Worth a playtest.

---

## Small additions (built 2026-12-15, no note needed)
- **Sell button under the bench:** sells whichever of your items is selected (grid or bench), showing the item and price. Greyed out when nothing is selected. The Sell button in item details still works too.
- **2026-12-19:** starting Max HP raised from 100 to 125 (`Run.BaseMaxHp`). Older power checks in these notes used 100.
- **2026-12-19 (direct instructions):** every enemy now has a material (spiders, bats and the Mounted Bandit drop Leather; witches, herbalists, wisps, the Charcoal Burner and the Siege Crew drop Wood; the Swordmaster and Hedge Knight drop Metal). Balanced Grip's first tier now costs 1 Gem, so each material has a 1-cost upgrade. The Forge button glows and the item's forge tab gets a dot when something is affordable. The skill tree opens zoomed in on More HP and the skills next to it.
- **Reset progress** on the landing screen, under the dev button: the first click asks to confirm (with Cancel and a warning); the second erases Renown, materials, crafted items, upgrades, stats and any saved run.

---

## 14. Fire vs shield, new encounters, special items, starting items — Built (2026-12-18)
Direct instructions, built straight away. GDD sections 3, 6, 7 and 8 have the details. Interpretations to confirm:
- **Fire = Burn ticks.** Each Burn point takes 2 shield. Fire Staff and Fire Bomb direct hits are unchanged.
- **"Armour" = Shield or Armor items** (Ballista, Metal Polish). Few Armor items fire on their own, so Shields count too. A "trigger" is any activation, including battle-start (Iron Helm) and neighbour-fire (Battle Standard).
- **Metal Polish and Ballista react to every armour item on your grid**, not just adjacent ones (the notes didn't say adjacent; Horse, Scabbard and Iron Band did).
- **New Melee tag** for "non-ranged" and "melee". Fire Staff and Throwing Axes are not Melee.
- **Horse is Natural** (an animal), so it counts for Overrun and turns off Martial Law.
- **Vampire Tooth** heals 1 per enemy Bleed and doesn't apply Bleed itself.
- **Scabbard** starts at +6 and loses 1 per fire of that blade (each blade counts down separately).
- **Herbalist is Act 2**, not Act 1. In Act 1 the starting kit can't out-damage its healing.
- **Starting items:** the crafting list is empty. Items crafted before are hidden, not refunded, and the former "kept out of shops until crafted" items are back in shops and loot.

### Balance check (one fixed build vs every normal fight, 10 seeds)
- **Act 2 build** (Lv2 Sword, Lv2 Buckler, Spear, Lucky Charm, Iron Helm, Tree Sap, Wolf Fang, 130 HP): won every Act 2 fight. HP left on the old fights: 55–113. New: Charcoal Burner 44, Vampire Bats 63, Herbalist 108 (slowest fight, 15.7s), Mounted Bandit 113.
- **Act 3 build:** Siege Crew 111 and Swordmaster 80 HP left, within the old fights' range (6–123).
- **Fire is much stronger against shield builds now.** Wisp Swarm beat this shield-heavy build 9 times in 10, and Charcoal Burner is the hardest Act 2 normal.

---

## 15. Iron Sword upgrade tree; Buckler loses its charge — Built (2026-12-18)
Direct instruction, built from the sketch. Lives in `GearTrees.cs`; bought in the forge's Upgrade tab with materials, kept between runs, and fixed for a run when it starts. Same rule as the run skill tree: a node opens once every node with an arrow into it is owned.

| Node | Needs | Tiers | Effect | Cost per tier (Wood / Metal / Leather / Gem) |
|---|---|---|---|---|
| Serrated Edge | — | 3 | Apply 1 / 2 / 3 Bleed on hit | 0/1 · 0/2/1 · 1/3/2 |
| Balanced Grip | — | 3 | +10 / 20 / 30% charge speed | 1 Gem (was 1/1, changed 2026-12-19) · 1/2/1 · 2/3/2 |
| Honed Blade | — | 3 | +2 / 4 / 6 damage | 0/1 · 1/2 · 2/3/1 |
| Pommel Strike | Balanced Grip | 1 | Each hit stuns (freezes) a random enemy item 0.5s | 2/4/2 |
| Keen Point | Honed Blade | 3 | 15 / 25 / 35% crit chance (double damage) | 1/3/1 · 2/4/2 · 3/5/2/1 |
| Bloodthirst | Serrated Edge | 1 | Receives double charge | 2/4/3/1 |
| Twin Strike | Pommel Strike + Bloodthirst | 1 | Cooldown +0.75s, each activation triggers twice | 4/6/3/2 |

Whole tree: 90 materials (first tiers 1–2 each; Twin Strike 15 with 2 Gems). A normal fight drops one material 35–65% of the time, so the first tiers come in a run or two and the full tree takes many runs.

Interpretations to confirm:
- **"Crit damage" is crit chance.** The sword had no crit chance, so more crit damage would do nothing. Crits stay at double damage.
- **Upgrades apply only to the starting Iron Sword** (changed 2026-12-18): copies found or bought in a run, and enemy items, don't get them; merging a copy into the starting sword keeps them.
- **Twin Strike triggers everything twice**: damage, Bleed, the stun, and what reacts to it firing (Battle Standard, ally-trigger items).
- **The old Level 2 / Level 3 weapon upgrade no longer applies to the Iron Sword**: Honed Blade replaces it. Weapons without a tree can still level up that way.
- **Buckler:** now just "Gain 4 Shield" every 4s. The starting kit still beats every opener (HP left: Wolf 62, Boar 38, Poacher 88, Old Tree 74).

---

## 16. Buckler upgrade tree — Built (2026-12-18)
Built as planned, with the proposed answer to each open question: Rally brings the 1s charge back (stacks with the Shields Charge Weapons skill), Shield Bash deals damage, Aegis is +1s, and upgrades apply to the starting Buckler only (changed from "every Buckler" the same day). Bulwark's battle-start shield counts once per Buckler.

**Power check** (starting Sword and Buckler only, no loot or skills, 10 seeds): no upgrades loses to both Act 1 elites and the boss; the three sword and three buckler roots at tier 1 (9 materials) beat the Hedge Witch; both trees maxed (177 materials) beat every Act 1 fight with 93–100 HP left.

The plan as written: Same shape and price curve as the sword's (note 15), so the two trees feel like a pair. Every effect uses mechanics that already exist (shield bonus, charge speed, start-of-battle shield, adjacent charge, slow, triggering twice), so it is a small build: data, plus a few lines in `GearTrees.ForBattle` and `Battle.ApplyGear`.

```
            Buckler
     ┌─────────┼─────────┐
  Shield     Quick     Thick
   Bash      Guard      Rim
  (tiered)  (tiered)  (tiered)
     │         │         │
  Off-       Rally    Bulwark
 balance              (tiered)
     │         │
     └──→   Aegis
```

| Node | Needs | Tiers | Effect | Cost per tier (W / M / L / G) |
|---|---|---|---|---|
| Thick Rim | — | 3 | +1 / 2 / 3 shield per activation | 1/0 · 2/1 · 3/2/1 |
| Quick Guard | — | 3 | +10 / 20 / 30% charge speed | 1/1 · 1/2/1 · 2/3/2 |
| Shield Bash | — | 3 | Also deal 2 / 4 / 6 damage when it fires | 0/0/1 · 1/0/2 · 2/1/3 |
| Rally | Quick Guard | 1 | Charge adjacent Weapons 1s when it fires (the removed base charge, as an upgrade) | 3/2/2 |
| Bulwark | Thick Rim | 3 | Start each battle with 3 / 6 / 9 shield | 2/2/1 · 3/3/2 · 4/3/2/1 |
| Off-balance | Shield Bash | 1 | Each bash slows a random enemy item 1s | 3/2/3/1 |
| Aegis | Rally + Off-balance | 1 | Cooldown +1s, each activation triggers twice (shield, bash, Rally charge) | 6/3/4/2 |

Mirrors: Thick Rim ↔ Honed Blade, Quick Guard ↔ Balanced Grip, Shield Bash ↔ Serrated Edge (the "extra effect on fire" root), Rally ↔ Pommel Strike, Off-balance ↔ Bloodthirst, Aegis ↔ Twin Strike. Uses more Wood and Leather than the sword (it's a wooden shield with a leather grip); 87 materials in all.

Open questions:
1. **Rally:** bring the old 1s charge back as a node (as above), or leave charging to the skill tree's "Shields Charge Weapons"? If both, they stack: 2s per Buckler activation at most.
2. **Shield Bash damage:** a shield that deals damage blurs the roles. Alternative root: Spiked Rim, 1 / 2 / 3 thorns damage when you're hit while you have shield (overlaps the Thorns skill).
3. **Aegis cooldown:** +1s (4s → 5s) for double shield is strong with Thick Rim 3 (14 shield every 5s). Could be +1.5s.
4. **Apply to every Buckler you hold**, like the sword? (Proposed: yes.)

## 17. Bow talents and new starting points in the skill tree — Built in part (2026-12-19)
**Built:** the Bows branch as planned below, with the proposed answers: Quick Draw needs a Ranged weapon, Deadeye is 3×, and the skill screen opens on both roots. Deadeye costs 3 XP as a keystone; every other node follows the distance rule.

**Changed by instruction, instead of the Fortune branch:** a skill with an item requirement is an **entry point**. Once you own the items, you can learn it without the skills above it. From there the tree opens back up, since a node is also unlocked when a node it points into is owned. This covers Shield Wall (3 Shield items), Dancing Blades (2 Blades at level 2+), Overrun (3 Natural weapons) and Volley (2 Ranged weapons). It applies to every skill with an item requirement, not only the two named. The Fortune branch (Spoils, Haggler, Treasure Hunter) is not built.

The plan as written:
**Today:** the tree has 17 nodes and one starting point, More HP. Every build has to go through More HP → Bonus Shield Gain first. The Bows branch colour exists, but no node uses it. Bows (Shortbow, Longbow, Crossbow, Dragonbone Bow, Ballista) and the Quiver get no help from skills.

**Plan:** add two new roots (nodes with nothing above them), each starting its own branch. Like More HP, a root can be bought from the start of a run. The unlock rule stays the same: a node needs *every* node linked above it. Each new branch has one crossover node that also needs a node from the old tree, so branches join up later instead of staying separate islands.

Costs follow the current rule (XP per tier by steps from the nearest root: 1 for the first two steps, 2 for the next two, then 3) and keystones cost 3. Because the new roots are starting points, their first nodes cost 1 XP, the same as More HP's.

### Bows branch (7 nodes), above the current tree

```
 Quick Draw ──→ Eagle Eye ──→ Pinning Shot ──→ Deadeye ★
 (root)    └──→ Heavy Draw ──┬─→ Volley ───────┐
                             └─→ Steady Aim    │
                 Shields Charge Weapons ───────┴─→ Covering Fire
                 (existing)
```

| Node | Needs | Tiers | Effect | XP per tier |
|---|---|---|---|---|
| **Quick Draw** (root) | — · own a Ranged weapon | 3 | Ranged weapons charge +10 / 20 / 30% faster | 1 |
| Eagle Eye | Quick Draw | 3 | Ranged weapons get +10 / 20 / 30% crit chance | 1 |
| Heavy Draw | Quick Draw | 3 | Ranged weapons deal +1 / 2 / 3 damage | 1 |
| Pinning Shot | Eagle Eye | 2 | When a Ranged weapon crits, slow a random enemy item for 1s / 2s | 2 |
| Volley | Heavy Draw · own 2 Ranged weapons | 2 | When a Ranged weapon fires, adjacent Ranged weapons charge 0.5s / 1s | 2 |
| Steady Aim | Heavy Draw | 2 | With exactly one Ranged weapon, it charges +25 / 50% faster (the bow version of Duelist) | 2 |
| **Deadeye** ★ keystone | Pinning Shot | 1 | Ranged crits deal 3× damage instead of 2× | 3 |
| Covering Fire (crossover) | Volley + Shields Charge Weapons | 2 | When a Ranged weapon fires, gain 1 / 2 shield | 2 |

Volley and Steady Aim pull in opposite directions (many bows vs one bow), like Overrun vs Duelist for the other weapons. Covering Fire is the archer-behind-a-shield build. It joins the Bows branch to the Shields line, which the starting Buckler already supports.

### Fortune branch (3 nodes), below the current tree

```
 Spoils ──→ Haggler ──→ Treasure Hunter ★
 (root)
```

| Node | Needs | Tiers | Effect | XP per tier |
|---|---|---|---|---|
| **Spoils** (root) | — | 3 | +1 / 2 / 3 gold from every fight won | 1 |
| Haggler | Spoils | 2 | Merchant items cost 1 / 2 gold less (at least 1) | 1 |
| **Treasure Hunter** ★ keystone | Haggler | 1 | Fights offer 3 reward choices instead of 2 | 3 |

More Resources and +1 XP From Fights stay where they are, under More HP.

### What it touches
- **Skill data:** 10 new nodes in `Skills.Defaults`. They are *added* to `Data/SkillTree.asset` by a targeted edit, so your edits to the asset and the Giant Spider asset are kept; no full rebuild.
- **Engine:**
  - New fields in `FighterSkills`, applied in `Battle.ApplySkills`: Ranged speed, crit and damage, Steady Aim, Volley charge, Covering Fire shield.
  - Two new hooks in the fire step: Pinning Shot (on a crit) and Deadeye (crit multiplier).
  - Volley reuses the Shields Charge Weapons code path.
- **Run:**
  - Spoils adds gold where win gold is paid.
  - Haggler lowers prices when the merchant's stock is made, so the shown price is the real one.
  - Treasure Hunter changes the reward count from 2 to 3.
- **New buy condition:** "own N Ranged weapons", used by Quick Draw (1) and Volley (2).
- **Skill screen:**
  - Positions for the new nodes: Bows above the tree, Fortune below it, roots at the left edge. You can move them in the node editor.
  - The screen currently opens zoomed in on More HP's first few nodes. It would open a bit wider so all three roots are visible.
- **Tests** for each new effect and condition, plus Validate and depth or cost checks on the new tree. Update the bot and parity snapshots if anything shifts. Update GDD.md.

### Open questions
1. **Quick Draw needs a Ranged weapon to buy** (proposed: yes). Runs start with a sword and buckler, so without the condition a player could spend XP on a branch that does nothing. More HP and Spoils stay free to buy.
2. **Treasure Hunter partly undoes note 3** (two reward choices). Alternative keystone: *Elites and bosses drop one extra crafting material*.
3. **Deadeye 3× crits** is strong with Eagle Eye 3 on a Dragonbone Bow (55% crit chance). Could be 2.5×, or need 2 Ranged weapons.
4. **A third new root for Magic** (Wands, Soul Lantern, burn and poison) in the same pass, or later?
5. **Skill screen opening view:** zoom out to show all three roots (proposed), or keep opening on More HP?

## 18. Shield and Armor skills; Iron Band on all Melee weapons — Built (2026-12-19)
Built as planned. Shield Wall's unlock is a new condition, "Own 3 Shield or Armor items"; the old Shield-only condition stays in the code, unused. Assets were edited in place: Shield Wall and Bonus Shield Gain text and condition in `Data/SkillTree.asset`, and Iron Band text and filter in `Data/Items/iron_band.asset`.
**Today:**
- **Bonus Shield Gain** (+1 / 2 / 3) only adds to shield from items tagged Shield (Buckler, Wooden Shield, Tower Shield, Aegis, Mirror Shield).
- Armor items that give shield at the start of a battle get nothing from it: Iron Helm (5 Shield) and Thick Bark (9 Shield).
- **Shield Wall** unlocks (and, since note 17, becomes an entry point) when you own 3 Shield items.

**Plan** (updated 2026-12-19 with your answers):
1. **Bonus Shield Gain applies to Shield and Armor items.** Iron Helm would start the battle with 6 / 7 / 8 shield, and Thick Bark with 10 / 11 / 12. The new text is "Shield and Armor items give +{0} shield."
2. **Shield Wall applies to Shield and Armor items.**
   - **Unlock:** own 3 Shield or Armor items, in any mix. It stays an entry point.
   - **Effect:** a Shield or Armor item next to another Shield or Armor item gives +50 / 75 / 100% shield. A Buckler next to an Iron Helm would boost both: the Buckler's shield each time it fires, and the helm's battle-start shield.
   - **New text:** "Shield and Armor items next to another Shield or Armor item give +{0}% shield." The unlock reads "Own 3 Shield or Armor items".
3. **Wording:** the text uses the keywords **Shield** and **Armor** (the item tags), not a new word like "defensive".
4. **Battle Standard gets both bonuses**, since it's an Armor item. Each time an adjacent item fires, it gives 2 + 1 / 2 / 3 shield (Bonus Shield Gain), then +50 to 100% if it's next to another Shield or Armor item (Shield Wall). This could be strong in a build with many fast items next to it; check it with the bot and the Act 2/3 fights when this is built.
5. **Iron Band works on all Melee weapons.** Today it reads: "Adjacent Melee weapons that aren't Blades slow a random enemy item for 1s when they fire." It becomes: "Adjacent Melee weapons slow a random enemy item for 1s when they fire."
   - Blade Melee weapons are added: Iron Sword, Greataxe, Dagger, Venom Blade, Blood Blade and Berserker Axe.
   - A fast Dagger (and the starting Iron Sword) next to it would slow often.
   - The Mounted Bandit (Act 2 elite), the one encounter with Iron Bands, only has a Spear and an Oaken Club next to them, so it plays the same.
   - Change the code and `Data/Items/iron_band.asset` (a targeted edit), and update the tests that check Blades are left out.

**What it touches:**
- `Battle.ApplySkills`
- `SkillCondition` (a new value), with its condition text and condition check
- both skills' descriptions, in code and in the asset (a targeted edit)
- tests: helm shield with Bonus Shield Gain, Shield Wall between a Buckler and a helm, Battle Standard with both, the mixed unlock, Iron Band next to a Blade
- Iron Band in `Items.cs` and its asset
- GDD.md

Answered: Shield Wall's effect counts Armor; wording uses the keywords Shield and Armor; Battle Standard is Armor, so it gets Armor bonuses.

---

## 20. Loadout talents replace the camp upgrade trees — Built (2026-12-19)
From the user's sketch. The commit before this change is tagged **`gear-trees`** (1609ce9), so the sword and buckler trees can be brought back.

**The idea:** you have a **Camp Level** (1, 2 or 3) that grows with the total XP you've ever earned. Each level unlocks a column of passive talents. A talent has a loadout condition and only works while your grid meets it, so swapping weapons switches talents on and off. Nothing is bought, and talents are free.

**Camp Level** (proposed): lifetime XP, kept between runs (`MetaState.lifetimeXp`, adding each run's `xpEarned` at settle time). Level 2 at **15 XP**, Level 3 at **40 XP**. A run that reaches the Act 1 boss earns about 8–10 XP, so Level 2 comes after 2–3 decent runs and Level 3 after 5–6. Existing saves start at 0, or from their run stats if those hold XP (to check).

**Talents** ("sword" = any **Blade**; "shield" = any **Shield** item; "armour" = Shield or Armor items; "weapon type" = Blade, Ranged, Magic, Natural, or other Melee):

| Line | Level 1 | Level 2 | Level 3 |
|---|---|---|---|
| Shield | **Has a shield:** Shield items give +1 shield | **No weapons** (a shield and no Weapon items): Shield items +2 shield | **3 shields:** Shield items +3 shield |
| Sword & Board | (needs Has a shield and Has a sword) | **One sword, one shield** (your only Weapon is a sword, your only armour is a shield): the shield also deals 2 damage when it fires; the sword +2 damage | — |
| Sword | **Has a sword:** swords +1 damage | **2 adjacent swords:** swords apply +1 Bleed | **3 adjacent swords:** swords apply +2 Bleed |
| Lone sword (from Has a sword) | — | **Sword is your only weapon, no armour:** swords +2 damage | **A sword at least 2 tiles wide** (Greataxe, Bear Claw): swords +3 damage |
| Variety | **2 different weapon types:** all weapons +1 damage | **3 different weapon types, adjacent:** +2 | **4 different weapon types, adjacent:** +3 |

**How it works (proposed):**
- **Checked at the start of each battle** on your current run grid, all items (not only starting items, unlike the old trees). The camp's starting grid previews which talents would be on.
- **A higher-level talent needs its parent's condition too.** The arrows in the sketch are prerequisites: Level 2 "No weapons" needs "Has a shield". In practice the child's condition already implies the parent's, except Lone sword L3, which also needs L2's "only weapon, no armour".
- **Stacking:** every active talent applies, so a full Shield line on 3 shields with no weapons gives +1 +2 +3 = +6 shield per Shield item. **Alternative:** within a line only the highest active tier counts (+3). Question 3.
- **Shown** in the character panel's conditional row, like Martial Law and Duelist: a green dot when active, a red dot and the reason when not. Camp gets a **Talents** panel in place of the sword and buckler tabs. It is laid out like the sketch, with levels as columns, locked columns greyed out, and each talent lit if your starting grid meets it.

**What goes away:** both upgrade trees (14 nodes), the ⚒ forge mark on starting items, the "Forge upgrades" detail section, and the `starter`-only rule. `GearMods` and `ApplyGear` are replaced by a `Talents.ForBattle(grid, level)` that fills the same kind of per-item bonuses. Saved `gearNodes` stay in the save but are ignored.

**Overlap with the run skill tree:** Has a shield overlaps Bonus Shield Gain, Lone sword overlaps Duelist and Martial Law, and 2 adjacent swords overlaps Dancing Blades. These stack, which could get strong. Worth a balance pass once built.

**Questions:**
1. **Camp Level source and thresholds:** lifetime XP at 15 / 40? Or the level reached in the current run?
2. **Materials:** with the trees gone, what are they for? (a) Keep weapon levelling at the forge (Upgrade tab, now including the sword); (b) talents also cost materials to unlock once your level allows; (c) remove materials and drops for now.
3. **Stacking:** every active talent adds up (+1+2+3), or only the best one per line?
4. **Refund:** give back materials already spent on tree nodes?
5. **"Sword" = any Blade** (Dagger, Greataxe, Bear Claw, Venom/Blood Blade, Berserker Axe)? Or only the Iron Sword?
6. **Weapon types:** are Blade, Ranged, Magic, Natural and other Melee the right five types? (The Iron Sword is Blade + Melee; it counts as Blade only.)

**Would change:** a new `Talents.cs` (defs + conditions + `ForBattle`), `MetaState.lifetimeXp` and settle, Battle (talent bonuses instead of gear), GearTrees and its tests removed, the hub forge (Talents panel), the character panel's conditional row, GDD sections 8–9, and ParityTests snapshots.

**Answers (2026-12-19) and what was built:**
- Talents show in the character panel's bottom row (small gold circles, green/red dot), inactive ones included; hover for the reason.
- Talents are checked whenever the grid changes (the panel and camp chart re-read the grid on every change) and at battle start.
- **Materials are removed**, with drops, the fight-preview chips, the inventory bars, the More Resources skill (+1 XP From Fights now follows Natural Damage), crafting, weapon levels and the forge. Old saves (version 3) migrate to version 4 keeping layout and stats only; materials, crafted items, weapon levels and tree nodes are discarded.
- **Blades count as swords.**
- Not answered, built as proposed: lifetime XP at 15 / 40, every active talent stacks, weapon types Blade / Ranged / Magic / Natural / other Melee, and each talent needs its parents' conditions too (so Three Shields needs No Weapons, Wide Blade needs Lone Blade).
- Talent names: Has a Shield, No Weapons, Three Shields, Sword and Board, Has a Blade, Paired Blades, Blade Wall, Lone Blade, Wide Blade, Versatile, Arsenal, Armoury.
- Code: `Talents.cs` (defs, conditions, `Status`, `ForBattle`), `Battle.ApplyTalents`, `MetaState.lifetimeXp`, `RunState.talentLevel`; `GearTrees`, `Materials`, `GearTreeView` and their tests deleted; `TalentTests` added. Dev button in camp: +10 XP.
- Not done: a balance pass. Sword and Board on the starting kit at Camp Level 2 is +3 sword damage and a 2-damage bash, which may make Act 1 noticeably easier.


## 21. The Inferno item set replaces the Forest — Built (2026-12-21)

**Why:** the game is moving to Dante's Divine Comedy. Act 1 is the Inferno: the dark wood, then the nine circles. The Forest content, the Warrior and the Forest-era tag set (Weapon, Blade, Magic, Natural, Melee, Jewelry, Potion, Armor) are gone.

**Tags:** free-form lists under four parents. Physical (Ranged, Blunt, Slashing, Piercing), Elemental (Fire, Ice, Lightning, Nature, Sulphur), Divine (Holy, Demonic, Pure), Defensive (Shield, Armour). A sub-tag implies its parent (`TagRules.HasTag`); an item may carry several parents. "Weapon" is now `ItemDef.DealsDamage` (a non-passive damage effect aimed at the enemy). Skills and talents were remapped: Blade → Slashing weapon, Natural → Nature, Magic → Elemental, Armor → Armour, Melee → the Physical sub-tags other than Ranged.

**Items:** 58, ported from the web prototype one for one (see `Items.cs`). New sim features: `Pierce` on damage, `Shatter`, `Trigger.OnEnemyFire` with `Target.TriggerItem`, uses per battle on cooldown items (they stop charging when spent), a `Shatter` battle event. Gating fields on `ItemDef`: `MinCircle`, `Exclusive` (None / Elite / Boss / Event / Teaser) and `ShopCircle`; `BossOnly` is gone.

**Run:** `Run.Acts` = 1 with a 14-row template (`Run.Act1Steps`: circle, label, node types, growth, merchant bias). Enemies carry a `Circle` and optional `ExtraLoot`; the map picks by tier and circle. Grid growth after Heresy and after Geryon; enemy width 3 / 4 / 5 by circle. Base HP 100, 10% heal per win, gold 4 / 7 / 10. Loot offers 3 with circle-banded rarity weights, event rewards, boss gear guarantees and Divine teasers (`Loot.Roll`); merchants take circle specials and a tag bias (`Loot.RollShopItems`). Run save version 8 (older runs are dropped on load); profiles unchanged (version 4).

**Kit:** the Pilgrim (Pilgrim's Staff, Pilgrim's Buckler, Virgil's Laurel) replaces the Warrior. The web prototype's other kits and Renown unlocks were not ported: the Unity build keeps its single kit and loadout talents.

**Content assets:** the Forest `Data/Items` and `Data/Encounters` assets were deleted and regenerated from the defaults with the Content Exporter (58 + 21). `ItemAsset` gained `minCircle`, `exclusive`, `shopCircle` and `pierce`; `EnemyAsset` gained `circle` and `extraLoot`. The Encounter Editor lists by circle and flags a loadout with nothing that deals damage; the Item Browser's "Boss only" filter is now "Exclusive".

**Tests:** the suite was rewritten for the Inferno content (148 EditMode tests, all passing). Parity snapshots (map, fight, bot runs) were regenerated; the RNG and seed-hash checks against the web build are unchanged.

**Not done:** balance. The bot with the starting kit dies around Greed or Wrath on most seeds (the Hoarder's Boulder and Plutus' Hoard are the first wall), which the user has said to revisit. No 2-wide Slashing weapon exists, so the Wide Blade talent can't trigger. Item art is still placeholder monograms.

## 22. The player's drop table as an editable asset — Built (2026-12-21)

**Why:** loot and merchant stock were a rule in code (an item's `MinCircle` plus fixed rarity weights per circle band). Designers need to see and tune what drops where without touching `Items.cs`.

**What:** `DropTables` (Core) holds the player's table as bands: a label, first and last circle, four rarity weights (Common, Rare, Epic, Legendary; only the ratio matters) and the item ids on offer. `Loot.EligibleGeneral` and `Loot.RarityWeights` read the band for the current circle in act 1 (later acts keep the old "everything unlocked" rule). `DropTables.Validate` reports gaps and overlaps in circles 0–9, bad weights, duplicate or unknown items and rarities with weight but no items; `ChancePerSlot` gives an item's chance per general loot slot (a rarity's share split among its items; an empty rarity's weight falls to the next one down, as the roll does).

**Built-in table** (`DropTables.Defaults`, derived from the items' `MinCircle`): The Dark Wood, Limbo & Lust 0–2 (80/20/0/0, 12 items), Gluttony to Wrath 3–5 (60/40/0/0, 17), The City of Dis 6–7 (40/50/10/0, 21; the starting kit retired), Malebolge & Cocytus 8–9 (25/55/20/0, 27; the dark wood's thorn, bow and quiver retired too). Every plain item is offered in at least one band.

**Smaller table, signature gear (2026-12-21, later the same day):** the first cut offered every non-exclusive item, which made the table the whole roster. Now a new `Exclusivity.Signature` marks the 14 named items (Leopard Claw, Lion's Fang, She-Wolf Hide, Charon's Oar, Minos' Tail, Cerberus Collar, Plutus' Hoard, Fury's Lash, Minotaur Horn, Chiron's Longbow, Harpy Talons, Capaneus' Blade, Malebranche Hook, Barbariccia's Trumpet). They never enter the table or the merchant's general stock; they drop only from the enemies that wear them, through the existing enemy-gear chance per slot. The table keeps 33 plain items. Plutus' Hoard shrank from 2×3 to 1×2 so Plutus can actually wear it (his board is Hoarder's Boulder, the Hoard and a Centurion Helm). The first band now spans the dark wood to Lust so it has a rare (Infernal Gale) to roll. The run UI shows a "Signature gear" chip; the Item Browser's Exclusive filter includes it.

**Asset and window:** `DropTableAsset` (Data/DropTable.asset, bands with `ItemAsset` references) is linked from the GameDatabase and applied at startup; the Content Exporter rebuilds it with the rest. **GridBattle › Drop Table** (Ctrl+Shift+D) shows one section per band with the item cards grouped by rarity and each card's chance per slot. Click a band header to edit its label, circles and weights (with a breakdown of what each rarity gets and which unlocked items the band leaves out); click a card to edit the item in place, as in the Item Browser, with toggles for which bands offer it. "+ Add item" lists what the band lacks, right-click a card to remove it or offer it in another band, "Show items not in the band" draws the missing ones greyed out for one-click adding. Problems from `Validate` show under the toolbar. Everything supports Undo. The Item Browser and this window share `ItemCards`. Each band section carries a tag summary (parents bold, sub-tags after them, a sub-tag counting for its parent); the band panel adds each tag's share of loot slots, and with nothing selected the right panel lists every band's tags and the tags of everything offered anywhere. The Item Browser marks items in the table with a "▼ circles" badge, filters by "In / Not in the player drop table", and its details panel toggles the bands an item is offered in with its chance per slot.

**Tests:** `DropTableTests` (built-in table valid and complete, weights lean rarer with depth, retirements, chance maths, validation, loot and merchant read the loaded table, fallback band) and the database checks that the asset matches the built-in table. The bot-run parity snapshots changed because the dark wood now also offers Limbo's legion gear.

---

## 23. Tag synergies replace the meta progression and levelling — Built (2026-12-21)
From the user's three chart screenshots. **No meta progression for now.**

**Removed:**
- **Camp Level, lifetime XP and the loadout talents** (note 20), with the camp Talents chart.
- **The run skill tree and XP** (the character levelling): XP from wins, the Skill tree button and overlay, the skill squares in the character panel, the XP chip, and the skill-related items/text. Item **merge levels stay** (they're item upgrades, not character levels).
- **Tags not on the chart: Divine and Pure.** Holy and Demonic stand alone (no parent). Light of the Noble Castle and Ray of the Empyrean (both Divine + Pure) need new tags; proposed **Holy**. The other 19 Divine items keep their Holy/Demonic tag.
- Kept tags (16): Elemental, Nature, Fire, Ice, Lightning, Sulphur, Defensive, Shield, Armour, Physical, Ranged, Piercing, Blunt, Slashing, Holy, Demonic. Sub-tags still count for their parent (a Fire item counts as Elemental).

**How it works (proposed):**
- During a battle (and live in the UI as the grid changes), count your grid items per tag. An item counts once for each tag it has, implied parents included. A Fire Slashing sword counts for Fire, Elemental, Slashing and Physical.
- A bonus is on while the count meets its column (2 to 6). Higher bonuses in a row **add to** lower ones (both on).
- Player only; enemies get none (could be turned on for enemies later).

**The bonuses** (X values and interpretations are my proposals, see questions):

| Tag | Count | Bonus | Proposed reading |
|---|---|---|---|
| Elemental | 2 | Healing reduces Bleed | Already true for everyone today (each heal removes half your Bleed). Proposed: make it Elemental 2 only. |
| Elemental | 4 | Healing reduces Poison | Each heal also removes half your Poison |
| Elemental | 6 | Elemental status effects trigger twice | Your Burn, Poison, Freeze and Slow are applied twice |
| Nature | 2 | Nature triggers heal for X | A Nature item firing heals you 2 |
| Nature | 4 | Opponents receive X poison each time they attack | Each time an enemy item deals damage, it gets 1 Poison |
| Fire | 2 | Freeze effects last half as long | Freezes on your items last half as long |
| Fire | 4 | +2 fire for Fire items | Fire items apply +2 Burn |
| Ice | 2 | Gain X armour each time an enemy is frozen | +2 armour per freeze you cause |
| Ice | 4 | When your armour is broken, freeze a random enemy for X s | Armour drops to 0 from damage → freeze a random enemy item 1 s |
| Lightning | 2 | Lightning items charge 15% faster | |
| Lightning | 4 | All items charge 10% faster (stacks for Lightning) | Lightning items +25% total |
| Sulphur | 3 | Demonic weapons ignore Holy resistance | Needs resistances (question 2) |
| Sulphur | 5 | Sulphur triggers trigger adjacent Demonic weapons | A Sulphur item firing also fires adjacent Demonic items that deal damage |
| Defensive | 2 | Melee weapon triggers grant 1 armour | "Melee" = Physical damage items that aren't Ranged |
| Defensive | 6 | Shield triggers count as Armour triggers and vice versa | For other bonuses and item effects that react to Shield or Armour items (e.g. "adjacent Shield item fires"), each counts as both |
| Shield | 2 | Gain X armour for each shield you have | Start each battle with 3 armour per Shield item |
| Shield | 4 | Taking damage through your shields deals damage equal to your shields | When an enemy hit is (partly) blocked by your armour, deal the blocked amount back |
| Armour | 2 | Physical resistances are doubled | Needs resistances (question 2) |
| Armour | 4 | Elemental resistances are doubled | Needs resistances (question 2) |
| Physical | 2 | +10% crit for Physical | Physical damage items +10% crit chance |
| Ranged | 2 | Ranged weapons gain 20% crit chance | |
| Ranged | 5 | Your Physical weapons trigger twice | Each activation resolves twice |
| Piercing | 2 | 50% of Piercing damage ignores armour | Half of each Piercing hit skips the enemy's armour |
| Piercing | 5 | 50% of Physical damage ignores armour | Same, for all Physical hits |
| Blunt | 2 | Blunt weapons deal damage based on total slow | +1 damage per second of Slow currently on enemy items |
| Blunt | 5 | Physical crits slow a random item | Slow a random enemy item 1 s on each Physical crit |
| Slashing | 2 | Slashing weapons inflict 1 Bleed | |
| Slashing | 5 | Physical weapons do extra damage based on Bleed | +1 damage per 2 Bleed on the enemy |
| Holy | 2 | Holy items freeze on trigger | A Holy item firing freezes a random enemy item 0.5 s |
| Demonic | 4 | Double damage | Demonic items deal double damage |

**"Armour" in the chart:** the game's block points are called Shield today ("Gain 4 Shield"). The chart uses *armour* for that resource ("gain X armour", "armour is broken", "ignores armour") and *shield* for Shield items. Proposed: **rename the block points to Armour** everywhere (text, UI chips, events) and keep Shield as the item tag.

**Viewing the tree:** a **Synergies** chart laid out like the sketch, with tags as rows, counts 1 to 6 as columns and each bonus as a card. Each row shows your current count for that tag, and cards you've reached light up. It opens from:
- the character panel during a run, which replaces the Skill tree button and shows a compact list of active bonuses with green dots, kept in the bottom row like now;
- the camp, which replaces the Talents button and checks against your starting grid;
- hovering an item, which lists its tags with your counts.

**Questions:**
1. **Project:** the Unity project (GridBattle) only, or the TypeScript GridBattler too?
2. **Resistances** (Armour 2 and 4, Sulphur 3) don't exist yet. (a) Add them: hits are Physical, Elemental or Holy by their item's tag, and each side has a resistance % per type. What gives resistance: Armour items, enemies, a base value? (b) Reinterpret: "physical resistance doubled" = your armour blocks double against Physical hits. (c) Leave those three bonuses out for now.
3. **Rename the block points from Shield to Armour?**
4. **X values:** OK with the proposed numbers (Nature heal 2, poison 1, Ice +2 armour and 1 s freeze, 3 armour per Shield, Holy freeze 0.5 s, Blunt +1 per second of Slow, Slashing 5 +1 per 2 Bleed)?
5. **Elemental 2 "healing reduces bleed":** today every heal already halves your Bleed. Make that Elemental 2 only, or keep it for everyone and give Elemental 2 something else?
6. **Removing levelling:** remove the whole run skill tree and XP (my reading), and keep item merge levels?
7. **Pure items** (Light of the Noble Castle, Ray of the Empyrean): retag as Holy?
8. **Enemies:** player only, or do enemies get synergies too?

**Answers (2026-12-21) and what was built:**
- Count only the tags printed on an item; nothing is implied. This now holds everywhere (TagRules.HasTag is direct), so item effects that ask for "adjacent Physical" only see items that list Physical.
- Shield and Armour items keep their names; what they produce is now called **Block** in all text (internal code still says Shield).
- 1: Unity project only.
- 2: Armour 2 = take 2 less damage from Physical hits; Armour 4 = take 2 less from Elemental hits (flat, per item hit; the larger applies once). Sulphur 3 (Holy resistance) is on the chart but marked "no effect yet". 
- 4: proposed values used.
- 5: heals no longer reduce Bleed by default; Elemental 2 / 4 make heals remove 15% of your Bleed / Poison.
- 6: run skill tree and XP removed; item merge levels kept.
- 7: Light of the Noble Castle and Ray of the Empyrean are Holy. Effects that asked for adjacent Divine items (Pilgrim's Staff, Lucia's Light, Ray of the Empyrean) now ask for Holy.
- 8: player only.
- Physical / Elemental "hits" and "weapons" use the damage families (Physical, Ranged, Blunt, Slashing, Piercing; Elemental, Fire, Ice, Lightning, Nature, Sulphur); this decides damage types, not tag counts.
- Elemental 6 doubles your Burn and Poison amounts and your Slow and Freeze lengths on enemy items.
- Profile version 5: v2–v4 saves keep layout and stats; lifetime XP is dropped.

---

## 24. 3D battle scene, hidden enemy grids and group encounters; PC only — Built (2026-12-21)

**Request:** we no longer target mobile. Move the battle into a 3D scene with the player on the left and their grid centred on the left; build the player and enemies from simple primitives. Try hiding the enemy grids while they still work the same. Damage shows on the model, while effects like Slow still target the player's items. Some fights have several enemies (e.g. two wolves), each with its own hidden grid but one shared HP pool. (Sketch: grid box on the left, stick-figure player beside it, a four-legged enemy on the right.)

**Answers:**
- Player grid: the existing UI (tiles, charge bars, popups), drawn over the 3D scene on the left.
- Enemy grids: hidden in battle only. The map encounter preview and the defeated view still show enemy items (each enemy of a group separately, under its name).
- The player's Slow/Freeze still lands on a random hidden enemy item; it shows on that enemy's model as a tint and a "Frozen"/"Slowed" tag. Enemy effects keep hitting the player's visible items.
- Groups: the HP pool is the sum of the enemies' HP. One or two example encounters added; more are designed in the editor.
- Mobile: portrait layout, safe-area handling and phone-only UI (the top bar and its Synergies chip) removed; the player settings no longer allow portrait. Default window 1600×900.
- Models: shared primitive body types (Humanoid, Beast, Brute, Flyer), picked per enemy and tinted by name, with the name above each enemy in a group and one shared HP bar above the group.

**What was built:**
- `BattleStage` builds the stage at runtime (floor, two lights, models from Unity primitives; no assets). Models bob, lunge when their item deals a hit, shake and flash on hits (white, gold on crits; orange/green/red for Burn, Poison, Bleed ticks; blue for Block; green for heals), and tip over when beaten. The UI panel no longer clears the screen so the camera shows through during fights.
- `BattleView`: player grid and HP in the left 42%; enemy HUD (name, HP, Block, DoTs) follows the group; damage numbers rise from the models; popups for hidden enemy items appear over their enemy's head. A hit on a group lands on a random member (the pool is shared). Recap and inspector cover the player's items.
- Data: `EnemyDef.Body` and `EnemyDef.Members` (enemy ids, repeats allowed); the Encounter asset has `body` and `members` fields, shown in the Encounter Editor. A group is one fighter in the sim: members' grids side by side with an empty column between (so nothing is adjacent across enemies), `FighterInput.Members` records each one's columns. Loot after a group comes from all members' items.
- New encounters: **Wolf Pack** (two She-Wolves, circle 2, with Minos) and **Harpy Flock** (two Harpies, circle 7). Body types set on all existing encounters (targeted asset edits; no full export).
- Tests: GroupEncounterTests (shared HP, own grids with a gap, both members fight, singles are one member); content tests skip loadout checks for groups; map and bot snapshots updated for the new picks.

**Follow-up (2026-12-22): the stage is a scene object.** "Battle Stage" in Game.unity (`BattleStageRig`) holds the floor, key and fill lights, a Camera Spot (a disabled Camera: its position, rotation and field of view are used, and selecting it previews the shot), a Player Spot, an Enemy Spot for single enemies and Group Enemy 1–3 for groups. A spot's rotation is the way that model faces. Fight code reads the spots every frame, so moving them in Play mode updates live. The camera now looks down about 25° (65° from straight down) from up on the player's side, turned 18° towards the enemies. Gizmos show the spots and the camera frustum in the Scene view. A scene without the rig gets the default one built at runtime.

## 25. Tag Sim editor tool — Built (2026-12-22)

**Ask:** an editor tool that picks 3 tags, plays the adventure choosing item rewards by those tags, runs every set of tags (a few times each, to even out drop luck) and shows the results, with individual runs open for detail.

**Decisions (asked first):** unordered sets; the bot shops and picks its path; it swaps out its lowest-priority items when a better one needs room; every set plays the same fixed seeds (default 12, seeds 1–12; was 5 until 2026-12-22) so sets compare fairly.

**The bot** (`TagBot`, core, deterministic):
- Item priority: tags matched × 10000 + level × 1000 + rarity × 100 + 10 if it deals damage. A tag match beats any level or rarity.
- Map: rest if below 45% HP and a rest is reachable; else a shop if it has 5+ gold; else the first fight it can reach.
- Loot: takes the highest-priority offer; if there's no room, sells lower-priority items (bench first) to fit it.
- Shop: buys the heal below 55% HP, then the best tag items it can afford, making room the same way.
- After every step: merges twins, then searches for the grid layout with the highest total priority (branch and bound, capped). The rest go to the bench; anything that fits nowhere is sold.

**The window** (GridBattle > Tag Sim, Ctrl+Shift+T):
- Tag toggles (leave tags out), seeds per set, first seed, Run all sets / Stop, Copy CSV. Runs in the background in 60 ms slices; 2800 runs take about 40 s.
- By tag: average steps cleared and wins for the sets that include each tag; click tags to filter the table.
- Tag sets: rank, tag chips, wins, average steps (bar), best, fights won, tag items in the final grid, where runs died most. Click a header to sort.
- Runs of a set: per seed, progress bar and outcome.
- A run: outcome, the final grid drawn to scale (gold border = tag item, ^ = merge level), then every step with node, enemy, result, HP before and after, gold, loot offered (taken highlighted, tag items bold), bought and sold. Click a step to see the grid after it.
- Results survive script reloads (serialized in the window).

**First full run (16 tags, seeds 1–5, 2026-12-22):** 188 of 2800 runs won (6.7%). Holy sets top the table (Lightning + Holy + Armour: 3 of 5). The Wolf Pack at Circle II killed 1649 of the 2612 runs that died: on seeds 1, 3 and 5 (where it's the step-4 fight) it beat nearly every set (531, 558 and 560 of 560), so only seeds 2 and 4 told the sets apart. Next most deadly: Geryon (526), Phlegyas (145).
- Tests: TagBotTests (triples, priority, same run for a seed, grids never overlap).

## 26. Harder fights — Built (2026-12-22)

**Ask:** "add more early fights. make fights 20% harder. Scale hp more too", then "+15 per step". Choices: two early fight rows; "20% harder" = enemy damage.

- **Map:** two new rows, "The Dark Wood · The Three Beasts" (circle 0, fight or fight) after the first Dark Wood row, and "Limbo · The Shades" (circle 1, one fight) after Acheron & Limbo. 16 rows. Circles 0 and 1 have only 3 and 2 encounters, so these rows repeat one (the map avoids repeats within a row only). Add circle 0–1 encounters in the Encounter Editor for variety.
- **HP:** (30 + 15 per row) × tier: 30, 45, 60… The Furies 215, Lucifer 383 (were 85 and 143).
- **Damage:** `FighterInput.DamagePct` (new) adds to every item's damage %; map enemies get `Run.EnemyDamagePct` = 20. Applied before crits and Armour, rounded (3 → 4, 5 → 6, 10 → 12).
- Run save version 8 → 9: a run in progress from before is dropped (its map has the old rows). The profile is untouched.
- Tests: HP and row-count numbers, map and bot snapshots updated; new test for the +20%.

**Tag Sim after (12 seeds, 6720 runs):** 11 wins (0.2%), down from 188 of 2800 (6.7%) before the change at 5 seeds. Most deaths: Wolf Pack 1488, She-Wolf 1385, Virtuous Pagan 939, Lion 795, Charon 661. The worst sets now die in the second Dark Wood row. Holy + Defensive sets do best.

**Follow-up (2026-12-22): early HP eased.** "Ease early HP growth": enemy HP now grows +5 per row for the first 6 rows (the Dark Wood to Lust) and +15 per row after (`Run.BaseEnemyHpAt`). 30, 35, 40, 45, 50, 55 at Lust, then 70 at Gluttony; the Furies 137, Lucifer 293. Encounter Editor hint updated. Tag Sim (12 seeds): 74 wins of 6720 (1.1%), up from 11. Deaths: Wolf Pack 1893, She-Wolf 855, Charon 728, Virtuous Pagan 579, Geryon 550, Phlegyas 535. Holy + Defensive sets lead (Slashing + Holy + Defensive 5 of 12).

**Follow-up (2026-12-22): Wolf Pack HP lowered.** The Wolf Pack has a fixed 75 HP (Enemies.cs `WithHp` and `hp: 75` on its asset), down from 110 (two She-Wolves at 55 at Lust). Tag Sim (12 seeds): 87 wins of 6720 (1.3%, up from 74). The Wolf Pack still kills the most runs (1568, down from 1893): its two grids both attack at +20%, so HP alone only goes so far. Next: She-Wolf 855, Cerberus 741, Charon 728.

## 27. Talent tree, Renown unlocks, Act 2 and prize weapons — Built (2026-12-22)

**Ask:** replace the tag talents with the sketched skill tree (XP from fights; slots with several options pick one at random per run); choose one weapon and one other item to start with by drag and drop; meta unlocks at a fixed cost, bought with Renown, in any order; an Act 2 after beating the first, "the same act with everything 2x harder"; take 3x2 items and 2x1 weapons out of the player pool and make them powerful rare enemy drops.

**Answers:** Act 2 is picked at camp. All twelve 1x2 weapons change, plus the 2x3 Giant's Cudgel. Bought grid slots fill a 4th column. The powerful unlocks are existing rare items.

**Talents** (`Talents.cs`, `TalentPanel.cs`). XP per win: 1 fight, 2 elite, 3 boss. Everything resets with the run. A talent can be learned when an arrow from an owned one points to it. Costs by column: 1, 1, 2, 2, 3 XP.

| Branch | 1 | 2 (random) | 3 (random) | 4 |
|---|---|---|---|---|
| Start | More HP: +15 Max HP | | | |
| Bows | Quickdraw: Ranged weapons 20% faster | Eagle Eye: +20% crit · Heavy Draw: +3 damage · Steady Aim: 50% faster with exactly one Ranged weapon | Pinning Shot: crits slow an item 2s · Volley: charge adjacent Ranged items 0.5s · Covering Fire: 3 Block per shot | Deadeye: triple-damage crits |
| Blades | Bonus Blade Damage: +2 | Keen Edge: +20% crit · Shield Drill: weapons haste Shield items 0.5s · Armour Drill: Physical weapons haste Defensive items 0.5s | Martial Law: with no Elemental or Nature items, non-weapons charge a random weapon 1s · Parry: weapons give 2 Block · Shield Breaker: Physical weapons deal double damage to Block | Dancing Blades: haste adjacent Slashing weapons 0.5s |
| Shields | Bonus Shield Gain: +2 Block | Thorns: 3 damage to attackers while you have Block · Bristling Guard: weapons +1 damage per Defensive item · Cleansing Guard: Shield items remove 5 Poison and 5 Bleed | Warded Shield: Elemental damage to Block halved · Tempered Shield: Physical damage to Block halved · Concussive Guard: Shield items slow all enemy items 0.5s | Shield Wall: +50% Block next to another Defensive item |

- The column 2 slots link up and down between branches, and so do the column 3 slots.
- Opposing talents never share a tree: Steady Aim (exactly one Ranged weapon) and Volley (Ranged items side by side). If the roll lands on the second of a pair, that slot draws again from its other options. Add pairs to `Talents.Opposed`.
- Armour Drill covers every Defensive item: no Armour item has a cooldown, so hasting only Armour would do nothing.

**Starting loadout.** Exactly one weapon and one item that isn't a weapon. Dropping a new weapon on the grid sends the old one to the backpack; anything else that breaks the rule is refused. The default is the Staff and the Buckler, with Rags in the backpack.

**Renown and unlocks** (`MetaData.cs`, `UnlockPanel.cs`). 1 Renown per fight won, 1 more per elite, 5 for beating Lucifer, paid win or lose; double in Act 2. Every unlock costs 10.
- Grid slot x3: opens a cell of a 4th column, top down.
- Quick Study: 30% chance of 1 bonus XP per win.
- Starting weapons: Legion Gladius, Hunter's Bow, Thorn of the Dark Wood, Tomb Brand. Starting items: Roman Scutum, Centurion Helm, Hunter's Quiver, Whetstone, Virgil's Laurel.
- Powerful items added to rewards and merchants: Lucia's Light, Beatrice's Veil, Medusa's Gaze, Fury's Lash, Capaneus' Blade, Breath of Lucifer, Crown of Three Faces, Ray of the Empyrean. Each general slot has a 3% chance per unlocked item to be one of them, up to 15%.

**Act 2** ("The Inferno, Again"). Same map and enemies. Enemy HP and damage both get +5% at the first step, rising evenly to +75% at Lucifer: 1.1 times as hard at the start, 3 times at the end, twice on average. A flat bonus made the first fight impossible for a starting kit. Profiles with a win already have it open.

**Prize weapons.** Rare or better, never in the general pool. When a reward roll lands on one it really drops 40% of the time.
- Leopard Claw, Harpy Talons, Shard of Cocytus, Cerberus Collar and the Giant's Cudgel charge when another item of their type triggers (Slashing; Nature; Ice; Demonic or Sulphur; Blunt).
- Sparking Dagger, Messenger's Wand and Ray of the Empyrean speed up all Lightning or Holy items.
- Minotaur Horn and Nimrod's Horn give all Piercing or Ranged items +3 damage.
- Geryon's Sting and Tongue of Flame make all Piercing or Ranged items apply 1 more Poison or Burn. Serpent of the Thieves adds Poison when Nature or Sulphur items trigger.
- The Leopard, Cerberus, Minotaur, Harpy, Thief and Traitor boards lost duplicate prizes so those fights didn't get harder.

**Balance.** Two starting items and no synergies made the first fight far deadlier, so base Max HP went from 100 to 120 and early enemy HP now starts at 20 and grows 7 a row for 6 rows (was 30 and 5; the same at Lust). Bot results, 560 tag sets:

| Profile | Wins | Average steps cleared (of 16) |
|---|---|---|
| Before this change | 0.8% | 4.6 |
| Act 1, new profile | 0.8% | 5.9 |
| Act 1, every unlock | 4.8% | 7.5 |
| Act 2, every unlock | under 0.1% | 4.3 |

- The bot plays random tag sets, so these compare difficulty; they don't predict a player's win rate.
- Starting with a trinket instead of a shield is much riskier: Staff and Whetstone lost the first fight about two times in three.
- Tag Sim has an Act picker and an "All unlocks" toggle, and shows each run's talents.
- Saves: run version 10 drops a run in progress; profile version 6 keeps stats and layout.
- Tests: ProgressionTests (talents, loadout, unlocks, Act 2, prizes). SynergyTests removed.

## 28. Bigger talent tree — Built (2026-12-22)

**Ask:** "update the skill tree to this" (new sketch: small yellow steps between the main talents of note 27).

| | 1 | 2 | 3 (random) | 4 | 5 | 6 (random) | 7 | 8 |
|---|---|---|---|---|---|---|---|---|
| Bows | Quickdraw | +5% crit chance | as note 27 | +5% attack speed | +5% attack speed | as note 27 | Deadeye | Double Strike: 10% chance to fire twice |
| Blades | Bonus Blade Damage | +1 weapon damage | as note 27 | +10% crit damage | +10% crit damage | as note 27 | Dancing Blades | Stunning Crits: stun a random enemy item 1s |
| Shields | Bonus Shield Gain | More HP: +15 | as note 27 | Free Healing: the merchant's heal is free | Second Wind: heal 10% more Max HP after a win | as note 27 | Shield Wall | Lifesteal: 5% of weapon damage to HP |

- XP costs by column: 1, 1, 1, 2, 1, 1, 2, 3, 2 (More HP first). A branch costs 14 with More HP, the whole tree 40.
- The small talents work for every weapon, not just the branch's type.
- Colours: green for bows, red for blades, grey for shields, and one yellow for every generic talent (More HP and the small ones).
- The new sketch has plain lines instead of arrows, so links work both ways: crossing to another branch lets you go back for the talents you skipped.
- Crit damage adds to the multiplier: 2x becomes 2.1x, then 2.2x (Deadeye 3x becomes 3.2x).
- Stun uses Freeze. A double strike comes 0.1s after the first shot and can't double again. Lifesteal counts only HP lost, not Block, and small hits add up.
- Run save version 11: a run in progress is dropped.

## 29. The act is twice as long — Built (2026-12-22)

**Ask:** "double the length of the act keeping the same difficulty scaling".

- 32 rows (were 16). Merchants: 4 fixed (were 2). Fight, merchant or rest rows: 2 (was 1). Elite rows: 5 (were 3). The full table is in GDD section 7.
- **Scaling per row is unchanged:** enemy HP starts at 20, +7 a row for 6 rows, then +15 a row. A longer act therefore ends higher: the Furies 256 (were 139), Lucifer 656 (was 296). Act 2 still runs from +5% to +75%, spread over 32 rows.
- The grid still grows twice, now after the last Heresy row (the Gate of Dis) and after Geryon.
- Most circles have one or two encounters. When a circle's are used up, the map takes one from the circle above, and a lone fight is never the enemy from the row before.
- The Wolf Pack keeps its fixed 75 HP, now well under what its rows would give it (77 to 92 for a single enemy).
- XP, gold, loot and Renown per run roughly double for a full run (up to 32 XP before Lucifer).

**Balance** (bot, 560 tag sets, 6 seeds; both columns include the tree from note 28):

| Profile | 16 rows: wins, steps | 32 rows: wins, steps |
|---|---|---|
| Act 1, new | 1.4%, 6.3 | 1.8%, 7.4 |
| Act 1, every unlock | 7.5%, 8.1 | 5.4%, 10.9 |
| Act 2, new | 0.0%, 3.4 | 0.0%, 4.3 |
| Act 2, every unlock | 0.5%, 4.6 | 0.3%, 6.3 |

Spreading the old HP curve over 32 rows instead (same Lucifer, half the growth per row) was tried and made the act much easier: 7.4% and 20.6% in Act 1. Most deaths: Wolf Pack, the She-Wolf, the Harpy Flock, Cerberus.

## 30. Extra Tile talents; Act 2 hidden until earned — Built (2026-12-22)

**Ask:** "add 3 more talents across all trees right at the 2 cost mark to add a new tile to the grid"; "only show the inferno again once you've beaten the first run".

- **Extra Tile** (2 XP) sits in every branch right after its first rolled talent, so branches are nine long. A whole branch then cost 16 XP and the whole tree 46.
- Each opens the first closed cell of the grid (left to right, top down). With none closed it adds a new column with only its top cell open; the next Extra Tiles fill that column.
- The grid maximum went from 6 to 7 columns (3 + 1 for camp grid slots + 2 grown in the act + 1 for these), so nobody loses an automatic column.
- Coloured yellow with the other generic talents.
- Camp shows only The Inferno until it's been beaten; then The Inferno, Again appears beside it. Profiles with an earlier win see both.
- Run save version 12: a run in progress is dropped.
- **Follow-up (2026-12-22): costs rise with distance.** 1 XP for the first three columns, then 2 for three, 3 for three and 4 for the last talent (`Talents.CostAt`). A whole branch costs 22 XP with More HP, the whole tree 64; a full run still gives up to 32 before Lucifer.
- Bot results barely move (6 seeds, before the cost follow-up): Act 1 1.6% new and 5.5% with every unlock, Act 2 0.0% and 0.7%.

## 31. Difficulty scales 15% faster — Built (2026-12-22)

**Ask:** "have difficulty scale 15% more".

- Enemy HP still starts at 20, but its growth per row is multiplied by 1.15 (`Run.EnemyHpGrowthPct`): about +8 a row for the first 6 rows, then about +17 (were 7 and 15).
- Lust 86 (was 77), the Furies 291 (was 256), Lucifer 750 (was 656).
- Unchanged: enemy damage (+20%), the Wolf Pack's fixed 75 HP, and Act 2's +5% to +75%, which multiplies the new HP.
- Bot (6 seeds, wins and average steps of 32): Act 1 new 0.8% to 0.7% (6.8 to 6.3), every unlock 3.1% to 2.2% (9.8 to 9.3). Act 2 every unlock 0.1% to 0.0% (5.8 to 5.2).

## 32. 22 new encounters and free lane changes — Built (2026-12-22)

**Ask:** (map screenshot: She-Wolf above She-Wolf, two lanes that never meet) "add new fights so we can prevent these sorts of paths and have variety and the option to shift lanes".

**Lanes:** between two rows of two, each node now links to both nodes of the next row. Rows of three still link to neighbours only.

**No repeats:** each circle has at least as many normal and elite encounters as its rows have places, so no enemy appears twice in a run.

| Circle | New encounters |
|---|---|
| 0 The Dark Wood | The Wild Boar, Poacher of the Wood, The Lost Pilgrim |
| 1 Limbo | Hornets of the Vestibule, Hector of Troy, Penthesilea |
| 2 Lust | Cleopatra |
| 3 Gluttony | Ciacco the Hog |
| 4 Greed | The Spendthrift |
| 5 Wrath | Filippo Argenti |
| 6 Heresy | Farinata, Demon of the Gate, Medusa (elite) |
| 7 Violence | Pier della Vigna, The Usurer |
| 8 Fraud | The Hypocrite, Ulysses, Bertran de Born, The Alchemist |
| 9 Treachery | Count Ugolino, Bocca degli Abati, Nimrod (elite) |

- They use existing items and scale with the map like the others. All are in `Enemies.cs` and as Encounter assets, so they can be changed in the Encounter Editor.
- Each was checked against its circle's existing enemies with the same bot grids. Hardest new ones: Nimrod and Ulysses (bot wins about 39% each). Existing outliers left alone: the Harpy Flock (5%), Geryon (10%) and the Wolf Pack (57%).
- Bot (6 seeds, wins and average steps of 32): Act 1 new 0.7% to 0.3% (6.3 to 8.0), every unlock 2.2% to 3.2% (9.3 to 10.7). Act 2 every unlock 0.0% to 0.1% (5.2 to 7.8).

## 33. Bench and reroll unlocks — Built (2026-12-23)

**Ask:** "add a few new meta talents. one extra row of bench space and one extra column of bench space. reroll on fight rewards. can be unlocked 3 times. refreshed at rest sites."

- Three new Renown unlocks at camp, 10 each like the rest: **Deeper bench** (4 rows instead of 3), **Wider bench** (5 columns instead of 4) and **Reward reroll** (up to 3 times).
- Each Reward reroll bought is one reroll per stretch of the run. All of them are there at the start and come back at a rest site; merchants don't refill them.
- A reroll replaces all the rewards of the fight just won, from the same enemy and depth. Nothing on offer comes back, except a reward the fight always gives (the Messenger's Wand). The result is fixed by the run's seed, so reloading doesn't change it.
- They apply from the next run started.
- The bot rerolls only when no reward has a wanted tag. With every unlock (6 seeds) its Act 1 wins go from 3.2% to 6.9% and average steps from 10.7 to 11.8 of 32.

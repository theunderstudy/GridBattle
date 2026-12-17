# Grid Battle: Game Design Document (light)

**Status:** unfinished prototype. Sections marked **⚠ NEEDS WORK** are missing, placeholder or untested.
**Engine:** Unity 6 (6000.3), UI Toolkit. **Targets:** mobile first (portrait), desktop also supported.

---

## 1. Pitch

A short roguelike auto-battler. You arrange weapons, shields and trinkets on a small grid; fights play out on their own. Between fights you pick a path, take loot, shop, and merge duplicate items into stronger ones. A run is 3 acts and takes about 15–25 minutes. Between runs you spend Renown on permanent upgrades.

**Pillars**
1. **The grid is the build.** Where an item sits matters: many items buff or trigger their neighbours.
2. **Decide, then watch.** All choices happen between fights; combat is a readable replay.
3. **Short runs, steady growth.** Every run pays out something for the next one.

## 2. Core loop

```
Landing screen (pick gear, spend Renown, choose an adventure) → Run: [ choose node → fight / shop / rest → loot (+ automatic growth) → rearrange ] × 8 per act × 3 acts → Summary → Landing screen
```

## 3. The hero

Only one hero for now: **the Warrior**. Starts with a basic Iron Sword and Buckler on a 3×3 grid, 100 Max HP, 5 gold. These are the only starting items for now (nothing can be crafted); their upgrade trees will be expanded later. Weapons can be upgraded with materials.

**Balance rule:** every weapon deals the same damage per second per tile it occupies (⅔). Extra effects (burn, poison, crit, adjacency bonuses) come on top. Shields that fire on a cooldown match the Buckler (3 Shield / 4s over 4 tiles, about 0.19 per tile per second); items bigger than the Buckler get 20% more. Start-of-battle shields are worth 20s of that rate (Iron Helm 4, Thick Bark 8); Battle Standard gives 1 Shield per adjacent fire.

**Map:** each node only links to the nearest nodes in the next row, so your choice now limits your next options. The layout is random per run: after the opening fight come three fight rows of 2–3 nodes, then a merchant (one node, linked to both elites), 2 elites, a rest site and the boss. Act 1 has no rest or merchant before the pre-elite merchant; in Acts 2–3 a mid-act row may swap a fight for a rest or merchant.

> **⚠ NEEDS WORK:** a single hero gives little run-to-run variety. The web prototype had five kits (cut for scope). Decide whether heroes return, and what makes each one play differently beyond its starting items.

## 4. Board

- **Character grid:** starts 3×3, grows to at most 6×3. Only items here fight.
- **Bench:** 4×3 storage, inactive in combat.
- Items are rectangles (1×1 up to 2×3). Drag to move; dropping onto a single item of the right size swaps them.
- **Growth:** beating the act 1 elite and the act 1 and act 2 bosses adds a column on the right automatically (animated), which also grants +20 Max HP. A run that wins ends on a 6×3 grid.

## 5. Combat

- Fully automatic and deterministic (seeded). Time runs in 100 ms ticks.
- Each item has a **cooldown**; when it charges, it **fires** its effects.
- **Triggers:** on fire, battle start, neighbour fires, low HP, passive.
- **Effects:** damage, shield, heal, burn (ticks every 0.5 s), poison (ticks every 1 s), haste, slow, freeze, charge, cleanse, plus passive auras (bonus damage, charge speed, crit, Max HP).
- **Bleed:** works like poison (stack count as damage every 1 s, ignores shield, doesn't wear off), but each time the bleeding fighter heals, 15% of their Bleed (rounded up) is removed. Cleanse doesn't remove it. Wolf Fang, Boar Tusk and Bear Claw apply 1 Bleed per hit.
- **Charge:** an item takes at most one charge every 0.2 s; extra charges queue. Charge beyond what's needed to fire is lost, but charges still in the queue count towards the next activation.
- **Sudden death** from 30 s, so fights always end.
- Replay controls: pause and 1×/2× speed. When the fight ends, Continue leaves the replay.

> **⚠ NEEDS WORK:** combat readability. Floating numbers overlap, and there is no clear cue for *why* something happened (which neighbour buffed what). Needs hit effects, sound, and trigger highlights.

## 6. Items

- **59 items:** 24 common, 25 rare, 8 epic, 2 legendary. Categories: weapon, shield, armour, jewellery, potion.
- **Tags:** Weapon, Blade, Ranged, Magic, Shield, Jewelry, Potion, Armor, Natural, Melee. **Melee** = close-range weapons (swords, axes, clubs, spear, flail, hammer, fangs, tusks, claw, Vampire Tooth); not bows, Crossbow, Ballista, Fire Staff or Throwing Axes. An item's colour and category come from its main tag; the others only matter for effects that target tags.
- **Natural:** items from wild animals and plants as found, not forged or brewed: Wolf Fang, Wolf Tail, Boar Tusk, Gnarled Branch, Oaken Club, Thick Bark, Tree Sap, Venom Sac, Root Snare, Heartwood, Phoenix Feather, Hunter's Trophy, Bear Claw, Vampire Tooth, Horse. Wolf Fang is not a Blade. **Hunter's Trophy** (common jewellery, 1×1): adjacent Natural weapons deal +3 damage; Dire Wolf and Werewolf carry it.
- **Fire against shield:** Burn ticks take 2 shield per point of Burn (e.g. 3 Burn against 5 Shield: 3 is blocked, all 5 shield is used up). Direct hits from fire items are normal damage.
- **Special items** (each has encounters built around it). "Armour" means Shield or Armor items; a trigger is any activation (firing, battle start, a neighbour firing, low HP).
  | Item | Size, rarity | Effect |
  |---|---|---|
  | Ballista | 2×3 ranged weapon, epic, Act 2+ | 40 damage every 10s. Each time one of your Shield or Armor items triggers, charge it 1s. |
  | Metal Polish | 1×1 potion, rare | Each time one of your Shield or Armor items triggers, slow a random enemy item 0.5s. |
  | Vampire Tooth | 1×1 Natural melee weapon, rare, Act 2+ | 2 damage every 3s; heal 1 per Bleed on the enemy. |
  | Horse | 2×2 Natural, rare | Every 4s, charge adjacent Melee weapons 1.5s. |
  | Scabbard | 1×2 jewellery, rare | Adjacent Blades +6 damage, 1 less each time they fire. |
  | Iron Band | 1×1 jewellery, rare | Adjacent non-Blade Melee weapons slow a random enemy item 1s when they fire. |
- **Consumables:** an item marked consumable is used up when it fires and is removed from your grid for the rest of the run (it greys out in the replay and is listed as "Used up" after the fight). Starting gear comes back next run. Enemies' consumables can still drop as loot. Only the **Healing Potion** (below 40% HP, heal 25) is consumable.
- **Shapes:** items are 1×1, 2×1 (horizontal: Root Snare, Wolf Tail, Wooden Shield), 1×2, 1×3, 2×2 or 2×3 (width × height). Horizontal items take the grid's scarce dimension (width) and can sit across the tops or bottoms of two tall items to touch both. One-row tiles use the compact tile layout. A save made before a size change is repaired on load: anything that no longer fits moves to a free spot.
- **Tuning notes:** Wolf Tail gives adjacent weapons 15% charge speed; Ring of Haste hastes adjacent items for 1s every 5s. Shield values: the base rate (Buckler-sized shields 3 per 4s on 2×2, +20% for bigger shields), +15% rounded to whole numbers, then +1 on everything that gives shield: Wooden Shield 3, Buckler 4, Spiked Shield 3, Aegis 6, Mirror Shield 7, Tower Shield 11, Iron Helm 5, Thick Bark 9, Battle Standard 2 per adjacent fire.
- **Levels and merging:** two identical items at the same level merge automatically into the next level (max 3). Each level doubles the item's numbers and value; cooldown, size and tags stay the same. Merges chain, and a full board can still accept an item that merges.
- **On-tile info:** cooldown tab (bottom left), level pips (bottom right), stat badges on hover or when selected.

> **⚠ NEEDS WORK:**
> - **Art:** items are two-letter placeholders (e.g. "IS" for Iron Sword). Need real icons.
> - **Balance:** merging was added after balancing; level 3 is 4× base and is untested across full runs. Max level 3 is a guess.
> - **Enemy levels:** enemies only ever use level-1 items, so late acts may be too easy for merged builds.
> - **Data:** items live in C# code, not editable assets (ScriptableObjects), which makes tuning slow for non-programmers.

## 7. Run structure

Each act has 8 steps:

| Step | Choices |
|---|---|
| 1–2 | Fight or fight |
| 3 | Rest, shop or fight |
| 4 | Fight or fight |
| 5 | Shop (always, with healer); reaches either elite |
| 6 | Elite or elite |
| 7 | Rest (always) |
| 8 | Boss |

Enemy HP and grid fill follow the same curve as the earlier 7-step act: the merchant and elites count as step 5, the rest site and boss as step 7, so the extra rest step doesn't make fights tougher.

- **New encounters (2026-12-18):** Act 2 normals Charcoal Burner (fire: two Fire Staffs with Ember Gems, Fire Bomb, Soul Lantern), Herbalist (healing: Mending Ring, Tree Saps, Holy Water, Blood Blade), Vampire Bats (fangs, tusk, two Vampire Teeth), Mounted Bandit (Horse charging a Spear and Oaken Club, two Iron Bands); Act 3 normals Siege Crew (Ballista beside a Battle Standard, Buckler and shields, Metal Polish) and Swordmaster (two Scabbards, Iron Sword, Greataxe, Berserker Axe). All handcrafted at their act's width only.
- **Adventures:** only **The Forest** so far (acts: Forest Edge, Deep Woods, Heartwood). Every run opens with one easy fight, picked at random from Wolf, Poacher, Wild Boar and Old Tree (the Act 1 fights the starting kit wins with the most HP to spare; Giant Spider and Outlaw cost about half your HP that early); the Old Tree is an Act 1 fight and the Tree Ent is the Act 1 boss.
- **Enemies:** 27 Forest enemies (18 normal, 6 elite, 3 bosses), each with a theme and a loot pool. Enemy HP is (30 + 5 per step of the run) × tier (normal 1, elite 1.3, boss 1.5), rising steadily through all three acts (normal fights start Act 2 at 65 and Act 3 at 100; the Act 3 boss has 195 before items). Enemies start every fight at full HP, including +Max HP items such as Amulet of Vigor and Heartwood; the encounter card shows that full HP. How full their grid is also scales with act and step. Their gear is shown before you fight.
- **After a win:** gain gold (3 / 5 / 7 by tier, +1 per act), then pick 1 of 2 loot items (enemy drops shown) or pass for nothing. Take puts it on the grid first (the bench if the grid is full), or drag it to a spot on the grid or bench. No healing after a win unless you buy Field Medic (+5% Max HP per level).
- **Rest:** heal 30% Max HP.
- **Shop:** 5 items (fixed for the visit; no rerolls), heal 40% for a fee. Prices rise each act. Items sell for half their value, at any time between fights: select an item and use the Sell button under the bench (or in its details).
- **Run ends** on death or after the act 3 boss.

> **⚠ NEEDS WORK:** the map is a fixed template with 2–3 choices per step. Consider branching paths, events, or more node types so routes feel different.

## 7b. Skill tree (per run)

Every win gives XP: 1 per fight, 2 per elite, 3 per boss. XP is spent during the run on a skill tree that resets every run (button on the character panel). A skill can be learned once every skill with an arrow into it is owned. Some have an unlock condition checked only when first learned. Many have tiers; each tier costs the same. Cost per tier rises with distance from the start (More HP): 1, 2 or 3 XP. The tree lives in Data/SkillTree.asset and is edited with GridBattle › Skill Tree Editor.

| Skill | Effect per tier | Needs |
|---|---|---|
| More HP | +10 / 20 / 30 Max HP | start |
| Bonus Shield Gain | Shield items +1 / 2 / 3 shield | More HP |
| Natural Damage | Natural weapons +1 / 2 / 3 damage | More HP |
| Duelist | exactly one Blade: +50 / 75 / 100% damage | Bonus Shield Gain |
| Shields Charge Weapons | a Shield item firing charges adjacent weapons 0.5 / 1 s | Duelist |
| Keen Edge | Blades +10 / 20 / 30% crit | Bonus Shield Gain |
| Thorns | 2 / 4 damage to an enemy that hits you while you have shield | Bonus Shield Gain and Natural Damage |
| More Resources | +10 / 20% material drop chance | Natural Damage |
| +1 XP From Fights | +1 XP per win | More Resources |
| Bonus Blade Damage | Blades +1 / 2 / 3 damage | Keen Edge |
| Heal Between Fights | heal 5 / 10% Max HP after each win | Keen Edge |
| Overrun | every weapon +1 / 2 damage per Natural item (unlock: own 3 Natural weapons) | Keen Edge |
| Shield Wall | Shield items next to another Shield item +50 / 75 / 100% shield (unlock: own 3 Shield items) | Thorns |
| Serrated | Blades apply 1 / 2 Bleed when they fire | Overrun and Thorns |
| Martial Law | with no Natural or Magic items, each non-weapon that fires charges a random weapon 1 s | Heal Between Fights |
| Call of the Wild | Natural weapons deal extra damage equal to the enemy's Bleed | Heal Between Fights and Overrun |
| Dancing Blades | a Blade firing hastes adjacent Blades 0.5 s (unlock: own 2 Blades at level 2+) | Martial Law |

## 8. Meta progression (Camp)

Renown earned per run: 1 per fight, +2 per elite, +5 per boss, +15 for winning the run.

**Crafting materials** (Wood, Metal, Leather, Gems) drop from some fights and are kept between runs, win or lose. What an enemy drops is shown before the fight:
- **Wood:** trees, druids and archers.
- **Metal:** armed people and brutes with forged weapons.
- **Leather:** furred and hided beasts (wolves, boar, bear, werewolf).
- **Nothing:** spiders, witches, wisps and other spellcasters.
- Drops are a chance, higher in later acts and tougher fights. A drop is 1 of the enemy's material for a normal fight, 2 for an elite, 3 for a boss. The fight preview shows what can drop and the chance.

| Chance | Act 1 | Act 2 | Act 3 |
|---|---|---|---|
| Normal fight | 35% | 50% | 65% |
| Elite | 70% | 85% | 100% |
| Boss | 100% | 100% | 100% |
| **Gem** from a boss | 50% | 75% | 100% |
| **Gem** from an elite | – | 10% | 20% |

**Landing screen:** the backpack (left, 6×6) holds every owned item; the Forest panel sits in the middle with the starting grid below it; the right column has a big Forge button and the details of the selected item. Returning to camp after a run opens it fresh: nothing selected, forge closed. Hovering an item previews its details; clicking the selected item keeps it selected. Drag items between the backpack and the starting grid (any items that fit, anywhere). The Forge button opens the forge menu over the middle column (the button becomes Close forge), with three tabs: Craft (every item not yet crafted, listed by category: Weapons, Shields, Armour, Trinkets, Potions, cheapest first; press Craft to make one and it goes into the backpack), Upgrade (owned weapons, their next level and cost) and Renown (the permanent upgrades). Items marked * also stay out of shops and loot until crafted.

**Crafting list is empty for now (2026-12-18):** starting items were stripped back to the Iron Sword and Buckler. Items crafted before that no longer appear (the save still lists them), materials spent on them aren't refunded, and nothing is held out of shops and loot any more. The crafting code stays for the sword and shield upgrade trees.

Any owned weapon can be upgraded so runs start with it at Level 2 (2 Wood, 2 Metal, 1 Leather + 5 Renown), then Level 3 (3 Wood, 3 Metal, 2 Leather, 1 Gem + 12 Renown).

Renown buys the upgrades above and pays part of each weapon upgrade. Renown upgrades (cost per level): Vigor +10 Max HP (7, 15, 20, 30, 40), Coin Purse +4 starting gold (5, 12, 18), Pack Mule +1 bench column (12, 30), Field Medic +5% heal after each win (9, 25), Bounty Hunter +1 gold per win (7, 20, 30), Broad Shoulders 4×3 starting grid (117).

> **⚠ NEEDS WORK:** meta is thin and runs out quickly. No long-term goals (achievements, ascension or difficulty levels, new heroes).

## 9. UI and platform

- Screens: landing screen (backpack, adventure and starting grid, forge menu, item details, reset progress with a confirm step), board (map, shop, item details), loot popup, battle replay with end-of-fight recap, run summary.
- Layout switches between landscape (side panel) and portrait (stacked); respects phone safe areas (notches).
- Saves automatically (PlayerPrefs); quitting mid-fight keeps the result.

> **⚠ NEEDS WORK:**
> - **No tutorial or onboarding.** New players get one hint line.
> - **Touch:** stat badges rely on hover or selection; drag-and-drop not yet tested on a real device.
> - **No settings screen** (sound, speed default, reset progress).
> - **No builds made yet** for iOS or Android.

## 10. Art and audio

> **⚠ NEEDS WORK (entire section):** no art direction yet. Visuals are a flat dark theme with coloured placeholder tiles. No sound effects or music. Decide the setting and tone (current names suggest grounded low fantasy).

## 11. Open questions

> **⚠ NEEDS WORK:**
> - Final name (Grid Battle is a working title).
> - Business model (premium, free with ads, or something else).
> - Target run length and session length on mobile.
> - Whether merging should also be possible by hand (drag onto twin) only, rather than automatic.

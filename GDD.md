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
Landing screen (pick gear, spend Renown, choose an adventure) → Run: [ choose node → fight / shop / rest → loot (+ automatic growth) → rearrange ] × 7 per act × 3 acts → Summary → Landing screen
```

## 3. The hero

Only one hero for now: **the Warrior**. Starts with a basic Iron Sword and Buckler on a 3×3 grid, 100 Max HP, 5 gold. Other starting weapons, off-hands and a trinket are bought with Renown on the landing screen.

**Balance rule:** every weapon deals the same damage per second per tile it occupies (⅔). Extra effects (burn, poison, crit, adjacency bonuses) come on top.

**Map:** each node only links to the nearest nodes in the next row, so your choice now limits your next options.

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
- **Sudden death** from 30 s, so fights always end.
- Replay controls: pause, 1×/2×/4× speed, skip.

> **⚠ NEEDS WORK:** combat readability. Floating numbers overlap, and there is no clear cue for *why* something happened (which neighbour buffed what). Needs hit effects, sound, and trigger highlights.

## 6. Items

- **41 items:** 16 common, 16 rare, 7 epic, 2 legendary. Categories: weapon, shield, armour, jewellery, potion.
- **Levels and merging:** two identical items at the same level merge automatically into the next level (max 3). Each level doubles the item's numbers and value; cooldown, size and tags stay the same. Merges chain, and a full board can still accept an item that merges.
- **On-tile info:** cooldown tab (bottom left), level pips (bottom right), stat badges on hover or when selected.

> **⚠ NEEDS WORK:**
> - **Art:** items are two-letter placeholders (e.g. "IS" for Iron Sword). Need real icons.
> - **Balance:** merging was added after balancing; level 3 is 4× base and is untested across full runs. Max level 3 is a guess.
> - **Enemy levels:** enemies only ever use level-1 items, so late acts may be too easy for merged builds.
> - **Data:** items live in C# code, not editable assets (ScriptableObjects), which makes tuning slow for non-programmers.

## 7. Run structure

Each act has 7 steps:

| Step | Choices |
|---|---|
| 1–2 | Fight or fight |
| 3 | Rest, shop or fight |
| 4 | Fight or fight |
| 5 | Elite or elite |
| 6 | Shop (always, with healer) |
| 7 | Boss |

- **Adventures:** only **The Forest** so far (acts: Forest Edge, Deep Woods, Heartwood). Every run opens with a basic Wolf (Wolf Fang + Wolf Tail); the Old Tree is an Act 1 fight and the Tree Ent is the Act 1 boss.
- **Enemies:** 27 Forest enemies (18 normal, 6 elite, 3 bosses), each with a theme and a loot pool. Enemy HP and how full their grid is scale with act and step. Their gear is shown before you fight.
- **After a win:** heal 10% Max HP, gain gold (4 / 7 / 10 by tier, +2 per act), then pick 1 of 3 loot items (enemy drops shown) or skip for +2 gold.
- **Rest:** heal 30% Max HP.
- **Shop:** 5 items, reroll, heal 40% for a fee. Prices rise each act. Items sell for half their value.
- **Run ends** on death or after the act 3 boss.

> **⚠ NEEDS WORK:** the map is a fixed template with 2–3 choices per step. Consider branching paths, events, or more node types so routes feel different.

## 8. Meta progression (Camp)

Renown earned per run: 2 per fight, 4 per elite, 10 per boss, +30 for winning the run.

| Upgrade | Per level | Levels |
|---|---|---|
| Vigor | +10 Max HP | 5 |
| Coin Purse | +4 starting gold | 3 |
| Pack Mule | +1 bench column | 2 |
| Field Medic | +5% heal after each win | 2 |
| Bounty Hunter | +1 gold per win | 3 |
| Broad Shoulders | start with a 4×3 grid | 1 |

Seven items start locked and are unlocked with Renown (10–30 each).

> **⚠ NEEDS WORK:** meta is thin and runs out quickly. No long-term goals (achievements, ascension or difficulty levels, new heroes).

## 9. UI and platform

- Screens: landing screen (gear, adventures, upgrades), board (map, shop, item details), loot popup, battle replay with end-of-fight recap, run summary.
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

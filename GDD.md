# Grid Battle: Game Design Document (light)

**Status:** unfinished prototype. Sections marked **⚠ NEEDS WORK** are missing, placeholder or untested.
**Engine:** Unity 6 (6000.3), UI Toolkit. **Targets:** mobile first (portrait), desktop also supported.

---

## 1. Pitch

A short roguelike auto-battler. You arrange weapons, shields and trinkets on a small grid; fights play out on their own. Between fights you pick a path, take loot, shop, and merge duplicate items into stronger ones. A run is one act, Dante's Inferno (the dark wood and the nine circles), and takes about 10–15 minutes; later acts are where the power keeps scaling. Between runs the XP you earned raises your Camp Level, which unlocks loadout talents.

**Pillars**
1. **The grid is the build.** Where an item sits matters: many items buff or trigger their neighbours.
2. **Decide, then watch.** All choices happen between fights; combat is a readable replay.
3. **Short runs, steady growth.** Every run pays out something for the next one.

## 2. Core loop

```
Landing screen (pick gear, upgrade weapons, choose an adventure) → Run: [ choose node → fight / shop / rest → loot (+ automatic growth) → rearrange ] × 14 steps down through the Inferno → Summary → Landing screen
```

## 3. The hero

Only one hero for now: **the Pilgrim** (Dante). Starts with a Pilgrim's Staff, a Pilgrim's Buckler and Virgil's Laurel on a 3×3 grid, 100 Max HP, 5 gold. These are the only starting items for now.

**Balance rule:** none yet for the Inferno set (2026-12-21). The old Forest rule (equal damage per second per tile, Buckler-rate shields) was dropped with the Forest items; a balance pass comes once the enemies have been played. The numbers follow the web prototype.

**Map:** each node only links to the nearest nodes in the next row, so your choice now limits your next options. The layout is a fixed template of 14 rows (section 7); only the enemies vary per run.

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
- **Bleed:** works like poison (stack count as damage every 3 s, ignores shield, doesn't wear off), but each time the bleeding fighter heals, 15% of their Bleed (rounded up) is removed. Cleanse doesn't remove it. Wolf Fang, Boar Tusk and Bear Claw apply 1 Bleed per hit.
- **Charge:** an item takes at most one charge every 0.2 s; extra charges queue. Charge beyond what's needed to fire is lost, but charges still in the queue count towards the next activation.
- **Sudden death** from 30 s, so fights always end. Its damage hits shield first, then HP (since 2026-12-19).
- Replay controls: pause and 1×/2× speed. When the fight ends, Continue leaves the replay.

> **⚠ NEEDS WORK:** combat readability. Floating numbers overlap, and there is no clear cue for *why* something happened (which neighbour buffed what). Needs hit effects, sound, and trigger highlights.

## 6. Items

- **58 items (2026-12-21, the Inferno set):** 24 common, 25 rare, 7 epic, 2 legendary. Every Forest item is gone; the Inferno set follows the web prototype item for item.
- **Tags:** four parent categories, each with sub-tags that imply it: **Physical** (Ranged, Blunt, Slashing, Piercing), **Elemental** (Fire, Ice, Lightning, Nature, Sulphur), **Divine** (Holy, Demonic, Pure) and **Defensive** (Shield, Armour). An item lists any tags it likes, more than one parent included (Sulphurous Sledge is Elemental, Physical, Blunt and Sulphur; Desert Sands is Divine, Demonic and Ice). A sub-tag counts as its parent everywhere tags are checked: a Holy laurel is Divine for the Pilgrim's Staff, a Centurion Helm is Defensive for the Lion's Fang. An item's tile colour comes from its first parent (Physical, Elemental, Divine, Defensive in that order).
- **"Weapon"** is no longer a tag: an item is a weapon when it deals damage to the enemy on its own (`ItemDef.DealsDamage`). Skills and talents that spoke of Blades, Natural weapons, Magic and Armor now mean Slashing weapons, Nature weapons, Elemental items and Armour.
- **Where items come from.** The **player's drop table** (Data/DropTable.asset, edited with GridBattle › Drop Table) is what general loot slots and the merchant draw from in act 1. It is cut into bands of circles, each with its own rarity weights and item list: The Dark Wood, Limbo & Lust (0–2, 80% common / 20% rare, 12 items), Gluttony to Wrath (3–5, 60/40, 17), The City of Dis (6–7, 40/50/10 epic, 21) and Malebolge & Cocytus (8–9, 25/55/20, 27). It holds **basic gear only** (33 items in all): plain weapons, shields, armour and the circles' hazards. The starting kit stops dropping inside Dis and the dark wood's spoils stop in Malebolge. **Signature gear** (14 named items: the three beasts' parts, Charon's Oar, Minos' Tail, Cerberus Collar, Plutus' Hoard, Fury's Lash, Minotaur Horn, Chiron's Longbow, Harpy Talons, Capaneus' Blade, Malebranche Hook, Barbariccia's Trumpet) is never in the table: it drops only from the enemies that carry it, through the enemy-gear chance per loot slot (25% normal, 40% elite, 50% boss). `MinCircle` (0 = the dark wood, 9 = Cocytus) is the item's own unlock, used to build that table and shown in the editor. `Exclusive` items never roll from the table: **Signature** gear as above, **Elite** and **Boss** gear sits only on boards of that tier and drops when you beat them (Medusa's Gaze, Geryon's Sting, Giant's Cudgel, Nimrod's Horn; Breath of Lucifer, Crown of Three Faces); an **Event** reward is always offered after a given enemy (the Messenger's Wand after Phlegyas, at the gate of Dis); **Teaser** items are a glimpse of later acts (Lucia's Light, Beatrice's Veil, Ray of the Empyrean) that can replace a general loot slot from circle 6 down (8% after a normal fight, 25% after an elite). `ShopCircle` marks a merchant special sold only there (the Light of the Noble Castle in Limbo).
- **New mechanics:** **Pierce** (damage that ignores Shield: Minotaur Horn, Messenger's Wand, Ray of the Empyrean); **Shatter** (remove up to N enemy Shield before the blow: Giant's Cudgel); **On enemy fire** (Desert Sands freezes each enemy item for 0.5s as it fires); **uses per battle** on a cooldown item (Pitch of Malebolge fires twice, then stops charging); self-damage and self-poison on Demonic items (Fury's Lash, Bolgia Falchion, Barbariccia's Trumpet).
- **Fire against shield:** Burn ticks take 2 shield per point of Burn. Direct hits from fire items are normal damage.
- **Consumables:** supported (an item marked consumable is used up when it fires), but no Inferno item is consumable yet.
- **Shapes:** 1×1, 1×2, 1×3, 2×2 and 2×3 (width × height). No 2-wide Slashing weapon exists yet, so the Wide Blade talent can't turn on.
- **Levels and merging:** two identical items at the same level merge automatically into the next level (max 3). Each level doubles the item's numbers and value; cooldown, size, tags and gating stay the same.
- **On-tile info:** cooldown tab (bottom left), level pips (bottom right), stat badges on hover or when selected.

> **⚠ NEEDS WORK:**
> - **Art:** items are two-letter placeholders. Need real icons.
> - **Balance:** untouched since the port. The bot with the starting kit dies around Greed or Wrath on most seeds; the Hoarder's Boulder (30 damage) and Plutus' Hoard are the first wall.
> - **Enemy levels:** enemies only ever use level-1 items.

## 7. Run structure

One act, the Inferno: 14 rows from the dark wood down to Judecca.

| Row | Circle | Choices | Notes |
|---|---|---|---|
| 1 | 0 · The Dark Wood | Fight or fight | two of the three beasts (Leopard, Lion, She-Wolf) |
| 2 | 1 · Acheron & Limbo | Fight or fight | Charon, Virtuous Pagan |
| 3 | 1 · Limbo · The Noble Castle | Merchant | stock leans Physical and Defensive; always sells the Light of the Noble Castle |
| 4 | 2 · Lust | Fight | Minos |
| 5 | 3 · Gluttony | Fight | Cerberus |
| 6 | 4 · Greed | Fight, merchant or rest | Plutus; stock leans Blunt and Defensive |
| 7 | 5 · Wrath | Fight | Phlegyas; the Messenger's Wand is always offered after |
| 8 | 6 · Heresy | Elite or fight | The Furies (elite), Heretic; **the grid grows** after this row (the gate of Dis) |
| 9 | 7 · Violence | Fight or fight | Minotaur, Centaur of Phlegethon, Harpy, Capaneus (4 wide) |
| 10 | 7 · The Abyss | Elite | Geryon (4 wide); **the grid grows** after |
| 11 | 8 · Fraud | Fight or fight | Malebranche, Thief (5 wide) |
| 12 | 9 · Treachery | Elite or fight | Ephialtes the Giant (elite), Traitor of Cocytus (5 wide) |
| 13 | 9 · The Frozen Lake | Merchant | stock leans Ice and Defensive |
| 14 | 9 · Judecca | Boss | Lucifer (5 wide) |

- **Enemy grids are fixed by the map, not by the player:** circles 0–6 are fought 3 wide, circle 7 at 4, circles 8–9 at 5, always with the handcrafted loadout. Every enemy is handcrafted at its circle's width.
- **Adventures:** only **The Inferno** so far. The map picks each row's enemies from that circle's roster by tier, never repeating within a row and preferring enemies not yet met.
- **Enemies:** 21 (15 normal, 5 elite, Lucifer), each with a theme, a loot pool and (for Phlegyas) an event reward. Enemy HP is (30 + 5 per row) × tier (normal 1, elite 1.3, boss 1.5): 30 in the dark wood, 85 for the Furies, 143 for Lucifer before items. Enemies start every fight at full HP, including +Max HP items. Their gear is shown before you fight.
- **After a win:** heal 10% of Max HP and gain gold (4 / 7 / 10 by tier), then pick 1 of 3 loot items or pass for nothing. Each slot is the enemy's own gear (25% normal, 40% elite, 50% boss; a boss always offers at least one piece) or an item from the drop table's band for the current circle, with that band's rarity weights (80/20 common/rare in the wood, 25/55/20 common/rare/epic in Cocytus). Event rewards fill the first slot; deep in Hell the last general slot may become a Divine teaser. Loot cards say "A gift from the Messenger of Heaven" or "A glimpse of what lies beyond".
- **Rest:** heal 30% Max HP.
- **Shop:** 5 items (fixed for the visit; no rerolls): the circle's specials first, then items from the drop table's band, half of them biased towards the merchant's tags. Heal 40% for a fee. Items sell for half their value at any time between fights.
- **Run ends** on death or when Lucifer falls.

> **⚠ NEEDS WORK:** the map is a fixed template with 1–3 choices per row. Events (Dante meets someone) would suit the setting better than rests.

## 7b. Skill tree (per run)

Every win gives XP: 1 per fight, 2 per elite, 3 per boss. XP is spent during the run on a skill tree that resets every run (button on the character panel, or the XP chip in the phone top bar). When a skill can be learned, the button glows, the portrait gets a + badge and the reward screen says so. There are two starting points, More HP and Quick Draw (Bows). A skill can be learned once every skill with an arrow into it is owned. Some have an item requirement (own 3 Shield or Armour items, ...), checked only when first learned. A skill with an item requirement is also an **entry point**: once you own the items you can learn it without the skills above it, and from there the tree opens back up, since a skill can also be learned when a skill it points into is owned. Many have tiers; each tier costs the same. Cost per tier rises with distance from the nearest start: 1, 2 or 3 XP; the Deadeye keystone costs 3. The tree lives in Data/SkillTree.asset and is edited with GridBattle › Skill Tree Editor.

| Skill | Effect per tier | Needs |
|---|---|---|
| More HP | +10 / 20 / 30 Max HP | start |
| Bonus Shield Gain | Shield and Armor items +1 / 2 / 3 shield | More HP |
| Natural Damage | Natural weapons +1 / 2 / 3 damage | More HP |
| Duelist | exactly one Blade: +50 / 75 / 100% damage | Bonus Shield Gain |
| Shields Charge Weapons | a Shield item firing charges adjacent weapons 0.5 / 1 s | Duelist |
| Keen Edge | Blades +10 / 20 / 30% crit | Bonus Shield Gain |
| Thorns | 2 / 4 damage to an enemy that hits you while you have shield | Bonus Shield Gain and Natural Damage |
| +1 XP From Fights | +1 XP per win | Natural Damage |
| Bonus Blade Damage | Blades +1 / 2 / 3 damage | Keen Edge |
| Heal Between Fights | heal 5 / 10% Max HP after each win | Keen Edge |
| Overrun | every weapon +1 / 2 damage per Natural item (unlock: own 3 Natural weapons) | Keen Edge |
| Shield Wall | Shield and Armor items next to another Shield or Armor item +50 / 75 / 100% shield (unlock: own 3 Shield or Armor items) | Thorns |
| Serrated | Blades apply 1 / 2 Bleed when they fire | Overrun and Thorns |
| Martial Law | with no Natural or Magic items, each non-weapon that fires charges a random weapon 1 s | Heal Between Fights |
| Call of the Wild | Natural weapons deal extra damage equal to the enemy's Bleed | Heal Between Fights and Overrun |
| Dancing Blades | a Blade firing hastes adjacent Blades 0.5 s (unlock: own 2 Blades at level 2+) | Martial Law |
| Quick Draw | Ranged weapons charge +10 / 20 / 30% faster (unlock: own a Ranged weapon) | start |
| Eagle Eye | Ranged weapons +10 / 20 / 30% crit | Quick Draw |
| Heavy Draw | Ranged weapons +1 / 2 / 3 damage | Quick Draw |
| Pinning Shot | a Ranged crit slows a random enemy item 1 / 2 s | Eagle Eye |
| Volley | a Ranged weapon firing charges adjacent Ranged weapons 0.5 / 1 s (unlock: own 2 Ranged weapons) | Heavy Draw |
| Steady Aim | exactly one Ranged weapon: it charges +25 / 50% faster | Heavy Draw |
| Deadeye (keystone) | Ranged crits deal 3× instead of 2× | Pinning Shot |
| Covering Fire | a Ranged weapon firing gives 1 / 2 shield | Volley and Shields Charge Weapons |

## 8. Meta progression (Camp)

Every run starts from the same base: 100 Max HP, 5 gold, a 4-wide bench and a 3×3 grid. **Materials, crafting, weapon levels and the sword and buckler upgrade trees were removed on 2026-12-19** (design note 20; the old version is tagged `gear-trees` in git). Old saves keep their layout and stats; everything from the old system is discarded.

**Camp Level** comes from lifetime XP: every XP point earned in a run counts once the run ends, win or lose, spent or not. Level 2 at 15 XP, Level 3 at 40 XP. A run uses the Camp Level it started with.

**Loadout talents:** each Camp Level unlocks a column of free, passive talents. A talent only works while your grid meets its condition (and its parent's), checked whenever the grid changes and at the start of every battle, on all items. Swapping items switches talents on and off. All active talents stack. "Blade" means any Slashing weapon; weapon types for Variety are Ranged, Slashing, Piercing, Blunt, then Elemental, Divine or Other for weapons with no Physical sub-tag.

| Line | Level 1 | Level 2 | Level 3 |
|---|---|---|---|
| Shield | **Has a Shield:** Shield items +1 shield | **No Weapons** (after Has a Shield): +2 | **Three Shields** (3+ Shield items, after No Weapons): +3 |
| Sword and Board | — | **Sword and Board** (only weapon a Blade, only Defensive item a Shield; after Has a Shield and Has a Blade): Shield items also deal 2 damage when they fire, Blades +2 damage | — |
| Blade | **Has a Blade:** Blades +1 damage | **Paired Blades** (2 Blades touching): Blades apply 1 Bleed when they fire | **Blade Wall** (3 Blades touching): +2 more Bleed |
| Lone Blade | — | **Lone Blade** (only weapon a Blade, no Defensive item; after Has a Blade): Blades +2 damage | **Wide Blade** (a Blade 2+ tiles wide, after Lone Blade): Blades +3 damage |
| Variety | **Versatile** (2 weapon types): all Weapons +1 damage | **Arsenal** (3 types touching): +2 | **Armoury** (4 types touching): +3 |

**Where they show:** the camp's **Talents** button (right column, shows your Camp Level) opens the chart in place of the adventure panel: levels as columns, locked columns greyed with the XP they need, each card lit green or red for your starting grid; click one for details. A Camp Level bar with XP progress sits above the backpack. During a run, unlocked talents are small gold circles in the bottom row of the character panel, with a green (active) or red (inactive) dot; hovering shows what it needs and why it's off.

**Landing screen:** the backpack (left, 6×6) holds every owned item; the Inferno panel sits in the middle with the starting grid below it; the right column has the Talents button and the details of the selected item. Returning to camp after a run opens it fresh: nothing selected, talents closed. Hovering an item previews its details; clicking the selected item keeps it selected. Drag items between the backpack and the starting grid.

> **⚠ NEEDS WORK:** meta is thin and runs out quickly. No long-term goals (achievements, ascension or difficulty levels, new heroes).

## 9. UI and platform

- Screens: landing screen (Camp Level bar, backpack, adventure and starting grid, talents chart, item details, reset progress with a confirm step), board (map, shop, item details), loot popup, battle replay with end-of-fight recap, run summary.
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

# Grid Battle: Game Design Document (light)

**Status:** unfinished prototype. Sections marked **⚠ NEEDS WORK** are missing, placeholder or untested.
**Engine:** Unity 6 (6000.3), UI Toolkit. **Targets:** mobile first (portrait), desktop also supported.

---

## 1. Pitch

A short roguelike auto-battler. You arrange weapons, shields and trinkets on a small grid; fights play out on their own. Between fights you pick a path, take loot, shop, and merge duplicate items into stronger ones. A run is one act, Dante's Inferno (the dark wood and the nine circles), and takes about 10–15 minutes; later acts are where the power keeps scaling. There is no meta progression for now: every run starts the same, and your grid's tags switch on synergy bonuses.

**Pillars**
1. **The grid is the build.** Where an item sits matters: many items buff or trigger their neighbours.
2. **Decide, then watch.** All choices happen between fights; combat is a readable replay.
3. **Short runs, steady growth.** Every run pays out something for the next one.

## 2. Core loop

```
Landing screen (pick gear, upgrade weapons, choose an adventure) → Run: [ choose node → fight / shop / rest → loot (+ automatic growth) → rearrange ] × 16 steps down through the Inferno → Summary → Landing screen
```

## 3. The hero

Only one hero for now: **the Pilgrim** (Dante). Starts with a Pilgrim's Staff, a Pilgrim's Buckler and Rags (heal 4 every 7 s) on a 3×3 grid (Virgil's Laurel left the starting kit on 2026-12-22; it still drops as loot), 100 Max HP, 5 gold. These are the only starting items for now.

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
- **Battle scene (note 24):** fights play on a 3D stage of primitive models (laid out in Game.unity as "Battle Stage": camera and fighter spots are scene objects), the player on the left beside their grid (UI), enemies on the right. Enemy grids are hidden during the fight but work as usual: their hits, Block and heals show on the models, and the player's Freeze/Slow on a hidden enemy item tints that enemy and tags it "Frozen"/"Slowed".
- **Group encounters:** some fights have several enemies (Wolf Pack, Harpy Flock). Each has its own grid; they share one HP pool, the sum of theirs. Map and defeated previews show each enemy's gear separately.

> **⚠ NEEDS WORK:** combat readability. Floating numbers overlap, and there is no clear cue for *why* something happened (which neighbour buffed what). Needs hit effects, sound, and trigger highlights.

## 6. Items

- **58 items (2026-12-21, the Inferno set):** 24 common, 25 rare, 7 epic, 2 legendary. Every Forest item is gone; the Inferno set follows the web prototype item for item.
- **Tags (2026-12-21, design note 23):** 16 tags: Elemental, Nature, Fire, Ice, Lightning, Sulphur, Defensive, Shield, Armour, Physical, Ranged, Piercing, Blunt, Slashing, Holy and Demonic. Divine and Pure were removed (the two Pure items are now Holy). **An item has exactly the tags it lists; nothing is implied**: a Lightning dagger is not Elemental unless it says so. Tile colours still group tags into families (Physical, Elemental, Divine for Holy/Demonic, Defensive), but families are never used by rules.
- **"Weapon"** is no longer a tag: an item is a weapon when it deals damage to the enemy on its own (`ItemDef.DealsDamage`). Synergies say "weapon" for these; "melee weapon" is a non-Ranged weapon with Physical, Blunt, Slashing or Piercing, and a Physical hit is one from an item with Physical, Ranged, Blunt, Slashing or Piercing (Elemental hits likewise).
- **Where items come from.** The **player's drop table** (Data/DropTable.asset, edited with GridBattle › Drop Table) is what general loot slots and the merchant draw from in act 1. It is cut into bands of circles, each with its own rarity weights and item list: The Dark Wood, Limbo & Lust (0–2, 80% common / 20% rare, 12 items), Gluttony to Wrath (3–5, 60/40, 17), The City of Dis (6–7, 40/50/10 epic, 21) and Malebolge & Cocytus (8–9, 25/55/20, 27). It holds **basic gear only** (33 items in all): plain weapons, shields, armour and the circles' hazards. The starting kit stops dropping inside Dis and the dark wood's spoils stop in Malebolge. **Signature gear** (14 named items: the three beasts' parts, Charon's Oar, Minos' Tail, Cerberus Collar, Plutus' Hoard, Fury's Lash, Minotaur Horn, Chiron's Longbow, Harpy Talons, Capaneus' Blade, Malebranche Hook, Barbariccia's Trumpet) is never in the table: it drops only from the enemies that carry it, through the enemy-gear chance per loot slot (25% normal, 40% elite, 50% boss). `MinCircle` (0 = the dark wood, 9 = Cocytus) is the item's own unlock, used to build that table and shown in the editor. `Exclusive` items never roll from the table: **Signature** gear as above, **Elite** and **Boss** gear sits only on boards of that tier and drops when you beat them (Medusa's Gaze, Geryon's Sting, Giant's Cudgel, Nimrod's Horn; Breath of Lucifer, Crown of Three Faces); an **Event** reward is always offered after a given enemy (the Messenger's Wand after Phlegyas, at the gate of Dis); **Teaser** items are a glimpse of later acts (Lucia's Light, Beatrice's Veil, Ray of the Empyrean) that can replace a general loot slot from circle 6 down (8% after a normal fight, 25% after an elite). `ShopCircle` marks a merchant special sold only there (the Light of the Noble Castle in Limbo).
- **Block** is what Shield and Armour items produce (the resource was called Shield until 2026-12-21; internally it is still `Shield`). Heals no longer reduce Bleed by default (only with Elemental 2).
- **New mechanics:** **Pierce** (damage that ignores Block: Minotaur Horn, Messenger's Wand, Ray of the Empyrean); **Shatter** (remove up to N enemy Block before the blow: Giant's Cudgel); **On enemy fire** (Desert Sands freezes each enemy item for 0.5s as it fires); **uses per battle** on a cooldown item (Pitch of Malebolge fires twice, then stops charging); self-damage and self-poison on Demonic items (Fury's Lash, Bolgia Falchion, Barbariccia's Trumpet).
- **Fire against Block:** Burn ticks take 2 Block per point of Burn. Direct hits from fire items are normal damage.
- **Consumables:** supported (an item marked consumable is used up when it fires), but no Inferno item is consumable yet.
- **Shapes:** 1×1, 1×2, 1×3, 2×2 and 2×3 (width × height). 
- **Levels and merging:** two identical items at the same level merge automatically into the next level (max 3). Each level doubles the item's numbers and value; cooldown, size, tags and gating stay the same.
- **On-tile info:** cooldown tab (bottom left), level pips (bottom right), stat badges on hover or when selected.

> **⚠ NEEDS WORK:**
> - **Art:** items are two-letter placeholders. Need real icons.
> - **Balance:** untouched since the port. The bot with the starting kit dies around Greed or Wrath on most seeds; the Hoarder's Boulder (30 damage) and Plutus' Hoard are the first wall.
> - **Enemy levels:** enemies only ever use level-1 items.

## 7. Run structure

One act, the Inferno: 16 rows from the dark wood down to Judecca (two early fight rows added on 2026-12-22).

| Row | Circle | Choices | Notes |
|---|---|---|---|
| 1 | 0 · The Dark Wood | Fight or fight | two of the three beasts (Leopard, Lion, She-Wolf) |
| 2 | 0 · The Dark Wood · The Three Beasts | Fight or fight | the beasts again (only three at circle 0, so one repeats) |
| 3 | 1 · Acheron & Limbo | Fight or fight | Charon, Virtuous Pagan |
| 4 | 1 · Limbo · The Shades | Fight | Charon or the Virtuous Pagan again |
| 5 | 1 · Limbo · The Noble Castle | Merchant | stock leans Physical and Defensive; always sells the Light of the Noble Castle |
| 6 | 2 · Lust | Fight | Minos or the Wolf Pack (two She-Wolves sharing a fixed 75 HP) |
| 7 | 3 · Gluttony | Fight | Cerberus |
| 8 | 4 · Greed | Fight, merchant or rest | Plutus; stock leans Blunt and Defensive |
| 9 | 5 · Wrath | Fight | Phlegyas; the Messenger's Wand is always offered after |
| 10 | 6 · Heresy | Elite or fight | The Furies (elite), Heretic; **the grid grows** after this row (the gate of Dis) |
| 11 | 7 · Violence | Fight or fight | Minotaur, Centaur of Phlegethon, Harpy, Capaneus (4 wide) |
| 12 | 7 · The Abyss | Elite | Geryon (4 wide); **the grid grows** after |
| 13 | 8 · Fraud | Fight or fight | Malebranche, Thief (5 wide) |
| 14 | 9 · Treachery | Elite or fight | Ephialtes the Giant (elite), Traitor of Cocytus (5 wide) |
| 15 | 9 · The Frozen Lake | Merchant | stock leans Ice and Defensive |
| 16 | 9 · Judecca | Boss | Lucifer (5 wide) |

- **Enemy grids are fixed by the map, not by the player:** circles 0–6 are fought 3 wide, circle 7 at 4, circles 8–9 at 5, always with the handcrafted loadout. Every enemy is handcrafted at its circle's width.
- **Adventures:** only **The Inferno** so far. The map picks each row's enemies from that circle's roster by tier, never repeating within a row and preferring enemies not yet met.
- **Encounter HP:** each encounter can have a fixed HP (Encounter Editor; 0 = scales with the map). A group's own HP replaces its members' sum.
- **Enemies:** 21 (15 normal, 5 elite, Lucifer), each with a theme, a loot pool and (for Phlegyas) an event reward. Enemy HP is 30, +5 per row for the first 6 rows (the Dark Wood to Lust), +15 per row after, × tier (normal 1, elite 1.3, boss 1.5): 30 in the dark wood, 55 at Lust, 137 for the Furies, 293 for Lucifer before items (was +5 per row everywhere until 2026-12-22). Map enemies deal 20% more damage (rounded, before crits and Armour). Enemies start every fight at full HP, including +Max HP items. Their gear is shown before you fight.
- **After a win:** heal 10% of Max HP and gain gold (4 / 7 / 10 by tier), then pick 1 of 3 loot items or pass for nothing. Each slot is the enemy's own gear (25% normal, 40% elite, 50% boss; a boss always offers at least one piece) or an item from the drop table's band for the current circle, with that band's rarity weights (80/20 common/rare in the wood, 25/55/20 common/rare/epic in Cocytus). Event rewards fill the first slot; deep in Hell the last general slot may become a Divine teaser. Loot cards say "A gift from the Messenger of Heaven" or "A glimpse of what lies beyond".
- **Rest:** heal 30% Max HP.
- **Shop:** 5 items (fixed for the visit; no rerolls): the circle's specials first, then items from the drop table's band, half of them biased towards the merchant's tags. Heal 40% for a fee. Items sell for half their value at any time between fights.
- **Run ends** on death or when Lucifer falls.

> **⚠ NEEDS WORK:** the map is a fixed template with 1–3 choices per row. Events (Dante meets someone) would suit the setting better than rests.

## 7b. Tag synergies (design note 23)

Replaced the run skill tree and XP on 2026-12-21. Bonuses switch on while your grid holds enough items with a tag; each item counts once for each tag it lists (nothing implied). Higher bonuses in a row add to the lower ones. They're checked whenever the grid changes and at the start of every battle. Player only; enemies get none for now.

| Tag | Items | Bonus |
|---|---|---|
| Elemental | 2 | Healing reduces your Bleed. |
| Elemental | 4 | Healing reduces your Poison. |
| Elemental | 6 | Your Burn, Poison, Slow and Freeze are applied twice. |
| Nature | 2 | Each time a Nature item triggers, heal 2. |
| Nature | 4 | Each time an enemy weapon fires, that enemy gets 1 Poison. |
| Fire | 2 | Freeze on your items lasts half as long. |
| Fire | 4 | Fire items apply +2 Burn. |
| Ice | 2 | Gain 2 Block each time you Freeze an enemy item. |
| Ice | 4 | When your Block breaks, Freeze a random enemy item for 1s. |
| Lightning | 2 | Lightning items charge 15% faster. |
| Lightning | 4 | All your items charge 10% faster (Lightning items too). |
| Sulphur | 3 | Demonic weapons ignore Holy resistance. (No effect yet: there are no resistances.) |
| Sulphur | 5 | When a Sulphur item triggers, adjacent Demonic weapons fire too. |
| Defensive | 2 | Each time a melee weapon fires, gain 1 Block. |
| Defensive | 6 | Shield items count as Armour items for triggers, and Armour items as Shield items. |
| Shield | 2 | Start each battle with 3 Block for each Shield item. |
| Shield | 4 | When your Block stops an enemy hit, deal the blocked damage back. |
| Armour | 2 | Take 2 less damage from Physical hits. |
| Armour | 4 | Take 2 less damage from Elemental hits. |
| Physical | 2 | Physical items get +10% crit chance. |
| Physical | 4 | Physical items get another +10% crit chance (+20% in all). |
| Ranged | 2 | Ranged weapons get +20% crit chance. |
| Ranged | 5 | Physical weapons fire twice. |
| Piercing | 2 | Half of Piercing damage ignores Block. |
| Piercing | 5 | Half of Physical damage ignores Block. |
| Blunt | 2 | Blunt weapons deal +1 damage per second of Slow on enemy items. |
| Blunt | 5 | Physical crits Slow a random enemy item for 1s. |
| Slashing | 2 | Slashing weapons apply 1 Bleed. |
| Slashing | 5 | Physical weapons deal +1 damage per 2 enemy Bleed. |
| Holy | 2 | Each time a Holy item triggers, Freeze a random enemy item for 0.5s. |
| Demonic | 4 | Demonic items deal double damage. |

**Where they show:** during a run, active synergies are round squares (tag code and count, e.g. Sl2) in the character panel; hovering shows details. The **Synergies** button there (and the top-bar chip on phones) opens the chart: tags as rows with your count, counts 1–6 as columns, reached cards outlined green. In camp the **Synergies** button opens the same chart counted on your starting grid. Item details show each tag with your grid's count.

## 8. Meta progression (Camp)

**None for now (2026-12-21, design note 23).** Every run starts from the same base: 100 Max HP, 5 gold, a 4-wide bench and a 3×3 grid. Camp Level, lifetime XP and loadout talents were removed (and before them, on 2026-12-19, materials, crafting, weapon levels and the upgrade trees; tagged `gear-trees` in git). The profile keeps only stats and where the free kit sits; old saves keep their layout and stats.

**Landing screen:** the backpack (left, 6×6) holds every owned item; the Inferno panel sits in the middle with the starting grid below it; the right column has the Synergies button and the details of the selected item. Returning to camp after a run opens it fresh. Hovering an item previews its details; clicking the selected item keeps it selected. Drag items between the backpack and the starting grid.

> **⚠ NEEDS WORK:** meta is thin and runs out quickly. No long-term goals (achievements, ascension or difficulty levels, new heroes).

## 9. UI and platform

- Screens: landing screen (backpack, adventure and starting grid, synergy chart, item details, reset progress with a confirm step), board (map, shop, item details), loot popup, battle replay with end-of-fight recap, run summary.
- PC only (landscape, mouse). The portrait/phone layout was removed with note 24.
- Saves automatically (PlayerPrefs); quitting mid-fight keeps the result.

> **⚠ NEEDS WORK:**
> - **No tutorial or onboarding.** New players get one hint line.
> - **No settings screen** (sound, speed default, reset progress).

## 10. Art and audio

> **⚠ NEEDS WORK (entire section):** no art direction yet. Visuals are a flat dark theme with coloured placeholder tiles. No sound effects or music. Decide the setting and tone (current names suggest grounded low fantasy).

## 11. Open questions

> **⚠ NEEDS WORK:**
> - Final name (Grid Battle is a working title).
> - Business model (premium, free with ads, or something else).
> - Target run length and session length on mobile.
> - Whether merging should also be possible by hand (drag onto twin) only, rather than automatic.

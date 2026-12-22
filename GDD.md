# Grid Battle: Game Design Document (light)

**Status:** unfinished prototype. Sections marked **⚠ NEEDS WORK** are missing, placeholder or untested.
**Engine:** Unity 6 (6000.3), UI Toolkit. **Targets:** mobile first (portrait), desktop also supported.

---

## 1. Pitch

A short roguelike auto-battler. You arrange weapons, shields and trinkets on a small grid; fights play out on their own. Between fights you pick a path, take loot, shop, and merge duplicate items into stronger ones. A run is one act, Dante's Inferno (the dark wood and the nine circles), and takes about 20–30 minutes (estimated); beating it opens Act 2, the same descent about twice as hard. Fights give XP for a talent tree that lasts the run, and every run earns Renown to spend on permanent unlocks at camp.

**Pillars**
1. **The grid is the build.** Where an item sits matters: many items buff or trigger their neighbours.
2. **Decide, then watch.** All choices happen between fights; combat is a readable replay.
3. **Short runs, steady growth.** Every run pays out something for the next one.

## 2. Core loop

```
Landing screen (pick gear, upgrade weapons, choose an adventure) → Run: [ choose node → fight / shop / rest → loot (+ automatic growth) → rearrange ] × 32 steps down through the Inferno → Summary → Landing screen
```

## 3. The hero

Only one hero for now: **the Pilgrim** (Dante). Starts a run with exactly one weapon and one shield or trinket, chosen at camp from what they own: Pilgrim's Staff, Pilgrim's Buckler and Rags at first, more through unlocks. 3×3 grid (up to three more cells can be unlocked), 120 Max HP, 5 gold.

**Balance rule:** none yet for the Inferno set (2026-12-21). The old Forest rule (equal damage per second per tile, Buckler-rate shields) was dropped with the Forest items; a balance pass comes once the enemies have been played. The numbers follow the web prototype.

**Map:** each node only links to the nearest nodes in the next row, so your choice now limits your next options. The layout is a fixed template of 14 rows (section 7); only the enemies vary per run.

> **⚠ NEEDS WORK:** a single hero gives little run-to-run variety. The web prototype had five kits (cut for scope). Decide whether heroes return, and what makes each one play differently beyond its starting items.

## 4. Board

- **Character grid:** starts 3×3, grows to at most 7×3 (2 columns during the act, plus tiles from camp grid slots and Extra Tile talents). Only items here fight.
- **Bench:** 4×3 storage, inactive in combat. Camp unlocks add a row and a column (up to 5×4).
- Items are rectangles (1×1 up to 2×3). Drag to move; dropping onto a single item of the right size swaps them.
- **Growth:** winning at the Gate of Dis and beating Geryon each add a column on the right automatically (animated), which also grants +20 Max HP. A run that wins ends at least 5 wide.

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
- **"Weapon"** is no longer a tag: an item is a weapon when it deals damage to the enemy on its own (`ItemDef.DealsDamage`). Talents say "weapon" for these; "melee weapon" is a non-Ranged weapon with Physical, Blunt, Slashing or Piercing, and a Physical hit is one from an item with Physical, Ranged, Blunt, Slashing or Piercing (Elemental hits likewise).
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

One act, the Inferno: 32 rows from the dark wood down to Judecca (16 until 2026-12-22, design note 29).

| Row | Circle | Choices | Notes |
|---|---|---|---|
| 1 | 0 · The Dark Wood | Fight or fight | two of Leopard, Lion, She-Wolf, Wild Boar, Poacher, Lost Pilgrim |
| 2 | 0 · The Three Beasts | Fight or fight | two more of them |
| 3 | 0 · The Barred Hill | Fight or fight | two more of them |
| 4 | 1 · Acheron & Limbo | Fight or fight | Charon, Virtuous Pagan, Hornets, Hector, Penthesilea |
| 5 | 1 · The Shades | Fight |  |
| 6 | 1 · The Noble Castle | Merchant | Physical and Defensive stock; always sells the Light of the Noble Castle |
| 7 | 1 · The Edge of the Storm | Fight or fight |  |
| 8 | 2 · Lust | Fight | Minos, Cleopatra or the Wolf Pack (fixed 75 HP) |
| 9 | 2 · The Black Wind | Fight or fight |  |
| 10 | 3 · Gluttony | Fight | Cerberus or Ciacco |
| 11 | 3 · The Foul Rain | Fight |  |
| 12 | 4 · Greed | Fight, merchant or rest | Plutus or the Spendthrift; Blunt and Defensive stock |
| 13 | 4 · The Great Weights | Fight |  |
| 14 | 5 · Wrath | Fight | Phlegyas (always offers the Messenger's Wand) or Filippo Argenti |
| 15 | 5 · The Styx | Fight |  |
| 16 | 6 · Heresy | Elite or fight | The Furies or Medusa (elites); Heretic, Farinata, Demon of the Gate |
| 17 | 6 · The Open Tombs | Fight, merchant or rest | Fire and Physical stock |
| 18 | 6 · The Gate of Dis | Elite or fight | **the grid grows** after |
| 19 | 7 · Violence | Fight or fight | Minotaur, Centaur, Harpy, Capaneus, Harpy Flock, Pier della Vigna, Usurer (4 wide) |
| 20 | 7 · The Wood of Thorns | Fight or fight |  |
| 21 | 7 · The Burning Sand | Fight or fight |  |
| 22 | 7 · The Cliff's Edge | Merchant | Piercing and Ranged stock |
| 23 | 7 · The Abyss | Elite | Geryon; **the grid grows** after |
| 24 | 8 · Fraud | Fight or fight | Malebranche, Thief, Hypocrite, Ulysses, Bertran, Alchemist (5 wide) |
| 25 | 8 · The Evil Ditches | Fight or fight |  |
| 26 | 8 · The Broken Bridge | Merchant | Nature and Fire stock |
| 27 | 8 · The Well of Giants | Fight or fight |  |
| 28 | 9 · Treachery | Elite or fight | Ephialtes or Nimrod (elites); Traitor, Ugolino, Bocca (5 wide) |
| 29 | 9 · Antenora | Fight |  |
| 30 | 9 · Ptolomea | Elite or fight |  |
| 31 | 9 · The Frozen Lake | Merchant | Ice and Defensive stock |
| 32 | 9 · Judecca | Boss | Lucifer (5 wide) |

- **Enemy grids are fixed by the map, not by the player:** circles 0–6 are fought 3 wide, circle 7 at 4, circles 8–9 at 5, always with the handcrafted loadout. Every enemy is handcrafted at its circle's width.
- **Adventures:** only **The Inferno** so far. The map picks each row's enemies from that circle's roster by tier, never repeating within a row and preferring enemies not yet met; every circle has enough that none repeats within a run (design note 32). Paths link nearby nodes, and between rows of two you can always change lanes.
- **Encounter HP:** each encounter can have a fixed HP (Encounter Editor; 0 = scales with the map). A group's own HP replaces its members' sum.
- **Enemies:** 43 (37 normal, 5 elite, Lucifer) and 2 groups, each with a theme, a loot pool and (for Phlegyas) an event reward. Enemy HP is 20, +7 per row for the first 6 rows (the Dark Wood and Limbo), +15 per row after, with that growth × 1.15 (design note 31), × tier (normal 1, elite 1.3, boss 1.5): 20 in the dark wood, 86 at Lust, 291 for the Furies, 750 for Lucifer before items (was +5 per row everywhere until 2026-12-22). Map enemies deal 20% more damage (rounded, before crits and Armour). Enemies start every fight at full HP, including +Max HP items. Their gear is shown before you fight.
- **After a win:** heal 10% of Max HP and gain gold (4 / 7 / 10 by tier) and XP (1 / 2 / 3), then pick 1 of 3 loot items or pass for nothing. Each slot is the enemy's own gear (25% normal, 40% elite, 50% boss; a boss always offers at least one piece; prize weapons drop 40% as often as other gear) or an item from the drop table's band for the current circle, with that band's rarity weights (80/20 common/rare in the wood, 25/55/20 common/rare/epic in Cocytus). Event rewards fill the first slot; deep in Hell the last general slot may become a Divine teaser. Loot cards say "A gift from the Messenger of Heaven" or "A glimpse of what lies beyond".
- **Rest:** heal 30% Max HP.
- **Shop:** 5 items (fixed for the visit; no rerolls): the circle's specials first, then items from the drop table's band, half of them biased towards the merchant's tags. Heal 40% for a fee. Items sell for half their value at any time between fights.
- **Run ends** on death or when Lucifer falls.

> **⚠ NEEDS WORK:** the map is a fixed template with 1–3 choices per row. Events (Dante meets someone) would suit the setting better than rests.

## 7b. Talents (design note 27)

Learned during a run with XP from fights, from a tree opened in the character panel. **More HP** opens three branches: **bows** (Ranged weapons), **blades** (Slashing weapons) and **shields** (Defensive items). Each branch has nine talents: two are rolled from three options at the start of the run, and small bonuses for all weapons, HP, healing or one more grid tile sit between the main ones. A talent can be learned when it's linked to one you own; the rolled ones also link to the branches above and below. Talents that work against each other (Steady Aim and Volley) never appear together. Costs rise from 1 XP near the start to 4 for the last talent. A whole branch costs 22 XP and a full run gives about 32. Talents reset when the run ends. The full list is in design notes 27, 28 and 30.

**Where they show:** learned talents are round squares in the character panel, dimmed when your grid gives them nothing to do; hovering shows details. The button below them lights up when you can afford one.

**Prize weapons:** every 1×2 weapon and the 2×3 Giant's Cudgel. Rare or better, only found on enemies (or as an event reward or unlock), each with an effect that rewards a grid full of its type.

## 8. Meta progression (Camp)

**Renown and unlocks (design note 27).** A run pays 1 Renown per fight won, 1 more per elite and 5 for beating Lucifer, won or lost; Act 2 pays double. Every unlock costs 10 and can be bought in any order: three grid slots, a chance of bonus XP, a bench row, a bench column, three reward rerolls (refilled at rest sites; design note 33), four starting weapons, five starting shields and trinkets, and eight powerful items that then turn up as rewards and at merchants.

**Act 2** (The Inferno, Again) appears at camp after beating Lucifer once. Same map, with enemy HP and damage rising from +5% at the first step to +75% at the last.

**Landing screen:** the backpack (left, 6×6) holds every owned item; the Inferno card (and Act 2's once it's earned) sits in the middle with the starting grid below them; the right column has the Unlocks button, your Renown and the details of the selected item. Returning to camp after a run opens it fresh. Hovering an item previews its details; clicking the selected item keeps it selected. Drag items between the backpack and the starting grid; drops that would break the one weapon, one other item rule are refused.

> **⚠ NEEDS WORK:** unlocks run out after about 260 Renown and there is one harder act. No achievements or new heroes yet.

## 9. UI and platform

- Screens: landing screen (backpack, adventure and starting grid, unlocks, item details, reset progress with a confirm step), board (map, shop, item details), loot popup, battle replay with end-of-fight recap, run summary.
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

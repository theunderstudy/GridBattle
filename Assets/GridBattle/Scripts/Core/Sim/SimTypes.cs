// Core data types for the deterministic combat simulation.
// Nothing in GridBattle.Core may reference UnityEngine (enforced by the asmdef).
using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>
    /// Item tags (design note 23). An item has exactly the tags it lists: nothing is implied, so a Fire item is only
    /// Elemental if it also lists Elemental. Values are explicit because data assets store tags by number; Divine (11)
    /// and Pure (14) were removed. New tags take new numbers.
    /// </summary>
    public enum Tag
    {
        Physical = 0, Ranged = 1, Blunt = 2, Slashing = 3, Piercing = 4,
        Elemental = 5, Fire = 6, Ice = 7, Lightning = 8, Nature = 9, Sulphur = 10,
        Holy = 12, Demonic = 13,
        Defensive = 15, Shield = 16, Armour = 17,
    }

    /// <summary>Tag lookups, colour families and what counts as a weapon.</summary>
    public static class TagRules
    {
        /// <summary>Every tag, in chart order (also the order tags are listed in).</summary>
        public static readonly Tag[] All =
        {
            Tag.Elemental, Tag.Nature, Tag.Fire, Tag.Ice, Tag.Lightning, Tag.Sulphur,
            Tag.Defensive, Tag.Shield, Tag.Armour,
            Tag.Physical, Tag.Ranged, Tag.Piercing, Tag.Blunt, Tag.Slashing,
            Tag.Holy, Tag.Demonic,
        };

        public static bool IsValid(Tag t) => Array.IndexOf(All, t) >= 0;

        /// <summary>True if the tags list <paramref name="tag"/> itself. Nothing is implied.</summary>
        public static bool HasTag(IEnumerable<Tag> tags, Tag tag) => tags != null && tags.Contains(tag);

        /// <summary>
        /// Colour family for tiles and chart rows only (not a tag, and never used by rules): Physical, Elemental,
        /// Defensive, or Divine for Holy and Demonic.
        /// </summary>
        public static string Family(Tag t)
        {
            switch (t)
            {
                case Tag.Elemental: case Tag.Fire: case Tag.Ice: case Tag.Lightning: case Tag.Nature: case Tag.Sulphur: return "Elemental";
                case Tag.Holy: case Tag.Demonic: return "Divine";
                case Tag.Defensive: case Tag.Shield: case Tag.Armour: return "Defensive";
                default: return "Physical";
            }
        }

        /// <summary>Hits from items with Physical, Ranged, Blunt, Slashing or Piercing are Physical hits.</summary>
        public static bool IsPhysicalHit(ItemDef d) =>
            d.HasTag(Tag.Physical) || d.HasTag(Tag.Ranged) || d.HasTag(Tag.Blunt) || d.HasTag(Tag.Slashing) || d.HasTag(Tag.Piercing);

        /// <summary>Hits from items with Elemental, Fire, Ice, Lightning, Nature or Sulphur are Elemental hits.</summary>
        public static bool IsElementalHit(ItemDef d) =>
            d.HasTag(Tag.Elemental) || d.HasTag(Tag.Fire) || d.HasTag(Tag.Ice) || d.HasTag(Tag.Lightning) || d.HasTag(Tag.Nature) || d.HasTag(Tag.Sulphur);

        /// <summary>Items that can hurt the enemy on their own (what "weapon" used to mean).</summary>
        public static bool DealsDamage(ItemDef d) =>
            d.Effects != null && d.Effects.Any(e => e.Trigger != Trigger.Passive && e.Action.Type == ActionType.Damage &&
                                                   (e.Target == Target.Default || e.Target == Target.Enemy));
    }

    public enum Rarity { Common, Rare, Epic, Legendary }

    /// <summary>Where an item comes from when it isn't in the general table. Stored by number in assets.</summary>
    public enum Exclusivity
    {
        /// <summary>The player's drop table and the merchant (gated by MinCircle).</summary>
        None,
        /// <summary>Only on elite boards: drops when you beat them.</summary>
        Elite,
        /// <summary>Only on boss boards.</summary>
        Boss,
        /// <summary>An event reward (an enemy's ExtraLoot), never rolled.</summary>
        Event,
        /// <summary>A glimpse of later acts: the rare teaser slot deep in Hell.</summary>
        Teaser,
        /// <summary>Named gear that only drops from the enemies that carry it; never in the player's drop table.</summary>
        Signature,
    }

    /// <summary>When an effect happens.</summary>
    public enum Trigger
    {
        OnFire,          // the item's charge bar filled
        OnBattleStart,   // once at t=0
        OnAdjacentFire,  // an orthogonally adjacent friendly item fired
        OnLowHP,         // owner's HP fell below Threshold (re-arms when HP rises above it)
        Passive,         // static modifier computed once at battle start
        OnAllyTrigger,   // another friendly item with Trigger Tag (or Trigger Tag 2) triggered: fired, battle start, neighbour fired, low HP
        OnEnemyFire,     // an enemy item fired (Target.TriggerItem is that item)
    }

    /// <summary>Who/what an effect applies to. Default = pick by action type. TriggerItem = the enemy item that just fired (OnEnemyFire).</summary>
    public enum Target { Default, Enemy, Self, ThisItem, Adjacent, AllOwn, EnemyRandomItem, TriggerItem }

    public enum ActionType
    {
        // active actions (resolved when triggered)
        Damage, Shield, Heal, Burn, Poison, Haste, Slow, Freeze, Charge, Cleanse,
        // passive modifiers (only valid with Trigger.Passive)
        BonusDamage, ChargeSpeed, Crit, MaxHp, GrantOnFire,
        // added later (kept at the end so saved assets keep their numbers): active
        Bleed,
        /// <summary>Heal Amount for each Bleed stack on the enemy.</summary>
        HealPerBleed,
        /// <summary>Passive: + Amount damage to the targets, which loses 1 each time they fire.</summary>
        FadingBonusDamage,
        /// <summary>Remove up to Amount of the target's Shield.</summary>
        Shatter,
    }

    /// <summary>One action. Amount for damage/shield/heal/burn/poison/bleed/shatter/bonusDamage/maxHp, Ms for
    /// haste/slow/freeze/charge, Pct for chargeSpeed/crit; GrantOnFire carries a nested action.</summary>
    public sealed class GameAction
    {
        public ActionType Type;
        public int Amount;
        public int Ms;
        public int Pct;
        /// <summary>Damage only: ignores Shield.</summary>
        public bool Pierce;
        public GameAction Granted;
        public Target GrantedTarget;

        public static GameAction Damage(int n) => new GameAction { Type = ActionType.Damage, Amount = n };
        /// <summary>Damage that ignores Shield.</summary>
        public static GameAction PierceDamage(int n) => new GameAction { Type = ActionType.Damage, Amount = n, Pierce = true };
        public static GameAction Shatter(int n) => new GameAction { Type = ActionType.Shatter, Amount = n };
        public static GameAction Shield(int n) => new GameAction { Type = ActionType.Shield, Amount = n };
        public static GameAction Heal(int n) => new GameAction { Type = ActionType.Heal, Amount = n };
        public static GameAction Burn(int n) => new GameAction { Type = ActionType.Burn, Amount = n };
        public static GameAction Poison(int n) => new GameAction { Type = ActionType.Poison, Amount = n };
        public static GameAction Bleed(int n) => new GameAction { Type = ActionType.Bleed, Amount = n };
        public static GameAction HealPerBleed(int n) => new GameAction { Type = ActionType.HealPerBleed, Amount = n };
        public static GameAction FadingBonusDamage(int n) => new GameAction { Type = ActionType.FadingBonusDamage, Amount = n };
        public static GameAction Haste(int ms) => new GameAction { Type = ActionType.Haste, Ms = ms };
        public static GameAction Slow(int ms) => new GameAction { Type = ActionType.Slow, Ms = ms };
        public static GameAction Freeze(int ms) => new GameAction { Type = ActionType.Freeze, Ms = ms };
        public static GameAction Charge(int ms) => new GameAction { Type = ActionType.Charge, Ms = ms };
        public static GameAction Cleanse() => new GameAction { Type = ActionType.Cleanse };
        public static GameAction BonusDamage(int n) => new GameAction { Type = ActionType.BonusDamage, Amount = n };
        public static GameAction ChargeSpeed(int pct) => new GameAction { Type = ActionType.ChargeSpeed, Pct = pct };
        public static GameAction Crit(int pct) => new GameAction { Type = ActionType.Crit, Pct = pct };
        public static GameAction MaxHp(int n) => new GameAction { Type = ActionType.MaxHp, Amount = n };
        public static GameAction GrantOnFire(GameAction a, Target t) =>
            new GameAction { Type = ActionType.GrantOnFire, Granted = a, GrantedTarget = t };

        public bool IsPassiveOnly => (Type >= ActionType.BonusDamage && Type <= ActionType.GrantOnFire) || Type == ActionType.FadingBonusDamage;
        public bool IsItemAction =>
            Type == ActionType.Haste || Type == ActionType.Slow || Type == ActionType.Freeze || Type == ActionType.Charge;
    }

    public sealed class Effect
    {
        public Trigger Trigger;
        public GameAction Action;
        public Target Target = Target.Default;
        /// <summary>Restrict item targets to items carrying this tag (parents implied).</summary>
        public Tag? TargetTag;
        /// <summary>Also require this tag on item targets.</summary>
        public Tag? TargetTag2;
        /// <summary>Condition: source item must be adjacent to an item with this tag.</summary>
        public Tag? AdjacentTag;
        /// <summary>Leave out item targets carrying this tag.</summary>
        public Tag? ExcludeTag;
        /// <summary>OnAllyTrigger: the triggering item must have one of these tags.</summary>
        public Tag? TriggerTag, TriggerTag2;
        /// <summary>For OnLowHP: fraction of max HP (0..1).</summary>
        public double Threshold;
        /// <summary>Item targets must deal damage (skills built in code only; not in data assets).</summary>
        public bool OnlyWeapons;
    }

    public sealed class ItemDef
    {
        public string Id;
        public string Name;
        public int W, H;
        public Tag[] Tags;
        public Rarity Rarity;
        /// <summary>Cooldown in ms; 0 = never fires on its own.</summary>
        public int Cooldown;
        public Effect[] Effects;
        /// <summary>Max triggers per battle; 0 = unlimited.</summary>
        public int UsesPerBattle;
        /// <summary>Used up when it fires: removed from the player's grid for the rest of the run.</summary>
        public bool Consumable;
        public int Price;
        /// <summary>Earliest act it appears in the general table and shops.</summary>
        public int MinAct = 1;
        /// <summary>In act 1, the earliest circle (0 = the dark wood, 9 = Cocytus) it appears in the general table and shops.</summary>
        public int MinCircle;
        /// <summary>Where it comes from when it isn't in the general table.</summary>
        public Exclusivity Exclusive;
        /// <summary>Sold by that circle's merchant only (never in loot); -1 = not a merchant special.</summary>
        public int ShopCircle = -1;
        public string Description;

        /// <summary>True if the item lists this tag (nothing is implied).</summary>
        public bool HasTag(Tag t) => TagRules.HasTag(Tags, t);
        /// <summary>Can hurt the enemy on its own.</summary>
        public bool DealsDamage => TagRules.DealsDamage(this);
        public bool IsExclusive => Exclusive != Exclusivity.None;
        /// <summary>
        /// A prize: the 1x2 weapons and anything as big as 2x3. Strong enough to build around, never in the player's
        /// general table, and dropped less often than an enemy's other gear.
        /// </summary>
        public bool IsPrize => W * H >= 6 || (W == 1 && H == 2 && DealsDamage);
    }

    [Serializable]
    public class PlacedItem
    {
        public string defId;
        public int x;
        public int y;
        /// <summary>Merge level; 0 (old saves) and 1 both mean level 1. Use <see cref="Level"/>.</summary>
        public int level;

        public PlacedItem() { }
        public PlacedItem(string defId, int x, int y, int level = 1) { this.defId = defId; this.x = x; this.y = y; this.level = level; }
        public int Level => Math.Max(1, level);
        public PlacedItem Clone() => new PlacedItem(defId, x, y, level);
        public PlacedItem At(int nx, int ny) => new PlacedItem(defId, nx, ny, level);
    }

    [Serializable]
    public class ItemGrid
    {
        public int width;
        public int height;
        public List<PlacedItem> items = new List<PlacedItem>();
        /// <summary>Cells that can't be used (a partly unlocked column), as x * height + y. Usually empty.</summary>
        public List<int> closed = new List<int>();

        public bool IsClosed(int x, int y) => closed != null && closed.Contains(x * height + y);
        public int OpenCells => width * height - (closed?.Count ?? 0);

        public ItemGrid() { }
        public ItemGrid(int width, int height, IEnumerable<PlacedItem> items = null)
        {
            this.width = width;
            this.height = height;
            if (items != null) foreach (var i in items) this.items.Add(i.Clone());
        }
        public ItemGrid Clone() => new ItemGrid(width, height, items) { closed = new List<int>(closed ?? new List<int>()) };
    }

    [Serializable]
    public class FighterBuffs
    {
        /// <summary>+ flat damage on every damage-dealing item's damage actions.</summary>
        public int weaponDamage;
        /// <summary>Shield at battle start.</summary>
        public int startShield;
        /// <summary>+ % charge speed on every item.</summary>
        public int chargeSpeedPct;

        public bool Any => weaponDamage != 0 || startShield != 0 || chargeSpeedPct != 0;
        public FighterBuffs Clone() => new FighterBuffs { weaponDamage = weaponDamage, startShield = startShield, chargeSpeedPct = chargeSpeedPct };
    }

    public sealed class FighterInput
    {
        public string Name;
        /// <summary>Current HP carried into the fight. Clamped to computed max HP.</summary>
        public int Hp;
        /// <summary>Max HP before item modifiers.</summary>
        public int BaseMaxHp;
        /// <summary>Start at full max HP after item bonuses (enemies). The player carries HP between fights instead.</summary>
        public bool StartFull;
        public ItemGrid Grid;
        public FighterBuffs Buffs;
        /// <summary>Ids of the talents this fighter has learned (the player's; null = none).</summary>
        public List<string> Talents;
        /// <summary>+ % on every damage action this fighter's items deal (map enemies get <see cref="Run.EnemyDamagePct"/>).</summary>
        public int DamagePct;
        /// <summary>
        /// The enemies that make up this fighter (one for a single enemy). Their grids sit side by side in Grid with an
        /// empty column between them, so nothing is adjacent across enemies; they share one HP pool. The engine
        /// ignores this; the battle scene uses it to put each item on its enemy's model. Null for the player.
        /// </summary>
        public EnemyMember[] Members;
    }

    /// <summary>Simple primitive model rigs for battle-scene fighters.</summary>
    public enum BodyType { Humanoid, Beast, Brute, Flyer }

    /// <summary>One enemy within a fighter: its name, model and which grid columns are its own.</summary>
    public sealed class EnemyMember
    {
        public string Name;
        public BodyType Body;
        /// <summary>First column of this enemy's grid within the combined grid, and its width.</summary>
        public int X0, Width;
        public bool Owns(PlacedItem p) => p.x >= X0 && p.x < X0 + Width;
    }

    // ---------------- results / events ----------------

    public static class Sides
    {
        public const int Player = 0;
        public const int Enemy = 1;
        public const int Draw = -1;
    }

    public enum DamageKind { Hit, Burn, Poison, SuddenDeath, Bleed, Thorns }

    public enum SimEventType { Fire, Damage, Shield, Heal, DotApplied, ItemStatus, Charge, Cleanse, SuddenDeath, End, BleedReduced, Shatter }

    public enum ItemStatus { Haste, Slow, Freeze }

    /// <summary>Flat event record; which fields matter depends on Type.</summary>
    public sealed class SimEvent
    {
        public int T;
        public SimEventType Type;
        /// <summary>Side receiving the effect (or owning the item for Fire/ItemStatus/Charge).</summary>
        public int Side;
        public int Uid;
        public DamageKind Kind;
        /// <summary>For DotApplied: Burn or Poison.</summary>
        public bool DotIsPoison;
        /// <summary>For DotApplied: Bleed (DotIsPoison is false). For BleedReduced: Amount = stacks removed.</summary>
        public bool DotIsBleed;
        /// <summary>For Damage: the whole hit, Block included (HP lost = Amount − Blocked). For Shatter: shield actually removed.</summary>
        public int Amount;
        /// <summary>For Damage: the part of Amount that Block soaked.</summary>
        public int Blocked;
        public bool Crit;
        public int SourceUid; // 0 = none
        public ItemStatus Status;
        public int Ms;
        public int Burn;
        public int Poison;
        public int Winner;
    }

    public struct ItemSnapshot
    {
        public int Uid;
        public int Progress;
        public int Cooldown;
        public int HasteMs;
        public int SlowMs;
        public int FreezeMs;
        /// <summary>-1 = unlimited.</summary>
        public int UsesLeft;
    }

    public sealed class FighterSnapshot
    {
        public int Hp;
        public int MaxHp;
        public int Shield;
        public int Burn;
        public int Poison;
        public int Bleed;
        public ItemSnapshot[] Items;
    }

    public sealed class Frame
    {
        public int T;
        public FighterSnapshot[] Fighters; // [player, enemy]
    }

    public struct ItemInfo
    {
        public int Side;
        public string DefId;
        /// <summary>Index into that fighter's input grid items.</summary>
        public int Index;
        /// <summary>The definition the battle used, at the item's level.</summary>
        public ItemDef Def;
        public int X, Y;
    }

    public sealed class BattleResult
    {
        /// <summary>0, 1 or Sides.Draw.</summary>
        public int Winner;
        public int DurationMs;
        public List<SimEvent> Events;
        /// <summary>Null unless recorded.</summary>
        public List<Frame> Frames;
        public FighterSnapshot[] Final;
        /// <summary>uid → side/def/position so renderers can map events back to items.</summary>
        public Dictionary<int, ItemInfo> ItemIndex;
    }
}

// Core data types for the deterministic combat simulation.
// Nothing in GridBattle.Core may reference UnityEngine (enforced by the asmdef).
using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>
    /// Item tags (the Inferno set). Four parent categories, each with sub-tags that imply it: Physical (Ranged,
    /// Blunt, Slashing, Piercing), Elemental (Fire, Ice, Lightning, Nature, Sulphur), Divine (Holy, Demonic, Pure)
    /// and Defensive (Shield, Armour). An item lists any tags it likes; <see cref="TagRules.HasTag"/> treats a
    /// sub-tag as carrying its parent. New tags go at the end: data assets store them by number.
    /// </summary>
    public enum Tag
    {
        Physical, Ranged, Blunt, Slashing, Piercing,
        Elemental, Fire, Ice, Lightning, Nature, Sulphur,
        Divine, Holy, Demonic, Pure,
        Defensive, Shield, Armour,
    }

    /// <summary>Which tags imply which parents, and what counts as a weapon.</summary>
    public static class TagRules
    {
        /// <summary>The parent categories, in canonical order.</summary>
        public static readonly Tag[] Parents = { Tag.Physical, Tag.Elemental, Tag.Divine, Tag.Defensive };

        /// <summary>Parent tag implied by a sub-tag; null for a parent tag itself.</summary>
        public static Tag? ParentOf(Tag t)
        {
            switch (t)
            {
                case Tag.Ranged: case Tag.Blunt: case Tag.Slashing: case Tag.Piercing: return Tag.Physical;
                case Tag.Fire: case Tag.Ice: case Tag.Lightning: case Tag.Nature: case Tag.Sulphur: return Tag.Elemental;
                case Tag.Holy: case Tag.Demonic: case Tag.Pure: return Tag.Divine;
                case Tag.Shield: case Tag.Armour: return Tag.Defensive;
                default: return null;
            }
        }

        /// <summary>True if the tags list <paramref name="tag"/>, or list a sub-tag whose parent is it.</summary>
        public static bool HasTag(IEnumerable<Tag> tags, Tag tag)
        {
            if (tags == null) return false;
            foreach (var t in tags)
                if (t == tag || ParentOf(t) == tag) return true;
            return false;
        }

        /// <summary>Parent categories of an item, explicit or implied, in canonical order.</summary>
        public static List<Tag> ParentsOf(IEnumerable<Tag> tags) => Parents.Where(p => HasTag(tags, p)).ToList();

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

        /// <summary>True for the tag itself or any sub-tag that implies it (a Holy item is Divine).</summary>
        public bool HasTag(Tag t) => TagRules.HasTag(Tags, t);
        /// <summary>Can hurt the enemy on its own.</summary>
        public bool DealsDamage => TagRules.DealsDamage(this);
        public bool IsExclusive => Exclusive != Exclusivity.None;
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

        public ItemGrid() { }
        public ItemGrid(int width, int height, IEnumerable<PlacedItem> items = null)
        {
            this.width = width;
            this.height = height;
            if (items != null) foreach (var i in items) this.items.Add(i.Clone());
        }
        public ItemGrid Clone() => new ItemGrid(width, height, items);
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
        /// <summary>Skill tree effects (player only).</summary>
        public FighterSkills Skills;
        /// <summary>Camp Level for loadout talents (player only; 0 = none). Talents are checked against Grid.</summary>
        public int TalentLevel;
    }

    /// <summary>
    /// Skill tree effects that work inside a battle, already resolved to numbers for the owned tiers.
    /// Built by <see cref="Skills.ForBattle"/>. "Weapon" means an item that deals damage; "Blade" a Slashing
    /// weapon; "Natural" a Nature item; "Ranged" a Ranged weapon.
    /// </summary>
    public sealed class FighterSkills
    {
        public int MaxHp;
        /// <summary>+ shield on Shield and Armour items' shield actions.</summary>
        public int ShieldGain;
        /// <summary>+ damage on Nature weapons.</summary>
        public int NaturalDamage;
        /// <summary>+ damage on Slashing weapons.</summary>
        public int BladeDamage;
        /// <summary>Exactly one Slashing weapon: it deals this % more damage.</summary>
        public int DuelistPct;
        /// <summary>+ crit % on Slashing weapons.</summary>
        public int BladeCritPct;
        /// <summary>Damage dealt back to the attacker when hit while you have shield.</summary>
        public int Thorns;
        /// <summary>A Shield item firing charges adjacent weapons by this many ms.</summary>
        public int ShieldChargeMs;
        /// <summary>+ damage on every weapon for each Nature item on the grid.</summary>
        public int OverrunPerNatural;
        /// <summary>Shield/Armour items next to another Shield/Armour item give this % more shield.</summary>
        public int ShieldWallPct;
        /// <summary>Slashing weapons apply this much Bleed when they fire.</summary>
        public int SerratedBleed;
        /// <summary>No Nature or Elemental items: a non-weapon firing charges a random weapon by this many ms.</summary>
        public int MartialLawMs;
        /// <summary>Nature weapons deal extra damage equal to the enemy's Bleed.</summary>
        public bool CallOfTheWild;
        /// <summary>A Slashing weapon firing hastes adjacent Slashing weapons by this many ms.</summary>
        public int DancingBladesMs;
        /// <summary>Ranged weapons: + charge speed %, + crit %, + damage.</summary>
        public int RangedSpeedPct, RangedCritPct, RangedDamage;
        /// <summary>A Ranged crit slows a random enemy item by this many ms.</summary>
        public int PinningSlowMs;
        /// <summary>A Ranged weapon firing charges adjacent Ranged weapons by this many ms.</summary>
        public int VolleyChargeMs;
        /// <summary>Exactly one Ranged weapon: it charges this % faster.</summary>
        public int SteadyAimPct;
        /// <summary>Ranged crits deal triple damage instead of double.</summary>
        public bool Deadeye;
        /// <summary>A Ranged weapon firing gives this much shield.</summary>
        public int CoveringFireShield;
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
        /// <summary>For Shatter: shield actually removed.</summary>
        public int Amount;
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

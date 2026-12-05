// Core data types for the deterministic combat simulation.
// Nothing in GridBattle.Core may reference UnityEngine (enforced by the asmdef).
using System;
using System.Collections.Generic;

namespace GridBattle
{
    public enum Tag { Weapon, Blade, Ranged, Magic, Shield, Jewelry, Potion, Armor }

    public enum Rarity { Common, Rare, Epic, Legendary }

    /// <summary>When an effect happens.</summary>
    public enum Trigger
    {
        OnFire,          // the item's charge bar filled
        OnBattleStart,   // once at t=0
        OnAdjacentFire,  // an orthogonally adjacent friendly item fired
        OnLowHP,         // owner's HP fell below Threshold (re-arms when HP rises above it)
        Passive,         // static modifier computed once at battle start
    }

    /// <summary>Who/what an effect applies to. Default = pick by action type.</summary>
    public enum Target { Default, Enemy, Self, ThisItem, Adjacent, AllOwn, EnemyRandomItem }

    public enum ActionType
    {
        // active actions (resolved when triggered)
        Damage, Shield, Heal, Burn, Poison, Haste, Slow, Freeze, Charge, Cleanse,
        // passive modifiers (only valid with Trigger.Passive)
        BonusDamage, ChargeSpeed, Crit, MaxHp, GrantOnFire,
    }

    /// <summary>One action. Amount for damage/shield/heal/burn/poison/bonusDamage/maxHp, Ms for
    /// haste/slow/freeze/charge, Pct for chargeSpeed/crit; GrantOnFire carries a nested action.</summary>
    public sealed class GameAction
    {
        public ActionType Type;
        public int Amount;
        public int Ms;
        public int Pct;
        public GameAction Granted;
        public Target GrantedTarget;

        public static GameAction Damage(int n) => new GameAction { Type = ActionType.Damage, Amount = n };
        public static GameAction Shield(int n) => new GameAction { Type = ActionType.Shield, Amount = n };
        public static GameAction Heal(int n) => new GameAction { Type = ActionType.Heal, Amount = n };
        public static GameAction Burn(int n) => new GameAction { Type = ActionType.Burn, Amount = n };
        public static GameAction Poison(int n) => new GameAction { Type = ActionType.Poison, Amount = n };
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

        public bool IsPassiveOnly => Type >= ActionType.BonusDamage;
        public bool IsItemAction =>
            Type == ActionType.Haste || Type == ActionType.Slow || Type == ActionType.Freeze || Type == ActionType.Charge;
    }

    public sealed class Effect
    {
        public Trigger Trigger;
        public GameAction Action;
        public Target Target = Target.Default;
        /// <summary>Restrict item targets to items carrying this tag.</summary>
        public Tag? TargetTag;
        /// <summary>Condition: source item must be adjacent to an item with this tag.</summary>
        public Tag? AdjacentTag;
        /// <summary>For OnLowHP: fraction of max HP (0..1).</summary>
        public double Threshold;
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
        public int Price;
        public int MinAct = 1;
        public bool BossOnly;
        public string Description;

        public bool HasTag(Tag t) => Array.IndexOf(Tags, t) >= 0;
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
        /// <summary>+ flat damage on every Weapon's damage actions.</summary>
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
        public ItemGrid Grid;
        public FighterBuffs Buffs;
    }

    // ---------------- results / events ----------------

    public static class Sides
    {
        public const int Player = 0;
        public const int Enemy = 1;
        public const int Draw = -1;
    }

    public enum DamageKind { Hit, Burn, Poison, SuddenDeath }

    public enum SimEventType { Fire, Damage, Shield, Heal, DotApplied, ItemStatus, Charge, Cleanse, SuddenDeath, End }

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

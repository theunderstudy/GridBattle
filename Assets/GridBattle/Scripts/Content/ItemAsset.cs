using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GridBattle.Content
{
    /// <summary>One effect of an item, flattened so Unity can serialize it.</summary>
    [Serializable]
    public class EffectData
    {
        public Trigger trigger = Trigger.OnFire;
        public ActionType action = ActionType.Damage;
        [Tooltip("Damage, Shield, Heal, Burn, Poison, BonusDamage, MaxHp")] public int amount;
        [Tooltip("Haste, Slow, Freeze, Charge (milliseconds)")] public int ms;
        [Tooltip("ChargeSpeed, Crit (percent)")] public int pct;
        public Target target = Target.Default;
        [Tooltip("Only affect items with Target Tag")] public bool filterByTag;
        public Tag targetTag;
        [Tooltip("Also require Target Tag 2 (e.g. Nature + Slashing)")] public bool filterByTag2;
        public Tag targetTag2;
        [Tooltip("Only active when this item is next to an item with Adjacent Tag")] public bool requireAdjacent;
        public Tag adjacentTag;
        [Tooltip("Leave out items with Exclude Tag")] public bool excludeByTag;
        public Tag excludeTag;
        [Tooltip("OnAllyTrigger: the triggering item needs Trigger Tag (or Trigger Tag 2, if set)")] public bool filterTrigger;
        public Tag triggerTag;
        public bool filterTrigger2;
        public Tag triggerTag2;
        [Tooltip("OnLowHP: fraction of max HP (0..1)")] public double threshold;
        [Tooltip("Damage only: ignores Shield")] public bool pierce;

        [Header("GrantOnFire only")]
        public ActionType grantedAction = ActionType.Damage;
        public int grantedAmount, grantedMs, grantedPct;
        public Target grantedTarget = Target.Default;

        public Effect ToEffect() => new Effect
        {
            Trigger = trigger,
            Action = action == ActionType.GrantOnFire
                ? GameAction.GrantOnFire(new GameAction { Type = grantedAction, Amount = grantedAmount, Ms = grantedMs, Pct = grantedPct }, grantedTarget)
                : new GameAction { Type = action, Amount = amount, Ms = ms, Pct = pct, Pierce = pierce },
            Target = target,
            TargetTag = filterByTag ? targetTag : (Tag?)null,
            TargetTag2 = filterByTag2 ? targetTag2 : (Tag?)null,
            AdjacentTag = requireAdjacent ? adjacentTag : (Tag?)null,
            ExcludeTag = excludeByTag ? excludeTag : (Tag?)null,
            TriggerTag = filterTrigger ? triggerTag : (Tag?)null,
            TriggerTag2 = filterTrigger2 ? triggerTag2 : (Tag?)null,
            Threshold = threshold,
        };

        public static EffectData From(Effect e)
        {
            var d = new EffectData
            {
                trigger = e.Trigger, action = e.Action.Type, amount = e.Action.Amount, ms = e.Action.Ms, pct = e.Action.Pct, pierce = e.Action.Pierce,
                target = e.Target, filterByTag = e.TargetTag.HasValue, targetTag = e.TargetTag ?? default,
                filterByTag2 = e.TargetTag2.HasValue, targetTag2 = e.TargetTag2 ?? default,
                requireAdjacent = e.AdjacentTag.HasValue, adjacentTag = e.AdjacentTag ?? default, threshold = e.Threshold,
                excludeByTag = e.ExcludeTag.HasValue, excludeTag = e.ExcludeTag ?? default,
                filterTrigger = e.TriggerTag.HasValue, triggerTag = e.TriggerTag ?? default,
                filterTrigger2 = e.TriggerTag2.HasValue, triggerTag2 = e.TriggerTag2 ?? default,
            };
            if (e.Action.Granted != null)
            {
                var g = e.Action.Granted;
                d.grantedAction = g.Type; d.grantedAmount = g.Amount; d.grantedMs = g.Ms; d.grantedPct = g.Pct;
                d.grantedTarget = e.Action.GrantedTarget;
            }
            return d;
        }
    }

    /// <summary>An item definition as a data asset. Converted to the core <see cref="ItemDef"/> at startup.</summary>
    [CreateAssetMenu(menuName = "GridBattle/Item", fileName = "NewItem")]
    public class ItemAsset : ScriptableObject
    {
        [Tooltip("Stable id used by saves, enemy loadouts and gear slots. Don't rename after shipping.")]
        public string id;
        public string displayName;
        [Min(1)] public int width = 1;
        [Min(1)] public int height = 1;
        public Tag[] tags = { Tag.Physical };
        public Rarity rarity;
        [Tooltip("Milliseconds; 0 = never fires on its own")] [Min(0)] public int cooldownMs;
        [Min(0)] public int price = 3;
        [Tooltip("Earliest act it appears in shops and loot")] [Range(1, 3)] public int minAct = 1;
        [Tooltip("Act 1: earliest circle (0 = the dark wood, 9 = Cocytus) it appears in shops and loot")] [Range(0, 9)] public int minCircle;
        [Tooltip("Where it comes from when it isn't in the general table: elite or boss boards, an event, or the teaser slot")] public Exclusivity exclusive;
        [Tooltip("Sold by that circle's merchant only, never dropped; -1 = not a merchant special")] [Range(-1, 9)] public int shopCircle = -1;
        [Tooltip("Max triggers per battle; 0 = unlimited")] [Min(0)] public int usesPerBattle;
        [Tooltip("Used up when it fires: removed from the player's grid for the rest of the run")] public bool consumable;
        [TextArea(2, 4)] public string description;
        public List<EffectData> effects = new List<EffectData>();

        public ItemDef ToDef() => new ItemDef
        {
            Id = id, Name = displayName, W = width, H = height, Tags = (tags ?? Array.Empty<Tag>()).ToArray(), Rarity = rarity,
            Cooldown = cooldownMs, Price = price, MinAct = minAct, MinCircle = minCircle, Exclusive = exclusive, ShopCircle = shopCircle,
            UsesPerBattle = usesPerBattle, Consumable = consumable,
            Description = description, Effects = effects.Select(e => e.ToEffect()).ToArray(),
        };

        public void CopyFrom(ItemDef d)
        {
            id = d.Id; displayName = d.Name; width = d.W; height = d.H; tags = d.Tags.ToArray(); rarity = d.Rarity;
            cooldownMs = d.Cooldown; price = d.Price; minAct = d.MinAct; minCircle = d.MinCircle; exclusive = d.Exclusive; shopCircle = d.ShopCircle;
            usesPerBattle = d.UsesPerBattle; consumable = d.Consumable;
            description = d.Description; effects = d.Effects.Select(EffectData.From).ToList();
        }
    }
}

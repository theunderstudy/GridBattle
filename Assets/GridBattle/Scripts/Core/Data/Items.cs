using System;
using System.Collections.Generic;
using static GridBattle.GameAction;

namespace GridBattle
{
    /// <summary>Every item in the game. Cooldowns are in milliseconds.
    /// Every item an enemy uses must come from here so its gear can drop as loot.</summary>
    public static class Items
    {
        private static Effect OnFire(GameAction a, Target t = Target.Default, Tag? targetTag = null) =>
            new Effect { Trigger = Trigger.OnFire, Action = a, Target = t, TargetTag = targetTag };
        private static Effect Passive(GameAction a, Target t = Target.Default, Tag? targetTag = null, Tag? ifAdjacentTo = null) =>
            new Effect { Trigger = Trigger.Passive, Action = a, Target = t, TargetTag = targetTag, AdjacentTag = ifAdjacentTo };
        private static Effect BattleStart(GameAction a) => new Effect { Trigger = Trigger.OnBattleStart, Action = a };
        private static Effect AdjacentFire(GameAction a) => new Effect { Trigger = Trigger.OnAdjacentFire, Action = a };
        private static Effect LowHp(double threshold, GameAction a, Target t = Target.Default) =>
            new Effect { Trigger = Trigger.OnLowHP, Threshold = threshold, Action = a, Target = t };

        private static ItemDef Def(string id, string name, int w, int h, Tag[] tags, Rarity rarity, int cooldown,
            int price, string description, params Effect[] effects) => new ItemDef
        {
            Id = id, Name = name, W = w, H = h, Tags = tags, Rarity = rarity, Cooldown = cooldown,
            Price = price, Description = description, Effects = effects,
        };

        private static Tag[] T(params Tag[] t) => t;

        /// <summary>
        /// The items the game is using. Starts as <see cref="Defaults"/>; the game replaces it with the
        /// GameDatabase asset's items at startup (see <see cref="Load"/>). Order matters: shops and loot roll by index.
        /// </summary>
        public static ItemDef[] All { get; private set; }

        /// <summary>Replace the item set (data assets). Clears derived caches.</summary>
        public static void Load(IEnumerable<ItemDef> items)
        {
            All = new List<ItemDef>(items).ToArray();
            ById = BuildIndex();
            ItemLevels.ClearCache();
        }

        /// <summary>Restore the built-in item set below.</summary>
        public static void ResetToDefaults() => Load(Defaults);

        static Items()
        {
            All = Defaults;
            ById = BuildIndex();
        }

        /// <summary>Built-in items: used by tests and as the seed for the data assets.</summary>
        public static readonly ItemDef[] Defaults =
        {
            // ---------------- Weapons ----------------
            Def("iron_sword", "Iron Sword", 1, 3, T(Tag.Weapon, Tag.Blade), Rarity.Common, 4000, 4, "Deal 8 damage.",
                OnFire(Damage(8))),
            Def("spear", "Spear", 1, 3, T(Tag.Weapon), Rarity.Common, 5500, 4, "Deal 11 damage. +4 damage if adjacent to a Shield.",
                OnFire(Damage(11)), Passive(BonusDamage(4), Target.ThisItem, ifAdjacentTo: Tag.Shield)),
            Def("shortbow", "Shortbow", 1, 3, T(Tag.Weapon, Tag.Ranged), Rarity.Common, 3000, 4, "Deal 6 damage. 20% crit chance.",
                OnFire(Damage(6)), Passive(Crit(20), Target.ThisItem)),
            Def("crossbow", "Crossbow", 2, 2, T(Tag.Weapon, Tag.Ranged), Rarity.Rare, 6000, 7, "Deal 16 damage.",
                OnFire(Damage(16))),
            Def("greataxe", "Greataxe", 2, 3, T(Tag.Weapon, Tag.Blade), Rarity.Rare, 8000, 8, "Deal 32 damage.",
                OnFire(Damage(32))),
            Def("dagger", "Dagger", 1, 2, T(Tag.Weapon, Tag.Blade), Rarity.Common, 1500, 3, "Deal 2 damage.",
                OnFire(Damage(2))),
            Def("fire_staff", "Fire Staff", 1, 3, T(Tag.Weapon, Tag.Magic), Rarity.Rare, 5000, 6, "Deal 10 damage and apply 3 Burn.",
                OnFire(Damage(10)), OnFire(Burn(3))),
            Def("venom_blade", "Venom Blade", 1, 3, T(Tag.Weapon, Tag.Blade), Rarity.Rare, 5000, 6, "Deal 10 damage and apply 1 Poison.",
                OnFire(Damage(10)), OnFire(Poison(1))),

            // ---------------- Shields / armor ----------------
            Def("wooden_shield", "Wooden Shield", 1, 2, T(Tag.Shield), Rarity.Common, 5000, 4, "Gain 10 Shield.",
                OnFire(Shield(10))),
            Def("tower_shield", "Tower Shield", 2, 3, T(Tag.Shield), Rarity.Rare, 7000, 7, "Gain 30 Shield.",
                OnFire(Shield(30))),
            Def("buckler", "Buckler", 2, 2, T(Tag.Shield), Rarity.Common, 4000, 4, "Gain 6 Shield. Charge adjacent Weapons by 1s.",
                OnFire(Shield(6)), OnFire(Charge(1000), Target.Adjacent, Tag.Weapon)),
            Def("iron_helm", "Iron Helm", 1, 1, T(Tag.Armor), Rarity.Common, 0, 3, "Start each battle with 15 Shield.",
                BattleStart(Shield(15))),
            Def("battle_standard", "Battle Standard", 1, 2, T(Tag.Armor), Rarity.Rare, 0, 4, "When an adjacent item fires, gain 4 Shield.",
                AdjacentFire(Shield(4))),

            // ---------------- Support ----------------
            Def("ring_of_haste", "Ring of Haste", 1, 1, T(Tag.Jewelry), Rarity.Rare, 5000, 4, "Haste adjacent items for 2s.",
                OnFire(Haste(2000), Target.Adjacent)),
            Def("whetstone", "Whetstone", 1, 1, T(Tag.Jewelry), Rarity.Common, 0, 3, "Adjacent Blades deal +3 damage.",
                Passive(BonusDamage(3), Target.Adjacent, Tag.Blade)),
            Def("quiver", "Quiver", 1, 2, T(Tag.Jewelry), Rarity.Common, 0, 3, "Adjacent Ranged items charge 40% faster.",
                Passive(ChargeSpeed(40), Target.Adjacent, Tag.Ranged)),
            Def("amulet_of_vigor", "Amulet of Vigor", 1, 1, T(Tag.Jewelry), Rarity.Common, 0, 4, "+20 Max HP.",
                Passive(MaxHp(20))),
            Def("frost_ring", "Frost Ring", 1, 1, T(Tag.Jewelry, Tag.Magic), Rarity.Rare, 7000, 4, "Freeze a random enemy item for 2s.",
                OnFire(Freeze(2000), Target.EnemyRandomItem)),
            Def("ember_gem", "Ember Gem", 1, 1, T(Tag.Jewelry, Tag.Magic), Rarity.Rare, 0, 5, "Adjacent Weapons also apply 2 Burn.",
                Passive(GrantOnFire(Burn(2), Target.Enemy), Target.Adjacent, Tag.Weapon)),
            With(Def("healing_potion", "Healing Potion", 1, 1, T(Tag.Potion), Rarity.Common, 0, 3, "Once per battle, when below 40% HP, heal 25.",
                LowHp(0.4, Heal(25))), uses: 1),
            Def("tar_flask", "Tar Flask", 1, 1, T(Tag.Potion), Rarity.Common, 6000, 3, "Slow a random enemy item for 3s.",
                OnFire(Slow(3000), Target.EnemyRandomItem)),

            // ---------------- Act 1 extras ----------------
            Def("blood_blade", "Blood Blade", 1, 3, T(Tag.Weapon, Tag.Blade), Rarity.Rare, 4000, 6, "Deal 8 damage and heal 3.",
                OnFire(Damage(8)), OnFire(Heal(3))),
            Def("throwing_axes", "Throwing Axes", 1, 2, T(Tag.Weapon), Rarity.Common, 3000, 4, "Deal 4 damage.",
                OnFire(Damage(4))),
            Def("lucky_charm", "Lucky Charm", 1, 1, T(Tag.Jewelry), Rarity.Common, 0, 3, "Adjacent Weapons gain 15% crit chance.",
                Passive(Crit(15), Target.Adjacent, Tag.Weapon)),
            Def("spiked_shield", "Spiked Shield", 1, 2, T(Tag.Shield), Rarity.Rare, 5000, 5, "Gain 8 Shield and deal 4 damage.",
                OnFire(Shield(8)), OnFire(Damage(4))),
            Def("holy_water", "Holy Water", 1, 1, T(Tag.Potion), Rarity.Common, 6000, 3, "Remove all Burn and Poison from yourself and heal 4.",
                OnFire(Cleanse()), OnFire(Heal(4))),
            Def("mend_ring", "Mending Ring", 1, 1, T(Tag.Jewelry), Rarity.Rare, 5000, 5, "Heal 6.",
                OnFire(Heal(6))),
            With(Def("war_totem", "War Totem", 1, 2, T(Tag.Armor), Rarity.Rare, 0, 4, "Once per battle, below 50% HP, haste all your items for 5s.",
                LowHp(0.5, Haste(5000), Target.AllOwn)), uses: 1),
            Def("fire_bomb", "Fire Bomb", 1, 1, T(Tag.Potion), Rarity.Common, 0, 3, "At battle start, deal 6 damage and apply 3 Burn.",
                BattleStart(Damage(6)), BattleStart(Burn(3))),

            // ---------------- Forest ----------------
            Def("wolf_fang", "Wolf Fang", 1, 1, T(Tag.Weapon, Tag.Blade), Rarity.Common, 3000, 3, "Deal 2 damage.",
                OnFire(Damage(2))),
            Def("wolf_tail", "Wolf Tail", 1, 2, T(Tag.Jewelry), Rarity.Common, 0, 3, "Adjacent Weapons charge 20% faster.",
                Passive(ChargeSpeed(20), Target.Adjacent, Tag.Weapon)),
            Def("gnarled_branch", "Gnarled Branch", 1, 3, T(Tag.Weapon), Rarity.Common, 5000, 4, "Deal 10 damage.",
                OnFire(Damage(10))),
            Def("thick_bark", "Thick Bark", 1, 2, T(Tag.Armor), Rarity.Common, 0, 3, "Start each battle with 18 Shield.",
                BattleStart(Shield(18))),
            Def("tree_sap", "Tree Sap", 1, 1, T(Tag.Potion), Rarity.Common, 6000, 3, "Heal 5.",
                OnFire(Heal(5))),
            Def("venom_sac", "Venom Sac", 1, 1, T(Tag.Potion), Rarity.Common, 5000, 3, "Apply 1 Poison.",
                OnFire(Poison(1))),
            Def("boar_tusk", "Boar Tusk", 1, 2, T(Tag.Weapon), Rarity.Common, 3000, 4, "Deal 4 damage.",
                OnFire(Damage(4))),
            Def("oaken_club", "Oaken Club", 2, 2, T(Tag.Weapon), Rarity.Rare, 6000, 7, "Deal 16 damage.",
                OnFire(Damage(16))),
            Def("root_snare", "Root Snare", 1, 2, T(Tag.Magic), Rarity.Rare, 6000, 5, "Deal 4 damage and slow a random enemy item for 2s.",
                OnFire(Damage(4)), OnFire(Slow(2000), Target.EnemyRandomItem)),
            Def("heartwood", "Heartwood", 1, 1, T(Tag.Jewelry), Rarity.Rare, 0, 5, "+25 Max HP.",
                Passive(MaxHp(25))),
            With(Def("bear_claw", "Bear Claw", 2, 2, T(Tag.Weapon, Tag.Blade), Rarity.Rare, 4500, 7, "Deal 12 damage.",
                OnFire(Damage(12))), minAct: 2),

            // ---------------- Epics (Act 2+) ----------------
            With(Def("dragonbone_bow", "Dragonbone Bow", 1, 3, T(Tag.Weapon, Tag.Ranged), Rarity.Epic, 4000, 10, "Deal 8 damage. 25% crit chance.",
                OnFire(Damage(8)), Passive(Crit(25), Target.ThisItem)), minAct: 2),
            With(Def("aegis", "Aegis", 2, 2, T(Tag.Shield), Rarity.Epic, 5000, 10, "Gain 18 Shield. Charge adjacent Weapons by 1.5s.",
                OnFire(Shield(18)), OnFire(Charge(1500), Target.Adjacent, Tag.Weapon)), minAct: 2),

            // ---------------- Acts 2–3 ----------------
            With(Def("longbow", "Longbow", 1, 3, T(Tag.Weapon, Tag.Ranged), Rarity.Rare, 5000, 7, "Deal 10 damage. 10% crit chance.",
                OnFire(Damage(10)), Passive(Crit(10), Target.ThisItem)), minAct: 2),
            With(Def("berserker_axe", "Berserker Axe", 1, 3, T(Tag.Weapon, Tag.Blade), Rarity.Epic, 4000, 10, "Deal 8 damage. +6 damage if adjacent to Armor.",
                OnFire(Damage(8)), Passive(BonusDamage(6), Target.ThisItem, ifAdjacentTo: Tag.Armor)), minAct: 2),
            With(Def("thunder_hammer", "Thunder Hammer", 2, 3, T(Tag.Weapon), Rarity.Epic, 7000, 11, "Deal 28 damage and freeze a random enemy item for 1s.",
                OnFire(Damage(28)), OnFire(Freeze(1000), Target.EnemyRandomItem)), minAct: 2),
            With(Def("mirror_shield", "Mirror Shield", 2, 2, T(Tag.Shield), Rarity.Epic, 6000, 9, "Gain 15 Shield and slow a random enemy item for 2s.",
                OnFire(Shield(15)), OnFire(Slow(2000), Target.EnemyRandomItem)), minAct: 2),
            With(Def("soul_lantern", "Soul Lantern", 1, 2, T(Tag.Magic), Rarity.Epic, 6000, 9, "Apply 2 Poison and 2 Burn.",
                OnFire(Poison(2)), OnFire(Burn(2))), minAct: 2),
            Def("poison_vial", "Poison Vial", 1, 1, T(Tag.Potion), Rarity.Rare, 0, 5, "At battle start, apply 2 Poison.",
                BattleStart(Poison(2))),
            With(Def("hourglass", "Hourglass", 1, 1, T(Tag.Jewelry), Rarity.Epic, 8000, 9, "Charge all your items by 1s.",
                OnFire(Charge(1000), Target.AllOwn)), minAct: 2),
            With(Def("phoenix_feather", "Phoenix Feather", 1, 1, T(Tag.Jewelry), Rarity.Legendary, 0, 14, "Once per battle, below 25% HP, heal 45.",
                LowHp(0.25, Heal(45))), minAct: 3, uses: 1),
            With(Def("crown_of_kings", "Crown of Kings", 1, 1, T(Tag.Jewelry), Rarity.Legendary, 0, 15, "All your items charge 12% faster.",
                Passive(ChargeSpeed(12), Target.AllOwn)), minAct: 3),
            With(Def("flail", "Flail", 2, 2, T(Tag.Weapon), Rarity.Rare, 4500, 8, "Deal 12 damage. 15% crit chance.",
                OnFire(Damage(12)), Passive(Crit(15), Target.ThisItem)), minAct: 2),
        };

        private static ItemDef With(ItemDef d, int minAct = 1, int uses = 0)
        {
            d.MinAct = minAct;
            d.UsesPerBattle = uses;
            return d;
        }

        private static Dictionary<string, ItemDef> ById;

        private static Dictionary<string, ItemDef> BuildIndex()
        {
            var d = new Dictionary<string, ItemDef>();
            foreach (var i in All) d[i.Id] = i;
            return d;
        }

        public static ItemDef Get(string id) =>
            id != null && ById.TryGetValue(id, out var d) ? d : throw new ArgumentException($"Unknown item id: {id}");

        public static bool Exists(string id) => id != null && ById.ContainsKey(id);

        /// <summary>The standard lookup, usable as a DefLookup.</summary>
        public static readonly DefLookup Lookup = Get;
    }
}

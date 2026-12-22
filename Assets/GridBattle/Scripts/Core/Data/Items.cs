using System;
using System.Collections.Generic;
using static GridBattle.GameAction;

namespace GridBattle
{
    /// <summary>
    /// Every item in the game: Act 1, the Inferno. Items are grouped by where they first appear: the dark wood
    /// (circle 0), then circles 1–9, then the Divine teasers. Cooldowns are in milliseconds. MinCircle gates the
    /// general table and the merchant; Exclusive items only come from elite / boss boards, events or the teaser
    /// slot. Every item an enemy uses must come from here so its gear can drop as loot.
    /// </summary>
    public static class Items
    {
        private static Effect OnFire(GameAction a, Target t = Target.Default, Tag? targetTag = null) =>
            new Effect { Trigger = Trigger.OnFire, Action = a, Target = t, TargetTag = targetTag };
        private static Effect Passive(GameAction a, Target t = Target.Default, Tag? targetTag = null, Tag? ifAdjacentTo = null, Tag? alsoTag = null) =>
            new Effect { Trigger = Trigger.Passive, Action = a, Target = t, TargetTag = targetTag, TargetTag2 = alsoTag, AdjacentTag = ifAdjacentTo };
        private static Effect BattleStart(GameAction a, Target t = Target.Default) => new Effect { Trigger = Trigger.OnBattleStart, Action = a, Target = t };
        private static Effect AdjacentFire(GameAction a, Target t = Target.Default) => new Effect { Trigger = Trigger.OnAdjacentFire, Action = a, Target = t };
        private static Effect AllyTrigger(GameAction a, Tag tag, Tag? orTag = null, Target t = Target.Default) =>
            new Effect { Trigger = Trigger.OnAllyTrigger, Action = a, Target = t, TriggerTag = tag, TriggerTag2 = orTag };
        private static Effect LowHp(double threshold, GameAction a, Target t = Target.Default) =>
            new Effect { Trigger = Trigger.OnLowHP, Threshold = threshold, Action = a, Target = t };
        private static Effect EnemyFire(GameAction a, Target t = Target.TriggerItem) => new Effect { Trigger = Trigger.OnEnemyFire, Action = a, Target = t };

        private static ItemDef Def(string id, string name, int w, int h, Tag[] tags, Rarity rarity, int cooldown,
            int price, string description, params Effect[] effects) => new ItemDef
        {
            Id = id, Name = name, W = w, H = h, Tags = tags, Rarity = rarity, Cooldown = cooldown,
            Price = price, Description = description, Effects = effects,
        };

        private static Tag[] T(params Tag[] t) => t;

        /// <summary>Appears in the general table and shops from this circle on.</summary>
        private static ItemDef At(ItemDef d, int circle) { d.MinCircle = circle; return d; }
        /// <summary>Never in the general table: only from boards of that tier, events, or the teaser slot (from minCircle).</summary>
        private static ItemDef Only(ItemDef d, Exclusivity x, int minCircle = 0) { d.Exclusive = x; d.MinCircle = minCircle; return d; }
        /// <summary>Named gear: never in the player's drop table, only dropped by the enemies that carry it (MinCircle kept for the editors).</summary>
        private static ItemDef Signature(ItemDef d) { d.Exclusive = Exclusivity.Signature; return d; }
        /// <summary>Sold by that circle's merchant, never dropped.</summary>
        private static ItemDef ShopOnly(ItemDef d, int circle) { d.ShopCircle = circle; return d; }
        private static ItemDef Uses(ItemDef d, int n) { d.UsesPerBattle = n; return d; }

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
            // =====================================================================
            // The dark wood & Acheron (circle 0)
            // =====================================================================
            Def("pilgrims_staff", "Pilgrim's Staff", 1, 3, T(Tag.Blunt, Tag.Holy), Rarity.Common, 4000, 4,
                "Deal 7 damage. +3 damage if adjacent to a Holy item.",
                OnFire(Damage(7)), Passive(BonusDamage(3), Target.ThisItem, ifAdjacentTo: Tag.Holy)),
            Signature(Def("leopard_claw", "Leopard Claw", 1, 2, T(Tag.Physical, Tag.Slashing), Rarity.Rare, 2000, 6,
                "Deal 3 damage. 25% crit chance. When another Slashing item triggers, charge this by 0.5s.",
                OnFire(Damage(3)), Passive(Crit(25), Target.ThisItem), AllyTrigger(Charge(500), Tag.Slashing, null, Target.ThisItem))),
            Signature(Def("lions_fang", "Lion's Fang", 1, 3, T(Tag.Physical, Tag.Piercing), Rarity.Common, 5500, 4,
                "Deal 10 damage. +4 damage if adjacent to a Defensive item.",
                OnFire(Damage(10)), Passive(BonusDamage(4), Target.ThisItem, ifAdjacentTo: Tag.Defensive))),
            Signature(Def("she_wolf_hide", "She-Wolf Hide", 1, 2, T(Tag.Defensive, Tag.Armour, Tag.Nature), Rarity.Common, 0, 4,
                "+20 Max HP.",
                Passive(MaxHp(20)))),
            Def("thorn_of_the_dark_wood", "Thorn of the Dark Wood", 1, 3, T(Tag.Nature, Tag.Physical, Tag.Piercing), Rarity.Common, 5000, 4,
                "Deal 5 damage and apply 1 Poison.",
                OnFire(Damage(5)), OnFire(Poison(1))),
            Def("hunters_bow", "Hunter's Bow", 1, 3, T(Tag.Physical, Tag.Ranged), Rarity.Common, 3000, 4,
                "Deal 5 damage. 20% crit chance.",
                OnFire(Damage(5)), Passive(Crit(20), Target.ThisItem)),
            Def("hunters_quiver", "Hunter's Quiver", 1, 1, T(Tag.Physical, Tag.Ranged), Rarity.Common, 0, 3,
                "Adjacent Ranged items charge 40% faster.",
                Passive(ChargeSpeed(40), Target.Adjacent, Tag.Ranged)),
            Def("pilgrims_buckler", "Pilgrim's Buckler", 1, 2, T(Tag.Defensive, Tag.Shield), Rarity.Common, 5000, 4,
                "Gain 10 Block.",
                OnFire(Shield(10))),
            Def("virgils_laurel", "Virgil's Laurel", 1, 1, T(Tag.Holy), Rarity.Common, 6000, 3,
                "Remove all Burn and Poison from yourself. +5 Max HP.",
                OnFire(Cleanse()), Passive(MaxHp(5))),
            Signature(At(Def("charons_oar", "Charon's Oar", 1, 3, T(Tag.Physical, Tag.Blunt, Tag.Demonic), Rarity.Rare, 5000, 6,
                "Deal 11 damage and slow a random enemy item for 1.5s.",
                OnFire(Damage(11)), OnFire(Slow(1500), Target.EnemyRandomItem)), 1)),

            // =====================================================================
            // Circle 1 — Limbo
            // =====================================================================
            At(Def("legion_gladius", "Legion Gladius", 1, 3, T(Tag.Physical, Tag.Slashing), Rarity.Common, 4000, 4,
                "Deal 8 damage.",
                OnFire(Damage(8))), 1),
            At(Def("roman_scutum", "Roman Scutum", 2, 2, T(Tag.Defensive, Tag.Shield, Tag.Physical), Rarity.Common, 4000, 4,
                "Gain 6 Block. Charge adjacent Physical items by 1s.",
                OnFire(Shield(6)), OnFire(Charge(1000), Target.Adjacent, Tag.Physical)), 1),
            At(Def("centurion_helm", "Centurion Helm", 1, 1, T(Tag.Defensive, Tag.Armour), Rarity.Common, 0, 3,
                "Start each battle with 15 Block.",
                BattleStart(Shield(15))), 1),
            At(Def("whetstone", "Whetstone", 1, 1, T(Tag.Physical, Tag.Slashing), Rarity.Common, 0, 3,
                "Adjacent Slashing items deal +3 damage.",
                Passive(BonusDamage(3), Target.Adjacent, Tag.Slashing)), 1),
            ShopOnly(Def("light_of_the_noble_castle", "Light of the Noble Castle", 1, 1, T(Tag.Holy), Rarity.Rare, 0, 8,
                "All your items charge 10% faster.",
                Passive(ChargeSpeed(10), Target.AllOwn)), 1),

            // =====================================================================
            // Circle 2 — Lust
            // =====================================================================
            Signature(At(Def("sparking_dagger", "Sparking Dagger", 1, 2, T(Tag.Lightning, Tag.Physical, Tag.Piercing), Rarity.Rare, 2500, 6,
                "Deal 5 damage. Charge adjacent items by 0.25s. All your Lightning items charge 30% faster.",
                OnFire(Damage(5)), OnFire(Charge(250), Target.Adjacent), Passive(ChargeSpeed(30), Target.AllOwn, Tag.Lightning)), 2)),
            Signature(At(Def("minos_tail", "Minos' Tail", 1, 3, T(Tag.Demonic, Tag.Physical, Tag.Blunt), Rarity.Rare, 5000, 6,
                "Deal 8 damage and slow a random enemy item for 2s.",
                OnFire(Damage(8)), OnFire(Slow(2000), Target.EnemyRandomItem)), 2)),
            At(Def("infernal_gale", "Infernal Gale", 1, 1, T(Tag.Elemental, Tag.Lightning), Rarity.Rare, 5000, 6,
                "Haste adjacent items for 0.5s.",
                OnFire(Haste(500), Target.Adjacent)), 2),

            // =====================================================================
            // Circle 3 — Gluttony
            // =====================================================================
            At(Def("rain_of_filth", "Rain of Filth", 1, 1, T(Tag.Elemental, Tag.Sulphur, Tag.Ice), Rarity.Common, 0, 3,
                "At battle start, apply 2 Poison and slow a random enemy item for 2s.",
                BattleStart(Poison(2)), BattleStart(Slow(2000), Target.EnemyRandomItem)), 3),
            Signature(At(Def("cerberus_collar", "Cerberus Collar", 1, 2, T(Tag.Demonic, Tag.Sulphur), Rarity.Epic, 3000, 9,
                "Deal 4 damage. +4 if adjacent to a Demonic item. +4 if adjacent to a Sulphur item. When another Demonic or Sulphur item triggers, charge this by 0.5s.",
                OnFire(Damage(4)),
                Passive(BonusDamage(4), Target.ThisItem, ifAdjacentTo: Tag.Demonic),
                Passive(BonusDamage(4), Target.ThisItem, ifAdjacentTo: Tag.Sulphur),
                AllyTrigger(Charge(500), Tag.Demonic, Tag.Sulphur, Target.ThisItem)), 3)),

            // =====================================================================
            // Circle 4 — Greed
            // =====================================================================
            At(Def("hoarders_boulder", "Hoarder's Boulder", 2, 2, T(Tag.Physical, Tag.Blunt), Rarity.Rare, 8000, 7,
                "Deal 30 damage and slow a random enemy item for 1s.",
                OnFire(Damage(30)), OnFire(Slow(1000), Target.EnemyRandomItem)), 4),
            At(Def("sulphurous_sledge", "Sulphurous Sledge", 2, 2, T(Tag.Elemental, Tag.Physical, Tag.Blunt, Tag.Sulphur), Rarity.Rare, 7000, 7,
                "Deal 18 damage and apply 2 Poison.",
                OnFire(Damage(18)), OnFire(Poison(2))), 4),
            Signature(At(Def("plutus_hoard", "Plutus' Hoard", 1, 2, T(Tag.Defensive, Tag.Shield, Tag.Demonic), Rarity.Rare, 7000, 7,
                "Gain 30 Block.",
                OnFire(Shield(30))), 4)),

            // =====================================================================
            // Circle 5 — Wrath and the gate of Dis
            // =====================================================================
            At(Def("flail_of_the_wrathful", "Flail of the Wrathful", 1, 3, T(Tag.Physical, Tag.Blunt), Rarity.Rare, 6000, 6,
                "Deal 10 damage. When an adjacent item fires, charge by 1s.",
                OnFire(Damage(10)), AdjacentFire(Charge(1000), Target.ThisItem)), 5),
            At(Def("mire_caked_mail", "Mire-Caked Mail", 1, 2, T(Tag.Defensive, Tag.Armour, Tag.Sulphur), Rarity.Rare, 0, 6,
                "When an adjacent item fires, apply 1 Poison.",
                AdjacentFire(Poison(1))), 5),
            Only(Def("messengers_wand", "Messenger's Wand", 1, 2, T(Tag.Holy), Rarity.Epic, 6000, 10,
                "Gain 20 Block, remove all Burn and Poison, and deal 10 damage that ignores Block. All your Holy items charge 15% faster.",
                OnFire(Shield(20)), OnFire(Cleanse()), OnFire(PierceDamage(10)), Passive(ChargeSpeed(15), Target.AllOwn, Tag.Holy)), Exclusivity.Event),

            // =====================================================================
            // Circle 6 — Heresy
            // =====================================================================
            At(Def("tomb_brand", "Tomb Brand", 1, 3, T(Tag.Elemental, Tag.Fire, Tag.Physical, Tag.Slashing), Rarity.Rare, 5000, 6,
                "Deal 4 damage and apply 3 Burn.",
                OnFire(Damage(4)), OnFire(Burn(3))), 6),
            At(Def("ember_of_the_tombs", "Ember of the Tombs", 1, 1, T(Tag.Elemental, Tag.Fire), Rarity.Rare, 0, 6,
                "Adjacent Physical items also apply 1 Burn when they fire.",
                Passive(GrantOnFire(Burn(1), Target.Enemy), Target.Adjacent, Tag.Physical)), 6),
            At(Def("iron_door_of_dis", "Iron Door of Dis", 1, 2, T(Tag.Defensive, Tag.Armour), Rarity.Rare, 0, 6,
                "When an adjacent item fires, gain 4 Block.",
                AdjacentFire(Shield(4))), 6),
            Signature(At(Def("furys_lash", "Fury's Lash", 1, 3, T(Tag.Demonic, Tag.Physical, Tag.Slashing), Rarity.Epic, 4000, 9,
                "Deal 10 damage. Take 3 damage.",
                OnFire(Damage(10)), OnFire(Damage(3), Target.Self)), 6)),
            Only(Def("medusas_gaze", "Medusa's Gaze", 2, 2, T(Tag.Demonic, Tag.Ice), Rarity.Epic, 8000, 10,
                "Freeze two random enemy items for 2s.",
                OnFire(Freeze(2000), Target.EnemyRandomItem), OnFire(Freeze(2000), Target.EnemyRandomItem)), Exclusivity.Elite),
            Only(Def("lucias_light", "Lucia's Light", 1, 1, T(Tag.Holy), Rarity.Rare, 5000, 7,
                "Heal 5. Haste adjacent Holy items for 1s.",
                OnFire(Heal(5)), OnFire(Haste(1000), Target.Adjacent, Tag.Holy)), Exclusivity.Teaser, 6),

            // =====================================================================
            // Circle 7 — Violence
            // =====================================================================
            Signature(At(Def("minotaur_horn", "Minotaur Horn", 1, 2, T(Tag.Physical, Tag.Piercing), Rarity.Epic, 4000, 9,
                "Deal 8 damage that ignores Block. All your Piercing items deal +3 damage.",
                OnFire(PierceDamage(8)), Passive(BonusDamage(3), Target.AllOwn, Tag.Piercing)), 7)),
            Signature(At(Def("chirons_longbow", "Chiron's Longbow", 2, 2, T(Tag.Physical, Tag.Ranged), Rarity.Rare, 6000, 7,
                "Deal 20 damage.",
                OnFire(Damage(20))), 7)),
            At(Def("phlegethon_blade", "Phlegethon Blade", 1, 3, T(Tag.Physical, Tag.Slashing, Tag.Demonic, Tag.Fire), Rarity.Rare, 5000, 6,
                "Deal 8 damage and heal 3.",
                OnFire(Damage(8)), OnFire(Heal(3))), 7),
            Signature(At(Def("harpy_talons", "Harpy Talons", 1, 2, T(Tag.Physical, Tag.Slashing, Tag.Nature), Rarity.Epic, 2500, 9,
                "Deal 5 damage and apply 1 Poison. 20% crit chance. When another Nature item triggers, charge this by 0.5s.",
                OnFire(Damage(5)), OnFire(Poison(1)), Passive(Crit(20), Target.ThisItem), AllyTrigger(Charge(500), Tag.Nature, null, Target.ThisItem)), 7)),
            At(Def("bleeding_bough", "Bleeding Bough", 1, 3, T(Tag.Elemental, Tag.Nature, Tag.Physical, Tag.Slashing), Rarity.Rare, 5000, 6,
                "Deal 7 damage and heal 4.",
                OnFire(Damage(7)), OnFire(Heal(4))), 7),
            At(Def("rain_of_fire", "Rain of Fire", 1, 1, T(Tag.Elemental, Tag.Fire), Rarity.Common, 0, 3,
                "At battle start, apply 6 Burn.",
                BattleStart(Burn(6))), 7),
            Signature(At(Def("capaneus_blade", "Capaneus' Blade", 1, 3, T(Tag.Physical, Tag.Slashing, Tag.Lightning), Rarity.Epic, 5000, 9,
                "Deal 12 damage. When below 50% HP: haste itself for 4s and deal 10 damage.",
                OnFire(Damage(12)), LowHp(0.5, Haste(4000), Target.ThisItem), LowHp(0.5, Damage(10))), 7)),
            At(Def("desert_sands", "Desert Sands", 1, 1, T(Tag.Demonic, Tag.Ice), Rarity.Epic, 0, 9,
                "When an enemy item fires, freeze it for 0.5s.",
                EnemyFire(Freeze(500))), 7),
            Only(Def("geryons_sting", "Geryon's Sting", 1, 2, T(Tag.Physical, Tag.Piercing, Tag.Sulphur), Rarity.Epic, 4000, 10,
                "Deal 6 damage and apply 1 Poison. All your Piercing items (this one too) apply 1 more Poison when they fire.",
                OnFire(Damage(6)), OnFire(Poison(1)), Passive(GrantOnFire(Poison(1), Target.Enemy), Target.AllOwn, Tag.Piercing)), Exclusivity.Elite),

            // =====================================================================
            // Circle 8 — Fraud (Malebolge)
            // =====================================================================
            At(Uses(Def("pitch_of_malebolge", "Pitch of Malebolge", 1, 1, T(Tag.Elemental, Tag.Sulphur), Rarity.Rare, 6000, 6,
                "Apply 3 Poison. Twice per battle.",
                OnFire(Poison(3))), 2), 8),
            At(Def("sulphur_gem", "Sulphur Gem", 1, 1, T(Tag.Elemental, Tag.Sulphur), Rarity.Rare, 0, 6,
                "Adjacent Physical items also apply 1 Poison when they fire.",
                Passive(GrantOnFire(Poison(1), Target.Enemy), Target.Adjacent, Tag.Physical)), 8),
            Signature(At(Def("malebranche_hook", "Malebranche Hook", 1, 3, T(Tag.Physical, Tag.Piercing, Tag.Demonic), Rarity.Rare, 5000, 6,
                "Deal 8 damage and freeze a random enemy item for 1s.",
                OnFire(Damage(8)), OnFire(Freeze(1000), Target.EnemyRandomItem)), 8)),
            Signature(At(Def("barbariccias_trumpet", "Barbariccia's Trumpet", 1, 2, T(Tag.Demonic, Tag.Lightning), Rarity.Rare, 6000, 6,
                "Haste all your items for 1s. Take 1 Poison.",
                OnFire(Haste(1000), Target.AllOwn), OnFire(Poison(1), Target.Self)), 8)),
            Signature(At(Def("serpent_of_the_thieves", "Serpent of the Thieves", 1, 2, T(Tag.Elemental, Tag.Nature, Tag.Sulphur, Tag.Piercing), Rarity.Epic, 4000, 9,
                "Deal 5 damage and apply 2 Poison. When another Nature or Sulphur item triggers, apply 1 Poison.",
                OnFire(Damage(5)), OnFire(Poison(2)), AllyTrigger(Poison(1), Tag.Nature, Tag.Sulphur)), 8)),
            At(Def("leaden_cloak", "Leaden Cloak of the Hypocrites", 1, 2, T(Tag.Defensive, Tag.Armour, Tag.Blunt), Rarity.Rare, 0, 6,
                "Start each battle with 25 Block. All your items charge 10% slower.",
                BattleStart(Shield(25)), Passive(ChargeSpeed(-10), Target.AllOwn)), 8),
            At(Def("bolgia_falchion", "Bolgia Falchion", 1, 3, T(Tag.Physical, Tag.Slashing, Tag.Demonic), Rarity.Rare, 4000, 6,
                "Deal 12 damage. Take 2 damage.",
                OnFire(Damage(12)), OnFire(Damage(2), Target.Self)), 8),
            Signature(At(Def("tongue_of_flame", "Tongue of Flame", 1, 2, T(Tag.Elemental, Tag.Fire, Tag.Physical, Tag.Ranged), Rarity.Epic, 3000, 9,
                "Deal 4 damage and apply 2 Burn. 25% crit chance. All your Ranged items (this one too) apply 1 more Burn when they fire.",
                OnFire(Damage(4)), OnFire(Burn(2)), Passive(Crit(25), Target.ThisItem),
                Passive(GrantOnFire(Burn(1), Target.Enemy), Target.AllOwn, Tag.Ranged)), 8)),

            // =====================================================================
            // Circle 9 — Treachery (Cocytus)
            // =====================================================================
            At(Def("frost_of_antenora", "Frost of Antenora", 1, 1, T(Tag.Elemental, Tag.Ice), Rarity.Common, 0, 3,
                "At battle start, freeze a random enemy item for 3s.",
                BattleStart(Freeze(3000), Target.EnemyRandomItem)), 9),
            Signature(At(Def("shard_of_cocytus", "Shard of Cocytus", 1, 2, T(Tag.Elemental, Tag.Ice, Tag.Physical, Tag.Piercing), Rarity.Epic, 4000, 9,
                "Deal 8 damage and freeze a random enemy item for 1s. When another Ice item triggers, charge this by 0.5s.",
                OnFire(Damage(8)), OnFire(Freeze(1000), Target.EnemyRandomItem), AllyTrigger(Charge(500), Tag.Ice, null, Target.ThisItem)), 9)),
            At(Def("frozen_tears_of_ptolomea", "Frozen Tears of Ptolomea", 1, 1, T(Tag.Elemental, Tag.Ice, Tag.Demonic), Rarity.Rare, 5000, 6,
                "Freeze a random enemy item for 1.5s.",
                OnFire(Freeze(1500), Target.EnemyRandomItem)), 9),
            Only(Def("giants_cudgel", "Giant's Cudgel", 2, 3, T(Tag.Physical, Tag.Blunt), Rarity.Legendary, 9000, 14,
                "Shatter 30 enemy Block, then deal 60 damage. When another Blunt item triggers, charge this by 1.5s.",
                OnFire(Shatter(30)), OnFire(Damage(60)), AllyTrigger(Charge(1500), Tag.Blunt, null, Target.ThisItem)), Exclusivity.Elite),
            Only(Def("nimrods_horn", "Nimrod's Horn", 1, 2, T(Tag.Physical, Tag.Ranged, Tag.Blunt), Rarity.Legendary, 7000, 14,
                "Deal 8 damage. Haste all your Ranged items for 2s. All your Ranged items deal +3 damage.",
                OnFire(Damage(8)), OnFire(Haste(2000), Target.AllOwn, Tag.Ranged), Passive(BonusDamage(3), Target.AllOwn, Tag.Ranged)), Exclusivity.Elite),
            Only(Def("breath_of_lucifer", "Breath of Lucifer", 1, 3, T(Tag.Elemental, Tag.Ice, Tag.Demonic), Rarity.Epic, 6000, 10,
                "Deal 10 damage. Freeze a random enemy item for 2s and slow another for 2s.",
                OnFire(Damage(10)), OnFire(Freeze(2000), Target.EnemyRandomItem), OnFire(Slow(2000), Target.EnemyRandomItem)), Exclusivity.Boss),
            Only(Def("crown_of_three_faces", "Crown of Three Faces", 1, 1, T(Tag.Demonic, Tag.Ice), Rarity.Legendary, 0, 14,
                "At battle start, freeze three random enemy items for 2s. +15 Max HP.",
                BattleStart(Freeze(2000), Target.EnemyRandomItem), BattleStart(Freeze(2000), Target.EnemyRandomItem),
                BattleStart(Freeze(2000), Target.EnemyRandomItem), Passive(MaxHp(15))), Exclusivity.Boss),

            // =====================================================================
            // Divine teasers (rare bonus loot from circle 6 down)
            // =====================================================================
            Only(Uses(Def("beatrices_veil", "Beatrice's Veil", 1, 2, T(Tag.Holy, Tag.Defensive, Tag.Armour), Rarity.Epic, 0, 9,
                "Once per battle, when below 40% HP, gain 25 Block.",
                LowHp(0.4, Shield(25))), 1), Exclusivity.Teaser, 6),
            Only(Def("ray_of_the_empyrean", "Ray of the Empyrean", 1, 2, T(Tag.Holy), Rarity.Legendary, 4000, 14,
                "Deal 12 damage that ignores Block. +6 damage if adjacent to a Holy item. All your Holy items charge 20% faster.",
                OnFire(PierceDamage(12)), Passive(BonusDamage(6), Target.ThisItem, ifAdjacentTo: Tag.Holy), Passive(ChargeSpeed(20), Target.AllOwn, Tag.Holy)), Exclusivity.Teaser, 6),

            // =====================================================================
            // Added later (kept at the end so the shops and drops keep their order)
            // =====================================================================
            Def("rags", "Rags", 1, 1, T(Tag.Defensive), Rarity.Common, 7000, 2,
                "Heal 4.",
                OnFire(Heal(4))),
        };

        private static Dictionary<string, ItemDef> ById;

        private static Dictionary<string, ItemDef> BuildIndex()
        {
            var d = new Dictionary<string, ItemDef>();
            foreach (var i in All) d[i.Id] = i;
            return d;
        }

        public static ItemDef Get(string id) =>
            ById.TryGetValue(id, out var d) ? d : throw new ArgumentException($"Unknown item id: {id}");

        public static bool Exists(string id) => id != null && ById.ContainsKey(id);

        /// <summary>DefLookup over the items the game is using.</summary>
        public static readonly DefLookup Lookup = Get;
    }
}

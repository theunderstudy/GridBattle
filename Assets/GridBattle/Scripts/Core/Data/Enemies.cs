using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    public enum EnemyTier { Normal, Elite, Boss }

    public sealed class EnemyDef
    {
        public string Id;
        public string Name;
        public EnemyTier Tier;
        /// <summary>Acts this enemy can appear in.</summary>
        public int[] Acts;
        /// <summary>Short loot-theme label shown on the path card ("Drops: …").</summary>
        public string Theme;
        /// <summary>Item ids used when generating loadouts for widths without a handcrafted one.</summary>
        public string[] Pool;
        /// <summary>Handcrafted loadouts by grid width; other widths are generated from Pool.</summary>
        public Dictionary<int, PlacedItem[]> Loadouts = new Dictionary<int, PlacedItem[]>();
    }

    // Standard widths: Act 1 normals/elites 3 wide, Act 1 boss 4, all of Act 2 is 5, Act 3 is 6
    // (the grid grows after the Act 1 elite and each boss). Every enemy is handcrafted at those widths;
    // other widths (Broad Shoulders upgrade) fall back to generating from Pool.
    public static class Enemies
    {
        private static PlacedItem P(string id, int x, int y = 0) => new PlacedItem(id, x, y);
        private static PlacedItem[] L(params PlacedItem[] items) => items;

        private static EnemyDef E(string id, string name, EnemyTier tier, int act, string theme, string[] pool,
            params (int width, PlacedItem[] items)[] loadouts)
        {
            var e = new EnemyDef { Id = id, Name = name, Tier = tier, Acts = new[] { act }, Theme = theme, Pool = pool };
            foreach (var (w, items) in loadouts) e.Loadouts[w] = items;
            return e;
        }

        private static string[] S(params string[] s) => s;

        public static readonly EnemyDef[] All =
        {
            // ================= ACT 1 =================
            E("bandit", "Bandit", EnemyTier.Normal, 1, "Blades",
                S("iron_sword", "dagger", "whetstone", "healing_potion", "iron_helm", "blood_blade"),
                (3, L(P("iron_sword", 0), P("whetstone", 1, 0), P("healing_potion", 1, 1))),
                (4, L(P("iron_sword", 0), P("whetstone", 1, 0), P("healing_potion", 1, 1), P("dagger", 2, 0), P("iron_helm", 3, 0)))),
            E("skeleton_archer", "Skeleton Archer", EnemyTier.Normal, 1, "Bows",
                S("shortbow", "crossbow", "quiver", "tar_flask", "iron_helm", "lucky_charm"),
                (3, L(P("shortbow", 0), P("quiver", 1, 0), P("iron_helm", 1, 2))),
                (4, L(P("shortbow", 0), P("quiver", 1, 0), P("iron_helm", 1, 2), P("shortbow", 2), P("tar_flask", 3, 0)))),
            E("goblin_shaman", "Goblin Shaman", EnemyTier.Normal, 1, "Fire & potions",
                S("fire_staff", "ember_gem", "tar_flask", "healing_potion", "dagger", "fire_bomb", "holy_water"),
                (3, L(P("fire_staff", 0), P("tar_flask", 1, 0), P("healing_potion", 1, 1))),
                (4, L(P("fire_staff", 0), P("ember_gem", 1, 0), P("dagger", 1, 1), P("tar_flask", 2, 0), P("healing_potion", 2, 1)))),
            E("armored_guard", "Armored Guard", EnemyTier.Normal, 1, "Shields",
                S("spear", "wooden_shield", "spiked_shield", "battle_standard", "iron_helm", "amulet_of_vigor"),
                (3, L(P("spear", 0), P("wooden_shield", 1, 0), P("iron_helm", 1, 2))),
                (4, L(P("spear", 0), P("wooden_shield", 1, 0), P("iron_helm", 1, 2), P("battle_standard", 2, 0), P("amulet_of_vigor", 2, 2)))),
            E("poacher", "Poacher", EnemyTier.Normal, 1, "Thrown weapons",
                S("throwing_axes", "lucky_charm", "tar_flask", "shortbow", "iron_helm", "quiver"),
                (3, L(P("throwing_axes", 0, 0), P("lucky_charm", 0, 2), P("tar_flask", 1, 0))),
                (4, L(P("throwing_axes", 0, 0), P("tar_flask", 1, 0), P("lucky_charm", 1, 1), P("shortbow", 2), P("iron_helm", 3, 0)))),
            E("cutpurse", "Cutpurse", EnemyTier.Normal, 1, "Daggers & tricks",
                S("dagger", "ring_of_haste", "fire_bomb", "lucky_charm", "tar_flask", "throwing_axes"),
                (3, L(P("dagger", 0, 0), P("ring_of_haste", 0, 2), P("dagger", 1, 0), P("fire_bomb", 1, 2))),
                (4, L(P("dagger", 0, 0), P("ring_of_haste", 0, 2), P("dagger", 1, 0), P("fire_bomb", 1, 2), P("lucky_charm", 2, 0)))),
            E("knight_captain", "Knight Captain", EnemyTier.Elite, 1, "Knightly gear",
                S("greataxe", "spear", "tower_shield", "battle_standard", "whetstone", "amulet_of_vigor", "iron_helm", "aegis"),
                (3, L(P("spear", 0), P("tower_shield", 1))),
                (4, L(P("spear", 0), P("tower_shield", 1), P("battle_standard", 3, 0), P("amulet_of_vigor", 3, 2)))),
            E("frost_witch", "Frost Witch", EnemyTier.Elite, 1, "Frost magic",
                S("frost_ring", "fire_staff", "ring_of_haste", "ember_gem", "tar_flask", "mend_ring", "holy_water"),
                (3, L(P("frost_ring", 0, 0), P("mend_ring", 0, 1), P("fire_staff", 1), P("tar_flask", 2, 0))),
                (4, L(P("frost_ring", 0, 0), P("ring_of_haste", 0, 1), P("mend_ring", 0, 2), P("fire_staff", 1),
                    P("ember_gem", 2, 0), P("tar_flask", 2, 1), P("holy_water", 2, 2)))),
            E("bandit_king", "Bandit King", EnemyTier.Boss, 1, "Bandit treasure",
                S("iron_sword", "greataxe", "dagger", "whetstone", "ring_of_haste", "healing_potion", "blood_blade", "war_totem"),
                (3, L(P("iron_sword", 0), P("whetstone", 1, 0), P("ring_of_haste", 1, 1), P("healing_potion", 1, 2), P("dagger", 2, 0))),
                (4, L(P("blood_blade", 0), P("whetstone", 1, 0), P("healing_potion", 1, 1), P("greataxe", 2)))),

            // ================= ACT 2 (standard width 5) =================
            E("cultist", "Ember Cultist", EnemyTier.Normal, 2, "Fire",
                S("fire_staff", "ember_gem", "ring_of_haste", "fire_bomb", "amulet_of_vigor", "holy_water"),
                (5, L(P("fire_staff", 0), P("ember_gem", 1, 0), P("fire_bomb", 1, 2), P("fire_staff", 2), P("amulet_of_vigor", 3, 0), P("holy_water", 3, 1)))),
            E("mercenary", "Mercenary", EnemyTier.Normal, 2, "Heavy weapons",
                S("greataxe", "flail", "whetstone", "buckler", "healing_potion", "iron_helm"),
                (5, L(P("greataxe", 0), P("whetstone", 2, 0), P("healing_potion", 2, 1), P("iron_helm", 2, 2), P("buckler", 3, 0)))),
            E("plague_doctor", "Plague Doctor", EnemyTier.Normal, 2, "Poison & remedies",
                S("venom_blade", "holy_water", "mend_ring", "tar_flask", "poison_vial", "dagger"),
                (5, L(P("venom_blade", 0), P("holy_water", 1, 0), P("mend_ring", 1, 1), P("tar_flask", 1, 2), P("venom_blade", 2), P("poison_vial", 3, 0)))),
            E("skeleton_knight", "Skeleton Knight", EnemyTier.Normal, 2, "Bows & shields",
                S("spear", "spiked_shield", "longbow", "quiver", "lucky_charm", "iron_helm"),
                (5, L(P("spear", 0), P("spiked_shield", 1, 0), P("iron_helm", 1, 2), P("longbow", 2), P("quiver", 3, 0), P("lucky_charm", 3, 2)))),
            E("hexer", "Hexer", EnemyTier.Normal, 2, "Curses",
                S("frost_ring", "tar_flask", "soul_lantern", "mend_ring", "dagger", "ember_gem"),
                (5, L(P("frost_ring", 0, 0), P("tar_flask", 0, 1), P("mend_ring", 0, 2), P("soul_lantern", 1, 0), P("dagger", 2, 0), P("ember_gem", 2, 2)))),
            E("highwayman", "Highwayman", EnemyTier.Normal, 2, "Crossbows & tricks",
                S("crossbow", "throwing_axes", "lucky_charm", "ring_of_haste", "war_totem", "fire_bomb"),
                (5, L(P("crossbow", 0, 0), P("lucky_charm", 0, 2), P("throwing_axes", 2, 0), P("ring_of_haste", 2, 2), P("war_totem", 3, 0)))),
            E("assassin", "Assassin", EnemyTier.Elite, 2, "Daggers & venom",
                S("dagger", "venom_blade", "ring_of_haste", "whetstone", "tar_flask", "lucky_charm", "war_totem"),
                (5, L(P("dagger", 0, 0), P("whetstone", 0, 2), P("dagger", 1, 0), P("ring_of_haste", 1, 2), P("venom_blade", 2),
                    P("lucky_charm", 3, 0), P("war_totem", 3, 1), P("tar_flask", 4, 0)))),
            E("troll", "Cave Troll", EnemyTier.Elite, 2, "Brute strength",
                S("greataxe", "tower_shield", "mend_ring", "amulet_of_vigor", "flail", "iron_helm"),
                (5, L(P("greataxe", 0), P("mend_ring", 2, 0), P("mend_ring", 2, 1), P("amulet_of_vigor", 2, 2), P("tower_shield", 3)))),
            E("lich", "The Lich", EnemyTier.Boss, 2, "Dark magic",
                S("soul_lantern", "fire_staff", "venom_blade", "frost_ring", "ember_gem", "ring_of_haste", "mend_ring", "hourglass"),
                (5, L(P("soul_lantern", 0, 0), P("frost_ring", 0, 2), P("fire_staff", 1), P("ember_gem", 2, 0), P("mend_ring", 2, 2),
                    P("venom_blade", 3), P("amulet_of_vigor", 4, 0), P("holy_water", 4, 1)))),

            // ================= ACT 3 (standard width 6) =================
            E("frost_hunter", "Frost Hunter", EnemyTier.Normal, 3, "Frost & bows",
                S("longbow", "crossbow", "frost_ring", "quiver", "lucky_charm", "dragonbone_bow"),
                (6, L(P("longbow", 0), P("quiver", 1, 0), P("frost_ring", 1, 2), P("crossbow", 2, 0), P("lucky_charm", 2, 2),
                    P("tar_flask", 3, 2), P("amulet_of_vigor", 4, 0), P("iron_helm", 4, 1)))),
            E("death_knight", "Death Knight", EnemyTier.Normal, 3, "Cursed blades",
                S("berserker_axe", "blood_blade", "war_totem", "aegis", "whetstone", "mend_ring"),
                (6, L(P("berserker_axe", 0), P("war_totem", 1, 0), P("iron_helm", 1, 2), P("blood_blade", 2), P("aegis", 3, 0),
                    P("whetstone", 3, 2), P("mend_ring", 4, 2)))),
            E("warpriest", "Warpriest", EnemyTier.Normal, 3, "Holy shields",
                S("spear", "mirror_shield", "holy_water", "mend_ring", "battle_standard", "amulet_of_vigor"),
                (6, L(P("spear", 0), P("mirror_shield", 1, 0), P("holy_water", 1, 2), P("mend_ring", 2, 2), P("spear", 3),
                    P("battle_standard", 4, 0), P("amulet_of_vigor", 4, 2)))),
            E("ogre", "Ogre", EnemyTier.Normal, 3, "Huge weapons",
                S("thunder_hammer", "greataxe", "war_totem", "healing_potion", "iron_helm", "amulet_of_vigor"),
                (6, L(P("thunder_hammer", 0), P("healing_potion", 2, 0), P("war_totem", 2, 1), P("greataxe", 3), P("iron_helm", 5, 0),
                    P("amulet_of_vigor", 5, 1)))),
            E("shadow", "Shadow", EnemyTier.Normal, 3, "Speed & poison",
                S("dagger", "venom_blade", "hourglass", "poison_vial", "lucky_charm", "ring_of_haste", "throwing_axes"),
                (6, L(P("dagger", 0, 0), P("lucky_charm", 0, 2), P("dagger", 1, 0), P("ring_of_haste", 1, 2), P("venom_blade", 2),
                    P("hourglass", 3, 0), P("poison_vial", 3, 1), P("whetstone", 3, 2), P("throwing_axes", 4, 0), P("tar_flask", 4, 2)))),
            E("dragon_cultist", "Dragon Cultist", EnemyTier.Normal, 3, "Dragonfire",
                S("fire_staff", "ember_gem", "soul_lantern", "fire_bomb", "crossbow", "holy_water"),
                (6, L(P("fire_staff", 0), P("ember_gem", 1, 0), P("soul_lantern", 1, 1), P("fire_staff", 2), P("fire_bomb", 3, 0),
                    P("ring_of_haste", 3, 1), P("holy_water", 3, 2), P("crossbow", 4, 0), P("amulet_of_vigor", 4, 2)))),
            E("champion", "Fallen Champion", EnemyTier.Elite, 3, "Champion arms",
                S("berserker_axe", "greataxe", "battle_standard", "whetstone", "spiked_shield", "phoenix_feather"),
                (6, L(P("berserker_axe", 0), P("iron_helm", 1, 0), P("battle_standard", 1, 1), P("greataxe", 2), P("whetstone", 4, 0),
                    P("ring_of_haste", 4, 1), P("healing_potion", 4, 2), P("spiked_shield", 5, 0), P("amulet_of_vigor", 5, 2)))),
            E("archmage", "Archmage", EnemyTier.Elite, 3, "Arcane relics",
                S("frost_ring", "hourglass", "fire_staff", "ember_gem", "soul_lantern", "crown_of_kings", "dragonbone_bow"),
                (6, L(P("frost_ring", 0, 0), P("hourglass", 0, 1), P("mend_ring", 0, 2), P("fire_staff", 1), P("ember_gem", 2, 0),
                    P("holy_water", 2, 2), P("soul_lantern", 3, 0), P("tar_flask", 3, 2), P("dragonbone_bow", 4), P("quiver", 5, 0)))),
            E("warlord", "The Warlord", EnemyTier.Boss, 3, "War spoils",
                S("thunder_hammer", "greataxe", "whetstone", "ring_of_haste", "war_totem", "phoenix_feather", "crown_of_kings"),
                (6, L(P("thunder_hammer", 0), P("whetstone", 2, 0), P("ring_of_haste", 2, 1), P("phoenix_feather", 2, 2), P("greataxe", 3),
                    P("war_totem", 5, 0), P("iron_helm", 5, 2)))),
        };

        public static EnemyDef Get(string id) =>
            All.FirstOrDefault(e => e.Id == id) ?? throw new ArgumentException($"Unknown enemy id: {id}");
    }
}

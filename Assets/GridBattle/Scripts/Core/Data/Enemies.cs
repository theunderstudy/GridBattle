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

    // The Forest adventure. Act 1 (Forest Edge) is 3 wide, its boss 4; Act 2 (Deep Woods) is 5; Act 3 (Heartwood) is 6
    // (the grid grows after the Act 1 elite and each boss). Every enemy is handcrafted at those widths, and always
    // uses them (Run.EnemyWidth), whatever the player's grid; Pool is only for an encounter with no loadout.
    public static class Enemies
    {
        /// <summary>
        /// A Forest run opens with one of these (picked per run): the Act 1 fights the starting kit beats with the
        /// most HP to spare. Giant Spider and Outlaw are left out; they cost about half your HP that early.
        /// </summary>
        public static readonly string[] OpeningFights = { "wolf", "poacher", "wild_boar", "old_tree", "hedge_knight" };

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

        /// <summary>
        /// The encounters the game is using. Starts as <see cref="Defaults"/>; the game replaces it with the
        /// GameDatabase asset's enemies at startup. Order matters: map generation picks by index.
        /// </summary>
        public static EnemyDef[] All { get; private set; }

        // Runs after the field initializers, so Defaults is built by then.
        static Enemies() { All = Defaults; }

        public static void Load(IEnumerable<EnemyDef> enemies) => All = enemies.ToArray();
        public static void ResetToDefaults() => All = Defaults;

        /// <summary>Built-in encounters: used by tests and as the seed for the data assets.</summary>
        public static readonly EnemyDef[] Defaults =
        {
            // ================= ACT 1 · FOREST EDGE =================
            E("wolf", "Wolf", EnemyTier.Normal, 1, "Fangs & fur",
                S("wolf_fang", "wolf_tail", "lucky_charm"),
                (3, L(P("wolf_fang", 0, 0), P("wolf_fang", 1, 0), P("wolf_tail", 0, 1))),
                (4, L(P("wolf_fang", 0, 0), P("wolf_fang", 1, 0), P("wolf_tail", 0, 1)))),
            E("old_tree", "Old Tree", EnemyTier.Normal, 1, "Wood & sap",
                S("gnarled_branch", "thick_bark", "tree_sap"),
                (3, L(P("gnarled_branch", 0, 0), P("thick_bark", 1, 0), P("tree_sap", 1, 2))),
                (4, L(P("gnarled_branch", 0, 0), P("thick_bark", 1, 0), P("tree_sap", 1, 2), P("gnarled_branch", 2, 0), P("tree_sap", 3, 0)))),
            E("giant_spider", "Giant Spider", EnemyTier.Normal, 1, "Venom",
                S("dagger", "venom_sac", "tar_flask", "poison_vial"),
                (3, L(P("dagger", 0, 0), P("venom_sac", 0, 2), P("venom_sac", 1, 1), P("dagger", 2, 0))),
                (4, L(P("dagger", 0, 0), P("venom_sac", 0, 2), P("venom_sac", 1, 1), P("dagger", 2, 0), P("tar_flask", 3, 0), P("dagger", 3, 1)))),
            E("wild_boar", "Wild Boar", EnemyTier.Normal, 1, "Tusks & hide",
                S("boar_tusk", "thick_bark", "healing_potion", "amulet_of_vigor"),
                (3, L(P("boar_tusk", 0, 0), P("thick_bark", 1, 0), P("boar_tusk", 2, 0))),
                (4, L(P("boar_tusk", 0, 0), P("healing_potion", 0, 2), P("thick_bark", 1, 0), P("boar_tusk", 2, 0), P("thick_bark", 3, 0)))),
            E("poacher", "Poacher", EnemyTier.Normal, 1, "Thrown weapons",
                S("throwing_axes", "lucky_charm", "tar_flask", "shortbow", "iron_helm", "quiver"),
                (3, L(P("throwing_axes", 0, 0), P("lucky_charm", 0, 2), P("tar_flask", 1, 0))),
                (4, L(P("throwing_axes", 0, 0), P("tar_flask", 1, 0), P("lucky_charm", 1, 1), P("shortbow", 2, 0), P("iron_helm", 3, 0)))),
            E("outlaw", "Outlaw", EnemyTier.Normal, 1, "Blades",
                S("iron_sword", "dagger", "whetstone", "healing_potion", "iron_helm", "blood_blade"),
                (3, L(P("iron_sword", 0, 0), P("whetstone", 1, 0), P("healing_potion", 1, 1))),
                (4, L(P("iron_sword", 0, 0), P("whetstone", 1, 0), P("healing_potion", 1, 1), P("dagger", 2, 0), P("iron_helm", 3, 0)))),
            // Armour: slow Spear behind a wall of battle-start shield; the Battle Standard adds shield each time the Spear fires.
            E("hedge_knight", "Hedge Knight", EnemyTier.Normal, 1, "Armour",
                S("iron_helm", "thick_bark", "battle_standard", "spear"),
                (3, L(P("spear", 0, 0), P("battle_standard", 1, 0), P("iron_helm", 1, 2), P("thick_bark", 2, 0))),
                (4, L(P("spear", 0, 0), P("battle_standard", 1, 0), P("iron_helm", 1, 2), P("thick_bark", 2, 0), P("iron_helm", 2, 2), P("thick_bark", 3, 0)))),
            E("alpha_wolf", "Alpha Wolf", EnemyTier.Elite, 1, "Pack leader",
                S("wolf_fang", "wolf_tail", "amulet_of_vigor", "lucky_charm"),
                (3, L(P("wolf_tail", 0, 0), P("wolf_fang", 2, 0), P("wolf_fang", 0, 1), P("wolf_fang", 1, 1), P("wolf_fang", 2, 1), P("wolf_tail", 0, 2), P("amulet_of_vigor", 2, 2))),
                (5, L(P("wolf_fang", 0, 0), P("wolf_fang", 1, 0), P("wolf_fang", 3, 0), P("wolf_fang", 4, 0), P("wolf_tail", 0, 1), P("wolf_tail", 3, 1), P("wolf_fang", 0, 2), P("wolf_fang", 4, 2))),
                (6, L(P("wolf_tail", 0, 0), P("wolf_fang", 2, 0), P("wolf_tail", 3, 0), P("wolf_fang", 5, 0), P("wolf_fang", 0, 1), P("wolf_fang", 1, 1), P("wolf_fang", 3, 1), P("wolf_fang", 4, 1), P("wolf_tail", 0, 2)))),
            E("hedge_witch", "Hedge Witch", EnemyTier.Elite, 1, "Frost & herbs",
                S("frost_ring", "fire_staff", "ring_of_haste", "root_snare", "tar_flask", "mend_ring", "holy_water"),
                (3, L(P("frost_ring", 0, 0), P("mend_ring", 0, 1), P("fire_staff", 1, 0), P("tar_flask", 2, 0))),
                (4, L(P("frost_ring", 0, 0), P("ring_of_haste", 0, 1), P("mend_ring", 0, 2), P("fire_staff", 1, 0), P("root_snare", 2, 0), P("holy_water", 2, 2)))),
            E("tree_ent", "Tree Ent", EnemyTier.Boss, 1, "Living wood",
                S("oaken_club", "root_snare", "heartwood", "thick_bark", "tree_sap", "gnarled_branch"),
                (3, L(P("oaken_club", 0, 0), P("tree_sap", 2, 0), P("tree_sap", 2, 1), P("root_snare", 0, 2), P("heartwood", 2, 2))),
                (4, L(P("oaken_club", 0, 0), P("thick_bark", 2, 0), P("tree_sap", 3, 0), P("tree_sap", 3, 1), P("root_snare", 0, 2), P("heartwood", 2, 2), P("tree_sap", 3, 2)))),

            // ================= ACT 2 · DEEP WOODS (standard width 5) =================
            E("dire_wolf", "Dire Wolf", EnemyTier.Normal, 2, "Fangs & fur",
                S("wolf_fang", "wolf_tail", "hunters_trophy", "lucky_charm", "amulet_of_vigor"),
                (5, L(P("wolf_fang", 0, 0), P("wolf_fang", 1, 0), P("hunters_trophy", 2, 0), P("wolf_fang", 3, 0), P("amulet_of_vigor", 4, 0), P("wolf_tail", 0, 1), P("wolf_fang", 2, 1), P("wolf_tail", 3, 1), P("wolf_fang", 0, 2), P("lucky_charm", 1, 2)))),
            E("brown_bear", "Brown Bear", EnemyTier.Normal, 2, "Claws & hide",
                S("bear_claw", "thick_bark", "healing_potion", "amulet_of_vigor", "iron_helm"),
                (5, L(P("bear_claw", 0, 0), P("healing_potion", 0, 2), P("amulet_of_vigor", 1, 2), P("thick_bark", 2, 0), P("bear_claw", 3, 0), P("iron_helm", 3, 2)))),
            E("druid", "Druid", EnemyTier.Normal, 2, "Nature magic",
                S("gnarled_branch", "root_snare", "mend_ring", "tree_sap", "heartwood", "frost_ring", "holy_water"),
                (5, L(P("gnarled_branch", 0, 0), P("mend_ring", 1, 0), P("tree_sap", 2, 0), P("heartwood", 2, 1), P("gnarled_branch", 3, 0), P("frost_ring", 4, 0), P("holy_water", 4, 1), P("root_snare", 1, 2)))),
            E("spider_swarm", "Spider Swarm", EnemyTier.Normal, 2, "Venom",
                S("venom_blade", "venom_sac", "poison_vial", "dagger", "tar_flask"),
                (5, L(P("venom_blade", 0, 0), P("venom_sac", 1, 0), P("venom_sac", 1, 1), P("poison_vial", 1, 2), P("dagger", 2, 0), P("tar_flask", 2, 2), P("dagger", 3, 0), P("venom_blade", 4, 0)))),
            E("bog_witch", "Bog Witch", EnemyTier.Normal, 2, "Curses",
                S("frost_ring", "tar_flask", "soul_lantern", "mend_ring", "dagger", "ember_gem"),
                (5, L(P("frost_ring", 0, 0), P("tar_flask", 0, 1), P("mend_ring", 0, 2), P("soul_lantern", 1, 0), P("dagger", 2, 0), P("ember_gem", 2, 2)))),
            E("highwayman", "Highwayman", EnemyTier.Normal, 2, "Crossbows & tricks",
                S("crossbow", "throwing_axes", "lucky_charm", "ring_of_haste", "war_totem", "fire_bomb"),
                (5, L(P("crossbow", 0, 0), P("lucky_charm", 0, 2), P("throwing_axes", 2, 0), P("ring_of_haste", 2, 2), P("war_totem", 3, 0)))),
            E("spider_queen", "Spider Queen", EnemyTier.Elite, 2, "Venom & silk",
                S("venom_blade", "venom_sac", "poison_vial", "ring_of_haste", "soul_lantern", "dagger", "whetstone"),
                (5, L(P("venom_blade", 0, 0), P("venom_sac", 1, 0), P("ring_of_haste", 1, 1), P("poison_vial", 1, 2), P("venom_blade", 2, 0), P("soul_lantern", 3, 0), P("venom_sac", 3, 2), P("dagger", 4, 0), P("whetstone", 4, 2)))),
            E("forest_troll", "Forest Troll", EnemyTier.Elite, 2, "Brute strength",
                S("greataxe", "tower_shield", "mend_ring", "amulet_of_vigor", "flail", "iron_helm"),
                (5, L(P("greataxe", 0, 0), P("mend_ring", 2, 0), P("mend_ring", 2, 1), P("amulet_of_vigor", 2, 2), P("tower_shield", 3, 0)))),
            E("hollow_hag", "Hollow Hag", EnemyTier.Boss, 2, "Dark magic",
                S("soul_lantern", "fire_staff", "venom_blade", "frost_ring", "ember_gem", "ring_of_haste", "mend_ring", "hourglass"),
                (5, L(P("soul_lantern", 0, 0), P("frost_ring", 0, 2), P("fire_staff", 1, 0), P("ember_gem", 2, 0), P("mend_ring", 2, 2), P("venom_blade", 3, 0), P("amulet_of_vigor", 4, 0), P("holy_water", 4, 1)))),

            // ================= ACT 3 · HEARTWOOD (standard width 6) =================
            E("werewolf", "Werewolf", EnemyTier.Normal, 3, "Claws & fangs",
                S("bear_claw", "wolf_fang", "wolf_tail", "hunters_trophy", "war_totem", "healing_potion"),
                (6, L(P("bear_claw", 0, 0), P("wolf_tail", 2, 0), P("wolf_fang", 4, 0), P("war_totem", 5, 0), P("wolf_fang", 2, 1), P("wolf_tail", 3, 1), P("healing_potion", 0, 2), P("hunters_trophy", 1, 2), P("wolf_fang", 2, 2), P("amulet_of_vigor", 5, 2)))),
            E("blighted_treant", "Blighted Treant", EnemyTier.Normal, 3, "Rotting wood",
                S("oaken_club", "root_snare", "soul_lantern", "heartwood", "thick_bark", "poison_vial", "venom_sac"),
                (6, L(P("oaken_club", 0, 0), P("thick_bark", 2, 0), P("soul_lantern", 4, 0), P("heartwood", 5, 0), P("poison_vial", 5, 1), P("tree_sap", 0, 2), P("venom_sac", 1, 2), P("heartwood", 2, 2), P("root_snare", 3, 2)))),
            E("ranger", "Elf Ranger", EnemyTier.Normal, 3, "Bows",
                S("longbow", "crossbow", "frost_ring", "quiver", "lucky_charm", "dragonbone_bow"),
                (6, L(P("longbow", 0, 0), P("quiver", 1, 0), P("frost_ring", 1, 2), P("crossbow", 2, 0), P("lucky_charm", 2, 2), P("tar_flask", 3, 2), P("amulet_of_vigor", 4, 0), P("iron_helm", 4, 1)))),
            E("wisp_swarm", "Wisp Swarm", EnemyTier.Normal, 3, "Wisp-fire",
                S("fire_staff", "ember_gem", "soul_lantern", "fire_bomb", "crossbow", "holy_water"),
                (6, L(P("fire_staff", 0, 0), P("ember_gem", 1, 0), P("soul_lantern", 1, 1), P("fire_staff", 2, 0), P("fire_bomb", 3, 0), P("ring_of_haste", 3, 1), P("holy_water", 3, 2), P("crossbow", 4, 0), P("amulet_of_vigor", 4, 2)))),
            E("night_stalker", "Night Stalker", EnemyTier.Normal, 3, "Speed & poison",
                S("dagger", "venom_blade", "hourglass", "poison_vial", "lucky_charm", "ring_of_haste", "throwing_axes"),
                (6, L(P("dagger", 0, 0), P("lucky_charm", 0, 2), P("dagger", 1, 0), P("ring_of_haste", 1, 2), P("venom_blade", 2, 0), P("hourglass", 3, 0), P("poison_vial", 3, 1), P("whetstone", 3, 2), P("throwing_axes", 4, 0), P("tar_flask", 4, 2)))),
            E("forest_ogre", "Forest Ogre", EnemyTier.Normal, 3, "Huge weapons",
                S("thunder_hammer", "greataxe", "war_totem", "healing_potion", "iron_helm", "amulet_of_vigor"),
                (6, L(P("thunder_hammer", 0, 0), P("healing_potion", 2, 0), P("war_totem", 2, 1), P("greataxe", 3, 0), P("iron_helm", 5, 0), P("amulet_of_vigor", 5, 1)))),
            E("wild_hunt_knight", "Wild Hunt Knight", EnemyTier.Elite, 3, "Hunt trophies",
                S("berserker_axe", "greataxe", "battle_standard", "whetstone", "spiked_shield", "phoenix_feather"),
                (6, L(P("berserker_axe", 0, 0), P("iron_helm", 1, 0), P("battle_standard", 1, 1), P("greataxe", 2, 0), P("whetstone", 4, 0), P("ring_of_haste", 4, 1), P("healing_potion", 4, 2), P("spiked_shield", 5, 0), P("amulet_of_vigor", 5, 2)))),
            E("elder_druid", "Elder Druid", EnemyTier.Elite, 3, "Ancient relics",
                S("frost_ring", "hourglass", "fire_staff", "ember_gem", "soul_lantern", "crown_of_kings", "dragonbone_bow"),
                (6, L(P("frost_ring", 0, 0), P("hourglass", 0, 1), P("mend_ring", 0, 2), P("fire_staff", 1, 0), P("ember_gem", 2, 0), P("holy_water", 2, 2), P("soul_lantern", 3, 0), P("tar_flask", 3, 2), P("dragonbone_bow", 4, 0), P("quiver", 5, 0)))),
            E("heartwood_ancient", "Heartwood Ancient", EnemyTier.Boss, 3, "The forest's heart",
                S("oaken_club", "root_snare", "heartwood", "phoenix_feather", "crown_of_kings", "tree_sap", "mend_ring"),
                (6, L(P("oaken_club", 0, 0), P("oaken_club", 2, 0), P("mend_ring", 4, 0), P("heartwood", 5, 0), P("tree_sap", 4, 1), P("heartwood", 5, 1), P("phoenix_feather", 0, 2), P("tree_sap", 1, 2), P("crown_of_kings", 2, 2), P("root_snare", 3, 2), P("amulet_of_vigor", 5, 2)))),

            // ================= Added later (kept at the end: the map picks by index) =================
            // Act 2: a fire caster, a healer, a fight built around the Vampire Tooth, and an elite around the Horse + Iron Band.
            E("charcoal_burner", "Charcoal Burner", EnemyTier.Normal, 2, "Fire",
                S("fire_staff", "ember_gem", "fire_bomb", "soul_lantern", "tar_flask", "throwing_axes"),
                (5, L(P("fire_staff", 0, 0), P("ember_gem", 1, 0), P("fire_staff", 2, 0), P("ember_gem", 3, 0),
                    P("fire_bomb", 3, 1), P("tar_flask", 3, 2), P("soul_lantern", 4, 0)))),
            E("herbalist", "Herbalist", EnemyTier.Normal, 2, "Herbs & remedies",
                S("tree_sap", "mend_ring", "holy_water", "blood_blade", "healing_potion", "gnarled_branch"),
                (5, L(P("blood_blade", 0, 0), P("mend_ring", 1, 0), P("tree_sap", 1, 1), P("holy_water", 1, 2), P("gnarled_branch", 2, 0),
                    P("tree_sap", 3, 0), P("healing_potion", 3, 1)))),
            E("vampire_bats", "Vampire Bats", EnemyTier.Normal, 2, "Bites & blood",
                S("vampire_tooth", "wolf_fang", "boar_tusk", "hunters_trophy", "wolf_tail"),
                (5, L(P("wolf_fang", 0, 0), P("vampire_tooth", 1, 0), P("wolf_fang", 2, 0), P("hunters_trophy", 1, 1),
                    P("wolf_tail", 3, 0), P("boar_tusk", 3, 1), P("vampire_tooth", 4, 1)))),
            E("mounted_bandit", "Mounted Bandit", EnemyTier.Elite, 2, "Horse & clubs",
                S("horse", "iron_band", "oaken_club", "spear", "flail", "iron_helm"),
                (5, L(P("spear", 0, 0), P("horse", 1, 0), P("iron_band", 1, 2), P("iron_helm", 2, 2), P("oaken_club", 3, 0), P("iron_band", 3, 2),
                    P("tree_sap", 4, 2)))),
            // Act 3: an elite around the Ballista + Metal Polish (armour triggers), and a fight around the Scabbard.
            E("siege_crew", "Siege Crew", EnemyTier.Elite, 3, "Siege engines",
                S("ballista", "metal_polish", "battle_standard", "buckler", "iron_helm", "spiked_shield", "wooden_shield"),
                (6, L(P("ballista", 0, 0), P("battle_standard", 2, 0), P("metal_polish", 2, 2), P("buckler", 3, 0), P("iron_helm", 3, 2),
                    P("spiked_shield", 5, 0), P("wooden_shield", 4, 2)))),
            E("swordmaster", "Swordmaster", EnemyTier.Normal, 3, "Blades",
                S("scabbard", "iron_sword", "greataxe", "whetstone", "berserker_axe", "iron_helm"),
                (6, L(P("iron_sword", 0, 0), P("scabbard", 1, 0), P("whetstone", 1, 2), P("greataxe", 2, 0), P("scabbard", 4, 0),
                    P("iron_helm", 4, 2), P("berserker_axe", 5, 0)))),
        };

        public static EnemyDef Get(string id) =>
            All.FirstOrDefault(e => e.Id == id) ?? throw new ArgumentException($"Unknown enemy id: {id}");
    }
}

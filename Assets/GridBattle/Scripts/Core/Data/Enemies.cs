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
        /// <summary>Circle of the Inferno (0 = the dark wood) it guards; the map picks enemies by act and circle.</summary>
        public int Circle;
        /// <summary>Short loot-theme label shown on the path card ("Drops: …").</summary>
        public string Theme;
        /// <summary>Item ids used when generating loadouts for widths without a handcrafted one.</summary>
        public string[] Pool;
        /// <summary>Handcrafted loadouts by grid width; other widths are generated from Pool.</summary>
        public Dictionary<int, PlacedItem[]> Loadouts = new Dictionary<int, PlacedItem[]>();
        /// <summary>Item ids always offered in the loot after beating this enemy (event rewards).</summary>
        public string[] ExtraLoot = Array.Empty<string>();
        /// <summary>Primitive model used in the battle scene.</summary>
        public BodyType Body;
        /// <summary>
        /// Fixed HP, set in the Encounter Editor. 0 = scale with the map (<see cref="Run.EnemyHp(RunState, EnemyTier)"/>).
        /// On a group it replaces the members' summed pool.
        /// </summary>
        public int Hp;
        /// <summary>
        /// A group encounter: the enemy ids fought together (repeats allowed, e.g. two she-wolves). Each keeps its own
        /// grid and they share one HP pool (the sum of theirs). Empty for a single enemy.
        /// </summary>
        public string[] Members = Array.Empty<string>();
        public bool IsGroup => Members != null && Members.Length > 0;
    }

    // Act 1: the Inferno. The dark wood through circle 6 are fought at 3 wide, circle 7 at 4 (the grid grows after
    // the Dis fight) and circles 8–9 plus Lucifer at 5 (it grows again after Geryon). Every enemy is handcrafted at
    // its width, and always uses it (Run.EnemyWidth), whatever the player's grid; Pool is only for an encounter
    // with no loadout.
    public static class Enemies
    {
        private static PlacedItem P(string id, int x, int y = 0) => new PlacedItem(id, x, y);
        private static PlacedItem[] L(params PlacedItem[] items) => items;

        private static EnemyDef E(string id, string name, EnemyTier tier, int circle, string theme, string[] pool,
            params (int width, PlacedItem[] items)[] loadouts)
        {
            var e = new EnemyDef { Id = id, Name = name, Tier = tier, Acts = new[] { 1 }, Circle = circle, Theme = theme, Pool = pool };
            foreach (var (w, items) in loadouts) e.Loadouts[w] = items;
            e.Body = BodyOf(id);
            return e;
        }

        /// <summary>A group encounter of other enemies (see <see cref="EnemyDef.Members"/>).</summary>
        private static EnemyDef Group(string id, string name, EnemyTier tier, int circle, string theme, params string[] members) =>
            new EnemyDef { Id = id, Name = name, Tier = tier, Acts = new[] { 1 }, Circle = circle, Theme = theme, Pool = Array.Empty<string>(), Members = members };

        private static EnemyDef WithHp(EnemyDef e, int hp) { e.Hp = hp; return e; }

        private static BodyType BodyOf(string id)
        {
            switch (id)
            {
                case "leopard": case "lion": case "she_wolf": case "cerberus": case "centaur": case "wild_boar": case "ciacco": return BodyType.Beast;
                case "minos": case "plutus": case "minotaur": case "giant": case "lucifer":
                case "gate_demon": case "hypocrite": case "nimrod": return BodyType.Brute;
                case "furies": case "harpy": case "geryon": case "hornets": return BodyType.Flyer;
                default: return BodyType.Humanoid;
            }
        }

        /// <summary>Items always offered after beating this enemy.</summary>
        private static EnemyDef Gift(EnemyDef e, params string[] ids) { e.ExtraLoot = ids; return e; }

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
            // ---------------- the dark wood (circle 0): the three beasts ----------------
            E("leopard", "The Leopard", EnemyTier.Normal, 0, "Quick claws",
                S("leopard_claw", "whetstone", "she_wolf_hide"),
                (3, L(P("leopard_claw", 0, 0), P("whetstone", 1, 0)))),
            E("lion", "The Lion", EnemyTier.Normal, 0, "Fang & buckler",
                S("lions_fang", "pilgrims_buckler", "leopard_claw"),
                (3, L(P("lions_fang", 0), P("pilgrims_buckler", 1, 0)))),
            E("she_wolf", "The She-Wolf", EnemyTier.Normal, 0, "Thorns & hide",
                S("thorn_of_the_dark_wood", "she_wolf_hide", "leopard_claw"),
                (3, L(P("thorn_of_the_dark_wood", 0), P("she_wolf_hide", 1, 0), P("leopard_claw", 2, 0)))),

            // ---------------- Acheron & Limbo (circle 1) ----------------
            E("charon", "Charon", EnemyTier.Normal, 1, "The ferryman\u2019s oar",
                S("charons_oar", "pilgrims_buckler", "centurion_helm", "pilgrims_staff"),
                (3, L(P("charons_oar", 0), P("pilgrims_buckler", 1, 0), P("centurion_helm", 1, 2)))),
            E("virtuous_pagan", "Virtuous Pagan", EnemyTier.Normal, 1, "Legion arms",
                S("legion_gladius", "roman_scutum", "centurion_helm", "whetstone"),
                (3, L(P("legion_gladius", 0), P("roman_scutum", 1, 0), P("whetstone", 1, 2)))),

            // ---------------- circle 2: Lust ----------------
            E("minos", "Minos", EnemyTier.Normal, 2, "The judge\u2019s tail",
                S("minos_tail", "sparking_dagger", "infernal_gale", "centurion_helm"),
                (3, L(P("minos_tail", 0), P("sparking_dagger", 1, 0), P("infernal_gale", 1, 2)))),

            // ---------------- circle 3: Gluttony ----------------
            E("cerberus", "Cerberus", EnemyTier.Normal, 3, "Three heads",
                S("cerberus_collar", "rain_of_filth", "centurion_helm", "lions_fang"),
                (3, L(P("cerberus_collar", 0, 0), P("centurion_helm", 0, 2), P("rain_of_filth", 1, 0), P("lions_fang", 2)))),

            // ---------------- circle 4: Greed ----------------
            E("plutus", "Plutus", EnemyTier.Normal, 4, "Boulders & hoards",
                S("hoarders_boulder", "sulphurous_sledge", "plutus_hoard", "centurion_helm", "pilgrims_buckler"),
                (3, L(P("hoarders_boulder", 0, 0), P("plutus_hoard", 2, 0), P("centurion_helm", 0, 2)))),

            // ---------------- circle 5: Wrath, and the gate of Dis ----------------
            // The Messenger of Heaven opens the gate of Dis after the Styx is crossed: the wand is always offered.
            Gift(E("phlegyas", "Phlegyas", EnemyTier.Normal, 5, "Wrath & mire",
                S("flail_of_the_wrathful", "mire_caked_mail", "pilgrims_staff", "charons_oar"),
                (3, L(P("flail_of_the_wrathful", 0), P("mire_caked_mail", 1, 0), P("pilgrims_staff", 2)))), "messengers_wand"),

            // ---------------- circle 6: Heresy ----------------
            E("furies", "The Furies", EnemyTier.Elite, 6, "Lash & gaze",
                S("furys_lash", "medusas_gaze", "ember_of_the_tombs", "tomb_brand", "desert_sands"),
                (3, L(P("furys_lash", 0), P("medusas_gaze", 1, 0), P("ember_of_the_tombs", 1, 2)))),
            E("heretic", "Heretic", EnemyTier.Normal, 6, "Burning tombs",
                S("tomb_brand", "ember_of_the_tombs", "iron_door_of_dis", "rain_of_fire", "legion_gladius"),
                (3, L(P("tomb_brand", 0), P("ember_of_the_tombs", 1, 0), P("iron_door_of_dis", 1, 1), P("rain_of_fire", 2, 0)))),

            // ---------------- circle 7: Violence (width 4) ----------------
            E("minotaur", "The Minotaur", EnemyTier.Normal, 7, "Horns",
                S("minotaur_horn", "lions_fang", "pilgrims_buckler", "centurion_helm", "she_wolf_hide"),
                (4, L(P("minotaur_horn", 0, 0), P("centurion_helm", 0, 2), P("lions_fang", 1), P("pilgrims_buckler", 2, 0), P("she_wolf_hide", 3, 0)))),
            E("centaur", "Centaur of Phlegethon", EnemyTier.Normal, 7, "Bows",
                S("chirons_longbow", "hunters_bow", "hunters_quiver", "lions_fang"),
                (4, L(P("chirons_longbow", 0, 0), P("hunters_quiver", 0, 2), P("lions_fang", 2), P("hunters_bow", 3)))),
            E("harpy", "Harpy", EnemyTier.Normal, 7, "Talons & boughs",
                S("harpy_talons", "bleeding_bough", "she_wolf_hide", "thorn_of_the_dark_wood"),
                (4, L(P("harpy_talons", 0, 0), P("thorn_of_the_dark_wood", 1), P("bleeding_bough", 2), P("she_wolf_hide", 3, 0)))),
            E("capaneus", "Capaneus", EnemyTier.Normal, 7, "Defiance under fire",
                S("capaneus_blade", "rain_of_fire", "desert_sands", "sparking_dagger", "centurion_helm"),
                (4, L(P("capaneus_blade", 0), P("rain_of_fire", 1, 0), P("desert_sands", 1, 1), P("sparking_dagger", 2, 0), P("centurion_helm", 3, 0)))),
            E("geryon", "Geryon", EnemyTier.Elite, 7, "Venomous sting",
                S("geryons_sting", "sulphur_gem", "bleeding_bough", "mire_caked_mail", "rain_of_filth", "minotaur_horn"),
                (4, L(P("geryons_sting", 0, 0), P("sulphur_gem", 0, 2), P("bleeding_bough", 1), P("mire_caked_mail", 2, 0),
                    P("rain_of_filth", 2, 2), P("minotaur_horn", 3, 0)))),

            // ---------------- circle 8: Fraud (width 5) ----------------
            E("malebranche", "Malebranche", EnemyTier.Normal, 8, "Hooks & pitch",
                S("malebranche_hook", "barbariccias_trumpet", "pitch_of_malebolge", "bolgia_falchion", "sulphur_gem"),
                (5, L(P("malebranche_hook", 0), P("barbariccias_trumpet", 1, 0), P("pitch_of_malebolge", 1, 2), P("bolgia_falchion", 2),
                    P("sulphur_gem", 3, 0), P("malebranche_hook", 4)))),
            E("thief", "Thief", EnemyTier.Normal, 8, "Serpents & flame",
                S("serpent_of_the_thieves", "sparking_dagger", "sulphur_gem", "tongue_of_flame", "leaden_cloak", "pitch_of_malebolge"),
                (5, L(P("serpent_of_the_thieves", 0, 0), P("sulphur_gem", 0, 2), P("pitch_of_malebolge", 1, 0), P("sparking_dagger", 2, 0),
                    P("tongue_of_flame", 3, 0), P("leaden_cloak", 4, 0)))),

            // ---------------- circle 9: Treachery (width 5) ----------------
            E("giant", "Ephialtes the Giant", EnemyTier.Elite, 9, "Cudgel & horn",
                S("giants_cudgel", "nimrods_horn", "chirons_longbow", "centurion_helm", "frost_of_antenora", "hoarders_boulder"),
                (5, L(P("giants_cudgel", 0), P("nimrods_horn", 2, 0), P("centurion_helm", 2, 2), P("chirons_longbow", 3, 0), P("frost_of_antenora", 3, 2)))),
            E("traitor", "Traitor of Cocytus", EnemyTier.Normal, 9, "Ice shards",
                S("shard_of_cocytus", "frozen_tears_of_ptolomea", "frost_of_antenora", "bolgia_falchion", "leaden_cloak"),
                (5, L(P("shard_of_cocytus", 0, 0), P("frozen_tears_of_ptolomea", 0, 2), P("frozen_tears_of_ptolomea", 1, 0), P("frost_of_antenora", 1, 2),
                    P("bolgia_falchion", 2), P("leaden_cloak", 3, 0), P("centurion_helm", 3, 2)))),
            E("lucifer", "Lucifer", EnemyTier.Boss, 9, "The frozen king",
                S("breath_of_lucifer", "crown_of_three_faces", "frozen_tears_of_ptolomea", "shard_of_cocytus", "frost_of_antenora", "centurion_helm"),
                (5, L(P("breath_of_lucifer", 0), P("crown_of_three_faces", 1, 0), P("frozen_tears_of_ptolomea", 1, 1), P("frost_of_antenora", 1, 2),
                    P("breath_of_lucifer", 2), P("shard_of_cocytus", 3, 0), P("centurion_helm", 3, 2), P("breath_of_lucifer", 4)))),

            // ---------------- group encounters (several enemies, one shared HP pool) ----------------
            WithHp(Group("wolf_pack", "Wolf Pack", EnemyTier.Normal, 2, "Thorns & hide", "she_wolf", "she_wolf"), 75), // two wolves would be 154 at Lust

            Group("harpy_flock", "Harpy Flock", EnemyTier.Normal, 7, "Talons & boughs", "harpy", "harpy"),

            // ---------------- added 2026-12-22, so no enemy repeats within a run ----------------
            // the dark wood
            E("wild_boar", "The Wild Boar", EnemyTier.Normal, 0, "Tusk & hide",
                S("lions_fang", "she_wolf_hide"),
                (3, L(P("lions_fang", 0, 0), P("she_wolf_hide", 1, 0)))),
            E("poacher", "Poacher of the Wood", EnemyTier.Normal, 0, "Bow & quiver",
                S("hunters_bow", "hunters_quiver"),
                (3, L(P("hunters_bow", 0, 0), P("hunters_quiver", 1, 0)))),
            E("lost_pilgrim", "The Lost Pilgrim", EnemyTier.Normal, 0, "Staff & rags",
                S("pilgrims_staff", "virgils_laurel", "rags"),
                (3, L(P("pilgrims_staff", 0, 0), P("virgils_laurel", 1, 0), P("rags", 1, 1)))),
            // Acheron & Limbo
            E("hornets", "Hornets of the Vestibule", EnemyTier.Normal, 1, "Stings",
                S("thorn_of_the_dark_wood", "hunters_bow"),
                (3, L(P("thorn_of_the_dark_wood", 0, 0), P("hunters_bow", 1, 0)))),
            E("hector", "Hector of Troy", EnemyTier.Normal, 1, "Spear & scutum",
                S("lions_fang", "roman_scutum", "centurion_helm"),
                (3, L(P("lions_fang", 0, 0), P("roman_scutum", 1, 0), P("centurion_helm", 1, 2)))),
            E("penthesilea", "Penthesilea", EnemyTier.Normal, 1, "Amazon bow",
                S("hunters_bow", "hunters_quiver", "pilgrims_buckler", "centurion_helm"),
                (3, L(P("hunters_bow", 0, 0), P("hunters_quiver", 1, 0), P("pilgrims_buckler", 1, 1), P("centurion_helm", 2, 0)))),
            // Lust
            E("cleopatra", "Cleopatra", EnemyTier.Normal, 2, "Asp & storm",
                S("thorn_of_the_dark_wood", "infernal_gale", "sparking_dagger"),
                (3, L(P("thorn_of_the_dark_wood", 0, 0), P("infernal_gale", 1, 1), P("sparking_dagger", 2, 0)))),
            // Gluttony
            E("ciacco", "Ciacco the Hog", EnemyTier.Normal, 3, "Filth & rags",
                S("lions_fang", "rain_of_filth", "rags", "thorn_of_the_dark_wood"),
                (3, L(P("lions_fang", 0, 0), P("rain_of_filth", 1, 0), P("rags", 1, 1), P("thorn_of_the_dark_wood", 2, 0)))),
            // Greed
            E("spendthrift", "The Spendthrift", EnemyTier.Normal, 4, "Sledge & shield",
                S("sulphurous_sledge", "pilgrims_buckler", "centurion_helm", "rags"),
                (3, L(P("sulphurous_sledge", 0, 0), P("pilgrims_buckler", 2, 0), P("centurion_helm", 0, 2), P("rags", 1, 2)))),
            // Wrath
            E("argenti", "Filippo Argenti", EnemyTier.Normal, 5, "Flail & fury",
                S("flail_of_the_wrathful", "sparking_dagger", "centurion_helm", "lions_fang"),
                (3, L(P("flail_of_the_wrathful", 0, 0), P("sparking_dagger", 1, 0), P("centurion_helm", 1, 2), P("lions_fang", 2, 0)))),
            // Heresy
            E("farinata", "Farinata", EnemyTier.Normal, 6, "Tomb iron",
                S("tomb_brand", "iron_door_of_dis", "ember_of_the_tombs", "legion_gladius"),
                (3, L(P("tomb_brand", 0, 0), P("iron_door_of_dis", 1, 0), P("ember_of_the_tombs", 1, 2), P("legion_gladius", 2, 0)))),
            E("gate_demon", "Demon of the Gate", EnemyTier.Normal, 6, "Lash & hoard",
                S("minos_tail", "plutus_hoard", "rain_of_fire", "furys_lash"),
                (3, L(P("minos_tail", 0, 0), P("plutus_hoard", 1, 0), P("rain_of_fire", 1, 2), P("furys_lash", 2, 0)))),
            E("medusa", "Medusa", EnemyTier.Elite, 6, "Gaze & venom",
                S("medusas_gaze", "desert_sands", "thorn_of_the_dark_wood"),
                (3, L(P("medusas_gaze", 0, 0), P("desert_sands", 0, 2), P("thorn_of_the_dark_wood", 2, 0)))),
            // Violence
            E("pier", "Pier della Vigna", EnemyTier.Normal, 7, "Bleeding boughs",
                S("bleeding_bough", "thorn_of_the_dark_wood", "she_wolf_hide", "virgils_laurel"),
                (4, L(P("bleeding_bough", 0, 0), P("thorn_of_the_dark_wood", 1, 0), P("bleeding_bough", 2, 0), P("she_wolf_hide", 3, 0), P("virgils_laurel", 3, 2)))),
            E("usurer", "The Usurer", EnemyTier.Normal, 7, "Purse & burning sand",
                S("plutus_hoard", "centurion_helm", "sulphurous_sledge", "rain_of_fire", "ember_of_the_tombs", "phlegethon_blade"),
                (4, L(P("plutus_hoard", 0, 0), P("centurion_helm", 0, 2), P("sulphurous_sledge", 1, 0), P("rain_of_fire", 1, 2), P("ember_of_the_tombs", 2, 2), P("phlegethon_blade", 3, 0)))),
            // Fraud
            E("hypocrite", "The Hypocrite", EnemyTier.Normal, 8, "Lead & boulders",
                S("leaden_cloak", "centurion_helm", "hoarders_boulder", "infernal_gale", "flail_of_the_wrathful", "bolgia_falchion"),
                (5, L(P("leaden_cloak", 0, 0), P("centurion_helm", 0, 2), P("hoarders_boulder", 1, 0), P("infernal_gale", 1, 2), P("flail_of_the_wrathful", 3, 0), P("bolgia_falchion", 4, 0)))),
            E("ulysses", "Ulysses", EnemyTier.Normal, 8, "Flame & bow",
                S("tomb_brand", "tongue_of_flame", "hunters_quiver", "hunters_bow", "centurion_helm", "bolgia_falchion"),
                (5, L(P("tomb_brand", 0, 0), P("tongue_of_flame", 1, 0), P("hunters_quiver", 1, 2), P("hunters_bow", 2, 0), P("centurion_helm", 3, 0), P("bolgia_falchion", 4, 0)))),
            E("bertran", "Bertran de Born", EnemyTier.Normal, 8, "Blades of discord",
                S("bolgia_falchion", "whetstone", "iron_door_of_dis", "phlegethon_blade"),
                (5, L(P("bolgia_falchion", 0, 0), P("whetstone", 1, 0), P("bolgia_falchion", 2, 0), P("iron_door_of_dis", 3, 0), P("phlegethon_blade", 4, 0)))),
            E("alchemist", "The Alchemist", EnemyTier.Normal, 8, "Sulphur & poison",
                S("pitch_of_malebolge", "sulphurous_sledge", "rain_of_filth", "centurion_helm", "plutus_hoard", "bleeding_bough"),
                (5, L(P("pitch_of_malebolge", 0, 0), P("sulphurous_sledge", 1, 0), P("rain_of_filth", 1, 2), P("centurion_helm", 2, 2), P("plutus_hoard", 3, 0), P("bleeding_bough", 4, 0)))),
            // Treachery
            E("ugolino", "Count Ugolino", EnemyTier.Normal, 9, "Gnawing teeth",
                S("lions_fang", "frost_of_antenora", "frozen_tears_of_ptolomea", "centurion_helm", "bolgia_falchion", "phlegethon_blade", "furys_lash"),
                (5, L(P("lions_fang", 0, 0), P("frost_of_antenora", 1, 0), P("frozen_tears_of_ptolomea", 1, 1), P("centurion_helm", 1, 2), P("bolgia_falchion", 2, 0), P("phlegethon_blade", 3, 0), P("furys_lash", 4, 0)))),
            E("bocca", "Bocca degli Abati", EnemyTier.Normal, 9, "Ice & hooks",
                S("shard_of_cocytus", "frost_of_antenora", "malebranche_hook", "iron_door_of_dis", "frozen_tears_of_ptolomea", "furys_lash", "bolgia_falchion"),
                (5, L(P("shard_of_cocytus", 0, 0), P("frost_of_antenora", 0, 2), P("malebranche_hook", 1, 0), P("iron_door_of_dis", 2, 0), P("frozen_tears_of_ptolomea", 2, 2), P("furys_lash", 3, 0), P("bolgia_falchion", 4, 0)))),
            E("nimrod", "Nimrod", EnemyTier.Elite, 9, "Horn & bows",
                S("nimrods_horn", "chirons_longbow", "hunters_quiver", "hunters_bow", "plutus_hoard", "centurion_helm"),
                (5, L(P("nimrods_horn", 0, 0), P("chirons_longbow", 1, 0), P("hunters_quiver", 1, 2), P("hunters_quiver", 2, 2), P("hunters_bow", 3, 0), P("plutus_hoard", 4, 0), P("centurion_helm", 4, 2)))),
        };

        public static EnemyDef Get(string id) =>
            All.FirstOrDefault(e => e.Id == id) ?? throw new ArgumentException($"Unknown enemy id: {id}");
    }
}

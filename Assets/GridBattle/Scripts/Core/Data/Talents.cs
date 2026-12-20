// Loadout talents (design note 20): passive bonuses unlocked by Camp Level (lifetime XP) that are on only while the
// grid meets their condition. Swapping items switches them on and off; nothing is bought.
using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    public enum TalentLine { Shield, SwordAndBoard, Sword, LoneSword, Variety }

    /// <summary>What every active talent adds up to for one battle.</summary>
    public sealed class TalentMods
    {
        /// <summary>+ shield on Shield items' shield actions.</summary>
        public int ShieldBonus;
        /// <summary>Damage Shield items deal to the enemy each time they fire.</summary>
        public int ShieldBash;
        /// <summary>+ damage on Blade weapons.</summary>
        public int BladeDamage;
        /// <summary>Bleed Blade weapons apply each time they fire.</summary>
        public int BladeBleed;
        /// <summary>+ damage on every Weapon.</summary>
        public int WeaponDamage;

        public bool Any => ShieldBonus + ShieldBash + BladeDamage + BladeBleed + WeaponDamage > 0;
    }

    public sealed class TalentDef
    {
        public string Id, Name, Condition, Effect;
        /// <summary>Two-character label for the character panel's talent squares.</summary>
        public string Short => Talents.ShortCodes.TryGetValue(Id, out var c) ? c : Name.Substring(0, 2);
        public TalentLine Line;
        /// <summary>Camp Level that unlocks it (1–3).</summary>
        public int Level;
        /// <summary>Talents whose conditions must also hold (the arrows in the sketch).</summary>
        public string[] Parents = Array.Empty<string>();
        /// <summary>The condition on its own; null reason when met.</summary>
        public Func<Loadout, string> Check;
        public Action<TalentMods> Apply;
        /// <summary>Column and row in the camp's talent chart.</summary>
        public int Col => Level - 1;
        public int Row;
    }

    /// <summary>A grid read once for talent checks: which items are weapons (deal damage), Blades (Slashing weapons), Shields and armour.</summary>
    public sealed class Loadout
    {
        public readonly List<(PlacedItem p, ItemDef d, CellRect r)> Items;
        public Loadout(ItemGrid grid, DefLookup getDef)
        {
            Items = (grid?.items ?? new List<PlacedItem>()).Select(p => (p, getDef(p.defId), GridMath.RectOf(p, getDef))).ToList();
        }
        public IEnumerable<(PlacedItem p, ItemDef d, CellRect r)> Where(Func<ItemDef, bool> f) => Items.Where(i => f(i.d));
        public static bool IsWeapon(ItemDef d) => d.DealsDamage;
        public static bool IsBlade(ItemDef d) => d.DealsDamage && d.HasTag(Tag.Slashing);
        public static bool IsShield(ItemDef d) => d.HasTag(Tag.Shield);
        public static bool IsArmour(ItemDef d) => d.HasTag(Tag.Defensive);
        public int Count(Func<ItemDef, bool> f) => Items.Count(i => f(i.d));

        /// <summary>A weapon's type for Variety: Ranged, Slashing, Piercing, Blunt, else Elemental, Divine or Other.</summary>
        public static string WeaponType(ItemDef d) =>
            d.HasTag(Tag.Ranged) ? "Ranged" : d.HasTag(Tag.Slashing) ? "Slashing" : d.HasTag(Tag.Piercing) ? "Piercing" :
            d.HasTag(Tag.Blunt) ? "Blunt" : d.HasTag(Tag.Elemental) ? "Elemental" : d.HasTag(Tag.Divine) ? "Divine" : "Other";

        /// <summary>Groups of the matching items that touch each other edge to edge.</summary>
        public List<List<(PlacedItem p, ItemDef d, CellRect r)>> Groups(Func<ItemDef, bool> f)
        {
            var left = Where(f).ToList();
            var groups = new List<List<(PlacedItem p, ItemDef d, CellRect r)>>();
            while (left.Count > 0)
            {
                var g = new List<(PlacedItem p, ItemDef d, CellRect r)> { left[0] };
                left.RemoveAt(0);
                for (int i = 0; i < g.Count; i++)
                    for (int j = left.Count - 1; j >= 0; j--)
                        if (GridMath.Adjacent(g[i].r, left[j].r)) { g.Add(left[j]); left.RemoveAt(j); }
                groups.Add(g);
            }
            return groups;
        }

        /// <summary>Most different weapon types among weapons that touch (directly or through other weapons).</summary>
        public int AdjacentWeaponTypes() =>
            Groups(IsWeapon).Select(g => g.Select(i => WeaponType(i.d)).Distinct().Count()).DefaultIfEmpty(0).Max();
    }

    public struct TalentStatus
    {
        public TalentDef Def;
        /// <summary>Camp Level is high enough.</summary>
        public bool Unlocked;
        /// <summary>Unlocked, and its condition and every parent's hold.</summary>
        public bool Active;
        /// <summary>Why it's off (null when active).</summary>
        public string Reason;
    }

    public static class Talents
    {
        /// <summary>Lifetime XP needed for Camp Level 1, 2 and 3.</summary>
        public static readonly int[] LevelXp = { 0, 15, 40 };
        public static int MaxLevel => LevelXp.Length;

        public static int LevelFor(int lifetimeXp)
        {
            int lv = 1;
            for (int i = 1; i < LevelXp.Length; i++) if (lifetimeXp >= LevelXp[i]) lv = i + 1;
            return lv;
        }

        /// <summary>XP needed for the next Camp Level, or null at max.</summary>
        public static int? NextLevelXp(int lifetimeXp)
        {
            int lv = LevelFor(lifetimeXp);
            return lv < MaxLevel ? LevelXp[lv] : (int?)null;
        }

        private static TalentDef T(string id, string name, TalentLine line, int level, int row, string condition, string effect,
            Func<Loadout, string> check, Action<TalentMods> apply, params string[] parents) =>
            new TalentDef { Id = id, Name = name, Line = line, Level = level, Row = row, Condition = condition, Effect = effect,
                Check = check, Apply = apply, Parents = parents };

        private static string Need(bool ok, string reason) => ok ? null : reason;

        private static (PlacedItem p, ItemDef d, CellRect r)? OnlyWeapon(Loadout l)
        {
            var w = l.Where(Loadout.IsWeapon).ToList();
            return w.Count == 1 ? w[0] : ((PlacedItem, ItemDef, CellRect)?)null;
        }

        public static readonly TalentDef[] All =
        {
            // Shield line
            T("has_shield", "Has a Shield", TalentLine.Shield, 1, 0, "A Shield item in your grid", "Shield items give +1 shield",
                l => Need(l.Count(Loadout.IsShield) >= 1, "No Shield item"), m => m.ShieldBonus += 1),
            T("no_weapons", "No Weapons", TalentLine.Shield, 2, 0, "No items that deal damage", "Shield items give +2 shield",
                l => Need(l.Count(Loadout.IsWeapon) == 0, "You have a Weapon"), m => m.ShieldBonus += 2, "has_shield"),
            T("three_shields", "Three Shields", TalentLine.Shield, 3, 0, "3 or more Shield items", "Shield items give +3 shield",
                l => Need(l.Count(Loadout.IsShield) >= 3, "Fewer than 3 Shield items"), m => m.ShieldBonus += 3, "no_weapons"),
            // Sword & Board: needs both level 1 talents
            T("sword_and_board", "Sword and Board", TalentLine.SwordAndBoard, 2, 1, "Your only weapon is a Blade (Slashing) and your only Defensive item is a Shield",
                "Shield items also deal 2 damage when they fire; Blades +2 damage",
                l =>
                {
                    var w = OnlyWeapon(l);
                    if (w == null || !Loadout.IsBlade(w.Value.d)) return "Needs exactly one Weapon, a Blade";
                    var a = l.Where(Loadout.IsArmour).ToList();
                    return Need(a.Count == 1 && Loadout.IsShield(a[0].d), "Needs exactly one Shield and no Armour");
                },
                m => { m.ShieldBash += 2; m.BladeDamage += 2; }, "has_shield", "has_sword"),
            // Sword line
            T("has_sword", "Has a Blade", TalentLine.Sword, 1, 2, "A Slashing weapon in your grid", "Blades +1 damage",
                l => Need(l.Count(Loadout.IsBlade) >= 1, "No Blade"), m => m.BladeDamage += 1),
            T("two_blades", "Paired Blades", TalentLine.Sword, 2, 2, "2 Blades next to each other", "Blades apply 1 Bleed when they fire",
                l => Need(l.Groups(Loadout.IsBlade).Any(g => g.Count >= 2), "No 2 Blades next to each other"), m => m.BladeBleed += 1, "has_sword"),
            T("three_blades", "Blade Wall", TalentLine.Sword, 3, 2, "3 Blades touching", "Blades apply 2 more Bleed when they fire",
                l => Need(l.Groups(Loadout.IsBlade).Any(g => g.Count >= 3), "No 3 Blades touching"), m => m.BladeBleed += 2, "two_blades"),
            // Lone sword, off Has a Blade
            T("lone_blade", "Lone Blade", TalentLine.LoneSword, 2, 3, "Your only weapon is a Blade (Slashing), and no Defensive item", "Blades +2 damage",
                l =>
                {
                    var w = OnlyWeapon(l);
                    if (w == null || !Loadout.IsBlade(w.Value.d)) return "Needs exactly one Weapon, a Blade";
                    return Need(l.Count(Loadout.IsArmour) == 0, "You have a Shield or Armour");
                },
                m => m.BladeDamage += 2, "has_sword"),
            T("wide_blade", "Wide Blade", TalentLine.LoneSword, 3, 3, "A Blade at least 2 tiles wide", "Blades +3 damage",
                l => Need(l.Where(Loadout.IsBlade).Any(i => i.r.W >= 2), "No Blade 2 tiles wide"), m => m.BladeDamage += 3, "lone_blade"),
            // Variety
            T("two_types", "Versatile", TalentLine.Variety, 1, 4, "2 different weapon types", "All Weapons +1 damage",
                l => Need(l.Where(Loadout.IsWeapon).Select(i => Loadout.WeaponType(i.d)).Distinct().Count() >= 2, "Fewer than 2 weapon types"),
                m => m.WeaponDamage += 1),
            T("three_types", "Arsenal", TalentLine.Variety, 2, 4, "3 different weapon types touching", "All Weapons +2 damage",
                l => Need(l.AdjacentWeaponTypes() >= 3, "No 3 weapon types touching"), m => m.WeaponDamage += 2, "two_types"),
            T("four_types", "Armoury", TalentLine.Variety, 3, 4, "4 different weapon types touching", "All Weapons +3 damage",
                l => Need(l.AdjacentWeaponTypes() >= 4, "No 4 weapon types touching"), m => m.WeaponDamage += 3, "three_types"),
        };

        public static readonly Dictionary<string, string> ShortCodes = new Dictionary<string, string>
        {
            { "has_shield", "Sh" },
            { "no_weapons", "NW" },
            { "three_shields", "3S" },
            { "sword_and_board", "SB" },
            { "has_sword", "Bl" },
            { "two_blades", "2B" },
            { "three_blades", "3B" },
            { "lone_blade", "LB" },
            { "wide_blade", "WB" },
            { "two_types", "2T" },
            { "three_types", "3T" },
            { "four_types", "4T" },
        };

        public static TalentDef Get(string id) => All.FirstOrDefault(t => t.Id == id);

        /// <summary>Every talent with whether it's unlocked and on for this grid.</summary>
        public static List<TalentStatus> Status(ItemGrid grid, int campLevel, DefLookup getDef)
        {
            var l = new Loadout(grid, getDef ?? Items.Lookup);
            var own = All.ToDictionary(t => t.Id, t => t.Check(l));
            var result = new Dictionary<string, TalentStatus>();
            TalentStatus Of(TalentDef t)
            {
                if (result.TryGetValue(t.Id, out var s)) return s;
                string reason = t.Level > campLevel ? $"Unlocks at Camp Level {t.Level}" : own[t.Id];
                if (reason == null)
                    foreach (var p in t.Parents)
                    {
                        var ps = Of(Get(p));
                        if (!ps.Active) { reason = ps.Unlocked ? $"Needs {ps.Def.Name}: {ps.Reason}" : $"Needs {ps.Def.Name}"; break; }
                    }
                s = new TalentStatus { Def = t, Unlocked = t.Level <= campLevel, Active = reason == null, Reason = reason };
                result[t.Id] = s;
                return s;
            }
            return All.Select(Of).ToList();
        }

        /// <summary>The sum of the active talents' bonuses for a battle with this grid.</summary>
        public static TalentMods ForBattle(ItemGrid grid, int campLevel, DefLookup getDef)
        {
            var m = new TalentMods();
            if (campLevel <= 0) return m;
            foreach (var s in Status(grid, campLevel, getDef)) if (s.Active) s.Def.Apply(m);
            return m;
        }
    }
}

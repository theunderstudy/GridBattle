using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GridBattle.Content
{
    /// <summary>
    /// Every item and encounter the game uses, in order (shops, loot and the map roll by index).
    /// Lives at Resources/GameDatabase so the game can load it at startup.
    /// </summary>
    [CreateAssetMenu(menuName = "GridBattle/Game Database", fileName = "GameDatabase")]
    public class GameDatabase : ScriptableObject
    {
        public const string ResourcePath = "GameDatabase";

        public List<ItemAsset> items = new List<ItemAsset>();
        public List<EnemyAsset> enemies = new List<EnemyAsset>();
        [Tooltip("The skill tree players spend XP on during a run.")] public SkillTreeAsset skillTree;
        [Tooltip("The player's drop table: general loot and merchant stock by circle.")] public DropTableAsset dropTable;

        public static GameDatabase Load() => Resources.Load<GameDatabase>(ResourcePath);

        /// <summary>Make the game use this database's items and encounters.</summary>
        public void Apply()
        {
            Items.Load(items.Where(i => i != null).Select(i => i.ToDef()));
            Enemies.Load(enemies.Where(e => e != null).Select(e => e.ToDef()));
            if (skillTree != null) Skills.Load(skillTree.ToDefs());
            if (dropTable != null) DropTables.Load(dropTable.ToDefs());
        }

        /// <summary>Load and apply the database if there is one; otherwise the built-in content stays. Returns whether one was applied.</summary>
        public static bool ApplyIfPresent()
        {
            var db = Load();
            if (db == null || db.items.Count == 0) return false;
            db.Apply();
            return true;
        }
    }
}

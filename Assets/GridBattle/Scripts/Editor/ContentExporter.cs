using System.Collections.Generic;
using System.IO;
using System.Linq;
using GridBattle.Content;
using UnityEditor;
using UnityEngine;

namespace GridBattle.EditorTools
{
    /// <summary>Creates and maintains the item / encounter data assets and the GameDatabase.</summary>
    public static class ContentExporter
    {
        public const string Root = "Assets/GridBattle/Data";
        public const string ItemFolder = Root + "/Items";
        public const string EncounterFolder = Root + "/Encounters";
        public const string DatabasePath = "Assets/GridBattle/Resources/GameDatabase.asset";
        public const string DropTablePath = Root + "/DropTable.asset";

        [MenuItem("GridBattle/Content/Rebuild Assets From Built-in Content")]
        private static void RebuildMenu()
        {
            if (!EditorUtility.DisplayDialog("Rebuild content assets",
                    "Overwrite every item and encounter asset with the built-in content from Items.cs and Enemies.cs?\n\n" +
                    "Edits you made in the assets will be lost. Extra assets you created are kept.", "Overwrite", "Cancel")) return;
            Export();
        }

        [MenuItem("GridBattle/Content/Add Missing Assets To Database")]
        private static void SyncMenu()
        {
            var db = LoadOrCreateDatabase();
            int added = Sync(db);
            Debug.Log($"GridBattle: added {added} asset(s) to the GameDatabase.");
        }

        [MenuItem("GridBattle/Content/Select Database")]
        private static void SelectDatabase() => Selection.activeObject = LoadOrCreateDatabase();

        /// <summary>Write the built-in items and encounters to assets (keeping existing GUIDs) and list them in the database in built-in order.</summary>
        public static GameDatabase Export()
        {
            EnsureFolder(ItemFolder);
            EnsureFolder(EncounterFolder);
            var db = LoadOrCreateDatabase();

            var items = new Dictionary<string, ItemAsset>();
            foreach (var def in Items.Defaults)
            {
                var a = LoadOrCreate<ItemAsset>($"{ItemFolder}/{def.Id}.asset");
                a.CopyFrom(def);
                EditorUtility.SetDirty(a);
                items[def.Id] = a;
            }
            var enemies = new List<EnemyAsset>();
            var enemyById = new Dictionary<string, EnemyAsset>();
            foreach (var def in Enemies.Defaults)
            {
                var a = LoadOrCreate<EnemyAsset>($"{EncounterFolder}/{def.Id}.asset");
                enemyById[def.Id] = a;
                enemies.Add(a);
            }
            // Second pass, so groups can point at members defined after them.
            foreach (var def in Enemies.Defaults)
            {
                var a = enemyById[def.Id];
                a.CopyFrom(def, id => items[id], id => enemyById[id]);
                EditorUtility.SetDirty(a);
            }

            var table = LoadOrCreate<DropTableAsset>(DropTablePath);
            table.CopyFrom(DropTables.Defaults, id => items.TryGetValue(id, out var a) ? a : null);
            EditorUtility.SetDirty(table);
            db.dropTable = table;

            // Built-in content first, in built-in order (shops and the map roll by index); then any extra assets.
            var extraItems = db.items.Where(i => i != null && !items.ContainsKey(i.id)).ToList();
            var extraEnemies = db.enemies.Where(e => e != null && !enemies.Contains(e)).ToList();
            db.items = Items.Defaults.Select(d => items[d.Id]).Concat(extraItems).ToList();
            db.enemies = enemies.Concat(extraEnemies).ToList();
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            return db;
        }

        /// <summary>The drop table asset, created from the built-in table (and linked to the database) if there is none yet.</summary>
        public static DropTableAsset LoadOrCreateDropTable()
        {
            var db = LoadOrCreateDatabase();
            var table = db.dropTable != null ? db.dropTable : AssetDatabase.LoadAssetAtPath<DropTableAsset>(DropTablePath);
            if (table == null)
            {
                EnsureFolder(Root);
                table = LoadOrCreate<DropTableAsset>(DropTablePath);
                var byId = db.items.Where(i => i != null).GroupBy(i => i.id).ToDictionary(g => g.Key, g => g.First());
                table.CopyFrom(DropTables.Defaults, id => byId.TryGetValue(id, out var a) ? a : null);
                EditorUtility.SetDirty(table);
            }
            if (db.dropTable != table) { db.dropTable = table; EditorUtility.SetDirty(db); }
            AssetDatabase.SaveAssets();
            return table;
        }

        public static GameDatabase LoadOrCreateDatabase()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db != null) return db;
            EnsureFolder(Path.GetDirectoryName(DatabasePath).Replace('\\', '/'));
            db = ScriptableObject.CreateInstance<GameDatabase>();
            AssetDatabase.CreateAsset(db, DatabasePath);
            return db;
        }

        /// <summary>Append item / encounter assets that exist in the project but aren't in the database.</summary>
        public static int Sync(GameDatabase db)
        {
            Undo.RecordObject(db, "Sync GameDatabase");
            int added = 0;
            foreach (var a in FindAll<ItemAsset>()) if (!db.items.Contains(a)) { db.items.Add(a); added++; }
            foreach (var a in FindAll<EnemyAsset>()) if (!db.enemies.Contains(a)) { db.enemies.Add(a); added++; }
            db.items.RemoveAll(i => i == null);
            db.enemies.RemoveAll(e => e == null);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            return added;
        }

        public static IEnumerable<T> FindAll<T>() where T : Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name).Select(g => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g))).Where(a => a != null);

        public static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}

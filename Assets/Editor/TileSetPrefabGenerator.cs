using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HollowHost.Editor
{
    [InitializeOnLoad]
    public static class TileSetPrefabGenerator
    {
        private const string PrefabRootDir = "Assets/Prefabs/TileSets";
        private const string DarkBack1Texture = "Assets/Sprites/TileSets/Dark-Back1.png";
        private const string DarkBack2Texture = "Assets/Sprites/TileSets/Dark-Back2.png";

        static TileSetPrefabGenerator()
        {
            EditorApplication.delayCall += CheckAndGenerate;
        }

        [MenuItem("Tools/TileSets/Generate All Prefabs")]
        public static void ForceGeneratePrefabs()
        {
            GenerateAllPrefabs(true);
        }

        private static void CheckAndGenerate()
        {
            string db1Dir = Path.Combine(PrefabRootDir, "Dark-Back1");
            string db2Dir = Path.Combine(PrefabRootDir, "Dark-Back2");

            bool needsGen = !Directory.Exists(db1Dir) || !Directory.Exists(db2Dir) ||
                            Directory.GetFiles(db1Dir, "*.prefab").Length == 0 ||
                            Directory.GetFiles(db2Dir, "*.prefab").Length == 0;

            if (needsGen)
            {
                GenerateAllPrefabs(false);
            }
        }

        public static void GenerateAllPrefabs(bool force)
        {
            Debug.Log("[TileSetPrefabGenerator] Starting Prefab generation from sliced TileSets...");

            // Ensure directories exist
            EnsureDir("Assets/Prefabs");
            EnsureDir(PrefabRootDir);
            EnsureDir(Path.Combine(PrefabRootDir, "Dark-Back1"));
            EnsureDir(Path.Combine(PrefabRootDir, "Dark-Back2"));

            int created1 = ProcessTexture(DarkBack1Texture, Path.Combine(PrefabRootDir, "Dark-Back1"), force);
            int created2 = ProcessTexture(DarkBack2Texture, Path.Combine(PrefabRootDir, "Dark-Back2"), force);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[TileSetPrefabGenerator] Completed! Created {created1} Dark-Back1 prefabs and {created2} Dark-Back2 prefabs (Total: {created1 + created2}).");
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }

        private static int ProcessTexture(string texturePath, string targetDir, bool force)
        {
            // Force reimport texture so Unity processes any meta file changes
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(texturePath);
            var sprites = assets.OfType<Sprite>().OrderBy(s => s.name).ToList();

            if (sprites.Count == 0)
            {
                Debug.LogWarning($"[TileSetPrefabGenerator] No sprites found at {texturePath}. Ensure TextureImporter is set to Multiple mode.");
                return 0;
            }

            int count = 0;
            foreach (Sprite sprite in sprites)
            {
                string prefabPath = $"{targetDir}/{sprite.name}.prefab".Replace("\\", "/");

                if (!force && File.Exists(prefabPath))
                {
                    continue;
                }

                GameObject go = new GameObject(sprite.name);

                // Add SpriteRenderer
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;

                // Determine if this sprite should have a PolygonCollider2D
                // Ground, platforms, islands, ramps, stairs, walls, traps and structures
                bool isSolid = sprite.name.Contains("Ground") ||
                               sprite.name.Contains("Platform") ||
                               sprite.name.Contains("Island") ||
                               sprite.name.Contains("Slope") ||
                               sprite.name.Contains("Ramp") ||
                               sprite.name.Contains("Stair") ||
                               sprite.name.Contains("Wall") ||
                               sprite.name.Contains("Cliff") ||
                               sprite.name.Contains("Bridge") ||
                               sprite.name.Contains("Trap") ||
                               sprite.name.Contains("Ledge");

                if (isSolid)
                {
                    PolygonCollider2D poly = go.AddComponent<PolygonCollider2D>();
                    // Auto-fit collider to sprite physics shape if available
                    if (sprite.GetPhysicsShapeCount() > 0)
                    {
                        poly.pathCount = sprite.GetPhysicsShapeCount();
                        var points = new System.Collections.Generic.List<Vector2>();
                        for (int i = 0; i < poly.pathCount; i++)
                        {
                            points.Clear();
                            sprite.GetPhysicsShape(i, points);
                            poly.SetPath(i, points.ToArray());
                        }
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                UnityEngine.Object.DestroyImmediate(go);
                count++;
            }

            return count;
        }
    }
}

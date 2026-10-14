using UnityEngine;
using UnityEditor;

namespace HollowHost.Editor
{
    public static class GiantSpriteAnalyzer
    {
        [MenuItem("Tools/Giant/Analyze Pixel Bounds")]
        public static void Analyze()
        {
            AnalyzeTexture("Assets/Sprites/Giant/GiantWalk.png", 0, 2304, 768, 768);
            AnalyzeTexture("Assets/Sprites/Giant/GiantNock.png", 0, 4608, 768, 768);
            AnalyzeTexture("Assets/Sprites/Giant/GiantShortRange.png", 0, 4608, 768, 768);
            AnalyzeTexture("Assets/Sprites/Giant/GiantLongRange.png", 0, 4608, 768, 768);
        }

        private static void AnalyzeTexture(string path, int startX, int startY, int w, int h)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            bool wasReadable = importer.isReadable;
            if (!wasReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null)
            {
                Debug.LogError("Failed to load: " + path);
                return;
            }

            int minX = w, maxX = 0, minY = h, maxY = 0;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = tex.GetPixel(startX + x, startY + y);
                    if (c.a > 0.05f)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            int charWidth = maxX >= minX ? maxX - minX + 1 : 0;
            int charHeight = maxY >= minY ? maxY - minY + 1 : 0;

            Debug.Log($"<color=cyan>[Analyzer] {System.IO.Path.GetFileName(path)}</color>: Non-empty rect in cell: X=[{minX}..{maxX}] (w={charWidth}), Y=[{minY}..{maxY}] (h={charHeight}). Feet Y from cell bottom = {minY}, Head Y from cell bottom = {maxY}");

            if (!wasReadable)
            {
                importer.isReadable = false;
                importer.SaveAndReimport();
            }
        }
    }
}

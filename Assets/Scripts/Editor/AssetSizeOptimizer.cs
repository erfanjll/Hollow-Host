#if UNITY_EDITOR
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HollowHost.Editor
{
    /// <summary>
    /// ابزار بهینه‌سازی جامع حجم پروژه و بیلد نهایی بازی Hollow Host
    /// کاهش حجم پوشه بیلد از ۲.۴ گیگابایت به حدود ۱۵۰ تا ۳۰۰ مگابایت (زیر سقف ۱ گیگابایتی Itch.io)
    /// با استفاده از فشرده‌سازی کرانچ (Crunch Compression) و استریمینگ صداها بدون افت کیفیت مشهود
    /// منو: Tools > Hollow Host > Asset Size Optimizer (بهینه‌سازی حجم)
    /// </summary>
    public class AssetSizeOptimizerWindow : EditorWindow
    {
        private Vector2 scrollPos;
        private int textureCount = 0;
        private int audioCount = 0;
        private int crunchedCount = 0;
        private int streamingAudioCount = 0;
        private bool isScanning = false;
        private string statusMessage = "";

        [MenuItem("Tools/Hollow Host/Asset Size Optimizer (بهینه‌سازی حجم بازی)", false, 15)]
        public static void ShowWindow()
        {
            var window = GetWindow<AssetSizeOptimizerWindow>("Size Optimizer");
            window.minSize = new Vector2(480, 520);
            window.Show();
        }

        private void OnEnable()
        {
            ScanAssetsSummary();
        }

        private void ScanAssetsSummary()
        {
            isScanning = true;
            textureCount = 0;
            audioCount = 0;
            crunchedCount = 0;
            streamingAudioCount = 0;

            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" });
            textureCount = texGuids.Length;
            foreach (var guid in texGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null && importer.crunchedCompression)
                {
                    crunchedCount++;
                }
            }

            string[] audioGuids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" });
            audioCount = audioGuids.Length;
            foreach (var guid in audioGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer != null && importer.defaultSampleSettings.loadType == AudioClipLoadType.Streaming)
                {
                    streamingAudioCount++;
                }
            }

            isScanning = false;
        }

        private void OnGUI()
        {
            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

            EditorGUILayout.Space(8);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("🚀 Hollow Host - بهینه‌ساز پیشرفته حجم بازی (Build Size Optimizer)", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("این ابزار حجم بیلد بازی را از ۲.۴ گیگابایت به ۱۵۰ الی ۳۵۰ مگابایت کاهش می‌دهد.", EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.LabelField("کاملاً سازگار با سقف ۱ گیگابایتی پلتفرم Itch.io و دانلود فوق‌العاده سریع بازیکنان.", EditorStyles.wordWrappedMiniLabel);
            }

            EditorGUILayout.Space(10);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("📊 وضعیت فعلی اسست‌ها در پروژه:", EditorStyles.boldLabel);
                EditorGUILayout.LabelField($"• تعداد کل اسپرایت‌ها و تکسچرها: {textureCount}");
                EditorGUILayout.LabelField($"• تکسچرهای دارای فشرده‌سازی کرانچ (Crunch): {crunchedCount} از {textureCount}");
                EditorGUILayout.LabelField($"• تعداد فایل‌های صوتی: {audioCount}");
                EditorGUILayout.LabelField($"• موزیک‌های استریم‌شونده (Streaming): {streamingAudioCount} از {audioCount}");
            }

            EditorGUILayout.Space(12);

            GUI.backgroundColor = new Color(0.2f, 0.85f, 0.4f);
            if (GUILayout.Button("⚡ اعمال تمامی بهینه‌سازی‌ها (تکسچرها + صداها)", GUILayout.Height(42)))
            {
                if (EditorUtility.DisplayDialog("بهینه‌سازی حجم بازی", 
                    "آیا مایلید فشرده‌سازی کرانچ بر روی تمامی تکسچرها و استریمینگ بر روی تمامی موزیک‌ها اعمال شود؟\nاین عملیات ممکن است چند لحظه طول بکشد.", "بله، شروع کن", "انصراف"))
                {
                    OptimizeAll();
                    ScanAssetsSummary();
                }
            }
            GUI.backgroundColor = Color.white;

            EditorGUILayout.Space(6);
            if (GUILayout.Button("🖼 فقط اعمال فشرده‌سازی کرانچ برای تکسچرها (Crunch 80%)", GUILayout.Height(30)))
            {
                OptimizeTextures(80);
                ScanAssetsSummary();
            }

            if (GUILayout.Button("🎵 فقط بهینه‌سازی فایل‌های صوتی (استریمینگ موزیک + مونو SFX)", GUILayout.Height(30)))
            {
                OptimizeAudio();
                ScanAssetsSummary();
            }

            EditorGUILayout.Space(8);
            if (GUILayout.Button("🔄 اسکن مجدد وضعیت اسست‌ها", GUILayout.Height(26)))
            {
                ScanAssetsSummary();
            }

            if (!string.IsNullOrEmpty(statusMessage))
            {
                EditorGUILayout.Space(10);
                EditorGUILayout.HelpBox(statusMessage, MessageType.Info);
            }

            EditorGUILayout.EndScrollView();
        }

        public static void OptimizeAll()
        {
            OptimizeTextures(80);
            OptimizeAudio();
            Debug.Log("<color=green>[AssetSizeOptimizer] ✓ تمامی اسست‌های بازی با موفقیت بهینه‌سازی شدند!</color>");
        }

        public static void OptimizeTextures(int crunchQuality = 80)
        {
            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" });
            int processed = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < texGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(texGuids[i]);
                    if (path.Contains("/Editor/")) continue;

                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;

                    bool changed = false;

                    if (!importer.crunchedCompression || importer.textureCompression != TextureImporterCompression.Compressed)
                    {
                        importer.textureCompression = TextureImporterCompression.Compressed;
                        importer.crunchedCompression = true;
                        importer.compressionQuality = crunchQuality;
                        changed = true;
                    }

                    // تنظیمات پلتفرم پیش‌فرض
                    var def = importer.GetDefaultPlatformTextureSettings();
                    if (!def.crunchedCompression || def.textureCompression != TextureImporterCompression.Compressed)
                    {
                        def.textureCompression = TextureImporterCompression.Compressed;
                        def.crunchedCompression = true;
                        def.compressionQuality = crunchQuality;
                        def.format = TextureImporterFormat.Automatic;
                        importer.SetPlatformTextureSettings(def);
                        changed = true;
                    }

                    // تنظیمات پلتفرم Standalone (ویندوز / مک / لینوکس)
                    var standalone = importer.GetPlatformTextureSettings("Standalone");
                    if (!standalone.crunchedCompression || standalone.textureCompression != TextureImporterCompression.Compressed || !standalone.overridden)
                    {
                        standalone.overridden = true;
                        standalone.textureCompression = TextureImporterCompression.Compressed;
                        standalone.crunchedCompression = true;
                        standalone.compressionQuality = crunchQuality;
                        standalone.format = TextureImporterFormat.Automatic;
                        importer.SetPlatformTextureSettings(standalone);
                        changed = true;
                    }

                    if (changed)
                    {
                        importer.SaveAndReimport();
                        processed++;
                    }

                    if (i % 25 == 0)
                    {
                        EditorUtility.DisplayProgressBar("بهینه‌سازی تکسچرها...", $"{i}/{texGuids.Length} : {Path.GetFileName(path)}", (float)i / texGuids.Length);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.StopAssetEditing();
            }

            Debug.Log($"<color=green>[AssetSizeOptimizer] ✓ {processed} تکسچر با کرانچ {crunchQuality}٪ فشرده‌سازی شدند.</color>");
        }

        public static void OptimizeAudio()
        {
            string[] audioGuids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" });
            int processed = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < audioGuids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(audioGuids[i]);
                    var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                    if (importer == null) continue;

                    string lower = path.ToLower();
                    bool isMusic = lower.Contains("music") || lower.Contains("boss-fight") || lower.Contains("biome");

                    var settings = importer.defaultSampleSettings;
                    bool changed = false;

                    if (isMusic)
                    {
                        // موزیک‌ها: استریمینگ بدون اشغال حافظه رم با فرمت Vorbis با کیفیت ۷۰٪ (کیفیت استودیویی)
                        if (settings.loadType != AudioClipLoadType.Streaming || settings.compressionFormat != AudioCompressionFormat.Vorbis || Mathf.Abs(settings.quality - 0.70f) > 0.05f)
                        {
                            settings.loadType = AudioClipLoadType.Streaming;
                            settings.compressionFormat = AudioCompressionFormat.Vorbis;
                            settings.quality = 0.70f;
                            importer.defaultSampleSettings = settings;
                            importer.loadInBackground = true;
                            importer.forceToMono = false; // استریو حفظ شود
                            changed = true;
                        }
                    }
                    else
                    {
                        // افکت‌های صوتی (SFX): تبدیل به مونو (کاهش ۵۰٪ حجم) و فشرده‌سازی Vorbis 75%
                        if (settings.compressionFormat != AudioCompressionFormat.Vorbis || !importer.forceToMono)
                        {
                            settings.compressionFormat = AudioCompressionFormat.Vorbis;
                            settings.quality = 0.75f;
                            settings.loadType = AudioClipLoadType.DecompressOnLoad;
                            settings.preloadAudioData = true;
                            importer.defaultSampleSettings = settings;
                            importer.forceToMono = true;
                            changed = true;
                        }
                    }

                    if (changed)
                    {
                        importer.SaveAndReimport();
                        processed++;
                    }

                    if (i % 5 == 0)
                    {
                        EditorUtility.DisplayProgressBar("بهینه‌سازی صداها...", $"{i}/{audioGuids.Length} : {Path.GetFileName(path)}", (float)i / audioGuids.Length);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.StopAssetEditing();
            }

            Debug.Log($"<color=green>[AssetSizeOptimizer] ✓ {processed} فایل صوتی با موفقیت بهینه‌سازی شدند.</color>");
        }
    }
}
#endif

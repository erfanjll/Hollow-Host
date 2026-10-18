#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using HollowHost.UI;
using System.IO;

namespace HollowHost.EditorScripts
{
    [CustomEditor(typeof(VideoCutsceneManager))]
    public class VideoCutsceneEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox(
                "🎬 سیستم کات‌سین ویدیویی پیوسته (Seamless Video Cutscene)\n" +
                "این کامپوننت ویدیوی ورودی را با فید نرم از سیاهی پخش کرده و مانع از دیده شدن هرگونه هازارد، فریم خالی یا پرش تصویر می‌شود.\n" +
                "ویدیوی خود (.mp4) را داخل پوشه Assets/Videos قرار دهید و در فیلد Video Clip درگ کنید.",
                MessageType.Info);

            EditorGUILayout.Space(5);

            DrawDefaultInspector();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("ابزارهای کمکی کات‌سین:", EditorStyles.boldLabel);

            var manager = (VideoCutsceneManager)target;

            if (GUILayout.Button("🎬 ایجاد / بازسازی کامل ساختار UI کات‌سین", GUILayout.Height(32)))
            {
                Undo.RecordObject(manager.gameObject, "Setup Cutscene UI");
                manager.EnsureUIHierarchy();
                EditorUtility.SetDirty(manager);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
                Debug.Log("<color=green>[VideoCutsceneEditor]</color> ساختار UI کات‌سین با موفقیت ایجاد و به‌روز شد.");
            }

            if (GUILayout.Button("📁 باز کردن پوشه ویدیوها (Assets/Videos/)", GUILayout.Height(28)))
            {
                OpenVideosFolder();
            }
        }

        [MenuItem("Tools/Hollow Host/🎬 ایجاد یا اتصال کات‌سین در صحنه فعلی")]
        public static void SetupCutsceneInActiveScene()
        {
            VideoCutsceneManager existing = Object.FindAnyObjectByType<VideoCutsceneManager>();
            GameObject cutsceneObj;

            if (existing != null)
            {
                cutsceneObj = existing.gameObject;
                Debug.Log("<color=cyan>[VideoCutsceneEditor]</color> آبجکت کات‌سین از قبل در صحنه وجود دارد.");
            }
            else
            {
                cutsceneObj = new GameObject("Cutscene_Manager");
                Undo.RegisterCreatedObjectUndo(cutsceneObj, "Create Cutscene Manager");
                existing = cutsceneObj.AddComponent<VideoCutsceneManager>();
            }

            existing.EnsureUIHierarchy();

            // بررسی خودکار برای پیدا کردن آبجکت‌های هازارد/باس در صحنه جهت غیرفعال‌سازی در حین فیلم
            GameObject bossObj = GameObject.Find("frame_0001_0");
            if (bossObj != null)
            {
                SerializedObject so = new SerializedObject(existing);
                SerializedProperty prop = so.FindProperty("objectsToDisableDuringCutscene");
                if (prop != null && prop.arraySize == 0)
                {
                    prop.arraySize = 1;
                    prop.GetArrayElementAtIndex(0).objectReferenceValue = bossObj;
                    so.ApplyModifiedProperties();
                    Debug.Log("<color=yellow>[VideoCutsceneEditor]</color> آبجکت " + bossObj.name + " به عنوان آبجکت غیرفعال حین کات‌سین تنظیم شد.");
                }
            }

            Selection.activeGameObject = cutsceneObj;
            EditorUtility.SetDirty(cutsceneObj);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(cutsceneObj.scene);

            Debug.Log("<color=green>[VideoCutsceneEditor]</color> کات‌سین با موفقیت در صحنه ایجاد شد و آماده دریافت فیلم است!");
        }

        [MenuItem("Tools/Hollow Host/📁 باز کردن پوشه ویدیوها")]
        public static void OpenVideosFolder()
        {
            string path = Path.Combine(Application.dataPath, "Videos");
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
                AssetDatabase.Refresh();
            }

            Object folderAsset = AssetDatabase.LoadAssetAtPath<Object>("Assets/Videos");
            if (folderAsset != null)
            {
                Selection.activeObject = folderAsset;
                EditorGUIUtility.PingObject(folderAsset);
            }
            else
            {
                EditorUtility.RevealInFinder(path);
            }
        }
    }
}
#endif

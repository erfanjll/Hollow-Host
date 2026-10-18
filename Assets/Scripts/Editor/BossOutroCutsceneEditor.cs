#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using HollowHost.UI;
using HollowHost.AI;
using System.IO;

namespace HollowHost.EditorScripts
{
    [CustomEditor(typeof(BossOutroCutsceneManager))]
    public class BossOutroCutsceneEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox(
                "🏆 کات‌سین پایان نبرد پس از شکست باس (Boss Outro Cutscene)\n" +
                "این کامپوننت با شکست یا ناک‌اوت شدن باس، صفحه را فید مشکی کرده و فیلم پایانی را پخش می‌کند، سپس با فید نرم به سین منو (سین M) یا هر سین دلخواه بازمی‌گردد.\n" +
                "برای استفاده در هر سین (مثل امیر یا عرفان)، کافیست این آبجکت را در آن سین قرار دهید و ویدیوی دلخواه را به آن متصل کنید.",
                MessageType.Info);

            EditorGUILayout.Space(5);

            DrawDefaultInspector();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("ابزارهای کمکی کات‌سین باس:", EditorStyles.boldLabel);

            var manager = (BossOutroCutsceneManager)target;

            if (GUILayout.Button("🎬 ایجاد / بازسازی کامل ساختار UI کات‌سین", GUILayout.Height(32)))
            {
                Undo.RecordObject(manager.gameObject, "Setup Boss Outro UI");
                manager.EnsureUIHierarchy();
                Canvas c = manager.GetComponentInChildren<Canvas>(true);
                if (c != null) c.gameObject.SetActive(false);
                EditorUtility.SetDirty(manager);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
                Debug.Log("<color=green>[BossOutroCutsceneEditor]</color> ساختار UI کات‌سین خروج باس با موفقیت ایجاد و به‌روز شد.");
            }

            if (Application.isPlaying)
            {
                GUI.backgroundColor = new Color(0.3f, 1f, 0.4f);
                if (GUILayout.Button("⚡ تست فوری اجرای کات‌سین شکست باس (Play Mode)", GUILayout.Height(30)))
                {
                    manager.TriggerOutroCutscene();
                }
                GUI.backgroundColor = Color.white;
            }

            if (GUILayout.Button("📁 باز کردن پوشه ویدیوها (Assets/Videos/)", GUILayout.Height(28)))
            {
                VideoCutsceneEditor.OpenVideosFolder();
            }
        }

        [MenuItem("Tools/Hollow Host/🏆 ایجاد یا اتصال کات‌سین مرگ باس در صحنه فعلی")]
        public static void SetupBossOutroInActiveScene()
        {
            BossOutroCutsceneManager existing = Object.FindAnyObjectByType<BossOutroCutsceneManager>();
            GameObject outroObj;

            if (existing != null)
            {
                outroObj = existing.gameObject;
                Debug.Log("<color=cyan>[BossOutroCutsceneEditor]</color> آبجکت کات‌سین خروج از قبل در این صحنه وجود دارد.");
            }
            else
            {
                outroObj = new GameObject("Boss_Outro_Cutscene");
                Undo.RegisterCreatedObjectUndo(outroObj, "Create Boss Outro Cutscene");
                existing = outroObj.AddComponent<BossOutroCutsceneManager>();
            }

            existing.EnsureUIHierarchy();
            Canvas childCanvas = existing.GetComponentInChildren<Canvas>(true);
            if (childCanvas != null)
            {
                childCanvas.gameObject.SetActive(false);
            }

            // جستجوی خودکار برای اتصال به BossAI موجود در این صحنه
            BossAI boss = Object.FindAnyObjectByType<BossAI>();
            if (boss != null)
            {
                SerializedObject so = new SerializedObject(existing);
                SerializedProperty prop = so.FindProperty("targetBoss");
                if (prop != null)
                {
                    prop.objectReferenceValue = boss;
                    so.ApplyModifiedProperties();
                    Debug.Log("<color=green>[BossOutroCutsceneEditor]</color> باس موجود در این صحنه (" + boss.name + ") به صورت خودکار متصل شد.");
                }
            }

            // تنظیم نام صحنه فعلی در فیلد Target Scene Name
            string currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(currentScene))
            {
                SerializedObject so = new SerializedObject(existing);
                SerializedProperty prop = so.FindProperty("targetSceneName");
                if (prop != null)
                {
                    prop.stringValue = currentScene;
                    so.ApplyModifiedProperties();
                }
            }

            Selection.activeGameObject = outroObj;
            EditorUtility.SetDirty(outroObj);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(outroObj.scene);

            Debug.Log("<color=green>[BossOutroCutsceneEditor]</color> سیستم کات‌سین شکست باس در این صحنه با موفقیت تنظیم شد!");
        }
    }
}
#endif

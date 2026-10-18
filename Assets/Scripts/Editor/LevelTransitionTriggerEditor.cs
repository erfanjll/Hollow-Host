#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using HollowHost.Environment;

namespace HollowHost.Editor
{
    [CustomEditor(typeof(LevelTransitionTrigger))]
    [CanEditMultipleObjects]
    public class LevelTransitionTriggerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            LevelTransitionTrigger trigger = (LevelTransitionTrigger)target;

            // باکس اختصاصی و برجسته تست سریع بایوم بدون کشتن انمی‌ها
            EditorGUILayout.Space(6);
            Color originalBg = GUI.backgroundColor;
            GUI.backgroundColor = trigger.BypassEnemyRequirement ? new Color(0.35f, 0.95f, 0.4f, 1f) : new Color(1f, 0.85f, 0.35f, 1f);

            EditorGUILayout.BeginVertical("box");
            GUI.backgroundColor = originalBg;

            EditorGUILayout.LabelField("⚡ تست سریع بایوم تریگر (Quick Biome Test)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("با فعال کردن این گزینه یا فشردن دکمه زیر، نیازی به کشتن انمی‌های قبل از مرحله نیست و تریگر بایوم بلافاصله با ورود پلیر باز می‌شود.", MessageType.Info);

            EditorGUI.BeginChangeCheck();
            bool newBypass = EditorGUILayout.ToggleLeft(" تیک باز شدن بدون انمی‌ها (Bypass Enemies)", trigger.BypassEnemyRequirement, EditorStyles.boldLabel);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(trigger, "Toggle Bypass Enemy Requirement");
                trigger.BypassEnemyRequirement = newBypass;
                EditorUtility.SetDirty(trigger);
            }

            EditorGUILayout.Space(4);
            string btnText = trigger.BypassEnemyRequirement 
                ? "✅ تست سریع فعال است (نیاز به کشتن انمی‌ها غیرفعال شد)" 
                : "🔓 کلیک کنید: باز کردن تریگر بدون نیاز به کشتن انمی‌ها";

            if (GUILayout.Button(btnText, GUILayout.Height(32)))
            {
                Undo.RecordObject(trigger, "Toggle Bypass Enemy Requirement");
                trigger.BypassEnemyRequirement = !trigger.BypassEnemyRequirement;
                EditorUtility.SetDirty(trigger);
            }

            if (Application.isPlaying)
            {
                EditorGUILayout.Space(4);
                if (GUILayout.Button("🎬 تست فوری ترنزیشن بایوم همین حالا (Force Trigger Transition)", GUILayout.Height(28)))
                {
                    trigger.StartTransition();
                }
            }

            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);

            // رسم سایر فیلدهای استاندارد کامپوننت در اینسپکتور
            DrawDefaultInspector();
        }
    }
}
#endif

#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using HollowHost.AI;

namespace HollowHost.Editor
{
    [CustomEditor(typeof(GiantAI))]
    [CanEditMultipleObjects]
    public class GiantAIEditor : UnityEditor.Editor
    {
        private SerializedProperty giantLevelProp;
        private SerializedProperty autoSyncProp;
        private SerializedProperty meleeDamageProp;
        private SerializedProperty slamDamageProp;
        private SerializedProperty shockwaveDamageProp;

        private void OnEnable()
        {
            giantLevelProp = serializedObject.FindProperty("giantLevel");
            autoSyncProp = serializedObject.FindProperty("autoSyncDamageWithLevel");
            meleeDamageProp = serializedObject.FindProperty("meleeDamage");
            slamDamageProp = serializedObject.FindProperty("slamDamage");
            shockwaveDamageProp = serializedObject.FindProperty("shockwaveDamage");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            GiantAI giant = (GiantAI)target;

            // Stylish Header & Quick-Level Selector Banner
            DrawLevelHeader(giant);

            EditorGUILayout.Space(6);

            // Draw Default Inspector for full serialized controls and foldouts
            DrawDefaultInspector();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawLevelHeader(GiantAI giant)
        {
            if (giantLevelProp == null) return;

            GiantLevel currentLvl = (GiantLevel)giantLevelProp.intValue;
            if (currentLvl == 0) currentLvl = GiantLevel.Level1;

            Color oldBg = GUI.backgroundColor;

            // Determine banner color based on difficulty
            Color bannerColor = currentLvl switch
            {
                GiantLevel.Level1 => new Color(0.25f, 0.85f, 0.65f, 1f), // Soft Green / Teal (Easy)
                GiantLevel.Level2 => new Color(0.35f, 0.70f, 1.0f, 1f),  // Azure Blue (Standard)
                GiantLevel.Level3 => new Color(1.0f, 0.35f, 0.35f, 1f),  // Crimson Red (Hard)
                _ => Color.white
            };

            GUI.backgroundColor = bannerColor;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUI.backgroundColor = oldBg;

            // Title
            GUIStyle titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };

            string titleText = currentLvl switch
            {
                GiantLevel.Level1 => "★ Giant Enemy Level 1 (ضعیف‌تر: ۱۵ تا کمتر از پایه)",
                GiantLevel.Level2 => "★★ Giant Enemy Level 2 (حالت نرمال / پایه)",
                GiantLevel.Level3 => "★★★ Giant Enemy Level 3 (حالت سخت: ۱۵ تا بیشتر از پایه)",
                _ => $"Giant Enemy (Level {(int)currentLvl})"
            };

            EditorGUILayout.LabelField(titleText, titleStyle);

            // Current Stats Summary
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            string statsSummary = $"Melee: {meleeDamageProp.floatValue:F0}  |  Slam: {slamDamageProp.floatValue:F0}  |  Shockwave: {shockwaveDamageProp.floatValue:F0}";
            EditorGUILayout.LabelField(statsSummary, EditorStyles.miniBoldLabel, GUILayout.Width(280));
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(3);

            // Quick Switch Buttons (۱-کلیک برای تغییر لول)
            EditorGUILayout.BeginHorizontal();

            DrawLevelButton(GiantLevel.Level1, "Level 1 (-15)", currentLvl == GiantLevel.Level1);
            DrawLevelButton(GiantLevel.Level2, "Level 2 (Base)", currentLvl == GiantLevel.Level2);
            DrawLevelButton(GiantLevel.Level3, "Level 3 (+15)", currentLvl == GiantLevel.Level3);

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void DrawLevelButton(GiantLevel lvl, string label, bool isSelected)
        {
            Color oldBg = GUI.backgroundColor;
            if (isSelected)
            {
                GUI.backgroundColor = new Color(0.2f, 1.0f, 0.5f, 1f);
            }

            GUIStyle btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontStyle = isSelected ? FontStyle.Bold : FontStyle.Normal
            };

            if (GUILayout.Button(isSelected ? $"✔ {label}" : label, btnStyle, GUILayout.Height(24)))
            {
                foreach (var t in targets)
                {
                    if (t is GiantAI g)
                    {
                        Undo.RecordObject(g, $"Set Giant Level to {lvl}");
                        g.SetLevel(lvl, forceApply: true);
                        EditorUtility.SetDirty(g);
                        if (!Application.isPlaying)
                        {
                            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(g.gameObject.scene);
                        }
                    }
                }
                serializedObject.Update();
            }

            GUI.backgroundColor = oldBg;
        }
    }
}
#endif

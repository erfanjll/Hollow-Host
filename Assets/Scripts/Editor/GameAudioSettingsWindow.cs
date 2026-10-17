#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using HollowHost.Audio;

namespace HollowHost.Editor
{
    /// <summary>
    /// پنجره اختصاصی و راحت یونیتی برای تنظیم دستی و دقیق بلندی تمام صداهای بازی
    /// در دسترس از منوی: Tools > Hollow Host > Audio Settings (تنظیمات صدا)
    /// </summary>
    public class GameAudioSettingsWindow : EditorWindow
    {
        private Vector2 scrollPos;
        private GameAudioManager audioManager;

        [MenuItem("Tools/Hollow Host/Audio Settings (تنظیمات صدا)", false, 10)]
        public static void ShowWindow()
        {
            var window = GetWindow<GameAudioSettingsWindow>("Audio Settings");
            window.minSize = new Vector2(420, 560);
            window.Show();
        }

        private void OnEnable()
        {
            FindAudioManager();
        }

        private void FindAudioManager()
        {
            audioManager = FindAnyObjectByType<GameAudioManager>();
            if (audioManager == null && Application.isPlaying)
            {
                audioManager = GameAudioManager.Instance;
            }
        }

        private void OnGUI()
        {
            if (audioManager == null)
            {
                FindAudioManager();
            }

            EditorGUILayout.Space(8);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("🎮 Hollow Host - تنظیمات بلندی صداها (SFX)", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("تمام صداها را می‌توانید با اسلایدرهای زیر کم و زیاد کنید و ذخیره نمایید.", EditorStyles.miniLabel);
            }

            if (audioManager == null && !Application.isPlaying)
            {
                EditorGUILayout.HelpBox("شیء [GameAudioManager] در صحنه جاری لود نشده است. با کلیک بر روی دکمه زیر می‌توانید آن را در صحنه ایجاد کنید یا مستقیماً تنظیمات ذخیره‌شده را ادیت کنید.", MessageType.Info);
                if (GUILayout.Button("ایجاد [GameAudioManager] در صحنه", GUILayout.Height(30)))
                {
                    GameObject go = new GameObject("[GameAudioManager]");
                    audioManager = go.AddComponent<GameAudioManager>();
                    Undo.RegisterCreatedObjectUndo(go, "Create GameAudioManager");
                    Selection.activeGameObject = go;
                }
                EditorGUILayout.Space(6);
            }

            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

            // 1. Master Volume
            DrawSectionHeader("🔊 تنظیمات کلی (Master SFX)");
            float masterVol = audioManager != null ? audioManager.MasterVolumeMultiplier : PlayerPrefs.GetFloat("HH_MasterVolMultiplier", 0.85f);
            float newMasterVol = EditorGUILayout.Slider("ضریب بلندی کلی (Master Multiplier)", masterVol, 0f, 1f);
            if (audioManager != null) audioManager.MasterVolumeMultiplier = newMasterVol;
            EditorGUILayout.Space(8);

            // 2. Javelin Spear & Bomb
            DrawSectionHeader("🎯 تیغه و بمب ژاولین (Javelin & Bomb SFX)");
            DrawSlider("پرتاب تیغه سبک (Light Throw)", 
                () => audioManager != null ? audioManager.SpearThrowLightVolume : PlayerPrefs.GetFloat("HH_Vol_SpearLight", 0.11f),
                val => { if (audioManager != null) audioManager.SpearThrowLightVolume = val; PlayerPrefs.SetFloat("HH_Vol_SpearLight", val); });

            DrawSlider("پرتاب تیغه بمبی (Heavy Bomb Throw)", 
                () => audioManager != null ? audioManager.SpearThrowHeavyVolume : PlayerPrefs.GetFloat("HH_Vol_SpearHeavy", 0.13f),
                val => { if (audioManager != null) audioManager.SpearThrowHeavyVolume = val; PlayerPrefs.SetFloat("HH_Vol_SpearHeavy", val); });

            DrawSlider("💥 صدای انفجار بمب (Bomb Explosion)", 
                () => audioManager != null ? audioManager.BombSpearVolume : PlayerPrefs.GetFloat("HH_Vol_BombSpear", 0.12f),
                val => { if (audioManager != null) audioManager.BombSpearVolume = val; PlayerPrefs.SetFloat("HH_Vol_BombSpear", val); });

            DrawSlider("اصابت تیغه به هدف یا دیوار (Spear Hit)", 
                () => audioManager != null ? audioManager.SpearHitVolume : PlayerPrefs.GetFloat("HH_Vol_SpearHit", 0.12f),
                val => { if (audioManager != null) audioManager.SpearHitVolume = val; PlayerPrefs.SetFloat("HH_Vol_SpearHit", val); });
            EditorGUILayout.Space(8);

            // 3. Ran Katana
            DrawSectionHeader("⚔️ کاتانای ران (Ran Katana SFX)");
            DrawSlider("اتک سبک ۱ (Light Attack)", 
                () => audioManager != null ? audioManager.KatanaLightVolume : PlayerPrefs.GetFloat("HH_Vol_KatanaLight", 0.28f),
                val => { if (audioManager != null) audioManager.KatanaLightVolume = val; PlayerPrefs.SetFloat("HH_Vol_KatanaLight", val); });

            DrawSlider("اتک سنگین و اتک ۲ (Heavy / 2nd Strike)", 
                () => audioManager != null ? audioManager.KatanaHeavyVolume : PlayerPrefs.GetFloat("HH_Vol_KatanaHeavy", 0.35f),
                val => { if (audioManager != null) audioManager.KatanaHeavyVolume = val; PlayerPrefs.SetFloat("HH_Vol_KatanaHeavy", val); });
            EditorGUILayout.Space(8);

            // 4. Giant Hammer
            DrawSectionHeader("🔨 پتک سنگین غول (Giant Hammer SFX)");
            DrawSlider("کوبش سبک افقی (Light Melee)", 
                () => audioManager != null ? audioManager.HammerLightVolume : PlayerPrefs.GetFloat("HH_Vol_HammerLight", 0.30f),
                val => { if (audioManager != null) audioManager.HammerLightVolume = val; PlayerPrefs.SetFloat("HH_Vol_HammerLight", val); });

            DrawSlider("کوبش سنگین به زمین (Heavy Slam)", 
                () => audioManager != null ? audioManager.HammerHeavyVolume : PlayerPrefs.GetFloat("HH_Vol_HammerHeavy", 0.38f),
                val => { if (audioManager != null) audioManager.HammerHeavyVolume = val; PlayerPrefs.SetFloat("HH_Vol_HammerHeavy", val); });
            EditorGUILayout.Space(8);

            // 5. Movement
            DrawSectionHeader("🏃 حرکت، پرش و دش (Movement SFX)");
            DrawSlider("دش فانتوم (Dash Woosh)", 
                () => audioManager != null ? audioManager.DashVolume : PlayerPrefs.GetFloat("HH_Vol_Dash", 0.28f),
                val => { if (audioManager != null) audioManager.DashVolume = val; PlayerPrefs.SetFloat("HH_Vol_Dash", val); });

            DrawSlider("پرش (Jump)", 
                () => audioManager != null ? audioManager.JumpVolume : PlayerPrefs.GetFloat("HH_Vol_Jump", 0.22f),
                val => { if (audioManager != null) audioManager.JumpVolume = val; PlayerPrefs.SetFloat("HH_Vol_Jump", val); });

            DrawSlider("فرود روی زمین (Land)", 
                () => audioManager != null ? audioManager.LandVolume : PlayerPrefs.GetFloat("HH_Vol_Land", 0.20f),
                val => { if (audioManager != null) audioManager.LandVolume = val; PlayerPrefs.SetFloat("HH_Vol_Land", val); });
            EditorGUILayout.Space(8);

            // 6. Footsteps
            DrawSectionHeader("👣 صدای گام‌ها و راه رفتن (Footsteps SFX)");
            bool footstepsEnabled = audioManager != null ? audioManager.EnableFootsteps : PlayerPrefs.GetInt("HH_EnableFootsteps", 1) == 1;
            bool newFootsteps = EditorGUILayout.Toggle("فعال بودن صدای راه رفتن", footstepsEnabled);
            if (audioManager != null) audioManager.EnableFootsteps = newFootsteps;
            PlayerPrefs.SetInt("HH_EnableFootsteps", newFootsteps ? 1 : 0);

            DrawSlider("بلندی گام ران (Ran Walk Vol)", 
                () => audioManager != null ? audioManager.RanFootstepVolume : PlayerPrefs.GetFloat("HH_Vol_RanWalk", 0.028f),
                val => { if (audioManager != null) audioManager.RanFootstepVolume = val; PlayerPrefs.SetFloat("HH_Vol_RanWalk", val); });

            DrawSlider("بلندی گام ژاولین (Javelin Walk Vol)", 
                () => audioManager != null ? audioManager.JavelinFootstepVolume : PlayerPrefs.GetFloat("HH_Vol_JavWalk", 0.024f),
                val => { if (audioManager != null) audioManager.JavelinFootstepVolume = val; PlayerPrefs.SetFloat("HH_Vol_JavWalk", val); });

            DrawSlider("بلندی گام غول (Giant Walk Vol)", 
                () => audioManager != null ? audioManager.GiantFootstepVolume : PlayerPrefs.GetFloat("HH_Vol_GiantWalk", 0.038f),
                val => { if (audioManager != null) audioManager.GiantFootstepVolume = val; PlayerPrefs.SetFloat("HH_Vol_GiantWalk", val); });

            EditorGUILayout.Space(8);

            // 7. Checkpoints
            DrawSectionHeader("📍 صدای سه‌بعدی چک‌پوینت‌ها (Checkpoint Spatial SFX)");
            DrawSlider("بلندی صدای چک‌پوینت (Ch.mp3)", 
                () => PlayerPrefs.GetFloat("HH_Vol_Checkpoint", 0.32f),
                val => {
                    PlayerPrefs.SetFloat("HH_Vol_Checkpoint", val);
                    var cps = FindObjectsByType<HollowHost.Environment.Checkpoint>(FindObjectsInactive.Include);
                    foreach (var cp in cps)
                    {
                        cp.BaseVolume = val;
                        EditorUtility.SetDirty(cp);
                    }
                });

            EditorGUILayout.Space(12);

            // Action Buttons
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("💾 ذخیره تغییرات (Save)", GUILayout.Height(32)))
            {
                if (audioManager != null)
                {
                    audioManager.SaveCustomVolumes();
                    EditorUtility.SetDirty(audioManager);
                }
                else
                {
                    PlayerPrefs.Save();
                }
                ShowNotification(new GUIContent("تنظیمات با موفقیت ذخیره شد!"));
            }

            if (GUILayout.Button("🔄 بازنشانی (Reset Defaults)", GUILayout.Height(32)))
            {
                if (audioManager != null)
                {
                    audioManager.ResetVolumesToDefaults();
                    EditorUtility.SetDirty(audioManager);
                }
                else
                {
                    PlayerPrefs.DeleteKey("HH_Vol_SpearLight");
                    PlayerPrefs.DeleteKey("HH_Vol_SpearHeavy");
                    PlayerPrefs.DeleteKey("HH_Vol_BombSpear");
                    PlayerPrefs.DeleteKey("HH_Vol_SpearHit");
                    PlayerPrefs.DeleteKey("HH_Vol_Checkpoint");
                    PlayerPrefs.Save();
                }
                var allCps = FindObjectsByType<HollowHost.Environment.Checkpoint>(FindObjectsInactive.Include);
                foreach (var cp in allCps)
                {
                    cp.BaseVolume = 0.32f;
                    EditorUtility.SetDirty(cp);
                }
                ShowNotification(new GUIContent("تمام مقادیر به پیش‌فرض بازگشت!"));
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndScrollView();
        }

        private void DrawSectionHeader(string title)
        {
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        private void DrawSlider(string label, System.Func<float> getter, System.Action<float> setter)
        {
            float current = getter();
            float updated = EditorGUILayout.Slider(label, current, 0f, 1f);
            if (!Mathf.Approximately(current, updated))
            {
                setter(updated);
                if (audioManager != null)
                {
                    EditorUtility.SetDirty(audioManager);
                }
            }
        }
    }
}
#endif

using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowHost.UI
{
    /// <summary>
    /// مدیریت عملکردهای اصلی منو (شروع بازی، باز کردن پنل‌ها، خروج)
    /// </summary>
    public class MainMenuManager : MonoBehaviour
    {
        [Header("تنظیمات صحنه بازی")]
        [Tooltip("نام صحنه‌ای که هنگام زدن Play باید لود شود")]
        [SerializeField] private string gameSceneName = "SampleScene";

        [Header("پنل‌های منو (اختیاری در این مرحله)")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject creditsPanel;

        /// <summary>
        /// عملکرد دکمه Play
        /// </summary>
        public void OnPlayClicked()
        {
            Debug.Log("<color=green>[MainMenu]</color> دکمه Play فشرده شد! در حال لود صحنه: " + gameSceneName);

            // اگر صحنه در Build Settings موجود باشد، لود می‌شود
            if (Application.CanStreamedLevelBeLoaded(gameSceneName))
            {
                SceneManager.LoadScene(gameSceneName);
            }
            else
            {
                Debug.LogWarning($"[MainMenu] صحنه ای با نام '{gameSceneName}' پیدا نشد یا در Build Settings اد نشده است.");
            }
        }

        /// <summary>
        /// عملکرد دکمه Setting
        /// </summary>
        public void OnSettingsClicked()
        {
            Debug.Log("<color=cyan>[MainMenu]</color> دکمه Setting فشرده شد!");
            if (settingsPanel != null)
            {
                settingsPanel.SetActive(true);
            }
        }

        /// <summary>
        /// بستن پنل Setting
        /// </summary>
        public void OnCloseSettingsClicked()
        {
            if (settingsPanel != null)
            {
                settingsPanel.SetActive(false);
            }
        }

        /// <summary>
        /// عملکرد دکمه Credits
        /// </summary>
        public void OnCreditsClicked()
        {
            Debug.Log("<color=yellow>[MainMenu]</color> دکمه Credits فشرده شد!");
            if (creditsPanel != null)
            {
                creditsPanel.SetActive(true);
            }
        }

        /// <summary>
        /// بستن پنل Credits
        /// </summary>
        public void OnCloseCreditsClicked()
        {
            if (creditsPanel != null)
            {
                creditsPanel.SetActive(false);
            }
        }

        /// <summary>
        /// عملکرد دکمه Exit
        /// </summary>
        public void OnExitClicked()
        {
            Debug.Log("<color=red>[MainMenu]</color> دکمه Exit فشرده شد! خروج از بازی...");

            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }
    }
}

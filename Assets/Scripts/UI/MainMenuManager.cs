using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HollowHost.UI
{
    /// <summary>
    /// مدیریت عملکردهای اصلی منو، ترنزیشن محو شدن به رنگ سیاه (Fade To Black) و شروع بازی
    /// </summary>
    public class MainMenuManager : MonoBehaviour
    {
        [Header("تنظیمات صحنه بازی")]
        [Tooltip("نام صحنه‌ای که هنگام زدن Play باید لود شود")]
        [SerializeField] private string gameSceneName = "SampleScene";

        [Header("افکت سیاه شدن صفحه (Fade To Black)")]
        [Tooltip("عکس لایه مشکی (اگر خالی باشد، اسکریپت خودش خودکار در زمان اجرا می‌سازد)")]
        [SerializeField] private Image fadeOverlay;

        [Tooltip("مدت زمان محو شدن آرام صفحه به رنگ سیاه (بر حسب ثانیه)")]
        [Range(1f, 6f)]
        [SerializeField] private float fadeDuration = 3.0f;

        [Header("پنل‌های منو (اختیاری در این مرحله)")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject creditsPanel;

        private bool isStartingGame = false;

        private void Awake()
        {
            // تضمین اجرای روان منو روی ۶۰ فریم بر ثانیه
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 1;

            EnsureFadeOverlayExists();
        }

        private void EnsureFadeOverlayExists()
        {
            if (fadeOverlay == null)
            {
                // جستجو برای پیدا کردن آبجکت موجود
                GameObject existing = GameObject.Find("FadeOverlay");
                if (existing != null)
                {
                    fadeOverlay = existing.GetComponent<Image>();
                }
            }

            if (fadeOverlay == null)
            {
                // ساخت خودکار لایه سیاه تمام صفحه روی بالاترین لایه Canvas
                Canvas canvas = FindAnyObjectByType<Canvas>();
                if (canvas != null)
                {
                    GameObject fadeObj = new GameObject("FadeOverlay", typeof(RectTransform), typeof(Image));
                    fadeObj.transform.SetParent(canvas.transform, false);
                    fadeObj.transform.SetAsLastSibling(); // روی تمام المان‌ها قرار گیرد

                    fadeOverlay = fadeObj.GetComponent<Image>();
                    fadeOverlay.color = new Color(0f, 0f, 0f, 0f); // کاملاً شفاف در ابتدا
                    fadeOverlay.raycastTarget = false;

                    RectTransform rt = fadeOverlay.rectTransform;
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
            }
            else
            {
                fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
                fadeOverlay.raycastTarget = false;
            }
        }

        /// <summary>
        /// عملکرد دکمه Play با افکت محو شدن و پخش کامل ویس صوتی
        /// </summary>
        public void OnPlayClicked()
        {
            if (isStartingGame) return;
            isStartingGame = true;

            Debug.Log("<color=green>[MainMenu]</color> دکمه Play فشرده شد! آغاز پخش کامل صدا و محو شدن صفحه به رنگ سیاه...");

            // پخش صدای دراماتیک ورود به بازی
            if (MenuAudioManager.Instance != null)
            {
                MenuAudioManager.Instance.PlayEnterGame();
            }

            StartCoroutine(FadeToBlackAndStartGameRoutine());
        }

        private IEnumerator FadeToBlackAndStartGameRoutine()
        {
            float totalAudioDuration = 6.75f;
            if (MenuAudioManager.Instance != null)
            {
                totalAudioDuration = MenuAudioManager.Instance.GetEnterPlayDuration();
            }

            // مسدود کردن کلیک‌های کاربر هنگام ترنزیشن
            if (fadeOverlay != null)
            {
                fadeOverlay.raycastTarget = true;
                fadeOverlay.transform.SetAsLastSibling(); // اطمینان از بودن در بالاترین لایه
            }

            // ۱. محو شدن آرام صفحه به رنگ مشکی (Fade to Black)
            float elapsed = 0f;
            float actualFadeTime = Mathf.Min(fadeDuration, totalAudioDuration);

            while (elapsed < actualFadeTime)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / actualFadeTime);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (fadeOverlay != null)
                {
                    fadeOverlay.color = new Color(0f, 0f, 0f, smoothT);
                }

                yield return null;
            }

            // اطمینان از مشکی کامل
            if (fadeOverlay != null)
            {
                fadeOverlay.color = Color.black;
            }

            // ۲. ماندن در تاریکی تا زمانی که ویس و صدای Enter-Play تا ثانیه آخر کامل تمام شود
            float remainingAudioTime = totalAudioDuration - actualFadeTime;
            if (remainingAudioTime > 0f)
            {
                yield return new WaitForSecondsRealtime(remainingAudioTime + 0.3f);
            }
            else
            {
                yield return new WaitForSecondsRealtime(0.5f);
            }

            Debug.Log("<color=green>[MainMenu]</color> صدا کامل پخش شد. در حال بارگذاری صحنه: " + gameSceneName);

            // ۳. لود صحنه بازی
            if (Application.CanStreamedLevelBeLoaded(gameSceneName))
            {
                SceneManager.LoadScene(gameSceneName);
            }
            else
            {
                Debug.LogWarning($"[MainMenu] صحنه ای با نام '{gameSceneName}' پیدا نشد یا در Build Settings اد نشده است. (در File > Build Settings ادش کنید)");
                isStartingGame = false;
                if (fadeOverlay != null)
                {
                    fadeOverlay.raycastTarget = false;
                    fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
                }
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

        [Header("تنظیمات خروج از بازی")]
        [Tooltip("تاخیر کوتاه جهت پخش کامل صدای کلیک قبل از بسته شدن بازی (ثانیه)")]
        [SerializeField] private float exitDelay = 0.35f;

        private bool isExiting = false;

        /// <summary>
        /// عملکرد دکمه Exit همراه با پخش کامل صدای کلیک
        /// </summary>
        public void OnExitClicked()
        {
            if (isExiting) return;
            isExiting = true;

            Debug.Log("<color=red>[MainMenu]</color> دکمه Exit فشرده شد! پخش صدای کلیک و سپس خروج...");

            // پخش صدای کلیک
            if (MenuAudioManager.Instance != null)
            {
                MenuAudioManager.Instance.PlayClick();
            }

            StartCoroutine(ExitGameRoutine());
        }

        private IEnumerator ExitGameRoutine()
        {
            // مهلت کوتاه برای شنیده شدن صدای کلیک
            yield return new WaitForSecondsRealtime(exitDelay);

            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }
    }
}

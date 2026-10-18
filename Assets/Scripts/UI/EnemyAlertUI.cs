using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace HollowHost.UI
{
    /// <summary>
    /// کنترلر نمایش هشدار وجود انمی‌ها (EnemyAlert):
    /// - هنگام نزدیک شدن بازیکن به ستون‌ها یا بایوم تریگرهای قفل‌شده (نیاز به شکست دادن انمی‌های پشت سر)
    ///   این یوآی به نرمی فید این شده، در مرکز صفحه نمایش داده می‌شود و سپس به نرمی فید اوت می‌شود.
    /// - مدت زمان کل نمایش حدود ۲ ثانیه (قابل تنظیم) است.
    /// - استفاده از Time.unscaledDeltaTime برای عملکرد روان حتی در صورت تغییر مقیاس زمان بازی.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class EnemyAlertUI : MonoBehaviour
    {
        public static EnemyAlertUI Instance { get; private set; }

        [Header("Animation Settings (تنظیمات فید و زمان‌بندی)")]
        [Tooltip("مدت زمان پدیدار شدن نرم (Fade In به ثانیه)")]
        [SerializeField] private float fadeInDuration = 0.25f;

        [Tooltip("مدت زمان ماندگاری کامل در صفحه (به ثانیه)")]
        [SerializeField] private float defaultHoldDuration = 1.4f;

        [Tooltip("مدت زمان محو شدن نرم (Fade Out به ثانیه)")]
        [SerializeField] private float fadeOutDuration = 0.35f;

        [Header("Components")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image alertImage;

        private Coroutine activeRoutine;
        private float currentHoldTimer = 0f;

        public static bool IsShowing => Instance != null && Instance.canvasGroup != null && Instance.canvasGroup.alpha > 0.01f;

        private void Awake()
        {
            if (Instance != null && Instance != this && Instance.gameObject != null)
            {
                // اگر نمونه دیگری در صحنه فعال بود
                Destroy(this);
                return;
            }
            Instance = this;

            InitializeComponents();
        }

        private void InitializeComponents()
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                {
                    canvasGroup = gameObject.AddComponent<CanvasGroup>();
                }
            }

            if (alertImage == null)
            {
                alertImage = GetComponent<Image>();
            }

            // وضعیت اولیه: نامرئی و بدون بلاک کردن کلیک‌ها
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;
        }

        /// <summary>
        /// متد ایستا برای فراخوانی آسان نمایش هشدار EnemyAlert از هر کجای پروژه
        /// </summary>
        /// <param name="totalDuration">مدت زمان کل نمایش (پیش‌فرض ۲ ثانیه)</param>
        public static void Show(float totalDuration = 2.0f)
        {
            if (Instance == null || Instance.gameObject == null)
            {
                FindOrInitializeInstance();
            }

            if (Instance != null)
            {
                Instance.ShowAlert(totalDuration);
            }
            else
            {
                Debug.LogWarning("[EnemyAlertUI] GameObject 'EnemyAlert' not found in active scene!");
            }
        }

        /// <summary>
        /// جستجوی خودکار آبجکت EnemyAlert در صحنه حتی اگر در حالت غیرفعال (Inactive) باشد
        /// </summary>
        private static void FindOrInitializeInstance()
        {
            // ۱. جستجو در تمام ریشه‌ها و فرزندان صحنه فعال
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.isLoaded)
            {
                var roots = scene.GetRootGameObjects();
                foreach (var root in roots)
                {
                    var transforms = root.GetComponentsInChildren<Transform>(true);
                    foreach (var t in transforms)
                    {
                        if (t.gameObject.name.Equals("EnemyAlert", System.StringComparison.OrdinalIgnoreCase))
                        {
                            Instance = t.GetComponent<EnemyAlertUI>() ?? t.gameObject.AddComponent<EnemyAlertUI>();
                            return;
                        }
                    }
                }
            }

            // ۲. جستجو در کلیه آبجکتهای لود شده در صورت نیاز
            var allObjs = Resources.FindObjectsOfTypeAll<GameObject>();
            foreach (var obj in allObjs)
            {
                if (obj.name.Equals("EnemyAlert", System.StringComparison.OrdinalIgnoreCase) && obj.scene.isLoaded)
                {
                    Instance = obj.GetComponent<EnemyAlertUI>() ?? obj.AddComponent<EnemyAlertUI>();
                    return;
                }
            }
        }

        /// <summary>
        /// اجرای انیمیشن فید این، مکث و فید اوت
        /// </summary>
        public void ShowAlert(float totalDuration = 2.0f)
        {
            InitializeComponents();

            // فعال‌سازی آبجکت در صورت غیرفعال بودن
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (totalDuration <= 0f)
            {
                totalDuration = fadeInDuration + defaultHoldDuration + fadeOutDuration;
            }

            // محاسبه زمان‌بندی فازها برای رسیدن دقیق به totalDuration
            float fadeIn = Mathf.Min(fadeInDuration, totalDuration * 0.2f);
            float fadeOut = Mathf.Min(fadeOutDuration, totalDuration * 0.25f);
            float hold = Mathf.Max(0.1f, totalDuration - fadeIn - fadeOut);

            // اگر در حال حاضر کاملاً مرئی یا در فاز ماندگاری است، فقط زمان ماندگاری را ریفرش کن
            if (activeRoutine != null && canvasGroup.alpha > 0.85f)
            {
                currentHoldTimer = hold;
                return;
            }

            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
            }

            activeRoutine = StartCoroutine(FadeAnimationRoutine(fadeIn, hold, fadeOut));
        }

        private IEnumerator FadeAnimationRoutine(float fadeIn, float hold, float fadeOut)
        {
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;

            // ۱. فاز پدیدار شدن (Fade In)
            float startAlpha = canvasGroup.alpha;
            float elapsed = 0f;
            while (elapsed < fadeIn)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeIn);
                // منحنی نرم Sine Ease-Out
                float smoothT = Mathf.Sin(t * Mathf.PI * 0.5f);
                canvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, smoothT);
                yield return null;
            }
            canvasGroup.alpha = 1f;

            // ۲. فاز ماندگاری در صفحه (Hold)
            currentHoldTimer = hold;
            while (currentHoldTimer > 0f)
            {
                currentHoldTimer -= Time.unscaledDeltaTime;
                yield return null;
            }

            // ۳. فاز محو شدن (Fade Out)
            elapsed = 0f;
            startAlpha = canvasGroup.alpha;
            while (elapsed < fadeOut)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeOut);
                // منحنی نرم Sine Ease-In
                float smoothT = 1f - Mathf.Cos(t * Mathf.PI * 0.5f);
                canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, smoothT);
                yield return null;
            }

            canvasGroup.alpha = 0f;
            activeRoutine = null;
        }

        [ContextMenu("Test Show Enemy Alert (2s)")]
        public void TestShow()
        {
            ShowAlert(2.0f);
        }
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace HollowHost.UI
{
    /// <summary>
    /// کنترلر و سیستم نمایش پنل هشدار گوتیک (Gothic Fantasy Warning Panel):
    /// - نمایش در مرکز دقیق صفحه هنگام بسته بودن ستون یا مسدود بودن تریگر ورود به بایوم بعدی
    /// - مدت زمان نمایش ۳ ثانیه با پدیدار شدن (Fade In) و محو شدن (Fade Out) بسیار نرم و سینمایی
    /// - ساخت و اتصال خودکار به بوم (Canvas) با تناسب خودکار در تمامی رزولوشن‌ها (1920x1080)
    /// </summary>
    public class GothicWarningUI : MonoBehaviour
    {
        public static GothicWarningUI Instance { get; private set; }

        [Header("Sprite & Visuals (اسپریت و ظاهر پنل)")]
        [Tooltip("اسپریت پنل هشدار گوتیک (در صورت خالی بودن خودکار از Resources یا AssetDatabase بارگذاری می‌شود)")]
        [SerializeField] private Sprite warningPanelSprite;

        [Tooltip("ابعاد کادر پنل روی رزولوشن پایه 1080p (پیش‌فرض 450x167 برای اندازه متناسب و جمع‌وجور)")]
        [SerializeField] private Vector2 panelSize = new Vector2(450f, 167f);

        [Tooltip("مقیاس کلی پنل در مرکز صفحه (تنظیم سایز در اینسپکتور)")]
        [Range(0.1f, 3.5f)]
        [SerializeField] private float panelScale = 0.55f;

        [Tooltip("موقعیت عمودی (Y) پیش‌فرض پنل هشدار نسبت به مرکز صفحه (به پیکسل بر مبنای 1080p - مثبت یعنی بالاتر)")]
        [Range(-600f, 600f)]
        [SerializeField] private float panelOffsetY = 240f;

        [Header("Animation Settings (تنظیمات انیمیشن و زمان‌بندی)")]
        [Tooltip("مدت زمان پدیدار شدن نرم (Fade In به ثانیه)")]
        [SerializeField] private float fadeInDuration = 0.25f;

        [Tooltip("مدت زمان ماندگاری کامل پنل در مرکز صفحه (پیش‌فرض ۳ ثانیه طبق درخواست کاربر)")]
        [SerializeField] private float displayDuration = 3.0f;

        [Tooltip("مدت زمان محو شدن نرم (Fade Out به ثانیه)")]
        [SerializeField] private float fadeOutDuration = 0.40f;

        [Header("UI Hierarchy References (Auto-created if null)")]
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private RectTransform containerRect;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image panelImage;

        private Coroutine activeWarningRoutine;
        private float currentHoldTimer = 0f;
        private float lastTriggerTime = -10f;
        private float currentActiveScale = 0.55f;
        private float currentActiveOffsetY = 240f;

        public static bool IsShowing => Instance != null && Instance.canvasGroup != null && Instance.canvasGroup.alpha > 0.01f;

        private void OnValidate()
        {
            if (containerRect != null)
            {
                containerRect.sizeDelta = panelSize;
                containerRect.localScale = Vector3.one * panelScale;
                containerRect.anchoredPosition = new Vector2(0f, panelOffsetY);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            LoadWarningSpriteIfMissing();
            EnsureUIHierarchy();
        }

        private void LoadWarningSpriteIfMissing()
        {
            if (warningPanelSprite != null) return;

            // ۱. بارگذاری از فولدر Resources/Sprites
            warningPanelSprite = Resources.Load<Sprite>("Sprites/GothicWarningPanel");

            // ۲. در محیط ادیتور: بارگذاری مستقیم ساب‌اسپریت Gothic Fantasy Warning Panel_1
#if UNITY_EDITOR
            if (warningPanelSprite == null)
            {
                var allAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Gothic Fantasy Warning Panel.png");
                foreach (var asset in allAssets)
                {
                    if (asset is Sprite sp && (sp.name == "Gothic Fantasy Warning Panel_1" || sp.rect.width > 500))
                    {
                        warningPanelSprite = sp;
                        break;
                    }
                }
            }
#endif
        }

        private void EnsureUIHierarchy()
        {
            if (targetCanvas == null)
            {
                // ابتدا بررسی وجود ScreenPromptCanvas
                GameObject promptCanvas = GameObject.Find("ScreenPromptCanvas");
                if (promptCanvas != null)
                {
                    targetCanvas = promptCanvas.GetComponent<Canvas>();
                }
            }

            if (targetCanvas == null && PlayerHUD.Instance != null)
            {
                targetCanvas = PlayerHUD.Instance.GetComponentInParent<Canvas>();
            }

            if (targetCanvas == null)
            {
                targetCanvas = FindAnyObjectByType<Canvas>();
            }

            if (targetCanvas == null)
            {
                // ایجاد Canvas اختصاصی با CanvasScaler استاندارد 1920x1080
                GameObject canvasObj = new GameObject("GothicWarningCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                targetCanvas = canvasObj.GetComponent<Canvas>();
                targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                targetCanvas.sortingOrder = 850; // بالای HUD و زیر ترنزیشن کامل صحنه
                DontDestroyOnLoad(canvasObj);

                CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            if (containerRect == null && targetCanvas != null)
            {
                Transform existing = targetCanvas.transform.Find("GothicWarningPanel");
                if (existing != null)
                {
                    containerRect = existing.GetComponent<RectTransform>();
                    canvasGroup = existing.GetComponent<CanvasGroup>();
                    panelImage = existing.GetComponent<Image>();
                }
                else
                {
                    GameObject panelObj = new GameObject("GothicWarningPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
                    panelObj.transform.SetParent(targetCanvas.transform, false);

                    containerRect = panelObj.GetComponent<RectTransform>();
                    containerRect.anchorMin = new Vector2(0.5f, 0.5f);
                    containerRect.anchorMax = new Vector2(0.5f, 0.5f);
                    containerRect.pivot = new Vector2(0.5f, 0.5f);
                    containerRect.anchoredPosition = new Vector2(0f, panelOffsetY); // یک‌چهارم صفحه بالاتر از مرکز
                    containerRect.sizeDelta = panelSize;
                    containerRect.localScale = Vector3.one * panelScale;

                    panelImage = panelObj.GetComponent<Image>();
                    panelImage.preserveAspect = true;
                    if (warningPanelSprite != null)
                    {
                        panelImage.sprite = warningPanelSprite;
                    }

                    canvasGroup = panelObj.GetComponent<CanvasGroup>();
                }
            }

            if (containerRect != null)
            {
                containerRect.sizeDelta = panelSize;
            }

            if (panelImage != null && panelImage.sprite == null && warningPanelSprite != null)
            {
                panelImage.sprite = warningPanelSprite;
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
        }

        /// <summary>
        /// متد ایستا برای نمایش اعلان پنل هشدار گوتیک در صفحه با پشتیبانی از مقیاس و موقعیت Y اختصاصی اینسپکتور
        /// </summary>
        public static void ShowWarning(float duration = 3.0f, float? customScale = null, float? customOffsetY = null)
        {
            if (Instance == null)
            {
                GameObject obj = new GameObject("[GothicWarningUI]");
                Instance = obj.AddComponent<GothicWarningUI>();
                DontDestroyOnLoad(obj);
            }

            Instance.TriggerWarning(duration, customScale, customOffsetY);
        }

        /// <summary>
        /// اجرای انیمیشن هشدار با ریفرش زمان‌سنج در صورت باز بودن مجدد
        /// </summary>
        public void TriggerWarning(float duration = 3.0f, float? customScale = null, float? customOffsetY = null)
        {
            LoadWarningSpriteIfMissing();
            EnsureUIHierarchy();

            if (containerRect == null || canvasGroup == null) return;

            if (duration <= 0f) duration = displayDuration;
            currentActiveScale = customScale.HasValue ? customScale.Value : panelScale;
            currentActiveOffsetY = customOffsetY.HasValue ? customOffsetY.Value : panelOffsetY;

            containerRect.sizeDelta = panelSize;
            containerRect.localScale = Vector3.one * currentActiveScale;
            containerRect.anchoredPosition = new Vector2(0f, currentActiveOffsetY);

            // اگر هم‌اکنون در حال نمایش است، فقط زمان‌سنج ماندگاری را ریفرش کن
            if (activeWarningRoutine != null && canvasGroup.alpha > 0.4f)
            {
                currentHoldTimer = duration;
                return;
            }

            if (activeWarningRoutine != null)
            {
                StopCoroutine(activeWarningRoutine);
            }

            lastTriggerTime = Time.unscaledTime;
            activeWarningRoutine = StartCoroutine(WarningAnimationRoutine(duration, currentActiveScale, currentActiveOffsetY));
        }

        private IEnumerator WarningAnimationRoutine(float holdTime, float targetScaleFactor, float targetOffsetY)
        {
            currentHoldTimer = holdTime;

            if (containerRect != null)
            {
                containerRect.anchoredPosition = new Vector2(0f, targetOffsetY);
                containerRect.sizeDelta = panelSize;
            }

            // فاز ۱: فید این روان همراه با افکت پالس ظریف
            float elapsed = 0f;
            Vector3 startScale = Vector3.one * (targetScaleFactor * 0.94f);
            Vector3 targetScale = Vector3.one * targetScaleFactor;

            while (elapsed < fadeInDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeInDuration));
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (canvasGroup != null) canvasGroup.alpha = smoothT;
                if (containerRect != null) containerRect.localScale = Vector3.Lerp(startScale, targetScale, smoothT);
                yield return null;
            }

            if (canvasGroup != null) canvasGroup.alpha = 1f;
            if (containerRect != null) containerRect.localScale = targetScale;

            // فاز ۲: ماندگاری با تنفس ملایم و سینمایی
            while (currentHoldTimer > 0f)
            {
                currentHoldTimer -= Time.unscaledDeltaTime;

                if (containerRect != null)
                {
                    float breath = (1.0f + Mathf.Sin(Time.unscaledTime * 3.5f) * 0.015f) * targetScaleFactor;
                    containerRect.localScale = new Vector3(breath, breath, 1f);
                }
                yield return null;
            }

            // فاز ۳: فید اوت بسیار نرم
            elapsed = 0f;
            float initialAlpha = canvasGroup != null ? canvasGroup.alpha : 1f;

            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeOutDuration));
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (canvasGroup != null) canvasGroup.alpha = Mathf.Lerp(initialAlpha, 0f, smoothT);
                yield return null;
            }

            if (canvasGroup != null) canvasGroup.alpha = 0f;
            if (containerRect != null) containerRect.localScale = targetScale;
            activeWarningRoutine = null;
        }

        /// <summary>
        /// مخفی‌سازی فوری در صورت نیاز
        /// </summary>
        public void HideInstant()
        {
            if (activeWarningRoutine != null)
            {
                StopCoroutine(activeWarningRoutine);
                activeWarningRoutine = null;
            }
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
            }
        }
    }
}

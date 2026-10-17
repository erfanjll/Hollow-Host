using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace HollowHost.UI
{
    public enum KeyPromptType
    {
        E,
        Shift,
        Space,
        LeftClick,
        RightClick,
        Custom
    }

    /// <summary>
    /// مدیر جامع نمایش نشانگر کلیدها و راهنماها در بالای صفحه (Screen Key Prompt Banner):
    /// - نمایش آیکون با تم هماهنگ و گوتیک (E, Shift, Space, LMB, RMB)
    /// - موقعیت پیش‌فرض در مرکز بالای صفحه (با امکان شخصی‌سازی آفست در اینسپکتور)
    /// - مدت زمان نمایش قابل تنظیم (پیش‌فرض ۳ ثانیه) با فید این و فید اوت نرم
    /// </summary>
    public class ScreenPromptUI : MonoBehaviour
    {
        public static ScreenPromptUI Instance { get; private set; }

        [Header("Sprites for Key Prompts")]
        [SerializeField] private Sprite spriteE;
        [SerializeField] private Sprite spriteShift;
        [SerializeField] private Sprite spriteSpace;
        [SerializeField] private Sprite spriteLMB;
        [SerializeField] private Sprite spriteRMB;

        [Header("Screen Positioning (مرکز بالای صفحه با امکان تنظیم آفست)")]
        [Tooltip("نقطه لنگر در صفحه (0.5, 1.0 یعنی مرکز بالا)")]
        [SerializeField] private Vector2 screenAnchor = new Vector2(0.5f, 1.0f);
        [Tooltip("آفست پیکسلی نسبت به مرکز بالای صفحه (پیش‌فرض Y = -90)")]
        [SerializeField] private Vector2 defaultScreenOffset = new Vector2(0f, -90f);
        [Tooltip("ابعاد آیکون کلید روی صفحه (پیش‌فرض 128x128)")]
        [SerializeField] private Vector2 iconSize = new Vector2(128f, 128f);

        [Header("Prompt Scaling (تنظیم سایز و مقیاس دکمه)")]
        [Tooltip("مقیاس کلی پیش‌فرض آیکون و متن راهنما روی صفحه")]
        [Range(0.4f, 4.0f)]
        [SerializeField] private float defaultPromptScale = 1.35f;

        [Header("Animation Timings")]
        [SerializeField] private float fadeInDuration = 0.20f;
        [SerializeField] private float fadeOutDuration = 0.28f;
        [SerializeField] private float defaultDuration = 3.0f;

        [Header("UI Hierarchy References (Auto-created if null)")]
        [SerializeField] private Canvas targetCanvas;
        [SerializeField] private RectTransform containerRect;
        [SerializeField] private CanvasGroup containerCanvasGroup;
        [SerializeField] private Image promptImage;
        [SerializeField] private Text hintTextLabel;

        public Vector2 IconSize { get => iconSize; set => iconSize = value; }
        public float DefaultPromptScale { get => defaultPromptScale; set => defaultPromptScale = value; }

        private Coroutine activePromptRoutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            LoadDefaultSpritesIfMissing();
            EnsureUIHierarchy();
        }

        private void LoadDefaultSpritesIfMissing()
        {
            if (spriteE == null)
                spriteE = Resources.Load<Sprite>("Sprites/KeyPromptE");
            if (spriteShift == null)
                spriteShift = Resources.Load<Sprite>("Sprites/KeyPromptShift");
            if (spriteSpace == null)
                spriteSpace = Resources.Load<Sprite>("Sprites/KeyPromptSpace");
            if (spriteLMB == null)
                spriteLMB = Resources.Load<Sprite>("Sprites/KeyPromptLMB");
            if (spriteRMB == null)
                spriteRMB = Resources.Load<Sprite>("Sprites/KeyPromptRMB");

#if UNITY_EDITOR
            if (spriteE == null)
                spriteE = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/KeyPromptE.png");
            if (spriteShift == null)
                spriteShift = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/KeyPromptShift.png");
            if (spriteSpace == null)
                spriteSpace = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/KeyPromptSpace.png");
            if (spriteLMB == null)
                spriteLMB = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/KeyPromptLMB.png");
            if (spriteRMB == null)
                spriteRMB = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/KeyPromptRMB.png");
#endif
        }

        private void EnsureUIHierarchy()
        {
            if (targetCanvas == null)
            {
                targetCanvas = GetComponentInParent<Canvas>();
            }

            if (targetCanvas == null)
            {
                // جستجوی کنواس اختصاصی از قبل ساخته شده
                GameObject existingCanvasObj = GameObject.Find("ScreenPromptCanvas");
                if (existingCanvasObj != null)
                {
                    targetCanvas = existingCanvasObj.GetComponent<Canvas>();
                }
            }

            if (targetCanvas == null)
            {
                // ایجاد کنواس اختصاصی Screen Space Overlay با CanvasScaler تضمین‌شده (1920x1080)
                // این کار باعث می‌شود سایز پرامپت در تمامی رزولوشن‌ها و دستگاه‌ها کاملاً ثابت، استاندارد و بدون خرابی بماند
                GameObject canvasObj = new GameObject("ScreenPromptCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                targetCanvas = canvasObj.GetComponent<Canvas>();
                targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                targetCanvas.sortingOrder = 500; // بالای المان‌های بازی و زیر فید تاریکی
                DontDestroyOnLoad(canvasObj);

                CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            if (containerRect == null && targetCanvas != null)
            {
                Transform existing = targetCanvas.transform.Find("ScreenPromptBanner");
                if (existing != null)
                {
                    containerRect = existing.GetComponent<RectTransform>();
                    containerCanvasGroup = existing.GetComponent<CanvasGroup>();
                    promptImage = existing.Find("PromptIcon")?.GetComponent<Image>();
                    hintTextLabel = existing.Find("HintText")?.GetComponent<Text>();

                    if (promptImage != null)
                    {
                        promptImage.rectTransform.sizeDelta = iconSize;
                    }
                    if (containerRect != null)
                    {
                        containerRect.sizeDelta = new Vector2(320f, 180f);
                    }
                }
                else
                {
                    // ساخت کانتینر ریشه
                    GameObject root = new GameObject("ScreenPromptBanner", typeof(RectTransform), typeof(CanvasGroup));
                    root.transform.SetParent(targetCanvas.transform, false);
                    containerRect = root.GetComponent<RectTransform>();
                    containerCanvasGroup = root.GetComponent<CanvasGroup>();

                    containerRect.anchorMin = screenAnchor;
                    containerRect.anchorMax = screenAnchor;
                    containerRect.pivot = new Vector2(0.5f, 1.0f);
                    containerRect.anchoredPosition = defaultScreenOffset;
                    containerRect.sizeDelta = new Vector2(320f, 180f);

                    // ساخت آیکون دکمه
                    GameObject iconObj = new GameObject("PromptIcon", typeof(RectTransform), typeof(Image));
                    iconObj.transform.SetParent(containerRect, false);
                    RectTransform iconRect = iconObj.GetComponent<RectTransform>();
                    iconRect.anchorMin = new Vector2(0.5f, 1.0f);
                    iconRect.anchorMax = new Vector2(0.5f, 1.0f);
                    iconRect.pivot = new Vector2(0.5f, 1.0f);
                    iconRect.anchoredPosition = Vector2.zero;
                    iconRect.sizeDelta = iconSize;

                    promptImage = iconObj.GetComponent<Image>();
                    promptImage.preserveAspect = true;

                    // ساخت برچسب متن راهنما
                    GameObject textObj = new GameObject("HintText", typeof(RectTransform), typeof(Text));
                    textObj.transform.SetParent(containerRect, false);
                    RectTransform textRect = textObj.GetComponent<RectTransform>();
                    textRect.anchorMin = new Vector2(0.5f, 0f);
                    textRect.anchorMax = new Vector2(0.5f, 0f);
                    textRect.pivot = new Vector2(0.5f, 0f);
                    textRect.anchoredPosition = new Vector2(0f, 0f);
                    textRect.sizeDelta = new Vector2(320f, 40f);

                    hintTextLabel = textObj.GetComponent<Text>();
                    Font defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                    if (defaultFont == null) defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    hintTextLabel.font = defaultFont;
                    hintTextLabel.fontSize = 24;
                    hintTextLabel.fontStyle = FontStyle.Bold;
                    hintTextLabel.alignment = TextAnchor.MiddleCenter;
                    hintTextLabel.color = new Color(0.95f, 0.95f, 0.98f, 1f);

                    // سایه ملایم متن برای خوانایی عالی
                    var shadow = textObj.AddComponent<Shadow>();
                    shadow.effectColor = new Color(0.08f, 0.10f, 0.15f, 0.95f);
                    shadow.effectDistance = new Vector2(2f, -2f);
                }
            }

            if (containerCanvasGroup != null)
            {
                containerCanvasGroup.alpha = 0f;
                containerCanvasGroup.blocksRaycasts = false;
                containerCanvasGroup.interactable = false;
            }
        }

        public Sprite GetSpriteForType(KeyPromptType type)
        {
            LoadDefaultSpritesIfMissing();
            return type switch
            {
                KeyPromptType.E => spriteE,
                KeyPromptType.Shift => spriteShift,
                KeyPromptType.Space => spriteSpace,
                KeyPromptType.LeftClick => spriteLMB,
                KeyPromptType.RightClick => spriteRMB,
                _ => spriteE
            };
        }

        /// <summary>
        /// نمایش نشانگر در مرکز بالای صفحه با قابلیت تعیین سایز، اسکیل و مدت زمان مشخص
        /// </summary>
        public void ShowPrompt(
            KeyPromptType keyType,
            float duration = 3.0f,
            string optionalHint = "",
            Vector2? customOffset = null,
            Sprite customSprite = null,
            float? customScale = null,
            Vector2? customIconDimensions = null)
        {
            EnsureUIHierarchy();
            if (containerRect == null || containerCanvasGroup == null) return;

            Sprite targetSprite = (keyType == KeyPromptType.Custom && customSprite != null) ? customSprite : GetSpriteForType(keyType);
            if (promptImage != null)
            {
                promptImage.sprite = targetSprite;
                promptImage.enabled = targetSprite != null;

                Vector2 dim = (customIconDimensions.HasValue && customIconDimensions.Value.x > 10f) ? customIconDimensions.Value : iconSize;
                promptImage.rectTransform.sizeDelta = dim;

                if (containerRect != null)
                {
                    containerRect.sizeDelta = new Vector2(Mathf.Max(320f, dim.x + 80f), dim.y + 60f);
                }
            }

            if (hintTextLabel != null)
            {
                hintTextLabel.text = optionalHint ?? string.Empty;
                hintTextLabel.enabled = !string.IsNullOrEmpty(optionalHint);
            }

            Vector2 offset = customOffset ?? defaultScreenOffset;
            containerRect.anchoredPosition = offset;

            if (duration <= 0f) duration = defaultDuration;

            float activeScale = (customScale.HasValue && customScale.Value > 0.05f) ? customScale.Value : defaultPromptScale;

            if (activePromptRoutine != null)
            {
                StopCoroutine(activePromptRoutine);
            }
            activePromptRoutine = StartCoroutine(PromptAnimationRoutine(duration, activeScale));
        }

        private IEnumerator PromptAnimationRoutine(float holdDuration, float targetScale)
        {
            // فاز ۱: فید این روان همراه با افکت اسکیل ملایم
            float elapsed = 0f;
            Vector3 startScale = new Vector3(0.85f, 0.85f, 1f) * targetScale;
            Vector3 endScale = Vector3.one * targetScale;

            while (elapsed < fadeInDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeInDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                containerCanvasGroup.alpha = smoothT;
                containerRect.localScale = Vector3.Lerp(startScale, endScale, smoothT);
                yield return null;
            }

            containerCanvasGroup.alpha = 1f;
            containerRect.localScale = endScale;

            // فاز ۲: ماندگاری روی صفحه (دقیقاً به مدت holdDuration با تنفس ملایم)
            float holdElapsed = 0f;
            while (holdElapsed < holdDuration)
            {
                holdElapsed += Time.unscaledDeltaTime;
                float breath = (1.0f + Mathf.Sin(Time.unscaledTime * 4f) * 0.02f) * targetScale;
                containerRect.localScale = new Vector3(breath, breath, 1f);
                yield return null;
            }

            // فاز ۳: فید اوت نرم به سمت بالا
            elapsed = 0f;
            Vector2 startPos = containerRect.anchoredPosition;
            Vector2 exitPos = startPos + new Vector2(0f, 15f);

            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeOutDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                containerCanvasGroup.alpha = 1f - smoothT;
                containerRect.anchoredPosition = Vector2.Lerp(startPos, exitPos, smoothT);
                yield return null;
            }

            containerCanvasGroup.alpha = 0f;
            containerRect.anchoredPosition = startPos;
            containerRect.localScale = Vector3.one * targetScale;
            activePromptRoutine = null;
        }

        /// <summary>
        /// فید اوت نرم پرامپت (مثلاً هنگام خروج پلیر از محدوده تریگر)
        /// </summary>
        public void FadeOutPrompt()
        {
            if (activePromptRoutine != null)
            {
                StopCoroutine(activePromptRoutine);
            }
            activePromptRoutine = StartCoroutine(FadeOutRoutine());
        }

        private IEnumerator FadeOutRoutine()
        {
            if (containerCanvasGroup == null || containerRect == null) yield break;

            float elapsed = 0f;
            float startAlpha = containerCanvasGroup.alpha;
            Vector2 startPos = containerRect.anchoredPosition;
            Vector2 exitPos = startPos + new Vector2(0f, 15f);

            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeOutDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                containerCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, smoothT);
                containerRect.anchoredPosition = Vector2.Lerp(startPos, exitPos, smoothT);
                yield return null;
            }

            containerCanvasGroup.alpha = 0f;
            containerRect.anchoredPosition = startPos;
            activePromptRoutine = null;
        }

        public void HidePromptInstant()
        {
            if (activePromptRoutine != null)
            {
                StopCoroutine(activePromptRoutine);
                activePromptRoutine = null;
            }
            if (containerCanvasGroup != null)
            {
                containerCanvasGroup.alpha = 0f;
            }
            if (containerRect != null)
            {
                containerRect.anchoredPosition = defaultScreenOffset;
                containerRect.localScale = Vector3.one * defaultPromptScale;
            }
        }
    }
}

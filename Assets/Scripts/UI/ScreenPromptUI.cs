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
        [Tooltip("آفست پیکسلی نسبت به مرکز بالای صفحه (پیش‌فرض Y = -80)")]
        [SerializeField] private Vector2 defaultScreenOffset = new Vector2(0f, -80f);
        [Tooltip("ابعاد آیکون کلید روی صفحه")]
        [SerializeField] private Vector2 iconSize = new Vector2(96f, 96f);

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
                if (targetCanvas == null)
                {
                    targetCanvas = FindAnyObjectByType<Canvas>();
                }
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
                }
                else
                {
                    // Create Root Container
                    GameObject root = new GameObject("ScreenPromptBanner", typeof(RectTransform), typeof(CanvasGroup));
                    root.transform.SetParent(targetCanvas.transform, false);
                    containerRect = root.GetComponent<RectTransform>();
                    containerCanvasGroup = root.GetComponent<CanvasGroup>();

                    containerRect.anchorMin = screenAnchor;
                    containerRect.anchorMax = screenAnchor;
                    containerRect.pivot = new Vector2(0.5f, 1.0f);
                    containerRect.anchoredPosition = defaultScreenOffset;
                    containerRect.sizeDelta = new Vector2(240f, 130f);

                    // Create Prompt Icon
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

                    // Create Hint Text Label
                    GameObject textObj = new GameObject("HintText", typeof(RectTransform), typeof(Text));
                    textObj.transform.SetParent(containerRect, false);
                    RectTransform textRect = textObj.GetComponent<RectTransform>();
                    textRect.anchorMin = new Vector2(0.5f, 0f);
                    textRect.anchorMax = new Vector2(0.5f, 0f);
                    textRect.pivot = new Vector2(0.5f, 0f);
                    textRect.anchoredPosition = new Vector2(0f, 0f);
                    textRect.sizeDelta = new Vector2(240f, 30f);

                    hintTextLabel = textObj.GetComponent<Text>();
                    hintTextLabel.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                    hintTextLabel.fontSize = 18;
                    hintTextLabel.fontStyle = FontStyle.Bold;
                    hintTextLabel.alignment = TextAnchor.MiddleCenter;
                    hintTextLabel.color = new Color(0.95f, 0.95f, 0.98f, 1f);

                    // Add subtle shadow to text for readability
                    var shadow = textObj.AddComponent<Shadow>();
                    shadow.effectColor = new Color(0.08f, 0.10f, 0.15f, 0.9f);
                    shadow.effectDistance = new Vector2(1.5f, -1.5f);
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
        /// نمایش نشانگر در مرکز بالای صفحه برای مدت زمان مشخص (پیش‌فرض ۳ ثانیه)
        /// </summary>
        public void ShowPrompt(KeyPromptType keyType, float duration = 3.0f, string optionalHint = "", Vector2? customOffset = null, Sprite customSprite = null)
        {
            EnsureUIHierarchy();
            if (containerRect == null || containerCanvasGroup == null) return;

            Sprite targetSprite = (keyType == KeyPromptType.Custom && customSprite != null) ? customSprite : GetSpriteForType(keyType);
            if (promptImage != null)
            {
                promptImage.sprite = targetSprite;
                promptImage.enabled = targetSprite != null;
            }

            if (hintTextLabel != null)
            {
                hintTextLabel.text = optionalHint ?? string.Empty;
                hintTextLabel.enabled = !string.IsNullOrEmpty(optionalHint);
            }

            Vector2 offset = customOffset ?? defaultScreenOffset;
            containerRect.anchoredPosition = offset;

            if (duration <= 0f) duration = defaultDuration;

            if (activePromptRoutine != null)
            {
                StopCoroutine(activePromptRoutine);
            }
            activePromptRoutine = StartCoroutine(PromptAnimationRoutine(duration));
        }

        private IEnumerator PromptAnimationRoutine(float holdDuration)
        {
            // فاز ۱: فید این روان همراه با افکت اسکیل ملایم
            float elapsed = 0f;
            Vector3 startScale = new Vector3(0.85f, 0.85f, 1f);
            Vector3 endScale = Vector3.one;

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

            // فاز ۲: ماندگاری روی صفحه (دقیقاً ۳ ثانیه یا مدت زمان تعیین‌شده)
            float holdElapsed = 0f;
            while (holdElapsed < holdDuration)
            {
                holdElapsed += Time.unscaledDeltaTime;
                // تنفس بسیار ملایم بصری
                float breath = 1.0f + Mathf.Sin(Time.unscaledTime * 4f) * 0.02f;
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
            containerRect.localScale = Vector3.one;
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
                containerRect.localScale = Vector3.one;
            }
        }
    }
}

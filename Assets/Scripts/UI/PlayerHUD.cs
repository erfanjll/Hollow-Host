using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HollowHost.UI
{
    /// <summary>
    /// مدیر نوار سلامت و پرتره کاراکتر بازیکن (Player HUD / Health Bar System).
    /// نمایش پرتره و فریم متناسب با هاست تسخیر شده (Ran, Giant, Javelin, Void)،
    /// کاهش خط خون قرمز از سمت راست به چپ هنگام دریافت دمیج،
    /// و حفظ نوار سلامت آخرین هاست در فرم روح.
    /// </summary>
    public class PlayerHUD : MonoBehaviour
    {
        public static PlayerHUD Instance { get; private set; }

        [Header("UI Image Elements")]
        [SerializeField] private Image frameImage;
        [SerializeField] private Image fillImage;
        [SerializeField] private Image backgroundImage;

        [Header("Host Frame Portraits (فریم و پرتره اختصاصی هر هاست)")]
        [SerializeField] private Sprite ranFrame;
        [SerializeField] private Sprite giantFrame;
        [SerializeField] private Sprite javelinFrame;
        [SerializeField] private Sprite voidFrame;
        [SerializeField] private Sprite bossFrame;

        [Header("Health Settings")]
        [SerializeField] private float maxHealth = 300f;
        [SerializeField] private float currentHealth = 300f;
        [SerializeField] private float smoothDrainSpeed = 8f;

        private float targetFillAmount = 1f;
        private Coroutine pulseRoutine;
        private Vector3 originalFrameScale = Vector3.one;

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            ResolveMissingReferences();
            ConfigureFillImage();

            if (frameImage != null)
            {
                originalFrameScale = frameImage.rectTransform.localScale;
            }
        }

        private void Start()
        {
            // Initial sync
            UpdateHealth(currentHealth, maxHealth);
        }

        private void Update()
        {
            if (fillImage != null)
            {
                // کاهش نرم و چشم‌نواز خط خون قرمز از سمت راست به چپ
                if (Mathf.Abs(fillImage.fillAmount - targetFillAmount) > 0.001f)
                {
                    fillImage.fillAmount = Mathf.MoveTowards(fillImage.fillAmount, targetFillAmount, Time.unscaledDeltaTime * smoothDrainSpeed);
                }
            }
        }

        /// <summary>
        /// تنظیم نوع پرتره و فریم بر اساس نام یا نوع هاست تسخیر شده، همراه با پر شدن کامل خون به ۳۰۰.
        /// </summary>
        public void SetHost(string hostName)
        {
            ResolveMissingReferences();

            string nameLower = (hostName ?? "").ToLower();
            Sprite targetSprite = voidFrame;

            if (nameLower.Contains("ran"))
            {
                targetSprite = ranFrame != null ? ranFrame : targetSprite;
            }
            else if (nameLower.Contains("giant"))
            {
                targetSprite = giantFrame != null ? giantFrame : targetSprite;
            }
            else if (nameLower.Contains("javelin") || nameLower.Contains("chime"))
            {
                targetSprite = javelinFrame != null ? javelinFrame : targetSprite;
            }
            else if (nameLower.Contains("boss"))
            {
                targetSprite = bossFrame != null ? bossFrame : targetSprite;
            }

            if (frameImage != null && targetSprite != null)
            {
                frameImage.sprite = targetSprite;
            }

            // هنگام ورود به هر هاست جدید، خون پر می‌شود (۳۰۰)
            currentHealth = maxHealth;
            targetFillAmount = 1f;
            if (fillImage != null)
            {
                fillImage.fillAmount = 1f;
            }

            Debug.Log($"[PlayerHUD] SetHost to '{hostName}' -> Frame updated, HP filled to {maxHealth}.");
        }

        /// <summary>
        /// به‌روزرسانی مقدار سلامت فعلی و ماکزیمم
        /// </summary>
        public void UpdateHealth(float current, float max)
        {
            maxHealth = Mathf.Max(1f, max);
            currentHealth = Mathf.Clamp(current, 0f, maxHealth);
            targetFillAmount = currentHealth / maxHealth;

            if (fillImage != null && fillImage.type != Image.Type.Filled)
            {
                ConfigureFillImage();
            }
        }

        /// <summary>
        /// فرخوانی به هنگام دمیج خوردن بازیکن: کاهش خط قرمز و افکت لرزش/پالس بصری
        /// </summary>
        public void OnHostDamaged(float current, float max)
        {
            UpdateHealth(current, max);

            if (gameObject.activeInHierarchy)
            {
                if (pulseRoutine != null) StopCoroutine(pulseRoutine);
                pulseRoutine = StartCoroutine(DamagePulseRoutine());
            }
        }

        private IEnumerator DamagePulseRoutine()
        {
            if (frameImage == null) yield break;

            // پالس آنی و بازگشت نرم
            frameImage.rectTransform.localScale = originalFrameScale * 1.04f;
            yield return new WaitForSecondsRealtime(0.06f);
            float elapsed = 0f;
            while (elapsed < 0.15f)
            {
                elapsed += Time.unscaledDeltaTime;
                frameImage.rectTransform.localScale = Vector3.Lerp(originalFrameScale * 1.04f, originalFrameScale, elapsed / 0.15f);
                yield return null;
            }
            frameImage.rectTransform.localScale = originalFrameScale;
            pulseRoutine = null;
        }

        private void ConfigureFillImage()
        {
            if (fillImage != null)
            {
                // تنظیم نوار به حالت Filled افقی از مبدا چپ (کم شدن از سمت راست)
                fillImage.type = Image.Type.Filled;
                fillImage.fillMethod = Image.FillMethod.Horizontal;
                fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                fillImage.fillClockwise = true;
            }
        }

        private void ResolveMissingReferences()
        {
            // Auto-find child images if not assigned in Inspector
            if (frameImage == null || fillImage == null || backgroundImage == null)
            {
                var images = GetComponentsInChildren<Image>(true);
                foreach (var img in images)
                {
                    string n = img.gameObject.name.ToLower();
                    if (n.Contains("frame") || (img.sprite != null && img.sprite.name.ToLower().Contains("health")))
                    {
                        if (frameImage == null) frameImage = img;
                    }
                    else if (n.Contains("fill") || n.Contains("blood") || n.Contains("(2)"))
                    {
                        if (fillImage == null) fillImage = img;
                    }
                    else if (n.Contains("back") || n.Contains("black") || n.Contains("(1)"))
                    {
                        if (backgroundImage == null) backgroundImage = img;
                    }
                }
            }

            // Auto-load sprites from Assets if unassigned in Editor
#if UNITY_EDITOR
            if (ranFrame == null)
                ranFrame = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Health-Ran.png");
            if (giantFrame == null)
                giantFrame = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Health-Giant.png");
            if (javelinFrame == null)
                javelinFrame = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Health-Javelin.png");
            if (voidFrame == null)
                voidFrame = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Health-Void.png");
            if (bossFrame == null)
                bossFrame = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Health-Boss.png");
#endif
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HollowHost.UI
{
    /// <summary>
    /// مدیر جامع سیستم رابط کاربری بازیکن (Player HUD & Ability System):
    /// ۱. نمایش پرتره و فریم متناسب با هاست تسخیر شده (Ran, Giant, Javelin, Void).
    /// ۲. نوار سلامت خط خون با کاهش نرم از راست به چپ هنگام دمیج خوردن.
    /// ۳. سیستم ابیلیتی‌های شارژشونده (جایگزین استامینا):
    ///    - اسلات چپ: ابیلیتی سلاح (کلیک راست) با زمان شارژ قابل تنظیم (پیش‌فرض ۳ ثانیه)
    ///    - اسلات راست: ابیلیتی دش با زمان شارژ قابل تنظیم (پیش‌فرض ۲ ثانیه)
    ///    - پر شدن بصری از پایین به بالا (Vertical Fill)
    ///    - تغییر خودکار آیکون‌ها متناسب با هر کاراکتر (Ran, Giant, Javelin)
    /// ۴. حفظ رابط کاربری آخرین هاست در فرم روح.
    /// </summary>
    public class PlayerHUD : MonoBehaviour
    {
        public static PlayerHUD Instance { get; private set; }

        [Header("Health Bar UI Elements")]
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
        [Tooltip("مدت زمان انیمیشن کاهش نرم خط خون هنگام دمیج خوردن به ثانیه")]
        [SerializeField] private float damageDrainDuration = 0.42f;
        [Tooltip("مدت زمان انیمیشن پر شدن خط خون در شروع تسخیر هاست جدید به ثانیه")]
        [SerializeField] private float hostFillUpDuration = 0.55f;

        [Header("Ability UI Elements (اسلات‌های ابیلیتی جایگزین استامینا)")]
        [Tooltip("تصویر پس‌زمینه/تاریک اسلات چپ (سلاح)")]
        [SerializeField] private Image weaponAbilityBackground;
        [Tooltip("تصویر شارژ شونده اسلات چپ (سلاح)")]
        [SerializeField] private Image weaponAbilityFill;
        [Tooltip("تصویر پس‌زمینه/تاریک اسلات راست (دش)")]
        [SerializeField] private Image dashAbilityBackground;
        [Tooltip("تصویر شارژ شونده اسلات راست (دش)")]
        [SerializeField] private Image dashAbilityFill;

        [Header("Ability Cooldown Settings (زمان شارژ بر حسب ثانیه - قابل تنظیم در اینسپکتور)")]
        [Tooltip("زمان شارژ ابیلیتی سلاح/ضربه سنگین (پیش‌فرض ۳ ثانیه)")]
        [SerializeField] private float weaponAbilityCooldown = 3.0f;
        [Tooltip("زمان شارژ ابیلیتی دش (پیش‌فرض ۲ ثانیه)")]
        [SerializeField] private float dashAbilityCooldown = 2.0f;

        [Header("Ability UI Dimensions & Scale (تنظیم ابعاد و مقیاس آیکون‌های زیر هلث‌بار)")]
        [Tooltip("مقیاس اندازه کلی آیکون‌های ابیلیتی شارژ شونده")]
        [SerializeField] private float abilityIconScale = 1.30f;
        [Tooltip("ابعاد پایه اسلات‌های ابیلیتی (عرض و ارتفاع بر حسب پیکسل)")]
        [SerializeField] private Vector2 abilitySlotDimensions = new Vector2(48f, 48f);

        [Header("Ability Sprites (آیکون‌های مربعی هر کاراکتر)")]
        [SerializeField] private Sprite ranWeaponSprite;     // Low Katana.png
        [SerializeField] private Sprite ranDashSprite;       // Ran-Dash.png
        [SerializeField] private Sprite giantWeaponSprite;   // High Hammer.png
        [SerializeField] private Sprite javelinWeaponSprite; // High-Spear.png
        [SerializeField] private Sprite javelinDashSprite;   // Javelin-Dash.png

        [Header("Initial Visibility (مخفی بودن UI در شروع بازی تا زمان تسخیر اولین هاست)")]
        [Tooltip("آیا در ابتدای بازی (حالت روح قبل از تسخیر اولین هاست) کل رابط کاربری سلامت و ابیلیتی مخفی باشد؟")]
        [SerializeField] private bool hideBeforeFirstPossession = true;
        [Tooltip("آیا هنگام خروج به حالت روح همواره HUD مخفی شود؟ (پیش‌فرض خیر: UI آخرین هاست حفظ می‌شود)")]
        [SerializeField] private bool hideInSoulModeAlways = false;

        private bool hasFirstHostBeenPossessed = false;
        private CanvasGroup canvasGroup;
        private Coroutine hudFadeRoutine;

        public bool HideInSoulModeAlways => hideInSoulModeAlways;
        public bool HasFirstHostBeenPossessed { get => hasFirstHostBeenPossessed; set => hasFirstHostBeenPossessed = value; }

        private float currentWeaponCharge;
        private float currentDashCharge;
        private float targetFillAmount = 1f;
        private Coroutine healthDrainRoutine;
        private Coroutine damageFlashRoutine;
        private Coroutine pulseRoutine;
        private Vector3 originalFrameScale = Vector3.one;
        private Color normalBloodColor = Color.white;

        // ابعاد پایه خط خون و پس‌زمینه مشکی جهت ریست و اعمال تغییرات اختصاصی هاست‌ها
        private Vector2 baseFillSizeDelta;
        private Vector2 baseFillAnchoredPos;
        private Vector2 baseBgSizeDelta;
        private Vector2 baseBgAnchoredPos;
        private bool hasCachedBaseHealthBarDimensions = false;

        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public float WeaponAbilityCooldown { get => weaponAbilityCooldown; set => weaponAbilityCooldown = value; }
        public float DashAbilityCooldown { get => dashAbilityCooldown; set => dashAbilityCooldown = value; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            ResolveMissingReferences();
            CacheBaseHealthBarDimensions();
            ConfigureHealthFillImage();
            ConfigureAbilityFillImages();

            if (fillImage != null)
            {
                normalBloodColor = fillImage.color;
            }

            if (frameImage != null)
            {
                originalFrameScale = frameImage.rectTransform.localScale;
            }

            // Start fully charged
            currentWeaponCharge = weaponAbilityCooldown;
            currentDashCharge = dashAbilityCooldown;

            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
        }

        private void Start()
        {
            maxHealth = 300f;
            currentHealth = 300f;
            targetFillAmount = 1f;
            if (fillImage != null)
            {
                fillImage.fillAmount = 1f;
            }
            UpdateHealth(currentHealth, maxHealth, false);
            UpdateAbilityVisuals();

            // مخفی‌سازی کامل نوار سلامت و ابیلیتی‌ها در شروع بازی پیش از ورود به اولین هاست
            if (hideBeforeFirstPossession && !hasFirstHostBeenPossessed)
            {
                if (Soul.PossessionManager.Instance != null && !Soul.PossessionManager.Instance.IsSoulForm && Soul.PossessionManager.Instance.CurrentHost != null)
                {
                    hasFirstHostBeenPossessed = true;
                    SetHUDVisible(true, immediate: true);
                }
                else
                {
                    SetHUDVisible(false, immediate: true);
                }
            }
        }

        private float skillDrainTimer = 0f;
        public bool IsSkillDrained => skillDrainTimer > 0f;

        public void DrainAbilities(float duration)
        {
            skillDrainTimer = Mathf.Max(skillDrainTimer, duration);
            currentWeaponCharge = 0f;
            currentDashCharge = 0f;
            UpdateAbilityVisuals();
            Debug.Log($"<color=red>[PlayerHUD] Abilities sealed/drained by Boss for {duration} seconds!</color>");
        }

        private void Update()
        {
            // ۱. نظارت بر انیمیشن خون و ضربان هشدار خون کم
            if (fillImage != null)
            {
                // هشدار ضربان نبض خون هنگامی که اچ پی زیر ۲۵٪ است (زیر ۷۵ از ۳۰۰)
                float healthRatio = maxHealth > 0f ? (currentHealth / maxHealth) : 1f;
                if (healthRatio > 0f && healthRatio <= 0.25f && damageFlashRoutine == null)
                {
                    float pulse = 0.70f + 0.30f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7.0f));
                    fillImage.color = new Color(normalBloodColor.r, normalBloodColor.g * pulse, normalBloodColor.b * pulse, normalBloodColor.a);
                }
                else if (damageFlashRoutine == null)
                {
                    fillImage.color = normalBloodColor;
                }
            }

            // ۲. اگر مهارت‌ها توسط باس دزدیده شده باشند، تا پایان تایمر شارژ نمی‌شوند
            if (skillDrainTimer > 0f)
            {
                skillDrainTimer -= Time.deltaTime;
            }
            else
            {
                // ۳. شارژ شدن پیوسته ابیلیتی سلاح و پر شدن از پایین به بالا
                if (currentWeaponCharge < weaponAbilityCooldown)
                {
                    currentWeaponCharge = Mathf.Min(weaponAbilityCooldown, currentWeaponCharge + Time.deltaTime);
                }

                // ۴. شارژ شدن پیوسته ابیلیتی دش و پر شدن از پایین به بالا
                if (currentDashCharge < dashAbilityCooldown)
                {
                    currentDashCharge = Mathf.Min(dashAbilityCooldown, currentDashCharge + Time.deltaTime);
                }
            }

            UpdateAbilityVisuals();
        }

        private void UpdateAbilityVisuals()
        {
            if (weaponAbilityFill != null)
            {
                float ratio = weaponAbilityCooldown > 0f ? Mathf.Clamp01(currentWeaponCharge / weaponAbilityCooldown) : 1f;
                weaponAbilityFill.fillAmount = ratio;
            }

            if (dashAbilityFill != null)
            {
                float ratio = dashAbilityCooldown > 0f ? Mathf.Clamp01(currentDashCharge / dashAbilityCooldown) : 1f;
                dashAbilityFill.fillAmount = ratio;
            }
        }

        #region Ability Public API
        /// <summary>
        /// بررسی آماده بودن ابیلیتی سلاح (کلیک راست سنگین)
        /// </summary>
        public bool CanUseWeaponAbility()
        {
            if (IsSkillDrained) return false;
            return currentWeaponCharge >= (weaponAbilityCooldown - 0.01f);
        }

        /// <summary>
        /// مصرف شارژ ابیلیتی سلاح در صورت آماده بودن (خالی شدن و شروع شارژ مجدد از پایین به بالا)
        /// </summary>
        public bool TryUseWeaponAbility()
        {
            if (CanUseWeaponAbility())
            {
                currentWeaponCharge = 0f;
                UpdateAbilityVisuals();
                return true;
            }
            return false;
        }

        /// <summary>
        /// بررسی آماده بودن ابیلیتی دش
        /// </summary>
        public bool CanUseDashAbility()
        {
            if (IsSkillDrained) return false;

            // اگر هاست فعال دش ندارد (مانند غول)، ممانعت کن
            if (Soul.PossessionManager.Instance != null && Soul.PossessionManager.Instance.CurrentHost != null)
            {
                if (!Soul.PossessionManager.Instance.CurrentHost.AllowDash)
                {
                    return false;
                }
            }

            return currentDashCharge >= (dashAbilityCooldown - 0.01f);
        }

        /// <summary>
        /// مصرف شارژ ابیلیتی دش در صورت آماده بودن (خالی شدن و شروع شارژ مجدد از پایین به بالا)
        /// </summary>
        public bool TryUseDashAbility()
        {
            if (CanUseDashAbility())
            {
                currentDashCharge = 0f;
                UpdateAbilityVisuals();
                return true;
            }
            return false;
        }

        public float GetWeaponCharge() => currentWeaponCharge;
        public float GetDashCharge() => currentDashCharge;

        public void SetAbilityCharges(float weaponCharge, float dashCharge)
        {
            currentWeaponCharge = Mathf.Clamp(weaponCharge, 0f, weaponAbilityCooldown);
            currentDashCharge = Mathf.Clamp(dashCharge, 0f, dashAbilityCooldown);
            UpdateAbilityVisuals();
        }

        public void ResetAbilitiesToFull()
        {
            currentWeaponCharge = weaponAbilityCooldown;
            currentDashCharge = dashAbilityCooldown;
            UpdateAbilityVisuals();
        }
        #endregion

        #region Host & Frame Switching
        /// <summary>
        /// تنظیم نوع پرتره، فریم و آیکون‌های ابیلیتی بر اساس هاست تسخیر شده، همراه با پر شدن خون به ۳۰۰ و شارژ کامل ابیلیتی‌ها.
        /// </summary>
        public void SetHost(string hostName, float hp = -1f, float maxHp = -1f, bool isFirstPossession = true)
        {
            ResolveMissingReferences();

            string nameLower = (hostName ?? "").ToLower();
            Sprite targetSprite = voidFrame;

            if (nameLower.Contains("ran"))
            {
                targetSprite = ranFrame != null ? ranFrame : targetSprite;
                ApplyAbilitySprites(ranWeaponSprite, ranDashSprite, true);
            }
            else if (nameLower.Contains("giant"))
            {
                targetSprite = giantFrame != null ? giantFrame : targetSprite;
                // غول دش ندارد؛ اسلات راست غیرفعال می‌شود
                ApplyAbilitySprites(giantWeaponSprite, null, false);
            }
            else if (nameLower.Contains("javelin") || nameLower.Contains("chime"))
            {
                targetSprite = javelinFrame != null ? javelinFrame : targetSprite;
                ApplyAbilitySprites(javelinWeaponSprite, javelinDashSprite, true);
            }
            else if (nameLower.Contains("boss"))
            {
                targetSprite = bossFrame != null ? bossFrame : targetSprite;
            }

            if (frameImage != null && targetSprite != null)
            {
                frameImage.sprite = targetSprite;
            }

            // تنظیم ۳ درصدی عرض خط خون و پس‌زمینه از سمت راست منحصراً برای هاست غول (Giant)
            bool isGiant = nameLower.Contains("giant");
            ApplyGiantHealthBarAdjustment(isGiant);

            if (maxHp > 0f) maxHealth = maxHp;
            else if (maxHealth <= 0f) maxHealth = 300f;

            if (hp >= 0f) currentHealth = Mathf.Clamp(hp, 0f, maxHealth);
            else currentHealth = maxHealth;

            targetFillAmount = Mathf.Clamp01(currentHealth / maxHealth);

            if (fillImage != null)
            {
                ConfigureHealthFillImage();
                if (healthDrainRoutine != null) StopCoroutine(healthDrainRoutine);

                if (isFirstPossession && gameObject.activeInHierarchy)
                {
                    healthDrainRoutine = StartCoroutine(AnimateHealthFillRoutine(targetFillAmount, hostFillUpDuration));
                }
                else
                {
                    fillImage.fillAmount = targetFillAmount;
                }
            }

            ResetAbilitiesToFull();

            // با ورود به هاست، اگر UI مخفی بوده فوراً با افکت نمایان می‌شود
            hasFirstHostBeenPossessed = true;
            SetHUDVisible(true, immediate: false);

            Debug.Log($"[PlayerHUD] SetHost to '{hostName}' (FirstPossession: {isFirstPossession}) -> Frame updated, HP set to {currentHealth}/{maxHealth} (fill: {targetFillAmount}).");
        }

        public void SetHUDVisible(bool visible, bool immediate = false)
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            if (immediate)
            {
                if (hudFadeRoutine != null) StopCoroutine(hudFadeRoutine);
                canvasGroup.alpha = visible ? 1f : 0f;
                canvasGroup.interactable = visible;
                canvasGroup.blocksRaycasts = visible;
            }
            else
            {
                if (hudFadeRoutine != null) StopCoroutine(hudFadeRoutine);
                if (gameObject.activeInHierarchy)
                {
                    hudFadeRoutine = StartCoroutine(FadeHUDGroupRoutine(visible ? 1f : 0f, 0.45f));
                }
                else
                {
                    canvasGroup.alpha = visible ? 1f : 0f;
                }
                canvasGroup.interactable = visible;
                canvasGroup.blocksRaycasts = visible;
            }
        }

        private IEnumerator FadeHUDGroupRoutine(float targetAlpha, float duration)
        {
            if (canvasGroup == null) yield break;
            float startAlpha = canvasGroup.alpha;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
                yield return null;
            }
            canvasGroup.alpha = targetAlpha;
            hudFadeRoutine = null;
        }

        private void ApplyAbilitySprites(Sprite weaponSprite, Sprite dashSprite, bool hasDash)
        {
            if (weaponSprite == null || (hasDash && dashSprite == null))
            {
                AutoLoadAbilitySprites();
            }

            if (weaponSprite == null) weaponSprite = ranWeaponSprite;
            if (hasDash && dashSprite == null) dashSprite = ranDashSprite;

            if (weaponSprite != null)
            {
                if (weaponAbilityBackground != null) weaponAbilityBackground.sprite = weaponSprite;
                if (weaponAbilityFill != null) weaponAbilityFill.sprite = weaponSprite;
            }

            if (weaponAbilityFill != null)
            {
                weaponAbilityFill.gameObject.SetActive(true);
            }
            if (weaponAbilityBackground != null)
            {
                weaponAbilityBackground.gameObject.SetActive(true);
            }

            if (hasDash)
            {
                if (dashAbilityBackground != null)
                {
                    dashAbilityBackground.gameObject.SetActive(true);
                    if (dashSprite != null) dashAbilityBackground.sprite = dashSprite;
                }
                if (dashAbilityFill != null)
                {
                    dashAbilityFill.gameObject.SetActive(true);
                    if (dashSprite != null) dashAbilityFill.sprite = dashSprite;
                }
            }
            else
            {
                // کاراکترهایی مثل غول که دش ندارند
                if (dashAbilityBackground != null) dashAbilityBackground.gameObject.SetActive(false);
                if (dashAbilityFill != null) dashAbilityFill.gameObject.SetActive(false);
            }

            ConfigureAbilityFillImages();
        }
        #endregion

        #region Health Management
        public void UpdateHealth(float current, float max, bool animate = false)
        {
            maxHealth = Mathf.Max(1f, max);
            currentHealth = Mathf.Clamp(current, 0f, maxHealth);
            targetFillAmount = currentHealth / maxHealth;

            if (fillImage != null)
            {
                if (fillImage.type != Image.Type.Filled)
                {
                    ConfigureHealthFillImage();
                }

                if (!animate)
                {
                    if (healthDrainRoutine != null) StopCoroutine(healthDrainRoutine);
                    fillImage.fillAmount = targetFillAmount;
                }
                else
                {
                    // اگر در حال اجرای انیمیشن پر شدن اولیه در شروع هاست هستیم، آن را قطع نکن
                    if (current >= max - 0.01f && healthDrainRoutine != null)
                    {
                        return;
                    }

                    if (healthDrainRoutine != null) StopCoroutine(healthDrainRoutine);
                    healthDrainRoutine = StartCoroutine(AnimateHealthDrainRoutine(targetFillAmount, damageDrainDuration));
                }
            }
        }

        public void OnHostDamaged(float current, float max)
        {
            UpdateHealth(current, max, true);

            if (gameObject.activeInHierarchy)
            {
                if (damageFlashRoutine != null) StopCoroutine(damageFlashRoutine);
                damageFlashRoutine = StartCoroutine(DamageFlashRoutine());

                if (pulseRoutine != null) StopCoroutine(pulseRoutine);
                pulseRoutine = StartCoroutine(DamagePulseRoutine());
            }
        }

        private IEnumerator AnimateHealthDrainRoutine(float targetFill, float duration)
        {
            if (fillImage == null) yield break;

            float startFill = fillImage.fillAmount;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                // منحنی سه‌بعدی نرم (Cubic Ease-Out): شروع فوری واکنش به دمیج و توقف ملایم و دقیق روی خط خون
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                fillImage.fillAmount = Mathf.Lerp(startFill, targetFill, ease);
                yield return null;
            }

            fillImage.fillAmount = targetFill;
            healthDrainRoutine = null;
        }

        private IEnumerator AnimateHealthFillRoutine(float targetFill, float duration)
        {
            if (fillImage == null) yield break;

            float startFill = 0f; // پر شدن جذاب از ابتدا تا ۱۰۰٪
            fillImage.fillAmount = startFill;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                // منحنی نرم پر شدن (Quad Ease-Out)
                float ease = 1f - Mathf.Pow(1f - t, 2.5f);
                fillImage.fillAmount = Mathf.Lerp(startFill, targetFill, ease);
                yield return null;
            }

            fillImage.fillAmount = targetFill;
            healthDrainRoutine = null;
        }

        private IEnumerator DamageFlashRoutine()
        {
            if (fillImage == null) yield break;

            // درخشش روشن روی خط خون در لحظه اصابت ضربه
            fillImage.color = new Color(1f, 0.65f, 0.65f, 1f);
            yield return new WaitForSecondsRealtime(0.07f);

            float elapsed = 0f;
            float duration = 0.16f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                fillImage.color = Color.Lerp(new Color(1f, 0.65f, 0.65f, 1f), normalBloodColor, elapsed / duration);
                yield return null;
            }
            fillImage.color = normalBloodColor;
            damageFlashRoutine = null;
        }

        private IEnumerator DamagePulseRoutine()
        {
            if (frameImage == null) yield break;

            Vector3 baseScale = originalFrameScale != Vector3.zero ? originalFrameScale : Vector3.one;
            frameImage.rectTransform.localScale = baseScale * 1.045f;
            yield return new WaitForSecondsRealtime(0.05f);

            float elapsed = 0f;
            float duration = 0.16f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                frameImage.rectTransform.localScale = Vector3.Lerp(baseScale * 1.045f, baseScale, elapsed / duration);
                yield return null;
            }
            frameImage.rectTransform.localScale = baseScale;
            pulseRoutine = null;
        }
        #endregion

        #region UI Configurations & Setup
        public void CacheBaseHealthBarDimensions()
        {
            if (hasCachedBaseHealthBarDimensions) return;
            ResolveMissingReferences();

            if (fillImage != null)
            {
                baseFillSizeDelta = fillImage.rectTransform.sizeDelta;
                baseFillAnchoredPos = fillImage.rectTransform.anchoredPosition;
            }
            if (backgroundImage != null)
            {
                baseBgSizeDelta = backgroundImage.rectTransform.sizeDelta;
                baseBgAnchoredPos = backgroundImage.rectTransform.anchoredPosition;
            }

            if (fillImage != null && backgroundImage != null)
            {
                hasCachedBaseHealthBarDimensions = true;
            }
        }

        public void ApplyGiantHealthBarAdjustment(bool isGiant)
        {
            if (!hasCachedBaseHealthBarDimensions)
            {
                CacheBaseHealthBarDimensions();
                if (!hasCachedBaseHealthBarDimensions) return;
            }

            if (isGiant)
            {
                // ۳ درصد افزایش عرض خط خون و پس‌زمینه مشکی منحصراً از سمت راست برای پوشش کامل فریم جاینت
                if (fillImage != null)
                {
                    float fillDeltaX = baseFillSizeDelta.x * 0.03f;
                    fillImage.rectTransform.sizeDelta = new Vector2(baseFillSizeDelta.x + fillDeltaX, baseFillSizeDelta.y);
                    fillImage.rectTransform.anchoredPosition = new Vector2(baseFillAnchoredPos.x + (fillDeltaX * 0.5f), baseFillAnchoredPos.y);
                }

                if (backgroundImage != null)
                {
                    float bgDeltaX = baseBgSizeDelta.x * 0.03f;
                    backgroundImage.rectTransform.sizeDelta = new Vector2(baseBgSizeDelta.x + bgDeltaX, baseBgSizeDelta.y);
                    backgroundImage.rectTransform.anchoredPosition = new Vector2(baseBgAnchoredPos.x + (bgDeltaX * 0.5f), baseBgAnchoredPos.y);
                }
            }
            else
            {
                // بازگردانی دقیق به ابعاد و موقعیت پایه برای سایر هاست‌ها
                if (fillImage != null)
                {
                    fillImage.rectTransform.sizeDelta = baseFillSizeDelta;
                    fillImage.rectTransform.anchoredPosition = baseFillAnchoredPos;
                }

                if (backgroundImage != null)
                {
                    backgroundImage.rectTransform.sizeDelta = baseBgSizeDelta;
                    backgroundImage.rectTransform.anchoredPosition = baseBgAnchoredPos;
                }
            }
        }

        private void ConfigureHealthFillImage()
        {
            if (fillImage != null)
            {
                fillImage.type = Image.Type.Filled;
                fillImage.fillMethod = Image.FillMethod.Horizontal;
                fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                fillImage.fillClockwise = true;
            }
        }

        private void ConfigureAbilityFillImages()
        {
            if (weaponAbilityFill != null)
            {
                weaponAbilityFill.type = Image.Type.Filled;
                weaponAbilityFill.fillMethod = Image.FillMethod.Vertical;
                weaponAbilityFill.fillOrigin = (int)Image.OriginVertical.Bottom; // پر شدن از پایین به بالا
                weaponAbilityFill.color = Color.white;
            }

            if (weaponAbilityBackground != null)
            {
                // پس‌زمینه نیمه‌تاریک و کدر
                weaponAbilityBackground.color = new Color(0.22f, 0.22f, 0.22f, 0.75f);
            }

            if (dashAbilityFill != null)
            {
                dashAbilityFill.type = Image.Type.Filled;
                dashAbilityFill.fillMethod = Image.FillMethod.Vertical;
                dashAbilityFill.fillOrigin = (int)Image.OriginVertical.Bottom; // پر شدن از پایین به بالا
                dashAbilityFill.color = Color.white;
            }

            if (dashAbilityBackground != null)
            {
                dashAbilityBackground.color = new Color(0.22f, 0.22f, 0.22f, 0.75f);
            }

            ApplyAbilityIconScaling();
        }

        public void ApplyAbilityIconScaling()
        {
            Vector2 targetSize = abilitySlotDimensions * abilityIconScale;
            if (weaponAbilityBackground != null)
            {
                var rt = weaponAbilityBackground.rectTransform;
                if (rt != null) rt.sizeDelta = targetSize;
            }
            if (weaponAbilityFill != null)
            {
                var rt = weaponAbilityFill.rectTransform;
                if (rt != null) rt.sizeDelta = targetSize;
            }
            if (dashAbilityBackground != null)
            {
                var rt = dashAbilityBackground.rectTransform;
                if (rt != null) rt.sizeDelta = targetSize;
            }
            if (dashAbilityFill != null)
            {
                var rt = dashAbilityFill.rectTransform;
                if (rt != null) rt.sizeDelta = targetSize;
            }
        }

        private void ResolveMissingReferences()
        {
            if (frameImage == null || fillImage == null || backgroundImage == null ||
                weaponAbilityFill == null || dashAbilityFill == null)
            {
                var images = GetComponentsInChildren<Image>(true);
                foreach (var img in images)
                {
                    string n = img.gameObject.name.ToLower();
                    if (n.Contains("frame") || (img.sprite != null && img.sprite.name.ToLower().Contains("health")))
                    {
                        if (frameImage == null) frameImage = img;
                    }
                    else if (n == "healthbar_fill" || n.Contains("blood"))
                    {
                        if (fillImage == null) fillImage = img;
                    }
                    else if (n == "healthbar_background" || n.Contains("black"))
                    {
                        if (backgroundImage == null) backgroundImage = img;
                    }
                    else if (n.Contains("weapon") && n.Contains("fill"))
                    {
                        if (weaponAbilityFill == null) weaponAbilityFill = img;
                    }
                    else if (n.Contains("weapon") && (n.Contains("back") || n.Contains("bg")))
                    {
                        if (weaponAbilityBackground == null) weaponAbilityBackground = img;
                    }
                    else if (n.Contains("dash") && n.Contains("fill"))
                    {
                        if (dashAbilityFill == null) dashAbilityFill = img;
                    }
                    else if (n.Contains("dash") && (n.Contains("back") || n.Contains("bg")))
                    {
                        if (dashAbilityBackground == null) dashAbilityBackground = img;
                    }
                }
            }

            AutoLoadAbilitySprites();
        }

        public void AutoLoadAbilitySprites()
        {
            if (ranFrame == null) ranFrame = Resources.Load<Sprite>("Sprites/UI/Health-Ran");
            if (giantFrame == null) giantFrame = Resources.Load<Sprite>("Sprites/UI/Health-Giant");
            if (javelinFrame == null) javelinFrame = Resources.Load<Sprite>("Sprites/UI/Health-Javelin");
            if (voidFrame == null) voidFrame = Resources.Load<Sprite>("Sprites/UI/Health-Void");
            if (bossFrame == null) bossFrame = Resources.Load<Sprite>("Sprites/UI/Health-Boss");

            if (ranWeaponSprite == null)
            {
                ranWeaponSprite = Resources.Load<Sprite>("UI/AbilityIcons/Katana") ??
                                  Resources.Load<Sprite>("Sprites/UI/newUI/Katana") ??
                                  Resources.Load<Sprite>("Sprites/UI/Low Katana");
            }
            if (ranDashSprite == null)
            {
                ranDashSprite = Resources.Load<Sprite>("UI/AbilityIcons/Dash-Ran") ??
                                Resources.Load<Sprite>("Sprites/UI/newUI/Dash-Ran") ??
                                Resources.Load<Sprite>("Sprites/UI/Ran-Dash");
            }
            if (giantWeaponSprite == null)
            {
                giantWeaponSprite = Resources.Load<Sprite>("UI/AbilityIcons/High Hammer") ??
                                    Resources.Load<Sprite>("Sprites/UI/newUI/High Hammer") ??
                                    Resources.Load<Sprite>("Sprites/UI/High Hammer");
            }
            if (javelinWeaponSprite == null)
            {
                javelinWeaponSprite = Resources.Load<Sprite>("UI/AbilityIcons/Spear") ??
                                      Resources.Load<Sprite>("Sprites/UI/newUI/Spear") ??
                                      Resources.Load<Sprite>("Sprites/UI/High-Spear");
            }
            if (javelinDashSprite == null)
            {
                javelinDashSprite = Resources.Load<Sprite>("UI/AbilityIcons/Dash-Javelin") ??
                                    Resources.Load<Sprite>("Sprites/UI/newUI/Dash-Javelin") ??
                                    Resources.Load<Sprite>("Sprites/UI/Javelin-Dash");
            }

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

            if (ranWeaponSprite == null)
                ranWeaponSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/newUI/Katana.png") ??
                                  UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Low Katana.png");
            if (ranDashSprite == null)
                ranDashSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/newUI/Dash-Ran.png") ??
                                UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Ran-Dash.png");
            if (giantWeaponSprite == null)
                giantWeaponSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/newUI/High Hammer.png") ??
                                    UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/High Hammer.png");
            if (javelinWeaponSprite == null)
                javelinWeaponSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/newUI/Spear.png") ??
                                      UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/High-Spear.png");
            if (javelinDashSprite == null)
                javelinDashSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/newUI/Dash-Javelin.png") ??
                                    UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Javelin-Dash.png");
#endif
        }
        #endregion
    }
}

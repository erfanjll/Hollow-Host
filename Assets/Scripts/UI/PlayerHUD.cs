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
        [SerializeField] private float smoothDrainSpeed = 8f;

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

        [Header("Ability Sprites (آیکون‌های مربعی هر کاراکتر)")]
        [SerializeField] private Sprite ranWeaponSprite;     // Low Katana.png
        [SerializeField] private Sprite ranDashSprite;       // Ran-Dash.png
        [SerializeField] private Sprite giantWeaponSprite;   // High Hammer.png
        [SerializeField] private Sprite javelinWeaponSprite; // High-Spear.png
        [SerializeField] private Sprite javelinDashSprite;   // Javelin-Dash.png

        private float currentWeaponCharge;
        private float currentDashCharge;
        private float targetFillAmount = 1f;
        private Coroutine pulseRoutine;
        private Vector3 originalFrameScale = Vector3.one;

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
            ConfigureHealthFillImage();
            ConfigureAbilityFillImages();

            if (frameImage != null)
            {
                originalFrameScale = frameImage.rectTransform.localScale;
            }

            // Start fully charged
            currentWeaponCharge = weaponAbilityCooldown;
            currentDashCharge = dashAbilityCooldown;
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
            UpdateHealth(currentHealth, maxHealth);
            UpdateAbilityVisuals();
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
            // ۱. کاهش نرم نوار خون
            if (fillImage != null)
            {
                if (Mathf.Abs(fillImage.fillAmount - targetFillAmount) > 0.001f)
                {
                    fillImage.fillAmount = Mathf.MoveTowards(fillImage.fillAmount, targetFillAmount, Time.unscaledDeltaTime * smoothDrainSpeed);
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
            // اگر اسلات دش مخفی یا غیرفعال است (مثلاً برای غول)، اجازه دش نده
            if (dashAbilityFill != null && !dashAbilityFill.gameObject.activeInHierarchy)
            {
                return false;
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
        public void SetHost(string hostName)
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

            // ورود به هر هاست جدید: خون پر می‌شود (۳۰۰) و ابیلیتی‌ها شارژ کامل
            currentHealth = maxHealth;
            targetFillAmount = 1f;
            if (fillImage != null)
            {
                fillImage.fillAmount = 1f;
            }

            ResetAbilitiesToFull();
            Debug.Log($"[PlayerHUD] SetHost to '{hostName}' -> Frame and Abilities updated, HP filled to {maxHealth}.");
        }

        private void ApplyAbilitySprites(Sprite weaponSprite, Sprite dashSprite, bool hasDash)
        {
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

            if (hasDash && dashSprite != null)
            {
                if (dashAbilityBackground != null)
                {
                    dashAbilityBackground.gameObject.SetActive(true);
                    dashAbilityBackground.sprite = dashSprite;
                }
                if (dashAbilityFill != null)
                {
                    dashAbilityFill.gameObject.SetActive(true);
                    dashAbilityFill.sprite = dashSprite;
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
        public void UpdateHealth(float current, float max)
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
                if (currentHealth >= maxHealth - 0.01f)
                {
                    fillImage.fillAmount = 1f;
                }
            }
        }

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
        #endregion

        #region UI Configurations & Setup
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
                ranWeaponSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Low Katana.png");
            if (ranDashSprite == null)
                ranDashSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Ran-Dash.png");
            if (giantWeaponSprite == null)
                giantWeaponSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/High Hammer.png");
            if (javelinWeaponSprite == null)
                javelinWeaponSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/High-Spear.png");
            if (javelinDashSprite == null)
                javelinDashSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Javelin-Dash.png");
#endif
        }
        #endregion
    }
}

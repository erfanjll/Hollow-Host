using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using HollowHost.AI;

namespace HollowHost.UI
{
    /// <summary>
    /// کنترلر نوار سلامت بالای صفحه برای باس (Boss Screen-Top Health Bar UI):
    /// ۱. اتصال خودکار به باس موجود در صحنه (BossAI) و دریافت میزان سلامتی و فازها
    /// ۲. همگام‌سازی لحظه‌ای با کم و زیاد شدن currentHealth باس (چه در گیم‌پلی، چه در اینسپکتور، چه با هیل یا دمیج)
    /// ۳. انیمیشن نرم کاهش خط سلامت (Smooth Fill) به همراه نوار سایه تأخیری (Ghost/Chip Bar)
    /// ۴. پشتیبانی همزمان از Image (نوع Filled، Simple یا Sliced) و Slider استاندارد یونیتی
    /// ۵. نمایش دیباگ زنده در اینسپکتور جهت اطمینان از مقداردهی
    /// </summary>
    public class BossHealthBarUI : MonoBehaviour
    {
        public static BossHealthBarUI Instance { get; private set; }

        [Header("--- رفرنس باس (Boss Reference) ---")]
        [Tooltip("اگر خالی باشد به طور خودکار باس موجود در صحنه را پیدا می‌کند")]
        [SerializeField] private BossAI boss;

        [Header("--- عناصر گرافیکی رابط کاربری (UI Elements) ---")]
        [Tooltip("تصویر پرشونده اصلی خط سلامت باس (Image با حالت Filled یا معمولی)")]
        [SerializeField] private Image fillImage;

        [Tooltip("تصویر نوار دنباله‌دار/روح خط سلامت که با تأخیر کم می‌شود (Ghost/Chip Bar)")]
        [SerializeField] private Image ghostFillImage;

        [Tooltip("اسلایدر سلامت در صورتی که به جای Image از Slider استفاده شده باشد")]
        [SerializeField] private Slider healthSlider;

        [Tooltip("تصویر فریم دور خط سلامت")]
        [SerializeField] private Image frameImage;

        [Tooltip("تصویر پس‌زمینه خط سلامت")]
        [SerializeField] private Image backgroundImage;

        [Tooltip("متن نام باس (TextMeshPro)")]
        [SerializeField] private TMPro.TextMeshProUGUI bossNameText;

        [Tooltip("متن نام باس (Legacy UI Text)")]
        [SerializeField] private Text bossNameLegacyText;

        [Tooltip("متن عددی سلامت مانند 1200 / 1200 (اختیاری)")]
        [SerializeField] private TMPro.TextMeshProUGUI healthNumbersText;

        [Tooltip("گروه شفافیت کل نوار سلامت باس برای Fade In / Fade Out نرم")]
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("--- تنظیمات انیمیشن و زمان‌بندی (Animation Settings) ---")]
        [Tooltip("کاهش فوری بدون انیمیشن برای تست سریع (تیک بخورد فورا آپدیت می‌شود)")]
        [SerializeField] private bool instantUpdate = false;

        [Tooltip("سرعت تغییر نرم خط سلامت")]
        [SerializeField] private float smoothDrainSpeed = 5.0f;

        [Tooltip("مدت زمان مکث نوار دنباله‌دار زرد/سفید قبل از کاهش (ثانیه)")]
        [SerializeField] private float ghostDelay = 0.40f;

        [Tooltip("سرعت کاهش نوار دنباله‌دار پس از پایان مکث")]
        [SerializeField] private float ghostCatchupSpeed = 3.0f;

        [Tooltip("رنگ خط خون در فاز ۱")]
        [SerializeField] private Color phase1HealthColor = new Color(0.95f, 0.20f, 0.20f, 1f);

        [Tooltip("رنگ خط خون در فاز ۲ (سرخ آتشین/اهریمنی)")]
        [SerializeField] private Color phase2HealthColor = new Color(1.0f, 0.08f, 0.12f, 1f);

        [Header("--- تنظیمات نمایش (Visibility Settings) ---")]
        [Tooltip("مخفی ماندن نوار سلامت تا قبل از ورود به دید یا شروع درگیری با باس")]
        [SerializeField] private bool hideUntilEngaged = false;

        [Header("--- مانیتور زنده وضعیت (Live Debug Status) ---")]
        [SerializeField] private float currentHpDisplay;
        [SerializeField] private float maxHpDisplay;
        [SerializeField] private float fillPercentDisplay;

        private float targetFillRatio = 1f;
        private float currentFillRatio = 1f;
        private float ghostFillRatio = 1f;
        private float ghostDelayTimer = 0f;
        private float lastObservedHealth = -1f;
        private float lastObservedMaxHealth = -1f;
        private float initialFillWidth = -1f;
        private bool isBossDefeated = false;
        private bool isPhase2Active = false;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            AutoBindReferences();

            if (fillImage != null && fillImage.rectTransform != null)
            {
                initialFillWidth = fillImage.rectTransform.sizeDelta.x;
            }
        }

        private void Start()
        {
            if (boss == null)
            {
                boss = FindAnyObjectByType<BossAI>();
            }

            if (boss != null)
            {
                BindBoss(boss);
            }
            else
            {
                Debug.LogWarning("[BossHealthBarUI] BossAI not found yet in scene. Waiting for spawn...");
            }

            if (hideUntilEngaged && canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
            }
        }

        private void OnDestroy()
        {
            if (boss != null)
            {
                boss.OnHealthChanged -= HandleHealthChanged;
                boss.OnPhaseChanged -= HandlePhaseChanged;
                boss.OnBossDefeated -= HandleBossDefeated;
            }
        }

        /// <summary>
        /// اتصال داینامیک به باس جدید و شنیدن رویدادهای سلامتی آن
        /// </summary>
        public void BindBoss(BossAI targetBoss)
        {
            if (boss != null)
            {
                boss.OnHealthChanged -= HandleHealthChanged;
                boss.OnPhaseChanged -= HandlePhaseChanged;
                boss.OnBossDefeated -= HandleBossDefeated;
            }

            boss = targetBoss;
            if (boss == null) return;

            boss.OnHealthChanged += HandleHealthChanged;
            boss.OnPhaseChanged += HandlePhaseChanged;
            boss.OnBossDefeated += HandleBossDefeated;

            lastObservedHealth = boss.CurrentHealth;
            lastObservedMaxHealth = boss.MaxHealth;

            float initialRatio = (boss.MaxHealth > 0f) ? Mathf.Clamp01(boss.CurrentHealth / boss.MaxHealth) : 1f;
            targetFillRatio = initialRatio;
            currentFillRatio = initialRatio;
            ghostFillRatio = initialRatio;

            ApplyFill(initialRatio);

            if (bossNameText != null)
            {
                bossNameText.text = "HOLLOW SOVEREIGN";
            }
            if (bossNameLegacyText != null)
            {
                bossNameLegacyText.text = "HOLLOW SOVEREIGN";
            }

            UpdateHealthText(boss.CurrentHealth, boss.MaxHealth);

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
            }
        }

        private void Update()
        {
            // اگر به هر دلیلی باس هنوز ست نشده باشد، مجدد جستجو کن
            if (boss == null)
            {
                boss = FindAnyObjectByType<BossAI>();
                if (boss != null)
                {
                    BindBoss(boss);
                }
                return;
            }

            // نظارت لحظه‌ای فریم به فریم بر مقدار currentHealth و maxHealth باس
            float curHp = boss.CurrentHealth;
            float maxHp = boss.MaxHealth;
            currentHpDisplay = curHp;
            maxHpDisplay = maxHp;
            fillPercentDisplay = (maxHp > 0f) ? (curHp / maxHp) * 100f : 0f;

            if (Mathf.Abs(curHp - lastObservedHealth) > 0.005f || Mathf.Abs(maxHp - lastObservedMaxHealth) > 0.005f)
            {
                lastObservedHealth = curHp;
                lastObservedMaxHealth = maxHp;
                HandleHealthChanged(curHp, maxHp);
            }

            // اعمال فوری بدون انیمیشن در صورت فعال بودن instantUpdate
            if (instantUpdate)
            {
                currentFillRatio = targetFillRatio;
                ghostFillRatio = targetFillRatio;
                ApplyFill(currentFillRatio);
                if (ghostFillImage != null) ghostFillImage.fillAmount = ghostFillRatio;
                return;
            }

            // انیمیشن نرم کاهش یا افزایش خط خون
            if (Mathf.Abs(currentFillRatio - targetFillRatio) > 0.001f)
            {
                currentFillRatio = Mathf.MoveTowards(currentFillRatio, targetFillRatio, smoothDrainSpeed * Time.deltaTime);
                ApplyFill(currentFillRatio);
            }

            // انیمیشن نوار دنباله‌دار تأخیری (Ghost/Trail Fill)
            if (ghostFillImage != null)
            {
                if (ghostDelayTimer > 0f)
                {
                    ghostDelayTimer -= Time.deltaTime;
                }
                else if (ghostFillRatio > currentFillRatio)
                {
                    ghostFillRatio = Mathf.MoveTowards(ghostFillRatio, currentFillRatio, ghostCatchupSpeed * Time.deltaTime);
                    ghostFillImage.fillAmount = ghostFillRatio;
                }
                else
                {
                    ghostFillRatio = currentFillRatio;
                    ghostFillImage.fillAmount = ghostFillRatio;
                }
            }

            // تپش ملایم در فاز دوم
            if (isPhase2Active && fillImage != null)
            {
                float pulse = 0.88f + 0.12f * Mathf.Sin(Time.time * 6f);
                Color c = phase2HealthColor;
                c.a = pulse;
                fillImage.color = c;
            }
        }

        private void HandleHealthChanged(float current, float max)
        {
            float newRatio = (max > 0f) ? Mathf.Clamp01(current / max) : 0f;

            if (current > 0f && isBossDefeated)
            {
                isBossDefeated = false;
                if (canvasGroup != null) canvasGroup.alpha = 1f;
            }

            // افزایش جان (Heal یا بالا بردن دستی در اینسپکتور): بروزرسانی فوری هر دو نوار
            if (newRatio >= targetFillRatio)
            {
                currentFillRatio = newRatio;
                ghostFillRatio = newRatio;
                ApplyFill(newRatio);
                if (ghostFillImage != null) ghostFillImage.fillAmount = newRatio;
            }
            // کاهش جان (دمیج یا کم کردن دستی در اینسپکتور):
            else
            {
                ghostDelayTimer = ghostDelay;
                // در ادیتور، حالت توقف یا در صورت فعال بودن instantUpdate، بلافاصله اعمال کن
                if (!Application.isPlaying || instantUpdate)
                {
                    currentFillRatio = newRatio;
                    ghostFillRatio = newRatio;
                    ApplyFill(newRatio);
                    if (ghostFillImage != null) ghostFillImage.fillAmount = newRatio;
                }
            }

            targetFillRatio = newRatio;
            UpdateHealthText(current, max);

            if (hideUntilEngaged && canvasGroup != null && canvasGroup.alpha < 0.99f)
            {
                StartCoroutine(FadeCanvasGroup(canvasGroup, 1f, 0.5f));
            }
        }

        private void HandlePhaseChanged(BossPhase phase)
        {
            if (phase == BossPhase.Phase2)
            {
                OnPhase2Entered();
            }
        }

        public void OnPhase2Entered()
        {
            isPhase2Active = true;
            if (fillImage != null)
            {
                fillImage.color = phase2HealthColor;
            }
            Debug.Log("<color=red>[BossHealthBarUI] Phase 2 Activated on Screen UI!</color>");
        }

        private void HandleBossDefeated()
        {
            OnBossDefeated();
        }

        public void OnBossDefeated()
        {
            isBossDefeated = true;
            targetFillRatio = 0f;
            currentFillRatio = 0f;
            ApplyFill(0f);

            if (canvasGroup != null)
            {
                StartCoroutine(FadeCanvasGroup(canvasGroup, 0f, 1.8f));
            }
            Debug.Log("<color=yellow>[BossHealthBarUI] Boss Defeated! Fading out top UI...</color>");
        }

        /// <summary>
        /// متد یکپارچه برای اعمال درصد سلامت روی Image (چه Filled چه Simple) و Slider
        /// </summary>
        private void ApplyFill(float ratio)
        {
            ratio = Mathf.Clamp01(ratio);

            // ۱. اعمال روی Slider (در صورت وجود)
            if (healthSlider != null)
            {
                healthSlider.value = ratio;
            }

            // ۲. اعمال روی Image (تنها در صورتی که بخشی از Slider نباشد تا با عملکرد اسلایدر تداخل نکند)
            if (fillImage != null && (healthSlider == null || !fillImage.transform.IsChildOf(healthSlider.transform)))
            {
                if (fillImage.type == Image.Type.Filled)
                {
                    fillImage.fillAmount = ratio;
                }
                else if (fillImage.sprite != null)
                {
                    fillImage.type = Image.Type.Filled;
                    fillImage.fillMethod = Image.FillMethod.Horizontal;
                    fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                    fillImage.fillAmount = ratio;
                }
                else
                {
                    // در صورت نبود اسپرایت، اسکیل و سایز افقی
                    fillImage.rectTransform.localScale = new Vector3(ratio, 1f, 1f);
                    if (initialFillWidth > 0f)
                    {
                        fillImage.rectTransform.sizeDelta = new Vector2(initialFillWidth * ratio, fillImage.rectTransform.sizeDelta.y);
                    }
                }
            }
        }

        private void UpdateHealthText(float current, float max)
        {
            if (healthNumbersText != null)
            {
                healthNumbersText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            }
        }

        /// <summary>
        /// تشخیص و ست کردن خودکار کامپوننت‌های UI در صورتی که در اینسپکتور Drag & Drop نشده باشند
        /// </summary>
        public void AutoBindReferences()
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            if (fillImage == null)
            {
                fillImage = GetComponent<Image>();
                if (fillImage == null)
                {
                    var images = GetComponentsInChildren<Image>(true);
                    // اولویت ۱: تصویری که نامش boss و fill دارد
                    foreach (var img in images)
                    {
                        if (img == null) continue;
                        string n = img.gameObject.name.ToLower();
                        if (n.Contains("boss") && (n.Contains("fill") || n.Contains("bar") || n.Contains("hp") || n.Contains("health")))
                        {
                            fillImage = img;
                            break;
                        }
                    }

                    // اولویت ۲: تصویری که fill دارد
                    if (fillImage == null)
                    {
                        foreach (var img in images)
                        {
                            if (img == null) continue;
                            string n = img.gameObject.name.ToLower();
                            if (n.Contains("fill") && !n.Contains("ghost") && !n.Contains("bg") && !n.Contains("back") && !n.Contains("weapon") && !n.Contains("dash"))
                            {
                                fillImage = img;
                                break;
                            }
                        }
                    }

                    // اولویت ۳: تصویری با نام health یا bar یا blood یا front یا hp
                    if (fillImage == null)
                    {
                        foreach (var img in images)
                        {
                            if (img == null) continue;
                            string n = img.gameObject.name.ToLower();
                            if ((n.Contains("health") || n.Contains("bar") || n.Contains("blood") || n.Contains("hp") || n.Contains("front") || n.Contains("red"))
                                && !n.Contains("ghost") && !n.Contains("bg") && !n.Contains("back") && !n.Contains("frame") && !n.Contains("border"))
                            {
                                fillImage = img;
                                break;
                            }
                        }
                    }

                    // اولویت ۴: هر تصویری که فریم و پس‌زمینه نباشد
                    if (fillImage == null)
                    {
                        foreach (var img in images)
                        {
                            if (img == null) continue;
                            string n = img.gameObject.name.ToLower();
                            if (!n.Contains("frame") && !n.Contains("border") && !n.Contains("bg") && !n.Contains("back") && !n.Contains("background") && !n.Contains("ghost"))
                            {
                                fillImage = img;
                                break;
                            }
                        }
                    }
                }
            }

            if (ghostFillImage == null)
            {
                var images = GetComponentsInChildren<Image>(true);
                foreach (var img in images)
                {
                    if (img == null || img == fillImage) continue;
                    string n = img.gameObject.name.ToLower();
                    if (n.Contains("ghost") || n.Contains("trail") || n.Contains("damage") || n.Contains("chip") || n.Contains("yellow"))
                    {
                        ghostFillImage = img;
                        break;
                    }
                }
            }

            if (ghostFillImage == fillImage)
            {
                ghostFillImage = null;
            }

            if (healthSlider == null)
            {
                healthSlider = GetComponent<Slider>() ?? GetComponentInChildren<Slider>(true);
            }
            if (healthSlider != null)
            {
                healthSlider.interactable = false;
                healthSlider.minValue = 0f;
                healthSlider.maxValue = 1f;
            }

            if (backgroundImage == null)
            {
                var images = GetComponentsInChildren<Image>(true);
                foreach (var img in images)
                {
                    if (img == null || img == fillImage || img == ghostFillImage) continue;
                    string n = img.gameObject.name.ToLower();
                    if (n.Contains("bg") || n.Contains("back") || n.Contains("background") || n.Contains("black"))
                    {
                        backgroundImage = img;
                        break;
                    }
                }
            }

            if (frameImage == null)
            {
                var images = GetComponentsInChildren<Image>(true);
                foreach (var img in images)
                {
                    if (img == null || img == fillImage || img == ghostFillImage || img == backgroundImage) continue;
                    string n = img.gameObject.name.ToLower();
                    if (n.Contains("frame") || n.Contains("border") || n.Contains("boss"))
                    {
                        frameImage = img;
                        break;
                    }
                }
            }

            if (bossNameText == null)
            {
                bossNameText = GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            }

            if (bossNameLegacyText == null)
            {
                bossNameLegacyText = GetComponentInChildren<Text>(true);
            }

            // اطمینان از تنظیم بودن حالت پر شدن افقی برای fillImage
            if (fillImage != null && fillImage.sprite != null)
            {
                fillImage.type = Image.Type.Filled;
                fillImage.fillMethod = Image.FillMethod.Horizontal;
                fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                if (!isPhase2Active)
                {
                    fillImage.color = phase1HealthColor;
                }
            }

            if (ghostFillImage != null && ghostFillImage.sprite != null)
            {
                ghostFillImage.type = Image.Type.Filled;
                ghostFillImage.fillMethod = Image.FillMethod.Horizontal;
                ghostFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                ghostFillImage.color = new Color(1f, 0.75f, 0.2f, 0.85f);
            }
        }

        private IEnumerator FadeCanvasGroup(CanvasGroup cg, float targetAlpha, float duration)
        {
            if (cg == null) yield break;
            float startAlpha = cg.alpha;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                cg.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
                yield return null;
            }

            cg.alpha = targetAlpha;
        }

        /// <summary>
        /// متد کمکی برای بروزرسانی مستقیم هلث بار
        /// </summary>
        public void UpdateHealth(float current, float max)
        {
            lastObservedHealth = current;
            lastObservedMaxHealth = max;
            HandleHealthChanged(current, max);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            AutoBindReferences();
            if (boss == null)
            {
                boss = FindAnyObjectByType<BossAI>();
            }
            if (boss != null)
            {
                UpdateHealth(boss.CurrentHealth, boss.MaxHealth);
            }
        }
#endif
    }
}

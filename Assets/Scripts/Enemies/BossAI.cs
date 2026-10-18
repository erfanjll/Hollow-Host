using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using HollowHost.Combat;
using HollowHost.CameraSystem;
using HollowHost.Host;
using HollowHost.Soul;

namespace HollowHost.AI
{
    public enum BossPhase
    {
        Phase1, // جان بالای ۵۰٪: تعقیب هوشمند -> راش و ضربه شمشیر -> چرخش رو به عقب و فرار -> هر ۳ ضربه یک صاعقه آسمانی
        Phase2  // جان زیر ۵۰٪: همان مکانیک‌ها + دزدیده شدن مهارت‌های پلیر (استامینا) با ضربه شمشیر به مدت چند ثانیه
    }

    public enum BossState
    {
        Idle,               // سکون در صورت عدم حضور پلیر در محدوده دید
        Chase,              // دویدن و تعقیب کاراکتر تسخیر شده توسط پلیر (رن، غول یا ژاولین)
        EngageSequence,     // رفتار اول: راش رو به جلو -> ۱ ضربه شمشیر رو به پلیر -> برگشتن رو از پلیر و دویدن به عقب
        LightningStrike,    // رفتار دوم: بالا بردن شمشیر -> صاعقه آسمانی به پوزیشن پلیر با فرصت فرار -> پایین آوردن شمشیر
        PhaseTransition,    // انیمیشن و فاز ورود به فاز دوم (زیر ۵۰٪ جان)
        KnockedDown         // شکست باس و حالت ناک‌اوت برای تسخیر روح یا پایان
    }

    [RequireComponent(typeof(Rigidbody2D))]
    public class BossAI : MonoBehaviour
    {
        [Header("--- فاز و وضعیت فعلی (Phase & State) ---")]
        [Tooltip("فاز فعلی باس (فاز ۱ بالای ۵۰٪، فاز ۲ زیر ۵۰٪)")]
        [SerializeField] private BossPhase currentPhase = BossPhase.Phase1;
        [Tooltip("وضعیت رفتاری فعلی ماشین حالت باس")]
        [SerializeField] private BossState currentState = BossState.Idle;
        [Tooltip("درصد آستانه جان برای ورود به فاز ۲ (۰.۵ = ۵۰٪)")]
        [Range(0.1f, 0.9f)]
        [SerializeField] private float phase2HealthThreshold = 0.5f;

        [Header("--- تنظیمات سلامتی و جان (Health Settings) ---")]
        [Tooltip("حداکثر میزان جان باس (برای نبرد ۲ الی ۳ دقیقه‌ای)")]
        [SerializeField] private float maxHealth = 1200f;
        [Tooltip("میزان جان فعلی باس")]
        [SerializeField] private float currentHealth = 1200f;
        [Tooltip("آیا باس در حال حاضر ضدضربه است؟")]
        [SerializeField] private bool isInvulnerable = false;

        [Header("--- رابط کاربری خط سلامت باس در سین (Boss Health Bar UI) ---")]
        [Tooltip("تصویر پرشونده خط خون باس در کنواس صحنه (HealthBar_Fill در زیرمجموعه Boss)")]
        [SerializeField] private Image bossHealthBarFill;
        [Tooltip("کاهش نرم خط خون با انیمیشن هنگام ضربه")]
        [SerializeField] private bool smoothHealthDrain = true;
        [Tooltip("سرعت کاهش نرم خط سلامت")]
        [SerializeField] private float smoothDrainSpeed = 3.5f;

        public Image BossHealthBarFill => bossHealthBarFill;

        [Header("--- تشخیص هدف و پلیر (Target & Detection) ---")]
        [Tooltip("ترنسفورم تارگت پلیر (به صورت پویا بر اساس تسخیر رن، غول یا ژاولین آپدیت می‌شود)")]
        [SerializeField] private Transform playerTransform;
        [Tooltip("تگ اختصاصی پلیر")]
        [SerializeField] private string playerTag = "Player";
        [Tooltip("شعاع دید و آغاز تعقیب پلیر")]
        [SerializeField] private float detectionRange = 14f;
        [Tooltip("فاصله آستانه شروع درگیری و ضربه شمشیر به سمت پلیر")]
        [SerializeField] private float engageDistanceThreshold = 3.6f;
        [Tooltip("فاصله بهینه فرود ضربه شمشیر باس (متناسب با سایز جدید جاینت)")]
        [SerializeField] private float meleeAttackDistance = 2.4f;
        [Tooltip("لایه‌های هدف برای اعمال دمیج شمشیر")]
        [SerializeField] private LayerMask targetLayers = ~0;
        [Tooltip("لایه‌های زمین برای تشخیص ارتفاع")]
        [SerializeField] private LayerMask groundLayers;

        [Header("--- جهت و چرخش اسپرایت (Facing & Orientation) ---")]
        [Tooltip("جهت نگاه فعلی باس (۱ راست، -۱ چپ)")]
        [SerializeField] private int facingDirection = 1;
        [Tooltip("در صورت نیاز به معکوس‌سازی جهت اسپرایت می‌توانید این تیک را فعال کنید")]
        [SerializeField] private bool invertFacing = false;

        [Header("--- کولایدر فیزیکی و مرز برخورد بدنه باس (Physical Body Collider - متناسب با جاینت) ---")]
        [Tooltip("آفست کولایدر کپسولی بدنه باس (X در جهت نگاه ضرب می‌شود تا لبه شمشیر را پوشش دهد)")]
        [SerializeField] private Vector2 bodyColliderOffset = new Vector2(0.35f, 1.8f);
        [Tooltip("ابعاد کولایدر کپسولی بدنه باس (عرض و ارتفاع)")]
        [SerializeField] private Vector2 bodyColliderSize = new Vector2(2.0f, 3.6f);

        [Header("--- تنظیمات حرکتی و فیزیک (Movement & Physics - فقط واک) ---")]
        [Tooltip("سرعت قدم زدن باس در حالت تعقیب و نزدیک شدن به پلیر (Walking)")]
        [SerializeField] private float walkSpeed = 2.4f;
        [Tooltip("سرعت قدم زدن هنگام نزدیک شدن به پلیر برای فرود ضربه")]
        [SerializeField] private float chaseSpeed = 2.4f;
        [Tooltip("سرعت قدم‌زنان در حین کول‌داون (Pacing)")]
        [SerializeField] private float pacingSpeed = 1.8f;
        [Tooltip("شتاب افزایش سرعت حرکت روی زمین")]
        [SerializeField] private float groundAcceleration = 24f;
        [Tooltip("شتاب ترمز و توقف باس")]
        [SerializeField] private float groundDeceleration = 28f;
        [Tooltip("آیا باس در فضای پلتفرمر دوبعدی حرکت می‌کند؟")]
        [SerializeField] private bool isPlatformer2D = true;

        [Header("--- رفتار اول: حمله شمشیر و عقب‌نشینی (Behavior 1: Sword Slash & Retreat) ---")]
        [Tooltip("میزان دمیج ضربه شمشیر باس در رفتار اول")]
        [SerializeField] private float slashDamage = 25f;
        [Tooltip("زمان آغاز فاز برخورد و برش تیغه شمشیر در انیمیشن (ثانیه)")]
        [SerializeField] private float slashImpactStart = 0.48f;
        [Tooltip("زمان پایان فاز برخورد و برش تیغه شمشیر در انیمیشن (ثانیه)")]
        [SerializeField] private float slashImpactEnd = 0.62f;
        [Tooltip("زمان ریکاوری پس از فرود ضربه شمشیر (ثانیه)")]
        [SerializeField] private float slashRecoveryTime = 0.35f;
        [Tooltip("فاصله مرکز هیت‌باکس شمشیر از بدن باس (X, Y)")]
        [SerializeField] private Vector2 swordHitboxOffset = new Vector2(2.0f, 1.6f);
        [Tooltip("ابعاد مستطیل برخورد شمشیر (عرض و ارتفاع)")]
        [SerializeField] private Vector2 swordHitboxSize = new Vector2(2.8f, 2.4f);

        [Header("--- عقب‌نشینی با چرخش رو از پلیر (Turn Away & Walk Retreat) ---")]
        [Tooltip("سرعت قدم زدن به عقب هنگامی که روشو از پلیر برمی‌گرداند")]
        [SerializeField] private float retreatSpeed = 2.8f;
        [Tooltip("مدت زمان قدم‌زدن به عقب (ثانیه)")]
        [SerializeField] private float retreatDuration = 1.35f;
        [Tooltip("حداکثر مسافت عقب‌نشینی به متر برای ایجاد فاصله مناسب از پلیر")]
        [SerializeField] private float retreatDistance = 3.2f;
        [Tooltip("کول‌داون بین حملات معمولی به ثانیه قبل از آغاز درگیری جدید")]
        [SerializeField] private float attackCooldown = 0.5f;
        [Tooltip("مدت زمان مکث ایستادن چشم در چشم پس از عقب‌نشینی قبل از حرکت مجدد به سمت پلیر")]
        [SerializeField] private float postRetreatStandoffDuration = 0.60f;

        [Header("--- رفتار دوم: صاعقه آسمانی (Behavior 2: Sky Lightning Strike) ---")]
        [Tooltip("تعداد ضربات رفتار اول برای فعال شدن ۱ بار رفتار دوم (پیش‌فرض: ۳ ضربه)")]
        [SerializeField] private int swordAttacksToTriggerLightning = 3;
        [Tooltip("شمارنده ضربات شمشیر انجام شده در رفتار اول")]
        [SerializeField] private int currentSwordAttackCount = 0;
        [Tooltip("مدت زمان مکث بالا بردن شمشیر قبل از ایجاد صاعقه (ثانیه)")]
        [SerializeField] private float swordRaiseWindup = 0.50f;
        [Tooltip("مدت زمان تلگراف و هشدار رعد و برق روی زمین (فرصت فرار پلیر)")]
        [SerializeField] private float lightningTelegraphDuration = 1.25f;
        [Tooltip("میزان دمیج صاعقه آسمانی")]
        [SerializeField] private float lightningDamage = 40f;
        [Tooltip("شعاع اصابت صاعقه به زمین")]
        [SerializeField] private float lightningRadius = 2.2f;
        [Tooltip("مدت زمان انیمیشن پایین آوردن شمشیر پس از صاعقه")]
        [SerializeField] private float swordLowerDuration = 0.70f;
        [Tooltip("کول‌داون بعد از پایان رفتار دوم به ثانیه")]
        [SerializeField] private float lightningCooldown = 1.5f;
        [Tooltip("آیا نشانگر تلگراف صاعقه انیمیشن (تپش، پالس نوری و جرقه‌های هشدار) داشته باشد یا استاتیک/بدون انیمیشن باشد؟")]
        [SerializeField] private bool animatedLightningTelegraph = true;

        [Header("--- تنظیمات لایه و رندر صاعقه (Lightning Layer & Sorting) ---")]
        [Tooltip("آیا رعد و برق در جلوی کاراکترها و باس رندر شود یا پشت آن‌ها؟ (دکمه/چک‌باکس آوردن صاعقه به جلو)")]
        [SerializeField] private bool lightningInFrontOfCharacters = true;
        [Tooltip("ترتیب رندر (Sorting Order) صاعقه وقتی جلوی کاراکترهاست (پیش‌فرض ۵۰ - بالاتر از همه کاراکترها و باس)")]
        [SerializeField] private int lightningSortingOrderFront = 50;
        [Tooltip("ترتیب رندر (Sorting Order) صاعقه وقتی پشت کاراکترهاست (پیش‌فرض ۸ - پشت کاراکترها)")]
        [SerializeField] private int lightningSortingOrderBehind = 8;
        [Tooltip("نام Sorting Layer رعد و برق")]
        [SerializeField] private string lightningSortingLayer = "Default";
        [Tooltip("آیا نشانگر تلگراف روی زمین هم در جلوی کاراکترها رندر شود؟")]
        [SerializeField] private bool telegraphInFrontOfCharacters = false;

        public bool LightningInFrontOfCharacters { get => lightningInFrontOfCharacters; set => lightningInFrontOfCharacters = value; }
        public int LightningSortingOrderFront { get => lightningSortingOrderFront; set => lightningSortingOrderFront = value; }
        public int LightningSortingOrderBehind { get => lightningSortingOrderBehind; set => lightningSortingOrderBehind = value; }
        public string LightningSortingLayer { get => lightningSortingLayer; set => lightningSortingLayer = value; }
        public bool TelegraphInFrontOfCharacters { get => telegraphInFrontOfCharacters; set => telegraphInFrontOfCharacters = value; }

        [ContextMenu("تغییر وضعیت رندر رعد و برق (جلو / پشت کاراکترها)")]
        public void ToggleLightningInFront()
        {
            lightningInFrontOfCharacters = !lightningInFrontOfCharacters;
            Debug.Log($"<color=cyan>[BossAI] Lightning In Front Of Characters is now: {lightningInFrontOfCharacters} (Order: {(lightningInFrontOfCharacters ? lightningSortingOrderFront : lightningSortingOrderBehind)})</color>");
        }

        [Header("--- مقاومت در برابر عقب رانده شدن (Knockback & Poise) ---")]
        [Tooltip("آیا عقب رانده شدن باس فقط با حمله سنگین جاینت فعال شود؟ (برای سایر کاراکترها و حملات عادی باس عقب نمی‌رود)")]
        [SerializeField] private bool onlyGiantHeavyKnocksBack = true;
        [Tooltip("میزان مسافت عقب رانده شدن باس هنگام اصابت ضربه سنگین پتک جاینت")]
        [SerializeField] private float giantHeavyKnockbackDistance = 2.4f;
        [Tooltip("مدت زمان عقب رانده شدن باس هنگام اصابت ضربه سنگین جاینت")]
        [SerializeField] private float giantHeavyKnockbackDuration = 0.35f;

        public bool AnimatedLightningTelegraph { get => animatedLightningTelegraph; set => animatedLightningTelegraph = value; }
        public bool OnlyGiantHeavyKnocksBack { get => onlyGiantHeavyKnocksBack; set => onlyGiantHeavyKnocksBack = value; }

        [Header("--- فاز دوم: تخلیه استامینا و قابلیت‌های پلیر (Phase 2 Skill Drain) ---")]
        [Tooltip("مدت زمان قفل شدن قابلیت‌ها و مهارت‌های پلیر با ضربه شمشیر در فاز ۲ (فقط راه رفتن)")]
        [SerializeField] private float skillDrainDuration = 3.5f;
        [Tooltip("مدت زمان انیمیشن تغییر فاز باس به فاز دوم")]
        [SerializeField] private float phaseTransitionDuration = 1.4f;

        [Header("--- انیماتور و کامپوننت‌ها (Components & Animation) ---")]
        [SerializeField] private Animator animator;

        private Coroutine activeKnockbackRoutine = null;

        // کامپوننت‌ها و متغیرهای داخلی
        private Rigidbody2D rb;
        private CapsuleCollider2D bodyCollider;
        private SpriteRenderer spriteRenderer;
        private Coroutine activeActionRoutine = null;
        private float attackCooldownTimer = 0f;
        private bool hasEnteredPhase2 = false;
        private UI.EnemyHealthBar healthBar;
        private float prevHealth = -1f;
        private float prevMaxHealth = -1f;

        // هَش‌های انیمیشن
        private static readonly int AnimIdle = Animator.StringToHash("Idle");
        private static readonly int AnimWalk = Animator.StringToHash("Walk");
        private static readonly int AnimRun = Animator.StringToHash("Walk"); // ران کلاً به واک هدایت می‌شود
        private static readonly int AnimNormalAttack = Animator.StringToHash("NormalAttack");
        private static readonly int AnimSwordRaise = Animator.StringToHash("SwordRaise");
        private static readonly int AnimSwordLower = Animator.StringToHash("SwordLower");
        private static readonly int AnimNock = Animator.StringToHash("Nock");

        private static readonly int ParamIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int ParamIsRunning = Animator.StringToHash("IsRunning");

        private int currentAnimHash = 0;

        // خواص عمومی برای بررسی بیرونی
        public BossPhase CurrentPhase => currentPhase;
        public BossState CurrentState => currentState;
        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsKnockedDown => currentState == BossState.KnockedDown;
        public int CurrentSwordAttackCount => currentSwordAttackCount;
        public int SwordAttacksToTriggerLightning => swordAttacksToTriggerLightning;
        public int FacingDirection => facingDirection;

        // رویدادهای تغییر سلامت و فاز برای رابط کاربری بالای صفحه (BossHealthBarUI)
        public event System.Action<float, float> OnHealthChanged;
        public event System.Action<BossPhase> OnPhaseChanged;
        public event System.Action OnBossDefeated;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            bodyCollider = GetComponent<CapsuleCollider2D>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 18;
            }

            // جرم سنگین برای باس تا بازیکن نتواند آن را هل دهد
            if (rb != null)
            {
                rb.mass = 5000f;
            }

            // تنظیم مرز کولایدر فیزیکی باس در امتداد لبه شمشیر
            UpdateBodyCollider();

            // توجه: باس هرگز در CharacterCollisionManager رجیستر نمی‌شود تا کولایدر آن صلب بماند
            // و پلیر نتواند از لبه شمشیر یا داخل باس عبور کند
            if (bodyCollider != null)
            {
                var allCols = FindObjectsByType<Collider2D>(FindObjectsSortMode.None);
                for (int i = 0; i < allCols.Length; i++)
                {
                    if (allCols[i] != null && allCols[i] != bodyCollider && !allCols[i].isTrigger)
                    {
                        Physics2D.IgnoreCollision(bodyCollider, allCols[i], false);
                    }
                }
            }

            if (animator == null)
            {
                animator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>();
            }

            if (groundLayers == 0)
            {
                int groundMask = LayerMask.GetMask("Default", "Ground", "Platform", "Environment");
                if (groundMask == 0) groundMask = ~LayerMask.GetMask("Ignore Raycast");
                groundLayers = groundMask;
            }
            if (targetLayers == 0)
            {
                targetLayers = ~0;
            }

            var colAdapter = GetComponent<CharacterColliderAdapter>();
            if (colAdapter == null)
            {
                colAdapter = gameObject.AddComponent<CharacterColliderAdapter>();
            }

            FindBossHealthBarFill();
        }

        private void Start()
        {
            // حفظ مقدار تنظیم شده در اینسپکتور در صورتی که معتبر باشد، در غیر این صورت پر کردن کامل
            if (currentHealth <= 0f || currentHealth > maxHealth)
            {
                currentHealth = maxHealth;
            }
            currentPhase = (currentHealth / Mathf.Max(1f, maxHealth) <= phase2HealthThreshold) ? BossPhase.Phase2 : BossPhase.Phase1;
            hasEnteredPhase2 = currentPhase == BossPhase.Phase2;
            currentSwordAttackCount = 0;

            // تشخیص اولیه پلیر
            playerTransform = GetPlayerTarget();
            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // هلث‌بار بالای سر باس حذف شد (مطابق درخواست کاربر جهت انتقال به UI بالای صحنه)
            var oldOverheadBars = GetComponentsInChildren<UI.EnemyHealthBar>(true);
            foreach (var b in oldOverheadBars)
            {
                if (b != null) Destroy(b.gameObject);
            }
            var rootBar = GameObject.Find("HealthBar_Boss");
            if (rootBar != null) Destroy(rootBar);

            // اتصال یا ساخت خودکار رابط کاربری نوار سلامت بالای صفحه برای باس
            FindBossHealthBarFill();
            UpdateBossHealthBar(instant: true);

            prevHealth = currentHealth;
            prevMaxHealth = maxHealth;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            if (UI.BossHealthBarUI.Instance != null)
            {
                UI.BossHealthBarUI.Instance.UpdateHealth(currentHealth, maxHealth);
            }

            // اگر پلیر در بخش باس قرار دارد، بیدار شو و مبارزه را آغاز کن؛ در غیر این صورت تا ورود پلیر UI خط خون را پنهان نگه دار
            if (playerTransform != null && playerTransform.position.x > 380f && transform.position.x > 380f)
            {
                WakeUpAndEngage(playerTransform);
            }
            else
            {
                SetBossUIVisible(false);
            }
        }

        private void Update()
        {
            // نظارت لحظه‌ای فریم‌به‌فریم بر کم و زیاد شدن currentHealth باس (هیل، دمیج، یا تغییر دستی در اینسپکتور)
            if (Mathf.Abs(currentHealth - prevHealth) > 0.005f || Mathf.Abs(maxHealth - prevMaxHealth) > 0.005f)
            {
                prevHealth = currentHealth;
                prevMaxHealth = maxHealth;
                OnHealthChanged?.Invoke(currentHealth, maxHealth);
                if (UI.BossHealthBarUI.Instance != null)
                {
                    UI.BossHealthBarUI.Instance.UpdateHealth(currentHealth, maxHealth);
                }
            }

            // انیمیشن نرم یا تغییر خط سلامت باس در کنواس متناسب با currentHealth
            UpdateBossHealthBar(instant: false);

            if (HollowHost.UI.PauseMenuController.IsPaused || Time.timeScale <= 0.001f || currentState == BossState.KnockedDown || currentState == BossState.PhaseTransition)
                return;

            // کاهش تایمر کول‌داون حمله
            if (attackCooldownTimer > 0f)
            {
                attackCooldownTimer -= Time.deltaTime;
            }

            // همواره تارگت فعال پلیر را زیر نظر داشته باش (ممکن است بین رن، غول یا ژاولین تعویض کرده باشد)
            playerTransform = GetPlayerTarget();

            switch (currentState)
            {
                case BossState.Idle:
                    HandleIdle();
                    break;

                case BossState.Chase:
                    HandleChase();
                    break;

                case BossState.EngageSequence:
                case BossState.LightningStrike:
                    // توسط کوروتین مدیریت می‌شود
                    break;
            }
        }

        #region چرخش و جهت نگاه (Robust Facing System)
        public void SetFacing(int dir)
        {
            facingDirection = dir >= 0 ? 1 : -1;
            int visualDir = invertFacing ? -facingDirection : facingDirection;

            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = visualDir < 0;
            }

            // مقیاس ترنسفورم همواره مثبت حفظ می‌شود تا کولایدرها و فرزندان وارونه نشوند
            Vector3 s = transform.localScale;
            s.x = Mathf.Abs(s.x);
            transform.localScale = s;

            UpdateBodyCollider();
        }

        public void UpdateBodyCollider()
        {
            if (bodyCollider == null)
            {
                bodyCollider = GetComponent<CapsuleCollider2D>();
            }
            if (bodyCollider != null)
            {
                bodyCollider.offset = new Vector2(bodyColliderOffset.x * facingDirection, bodyColliderOffset.y);
                bodyCollider.size = bodyColliderSize;
            }
        }

        public void FaceTarget(Vector2 targetPosition)
        {
            float dirX = targetPosition.x - transform.position.x;
            if (Mathf.Abs(dirX) > 0.12f)
            {
                SetFacing(dirX > 0 ? 1 : -1);
            }
        }
        #endregion

        #region تشخیص داینامیک پلیر (Ran, Giant, Javelin, Soul)
        /// <summary>
        /// تشخیص دقیق کاراکتری که پلیر در حال حاضر در آن حضور دارد (رن، غول، ژاولین یا فرم روح)
        /// </summary>
        public Transform GetPlayerTarget()
        {
            // ۱. بررسی از طریق PossessionManager
            if (PossessionManager.Instance != null)
            {
                if (!PossessionManager.Instance.IsSoulForm && PossessionManager.Instance.CurrentHost != null)
                {
                    return PossessionManager.Instance.CurrentHost.transform;
                }
                if (PossessionManager.Instance.Soul != null && PossessionManager.Instance.Soul.gameObject.activeInHierarchy)
                {
                    return PossessionManager.Instance.Soul.transform;
                }
            }

            // ۲. جستجو در تمام هاست‌های موجود در صحنه (Ran, Giant, Javelin) برای پیدا کردن تسخیر شده
            var hosts = FindObjectsByType<HostController>(FindObjectsSortMode.None);
            for (int i = 0; i < hosts.Length; i++)
            {
                if (hosts[i] != null && hosts[i].IsPossessed)
                {
                    return hosts[i].transform;
                }
            }

            // ۳. جستجوی تگ پلیر
            GameObject playerObj = GameObject.FindGameObjectWithTag(playerTag);
            if (playerObj != null)
            {
                return playerObj.transform;
            }

            return playerTransform;
        }
        #endregion

        #region حالت سکون (Idle)
        private void HandleIdle()
        {
            StopMovement();
            PlayAnimation(AnimIdle);

            Transform target = GetPlayerTarget();
            if (target == null) return;

            // اگر پلیر وارد محدوده آرنای باس شد، بلافاصله باس بیدار شده و فایت را آغاز می‌کند
            if (target.position.x > 380f && transform.position.x > 380f)
            {
                WakeUpAndEngage(target);
                return;
            }

            float distToPlayer = Vector2.Distance(transform.position, target.position);
            if (distToPlayer <= detectionRange)
            {
                FaceTarget(target.position);
                TransitionToState(BossState.Chase);
            }
        }
        #endregion

        #region حالت تعقیب هوشمند و مدیریت فاصله (Smart Chase & Spacing)
        private void HandleChase()
        {
            Transform target = GetPlayerTarget();
            if (target == null)
            {
                TransitionToState(BossState.Idle);
                return;
            }

            float distToPlayer = Vector2.Distance(transform.position, target.position);

            // اگر پلیر از شعاع دید خارج شد (مگر آن‌که هر دو در داخل آرنای باس باشند)
            if (distToPlayer > detectionRange && !(target.position.x > 380f && transform.position.x > 380f))
            {
                TransitionToState(BossState.Idle);
                return;
            }

            // همواره رو به سمت پلیر بایستد
            FaceTarget(target.position);

            // شرط شروع درگیری: فاصله کمتر از engageDistanceThreshold و پایان کول‌داون
            if (distToPlayer <= engageDistanceThreshold && attackCooldownTimer <= 0f)
            {
                // بررسی نوبت صاعقه آسمانی: به ازای هر ۳ بار ضربه در رفتار اول، ۱ بار رفتار دوم فعال می‌شود
                if (currentSwordAttackCount >= swordAttacksToTriggerLightning)
                {
                    TransitionToState(BossState.LightningStrike);
                }
                else
                {
                    TransitionToState(BossState.EngageSequence);
                }
                return;
            }

            // اگر در زمان کول‌داون هستیم و در فاصله ضربه قرار داریم، باس در آیدل می‌ایستد
            if (attackCooldownTimer > 0f && distToPlayer <= meleeAttackDistance)
            {
                StopMovement();
                PlayAnimation(AnimIdle);
                return;
            }

            // اگر به فاصله بهینه شمشیر رسیدیم و آماده حمله نیستیم، متوقف شو و درجا راه نرو
            if (distToPlayer <= meleeAttackDistance)
            {
                StopMovement();
                PlayAnimation(AnimIdle);
                return;
            }

            // در حالت تعقیب باس با قدم‌زدن به سمت پلیر حرکت می‌کند تا دوباره به هم نزدیک شوند
            float speedToUse = walkSpeed > 0f ? walkSpeed : chaseSpeed;
            MoveTowardsTarget(target.position, speedToUse);
            PlayAnimation(AnimWalk);
        }
        #endregion

        #region رفتار اول: راش هوشمند، ضربه شمشیر رو به پلیر و فرار به عقب (Behavior 1 Routine)
        /// <summary>
        /// رفتار اول:
        /// ۱. دویدن سریع (Run/Rush) به سمت پلیر برای بستن فاصله و توقف در فاصله بهینه شمشیر (meleeAttackDistance)
        /// ۲. چرخش قاطع رو به پلیر
        /// ۳. اجرای انیمیشن NormalAttack و بررسی فریم‌به‌فریم برخورد شمشیر در بازه ضربه (0.48s تا 0.62s)
        /// ۴. برگشتن رو از پلیر (۱۸۰ درجه چرخش به سمت فرار) و دویدن به عقب به اندازه چند متر
        /// ۵. در فاز ۲: در صورت برخورد شمشیر با پلیر، تخلیه استامینا و قابلیت‌های پلیر
        /// ۶. افزایش شمارنده ضربات شمشیر و ورود به کول‌داون ضدحمله
        /// </summary>
        private IEnumerator EngageSequenceRoutine()
        {
            Transform target = GetPlayerTarget();
            if (target != null)
            {
                FaceTarget(target.position);
            }

            // --- مرحله ۱: نزدیک شدن با قدم‌زدن به سمت پلیر تا رسیدن به فاصله ضربه شمشیر ---
            target = GetPlayerTarget();
            if (target != null)
            {
                float initialDist = Mathf.Abs(transform.position.x - target.position.x);
                if (initialDist > meleeAttackDistance)
                {
                    PlayAnimation(AnimWalk);
                    float approachTimer = 0f;

                    while (approachTimer < 2.5f)
                    {
                        approachTimer += Time.deltaTime;
                        target = GetPlayerTarget();
                        if (target == null) break;

                        float currentDist = Mathf.Abs(transform.position.x - target.position.x);
                        // به محض رسیدن به فاصله بهینه ضربه، حرکت متوقف می‌شود
                        if (currentDist <= meleeAttackDistance)
                        {
                            break;
                        }

                        int moveDir = (target.position.x >= transform.position.x) ? 1 : -1;
                        SetFacing(moveDir);

                        float currentVx = Mathf.MoveTowards(GetCurrentHorizontalVelocity(), moveDir * chaseSpeed, groundAcceleration * Time.deltaTime);
                        SetMovementVelocity(new Vector2(currentVx, GetCurrentVerticalVelocity()));
                        yield return null;
                    }
                }
            }

            // ترمز و توقف در نقطه حمله
            float brakeTimer = 0f;
            while (brakeTimer < 0.08f)
            {
                brakeTimer += Time.deltaTime;
                float currentVx = Mathf.MoveTowards(GetCurrentHorizontalVelocity(), 0f, groundDeceleration * 2f * Time.deltaTime);
                SetMovementVelocity(new Vector2(currentVx, GetCurrentVerticalVelocity()));
                yield return null;
            }
            StopMovement();

            // تنظیم قاطعانه جهت نگاه دقیقاً رو به پلیر قبل از زدن ضربه
            target = GetPlayerTarget();
            if (target != null)
            {
                FaceTarget(target.position);
            }

            // --- مرحله ۲: اجرای ۱ ضربه شمشیر (NormalAttack) رو به پلیر و بررسی فریم‌های ضربه ---
            PlayAnimation(AnimNormalAttack, true);

            // ایجاد جرقه هشدار در فریم شروع ضربه برای جذابیت بصری
            if (CombatEffects.Instance != null)
            {
                Vector2 sparkPos = GetSwordHitboxCenter() + Vector2.up * 0.8f;
                CombatEffects.Instance.SpawnImpactSparks(sparkPos, 5);
            }

            // انتظار برای رسیدن انیمیشن به فریم شروع برش شمشیر (فاز بالا بردن شمشیر، ثانیه ۰ تا ۰.۴۸)
            yield return new WaitForSeconds(slashImpactStart);

            // فاز فعال برخورد فیزیکی شمشیر (بررسی فریم‌ها در طول قوس ضربه، ثانیه ۰.۴۸ تا ۰.۶۲)
            HashSet<GameObject> hitTargetsThisSwing = new HashSet<GameObject>();
            float swingTimer = 0f;
            float swingDuration = Mathf.Max(0.04f, slashImpactEnd - slashImpactStart);

            while (swingTimer < swingDuration)
            {
                swingTimer += Time.deltaTime;
                ExecuteSwordHitWindow(slashDamage, hitTargetsThisSwing);
                yield return null;
            }

            // زمان پیگیری و اتمام فرود شمشیر (Recovery)
            yield return new WaitForSeconds(slashRecoveryTime);

            // --- مرحله ۳: عقب‌نشینی با چرخش رو از پلیر (Turn Away & Retreat) طبق باگ ۶ ---
            target = GetPlayerTarget();
            int dirAwayFromPlayer = 1;
            if (target != null)
            {
                dirAwayFromPlayer = (transform.position.x >= target.position.x) ? 1 : -1;
            }
            else
            {
                dirAwayFromPlayer = -facingDirection;
            }

            // چرخش صورت باس به سمت فرار (پشت به پلیر)
            SetFacing(dirAwayFromPlayer);
            PlayAnimation(AnimWalk);

            float retreatTimer = 0f;
            float startPosX = transform.position.x;
            float scaleMul = Mathf.Abs(transform.localScale.x);

            while (retreatTimer < retreatDuration)
            {
                retreatTimer += Time.deltaTime;
                float distTraveled = Mathf.Abs(transform.position.x - startPosX);
                if (distTraveled >= retreatDistance)
                {
                    break;
                }

                // مبدأ ری‌کست بیرون کولایدر بدنه باس قرار می‌گیرد تا با کولایدر خود باس تداخل نکند
                Vector2 rayOrigin = (Vector2)transform.position + new Vector2(dirAwayFromPlayer * (1.2f * scaleMul), 1.5f * scaleMul);
                RaycastHit2D wallHit = Physics2D.Raycast(rayOrigin, Vector2.right * dirAwayFromPlayer, 0.6f, groundLayers);
                if (wallHit.collider != null && wallHit.collider.transform.root != transform.root && !wallHit.collider.isTrigger)
                {
                    break;
                }

                float currentVx = Mathf.MoveTowards(GetCurrentHorizontalVelocity(), dirAwayFromPlayer * retreatSpeed, groundAcceleration * Time.deltaTime);
                SetMovementVelocity(new Vector2(currentVx, GetCurrentVerticalVelocity()));
                yield return null;
            }

            // ترمز و توقف نرم
            float stopTimer = 0f;
            while (stopTimer < 0.10f)
            {
                stopTimer += Time.deltaTime;
                float currentVx = Mathf.MoveTowards(GetCurrentHorizontalVelocity(), 0f, groundDeceleration * 2f * Time.deltaTime);
                SetMovementVelocity(new Vector2(currentVx, GetCurrentVerticalVelocity()));
                yield return null;
            }
            StopMovement();

            // پس از ایجاد فاصله کافی از پلیر، اکنون صورتش را به سمت پلیر برمی‌گرداند
            target = GetPlayerTarget();
            if (target != null)
            {
                FaceTarget(target.position);
            }
            PlayAnimation(AnimIdle);

            // مکث چشم در چشم در فاصله دور (Standoff) تا بازیکن فاصله را حس کند و فرصت ضدحمله داشته باشد
            yield return new WaitForSeconds(postRetreatStandoffDuration);

            // --- مرحله ۴: افزایش شمارنده ضربات رفتار اول ---
            currentSwordAttackCount++;
            Debug.Log($"<color=cyan>[BossAI] Behavior 1 Sword Attack completed. Counter: {currentSwordAttackCount}/{swordAttacksToTriggerLightning}</color>");

            // بررسی رسیدن به ۳ ضربه شمشیر برای فعال‌سازی رفتار دوم
            if (currentSwordAttackCount >= swordAttacksToTriggerLightning)
            {
                activeActionRoutine = null;
                TransitionToState(BossState.LightningStrike);
                yield break;
            }

            // آغاز حرکت مجدد به سمت پلیر (نزدیک شدن مجدد برای ضربه بعدی)
            attackCooldownTimer = attackCooldown;
            activeActionRoutine = null;
            TransitionToState(BossState.Chase);
        }

        public bool ExecuteSwordHit(float damage)
        {
            return ExecuteSwordHitWindow(damage, new HashSet<GameObject>());
        }

        private bool ExecuteSwordHitWindow(float damage, HashSet<GameObject> hitTargetsThisSwing)
        {
            Vector2 hitboxCenter = GetSwordHitboxCenter();
            Collider2D[] hits = Physics2D.OverlapBoxAll(hitboxCenter, swordHitboxSize, 0f, targetLayers);
            bool landedNewHit = false;

            foreach (var hit in hits)
            {
                if (hit == null) continue;

                var host = hit.GetComponentInParent<HostController>() ?? hit.GetComponent<HostController>();
                var soul = hit.GetComponentInParent<SoulController>() ?? hit.GetComponent<SoulController>();

                bool isPlayer = (host != null && host.IsPossessed) ||
                                soul != null ||
                                hit.CompareTag(playerTag) ||
                                (hit.transform.root != null && hit.transform.root.CompareTag(playerTag));

                if (!isPlayer) continue;

                GameObject rootObj = hit.transform.root != null ? hit.transform.root.gameObject : hit.gameObject;
                if (hitTargetsThisSwing.Contains(rootObj)) continue;
                hitTargetsThisSwing.Add(rootObj);

                landedNewHit = true;

                // ۱. اعمال دمیج به کاراکتر تسخیر شده یا روح بر اساس سیستم بازی
                if (host != null && host.IsPossessed)
                {
                    host.TakeDamage(damage);
                    Debug.Log($"<color=red>[BossAI] Sword frame hit possessed host {host.HostName} for {damage} damage!</color>");
                }
                else if (soul != null)
                {
                    soul.TakeDamage(damage);
                    Debug.Log($"<color=red>[BossAI] Sword frame hit soul for {damage} damage!</color>");
                }
                else if (host != null)
                {
                    host.TakeDamage(damage);
                }
                else
                {
                    hit.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
                }

                // اعمال عقب‌راندگی به بازیکن متناسب با ضربه شمشیر عظیم باس تا فضا برای فرار و عقب‌نشینی باس باز شود
                Rigidbody2D targetRb = hit.GetComponentInParent<Rigidbody2D>() ?? hit.GetComponent<Rigidbody2D>();
                if (targetRb != null)
                {
                    targetRb.linearVelocity = new Vector2(facingDirection * 4.8f, targetRb.linearVelocity.y);
                }

                // ۲. در فاز دوم: تخلیه استامینا و قفل شدن قابلیت‌های پلیر برای چند ثانیه (فقط می‌تواند راه برود)
                if (currentPhase == BossPhase.Phase2)
                {
                    DrainPlayerAbilities(host, hit.transform);
                }

                // افکت‌های صوتی و تصویری ضربه (Combat Juice)
                if (CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.TriggerHitStop(0.08f);
                    CombatEffects.Instance.SpawnImpactSparks(hitboxCenter, 12);
                }
                if (CameraFollow.Instance != null)
                {
                    CameraFollow.Instance.DoShake(0.20f, 0.14f);
                }
            }

            return landedNewHit;
        }

        private void DrainPlayerAbilities(HostController host, Transform hitTransform)
        {
            if (host != null)
            {
                host.DrainSkill(skillDrainDuration);
            }
            else
            {
                hitTransform.SendMessageUpwards("DrainSkill", skillDrainDuration, SendMessageOptions.DontRequireReceiver);
            }

            if (UI.PlayerHUD.Instance != null)
            {
                UI.PlayerHUD.Instance.DrainAbilities(skillDrainDuration);
            }

            Debug.Log($"<color=magenta>[BossAI - Phase 2] Player skills drained for {skillDrainDuration} seconds! (Only walk allowed)</color>");
        }
        #endregion

        #region رفتار دوم: بالا بردن شمشیر، صاعقه آسمانی با فرصت فرار و پایین آوردن شمشیر (Behavior 2 Routine)
        /// <summary>
        /// رفتار دوم:
        /// ۱. باس شمشیرش را بالا می‌گیرد (SwordRaise)
        /// ۲. دریافت پوزیشن پلیر در آن لحظه
        /// ۳. ایجاد حلقه تلگراف و هشدار رعد و برق روی زمین (فرصت فرار به پلیر)
        /// ۴. اصابت صاعقه چند شاخه از آسمان و اعمال دمیج در شعاع مشخص
        /// ۵. باس شمشیرش را پایین می‌آورد (SwordLower)
        /// ۶. ریست شمارنده و بازگشت به تعقیب
        /// </summary>
        private IEnumerator LightningStrikeRoutine()
        {
            StopMovement();

            Transform target = GetPlayerTarget();
            if (target != null)
            {
                FaceTarget(target.position);
            }

            // ۱. بالا بردن شمشیر (SwordRaise)
            PlayAnimation(AnimSwordRaise, true);
            yield return new WaitForSeconds(swordRaiseWindup);

            // ۲. ثبت پوزیشن و ترنسفورم پلیر در همین لحظه
            target = GetPlayerTarget();
            Vector3 strikeGroundPos = target != null ? target.position : transform.position + (Vector3)(transform.right * 4f);

            // تنظیم دقیق Y روی سطح زمین از طریق ری‌کست
            RaycastHit2D groundHit = Physics2D.Raycast(strikeGroundPos + Vector3.up * 1.5f, Vector2.down, 5f, groundLayers);
            if (groundHit.collider != null)
            {
                strikeGroundPos.y = groundHit.point.y;
            }

            Debug.Log($"<color=yellow>[BossAI] Behavior 2: Channeling 10-Frame Sky Lightning at target {(target != null ? target.name : "pos")} {strikeGroundPos}!</color>");

            // ۳. ایجاد افکت صاعقه آسمانی با تلگراف در کنار پای پلیر و انیمیشن ۱۰ فریمی
            bool isDrainActive = (currentPhase == BossPhase.Phase2);
            BossLightningStrike.Create(
                target,
                strikeGroundPos,
                lightningDamage,
                lightningRadius,
                lightningTelegraphDuration,
                targetLayers,
                isDrainActive,
                skillDrainDuration,
                animatedLightningTelegraph,
                lightningInFrontOfCharacters,
                lightningSortingOrderFront,
                lightningSortingLayer,
                telegraphInFrontOfCharacters
            );

            // شمشیر در هوا بالا می‌ماند تا تلگراف تمام شود و صاعقه ۱۶ فریمی سرخ از آسمان فرود بیاید
            yield return new WaitForSeconds(lightningTelegraphDuration + 0.75f);

            // ۴. پایین آوردن شمشیر پس از اجرای رعد و برق (SwordLower)
            PlayAnimation(AnimSwordLower, true);
            yield return new WaitForSeconds(swordLowerDuration);

            // ۵. ریست شمارنده ضربات شمشیر
            currentSwordAttackCount = 0;

            // کول‌داون قبل از بازگشت به تعقیب
            attackCooldownTimer = lightningCooldown;
            activeActionRoutine = null;
            TransitionToState(BossState.Chase);
        }
        #endregion

        #region سیستم دمیج خوردن باس و انتقال به فاز دوم (Boss Damage & Phase 2)
        public void TakeDamage(float damage)
        {
            if (isInvulnerable || currentState == BossState.KnockedDown)
                return;

            currentHealth -= damage;
            if (currentHealth < 0f) currentHealth = 0f;
            prevHealth = currentHealth;

            if (healthBar != null)
            {
                healthBar.SetHealth(currentHealth, maxHealth);
            }

            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            if (UI.BossHealthBarUI.Instance != null)
            {
                UI.BossHealthBarUI.Instance.UpdateHealth(currentHealth, maxHealth);
            }
            UpdateBossHealthBar(instant: false);

            // بررسی اصابت حمله سنگین جاینت: عقب راندن باس تنها با این حمله رخ می‌دهد
            if (onlyGiantHeavyKnocksBack)
            {
                if (IsPlayerGiantHeavyAttack() || (damage >= 75f && IsCurrentPlayerGiant()))
                {
                    float pushDirX = (playerTransform != null) ? Mathf.Sign(transform.position.x - playerTransform.position.x) : -facingDirection;
                    if (pushDirX == 0) pushDirX = -facingDirection;
                    ExecuteKnockback(giantHeavyKnockbackDistance, pushDirX, giantHeavyKnockbackDuration);
                }
            }

            Debug.Log($"[BossAI] Took {damage} damage! Remaining Health: {currentHealth}/{maxHealth} ({(currentHealth / maxHealth) * 100f:F1}%)");

            // فلش قرمز و جرقه‌ها
            if (spriteRenderer != null && CombatEffects.Instance != null)
            {
                CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, new Color(1f, 0.15f, 0.15f, 1f), 0.18f);
                CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.2f, 8);
            }

            // بررسی ورود به فاز دوم (جان کمتر از ۵۰٪)
            if (!hasEnteredPhase2 && (currentHealth / maxHealth) <= phase2HealthThreshold)
            {
                if (currentHealth < 1f) currentHealth = 1f;
                TriggerPhase2Transition();
                return;
            }

            // بررسی ناک‌اوت و شکست باس
            if (currentHealth <= 0f)
            {
                KnockDown();
            }
        }

        private void TriggerPhase2Transition()
        {
            hasEnteredPhase2 = true;
            currentPhase = BossPhase.Phase2;

            OnPhaseChanged?.Invoke(BossPhase.Phase2);
            if (UI.BossHealthBarUI.Instance != null)
            {
                UI.BossHealthBarUI.Instance.OnPhase2Entered();
            }

            Debug.Log("<color=red>[BossAI] >>> ENTERING PHASE 2 (HP < 50%)! <<<</color>");
            TransitionToState(BossState.PhaseTransition);
        }

        private IEnumerator PhaseTransitionRoutine()
        {
            isInvulnerable = true;
            StopMovement();

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.5f, 25);
            }
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(0.35f, 0.25f);
            }

            yield return new WaitForSeconds(phaseTransitionDuration);

            isInvulnerable = false;
            activeActionRoutine = null;
            TransitionToState(BossState.Chase);
        }

        public void RestoreHealth(float hp, float maxHp = -1f)
        {
            if (maxHp > 0f) maxHealth = maxHp;
            currentHealth = Mathf.Clamp(hp, 0f, maxHealth);
            prevHealth = currentHealth;
            prevMaxHealth = maxHealth;
            if (healthBar != null)
            {
                healthBar.SetHealth(currentHealth, maxHealth);
            }

            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            if (UI.BossHealthBarUI.Instance != null)
            {
                UI.BossHealthBarUI.Instance.UpdateHealth(currentHealth, maxHealth);
            }
            UpdateBossHealthBar(instant: false);
        }

        public void KnockDown()
        {
            OnBossDefeated?.Invoke();
            if (UI.BossHealthBarUI.Instance != null)
            {
                UI.BossHealthBarUI.Instance.OnBossDefeated();
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.white;
                if (CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }
            TransitionToState(BossState.KnockedDown);
        }

        public void KnockDownDirectRest()
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.white;
                if (CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }
            StopMovement();
            currentState = BossState.KnockedDown;
            if (activeActionRoutine != null)
            {
                StopCoroutine(activeActionRoutine);
                activeActionRoutine = null;
            }
            PlayAnimation(AnimNock, true);
        }

        public void ResetToAliveState(float hp, float maxHp)
        {
            StopAllCoroutines();
            RestoreHealth(hp, maxHp);
            hasEnteredPhase2 = (currentHealth / maxHealth) <= phase2HealthThreshold;
            currentPhase = hasEnteredPhase2 ? BossPhase.Phase2 : BossPhase.Phase1;
            currentSwordAttackCount = 0;
            attackCooldownTimer = 0f;
            isInvulnerable = false;
            if (healthBar != null)
            {
                healthBar.SetHealth(currentHealth, maxHealth);
                healthBar.SetVisible(true);
            }
            else
            {
                healthBar = UI.EnemyHealthBar.Create(transform, 0.45f, "Boss", maxHealth);
            }
            StopMovement();
            TransitionToState(BossState.Idle);
            playerTransform = HollowHost.Host.HostController.GetCurrentPlayerTarget();
            enabled = true;
        }
        #endregion

        #region ماشین حالت (State Machine Transitions)
        private void TransitionToState(BossState newState)
        {
            if (currentState == newState) return;

            if (activeActionRoutine != null)
            {
                StopCoroutine(activeActionRoutine);
                activeActionRoutine = null;
            }

            if (currentState == BossState.PhaseTransition)
            {
                isInvulnerable = false;
            }

            currentState = newState;

            switch (currentState)
            {
                case BossState.Idle:
                    StopMovement();
                    PlayAnimation(AnimIdle);
                    break;

                case BossState.Chase:
                    if (HollowHost.Audio.MusicManager.Instance != null && HollowHost.Audio.MusicManager.Instance.BossFightClip != null)
                    {
                        HollowHost.Audio.MusicManager.Instance.PlayBossMusic();
                    }
                    PlayAnimation(AnimWalk);
                    break;

                case BossState.EngageSequence:
                    if (HollowHost.Audio.MusicManager.Instance != null && HollowHost.Audio.MusicManager.Instance.BossFightClip != null)
                    {
                        HollowHost.Audio.MusicManager.Instance.PlayBossMusic();
                    }
                    activeActionRoutine = StartCoroutine(EngageSequenceRoutine());
                    break;

                case BossState.LightningStrike:
                    if (HollowHost.Audio.MusicManager.Instance != null && HollowHost.Audio.MusicManager.Instance.BossFightClip != null)
                    {
                        HollowHost.Audio.MusicManager.Instance.PlayBossMusic();
                    }
                    activeActionRoutine = StartCoroutine(LightningStrikeRoutine());
                    break;

                case BossState.PhaseTransition:
                    activeActionRoutine = StartCoroutine(PhaseTransitionRoutine());
                    break;

                case BossState.KnockedDown:
                    StopMovement();
                    if (spriteRenderer != null)
                    {
                        spriteRenderer.color = Color.white;
                        if (CombatEffects.Instance != null)
                        {
                            CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                        }
                    }
                    PlayAnimation(AnimNock, true);
                    break;
            }
        }
        #endregion

        #region کنترل انیمیشن (Animation Helpers)
        public void PlayAnimation(int animHash, bool force = false)
        {
            if (animator == null) return;
            // در صورتی که به هر دلیلی انیمیشن ران درخواست شد، تماماً به واک هدایت شود
            if (animHash == AnimRun)
            {
                animHash = AnimWalk;
            }

            if (!force && currentAnimHash == animHash) return;
            currentAnimHash = animHash;

            if (animHash == AnimWalk)
            {
                animator.SetBool(ParamIsWalking, true);
                animator.SetBool(ParamIsRunning, false);
            }
            else
            {
                animator.SetBool(ParamIsRunning, false);
                animator.SetBool(ParamIsWalking, false);
            }

            animator.Play(animHash, 0, 0f);
        }
        #endregion

        #region فیزیک و حرکت (Movement & Physics)
        private void MoveTowardsTarget(Vector2 targetPos, float speed)
        {
            if (activeKnockbackRoutine != null) return;
            FaceTarget(targetPos);

            if (isPlatformer2D)
            {
                float directionX = Mathf.Sign(targetPos.x - transform.position.x);
                float targetVx = directionX * speed;
                float currentVx = GetCurrentHorizontalVelocity();
                float accelRate = Mathf.Abs(targetVx) > 0.01f ? groundAcceleration : groundDeceleration;
                float newVx = Mathf.MoveTowards(currentVx, targetVx, accelRate * Time.deltaTime);
                SetMovementVelocity(new Vector2(newVx, GetCurrentVerticalVelocity()));
            }
            else
            {
                Vector2 targetVel = (targetPos - (Vector2)transform.position).normalized * speed;
                Vector2 currentVel = rb != null ? rb.linearVelocity : Vector2.zero;
                Vector2 newVel = Vector2.MoveTowards(currentVel, targetVel, groundAcceleration * Time.deltaTime);
                SetMovementVelocity(newVel);
            }
        }

        private void StopMovement()
        {
            if (activeKnockbackRoutine != null) return;
            float currentVx = GetCurrentHorizontalVelocity();
            float newVx = Mathf.MoveTowards(currentVx, 0f, groundDeceleration * 2f * Time.deltaTime);
            SetMovementVelocity(new Vector2(newVx, GetCurrentVerticalVelocity()));
        }

        private void SetMovementVelocity(Vector2 velocity)
        {
            if (rb != null)
            {
                rb.linearVelocity = velocity;
            }
        }

        private float GetCurrentHorizontalVelocity()
        {
            return rb != null ? rb.linearVelocity.x : 0f;
        }

        private float GetCurrentVerticalVelocity()
        {
            return rb != null ? rb.linearVelocity.y : 0f;
        }

        private Vector2 GetSwordHitboxCenter()
        {
            return (Vector2)transform.position + new Vector2(swordHitboxOffset.x * facingDirection, swordHitboxOffset.y);
        }


        public void ApplyKnockback(float distance, float directionX, float duration = 0.35f)
        {
            if (currentState == BossState.KnockedDown) return;

            if (onlyGiantHeavyKnocksBack)
            {
                // اگر گزینه فعال باشد، عقب رانده شدن باس تنها برای حمله سنگین جاینت مجاز است
                if (!IsPlayerGiantHeavyAttack())
                {
                    return;
                }
            }

            ExecuteKnockback(distance, Mathf.Sign(directionX), duration);
        }

        public void ApplyRecoil(float distance, float directionX, float duration = 0.15f)
        {
            if (currentState == BossState.KnockedDown) return;

            if (onlyGiantHeavyKnocksBack)
            {
                if (!IsPlayerGiantHeavyAttack())
                {
                    return;
                }
            }

            ExecuteKnockback(distance, Mathf.Sign(directionX), duration);
        }

        private void ExecuteKnockback(float distance, float dirX, float duration)
        {
            if (activeKnockbackRoutine != null)
            {
                StopCoroutine(activeKnockbackRoutine);
            }
            activeKnockbackRoutine = StartCoroutine(KnockbackRoutine(distance, Mathf.Sign(dirX), duration));
        }

        /// <summary>
        /// تشخیص این‌که آیا حمله فعلی پلیر، حمله سنگین جاینت (Hammer Slam) است یا خیر
        /// </summary>
        public bool IsPlayerGiantHeavyAttack()
        {
            var currentHost = HollowHost.Soul.PossessionManager.Instance != null 
                ? HollowHost.Soul.PossessionManager.Instance.CurrentHost 
                : null;

            if (currentHost == null && playerTransform != null)
            {
                currentHost = playerTransform.GetComponentInParent<HollowHost.Host.HostController>();
            }

            if (currentHost is HollowHost.Host.GiantHostController giantHost)
            {
                var anim = giantHost.GetComponent<Animator>();
                if (anim != null)
                {
                    int state = anim.GetInteger("State");
                    var stateInfo = anim.GetCurrentAnimatorStateInfo(0);
                    // در انیماتور جاینت: State == 2 مربوط به GiantSlam (حمله سنگین پتک) است
                    if (state == 2 || stateInfo.IsName("GiantSlam") || stateInfo.IsName("Slam") || stateInfo.IsName("GiantSlamReturn"))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// بررسی این‌که آیا هاست تسخیر شده فعلی پلیر جاینت است یا خیر
        /// </summary>
        public bool IsCurrentPlayerGiant()
        {
            var currentHost = HollowHost.Soul.PossessionManager.Instance != null 
                ? HollowHost.Soul.PossessionManager.Instance.CurrentHost 
                : null;

            if (currentHost == null && playerTransform != null)
            {
                currentHost = playerTransform.GetComponentInParent<HollowHost.Host.HostController>();
            }

            return currentHost is HollowHost.Host.GiantHostController;
        }

        private IEnumerator KnockbackRoutine(float distance, float dirX, float duration)
        {
            float elapsed = 0f;
            float initialSpeed = (distance * 2f) / Mathf.Max(0.05f, duration);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                float currentSpeed = Mathf.Lerp(initialSpeed, 0f, t);
                SetMovementVelocity(new Vector2(dirX * currentSpeed, GetCurrentVerticalVelocity()));
                yield return null;
            }

            SetMovementVelocity(new Vector2(0f, GetCurrentVerticalVelocity()));
            activeKnockbackRoutine = null;
        }
        #endregion

        #region رابط کاربری خط سلامت باس (Boss Screen Health Bar UI)
        /// <summary>
        /// فعال یا غیرفعال‌سازی نمایش نوار سلامت باس بالای صفحه
        /// </summary>
        public void SetBossUIVisible(bool visible)
        {
            if (bossHealthBarFill == null)
            {
                FindBossHealthBarFill();
            }

            if (bossHealthBarFill != null)
            {
                Transform parent = bossHealthBarFill.transform.parent;
                if (parent != null && (parent.name.Equals("Boss", System.StringComparison.OrdinalIgnoreCase) || parent.name.Contains("HealthBar")))
                {
                    parent.gameObject.SetActive(visible);
                }
                else
                {
                    bossHealthBarFill.gameObject.SetActive(visible);
                }
            }
        }

        /// <summary>
        /// بیدار کردن باس و آغاز فایت هنگام ورود پلیر به محوطه باس
        /// </summary>
        public void WakeUpAndEngage(Transform target = null)
        {
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (target != null)
            {
                playerTransform = target;
            }
            else
            {
                playerTransform = GetPlayerTarget();
            }

            // افزایش شعاع دید تا تمام آرنا را پوشش دهد
            detectionRange = Mathf.Max(detectionRange, 60f);

            // فعال کردن نوار سلامت بالای صفحه
            SetBossUIVisible(true);
            UpdateBossHealthBar(instant: true);

            // چرخش به سمت پلیر و آغاز تعقیب
            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            if (currentState == BossState.Idle || currentState == BossState.KnockedDown)
            {
                TransitionToState(BossState.Chase);
            }

            Debug.Log("<color=red>[BossAI] ⚔ Boss Awakened & Engaged! Health UI Activated.</color>");
        }

        /// <summary>
        /// پیدا کردن خودکار نوار سلامت Boss و تصویر HealthBar_Fill در کنواس صحنه
        /// </summary>
        public void FindBossHealthBarFill()
        {
            if (bossHealthBarFill != null) return;

            // ۱. جستجو در بین کنواس‌های فعال و غیرفعال صحنه
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var canvas in canvases)
            {
                if (canvas == null) continue;

                // گشتن به دنبال آبجکت Boss داخل کنواس
                var allTransforms = canvas.GetComponentsInChildren<Transform>(true);
                foreach (var t in allTransforms)
                {
                    if (t == canvas.transform) continue;

                    if (t.name.Equals("Boss", System.StringComparison.OrdinalIgnoreCase) && t is RectTransform)
                    {
                        foreach (Transform sub in t)
                        {
                            if (sub.name.StartsWith("HealthBar_Fill", System.StringComparison.OrdinalIgnoreCase))
                            {
                                var img = sub.GetComponent<Image>();
                                if (img != null)
                                {
                                    bossHealthBarFill = img;
                                    break;
                                }
                            }
                        }

                        if (bossHealthBarFill == null)
                        {
                            var images = t.GetComponentsInChildren<Image>(true);
                            foreach (var img in images)
                            {
                                if (img == null) continue;
                                string n = img.gameObject.name.ToLower();
                                if (n.Contains("fill") || img.type == Image.Type.Filled)
                                {
                                    bossHealthBarFill = img;
                                    break;
                                }
                            }
                        }

                        if (bossHealthBarFill != null)
                        {
                            bossHealthBarFill.type = Image.Type.Filled;
                            bossHealthBarFill.fillMethod = Image.FillMethod.Horizontal;
                            Debug.Log($"<color=green>[BossAI] Linked Boss Health Bar to '{bossHealthBarFill.gameObject.name}' under Canvas/Boss</color>");
                            return;
                        }
                    }
                }
            }

            // ۲. فالبک: جستجوی سرتاسری برای هر Image با نام HealthBar_Fill
            if (bossHealthBarFill == null)
            {
                var allImages = Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var img in allImages)
                {
                    if (img != null && (img.gameObject.name.Equals("HealthBar_Fill") || (img.transform.parent != null && img.transform.parent.name.Equals("Boss"))))
                    {
                        bossHealthBarFill = img;
                        bossHealthBarFill.type = Image.Type.Filled;
                        bossHealthBarFill.fillMethod = Image.FillMethod.Horizontal;
                        Debug.Log($"<color=green>[BossAI] Linked Boss Health Bar to '{bossHealthBarFill.gameObject.name}' via global search</color>");
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// بروزرسانی میزان پر بودن HealthBar_Fill باس با توجه به currentHealth
        /// </summary>
        public void UpdateBossHealthBar(bool instant = false)
        {
            if (bossHealthBarFill == null)
            {
                FindBossHealthBarFill();
            }

            if (bossHealthBarFill != null)
            {
                float targetRatio = (maxHealth > 0f) ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;
                if (instant || !Application.isPlaying || !smoothHealthDrain)
                {
                    bossHealthBarFill.fillAmount = targetRatio;
                }
                else
                {
                    if (Mathf.Abs(bossHealthBarFill.fillAmount - targetRatio) > 0.001f)
                    {
                        bossHealthBarFill.fillAmount = Mathf.MoveTowards(bossHealthBarFill.fillAmount, targetRatio, smoothDrainSpeed * Time.deltaTime);
                    }
                }
            }
        }

        public void EnsureBossHealthBarUI()
        {
            FindBossHealthBarFill();
            UpdateBossHealthBar(instant: true);
        }
        #endregion

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (maxHealth <= 0f) maxHealth = 1f;
            currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
            if (Mathf.Abs(currentHealth - prevHealth) > 0.001f || Mathf.Abs(maxHealth - prevMaxHealth) > 0.001f)
            {
                prevHealth = currentHealth;
                prevMaxHealth = maxHealth;
                OnHealthChanged?.Invoke(currentHealth, maxHealth);
                if (UI.BossHealthBarUI.Instance != null)
                {
                    UI.BossHealthBarUI.Instance.UpdateHealth(currentHealth, maxHealth);
                }
            }
            UpdateBossHealthBar(instant: true);
        }
#endif

        #region گیزموس برای دیباگ بصری در اینسپکتور (Gizmos)
        private void OnDrawGizmosSelected()
        {
            // ۱. باکس آسیب‌پذیری بدن باس (سبز)
            Collider2D bodyCol = GetComponent<Collider2D>();
            if (bodyCol != null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.85f);
                Gizmos.DrawWireCube(bodyCol.bounds.center, bodyCol.bounds.size);
            }

            // ۲. هیت‌باکس ضربه شمشیر در جلوی باس (قرمز در فاز ۱، بنفش در فاز ۲)
            Gizmos.color = currentPhase == BossPhase.Phase2 ? new Color(0.85f, 0.15f, 1f, 0.65f) : new Color(1f, 0.1f, 0.1f, 0.65f);
            Vector2 hitboxCenter = GetSwordHitboxCenter();
            Gizmos.DrawWireCube(hitboxCenter, swordHitboxSize);

            // ۳. شعاع دید و تعقیب (زرد)
            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, detectionRange);

            // ۴. فاصله شروع درگیری (نارنجی)
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, engageDistanceThreshold);

            // ۵. فاصله بهینه ضربه شمشیر (فیروزه‌ای)
            Gizmos.color = new Color(0f, 0.9f, 1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, meleeAttackDistance);
        }
        #endregion
    }
}

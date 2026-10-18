using System.Collections;
using UnityEngine;
using HollowHost.Combat;
using HollowHost.CameraSystem;
using HollowHost.Host;
using HollowHost.Environment;
using HollowHost.Audio;

namespace HollowHost.AI
{
    public enum NeedleState
    {
        Patrol,
        Chase,
        HeavyAttack,
        DashAttack,
        LightAttack,
        EvasionDash,
        KnockedDown // Prepared for the Soul Host / Possession mechanic
    }

    [RequireComponent(typeof(Rigidbody2D))]
    public class NeedleAI : MonoBehaviour
    {
        [Header("State Information")]
        [SerializeField] private NeedleState currentState = NeedleState.Patrol;
        [Tooltip("اگر تیک خورده باشد، از همان شروع بازی ناک‌اوت است")]
        [SerializeField] private bool startKnockedDown = false;

        [Header("Health & Stats (سلامتی و جان دشمن ران - قابل تنظیم در اینسپکتور)")]
        [Tooltip("حداکثر میزان جان ران در حالت انمی (پیش‌فرض: ۱۰۰)")]
        [SerializeField] private float maxHealth = 100f;
        [Tooltip("میزان جان لحظه‌ای ران")]
        [SerializeField] private float currentHealth = 100f;
        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;

        [Header("Patrol Settings (گشت‌زنی پیوسته بین دو نقطه با توقف چند ثانیه‌ای)")]
        [SerializeField] private Transform patrolPointA;
        [SerializeField] private Transform patrolPointB;
        [SerializeField] private float patrolSpeed = 2.5f;
        [SerializeField] private float waypointThreshold = 0.25f;
        [SerializeField] private float patrolWaitDuration = 2.0f;
        [Tooltip("اگر نقاط A و B ست نشده باشند، به صورت خودکار به اندازه این مسافت به چپ و راست گشت می‌زند")]
        [SerializeField] private float autoPatrolDistance = 3.5f;

        [Header("Target & Detection Settings (تشخیص پلیر)")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private string playerTag = "Player";
        [SerializeField] private float detectionRange = 9f;
        [Tooltip("فعلا به روح حمله نمی‌کند و به پاترول ادامه می‌دهد")]
        [SerializeField] private bool ignoreSoul = true;

        [Header("Chase Settings (تعقیب پلیر)")]
        [SerializeField] private float chaseSpeed = 4.2f;

        [Header("Light Attack Settings (ضربه نزدیک کاتانا)")]
        [SerializeField] private float closeAttackRange = 2.2f;
        [SerializeField] private float lightDamage = 18f;
        [SerializeField] private float lightCooldown = 1.5f;

        [Header("Heavy Attack Settings (حمله سنگین کاتانا با گام رو به جلو)")]
        [SerializeField] private float heavyAttackRange = 3.2f;
        [SerializeField] private float heavyDamage = 35f;
        [SerializeField] private float heavyCooldown = 4.5f;
        [Tooltip("میزان پیشروی رو به جلو در لحظه لانژ و ضربه شمشیر")]
        [SerializeField] private float heavyLungeDistance = 1.0f;
        [SerializeField] private float heavyLungeDuration = 0.25f;

        [Header("کاستومایز شخصی (Personal Customization)")]
        [Tooltip("فاصله مرکز کولایدر ضربه سبک از کاراکتر (X, Y) - فیروزه‌ای در Scene")]
        [SerializeField] private Vector2 lightHitboxOffset = new Vector2(0.95f, 0.95f);
        [Tooltip("ابعاد کولایدر ضربه سبک (عرض و ارتفاع)")]
        [SerializeField] private Vector2 lightHitboxSize = new Vector2(1.65f, 1.55f);

        [Tooltip("فاصله مرکز کولایدر ضربه سنگین از کاراکتر (X, Y) - بنفش/سرخابی در Scene")]
        [SerializeField] private Vector2 hitboxOffset = new Vector2(1.15f, 0.90f);
        [Tooltip("ابعاد کولایدر ضربه سنگین (عرض و ارتفاع)")]
        [SerializeField] private Vector2 hitboxSize = new Vector2(1.95f, 1.65f);

        [Tooltip("سرعت دش نینجا")]
        [SerializeField] private float dashSpeed = 14.0f;
        [Tooltip("مدت زمان دش")]
        [SerializeField] private float dashDuration = 0.96f;

        [Tooltip("تعداد ضربه مجاز کمبو (۱: فقط تک‌ضربه اول، ۲: دو ضربه پشت‌سرهم، ۳: کمبوی کامل ۳ ضربه)")]
        [Range(1, 3)]
        [SerializeField] private int maxComboStrikes = 3;

        [Tooltip("مجوز استفاده از ابیلیتی سنگین کاتانا (اگر غیرفعال باشد اتک سنگین زده نمی‌شود)")]
        [SerializeField] private bool allowHeavyAbility = true;

        [Tooltip("کول‌داون ضربه سنگین کاتانا به ثانیه")]
        [SerializeField] private float heavyAbilityCooldown = 4.5f;

        [Tooltip("قدرت پرش رو به بالا (ارتفاع جامپ بر حسب سرعت عمودی)")]
        [SerializeField] private float jumpForce = 11.0f;

        [Tooltip("سرعت پرش رو به جلو (خیزش افقی در حین پرش)")]
        [SerializeField] private float jumpForwardSpeed = 4.8f;

        [SerializeField] private Collider2D heavyAttackHitbox;
        [SerializeField] private LayerMask targetLayers;

        [Header("Dash Attack Settings (دش سرعتی دقیق به نزدیکی پلیر و اجرای حمله سنگین)")]
        [SerializeField] private float dashMinRange = 3.5f;
        [SerializeField] private float dashMaxRange = 7.0f;
        [SerializeField] private float dashCooldown = 4.5f;

        [Header("Tactical Spacing & Evasion Dash (دش فرار ۳ فاز فانتوم با سایه‌های شبح)")]
        [SerializeField] private float evasionDashSpeed = 14.0f;
        [SerializeField] private float evasionDashDuration = 0.96f;
        [SerializeField] private float evasionDashCooldown = 2.5f;
        [Tooltip("حداکثر تعداد مجاز دش فرار رو به عقب هنگام فشرده شدن بیش از حد پلیر (-1 یعنی نامحدود)")]
        [SerializeField] private int maxEvasionDashCount = 1;
        [SerializeField] private int currentEvasionDashCount = 0;

        public Vector2 LightHitboxOffset { get => lightHitboxOffset; set => lightHitboxOffset = value; }
        public Vector2 LightHitboxSize { get => lightHitboxSize; set => lightHitboxSize = value; }
        public Vector2 HeavyHitboxOffset { get => hitboxOffset; set => hitboxOffset = value; }
        public Vector2 HeavyHitboxSize { get => hitboxSize; set => hitboxSize = value; }
        public float DashSpeed { get => dashSpeed; set => dashSpeed = value; }
        public float DashDuration { get => dashDuration; set => dashDuration = value; }
        public int MaxComboStrikes { get => maxComboStrikes; set => maxComboStrikes = Mathf.Clamp(value, 1, 3); }
        public bool AllowHeavyAbility { get => allowHeavyAbility; set => allowHeavyAbility = value; }
        public float HeavyAbilityCooldown { get => heavyAbilityCooldown; set => heavyAbilityCooldown = value; }
        public float JumpForce { get => jumpForce; set => jumpForce = value; }
        public float JumpForwardSpeed { get => jumpForwardSpeed; set => jumpForwardSpeed = value; }

        [Header("Movement Options")]
        [Tooltip("در حالت پلتفرمر دو‌بعدی، کاراکتر فقط در افق حرکت کرده و فیزیک عمودی/گرانش حفظ می‌شود.")]
        [SerializeField] private bool isPlatformer2D = true;

        [Header("Components")]
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer spriteRenderer;

        public static readonly int AnimIdle = Animator.StringToHash("Ran_Idle");
        public static readonly int AnimWalk = Animator.StringToHash("Ran_Walk");
        public static readonly int AnimLight = Animator.StringToHash("Ran_Attack_Light");
        public static readonly int AnimHeavy = Animator.StringToHash("Ran_Attack_Heavy");
        public static readonly int AnimDash = Animator.StringToHash("Ran_Dash");
        public static readonly int AnimJump = Animator.StringToHash("Ran_Jump");
        public static readonly int AnimKnockedDown = Animator.StringToHash("Ran_KnockedDown");
        public static readonly int AnimKnockedDownRest = Animator.StringToHash("Ran_KnockedDown_Rest");
        public static readonly int AnimAttackLight1Return = Animator.StringToHash("Ran_Attack_Light_1_Return");

        // References & Internal State
        private Rigidbody2D rb;
        private Transform currentPatrolTarget;
        private Vector2 autoPointA;
        private Vector2 autoPointB;
        private Vector2 currentAutoTargetPos;
        private bool isUsingAutoPoints = false;
        private bool isWaitingAtWaypoint = false;
        private Coroutine activeAttackCoroutine = null;
        private int currentAnimHash = 0;
        private int facingDirection = 1; // 1 = Right, -1 = Left
        private UI.EnemyHealthBar healthBar;

        // Cooldown Timers
        private float heavyCooldownTimer = 0f;
        private float dashCooldownTimer = 0f;
        private float lightCooldownTimer = 0f;
        private float evasionDashCooldownTimer = 0f;

        public NeedleState CurrentState => currentState;
        public bool IsKnockedDown => currentState == NeedleState.KnockedDown;

        private void Awake()
        {
            if (maxHealth <= 0f) maxHealth = 100f;
            if (currentHealth <= 0f || currentHealth > maxHealth)
            {
                currentHealth = maxHealth;
            }

            rb = GetComponent<Rigidbody2D>();
            if (animator == null) animator = GetComponent<Animator>();
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

            // Register character collider to ignore physics pushing/snagging
            Collider2D myCol = GetComponent<Collider2D>();
            if (myCol != null)
            {
                CharacterCollisionManager.RegisterCharacter(gameObject);
            }

            // Setup layer mask fallback for Player if not configured
            if (targetLayers == 0)
            {
                targetLayers = ~0; // Include ALL layers so OverlapBox always finds targets; filtering is done by component check
            }

            var colAdapter = GetComponent<Combat.CharacterColliderAdapter>();
            if (colAdapter == null)
            {
                colAdapter = gameObject.AddComponent<Combat.CharacterColliderAdapter>();
            }

            // Ensure attack hitbox starts disabled
            if (heavyAttackHitbox != null)
            {
                heavyAttackHitbox.gameObject.SetActive(false);
            }

            var host = GetComponent<HollowHost.Host.HostController>();
            if (host != null)
            {
                if (host.StartKnockedDown) startKnockedDown = true;
                maxComboStrikes = host.MaxComboStrikes;
                jumpForce = host.JumpForce;
                jumpForwardSpeed = host.JumpForwardSpeed;
                dashSpeed = host.DashSpeed;
                dashDuration = host.DashDuration;
                allowHeavyAbility = host.AllowHeavyAbility;
                heavyAbilityCooldown = host.HeavyAbilityCooldown;
                lightHitboxOffset = host.LightHitboxOffset;
                lightHitboxSize = host.LightHitboxSize;
                hitboxOffset = host.HeavyHitboxOffset;
                hitboxSize = host.HeavyHitboxSize;
            }

            if (HollowHost.Save.SaveManager.IsEntitySavedAsKnockedDown(gameObject.name))
            {
                startKnockedDown = true;
            }

            if (startKnockedDown && animator != null)
            {
                animator.ResetTrigger("KnockDown");
                PlayAnimation(AnimKnockedDownRest, true);
                animator.Update(0f);
            }
        }

        private void OnValidate()
        {
            if (maxHealth <= 0f) maxHealth = 100f;
            if (!Application.isPlaying)
            {
                currentHealth = maxHealth;
            }

            var host = GetComponent<HollowHost.Host.HostController>();
            if (host != null)
            {
                if (host.LightHitboxOffset != lightHitboxOffset) host.LightHitboxOffset = lightHitboxOffset;
                if (host.LightHitboxSize != lightHitboxSize) host.LightHitboxSize = lightHitboxSize;
                if (host.HeavyHitboxOffset != hitboxOffset) host.HeavyHitboxOffset = hitboxOffset;
                if (host.HeavyHitboxSize != hitboxSize) host.HeavyHitboxSize = hitboxSize;
                if (host.DashSpeed != dashSpeed) host.DashSpeed = dashSpeed;
                if (host.DashDuration != dashDuration) host.DashDuration = dashDuration;
                if (host.MaxComboStrikes != maxComboStrikes) host.MaxComboStrikes = maxComboStrikes;
                if (host.AllowHeavyAbility != allowHeavyAbility) host.AllowHeavyAbility = allowHeavyAbility;
                if (host.HeavyAbilityCooldown != heavyAbilityCooldown) host.HeavyAbilityCooldown = heavyAbilityCooldown;
                if (host.JumpForce != jumpForce) host.JumpForce = jumpForce;
                if (host.JumpForwardSpeed != jumpForwardSpeed) host.JumpForwardSpeed = jumpForwardSpeed;
            }
        }

        private void Start()
        {
            var host = GetComponent<HollowHost.Host.HostController>();
            if (host != null && (host.IsPossessed || host.gameObject.CompareTag("Player")))
            {
                enabled = false;
                return;
            }

            if (HollowHost.Save.SaveManager.IsEntitySavedAsKnockedDown(gameObject.name))
            {
                startKnockedDown = true;
            }
            else if (host != null && host.StartKnockedDown)
            {
                startKnockedDown = true;
            }

            if (startKnockedDown)
            {
                KnockDownDirectRest();
                return;
            }

            // Active Enemy Mode
            gameObject.tag = "Enemy";

            // Physics & Gravity Setup: ensure Ran falls to and stays grounded on the floor
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.simulated = true;
            rb.gravityScale = 2.0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            // Sorting Order: Active enemy renders behind player (25) and ahead of knocked down (5)
            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 15;
            }

            // Play Idle immediately so it does not stay in KnockedDown_Rest default state!
            PlayAnimation(AnimIdle, true);

            // Spawn overhead health bar for enemy mode (positioned cleanly right above head)
            healthBar = UI.EnemyHealthBar.Create(transform, 0.35f, "Ran", maxHealth);

            // Auto-locate player if not assigned in Inspector
            if (playerTransform == null)
            {
                playerTransform = HollowHost.Host.HostController.GetCurrentPlayerTarget();
            }

            // Set initial patrol target
            if (patrolPointA != null && patrolPointB != null)
            {
                currentPatrolTarget = patrolPointA;
                isUsingAutoPoints = false;
            }
            else
            {
                isUsingAutoPoints = true;
                autoPointA = new Vector2(transform.position.x - autoPatrolDistance, transform.position.y);
                autoPointB = new Vector2(transform.position.x + autoPatrolDistance, transform.position.y);
                currentAutoTargetPos = autoPointB;
            }
        }

        private void OnDisable()
        {
            if (healthBar != null)
            {
                healthBar.SetVisible(false);
            }
        }

        private void OnDestroy()
        {
            if (healthBar != null && healthBar.gameObject != null)
            {
                Destroy(healthBar.gameObject);
            }
        }

        private float GetTargetExtraRadius()
        {
            if (playerTransform == null) return 0f;

            var giantHost = playerTransform.GetComponent<HollowHost.Host.GiantHostController>();
            if (giantHost != null) return 1.50f;

            Collider2D col = playerTransform.GetComponent<Collider2D>();
            if (col != null && col.bounds.size.x > 1.0f)
            {
                return 1.50f;
            }

            return 0.30f;
        }

        private void Update()
        {
            // KnockedDown state halts all AI logic (ready for Soul Possession)
            if (currentState == NeedleState.KnockedDown)
                return;

            // In Astral / Soul mode, Pause, or when world time is frozen, enemies must be completely frozen and never turn towards the Soul
            if (HollowHost.UI.PauseMenuController.IsPaused || Time.timeScale <= 0.001f || (HollowHost.Soul.PossessionManager.Instance != null && HollowHost.Soul.PossessionManager.Instance.IsSoulForm))
            {
                StopMovement();
                return;
            }

            // Update Cooldowns
            if (heavyCooldownTimer > 0f) heavyCooldownTimer -= Time.deltaTime;
            if (dashCooldownTimer > 0f) dashCooldownTimer -= Time.deltaTime;
            if (lightCooldownTimer > 0f) lightCooldownTimer -= Time.deltaTime;
            if (evasionDashCooldownTimer > 0f) evasionDashCooldownTimer -= Time.deltaTime;

            // Dynamic player target tracking (ensures AI tracks player across host changes and astral soul mode)
            Transform currentTarget = HollowHost.Host.HostController.GetCurrentPlayerTarget();
            if (currentTarget != null && currentTarget != transform)
            {
                playerTransform = currentTarget;
            }

            // Continuous facing towards the player whenever aware / in combat
            if (playerTransform != null && !IsTargetSoul(playerTransform))
            {
                if (currentState == NeedleState.Chase || (currentState == NeedleState.Patrol && IsPlayerDetected()))
                {
                    FaceTarget(playerTransform.position);
                }
            }

            // State Machine Tick
            switch (currentState)
            {
                case NeedleState.Patrol:
                    HandlePatrol();
                    break;

                case NeedleState.Chase:
                    HandleChase();
                    break;

                case NeedleState.HeavyAttack:
                case NeedleState.LightAttack:
                    StopMovement();
                    break;

                case NeedleState.DashAttack:
                case NeedleState.EvasionDash:
                    // Dash execution is driven by Coroutines
                    break;
            }
        }

        #region Patrol Logic (گشت‌زنی بین دو نقطه با توقف چند ثانیه‌ای)
        private void HandlePatrol()
        {
            // Transition to Chase if Player is detected within detectionRange
            if (IsPlayerDetected())
            {
                if (isWaitingAtWaypoint)
                {
                    StopAllCoroutines();
                    isWaitingAtWaypoint = false;
                }
                TransitionToState(NeedleState.Chase);
                return;
            }

            if (isWaitingAtWaypoint) return;

            // Move continuously towards current patrol waypoint (either assigned Transform or auto-patrol position)
            Vector2 targetPos = isUsingAutoPoints ? currentAutoTargetPos : (Vector2)currentPatrolTarget.position;
            if (SpikeTrapPlatform.IsTrapAhead(transform.position, targetPos, 1.15f))
            {
                StartCoroutine(PatrolWaitRoutine());
                return;
            }
            MoveTowardsTarget(targetPos, patrolSpeed);

            // Check if waypoint reached
            float distToWaypoint = Mathf.Abs(transform.position.x - targetPos.x);
            if (distToWaypoint <= waypointThreshold)
            {
                StartCoroutine(PatrolWaitRoutine());
            }
        }

        private IEnumerator PatrolWaitRoutine()
        {
            isWaitingAtWaypoint = true;
            StopMovement();
            PlayAnimation(AnimIdle);

            yield return new WaitForSeconds(patrolWaitDuration);

            // Switch waypoint after pause
            if (isUsingAutoPoints)
            {
                currentAutoTargetPos = (currentAutoTargetPos == autoPointA) ? autoPointB : autoPointA;
            }
            else
            {
                currentPatrolTarget = (currentPatrolTarget == patrolPointA) ? patrolPointB : patrolPointA;
            }

            isWaitingAtWaypoint = false;
        }
        #endregion

        #region Chase Logic
        private void HandleChase()
        {
            if (playerTransform == null || (ignoreSoul && IsTargetSoul(playerTransform)))
            {
                TransitionToState(NeedleState.Patrol);
                return;
            }

            float distToPlayer = GetDistance(transform.position, playerTransform.position);

            // Return to Patrol if player escaped detection range
            if (distToPlayer > detectionRange * 1.4f)
            {
                TransitionToState(NeedleState.Patrol);
                return;
            }

            // Always face towards the player
            FaceTarget(playerTransform.position);

            float targetExtra = GetTargetExtraRadius();
            float dangerCrowdedDist = 0.55f;
            float xDist = Mathf.Abs(transform.position.x - playerTransform.position.x);

            // TACTICAL EVASION DASH:
            // فقط در صورتی که پلیر واقعا به درون کاراکتر فشرده شده باشد (< 0.55m)، فاصله تنفس ایجاد می‌کند
            if (xDist < dangerCrowdedDist)
            {
                bool canEvasionDash = (maxEvasionDashCount < 0 || currentEvasionDashCount < maxEvasionDashCount);
                if (canEvasionDash && evasionDashCooldownTimer <= 0f)
                {
                    TransitionToState(NeedleState.EvasionDash);
                    return;
                }
                else
                {
                    // اگر دش در دسترس نیست، با گام‌های حساب‌شده رو به عقب فاصله ایمن ایجاد می‌کند
                    float backDir = Mathf.Sign(transform.position.x - playerTransform.position.x);
                    if (backDir == 0f) backDir = -facingDirection;
                    FaceTarget(playerTransform.position);
                    PlayAnimation(AnimWalk);
                    SetVelocity(new Vector2(backDir * chaseSpeed * 0.85f, GetCurrentVerticalVelocity()));
                    return;
                }
            }

            // Combat Trigger 1: Mid-Range Dash Approach (occasional gap closer)
            if (distToPlayer >= (dashMinRange + targetExtra) && distToPlayer <= (dashMaxRange + targetExtra) && dashCooldownTimer <= 0f && Random.value < 0.40f)
            {
                if (!SpikeTrapPlatform.IsTrapAhead(transform.position, playerTransform.position, 3.5f))
                {
                    TransitionToState(NeedleState.DashAttack);
                    return;
                }
            }

            // Combat Trigger 2: Close-Range Combat
            // تا زمانی که ضربه شمشیر قطعا به هیت‌باکس پلیر نرسد، متوقف نمی‌شود و به سمت پلیر می‌رود
            if (CanLightAttackHitPlayer())
            {
                StopMovement();
                FaceTarget(playerTransform.position);

                // چرخه تاکتیکی: کمبوی شمشیر در اولویت اول، و حمله سنگین به عنوان غافلگیری (در صورت مجاز بودن)
                if (lightCooldownTimer <= 0f)
                {
                    TransitionToState(NeedleState.LightAttack);
                    return;
                }
                else if (allowHeavyAbility && heavyCooldownTimer <= 0f && Random.value < 0.40f)
                {
                    TransitionToState(NeedleState.HeavyAttack);
                    return;
                }
                else
                {
                    // در زمان کول‌داون، در فاصله نزدیک ایستاده و گارد می‌گیرد
                    StopMovement();
                    PlayAnimation(AnimIdle);
                    return;
                }
            }

            // بررسی وجود تله تیغه در مسیر تعقیب: اگر فاصله با ترپ حدود ۱ واحد بود، تعقیب متوقف شده و منتظر بازگشت پلیر می‌ماند
            if (SpikeTrapPlatform.IsTrapAhead(transform.position, playerTransform.position, 1.15f))
            {
                StopMovement();
                FaceTarget(playerTransform.position);
                PlayAnimation(AnimIdle);
                return;
            }

            // تعقیب پیوسته تا رسیدن مطمئن به هیت‌باکس پلیر
            MoveTowardsTarget(playerTransform.position, chaseSpeed);
        }
        #endregion

        #region Heavy Attack Logic (حمله سنگین کاتانا با حرکت رو به جلو و ضربه شمشیر)
        private IEnumerator HeavyAttackRoutine()
        {
            StopMovement();

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            float targetExtra = GetTargetExtraRadius();

            // Play Heavy Attack Animation (49 frames at 24fps = ~2.04s)
            PlayAnimation(AnimHeavy, true);

            // Phase 1: Wind-Up & Stance Preparation (~0.60s)
            StopMovement();
            yield return new WaitForSeconds(0.60f);

            // Phase 2: Stationary Katana Strike (~0.25s)
            StopMovement();
            if (heavyAttackHitbox != null) heavyAttackHitbox.gameObject.SetActive(true);

            // Spawn visual slash effect & apply damage
            SwordSlashVFX.Spawn(SwordSlashType.Heavy, transform.position + new Vector3(facingDirection * (1.65f + targetExtra * 0.4f), 0.92f, 0f), facingDirection, 1.45f);
            GameAudioManager.PlayKatanaHeavy(transform.position);
            CheckAndApplyHeavyAttackDamage();

            yield return new WaitForSeconds(heavyLungeDuration);
            StopMovement();

            // Phase 3: Blade Impact Hold (~0.35s)
            yield return new WaitForSeconds(0.35f);

            if (heavyAttackHitbox != null) heavyAttackHitbox.gameObject.SetActive(false);

            // Phase 4: Recovery & Katana Sheathing (~0.50s)
            yield return new WaitForSeconds(0.50f);

            // Set cooldowns and return to chase
            heavyCooldownTimer = heavyAbilityCooldown > 0f ? heavyAbilityCooldown : heavyCooldown;
            activeAttackCoroutine = null;
            TransitionToState(NeedleState.Chase);
        }

        private void CheckAndApplyHeavyAttackDamage()
        {
            Vector2 boxCenter = GetHitboxCenter();
            // Use ~0 (all layers) to guarantee we never miss possessed hosts due to layer misconfiguration
            Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, hitboxSize, 0f, ~0);
            foreach (Collider2D hit in hits)
            {
                if (hit != null && hit.gameObject != gameObject && !hit.isTrigger)
                {
                    if (Combat.CharacterCollisionManager.IsKnockedDown(hit.gameObject)) continue;

                    var targetHost = hit.GetComponentInParent<HollowHost.Host.HostController>();
                    var targetSoul = hit.GetComponentInParent<HollowHost.Soul.SoulController>();
                    bool isPlayerTarget = (targetHost != null && targetHost.IsPossessed) ||
                        targetSoul != null ||
                        hit.CompareTag(playerTag) ||
                        (hit.transform.root != null && hit.transform.root.CompareTag(playerTag));

                    if (!isPlayerTarget) continue;

                    Debug.Log($"[NeedleAI] Heavy Attack HIT PLAYER: {hit.name} (Host: {targetHost != null}, Possessed: {targetHost?.IsPossessed}) for {heavyDamage} damage!");

                    if (targetHost != null && targetHost.IsPossessed)
                    {
                        targetHost.TakeDamage(heavyDamage);
                    }
                    else if (targetSoul != null)
                    {
                        targetSoul.TakeDamage(heavyDamage);
                    }
                    else if (targetHost != null)
                    {
                        targetHost.TakeDamage(heavyDamage);
                    }
                    else
                    {
                        hit.SendMessageUpwards("TakeDamage", heavyDamage, SendMessageOptions.DontRequireReceiver);
                    }

                    if (CameraFollow.Instance != null)
                    {
                        CameraFollow.Instance.DoShake(0.12f, 0.08f);
                    }
                    break;
                }
            }
        }
        #endregion

        #region Light Attack Logic (کمبوی کامل ۳ ضربه‌ای شمشیر با افکت‌های ویدیویی)
        private IEnumerator LightAttackRoutine()
        {
            StopMovement();

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            float targetExtra = GetTargetExtraRadius();
            float prevAnimSpeed = animator != null ? animator.speed : 1f;

            // --- HIT 1 (برش اول شمشیر - سرعت ۱.۶ و اصابت دقیق در فریم ۱۱ انیمیشن) ---
            if (animator != null) animator.speed = 1.6f;
            PlayAnimation(AnimLight, true);

            yield return new WaitForSeconds(0.285f);
            StopMovement();

            SwordSlashVFX.Spawn(SwordSlashType.Light1, transform.position + new Vector3(facingDirection * (1.0f + targetExtra * 0.4f), 0.95f, 0f), facingDirection, 1.0f);
            GameAudioManager.PlayKatanaLight(transform.position);
            CheckAndApplyMeleeDamage(lightDamage, new Vector2(lightHitboxOffset.x + targetExtra * 0.4f, lightHitboxOffset.y), new Vector2(lightHitboxSize.x + targetExtra, lightHitboxSize.y));
            yield return new WaitForSeconds(0.08f);

            // آیا کمبو به ضربه ۲ ادامه دارد؟
            if (maxComboStrikes >= 2)
            {
                if (playerTransform != null)
                {
                    FaceTarget(playerTransform.position);
                }

                // --- HIT 2 (چرخش ۳۶۰ درجه و برش معکوس - اصابت در فریم ۲۴) ---
                yield return new WaitForSeconds(0.26f);
                StopMovement();

                SwordSlashVFX.Spawn(SwordSlashType.Light2, transform.position + new Vector3(facingDirection * (1.05f + targetExtra * 0.4f), 0.95f, 0f), facingDirection, 1.1f);
                GameAudioManager.PlayKatanaHeavy(transform.position);
                CheckAndApplyMeleeDamage(lightDamage * 1.15f, new Vector2(lightHitboxOffset.x + targetExtra * 0.4f, lightHitboxOffset.y), new Vector2(lightHitboxSize.x + targetExtra, lightHitboxSize.y));
                yield return new WaitForSeconds(0.08f);

                // آیا کمبو به ضربه ۳ ادامه دارد؟
                if (maxComboStrikes >= 3)
                {
                    if (playerTransform != null)
                    {
                        FaceTarget(playerTransform.position);
                    }

                    // --- HIT 3 (فینیشر سوم شمشیر - لحظه فرود تیغه در فریم ۳۳) ---
                    yield return new WaitForSeconds(0.155f);
                    StopMovement();

                    SwordSlashVFX.Spawn(SwordSlashType.Light3, transform.position + new Vector3(facingDirection * (1.25f + targetExtra * 0.5f), 0.95f, 0f), facingDirection, 1.25f);
                    GameAudioManager.PlayKatanaLight(transform.position);
                    CombatEffects.Instance.SpawnDustPuff(transform.position + new Vector3(facingDirection * 0.8f, 0f, 0f), 1.2f);
                    CheckAndApplyMeleeDamage(lightDamage * 1.45f, new Vector2(lightHitboxOffset.x * 1.2f + targetExtra * 0.5f, lightHitboxOffset.y), new Vector2(lightHitboxSize.x * 1.2f + targetExtra, lightHitboxSize.y * 1.1f));
                    yield return new WaitForSeconds(0.25f);
                }
                else
                {
                    yield return new WaitForSeconds(0.15f);
                }
            }
            else
            {
                // فقط ۱ ضربه مجاز است: بلافاصله رفتن به انیمیشن غلاف/ریورس شمشیر با سرعت طبیعی (دقیقاً مثل حالت هاست)
                if (animator != null)
                {
                    animator.speed = 1.0f;
                    PlayAnimation(AnimAttackLight1Return, true);
                }

                float returnElapsed = 0f;
                float returnDuration = 0.50f;
                while (returnElapsed < returnDuration)
                {
                    returnElapsed += Time.deltaTime;
                    StopMovement();
                    yield return null;
                }
            }

            if (animator != null)
            {
                animator.speed = prevAnimSpeed;
                PlayAnimation(AnimIdle, true);
            }
            lightCooldownTimer = lightCooldown;
            activeAttackCoroutine = null;
            TransitionToState(NeedleState.Chase);
        }

        private void CheckAndApplyMeleeDamage(float damage, Vector2 offset, Vector2 size)
        {
            Vector2 boxCenter = (Vector2)transform.position + new Vector2(offset.x * facingDirection, offset.y);
            // Use ~0 (all layers) to guarantee we never miss possessed hosts due to layer misconfiguration
            Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, size, 0f, ~0);
            foreach (Collider2D hit in hits)
            {
                if (hit != null && hit.gameObject != gameObject && !hit.isTrigger)
                {
                    if (Combat.CharacterCollisionManager.IsKnockedDown(hit.gameObject)) continue;

                    var targetHost = hit.GetComponentInParent<HollowHost.Host.HostController>();
                    var targetSoul = hit.GetComponentInParent<HollowHost.Soul.SoulController>();
                    bool isPlayerTarget = (targetHost != null && targetHost.IsPossessed) ||
                        targetSoul != null ||
                        hit.CompareTag(playerTag) ||
                        (hit.transform.root != null && hit.transform.root.CompareTag(playerTag));

                    if (!isPlayerTarget) continue;

                    Debug.Log($"[NeedleAI] Light Attack HIT PLAYER: {hit.name} (Host: {targetHost != null}, Possessed: {targetHost?.IsPossessed}) for {damage} damage!");

                    if (targetHost != null && targetHost.IsPossessed)
                    {
                        targetHost.TakeDamage(damage);
                    }
                    else if (targetSoul != null)
                    {
                        targetSoul.TakeDamage(damage);
                    }
                    else if (targetHost != null)
                    {
                        targetHost.TakeDamage(damage);
                    }
                    else
                    {
                        hit.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
                    }
                    break;
                }
            }
        }
        #endregion

        #region Dash Attack Logic (دش سرعتی که دقیقاً روبروی پلیر می‌ایستد و از او رد نمی‌شود)
        private IEnumerator DashAttackRoutine()
        {
            StopMovement();

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            float targetExtra = GetTargetExtraRadius();
            // فاصله توقف دقیقاً در محدوده ضربه شمشیر روبروی پلیر
            float desiredDistance = 1.85f + targetExtra;

            float dashDir = (playerTransform != null && playerTransform.position.x < transform.position.x) ? -1f : 1f;
            facingDirection = (int)dashDir;
            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = facingDirection < 0;
            }

            PlayAnimation(AnimDash, true);

            Color originalColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
            Color dashShadowColor = new Color(0.18f, 0.22f, 0.32f, 0.88f);
            if (spriteRenderer != null)
            {
                spriteRenderer.color = dashShadowColor;
            }

            float originalGrav = rb.gravityScale;
            rb.gravityScale = 0f;

            // فاز ۱: خیزش لحظه‌ای بسیار کوتاه
            rb.linearVelocity = new Vector2(dashDir * 5.0f, 0f);
            yield return new WaitForSeconds(0.04f);

            // فاز ۲: راش سرعتی رو به پلیر با بررسی هر فریم برای توقف در محل دقیق
            CombatEffects.Instance.SpawnDustPuff(transform.position, 1.4f);
            GameAudioManager.PlayDash(transform.position);
            Coroutine ghostTrail = StartCoroutine(SpawnDashGhostTrail(0.7f));

            float maxRushDuration = 0.55f;
            float elapsed = 0f;

            while (elapsed < maxRushDuration)
            {
                elapsed += Time.deltaTime;

                if (playerTransform != null)
                {
                    float targetX = playerTransform.position.x - dashDir * desiredDistance;
                    float currentDistX = Mathf.Abs(playerTransform.position.x - transform.position.x);

                    // بررسی رسیدن یا عبور از مرز توقف روبروی پلیر
                    bool reached = (dashDir > 0 && transform.position.x >= targetX) ||
                                   (dashDir < 0 && transform.position.x <= targetX) ||
                                   (currentDistX <= desiredDistance);

                    if (reached)
                    {
                        // دقیقاً در موقعیت روبروی پلیر متوقف می‌شود بدون اینکه از او رد شود
                        transform.position = new Vector3(targetX, transform.position.y, transform.position.z);
                        break;
                    }
                }

                rb.linearVelocity = new Vector2(dashDir * dashSpeed, 0f);
                yield return null;
            }

            if (ghostTrail != null)
            {
                StopCoroutine(ghostTrail);
            }

            // فاز ۳: توقف فوری و مستقیم، خروج سریع از انیمیشن دش و ورود به کمبت
            rb.linearVelocity = new Vector2(0f, 0f);
            rb.gravityScale = originalGrav;

            if (spriteRenderer != null)
            {
                spriteRenderer.color = originalColor;
            }

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            dashCooldownTimer = dashCooldown;
            // دادن مهلت به ران تا بعد از رسیدن فوراً دش عقب‌نشینی نزند و ضربه شمشیر را بزند
            evasionDashCooldownTimer = 1.8f;
            activeAttackCoroutine = null;

            PlayAnimation(AnimIdle);
            TransitionToState(NeedleState.Chase);
        }
        #endregion

        #region Tactical Evasion Dash (دش عقب‌نشینی فانتوم ۳ فاز دقیقا مشابه هاست)
        private IEnumerator EvasionDashRoutine()
        {
            currentEvasionDashCount++;
            StopMovement();

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // جهت عقب‌نشینی: خلاف جهت پلیر
            int retreatDir = (playerTransform != null && transform.position.x < playerTransform.position.x) ? -1 : 1;

            // بررسی مانع / دیوار در پشت سر
            LayerMask envLayers = LayerMask.GetMask("Default", "Ground");
            RaycastHit2D wallCheck = Physics2D.Raycast(transform.position, Vector2.right * retreatDir, 1.8f, envLayers);
            if (wallCheck.collider != null)
            {
                // دیوار در پشت سر وجود دارد: دش را از میان پلیر به سمت باز دیگر انجام می‌دهد
                retreatDir = -retreatDir;
            }

            PlayAnimation(AnimDash, true);

            Color originalColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
            Color dashShadowColor = new Color(0.18f, 0.22f, 0.32f, 0.88f);
            if (spriteRenderer != null)
            {
                spriteRenderer.color = dashShadowColor;
            }

            float originalGrav = rb.gravityScale;
            rb.gravityScale = 0f;

            float windupTime = dashDuration * 0.0625f; // فریم ۰ تا ۷ (~0.06s)
            float rushTime = dashDuration * 0.625f;    // فریم ۸ تا ۳۸ (~0.60s)
            float brakeTime = dashDuration * 0.3125f;  // فریم ۳۹ تا ۴۸ (~0.30s)

            // فاز ۱: خیزش اولیه نینجا
            rb.linearVelocity = new Vector2(retreatDir * 4.0f, 0f);
            yield return new WaitForSeconds(windupTime);

            // فاز ۲: راش فانتوم و پرواز برشی سرعتی همراه با رد سایه‌های شبح
            CombatEffects.Instance.SpawnDustPuff(transform.position, 1.4f);
            rb.linearVelocity = new Vector2(retreatDir * dashSpeed, 0f);
            Coroutine ghostTrail = StartCoroutine(SpawnDashGhostTrail(rushTime));
            yield return new WaitForSeconds(rushTime);

            if (ghostTrail != null)
            {
                StopCoroutine(ghostTrail);
            }

            // فاز ۳: اسلاید ترمز باوقار و بازگشت نرم رنگ و روشنایی کاراکتر
            float brakeElapsed = 0f;
            while (brakeElapsed < brakeTime)
            {
                brakeElapsed += Time.deltaTime;
                float t = brakeElapsed / brakeTime;
                float currentVx = Mathf.MoveTowards(rb.linearVelocity.x, 0f, 45f * Time.deltaTime);
                rb.linearVelocity = new Vector2(currentVx, 0f);

                if (spriteRenderer != null)
                {
                    spriteRenderer.color = Color.Lerp(dashShadowColor, originalColor, t);
                }
                yield return null;
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.color = originalColor;
            }

            rb.gravityScale = originalGrav;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // جهت‌گیری مجدد روبه پلیر پس از دش
            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            PlayAnimation(AnimIdle);
            evasionDashCooldownTimer = evasionDashCooldown;
            activeAttackCoroutine = null;
            TransitionToState(NeedleState.Chase);
        }

        private IEnumerator SpawnDashGhostTrail(float duration)
        {
            float interval = 0.045f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                SpawnSingleShadowGhost();
                yield return new WaitForSeconds(interval);
                elapsed += interval;
            }
        }

        private void SpawnSingleShadowGhost()
        {
            if (spriteRenderer == null || spriteRenderer.sprite == null) return;

            GameObject ghost = new GameObject("DashShadowGhost");
            ghost.transform.position = transform.position;
            ghost.transform.localScale = transform.localScale;

            SpriteRenderer gr = ghost.AddComponent<SpriteRenderer>();
            gr.sprite = spriteRenderer.sprite;
            gr.flipX = spriteRenderer.flipX;
            gr.sortingLayerID = spriteRenderer.sortingLayerID;
            gr.sortingOrder = spriteRenderer.sortingOrder - 1;

            Color ghostColor = new Color(0.10f, 0.14f, 0.25f, 0.65f);
            gr.color = ghostColor;

            StartCoroutine(FadeAndDestroyGhost(gr, ghost, 0.22f));
        }

        private IEnumerator FadeAndDestroyGhost(SpriteRenderer gr, GameObject ghost, float fadeDuration)
        {
            float t = 0f;
            Color startCol = gr.color;
            while (t < fadeDuration)
            {
                t += Time.deltaTime;
                if (gr != null)
                {
                    float a = Mathf.Lerp(startCol.a, 0f, t / fadeDuration);
                    gr.color = new Color(startCol.r, startCol.g, startCol.b, a);
                }
                yield return null;
            }
            if (ghost != null)
            {
                Destroy(ghost);
            }
        }
        #endregion

        #region State Machine Management
        private void TransitionToState(NeedleState newState)
        {
            if (currentState == newState) return;

            // Stop active attack coroutine if transitioning out
            if (activeAttackCoroutine != null)
            {
                StopCoroutine(activeAttackCoroutine);
                activeAttackCoroutine = null;
            }

            // Restore normal color if exiting dash or attack abruptly
            if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.white;
            }

            // Disable attack hitbox on exit
            if (heavyAttackHitbox != null)
            {
                heavyAttackHitbox.gameObject.SetActive(false);
            }

            currentState = newState;

            // State Enter Logic
            switch (currentState)
            {
                case NeedleState.Patrol:
                    break;

                case NeedleState.Chase:
                    break;

                case NeedleState.HeavyAttack:
                    activeAttackCoroutine = StartCoroutine(HeavyAttackRoutine());
                    break;

                case NeedleState.LightAttack:
                    activeAttackCoroutine = StartCoroutine(LightAttackRoutine());
                    break;

                case NeedleState.DashAttack:
                    activeAttackCoroutine = StartCoroutine(DashAttackRoutine());
                    break;

                case NeedleState.EvasionDash:
                    activeAttackCoroutine = StartCoroutine(EvasionDashRoutine());
                    break;

                case NeedleState.KnockedDown:
                    ExecuteKnockDown();
                    break;
            }
        }

        /// <summary>
        /// Call this externally when Ran is defeated, stunned, or ready for possession.
        /// </summary>
        public void KnockDown(bool instantRest = false)
        {
            if (instantRest)
            {
                KnockDownDirectRest();
                return;
            }
            TransitionToState(NeedleState.KnockedDown);
        }

        public void KnockDownDirectRest()
        {
            StopAllCoroutines();
            StopMovement();
            if (heavyAttackHitbox != null) heavyAttackHitbox.gameObject.SetActive(false);

            gameObject.tag = "Untagged";

            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = HollowHost.Host.HostController.GetNextKnockedDownSortingOrder();
                spriteRenderer.color = Color.white;
                if (Combat.CombatEffects.Instance != null)
                {
                    Combat.CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }

            if (healthBar != null)
            {
                healthBar.SetVisible(false);
            }
            UI.EnemyHealthBar.DestroyOrHideBarFor(transform);

            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = 2.0f;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
            }

            currentState = NeedleState.KnockedDown;
            var host = GetComponent<HollowHost.Host.HostController>();
            if (host != null && !host.IsKnockedDown)
            {
                host.ForceKnockDownRestDirect();
            }

            currentAnimHash = AnimKnockedDownRest;
            if (animator != null)
            {
                animator.ResetTrigger("KnockDown");
                animator.Play(AnimKnockedDownRest, 0, 1.0f);
                animator.Update(0f);
            }
        }

        public void ResetToAliveState(float hp, float maxHp)
        {
            StopAllCoroutines();
            isWaitingAtWaypoint = false;
            startKnockedDown = false;
            RestoreHealth(hp, maxHp);
            gameObject.tag = "Enemy";

            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = 2.0f;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            }

            if (healthBar != null)
            {
                healthBar.SetHealth(currentHealth, maxHealth);
                healthBar.SetVisible(true);
            }
            else
            {
                healthBar = UI.EnemyHealthBar.Create(transform, 0.35f, "Ran", maxHealth);
            }

            playerTransform = HollowHost.Host.HostController.GetCurrentPlayerTarget();
            currentState = NeedleState.Patrol;
            if (isUsingAutoPoints || (patrolPointA == null && patrolPointB == null))
            {
                isUsingAutoPoints = true;
                autoPointA = new Vector2(transform.position.x - autoPatrolDistance, transform.position.y);
                autoPointB = new Vector2(transform.position.x + autoPatrolDistance, transform.position.y);
                currentAutoTargetPos = autoPointB;
            }
            PlayAnimation(AnimIdle, true);
            enabled = true;
        }

        private void ExecuteKnockDown()
        {
            StopMovement();
            if (heavyAttackHitbox != null) heavyAttackHitbox.gameObject.SetActive(false);

            gameObject.tag = "Untagged";

            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = HollowHost.Host.HostController.GetNextKnockedDownSortingOrder();
                spriteRenderer.color = Color.white;
                if (Combat.CombatEffects.Instance != null)
                {
                    Combat.CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }

            // Hide health bar
            if (healthBar != null)
            {
                healthBar.SetVisible(false);
            }
            UI.EnemyHealthBar.DestroyOrHideBarFor(transform);

            // Immobilize horizontally but maintain gravity so body rests firmly on ground
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 2.0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;

            // Inform HostController
            var host = GetComponent<HollowHost.Host.HostController>();
            if (host != null)
            {
                host.SetKnockedDown(true);
            }

            // Play resting knocked-down frame if starting knocked down, else play complete KnockedDown animation then rest
            if (startKnockedDown)
            {
                PlayAnimation(AnimKnockedDownRest, true);
            }
            else
            {
                StartCoroutine(NeedleKnockDownRoutine());
            }
            Debug.Log("[Ran / NeedleAI] Ran has been knocked down! Ready for Soul Possession (Press E).");
        }

        /// <summary>
        /// Plays full knockdown falling animation upon defeat, then settles into resting pose.
        /// </summary>
        private IEnumerator NeedleKnockDownRoutine()
        {
            var host = GetComponent<HollowHost.Host.HostController>();
            if (host != null && host.IsPossessed)
            {
                yield break;
            }

            PlayAnimation(AnimKnockedDown, true);

            // Ran_KnockedDown clip is ~2.0s long. Allow complete collapse animation to play.
            float duration = 2.0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (host != null && host.IsPossessed)
                {
                    yield break;
                }
                elapsed += Time.deltaTime;
                yield return null;
            }

            if (host == null || !host.IsPossessed)
            {
                PlayAnimation(AnimKnockedDownRest, true);
            }
        }
        #endregion

        #region Movement & Animation Control
        public void PlayAnimation(int animHash, bool force = false)
        {
            if (animator == null) return;
            if (!force && currentAnimHash == animHash) return;
            currentAnimHash = animHash;
            animator.Play(animHash, 0, 0f);
        }

        private void MoveTowardsTarget(Vector2 targetPos, float speed)
        {
            FaceTarget(targetPos);
            PlayAnimation(AnimWalk);

            if (isPlatformer2D)
            {
                float directionX = Mathf.Sign(targetPos.x - transform.position.x);
                SetVelocity(new Vector2(directionX * speed, GetCurrentVerticalVelocity()));
            }
            else
            {
                Vector2 direction = (targetPos - (Vector2)transform.position).normalized;
                SetVelocity(direction * speed);
            }
        }

        private void StopMovement()
        {
            if (isPlatformer2D)
            {
                SetVelocity(new Vector2(0f, GetCurrentVerticalVelocity()));
            }
            else
            {
                SetVelocity(Vector2.zero);
            }
        }

        private void SetVelocity(Vector2 velocity)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = velocity;
#else
            rb.velocity = velocity;
#endif
        }

        private float GetCurrentVerticalVelocity()
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity.y;
#else
            return rb.velocity.y;
#endif
        }

        private void FaceTarget(Vector2 targetPosition)
        {
            float directionX = targetPosition.x - transform.position.x;
            if (Mathf.Abs(directionX) > 0.05f)
            {
                facingDirection = directionX > 0 ? 1 : -1;
                if (spriteRenderer != null)
                {
                    spriteRenderer.flipX = facingDirection < 0;
                }
                else
                {
                    Vector3 scale = transform.localScale;
                    scale.x = facingDirection * Mathf.Abs(scale.x);
                    transform.localScale = scale;
                }
            }
        }

        private float GetDistance(Vector2 a, Vector2 b)
        {
            return Vector2.Distance(a, b);
        }

        private bool IsPlayerDetected()
        {
            if (playerTransform == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag(playerTag);
                if (playerObj != null) playerTransform = playerObj.transform;
            }

            if (playerTransform == null) return false;

            // اگر گزینه ignoreSoul فعال باشد، به روح در فرم اثیری حمله نمی‌کند
            if (ignoreSoul && IsTargetSoul(playerTransform))
            {
                return false;
            }

            return GetDistance(transform.position, playerTransform.position) <= detectionRange;
        }

        private bool IsTargetSoul(Transform target)
        {
            if (target == null) return false;
            return target.GetComponent<HollowHost.Soul.SoulController>() != null ||
                   target.GetComponentInParent<HollowHost.Soul.SoulController>() != null ||
                   target.name.ToLower().Contains("soul");
        }

        private Vector2 GetHitboxCenter()
        {
            return (Vector2)transform.position + new Vector2(hitboxOffset.x * facingDirection, hitboxOffset.y);
        }

        private void ApplyDamageToTarget(float damage)
        {
            Debug.Log($"[NeedleAI] Applied {damage} damage to target!");
            // Hook up to player health / IDamageable when implemented
        }

        #region Health & Damage
        public void RestoreHealth(float hp, float maxHp = -1f)
        {
            if (maxHp > 0f) maxHealth = maxHp;
            currentHealth = Mathf.Clamp(hp, 0f, maxHealth);
            if (healthBar != null)
            {
                healthBar.SetHealth(currentHealth, maxHealth);
            }
        }

        public void TakeDamage(float damage)
        {
            if (currentState == NeedleState.KnockedDown) return;

            currentHealth -= damage;
            Debug.Log($"[NeedleAI] Took {damage} damage! Remaining Health: {currentHealth}");

            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, new Color(1f, 0.12f, 0.12f, 1f), 0.20f);
            }
            CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 0.9f, 6);
            CombatEffects.Instance.TriggerHitStop(0.045f);

            // Update overhead health bar
            if (healthBar != null)
            {
                healthBar.SetHealth(currentHealth, maxHealth);
            }

            if (currentHealth <= 0f)
            {
                currentHealth = 0f;
                KnockDown();
            }
        }
        #endregion

        [ContextMenu("Debug: Trigger Heavy Attack")]
        public void DebugTriggerHeavyAttack()
        {
            TransitionToState(NeedleState.HeavyAttack);
        }

        [ContextMenu("Debug: Knock Down Ran")]
        public void DebugTriggerKnockDown()
        {
            KnockDown();
        }

        private Collider2D cachedPlayerCollider;

        private Collider2D GetPlayerCollider()
        {
            if (playerTransform == null) return null;
            if (cachedPlayerCollider == null || cachedPlayerCollider.transform.root != playerTransform.root)
            {
                cachedPlayerCollider = playerTransform.GetComponentInChildren<Collider2D>();
            }
            return cachedPlayerCollider;
        }

        /// <summary>
        /// اطمینان قطعی از اینکه ضربه شمشیر ران به هیت‌باکس/کالایدر پلیر اصابت می‌کند.
        /// تا زمانی که ضربه به کالایدر پلیر نرسد، ران متوقف نمی‌شود و به سمت پلیر پیشروی می‌کند.
        /// </summary>
        public bool CanLightAttackHitPlayer()
        {
            if (playerTransform == null) return false;

            float yDist = Mathf.Abs(transform.position.y - playerTransform.position.y);
            if (yDist > 2.0f) return false;

            int dir = spriteRenderer != null && spriteRenderer.flipX ? -1 : 1;
            float targetExtra = GetTargetExtraRadius();
            Vector2 boxCenter = (Vector2)transform.position + new Vector2((lightHitboxOffset.x + targetExtra * 0.4f) * dir, lightHitboxOffset.y);
            Vector2 boxSize = new Vector2(lightHitboxSize.x + targetExtra, lightHitboxSize.y);

            // بافر امنیتی (0.2 متر) برای تضمین اصابت لبه شمشیر به داخل کالایدر پلیر
            Bounds swordBounds = new Bounds(boxCenter, new Vector3(Mathf.Max(0.4f, boxSize.x - 0.20f), boxSize.y, 1f));

            Collider2D pCol = GetPlayerCollider();
            if (pCol != null && pCol.enabled)
            {
                return pCol.bounds.Intersects(swordBounds);
            }

            float xDist = Mathf.Abs(transform.position.x - playerTransform.position.x);
            float maxReach = Mathf.Min(closeAttackRange, lightHitboxOffset.x + (lightHitboxSize.x * 0.5f) - 0.25f + targetExtra * 0.5f);
            return xDist <= maxReach;
        }
        #endregion

        #region Editor Visualization (Gizmos)
        private void OnDrawGizmosSelected()
        {
            // 1. Hurtbox (محدوده دریافت ضربه دشمن نیدل)
            Collider2D bodyCol = GetComponent<Collider2D>();
            if (bodyCol != null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.85f); // سبز فسفری
                Gizmos.DrawWireCube(bodyCol.bounds.center, bodyCol.bounds.size);
            }

            // 2. Light Attack Hitbox (Cyan) - ضربه سبک شمشیرزن نیدل
            Gizmos.color = Color.cyan;
            int dir = spriteRenderer != null && spriteRenderer.flipX ? -1 : 1;
            Vector2 lightCenter = (Vector2)transform.position + new Vector2(lightHitboxOffset.x * dir, lightHitboxOffset.y);
            Gizmos.DrawWireCube(lightCenter, lightHitboxSize);

            // 3. Heavy Katana Thrust Hitbox (Magenta / Violet) - ضربه خیزش سنگین نیدل
            Gizmos.color = new Color(1f, 0.15f, 0.85f, 0.9f);
            Vector2 boxCenter = (Vector2)transform.position + new Vector2(hitboxOffset.x * dir, hitboxOffset.y);
            Gizmos.DrawWireCube(boxCenter, hitboxSize);
        }
        #endregion
    }
}

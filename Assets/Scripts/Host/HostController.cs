using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.AI;
using HollowHost.Soul;
using HollowHost.CameraSystem;
using HollowHost.Combat;
using HollowHost.Audio;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HollowHost.Host
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class HostController : MonoBehaviour, Combat.ISkillDrainable
    {
        [Header("Host Identity")]
        [SerializeField] protected string hostName = "Ran (The Needle)";
        [SerializeField] protected bool startKnockedDown = true;

        [Header("Host Capabilities")]
        [SerializeField] protected bool allowJump = true;
        [SerializeField] protected bool allowDash = true;
        public bool AllowDash => allowDash;

        [Header("Movement Settings (تنظیم دقیق سرعت‌ها و حس وزین نینجا)")]
        [SerializeField] protected float moveSpeed = 2.5f;
        [SerializeField] protected float groundAcceleration = 18f;
        [SerializeField] protected float groundDeceleration = 22f;
        [SerializeField] protected float airAcceleration = 16f;
        [SerializeField] protected float airMoveSpeed = 2.6f;
        [SerializeField] protected float playerGravityScale = 1.84f;
        [SerializeField] protected float coyoteTimeDuration = 0.12f;
        [SerializeField] protected float jumpBufferDuration = 0.12f;

        [Header("Ground Check")]
        [SerializeField] protected Transform groundCheckPoint;
        [SerializeField] protected float groundCheckRadius = 0.25f;
        [SerializeField] protected LayerMask groundLayers;

        [Header("کاستومایز شخصی هاست (Host Customization)")]
        [Tooltip("سرعت حرکت و مانور فرار در حین دش سریع فانتوم")]
        [SerializeField] protected float dashSpeed = 14.0f;

        [Tooltip("مدت زمان فعال بودن مانور دش بر حسب ثانیه")]
        [SerializeField] protected float dashDuration = 0.96f;

        [Tooltip("حداکثر تعداد ضربات متوالی کمبوی کاتانا (۱: تک‌ضربه اول، ۲: دو ضربه پشت‌سرهم، ۳: کمبوی کامل ۳ ضربه)")]
        [Range(1, 3)]
        [SerializeField] protected int maxComboStrikes = 3;

        [Tooltip("مجوز استفاده از ابیلیتی سنگین کاتانا با کلیک راست (اگر غیرفعال باشد اتک سنگین اجرا نمی‌شود)")]
        [SerializeField] protected bool allowHeavyAbility = true;

        [Tooltip("زمان خنک‌شدن و شارژ مجدد ابیلیتی سنگین کاتانا به ثانیه")]
        [SerializeField] protected float heavyAbilityCooldown = 4.5f;

        [Tooltip("قدرت پرش عمودی به سمت بالا و ارتفاع جامپ اسپیس")]
        [SerializeField] protected float jumpForce = 11.0f;

        [Tooltip("سرعت خیزش و پرواز افقی رو به جلو در حین پرش در هوا")]
        [SerializeField] protected float jumpForwardSpeed = 4.8f;

        [Tooltip("میزان دمیج ضربه اول کمبوی سبک کاتانا با کلیک چپ")]
        [SerializeField] protected float lightDamage1 = 25f;

        [Tooltip("میزان دمیج ضربه دوم کمبوی سبک کاتانا با کلیک چپ")]
        [SerializeField] protected float lightDamage2 = 30f;

        [Tooltip("میزان دمیج ضربه سوم و پایانی کمبوی سبک کاتانا با کلیک چپ")]
        [SerializeField] protected float lightDamage3 = 45f;

        [Tooltip("میزان دمیج ضربه سنگین لانژ کاتانا با کلیک راست")]
        [SerializeField] protected float heavyDamage = 65f;

        // کولایدرها و هیت‌باکس‌ها مستقیماً از تنظیمات انمی (NeedleAI) همگام‌سازی می‌شوند و در اینسپکتور هاست نمایش داده نمی‌شوند
        [HideInInspector] [SerializeField] protected Vector2 lightHitboxOffset = new Vector2(0.95f, 0.95f);
        [HideInInspector] [SerializeField] protected Vector2 lightHitboxSize = new Vector2(1.65f, 1.55f);
        [HideInInspector] [SerializeField] protected Vector2 heavyHitboxOffset = new Vector2(1.15f, 0.90f);
        [HideInInspector] [SerializeField] protected Vector2 heavyHitboxSize = new Vector2(1.95f, 1.65f);

        [SerializeField] protected LayerMask attackTargetLayers;

        public Vector2 LightHitboxOffset { get => lightHitboxOffset; set => lightHitboxOffset = value; }
        public Vector2 LightHitboxSize { get => lightHitboxSize; set => lightHitboxSize = value; }
        public Vector2 HeavyHitboxOffset { get => heavyHitboxOffset; set => heavyHitboxOffset = value; }
        public Vector2 HeavyHitboxSize { get => heavyHitboxSize; set => heavyHitboxSize = value; }
        public float DashSpeed { get => dashSpeed; set => dashSpeed = value; }
        public float DashDuration { get => dashDuration; set => dashDuration = value; }
        public int MaxComboStrikes { get => maxComboStrikes; set => maxComboStrikes = Mathf.Clamp(value, 1, 3); }
        public bool AllowHeavyAbility { get => allowHeavyAbility; set => allowHeavyAbility = value; }
        public float HeavyAbilityCooldown { get => heavyAbilityCooldown; set => heavyAbilityCooldown = value; }
        public float JumpForce { get => jumpForce; set => jumpForce = value; }
        public float JumpForwardSpeed { get => jumpForwardSpeed; set => jumpForwardSpeed = value; }

        [Header("Aura & Visual Highlight")]
        [SerializeField] protected GameObject highlightVisual;
        [SerializeField] protected SpriteRenderer runeSpriteRenderer;
        [SerializeField] protected SpriteRenderer promptSpriteRenderer;
        [SerializeField] protected float pulseSpeed = 3.0f;
        [SerializeField] protected float promptYOffset = 2.25f;
        [SerializeField] protected Vector3 runeScale = new Vector3(1.35f, 0.45f, 1f);

        [Header("State Info")]
        [SerializeField] protected bool isKnockedDown = false;
        public bool StartKnockedDown => isKnockedDown;
        [SerializeField] protected bool isPossessed = false;
        [SerializeField] protected bool isStandingUp = false;
        [SerializeField] protected bool isJumping = false;
        [SerializeField] protected bool isAttacking = false;
        [SerializeField] protected bool isDashing = false;
        [SerializeField] protected bool isGrounded = true;
        protected float skillDrainTimer = 0f;
        public bool IsSkillDrained => skillDrainTimer > 0f;

        [Header("Health & Stats")]
        [SerializeField] protected float maxHealth = 300f;
        [SerializeField] protected float currentHealth = 300f;
        [SerializeField] protected bool hasEverBeenPossessed = false;
        protected float inspectorConfiguredMaxHealth = -1f;
        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;
        public bool HasEverBeenPossessed { get => hasEverBeenPossessed; set => hasEverBeenPossessed = value; }

        // Anti-flicker sorting order for overlapping knocked-down bodies
        protected static int globalKnockedDownOrderCounter = 5;
        protected int currentKnockdownOrder = 5;

        public static int GetNextKnockedDownSortingOrder()
        {
            int order = globalKnockedDownOrderCounter++;
            if (globalKnockedDownOrderCounter > 14) globalKnockedDownOrderCounter = 5;
            return order;
        }

        /// <summary>
        /// تثبیت آنی کاراکتر روی زمین و صفر کردن شتاب سقوط در زمان لود بازی یا اسپاون
        /// </summary>
        public virtual void ForceGroundedState()
        {
            isGrounded = true;
            isJumping = false;
            coyoteTimeCounter = coyoteTimeDuration;
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }
        }

        // Components
        protected Rigidbody2D rb;
        protected Animator animator;
        protected SpriteRenderer spriteRenderer;
        protected NeedleAI needleAI;
        protected int facingDirection = 1;

        // Jump & Coyote Timing
        protected float coyoteTimeCounter = 0f;
        protected float jumpBufferCounter = 0f;

        // Combo & Action State
        protected bool comboQueued = false;
        protected int queuedComboCount = 0;
        protected Coroutine currentActionRoutine;

        // Attack Input Buffering (ثبت و ذخیره کلیک‌های اتک در حین انیمیشن برای اجرای روان و بی‌نقص)
        protected enum BufferedAttackType { None, Light, Heavy }
        protected BufferedAttackType bufferedAttack = BufferedAttackType.None;
        protected float attackBufferTimer = 0f;
        protected const float AttackBufferDuration = 0.22f;

        // Eject Input Buffering (بافر کلید E برای خروج از کالبد حتی حین اجرای انیمیشن‌ها)
        protected float ejectBufferTimer = 0f;
        protected const float EjectBufferDuration = 0.85f;

        // Animation Hashes
        private static readonly int AnimIdle = Animator.StringToHash("Ran_Idle");
        private static readonly int AnimWalk = Animator.StringToHash("Ran_Walk");
        private static readonly int AnimJump = Animator.StringToHash("Ran_Jump");
        private static readonly int AnimDash = Animator.StringToHash("Ran_Dash");
        private static readonly int AnimHeavy = Animator.StringToHash("Ran_Attack_Heavy");
        private static readonly int AnimLight = Animator.StringToHash("Ran_Attack_Light");
        private static readonly int AnimKnockedDown = Animator.StringToHash("Ran_KnockedDown");
        private static readonly int AnimKnockedDownRest = Animator.StringToHash("Ran_KnockedDown_Rest");
        private static readonly int AnimStandUp = Animator.StringToHash("Ran_StandUp");
        private static readonly int AnimAttackLight1Return = Animator.StringToHash("Ran_Attack_Light_1_Return");

        public bool IsKnockedDown => isKnockedDown;
        public bool IsPossessed => isPossessed;
        public bool IsStandingUp => isStandingUp;
        public bool IsDashing => isDashing;
        public bool IsJumping => isJumping;
        public bool IsGrounded => isGrounded;
        public bool IsAttacking => isAttacking;
        public string HostName => hostName;
        public virtual HostCharacterType CharacterType => HostCharacterType.Ran;

        protected Coroutine ghostTrailRoutine = null;
        protected AudioSource footstepAudioSource = null;

        protected virtual void OnValidate()
        {
            SyncHitboxesFromEnemy();
            if (maxHealth <= 0f)
            {
                maxHealth = 300f;
            }
            if (!Application.isPlaying && !hasEverBeenPossessed)
            {
                currentHealth = maxHealth;
            }
        }

        protected virtual void SyncHitboxesFromEnemy()
        {
            if (needleAI == null) needleAI = GetComponent<NeedleAI>();
            if (needleAI != null)
            {
                lightHitboxOffset = needleAI.LightHitboxOffset;
                lightHitboxSize = needleAI.LightHitboxSize;
                heavyHitboxOffset = needleAI.HeavyHitboxOffset;
                heavyHitboxSize = needleAI.HeavyHitboxSize;
            }
        }

        protected virtual void Awake()
        {
            if (inspectorConfiguredMaxHealth <= 0f)
            {
                inspectorConfiguredMaxHealth = maxHealth;
            }
            if (currentHealth <= 0f || currentHealth > maxHealth)
            {
                currentHealth = maxHealth;
            }

            rb = GetComponent<Rigidbody2D>();
            animator = GetComponent<Animator>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            SyncHitboxesFromEnemy();

            if (groundLayers == 0)
            {
                groundLayers = LayerMask.GetMask("Default", "Ground");
            }
            if (attackTargetLayers == 0)
            {
                attackTargetLayers = LayerMask.GetMask("Default", "Enemy");
            }

            SetupHighlightVisual();

            Collider2D myCol = GetComponent<Collider2D>();
            if (myCol != null)
            {
                Combat.CharacterCollisionManager.RegisterCharacter(gameObject);
            }

            // Ensure dynamic collider adapter is present for animation synchronization
            var colAdapter = GetComponent<Combat.CharacterColliderAdapter>();
            if (colAdapter == null)
            {
                colAdapter = gameObject.AddComponent<Combat.CharacterColliderAdapter>();
            }

            footstepAudioSource = gameObject.AddComponent<AudioSource>();
            footstepAudioSource.playOnAwake = false;
            footstepAudioSource.spatialBlend = 0.08f;

            if (isPossessed)
            {
                hasEverBeenPossessed = true;
            }
            else
            {
                if (Save.SaveManager.IsEntitySavedAsKnockedDown(gameObject.name))
                {
                    startKnockedDown = true;
                }

                if (startKnockedDown)
                {
                    isKnockedDown = true;
                    SetKnockedDownRestVisual();
                }
                else
                {
                    isKnockedDown = false;
                }
            }
        }


        public static Transform GetCurrentPlayerTarget()
        {
            if (Soul.PossessionManager.Instance != null && Soul.PossessionManager.Instance.CurrentHost != null)
            {
                return Soul.PossessionManager.Instance.CurrentHost.transform;
            }
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) return playerObj.transform;
            return null;
        }

        protected virtual void Start()
        {
            if (PossessionManager.Instance != null)
            {
                PossessionManager.Instance.RegisterHost(this);
            }

            if (isPossessed)
            {
                isKnockedDown = false;
                isStandingUp = false;
                if (rb != null)
                {
                    rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                }
                SetHighlight(false);
                return;
            }

            if (Save.SaveManager.IsEntitySavedAsKnockedDown(gameObject.name))
            {
                startKnockedDown = true;
            }

            if (startKnockedDown)
            {
                ForceKnockDownRestDirect();
                return;
            }
            else
            {
                isKnockedDown = false;
                SetHighlight(false);
            }
        }

        protected virtual void OnDestroy()
        {
            if (PossessionManager.Instance != null)
            {
                PossessionManager.Instance.UnregisterHost(this);
            }
        }

        protected virtual void Update()
        {
            UpdateHighlightVisual();

            if (HollowHost.UI.PauseMenuController.IsPaused)
            {
                if (footstepAudioSource != null && footstepAudioSource.isPlaying) footstepAudioSource.Stop();
                if (animator != null && animator.speed != 0f) animator.speed = 0f;
                return;
            }
            else
            {
                if (animator != null && animator.speed == 0f) animator.speed = 1f;
            }

            if (!isPossessed || isStandingUp || currentHealth <= 0f)
            {
                if (footstepAudioSource != null && footstepAudioSource.isPlaying) footstepAudioSource.Stop();
                return;
            }

            // Player Inputs when controlling this host
            CheckGround();
            UpdateTimers();
            HandlePlayerMovement();
            HandlePlayerActions();
            UpdateFootsteps();
        }

        protected virtual void UpdateFootsteps()
        {
            if (footstepAudioSource == null) return;
            float inputX = GetHorizontalInput();
            bool isMovingOnGround = isGrounded && Mathf.Abs(inputX) > 0.05f && !isAttacking && !isDashing && !isJumping && !isStandingUp;
            GameAudioManager.UpdateFootstepLoop(footstepAudioSource, isMovingOnGround, CharacterType);
        }

        protected virtual void OnDisable()
        {
            if (footstepAudioSource != null && footstepAudioSource.isPlaying)
            {
                footstepAudioSource.Stop();
            }
        }

        protected virtual void UpdateTimers()
        {
            if (isGrounded && !isJumping)
            {
                coyoteTimeCounter = coyoteTimeDuration;
            }
            else
            {
                coyoteTimeCounter -= Time.deltaTime;
            }

            if (jumpBufferCounter > 0f)
            {
                jumpBufferCounter -= Time.deltaTime;
            }

            if (attackBufferTimer > 0f)
            {
                attackBufferTimer -= Time.deltaTime;
                if (attackBufferTimer <= 0f)
                {
                    bufferedAttack = BufferedAttackType.None;
                }
            }

            if (ejectBufferTimer > 0f)
            {
                ejectBufferTimer -= Time.deltaTime;
                if (!isAttacking && !isStandingUp && !isDashing && isPossessed)
                {
                    ejectBufferTimer = 0f;
                    if (PossessionManager.Instance != null)
                    {
                        PossessionManager.Instance.EjectSoulFromHost();
                    }
                }
            }
        }

        #region Player Controls (حرکت نرم، وزین و کاملاً سینک)
        protected virtual void HandlePlayerMovement()
        {
            // در حین اتک یا ایستادن، سرعت افقی اکیداً صفر شده و هیچ سر خوردنی رخ نمی‌دهد
            if (isAttacking || isStandingUp)
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                return;
            }

            if (isDashing) return;

            float inputX = GetHorizontalInput();

            if (isJumping)
            {
                // هدایت نرم در آسمان با سرعت پرش رو به جلو
                float targetAirSpeed = inputX * jumpForwardSpeed;
                float newSpeedX = Mathf.MoveTowards(rb.linearVelocity.x, targetAirSpeed, airAcceleration * Time.deltaTime);
                rb.linearVelocity = new Vector2(newSpeedX, rb.linearVelocity.y);

                if (Mathf.Abs(inputX) > 0.05f)
                {
                    facingDirection = inputX > 0 ? 1 : -1;
                    if (spriteRenderer != null)
                    {
                        spriteRenderer.flipX = facingDirection < 0;
                    }
                }
                // در پرش، وضعیت انیمیشن توسط PlayerJumpRoutine کنترل می‌شود
                return;
            }

            // حرکت زمینی: شتاب و کاهش سرعت کاملاً نرم و سنگین نینجا
            float targetSpeedX = inputX * moveSpeed;
            float accelRate = Mathf.Abs(inputX) > 0.01f ? groundAcceleration : groundDeceleration;
            float currentX = Mathf.MoveTowards(rb.linearVelocity.x, targetSpeedX, accelRate * Time.deltaTime);
            rb.linearVelocity = new Vector2(currentX, rb.linearVelocity.y);

            // چرخش و انیمیشن راه رفتن بدون ریست شدن مکرر فریم‌ها
            if (Mathf.Abs(inputX) > 0.05f)
            {
                facingDirection = inputX > 0 ? 1 : -1;
                if (spriteRenderer != null)
                {
                    spriteRenderer.flipX = facingDirection < 0;
                }

                if (isGrounded)
                {
                    PlayAnimationIfNotPlaying(AnimWalk);
                }
            }
            else
            {
                if (isGrounded)
                {
                    PlayAnimationIfNotPlaying(AnimIdle);
                }
            }
        }

        protected void PlayAnimationIfNotPlaying(int animHash)
        {
            if (animator == null) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash != animHash)
            {
                animator.Play(animHash);
            }
        }

        protected virtual void HandlePlayerActions()
        {
            // اگر قابلیت‌ها توسط باس دزدیده شده باشند، پلیر توان پرش، دش و حمله ندارد و فقط می‌تواند راه برود
            if (skillDrainTimer > 0f)
            {
                skillDrainTimer -= Time.deltaTime;
                return;
            }

            // 1. Jump Buffer Check (Space, W, UpArrow)
            if (allowJump)
            {
                if (WasJumpPressed())
                {
                    jumpBufferCounter = jumpBufferDuration;
                }

                if (jumpBufferCounter > 0f && coyoteTimeCounter > 0f && !isDashing && !isJumping)
                {
                    CancelAttack();
                    currentActionRoutine = StartCoroutine(PlayerJumpRoutine());
                    return;
                }
            }

            // در حین پرش، بقیه اکشن‌ها قفل می‌مانند
            if (isJumping) return;

            // در حین دش: پشتیبانی کامل از Dash-Cancel با کلیک ماوس (حمله سبک با کلیک چپ، حمله سنگین با کلیک راست)
            if (isDashing)
            {
                if (WasLightAttackPressed())
                {
                    CancelDash();
                    StartLightAttack();
                    return;
                }

                if (WasHeavyAttackPressed())
                {
                    if (allowHeavyAbility && (UI.PlayerHUD.Instance == null || UI.PlayerHUD.Instance.CanUseWeaponAbility()))
                    {
                        if (UI.PlayerHUD.Instance != null) UI.PlayerHUD.Instance.TryUseWeaponAbility();
                        CancelDash();
                        StartHeavyAttack();
                        return;
                    }
                }

                return;
            }

            // 2. Dash (Shift, Control, K)
            if (allowDash)
            {
                if (WasDashPressed() && !isAttacking)
                {
                    if (UI.PlayerHUD.Instance != null && !UI.PlayerHUD.Instance.TryUseDashAbility())
                    {
                        // Dash ability is on cooldown - cannot dash!
                        return;
                    }
                    currentActionRoutine = StartCoroutine(PlayerDashRoutine());
                    return;
                }
            }

            // 3. Attack Input Buffer Consumption
            if (!isAttacking && !isStandingUp && attackBufferTimer > 0f)
            {
                BufferedAttackType toExec = bufferedAttack;
                bufferedAttack = BufferedAttackType.None;
                attackBufferTimer = 0f;

                if (toExec == BufferedAttackType.Light)
                {
                    StartLightAttack();
                    return;
                }
                else if (toExec == BufferedAttackType.Heavy)
                {
                    if (!allowHeavyAbility)
                    {
                        return;
                    }
                    if (UI.PlayerHUD.Instance != null && !UI.PlayerHUD.Instance.TryUseWeaponAbility())
                    {
                        // Weapon ability is on cooldown - cannot execute!
                        return;
                    }
                    StartHeavyAttack();
                    return;
                }
            }

            // 4. Light Attack Combo (کلیک چپ ماوس - بدون کول‌داون)
            if (WasLightAttackPressed())
            {
                if (!isAttacking && !isStandingUp)
                {
                    queuedComboCount = 1;
                    StartLightAttack();
                }
                else if (isAttacking)
                {
                    comboQueued = true;
                    queuedComboCount = Mathf.Min(queuedComboCount + 1, maxComboStrikes);
                    bufferedAttack = BufferedAttackType.Light;
                    attackBufferTimer = 0.50f;
                }
            }

            // 5. Heavy Attack (کلیک راست ماوس یا کلید U - شارژی با کول‌داون)
            if (WasHeavyAttackPressed())
            {
                if (!allowHeavyAbility)
                {
                    // ابیلیتی سنگین در کاستومایز شخصی غیرفعال شده است
                }
                else if (UI.PlayerHUD.Instance != null && !UI.PlayerHUD.Instance.CanUseWeaponAbility())
                {
                    // ابیلیتی سنگین هنوز شارژ نشده است
                }
                else if (!isAttacking && !isStandingUp)
                {
                    if (UI.PlayerHUD.Instance != null) UI.PlayerHUD.Instance.TryUseWeaponAbility();
                    StartHeavyAttack();
                }
                else
                {
                    bufferedAttack = BufferedAttackType.Heavy;
                    attackBufferTimer = AttackBufferDuration;
                }
            }

            // 5. Eject Soul (کلید E با پشتیبانی کامل از بافر حتی حین انیمیشن‌ها)
            if (WasEjectPressed())
            {
                if (!isAttacking && !isStandingUp && !isDashing)
                {
                    ejectBufferTimer = 0f;
                    if (PossessionManager.Instance != null && isPossessed)
                    {
                        PossessionManager.Instance.EjectSoulFromHost();
                        return;
                    }
                }
                else
                {
                    // در وسط انیمیشن اتک یا دش، درخواست خروج بافر می‌شود تا بلافاصله پس از اتمام انجام گیرد
                    ejectBufferTimer = EjectBufferDuration;
                }
            }
        }

        protected virtual void StartLightAttack()
        {
            currentActionRoutine = StartCoroutine(LightAttackComboRoutine());
        }

        protected virtual void StartHeavyAttack()
        {
            currentActionRoutine = StartCoroutine(HeavyAttackRoutine());
        }

        #region Jump Routine (سینک کامل و بی‌نقص پرش با انیمیشن ۴۹ فریمی)
        public virtual void CancelAttack()
        {
            if (currentActionRoutine != null)
            {
                StopCoroutine(currentActionRoutine);
                currentActionRoutine = null;
            }

            isAttacking = false;
            comboQueued = false;
            queuedComboCount = 0;
            bufferedAttack = BufferedAttackType.None;
            attackBufferTimer = 0f;

            if (animator != null)
            {
                animator.speed = 1.0f;
            }
        }

        protected virtual IEnumerator PlayerJumpRoutine()
        {
            isJumping = true;
            jumpBufferCounter = 0f;
            coyoteTimeCounter = 0f;

            CancelAttack();

            float prevAnimSpeed = animator != null ? animator.speed : 1f;

            // محاسبه دقیق مدت زمان پرواز بر اساس جاذبه فیزیکی و قدرت پرش (T_air = 2 * jumpForce / g)
            float effectiveGrav = Mathf.Abs(Physics2D.gravity.y) * rb.gravityScale;
            if (effectiveGrav < 0.01f) effectiveGrav = 18.05f;
            float expectedAirTime = (2f * jumpForce) / effectiveGrav;

            // فاز ۱: شروع انیمیشن جامپ و خیزش فنری آنی روی زمین (۰.۰۶ ثانیه)
            if (animator != null)
            {
                animator.speed = 1.0f;
                animator.Play(AnimJump, 0, 0f);
            }
            yield return new WaitForSeconds(0.06f);

            // فاز ۲: اوج‌گیری و پرش فیزیکی با قوس و ارتفاع مناسب همراه با پرش رو به جلو
            float inputX = GetHorizontalInput();
            float initialVx = Mathf.Abs(inputX) > 0.05f ? Mathf.Sign(inputX) * jumpForwardSpeed : rb.linearVelocity.x;
            rb.linearVelocity = new Vector2(initialVx, jumpForce);
            GameAudioManager.PlayJump(transform.position);

            // سینک دقیق سرعت پخش فریم‌های پرواز در آسمان با مدت زمان حضور در هوا
            // در کلیپ جامپ ران فریم‌های پرواز ۱.۰۹ ثانیه طول دارند (از ۰.۰۶ تا ۱.۱۵)
            float airAnimSpeed = 1.09f / Mathf.Max(0.2f, expectedAirTime);
            if (animator != null) animator.speed = airAnimSpeed;

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnDustPuff(transform.position, 1.0f);
            }

            // صبر کوتاه برای عبور از سنسور تماس با زمین
            yield return new WaitForSeconds(0.08f);

            // تا زمانی که کاراکتر به زمین نرسیده، در وضعیت پرش در آسمان باقی می‌ماند
            while (!isGrounded || rb.linearVelocity.y > 0.05f)
            {
                yield return null;
            }

            // فاز ۳: فرود آرام روی زمین
            GameAudioManager.PlayLand(transform.position);
            if (animator != null) animator.speed = 1.0f;
            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnLandingDust(transform.position, 1.0f);
            }

            float landingInputX = GetHorizontalInput();
            if (Mathf.Abs(landingInputX) > 0.05f)
            {
                // ۱. فرود در حال دویدن: حفظ ممنتوم رو به جلو و انتقال آنی به انیمیشن راه رفتن بدون افت فریم
                isJumping = false;
                if (animator != null) animator.speed = prevAnimSpeed;
                PlayAnimationIfNotPlaying(AnimWalk);
            }
            else
            {
                // ۲. فرود درجا: جذب نرم ضربه فرود روی زانو (حدود ۰.۰۸ ثانیه) با کاهش نرم سرعت، قابل لغو آنی با هر ورودی
                float cushionTimer = 0.09f;
                while (cushionTimer > 0f)
                {
                    cushionTimer -= Time.deltaTime;
                    float smoothVx = Mathf.MoveTowards(rb.linearVelocity.x, 0f, groundDeceleration * 2.5f * Time.deltaTime);
                    rb.linearVelocity = new Vector2(smoothVx, rb.linearVelocity.y);

                    // لغو آنی فرود در صورت دریافت هرگونه کلید حرکت، پرش، دش یا اتک
                    if (Mathf.Abs(GetHorizontalInput()) > 0.05f || WasJumpPressed() || WasLightAttackPressed() || WasHeavyAttackPressed())
                    {
                        break;
                    }
                    yield return null;
                }

                isJumping = false;
                if (animator != null) animator.speed = prevAnimSpeed;
                if (isGrounded && Mathf.Abs(GetHorizontalInput()) <= 0.05f)
                {
                    PlayAnimationIfNotPlaying(AnimIdle);
                }
            }
        }

        private static readonly Coroutine CoroutineRunning = null;
        #endregion

        protected virtual int DashAnimHash => AnimDash;
        protected virtual Color DashShadowColor => new Color(0.18f, 0.22f, 0.32f, 0.88f);
        protected virtual Color DashGhostColor => new Color(0.10f, 0.14f, 0.25f, 0.65f);
        protected virtual float DashDirectionMultiplier => 1f;

        public virtual void CancelDash()
        {
            if (currentActionRoutine != null)
            {
                StopCoroutine(currentActionRoutine);
                currentActionRoutine = null;
            }

            if (ghostTrailRoutine != null)
            {
                StopCoroutine(ghostTrailRoutine);
                ghostTrailRoutine = null;
            }

            isDashing = false;

            if (rb != null)
            {
                rb.gravityScale = playerGravityScale;
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.white;
            }

            if (Combat.CombatEffects.Instance != null && spriteRenderer != null)
            {
                Combat.CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
            }

            var colAdapter = GetComponent<Combat.CharacterColliderAdapter>();
            if (colAdapter != null)
            {
                colAdapter.SetNormal();
            }

            // بازگردانی برخورد با باس پس از خروج از فاز دش
            StartCoroutine(RestoreBossCollisionRoutine());
        }

        #region Dash Routine (دش فانتوم سایه‌ای با افکت تاری، سایه‌های شبح و تیرگی)
        protected virtual IEnumerator PlayerDashRoutine()
        {
            isDashing = true;
            // طبق باگ ۱: دش‌های جولین و رن باید از داخل باس عبور کنند
            Combat.CharacterCollisionManager.SetBossCollisionIgnoredFor(gameObject, true);

            var colAdapter = GetComponent<Combat.CharacterColliderAdapter>();
            if (colAdapter != null)
            {
                colAdapter.SetDash();
            }

            // تشخیص جهت از کلیدهای نگه‌داشته شده در لحظه دش
            float inputX = GetHorizontalInput();
            if (Mathf.Abs(inputX) > 0.05f)
            {
                facingDirection = inputX > 0 ? 1 : -1;
                if (spriteRenderer != null)
                {
                    spriteRenderer.flipX = facingDirection < 0;
                }
            }
            else if (spriteRenderer != null)
            {
                // حفظ جهت نگاه از وضعیت فعلی اسپرایت
                facingDirection = spriteRenderer.flipX ? -1 : 1;
            }

            // پخش کامل انیمیشن دش ۴۹ فریمی
            animator.Play(DashAnimHash, 0, 0f);

            // ذخیره رنگ اصلی و تیره/تار کردن کاراکتر در حین دش به حالت نینجای شبح
            Color originalColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
            Color dashShadowColor = DashShadowColor;
            if (spriteRenderer != null)
            {
                spriteRenderer.color = dashShadowColor;
            }

            float originalGrav = rb.gravityScale;
            rb.gravityScale = 0f;

            // فازبندی دقیق متناسب با dashDuration (۰.۹۶ ثانیه)
            float windupTime = dashDuration * 0.0625f; // فریم ۰ تا ۷ (~0.06s)
            float rushTime = dashDuration * 0.625f;    // فریم ۸ تا ۳۸ (~0.60s)
            float brakeTime = dashDuration * 0.3125f;  // فریم ۳۹ تا ۴۸ (~0.30s)

            float dashDir = facingDirection * DashDirectionMultiplier;

            // فاز ۱: خیزش اولیه نینجا
            rb.linearVelocity = new Vector2(dashDir * 4.0f, 0f);
            yield return new WaitForSeconds(windupTime);

            // فاز ۲: راش فانتوم و پرواز برشی سرعتی همراه با رد سایه‌های شبح
            CombatEffects.Instance.SpawnDustPuff(transform.position, 1.4f);
            GameAudioManager.PlayDash(transform.position);
            rb.linearVelocity = new Vector2(dashDir * dashSpeed, 0f);
            ghostTrailRoutine = StartCoroutine(SpawnDashGhostTrail(rushTime));
            yield return new WaitForSeconds(rushTime);

            if (ghostTrailRoutine != null)
            {
                StopCoroutine(ghostTrailRoutine);
                ghostTrailRoutine = null;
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
                spriteRenderer.color = Color.white;
            }

            if (Combat.CombatEffects.Instance != null && spriteRenderer != null)
            {
                Combat.CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
            }

            rb.gravityScale = originalGrav;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            isDashing = false;
            ghostTrailRoutine = null;
            currentActionRoutine = null;

            if (colAdapter != null)
            {
                colAdapter.SetNormal();
            }

            // بازگردانی امن برخورد پس از عبور کامل از داخل باس
            StartCoroutine(RestoreBossCollisionRoutine());
        }

        private IEnumerator RestoreBossCollisionRoutine()
        {
            var boss = FindFirstObjectByType<HollowHost.AI.BossAI>();
            if (boss == null) yield break;

            var bossCol = boss.GetComponent<Collider2D>();
            var myCol = GetComponent<Collider2D>();
            if (bossCol == null || myCol == null) yield break;

            float timeout = 0.40f;
            while (timeout > 0f && myCol.IsTouching(bossCol))
            {
                timeout -= Time.deltaTime;
                yield return null;
            }

            // اگر به هر دلیلی هنوز درون کولایدر بود، کمی به جلو هدایتش کن تا گیر نکند
            if (myCol.IsTouching(bossCol))
            {
                transform.position += new Vector3(facingDirection * 1.1f, 0f, 0f);
            }

            Combat.CharacterCollisionManager.SetBossCollisionIgnoredFor(gameObject, false);
        }

        protected IEnumerator SpawnDashGhostTrail(float duration)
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

        protected void SpawnSingleShadowGhost()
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

            // رنگ شبح تاریک و فانتوم با هاله اثیری
            Color ghostColor = DashGhostColor;
            gr.color = ghostColor;

            StartCoroutine(FadeAndDestroyGhost(gr, ghost, 0.22f));
        }

        protected IEnumerator FadeAndDestroyGhost(SpriteRenderer gr, GameObject ghost, float fadeDuration)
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

        #region Attack Routines (کمبوی سبک ۳ ضربه‌ای با ریورس تک‌کلیک و حمله سنگین با گام رو به جلو)
        /// <summary>
        /// کمبوی ۳ ضربه‌ای اتک سبک (Ran Attack Combo):
        /// - با مقیاس سرعت انیماتور (animator.speed = 1.6f)، فریم‌های انیمیشن و افکت‌های SwordSlashVFX میلی‌ثانیه به میلی‌ثانیه سینک هستند.
        /// - ضربه ۱: اصابت دقیق در فریم ۱۱ (ثانیه ۰.۲۸۵)
        /// - ضربه ۲: چرخش ۳۶۰ درجه و اصابت دقیق در فریم ۲۴ (ثانیه ۰.۲۶۰)
        /// - ضربه ۳: فرود تیغه رو به پایین در فریم ۳۳ (ثانیه ۰.۱۵۵)
        /// - در تمام طول اتک، کاراکتر کاملاً در جای خود ثابت می‌ماند (LinearVelocity = 0).
        /// </summary>
        private IEnumerator LightAttackComboRoutine()
        {
            isAttacking = true;
            if (queuedComboCount <= 0) queuedComboCount = 1;
            comboQueued = false;
            bufferedAttack = BufferedAttackType.None;
            attackBufferTimer = 0f;

            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            float prevAnimSpeed = animator != null ? animator.speed : 1f;
            if (animator != null) animator.speed = 1.6f;

            // --- HIT 1 (برش اول شمشیر - اصابت دقیق در فریم ۱۱ انیمیشن) ---
            animator.Play(AnimLight, 0, 0f);

            yield return new WaitForSeconds(0.285f);
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            SwordSlashVFX.Spawn(SwordSlashType.Light1, transform.position + new Vector3(facingDirection * 1.0f, 0.95f, 0f), facingDirection, 1.0f);
            GameAudioManager.PlayKatanaLight(transform.position);
            DealAttackDamage(lightDamage1, lightHitboxOffset, lightHitboxSize, "Light Slash 1");
            yield return new WaitForSeconds(0.08f);

            // پنجره کمبو برای ضربه ۲ (در صورت مجاز بودن در کاستومایز شخصی)
            if (maxComboStrikes >= 2 && (queuedComboCount >= 2 || comboQueued || (bufferedAttack == BufferedAttackType.Light && attackBufferTimer > 0f)))
            {
                comboQueued = false;
                bufferedAttack = BufferedAttackType.None;
                attackBufferTimer = 0f;

                // --- HIT 2 (چرخش ۳۶۰ درجه و برش معکوس - اصابت در فریم ۲۴) ---
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

                yield return new WaitForSeconds(0.26f);
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

                SwordSlashVFX.Spawn(SwordSlashType.Light2, transform.position + new Vector3(facingDirection * 1.0f, 0.95f, 0f), facingDirection, 1.0f);
                GameAudioManager.PlayKatanaHeavy(transform.position);
                DealAttackDamage(lightDamage2, lightHitboxOffset, lightHitboxSize, "Light Spin Slash 2");
                yield return new WaitForSeconds(0.08f);

                // پنجره کمبو برای ضربه ۳ (در صورت مجاز بودن در کاستومایز شخصی)
                if (maxComboStrikes >= 3 && (queuedComboCount >= 3 || comboQueued || (bufferedAttack == BufferedAttackType.Light && attackBufferTimer > 0f)))
                {
                    comboQueued = false;
                    bufferedAttack = BufferedAttackType.None;
                    attackBufferTimer = 0f;

                    // --- HIT 3 (فینیشر سوم شمشیر - لحظه فرود تیغه در فریم ۳۳) ---
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

                    yield return new WaitForSeconds(0.155f);
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

                    SwordSlashVFX.Spawn(SwordSlashType.Light3, transform.position + new Vector3(facingDirection * 1.10f, 0.92f, 0f), facingDirection, 1.05f);
                    GameAudioManager.PlayKatanaLight(transform.position);
                    CombatEffects.Instance.SpawnDustPuff(transform.position + new Vector3(facingDirection * 0.8f, 0f, 0f), 1.2f);
                    DealAttackDamage(lightDamage3, lightHitboxOffset * 1.15f, lightHitboxSize * 1.2f, "Light Finisher 3");

                    // ریکاوری با امکان دش کنسل
                    float rec3 = 0f;
                    while (rec3 < 0.25f)
                    {
                        rec3 += Time.deltaTime;
                        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                        if (allowDash && WasDashPressed()) break;
                        yield return null;
                    }
                }
            }
            else
            {
                // تک‌کلیک: پخش انیمیشن غلاف شمشیر با سرعت طبیعی
                if (animator != null) animator.speed = 1.0f;
                animator.Play(AnimAttackLight1Return, 0, 0f);
                float returnElapsed = 0f;
                float returnDuration = 0.50f;

                while (returnElapsed < returnDuration)
                {
                    returnElapsed += Time.deltaTime;
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                    if (returnElapsed > 0.12f && (Mathf.Abs(GetHorizontalInput()) > 0.1f || WasJumpPressed() || WasDashPressed()))
                    {
                        break;
                    }
                    yield return null;
                }
            }

            queuedComboCount = 0;
            comboQueued = false;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (animator != null)
            {
                animator.speed = prevAnimSpeed;
                animator.Play(AnimIdle, 0, 0f);
            }
            isAttacking = false;
            currentActionRoutine = null;

            if (ejectBufferTimer > 0f && !isStandingUp && !isDashing && isPossessed)
            {
                ejectBufferTimer = 0f;
                if (PossessionManager.Instance != null)
                {
                    PossessionManager.Instance.EjectSoulFromHost();
                }
            }
        }

        /// <summary>
        /// حمله سنگین کاتانا (Ran Heavy Cleave):
        /// - انیمیشن با سرعت ۱.۶۵x پخش شده و ضربه دقیقا در فریم ۲۰ (ثانیه ۰.۵۰) به زمین می‌خورد.
        /// - کاراکتر کاملاً در جای خود ثابت می‌ماند (بدون لانژ رو به جلو).
        /// - لرزش دوربین، افکت موج برشی بزرگ و ریکاوری با قابلیت Dash-Cancel
        /// </summary>
        private IEnumerator HeavyAttackRoutine()
        {
            isAttacking = true;
            bufferedAttack = BufferedAttackType.None;
            attackBufferTimer = 0f;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            float prevAnimSpeed = animator != null ? animator.speed : 1f;
            if (animator != null) animator.speed = 1.65f;

            animator.Play(AnimHeavy, 0, 0f);

            // فاز ۱: بالا بردن پرقدرت کاتانا (۰.۵۰ ثانیه همگام با فریم ۲۰ انیمیشن در سرعت ۱.۶۵)
            yield return new WaitForSeconds(0.50f);
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // فاز ۲: اصابت سهمگین شمشیر سنگین دقیقا در لحظه برخورد تیغه با هوا/زمین
            SwordSlashVFX.Spawn(SwordSlashType.Heavy, transform.position + new Vector3(facingDirection * 1.50f, 0.92f, 0f), facingDirection, 1.45f);
            GameAudioManager.PlayKatanaHeavy(transform.position);
            CombatEffects.Instance.SpawnDustPuff(transform.position + new Vector3(facingDirection * 1.1f, 0f, 0f), 1.5f);
            DealAttackDamage(heavyDamage, heavyHitboxOffset, heavyHitboxSize, "HEAVY KATANA CLEAVE");
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(0.14f, 0.09f);
            }

            // فاز ۳: ریکاوری با قابلیت Dash-Cancel
            float recHeavy = 0f;
            while (recHeavy < 0.28f)
            {
                recHeavy += Time.deltaTime;
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                if (allowDash && WasDashPressed()) break;
                yield return null;
            }

            if (animator != null)
            {
                animator.speed = prevAnimSpeed;
                animator.Play(AnimIdle, 0, 0f);
            }
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            isAttacking = false;
        }

        protected virtual void DealAttackDamage(float damage, Vector2 offset, Vector2 size, string attackName)
        {
            Vector2 center = (Vector2)transform.position + new Vector2(offset.x * facingDirection, offset.y);
            Collider2D[] hits = Physics2D.OverlapBoxAll(center, size, 0f, attackTargetLayers);
            HashSet<GameObject> hitRoots = new HashSet<GameObject>();

            foreach (var hit in hits)
            {
                if (hit == null || hit.gameObject == gameObject || hit.isTrigger) continue;
                if (hit.transform.root == transform.root || hit.transform.IsChildOf(transform)) continue;

                string nameLower = hit.gameObject.name.ToLower();

                // Ignore ground, platforms, etc.
                if (hit.gameObject.tag == "Ground" || hit.gameObject.layer == LayerMask.NameToLayer("Ground") ||
                    nameLower.Contains("ground") || nameLower.Contains("square") || nameLower.Contains("tilemap") || nameLower.Contains("platform"))
                {
                    continue;
                }

                // Ignore player self / soul
                if (hit.gameObject.tag == "Player" || nameLower.Contains("soul"))
                {
                    continue;
                }

                GameObject rootObj = hit.transform.root.gameObject;
                if (hitRoots.Contains(rootObj)) continue;

                // Ignore knocked-down / surrendered characters (completely invulnerable)
                if (Combat.CharacterCollisionManager.IsKnockedDown(hit.gameObject))
                {
                    continue;
                }

                hitRoots.Add(rootObj);

                Debug.Log($"[{hostName}] {attackName} hit: {hit.name} for {damage} damage!");

                var aiBoss = hit.GetComponentInParent<HollowHost.AI.BossAI>() ?? hit.GetComponent<HollowHost.AI.BossAI>();
                var aiNeedle = hit.GetComponentInParent<NeedleAI>();
                var aiGiant = hit.GetComponentInParent<GiantAI>();
                var aiChime = hit.GetComponentInParent<ChimeAI>();
                var otherHost = hit.GetComponentInParent<HostController>();

                if (aiBoss != null)
                {
                    float recoilDist = attackName.Contains("GIANT") ? 2.2f : (attackName.Contains("HEAVY") ? 1.6f : 0.8f);
                    float duration = attackName.Contains("GIANT") ? 0.30f : 0.18f;
                    float dirX = Mathf.Sign(aiBoss.transform.position.x - transform.position.x);
                    if (dirX == 0) dirX = facingDirection;
                    aiBoss.ApplyKnockback(recoilDist, dirX, duration);
                    aiBoss.TakeDamage(damage);
                }
                else if (aiNeedle != null) aiNeedle.TakeDamage(damage);
                else if (aiGiant != null) aiGiant.TakeDamage(damage);
                else if (aiChime != null) aiChime.TakeDamage(damage);
                else if (otherHost != null && otherHost != this) otherHost.TakeDamage(damage);
                else hit.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);

                // Game Juice on valid hit: HitStop and Impact Sparks
                CombatEffects.Instance.SpawnImpactSparks(hit.bounds.center, attackName.Contains("HEAVY") ? 8 : 5);
                CombatEffects.Instance.TriggerHitStop(attackName.Contains("HEAVY") ? 0.08f : 0.045f);
            }
        }

        public virtual void TakeDamage(float damage)
        {
            // Knocked-down characters are invulnerable - no damage, no red flash.
            // Also only handle damage here when currently possessed by player (AI handles enemy damage).
            if (HollowHost.UI.PauseMenuController.IsPaused || HollowHost.UI.VideoCutsceneManager.IsCutsceneActive || isKnockedDown || !isPossessed) return;

            currentHealth = Mathf.Max(0f, currentHealth - damage);
            SyncAIHealth();
            Debug.Log($"[{hostName}] Took {damage} damage! Remaining HP: {currentHealth}/{maxHealth}");

            if (UI.PlayerHUD.Instance != null)
            {
                UI.PlayerHUD.Instance.OnHostDamaged(currentHealth, maxHealth);
            }

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            if (spriteRenderer != null)
            {
                CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, new Color(1f, 0.12f, 0.12f, 1f), 0.22f);
            }
            CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 0.9f, 6);
            CombatEffects.Instance.TriggerHitStop(0.06f);
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(0.12f, 0.08f);
            }

            if (currentHealth <= 0f)
            {
                HandlePlayerHostDefeated();
            }
        }

        /// <summary>
        /// مرگ فوری هاست (مثلاً برخورد با تله تبر یا ضربه مرگبار)
        /// </summary>
        public virtual void KillInstant()
        {
            if (isKnockedDown) return;

            currentHealth = 0f;
            SyncAIHealth();

            if (UI.PlayerHUD.Instance != null)
            {
                UI.PlayerHUD.Instance.OnHostDamaged(0f, maxHealth);
            }

            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, new Color(1f, 0.12f, 0.12f, 1f), 0.25f);
            }
            CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 0.9f, 8);
            CombatEffects.Instance.TriggerHitStop(0.08f);

            HandlePlayerHostDefeated();
        }

        protected virtual void HandlePlayerHostDefeated()
        {
            currentHealth = 0f;
            if (rb != null) rb.linearVelocity = Vector2.zero;

            if (isPossessed)
            {
                // وقتی پلیر داخل هاست می‌میرد: صفحه سیاه می‌شود برای ۱ ثانیه و بازی از چک‌پوینت آخر لود می‌شود
                if (Save.SaveManager.Instance != null)
                {
                    Save.SaveManager.Instance.TriggerPlayerDeathAndRespawn(this);
                }
                else if (Soul.PossessionManager.Instance != null && Soul.PossessionManager.Instance.CurrentHost == this)
                {
                    Soul.PossessionManager.Instance.EjectSoulFromHost();
                }
            }
            else
            {
                ForceKnockDownInstant();
            }
        }

        public virtual void DrainSkill(float duration)
        {
            skillDrainTimer = Mathf.Max(skillDrainTimer, duration);
            if (isPossessed && UI.PlayerHUD.Instance != null)
            {
                UI.PlayerHUD.Instance.DrainAbilities(duration);
            }
        }

        #endregion

        protected virtual void CheckGround()
        {
            Vector2 checkOrigin = (groundCheckPoint != null)
                ? (Vector2)groundCheckPoint.position
                : (Vector2)transform.position + Vector2.up * 0.15f;

            RaycastHit2D[] hits = Physics2D.RaycastAll(checkOrigin, Vector2.down, groundCheckRadius + 0.15f, groundLayers);
            isGrounded = false;
            foreach (var hit in hits)
            {
                if (hit.collider != null && hit.collider.gameObject != gameObject && !hit.collider.isTrigger)
                {
                    isGrounded = true;
                    break;
                }
            }
        }
        #endregion

        #region Possession Transition Handlers
        public virtual void OnPossessedByPlayer()
        {
            isPossessed = true;
            isKnockedDown = false;
            isJumping = false;
            isDashing = false;
            isAttacking = false;
            SetHighlight(false);
            gameObject.tag = "Player";

            // Check if this host is possessed for the first time or re-entering with saved health
            bool isFirstPossession = !hasEverBeenPossessed;
            if (isFirstPossession || currentHealth <= 0f)
            {
                if (inspectorConfiguredMaxHealth > 0f) maxHealth = inspectorConfiguredMaxHealth;
                else if (maxHealth <= 0f) maxHealth = 300f;
                currentHealth = maxHealth;
                hasEverBeenPossessed = true;
                isFirstPossession = true;
            }
            else
            {
                if (inspectorConfiguredMaxHealth > 0f) maxHealth = inspectorConfiguredMaxHealth;
                currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
            }

            SyncAIHealth();

            if (UI.PlayerHUD.Instance != null)
            {
                UI.PlayerHUD.Instance.SetHost(hostName, currentHealth, maxHealth, isFirstPossession);
                UI.PlayerHUD.Instance.WeaponAbilityCooldown = heavyAbilityCooldown;
            }

            if (needleAI != null)
            {
                needleAI.enabled = false;
            }

            // Immediately destroy any enemy overhead health bar for this host
            UI.EnemyHealthBar.DestroyOrHideBarFor(transform);

            // Restore physics with gravity for 2D platformer controls
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.simulated = true;
            rb.gravityScale = playerGravityScale;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 25;
                spriteRenderer.color = Color.white;
                if (Combat.CombatEffects.Instance != null)
                {
                    Combat.CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }

            // Re-apply collision ignoring after physics state change
            Combat.CharacterCollisionManager.RefreshIgnoreFor(gameObject);

            // Trigger cinematic Stand-Up routine (reversing knockdown animation while camera stays close)
            StartCoroutine(StandUpRoutine());
            Debug.Log($"[HostController] Player took control of host: {hostName}! Beginning reverse knockdown stand-up.");
        }

        /// <summary>
        /// Instantly initializes control of the host without running the stand-up animation (used for Checkpoint Load).
        /// </summary>
        public virtual void InitializePossessedInstant(float savedHp = -1f, float savedMaxHp = -1f)
        {
            StopAllCoroutines();
            isPossessed = true;
            isKnockedDown = false;
            isStandingUp = false;
            isJumping = false;
            isDashing = false;
            isAttacking = false;
            allowJump = true;
            SetHighlight(false);
            gameObject.tag = "Player";

            hasEverBeenPossessed = true;

            if (savedMaxHp > 0f) maxHealth = savedMaxHp;
            else if (maxHealth <= 0f) maxHealth = 300f;

            if (savedHp > 0f) currentHealth = Mathf.Min(savedHp, maxHealth);
            else currentHealth = maxHealth;

            SyncAIHealth();

            if (UI.PlayerHUD.Instance != null)
            {
                UI.PlayerHUD.Instance.SetHost(hostName, currentHealth, maxHealth, isFirstPossession: false);
                UI.PlayerHUD.Instance.WeaponAbilityCooldown = heavyAbilityCooldown;
            }

            if (needleAI != null) needleAI.enabled = false;

            // Immediately destroy any enemy overhead health bar for this host
            UI.EnemyHealthBar.DestroyOrHideBarFor(transform);

            if (rb != null)
            {
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.simulated = true;
                rb.gravityScale = playerGravityScale;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                rb.linearVelocity = Vector2.zero;
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 25;
                spriteRenderer.color = Color.white;
                if (Combat.CombatEffects.Instance != null)
                {
                    Combat.CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }

            if (animator != null)
            {
                animator.updateMode = AnimatorUpdateMode.Normal;
                animator.Play(AnimIdle, 0, 0f);
            }

            Time.timeScale = 1.0f;
            Combat.CharacterCollisionManager.RefreshIgnoreFor(gameObject);
        }

        protected virtual IEnumerator StandUpRoutine()
        {
            isStandingUp = true;
            rb.linearVelocity = Vector2.zero;

            // Play reverse knockdown animation (Ran_StandUp: 49 frames at 35 fps = ~1.25s)
            animator.Play(AnimStandUp, 0, 0f);

            yield return new WaitForSeconds(1.25f);

            // Fully stood up! Transition into Idle
            animator.Play(AnimIdle, 0, 0f);
            isStandingUp = false;

            // Camera smoothly and gradually zooms out now that Ran is on his feet!
            if (CameraFollow.Instance != null)
            {
                float targetZoom = PossessionManager.Instance != null ? PossessionManager.Instance.HostNormalZoom : 5.0f;
                CameraFollow.Instance.SetZoom(targetZoom, 1.5f);
            }

            Debug.Log($"[HostController] {hostName} has fully stood up! Controls unlocked and camera smoothly zooming out.");
        }

        public virtual void OnEjectedByPlayer()
        {
            StopAllCoroutines();
            isPossessed = false;
            isJumping = false;
            isDashing = false;
            isAttacking = false;
            isStandingUp = false;
            isKnockedDown = true;
            gameObject.tag = "Untagged";
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = playerGravityScale;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
            currentKnockdownOrder = GetNextKnockedDownSortingOrder();
            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = currentKnockdownOrder;
                spriteRenderer.color = Color.white;
                if (Combat.CombatEffects.Instance != null)
                {
                    Combat.CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }

            if (needleAI != null)
            {
                needleAI.StopAllCoroutines();
                needleAI.enabled = false;
                needleAI.KnockDownDirectRest();
            }

            StartCoroutine(KnockedDownCollapseRoutine());
            Debug.Log($"[HostController] Soul ejected. Host {hostName} playing knockdown collapse animation.");
        }

        public virtual void SyncHealthFromAI()
        {
            // عمداً دستکاری نمی‌شود: سلامت هاست (Host Stats) از تنظیمات اینسپکتور خوانده می‌شود
            // و کاملاً مستقل و مجزا از هوش مصنوعی دشمن (Enemy AI Stats) می‌باشد.
        }

        public virtual void SetHealthDirect(float hp, float maxHp = -1f)
        {
            if (inspectorConfiguredMaxHealth > 0f)
            {
                maxHealth = inspectorConfiguredMaxHealth;
            }
            else if (maxHp > 0f)
            {
                maxHealth = maxHp;
            }
            else if (maxHealth <= 0f)
            {
                maxHealth = 300f;
            }

            currentHealth = Mathf.Clamp(hp, 0f, maxHealth);
        }

        public virtual void SyncAIHealth()
        {
            // عمداً خالی است: تغییر سلامت هاست نباید سلامت انمی را تغییر دهد.
        }

        public virtual void RestoreHealth(float hp)
        {
            currentHealth = Mathf.Clamp(hp, 0f, maxHealth);
        }

        public virtual void ForceKnockDownInstant()
        {
            ForceKnockDownRestDirect();
        }

        public virtual void ForceKnockDownRestDirect()
        {
            StopAllCoroutines();
            isPossessed = false;
            isJumping = false;
            isDashing = false;
            isAttacking = false;
            isStandingUp = false;
            isKnockedDown = true;
            gameObject.tag = "Untagged";
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = playerGravityScale;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
            }
            currentKnockdownOrder = GetNextKnockedDownSortingOrder();
            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = currentKnockdownOrder;
                spriteRenderer.color = Color.white;
                if (Combat.CombatEffects.Instance != null)
                {
                    Combat.CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }

            if (needleAI != null && needleAI.CurrentState != NeedleState.KnockedDown)
            {
                needleAI.KnockDownDirectRest();
            }
            SetKnockedDownRestVisual();
            SetHighlight(false);
            Combat.CharacterCollisionManager.RefreshIgnoreFor(gameObject);
        }

        public virtual void ResetToAliveState(float hp, float maxHp)
        {
            StopAllCoroutines();
            isPossessed = false;
            isJumping = false;
            isDashing = false;
            isAttacking = false;
            isStandingUp = false;
            isKnockedDown = false;
            gameObject.tag = "Enemy";

            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = playerGravityScale;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 20;
                spriteRenderer.color = Color.white;
                if (Combat.CombatEffects.Instance != null)
                {
                    Combat.CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }

            if (currentHealth <= 0f)
            {
                currentHealth = maxHealth;
            }
            SetHighlight(false);

            if (needleAI != null)
            {
                needleAI.ResetToAliveState(hp, maxHp);
            }
            else
            {
                PlayAnimationIfNotPlaying(AnimIdle);
            }

            Combat.CharacterCollisionManager.RefreshIgnoreFor(gameObject);
        }

        public virtual void ForceKnockDownState()
        {
            ForceKnockDownInstant();
        }

        protected virtual IEnumerator KnockedDownCollapseRoutine()
        {
            isKnockedDown = true;
            if (spriteRenderer != null) spriteRenderer.sortingOrder = currentKnockdownOrder;
            AnimatorUpdateMode prevUpdateMode = animator != null ? animator.updateMode : AnimatorUpdateMode.Normal;
            if (animator != null)
            {
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.Play(AnimKnockedDown, 0, 0f);
            }

            float duration = 1.35f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            SetKnockedDownRestVisual();
            if (animator != null)
            {
                animator.updateMode = prevUpdateMode;
            }

            if (needleAI != null)
            {
                needleAI.StopAllCoroutines();
                needleAI.enabled = false;
            }
        }

        public virtual void SetKnockedDown(bool knocked)
        {
            isKnockedDown = knocked;
            if (isKnockedDown)
            {
                currentKnockdownOrder = GetNextKnockedDownSortingOrder();
                if (spriteRenderer != null)
                {
                    spriteRenderer.sortingOrder = currentKnockdownOrder;
                    spriteRenderer.color = Color.white;
                    if (Combat.CombatEffects.Instance != null)
                    {
                        Combat.CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                    }
                }

                if (needleAI != null)
                {
                    needleAI.KnockDown();
                }
                else
                {
                    SetKnockedDownRestVisual();
                }
                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = playerGravityScale;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
                Combat.CharacterCollisionManager.RefreshIgnoreFor(gameObject);
            }
        }

        protected virtual void SetKnockedDownRestVisual()
        {
            if (spriteRenderer != null) spriteRenderer.sortingOrder = currentKnockdownOrder;
            if (animator != null)
            {
                animator.ResetTrigger("KnockDown");
                animator.Play(AnimKnockedDownRest, 0, 1.0f);
                animator.Update(0f);
            }
        }
        #endregion

        #region Ethereal Aura & Soul Rune Visual Highlight
        protected virtual void SetupHighlightVisual()
        {
            if (highlightVisual == null)
            {
                Transform existing = transform.Find("HighlightAura");
                if (existing != null)
                {
                    highlightVisual = existing.gameObject;
                    runeSpriteRenderer = existing.Find("SoulRuneRing")?.GetComponent<SpriteRenderer>();
                    promptSpriteRenderer = existing.Find("KeyPrompt")?.GetComponent<SpriteRenderer>();
                }
                else
                {
                    GameObject container = new GameObject("HighlightAura");
                    container.transform.SetParent(transform);
                    container.transform.localPosition = Vector3.zero;

                    // 1. Ground Soul Rune Ring (Stationary, flat on ground, no rotation)
                    GameObject runeObj = new GameObject("SoulRuneRing");
                    runeObj.transform.SetParent(container.transform);
                    runeObj.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                    runeObj.transform.localScale = runeScale;

                    SpriteRenderer rSr = runeObj.AddComponent<SpriteRenderer>();
                    int bodyOrder = spriteRenderer != null ? spriteRenderer.sortingOrder : 5;
                    rSr.sortingOrder = Mathf.Max(1, bodyOrder - 2);
                    rSr.color = new Color(0.45f, 0.88f, 1.0f, 0.75f);

                    Sprite runeSprite = Resources.Load<Sprite>("Sprites/HostSelectRune") ??
                                        Resources.Load<Sprite>("Sprites/SoulPossessRune");
#if UNITY_EDITOR
                    if (runeSprite == null)
                    {
                        runeSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/HostSelectRune.png") ??
                                     UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/SoulPossessRune.png");
                    }
#endif
                    if (runeSprite != null) rSr.sprite = runeSprite;

                    // 2. Floating Mystic [E] Key Prompt (نشان اثیری تسخیر بالای سر)
                    GameObject promptObj = new GameObject("KeyPrompt");
                    promptObj.transform.SetParent(container.transform);
                    promptObj.transform.localPosition = new Vector3(0f, promptYOffset, 0f);
                    promptObj.transform.localScale = new Vector3(0.32f, 0.32f, 1f);

                    SpriteRenderer pSr = promptObj.AddComponent<SpriteRenderer>();
                    pSr.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 5) + 10;
                    pSr.color = Color.white;

                    Sprite promptSprite = Resources.Load<Sprite>("Sprites/KeyPromptE");
#if UNITY_EDITOR
                    if (promptSprite == null)
                    {
                        promptSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/KeyPromptE.png");
                    }
#endif
                    if (promptSprite != null) pSr.sprite = promptSprite;

                    highlightVisual = container;
                    runeSpriteRenderer = rSr;
                    promptSpriteRenderer = pSr;
                }
            }

            if (promptSpriteRenderer != null)
            {
                int bodyOrder = spriteRenderer != null ? spriteRenderer.sortingOrder : 5;
                promptSpriteRenderer.sortingOrder = bodyOrder + 10;
                promptSpriteRenderer.transform.localScale = new Vector3(0.32f, 0.32f, 1f);
                promptSpriteRenderer.transform.localPosition = new Vector3(0f, promptYOffset, 0f);
                Sprite promptSprite = Resources.Load<Sprite>("Sprites/KeyPromptE");
#if UNITY_EDITOR
                if (promptSprite == null)
                {
                    promptSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/KeyPromptE.png");
                }
#endif
                if (promptSprite != null) promptSpriteRenderer.sprite = promptSprite;
            }

            if (runeSpriteRenderer != null)
            {
                int bodyOrder = spriteRenderer != null ? spriteRenderer.sortingOrder : 5;
                runeSpriteRenderer.sortingOrder = Mathf.Max(1, bodyOrder - 2);
                runeSpriteRenderer.transform.localScale = runeScale;
                Sprite runeSprite = Resources.Load<Sprite>("Sprites/HostSelectRune") ??
                                    Resources.Load<Sprite>("Sprites/SoulPossessRune");
#if UNITY_EDITOR
                if (runeSprite == null)
                {
                    runeSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/HostSelectRune.png") ??
                                 UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/SoulPossessRune.png");
                }
#endif
                if (runeSprite != null) runeSpriteRenderer.sprite = runeSprite;
            }

            if (highlightVisual != null)
            {
                highlightVisual.SetActive(false);
            }
        }

        public virtual void SetHighlight(bool active)
        {
            if (highlightVisual != null)
            {
                if (active)
                {
                    // الزام قطعی: فقط زمانی که بازیکن در فرم روح باشد نشان تسخیر [E] بالای سر ناک‌شده‌ها ظاهر می‌شود!
                    if (Soul.PossessionManager.Instance != null && !Soul.PossessionManager.Instance.IsSoulForm)
                    {
                        highlightVisual.SetActive(false);
                        return;
                    }

                    int bodyOrder = spriteRenderer != null ? spriteRenderer.sortingOrder : 5;
                    if (runeSpriteRenderer != null)
                    {
                        runeSpriteRenderer.sortingOrder = Mathf.Max(1, bodyOrder - 2);
                    }
                    if (promptSpriteRenderer != null)
                    {
                        promptSpriteRenderer.sortingOrder = bodyOrder + 10;
                    }
                }
                highlightVisual.SetActive(active);
            }
        }

        protected virtual void UpdateHighlightVisual()
        {
            if (highlightVisual != null && highlightVisual.activeSelf)
            {
                // خاموش‌سازی فوری نشان در صورتی که پلیر درون هاست باشد و در فرم روح نباشد
                if (Soul.PossessionManager.Instance != null && !Soul.PossessionManager.Instance.IsSoulForm)
                {
                    highlightVisual.SetActive(false);
                    return;
                }

                int bodyOrder = spriteRenderer != null ? spriteRenderer.sortingOrder : 5;

                // Stationary ground rune: ALWAYS below character body (bodyOrder - 2) and above floor (min 1)
                if (runeSpriteRenderer != null)
                {
                    runeSpriteRenderer.sortingOrder = Mathf.Max(1, bodyOrder - 2);
                    float alpha = 0.55f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed));
                    Color c = new Color(0.45f, 0.88f, 1.0f, alpha);
                    runeSpriteRenderer.color = c;
                }

                // نشان اثیری کلید [E]: شناوری نرم، تنفس ابعادی و درخشش نئونی (همیشه بالای سر و جلوی بدن)
                if (promptSpriteRenderer != null)
                {
                    promptSpriteRenderer.sortingOrder = bodyOrder + 10;
                    float yOffset = promptYOffset + Mathf.Sin(Time.unscaledTime * 3.0f) * 0.08f;
                    promptSpriteRenderer.transform.localPosition = new Vector3(0f, yOffset, 0f);

                    float scaleBreath = 0.32f + Mathf.Sin(Time.unscaledTime * 2.8f) * 0.015f;
                    promptSpriteRenderer.transform.localScale = new Vector3(scaleBreath, scaleBreath, 1f);

                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f);
                    promptSpriteRenderer.color = Color.Lerp(new Color(0.9f, 0.98f, 1.0f, 0.95f), Color.white, pulse);
                }
            }
        }
        #endregion

        #region Input Helpers
        protected float GetHorizontalInput()
        {
            float horizontal = 0f;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) horizontal -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) horizontal += 1f;
            }
#else
            horizontal = Input.GetAxisRaw("Horizontal");
#endif
            return horizontal;
        }

        protected bool WasJumpPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.wKey.wasPressedThisFrame || Keyboard.current.upArrowKey.wasPressedThisFrame)) return true;
            return false;
#else
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
#endif
        }

        protected bool WasLightAttackPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            return false;
#else
            return Input.GetMouseButtonDown(0);
#endif
        }

        protected bool WasHeavyAttackPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) return true;
            if (Keyboard.current != null && Keyboard.current.uKey.wasPressedThisFrame) return true;
            return false;
#else
            return Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.U);
#endif
        }

        protected bool WasDashPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.leftShiftKey.wasPressedThisFrame ||
                    Keyboard.current.rightShiftKey.wasPressedThisFrame ||
                    Keyboard.current.leftCtrlKey.wasPressedThisFrame ||
                    Keyboard.current.rightCtrlKey.wasPressedThisFrame ||
                    Keyboard.current.kKey.wasPressedThisFrame)
                {
                    return true;
                }
            }
            return false;
#else
            return Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift) ||
                   Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl) ||
                   Input.GetKeyDown(KeyCode.K);
#endif
        }

        protected bool WasEjectPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
            return false;
#else
            return Input.GetKeyDown(KeyCode.E);
#endif
        }
        #endregion

        protected virtual void OnDrawGizmosSelected()
        {
            // If an Enemy AI component is present, it handles its own specialized Gizmos
            if (GetComponent<NeedleAI>() != null || GetComponent<GiantAI>() != null || GetComponent<ChimeAI>() != null || GetComponent<BossAI>() != null)
            {
                return;
            }

            // 1. Hurtbox (محدوده دریافت ضربه / کالبد فیزیکی کاراکتر)
            Collider2D bodyCol = GetComponent<Collider2D>();
            if (bodyCol != null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.85f); // سبز فسفری
                Gizmos.DrawWireCube(bodyCol.bounds.center, bodyCol.bounds.size);
            }

            // 2. Light Attack Hitbox (Cyan) - ضربه سبک شمشیر
            Gizmos.color = Color.cyan;
            Vector2 lightCenter = (Vector2)transform.position + new Vector2(lightHitboxOffset.x * facingDirection, lightHitboxOffset.y);
            Gizmos.DrawWireCube(lightCenter, lightHitboxSize);

            // 3. Heavy Katana Hitbox (Magenta / Violet) - ضربه خیزش سنگین
            Gizmos.color = new Color(1f, 0.15f, 0.85f, 0.9f);
            Vector2 heavyCenter = (Vector2)transform.position + new Vector2(heavyHitboxOffset.x * facingDirection, heavyHitboxOffset.y);
            Gizmos.DrawWireCube(heavyCenter, heavyHitboxSize);
        }
    }
}

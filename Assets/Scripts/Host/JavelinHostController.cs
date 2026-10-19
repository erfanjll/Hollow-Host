using System.Collections;
using UnityEngine;
using HollowHost.AI;
using HollowHost.CameraSystem;
using HollowHost.Combat;
using HollowHost.Soul;
using HollowHost.Audio;

namespace HollowHost.Host
{
    /// <summary>
    /// Specialized HostController for Javelin (The Pierce / Spear Master).
    /// Features:
    /// - High agility, fluid movement, jump, and agile phantom dash.
    /// - Reverse-knockdown StandUp upon possession, and knockdown collapse on ejection.
    /// - Melee Spear Thrust (Light Attack / Left Click):
    ///     * Rapid forward lunging thrust with anime slash VFX and high penetration.
    /// - Straight Spear Throw (Heavy Attack / Right Click):
    ///     * Alternates between Spear Type A and Spear Type B.
    ///     * Fires horizontal projectile with zero arc, damage flash, and spark VFX.
    /// </summary>
    public class JavelinHostController : HostController
    {
        [Header("Javelin References & Prefabs")]
        [SerializeField] private ChimeAI chimeAI;
        [SerializeField] private GameObject spearPrefabTypeA;
        [SerializeField] private GameObject spearPrefabTypeB;

        [Header("کاستومایز شخصی هاست (Host Customization)")]

        [Tooltip("میزان دمیج پرتاب تیغه سبک / معمولی ژاولین با کلیک چپ")]
        [SerializeField] private float throwDamage = 26f;

        [Tooltip("سرعت پرواز و شلیک پرتابه تیغه در هوا")]
        [SerializeField] private float throwSpearSpeed = 16f;

        [Tooltip("میزان دمیج انفجار مهیب تیغه بمبی سنگین با کلیک راست")]
        [SerializeField] private float bombSpearDamage = 36f;

        [Tooltip("شعاع انفجار محیطی و تخریب تیغه بمبی سنگین")]
        [SerializeField] private float bombRadius = 2.6f;

        [Tooltip("سرعت حرکت و مانور فرار در جهش سریع ژاولین")]
        [SerializeField] private float javelinDashSpeed = 14.0f;

        [Tooltip("مدت زمان مانور جهش و فرار ژاولین بر حسب ثانیه")]
        [SerializeField] private float javelinDashDuration = 0.96f;

        [Tooltip("مجوز استفاده از ابیلیتی سنگین پرتاب تیغه بمبی با کلیک راست")]
        [SerializeField] private bool javelinAllowHeavyAbility = true;

        [Tooltip("زمان خنک‌شدن و شارژ مجدد ابیلیتی سنگین تیغه بمبی به ثانیه")]
        [SerializeField] private float javelinHeavyAbilityCooldown = 4.0f;

        [Tooltip("قدرت پرش عمودی ژاولین به سمت بالا با کلید اسپیس")]
        [SerializeField] private float javelinJumpForce = 11.5f;

        [Tooltip("سرعت خیزش و پرواز افقی ژاولین رو به جلو در حین پرش در هوا")]
        [SerializeField] private float javelinJumpForwardSpeed = 4.6f;

        [Header("Attack Animation Timing & Customization")]
        [Tooltip("Time in seconds from the start of the attack animation when Javelin's hand opens and the blade is thrown. (Frame 11-12 at 26 fps = 0.42s)")]
        [SerializeField] private float attackReleaseTime = 0.42f;

        [Tooltip("Total duration of the attack animation before naturally returning to idle. Full clip is 1.846s.")]
        [SerializeField] private float attackTotalDuration = 1.84f;

        [Tooltip("Minimum time after releasing the blade before the player can cancel recovery with Dash or Movement.")]
        [SerializeField] private float attackRecoveryCancelDelay = 0.30f;

        [Tooltip("Playback speed multiplier for the attack animation. (1.538 = plays full 1.846s clip in exactly 1.20s)")]
        [SerializeField] private float attackAnimSpeed = 1.538f;

        // کولایدرها و نقاط اسپان از تنظیمات انمی (ChimeAI) همگام‌سازی می‌شوند و در اینسپکتور هاست مخفی هستند
        [HideInInspector] [SerializeField] private Vector3 spearSpawnOffset = new Vector3(0.95f, 0.95f, 0f);
        [HideInInspector] [SerializeField] private Vector2 thrustHitboxOffset = new Vector2(1.35f, 1.15f);
        [HideInInspector] [SerializeField] private Vector2 thrustHitboxSize = new Vector2(1.90f, 1.10f);

        public Vector3 SpearSpawnOffset { get => spearSpawnOffset; set => spearSpawnOffset = value; }
        public Vector2 ThrustHitboxOffset { get => thrustHitboxOffset; set => thrustHitboxOffset = value; }
        public Vector2 ThrustHitboxSize { get => thrustHitboxSize; set => thrustHitboxSize = value; }
        public float AttackReleaseTime { get => attackReleaseTime; set => attackReleaseTime = Mathf.Max(0.05f, value); }
        public float AttackTotalDuration { get => attackTotalDuration; set => attackTotalDuration = Mathf.Max(attackReleaseTime, value); }
        public float AttackRecoveryCancelDelay { get => attackRecoveryCancelDelay; set => attackRecoveryCancelDelay = Mathf.Max(0f, value); }
        public float AttackAnimSpeed { get => attackAnimSpeed; set => attackAnimSpeed = Mathf.Max(0.1f, value); }

        // Javelin Animation State Hashes
        private static readonly int AnimJavelinIdle = Animator.StringToHash("Idle");
        private static readonly int AnimJavelinWalk = Animator.StringToHash("Walk");
        private static readonly int AnimJavelinAttack = Animator.StringToHash("Attack");
        private static readonly int AnimJavelinDash = Animator.StringToHash("Dash");
        private static readonly int AnimJavelinJump = Animator.StringToHash("Jump");
        private static readonly int AnimJavelinKnockedDown = Animator.StringToHash("KnockedDown");
        private static readonly int AnimJavelinKnockedDownRest = Animator.StringToHash("KnockedDown_Rest");
        private static readonly int AnimJavelinStandUp = Animator.StringToHash("StandUp");

        // Animator Parameters
        private static readonly int ParamIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int ParamState = Animator.StringToHash("State");

        protected override int DashAnimHash => AnimJavelinDash;
        protected override Color DashShadowColor => new Color(0.12f, 0.14f, 0.22f, 0.90f);
        protected override Color DashGhostColor => new Color(0.10f, 0.14f, 0.25f, 0.65f);
        protected override float DashDirectionMultiplier => -1f;
        public override HostCharacterType CharacterType => HostCharacterType.Javelin;

        protected override void SyncHitboxesFromEnemy()
        {
            if (chimeAI == null) chimeAI = GetComponent<ChimeAI>();
            if (chimeAI != null)
            {
                spearSpawnOffset = chimeAI.SpearSpawnOffset;
            }
        }

        protected override void Awake()
        {
            // Configure Javelin Host Identity & Agile Stats (Normalized to Ran size)
            hostName = "Javelin (The Pierce)";
            allowJump = true;
            allowDash = true;
            moveSpeed = 3.2f;
            groundAcceleration = 20f;
            groundDeceleration = 24f;
            airMoveSpeed = 3.1f;
            airAcceleration = 18f;
            playerGravityScale = 2.0f;
            promptYOffset = 2.15f;
            runeScale = new Vector3(1.5f, 0.5f, 1f);

            dashSpeed = javelinDashSpeed;
            dashDuration = javelinDashDuration;
            allowHeavyAbility = javelinAllowHeavyAbility;
            heavyAbilityCooldown = javelinHeavyAbilityCooldown;
            jumpForce = javelinJumpForce;
            jumpForwardSpeed = javelinJumpForwardSpeed;

            if (chimeAI == null)
            {
                chimeAI = GetComponent<ChimeAI>();
            }
            if (chimeAI != null)
            {
                spearSpawnOffset = chimeAI.SpearSpawnOffset;
                dashSpeed = chimeAI.PanicDashSpeed;
                dashDuration = chimeAI.PanicDashDuration;
                allowHeavyAbility = chimeAI.AllowHeavyAbility;
                heavyAbilityCooldown = chimeAI.HeavyAbilityCooldown;
                jumpForce = chimeAI.JumpForce;
                jumpForwardSpeed = chimeAI.JumpForwardSpeed;
            }
            SyncHitboxesFromEnemy();

            Collider2D col = GetComponent<Collider2D>();
            if (col != null)
            {
                CharacterCollisionManager.RegisterCharacter(gameObject);
            }

            if (spearPrefabTypeA == null)
            {
                spearPrefabTypeA = Resources.Load<GameObject>("Javelin/Spear");
#if UNITY_EDITOR
                if (spearPrefabTypeA == null)
                {
                    spearPrefabTypeA = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Javelin/Spear.prefab");
                }
#endif
            }
            if (spearPrefabTypeB == null)
            {
                spearPrefabTypeB = Resources.Load<GameObject>("Javelin/Spear1");
#if UNITY_EDITOR
                if (spearPrefabTypeB == null)
                {
                    spearPrefabTypeB = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Javelin/Spear1.prefab");
                }
#endif
            }

            base.Awake();
            if (maxHealth <= 0f)
            {
                maxHealth = 250f;
            }
            if (!hasEverBeenPossessed && (currentHealth <= 0f || currentHealth > maxHealth))
            {
                currentHealth = maxHealth;
            }
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            dashSpeed = javelinDashSpeed;
            dashDuration = javelinDashDuration;
            allowHeavyAbility = javelinAllowHeavyAbility;
            heavyAbilityCooldown = javelinHeavyAbilityCooldown;
            jumpForce = javelinJumpForce;
            jumpForwardSpeed = javelinJumpForwardSpeed;
            SyncHitboxesFromEnemy();
            if (maxHealth <= 0f)
            {
                maxHealth = 250f;
            }
            if (!Application.isPlaying && !hasEverBeenPossessed)
            {
                currentHealth = maxHealth;
            }
        }

        #region Ground Detection & Jump Routine
        /// <summary>
        /// تشخیص فوق‌العاده دقیق و بدون باگ زمین از لبه پایینی کولایدر کپسولی ژاولین
        /// </summary>
        protected override void CheckGround()
        {
            Collider2D col = GetComponent<Collider2D>();
            if (col == null)
            {
                base.CheckGround();
                return;
            }

            Bounds b = col.bounds;
            Vector2 boxOrigin = new Vector2(b.center.x, b.min.y + 0.08f);
            Vector2 boxSize = new Vector2(b.size.x * 0.70f, 0.12f);

            RaycastHit2D[] hits = Physics2D.BoxCastAll(boxOrigin, boxSize, 0f, Vector2.down, 0.20f, groundLayers);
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

        /// <summary>
        /// پرش چابک و سرعتی ژاولین همراه با پرواز هوایی و سینک دقیق با انیمیشن ۴۹ فریمی
        /// </summary>
        protected override IEnumerator PlayerJumpRoutine()
        {
            isJumping = true;
            jumpBufferCounter = 0f;
            coyoteTimeCounter = 0f;

            CancelAttack();

            float prevAnimSpeed = animator != null ? animator.speed : 1f;

            // محاسبه زمان فیزیکی حضور در هوا (T_air = 2 * jumpForce / g)
            float effectiveGrav = Mathf.Abs(Physics2D.gravity.y) * rb.gravityScale;
            if (effectiveGrav < 0.01f) effectiveGrav = 19.62f;
            float expectedAirTime = (2f * jumpForce) / effectiveGrav;

            // فاز ۱: شروع انیمیشن جامپ و خیزش فنری آنی روی زمین (۰.۰۶ ثانیه)
            if (animator != null)
            {
                animator.speed = 1.0f;
                animator.Play(AnimJavelinJump, 0, 0f);
            }
            yield return new WaitForSeconds(0.06f);

            // فاز ۲: پرتاب فیزیکی رو به بالا و حرکت رو به جلو با هماهنگی دقیق انیمیشن پرواز
            float inputX = GetHorizontalInput();
            float initialVx = Mathf.Abs(inputX) > 0.05f ? Mathf.Sign(inputX) * jumpForwardSpeed : rb.linearVelocity.x;
            rb.linearVelocity = new Vector2(initialVx, jumpForce);

            // پخش صدای پرش (مشابه پرش ران)
            GameAudioManager.PlayJump(transform.position);

            // در کلیپ ۴۹ فریمی جامپ ژاولین، فریم‌های پرواز ۱.۰۹ ثانیه طول دارند (از ۰.۰۶ تا ۱.۱۵)
            // سینک دقیق سرعت پخش فریم‌های پرواز در آسمان با مدت زمان حضور در هوا
            float airAnimSpeed = 1.09f / Mathf.Max(0.2f, expectedAirTime);
            if (animator != null)
            {
                animator.speed = airAnimSpeed;
            }

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnDustPuff(transform.position, 1.4f);
            }

            // صبر کوتاه برای عبور از سنسور تماس با زمین
            yield return new WaitForSeconds(0.08f);

            // پرواز در هوا تا فرود روی زمین (هم‌زمان با رسیدن به اوج و پایین آمدن کاراکتر)
            while (!isGrounded || rb.linearVelocity.y > 0.05f)
            {
                yield return null;
            }

            // فاز ۳: فرود فوق‌العاده نرم، پیوسته و واکنش‌گرا روی زمین (بدون توقف خشک و مکث قفل‌کننده ۳۰۰ میلی‌ثانیه‌ای)
            if (animator != null) animator.speed = 1.0f;
            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnLandingDust(transform.position, 1.0f);
            }

            float landingInputX = GetHorizontalInput();
            if (Mathf.Abs(landingInputX) > 0.05f)
            {
                // ۱. فرود در حال دویدن: حفظ ممنتوم رو به جلو و انتقال آنی به انیمیشن راه رفتن ژاولین
                isJumping = false;
                if (animator != null) animator.speed = prevAnimSpeed;
                PlayAnimationIfNotPlaying(AnimJavelinWalk);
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
                    PlayAnimationIfNotPlaying(AnimJavelinIdle);
                }
            }
        }
        private static readonly Coroutine CoroutineRunning = null;
        #endregion

        #region Player Movement & Action Guards
        protected override void HandlePlayerMovement()
        {
            // Lock movement during attack or standing up
            if (isAttacking || isStandingUp)
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                if (animator != null)
                {
                    animator.SetBool(ParamIsWalking, false);
                }
                return;
            }

            if (isDashing) return;

            float inputX = GetHorizontalInput();

            if (isJumping)
            {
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
                if (animator != null)
                {
                    animator.SetBool(ParamIsWalking, false);
                }
                return;
            }

            // Ground movement
            float targetSpeedX = inputX * moveSpeed;
            float accelRate = Mathf.Abs(inputX) > 0.01f ? groundAcceleration : groundDeceleration;
            float currentX = Mathf.MoveTowards(rb.linearVelocity.x, targetSpeedX, accelRate * Time.deltaTime);
            rb.linearVelocity = new Vector2(currentX, rb.linearVelocity.y);

            // Turn and animate
            if (Mathf.Abs(inputX) > 0.05f)
            {
                facingDirection = inputX > 0 ? 1 : -1;
                if (spriteRenderer != null)
                {
                    spriteRenderer.flipX = facingDirection < 0;
                }

                if (isGrounded)
                {
                    if (animator != null)
                    {
                        animator.SetBool(ParamIsWalking, true);
                        animator.SetInteger(ParamState, 1);
                        PlayAnimationIfNotPlaying(AnimJavelinWalk);
                    }
                }
            }
            else
            {
                if (isGrounded)
                {
                    if (animator != null)
                    {
                        animator.SetBool(ParamIsWalking, false);
                        animator.SetInteger(ParamState, 0);
                        PlayAnimationIfNotPlaying(AnimJavelinIdle);
                    }
                }
            }
        }

        protected override void HandlePlayerActions()
        {
            if (WasEjectPressed())
            {
                ejectBufferTimer = EjectBufferDuration;
            }

            if (isAttacking || isStandingUp) return;
            base.HandlePlayerActions();
        }
        #endregion

        #region Attack Routines (نیزه سبک: خیزش برشی رو به جلو - نیزه سنگین: پرتاب مستقیم و متناوب)
        protected override void StartLightAttack()
        {
            currentActionRoutine = StartCoroutine(JavelinMeleeThrustRoutine());
        }

        protected override void StartHeavyAttack()
        {
            if (!allowHeavyAbility)
            {
                // Heavy bomb blade throw is disabled by customization
                return;
            }
            currentActionRoutine = StartCoroutine(JavelinSpearThrowRoutine());
        }

        /// <summary>
        /// اتک سبک نیزه (Normal Blade Throw - کلیک چپ):
        /// - پرتاب تیغه عادی تیز و پرسرعت (تیغه عادی طبق درخواست)
        /// - کاراکتر کاملاً در جای خود ثابت می‌ماند (بدون سر خوردن یا حرکت رو به جلو)
        /// - امکان دش کنسل (Dash-Cancel) در فاز ریکاوری
        /// </summary>
        private IEnumerator JavelinMeleeThrustRoutine()
        {
            isAttacking = true;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            float originalAnimSpeed = animator != null ? animator.speed : 1f;
            float currentAnimSpeed = attackAnimSpeed > 0.05f ? attackAnimSpeed : 1.538f;

            if (animator != null)
            {
                animator.speed = currentAnimSpeed;
                animator.SetBool(ParamIsWalking, false);
                animator.SetInteger(ParamState, 2);
                animator.Play(AnimJavelinAttack, 0, 0f);
            }

            // فاز ۱: اجرای آماده‌سازی تا لحظه دقیق باز شدن دست (فریم ۱۱ در ثانیه ۰.۴۲)
            float effectiveReleaseTime = attackReleaseTime / currentAnimSpeed;
            float elapsedWindup = 0f;
            while (elapsedWindup < effectiveReleaseTime)
            {
                elapsedWindup += Time.deltaTime;
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                yield return null;
            }
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // فاز ۲: پرتاب تیغه عادی دقیقاً در لحظه باز شدن دست (Normal Blade - کلیک چپ)
            EnsureSpearPrefabs();
            GameObject thrustSpear = spearPrefabTypeA != null ? spearPrefabTypeA : spearPrefabTypeB;
            if (thrustSpear != null)
            {
                SpawnSingleSpear(thrustSpear, 0f, false);
                GameAudioManager.PlaySpearThrowLight(transform.position);
            }

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnDustPuff(transform.position, 0.9f);
            }

            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(0.08f, 0.05f);
            }

            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // فاز ۳: پخش روان و کامل انیمیشن ریکاوری (بدون پرش ناگهانی به آیدل)
            float effectiveTotalDuration = attackTotalDuration / currentAnimSpeed;
            float effectiveCancelDelay = attackRecoveryCancelDelay / currentAnimSpeed;
            float remainingRecovery = Mathf.Max(0f, effectiveTotalDuration - effectiveReleaseTime);
            float elapsedPostRelease = 0f;
            bool wasCanceledEarly = false;

            while (elapsedPostRelease < remainingRecovery)
            {
                elapsedPostRelease += Time.deltaTime;
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

                // امکان کنسل بعد از تثبیت پرتاب (Dash-Cancel یا حرکت اختیاری)
                if (elapsedPostRelease >= effectiveCancelDelay)
                {
                    if (allowDash && WasDashPressed())
                    {
                        wasCanceledEarly = true;
                        break;
                    }
                    if (Mathf.Abs(GetHorizontalInput()) > 0.20f)
                    {
                        wasCanceledEarly = true;
                        break;
                    }
                }
                yield return null;
            }

            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (animator != null)
            {
                animator.speed = originalAnimSpeed;
                animator.SetInteger(ParamState, 0);
                // اگر توسط بازیکن کنسل شده باشد کراس‌فید می‌شود، در غیر این صورت به دلیل HasExitTime در انیماتور خودش روان تمام می‌شود
                if (wasCanceledEarly)
                {
                    animator.CrossFade(AnimJavelinIdle, 0.08f);
                }
            }
            isAttacking = false;
        }

        /// <summary>
        /// پرتاب تیغه بمبی سنگین (Bomb Blade Throw - کلیک راست):
        /// - پرتاب تیغه بمبی انفجاری دقیقاً در لحظه باز شدن دست (فریم ۱۱/۱۲ در ثانیه ۰.۴۲)
        /// - پخش کامل و طبیعی انیمیشن تا پایان بدون پرش به آیدل
        /// </summary>
        private IEnumerator JavelinSpearThrowRoutine()
        {
            isAttacking = true;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            float originalAnimSpeed = animator != null ? animator.speed : 1f;
            float currentAnimSpeed = attackAnimSpeed > 0.05f ? attackAnimSpeed : 1.538f;

            if (animator != null)
            {
                animator.speed = currentAnimSpeed;
                animator.SetBool(ParamIsWalking, false);
                animator.SetInteger(ParamState, 2);
                animator.Play(AnimJavelinAttack, 0, 0f);
            }

            // فاز ۱: آماده‌سازی قدرتمند دست تا لحظه دقیق باز شدن دست (فریم ۱۱/۱۲ در ثانیه ۰.۴۲)
            float effectiveReleaseTime = attackReleaseTime / currentAnimSpeed;
            float elapsedWindup = 0f;
            while (elapsedWindup < effectiveReleaseTime)
            {
                elapsedWindup += Time.deltaTime;
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                yield return null;
            }
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // فاز ۲: پرتاب تیغه بمبی دقیقاً در لحظه باز شدن دست (Bomb Blade - کلیک راست)
            EnsureSpearPrefabs();
            GameObject spearToThrow = spearPrefabTypeB != null ? spearPrefabTypeB : spearPrefabTypeA;
            if (spearToThrow != null)
            {
                SpawnSingleSpear(spearToThrow, 0f, true);
                GameAudioManager.PlaySpearThrowHeavy(transform.position);
            }

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnDustPuff(transform.position, 1.3f);
            }

            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(0.14f, 0.08f);
            }

            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // فاز ۳: پخش روان و کامل انیمیشن ریکاوری (بدون پرش ناگهانی به آیدل)
            float effectiveTotalDuration = attackTotalDuration / currentAnimSpeed;
            float effectiveCancelDelay = attackRecoveryCancelDelay / currentAnimSpeed;
            float remainingRecovery = Mathf.Max(0f, effectiveTotalDuration - effectiveReleaseTime);
            float elapsedPostRelease = 0f;
            bool wasCanceledEarly = false;

            while (elapsedPostRelease < remainingRecovery)
            {
                elapsedPostRelease += Time.deltaTime;
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

                if (elapsedPostRelease >= effectiveCancelDelay)
                {
                    if (allowDash && WasDashPressed())
                    {
                        wasCanceledEarly = true;
                        break;
                    }
                    if (Mathf.Abs(GetHorizontalInput()) > 0.20f)
                    {
                        wasCanceledEarly = true;
                        break;
                    }
                }
                yield return null;
            }

            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (animator != null)
            {
                animator.speed = originalAnimSpeed;
                animator.SetInteger(ParamState, 0);
                if (wasCanceledEarly)
                {
                    animator.CrossFade(AnimJavelinIdle, 0.08f);
                }
            }
            isAttacking = false;
        }

        private void EnsureSpearPrefabs()
        {
            if (spearPrefabTypeA == null)
            {
                spearPrefabTypeA = Resources.Load<GameObject>("Javelin/Spear");
#if UNITY_EDITOR
                if (spearPrefabTypeA == null)
                {
                    spearPrefabTypeA = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Javelin/Spear.prefab");
                }
#endif
            }
            if (spearPrefabTypeB == null)
            {
                spearPrefabTypeB = Resources.Load<GameObject>("Javelin/Spear1");
#if UNITY_EDITOR
                if (spearPrefabTypeB == null)
                {
                    spearPrefabTypeB = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Javelin/Spear1.prefab");
                }
#endif
            }
        }

        /// <summary>
        /// اسپان ایمن و مطمئن نیزه دقیقاً از موقعیت دست‌های کاراکتر با نادیده گرفتن تمام کولایدرهای خودی
        /// </summary>
        private void SpawnSingleSpear(GameObject prefab, float yDelta, bool isBombSpear = false)
        {
            EnsureSpearPrefabs();
            if (prefab == null)
            {
                prefab = isBombSpear ? (spearPrefabTypeB ?? spearPrefabTypeA) : (spearPrefabTypeA ?? spearPrefabTypeB);
            }
            if (prefab == null)
            {
                Debug.LogWarning("[JavelinHostController] Neither spearPrefabTypeA nor spearPrefabTypeB is assigned!");
                return;
            }

            // موقعیت دقیق دست کاراکتر در فریم ۱۴ انیمیشن ضربه
            Vector3 spawnPos = transform.position + new Vector3(facingDirection * spearSpawnOffset.x, spearSpawnOffset.y + yDelta, 0f);
            GameObject spearInst = Instantiate(prefab, spawnPos, Quaternion.identity);
            ChimeSpearProjectile proj = spearInst.GetComponent<ChimeSpearProjectile>();
            Collider2D myCol = GetComponent<Collider2D>();

            if (proj != null)
            {
                float currentDmg = isBombSpear ? bombSpearDamage : throwDamage;
                proj.Initialize(new Vector2(facingDirection, 0f), throwSpearSpeed, currentDmg, "Enemy", myCol, attackTargetLayers, 2.0f);
                if (isBombSpear)
                {
                    proj.SetExplosive(true, bombSpearDamage, bombRadius);
                    Debug.Log("[JavelinHostController] Player threw EXPLOSIVE BOMB BLADE with fiery trail!");
                }
            }

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnDustPuff(spawnPos, 0.8f);
            }

            Debug.Log($"[JavelinHostController] Threw spear projectile '{prefab.name}' (Bomb: {isBombSpear}) directly from hands at {spawnPos} in direction {facingDirection}");
        }

        public override void TakeDamage(float damage)
        {
            // Knocked-down characters are invulnerable - no damage, no red flash.
            // Also only handle damage here when currently possessed by player (ChimeAI handles enemy damage).
            if (isKnockedDown || !isPossessed) return;

            currentHealth = Mathf.Max(0f, currentHealth - damage);
            SyncAIHealth();
            Debug.Log($"[{hostName}] Took {damage} damage! Remaining HP: {currentHealth}/{maxHealth}");

            if (UI.PlayerHUD.Instance != null)
            {
                UI.PlayerHUD.Instance.OnHostDamaged(currentHealth, maxHealth);
            }

            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, new Color(1f, 0.12f, 0.12f, 1f), 0.22f);
            }
            CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.2f, 6);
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

        #endregion

        #region Possession Transition Handlers
        public override void OnPossessedByPlayer()
        {
            isPossessed = true;
            isKnockedDown = false;
            allowJump = true;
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
                else if (maxHealth <= 0f) maxHealth = 250f;
                currentHealth = maxHealth;
                hasEverBeenPossessed = true;
                isFirstPossession = true;
            }
            else
            {
                if (inspectorConfiguredMaxHealth > 0f) maxHealth = inspectorConfiguredMaxHealth;
                currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
            }

            if (UI.PlayerHUD.Instance != null)
            {
                UI.PlayerHUD.Instance.SetHost(hostName, currentHealth, maxHealth, isFirstPossession);
                UI.PlayerHUD.Instance.WeaponAbilityCooldown = heavyAbilityCooldown;
            }

            if (chimeAI != null)
            {
                chimeAI.enabled = false;
            }

            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.simulated = true;
            rb.gravityScale = playerGravityScale;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 25;
            }

            // Re-apply collision ignoring after physics state change
            CharacterCollisionManager.RefreshIgnoreFor(gameObject);

            StartCoroutine(JavelinStandUpRoutine());
            Debug.Log($"[JavelinHostController] Player possessed Javelin! Playing reverse knockdown StandUp.");
        }

        public override void InitializePossessedInstant(float savedHp = -1f, float savedMaxHp = -1f)
        {
            base.InitializePossessedInstant(savedHp, savedMaxHp);
            allowJump = true;
            if (chimeAI != null) chimeAI.enabled = false;
            if (animator != null)
            {
                animator.SetInteger(ParamState, 0);
                animator.SetBool(ParamIsWalking, false);
                animator.Play(AnimJavelinIdle, 0, 0f);
            }
        }

        private IEnumerator JavelinStandUpRoutine()
        {
            isStandingUp = true;
            rb.linearVelocity = Vector2.zero;

            // پخش انیمیشن معکوس ناک‌داون (Javelin_StandUp: ۴۹ فریم در ۳۵ فریم بر ثانیه = ۱.۴۰ ثانیه)
            if (animator != null)
            {
                animator.SetBool(ParamIsWalking, false);
                animator.SetInteger(ParamState, 0);
                animator.Play(AnimJavelinStandUp, 0, 0f);
            }

            yield return new WaitForSeconds(1.40f);

            // ژاولین کامل سرپا شد!
            if (animator != null)
            {
                animator.SetBool(ParamIsWalking, false);
                animator.SetInteger(ParamState, 0);
                animator.Play(AnimJavelinIdle, 0, 0f);
            }
            isStandingUp = false;

            if (CameraFollow.Instance != null)
            {
                float targetZoom = PossessionManager.Instance != null ? PossessionManager.Instance.HostNormalZoom : 5.0f;
                CameraFollow.Instance.SetZoom(targetZoom, 1.5f);
            }

            Debug.Log($"[JavelinHostController] Javelin is now fully standing and ready for action!");
        }

        public override void OnEjectedByPlayer()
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
            if (spriteRenderer != null) spriteRenderer.sortingOrder = currentKnockdownOrder;
            CharacterCollisionManager.RefreshIgnoreFor(gameObject);

            if (chimeAI != null)
            {
                chimeAI.StopAllCoroutines();
                chimeAI.enabled = false;
                chimeAI.KnockDownDirectRest();
            }

            StartCoroutine(JavelinKnockedDownCollapseRoutine());
            Debug.Log($"[JavelinHostController] Player ejected. Javelin collapsing into knocked down state.");
        }

        private IEnumerator JavelinKnockedDownCollapseRoutine()
        {
            isKnockedDown = true;
            if (spriteRenderer != null) spriteRenderer.sortingOrder = currentKnockdownOrder;
            AnimatorUpdateMode prevUpdateMode = animator != null ? animator.updateMode : AnimatorUpdateMode.Normal;
            if (animator != null)
            {
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.Play(AnimJavelinKnockedDown, 0, 0f);
            }

            float duration = 1.45f;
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

            if (chimeAI != null)
            {
                chimeAI.StopAllCoroutines();
                chimeAI.enabled = false;
            }
        }

        public override void SetKnockedDown(bool knocked)
        {
            isKnockedDown = knocked;
            if (isKnockedDown)
            {
                gameObject.tag = "Untagged";
                currentKnockdownOrder = GetNextKnockedDownSortingOrder();
                if (spriteRenderer != null) spriteRenderer.sortingOrder = currentKnockdownOrder;
                if (chimeAI != null)
                {
                    chimeAI.KnockDown();
                }
                else
                {
                    SetKnockedDownRestVisual();
                }

                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = playerGravityScale;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
                CharacterCollisionManager.RefreshIgnoreFor(gameObject);
            }
        }

        public override void SetHealthDirect(float hp, float maxHp = -1f)
        {
            if (maxHp > 0f)
            {
                maxHealth = maxHp;
            }
            else if (maxHealth <= 0f)
            {
                maxHealth = 250f;
            }

            currentHealth = Mathf.Clamp(hp, 0f, maxHealth);
        }

        public override void SyncHealthFromAI()
        {
            // عمداً خالی است: سلامت هاست ژاولین (۲۵۰) مستقل از سلامت هوش مصنوعی دشمن است.
        }

        public override void SyncAIHealth()
        {
            // عمداً خالی است.
        }

        public override void ForceKnockDownInstant()
        {
            ForceKnockDownRestDirect();
        }

        public override void ForceKnockDownRestDirect()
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
                if (CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }
            CharacterCollisionManager.RefreshIgnoreFor(gameObject);

            if (chimeAI != null)
            {
                chimeAI.KnockDownDirectRest();
            }
            SetKnockedDownRestVisual();
            SetHighlight(false);
        }

        public override void ResetToAliveState(float hp, float maxHp)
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
                if (CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }

            if (currentHealth <= 0f)
            {
                currentHealth = maxHealth;
            }
            SetHighlight(false);

            if (chimeAI != null)
            {
                chimeAI.ResetToAliveState(hp, maxHp);
            }
            else if (animator != null)
            {
                animator.Play(AnimJavelinIdle, 0, 0f);
            }

            CharacterCollisionManager.RefreshIgnoreFor(gameObject);
        }

        public override void ForceKnockDownState()
        {
            ForceKnockDownRestDirect();
        }

        protected override void SetKnockedDownRestVisual()
        {
            if (spriteRenderer != null) spriteRenderer.sortingOrder = currentKnockdownOrder;
            if (animator != null)
            {
                animator.Play(AnimJavelinKnockedDownRest, 0, 0f);
                animator.Update(0f);
            }

#if UNITY_EDITOR
            // فریم خوابیده روی زمین: JavelinDie_48
            var allSprites = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Javelin/JavelinDie.png");
            if (allSprites != null)
            {
                foreach (var obj in allSprites)
                {
                    if (obj is Sprite s && s.name == "JavelinDie_48")
                    {
                        if (spriteRenderer != null)
                        {
                            spriteRenderer.sprite = s;
                        }
                        break;
                    }
                }
            }
#endif
        }
        #endregion

        #region Gizmos & Debug Visualizers
        protected override void OnDrawGizmosSelected()
        {
            // 1. Hurtbox (محدوده دریافت ضربه / کالبد فیزیکی ژاولین)
            Collider2D bodyCol = GetComponent<Collider2D>();
            if (bodyCol != null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.85f); // سبز فسفری
                Gizmos.DrawWireCube(bodyCol.bounds.center, bodyCol.bounds.size);
            }

            // 2. Melee Thrust Hitbox (Cyan) - ضربه نزدیک خنجر ژاولین
            Gizmos.color = new Color(0.1f, 0.9f, 1f, 0.8f);
            Vector2 thrustCenter = (Vector2)transform.position + new Vector2(thrustHitboxOffset.x * facingDirection, thrustHitboxOffset.y);
            Gizmos.DrawWireCube(thrustCenter, thrustHitboxSize);

            // 3. Spear Throw Spawn & Line (Bright White) - مبدا و راستای شلیک تیغه
            Gizmos.color = Color.white;
            Vector3 spOrigin = transform.position + new Vector3(facingDirection * spearSpawnOffset.x, spearSpawnOffset.y, 0f);
            Gizmos.DrawWireSphere(spOrigin, 0.15f);
            Gizmos.DrawLine(spOrigin, spOrigin + new Vector3(facingDirection * 8f, 0f, 0f));
        }
        #endregion
    }
}

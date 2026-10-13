using System.Collections;
using UnityEngine;
using HollowHost.AI;
using HollowHost.Soul;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HollowHost.Host
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class HostController : MonoBehaviour
    {
        [Header("Host Identity")]
        [SerializeField] private string hostName = "Ran (The Needle)";
        [SerializeField] private bool startKnockedDown = true;

        [Header("Movement Settings (تنظیم دقیق سرعت‌ها و حس وزین نینجا)")]
        [SerializeField] private float moveSpeed = 2.5f;
        [SerializeField] private float groundAcceleration = 18f;
        [SerializeField] private float groundDeceleration = 22f;
        [SerializeField] private float airAcceleration = 16f;
        [SerializeField] private float airMoveSpeed = 2.6f;
        [SerializeField] private float jumpForce = 10.5f;
        [SerializeField] private float playerGravityScale = 1.84f;
        [SerializeField] private float coyoteTimeDuration = 0.12f;
        [SerializeField] private float jumpBufferDuration = 0.12f;

        [Header("Dash Settings (دش کامل و سینک با انیمیشن)")]
        [SerializeField] private float dashSpeed = 14.0f;
        [SerializeField] private float dashDuration = 0.96f;

        [Header("Ground Check")]
        [SerializeField] private Transform groundCheckPoint;
        [SerializeField] private float groundCheckRadius = 0.25f;
        [SerializeField] private LayerMask groundLayers;

        [Header("Light Attack Settings (کلیک چپ - کمبوی ۳ تایی)")]
        [SerializeField] private float lightDamage1 = 25f;
        [SerializeField] private float lightDamage2 = 30f;
        [SerializeField] private float lightDamage3 = 45f;
        [SerializeField] private Vector2 lightHitboxOffset = new Vector2(1.0f, 0.9f);
        [SerializeField] private Vector2 lightHitboxSize = new Vector2(1.5f, 1.2f);

        [Header("Heavy Attack Settings (کلیک راست - اتک سنگین کاتانا)")]
        [SerializeField] private float heavyDamage = 65f;
        [SerializeField] private Vector2 heavyHitboxOffset = new Vector2(1.4f, 0.95f);
        [SerializeField] private Vector2 heavyHitboxSize = new Vector2(2.2f, 1.3f);
        [SerializeField] private LayerMask attackTargetLayers;

        [Header("Aura & Visual Highlight")]
        [SerializeField] private GameObject highlightVisual;
        [SerializeField] private SpriteRenderer runeSpriteRenderer;
        [SerializeField] private SpriteRenderer promptSpriteRenderer;
        [SerializeField] private float pulseSpeed = 3.0f;

        [Header("State Info")]
        [SerializeField] private bool isKnockedDown = false;
        [SerializeField] private bool isPossessed = false;
        [SerializeField] private bool isJumping = false;
        [SerializeField] private bool isAttacking = false;
        [SerializeField] private bool isDashing = false;
        [SerializeField] private bool isGrounded = true;

        // Components
        private Rigidbody2D rb;
        private Animator animator;
        private SpriteRenderer spriteRenderer;
        private NeedleAI needleAI;
        private int facingDirection = 1;

        // Jump & Coyote Timing
        private float coyoteTimeCounter = 0f;
        private float jumpBufferCounter = 0f;

        // Combo & Action State
        private bool comboQueued = false;
        private Coroutine currentActionRoutine;

        // Animation Hashes
        private static readonly int AnimIdle = Animator.StringToHash("Ran_Idle");
        private static readonly int AnimWalk = Animator.StringToHash("Ran_Walk");
        private static readonly int AnimJump = Animator.StringToHash("Ran_Jump");
        private static readonly int AnimDash = Animator.StringToHash("Ran_Dash");
        private static readonly int AnimHeavy = Animator.StringToHash("Ran_Attack_Heavy");
        private static readonly int AnimLight = Animator.StringToHash("Ran_Attack_Light");
        private static readonly int AnimKnockedDown = Animator.StringToHash("Ran_KnockedDown");
        private static readonly int AnimKnockedDownRest = Animator.StringToHash("Ran_KnockedDown_Rest");

        public bool IsKnockedDown => isKnockedDown;
        public bool IsPossessed => isPossessed;
        public string HostName => hostName;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            animator = GetComponent<Animator>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            needleAI = GetComponent<NeedleAI>();

            if (groundLayers == 0)
            {
                groundLayers = LayerMask.GetMask("Default", "Ground");
            }
            if (attackTargetLayers == 0)
            {
                attackTargetLayers = LayerMask.GetMask("Default", "Enemy");
            }

            SetupHighlightVisual();

            if (startKnockedDown)
            {
                SetKnockedDownRestVisual();
            }
        }

        private void Start()
        {
            if (PossessionManager.Instance != null)
            {
                PossessionManager.Instance.RegisterHost(this);
            }

            if (startKnockedDown)
            {
                SetKnockedDown(true);
            }
            else
            {
                SetHighlight(false);
            }
        }

        private void OnDestroy()
        {
            if (PossessionManager.Instance != null)
            {
                PossessionManager.Instance.UnregisterHost(this);
            }
        }

        private void Update()
        {
            UpdateHighlightVisual();

            if (!isPossessed) return;

            // Player Inputs when controlling this host
            CheckGround();
            UpdateTimers();
            HandlePlayerMovement();
            HandlePlayerActions();
        }

        private void UpdateTimers()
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
        }

        #region Player Controls (حرکت نرم، وزین و کاملاً سینک)
        private void HandlePlayerMovement()
        {
            if (isAttacking || isDashing) return;

            float inputX = GetHorizontalInput();

            if (isJumping)
            {
                // هدایت نرم در آسمان با شتاب کنترل‌شده
                float targetAirSpeed = inputX * airMoveSpeed;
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

        private void PlayAnimationIfNotPlaying(int animHash)
        {
            if (animator == null) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash != animHash)
            {
                animator.Play(animHash);
            }
        }

        private void HandlePlayerActions()
        {
            // 1. Jump Buffer Check (Space, W, UpArrow)
            if (WasJumpPressed())
            {
                jumpBufferCounter = jumpBufferDuration;
            }

            if (jumpBufferCounter > 0f && coyoteTimeCounter > 0f && !isDashing && !isJumping)
            {
                currentActionRoutine = StartCoroutine(PlayerJumpRoutine());
                return;
            }

            // در حین پرش یا دش، بقیه اکشن‌ها قفل می‌مانند
            if (isJumping || isDashing) return;

            // 2. Dash (Shift, Control, K)
            if (WasDashPressed() && !isAttacking)
            {
                currentActionRoutine = StartCoroutine(PlayerDashRoutine());
                return;
            }

            // 3. Light Attack Combo (کلیک چپ ماوس یا کلید J)
            if (WasLightAttackPressed())
            {
                if (!isAttacking)
                {
                    currentActionRoutine = StartCoroutine(LightAttackComboRoutine());
                }
                else
                {
                    comboQueued = true;
                }
            }

            // 4. Heavy Attack (کلیک راست ماوس یا کلید U)
            if (WasHeavyAttackPressed() && !isAttacking)
            {
                currentActionRoutine = StartCoroutine(HeavyAttackRoutine());
            }

            // 5. Eject Soul (کلید E)
            if (WasEjectPressed() && !isAttacking)
            {
                if (PossessionManager.Instance != null)
                {
                    PossessionManager.Instance.EjectSoulFromHost();
                }
            }
        }

        #region Jump Routine (سینک کامل و بی‌نقص پرش با انیمیشن ۴۹ فریمی)
        private IEnumerator PlayerJumpRoutine()
        {
            isJumping = true;
            jumpBufferCounter = 0f;
            coyoteTimeCounter = 0f;

            if (currentActionRoutine != null && currentActionRoutine != CoroutineRunning)
            {
                isAttacking = false;
            }

            // فاز ۱: شروع انیمیشن جامپ و خیزش فنری آنی روی زمین (۰.۰۶ ثانیه)
            animator.Play(AnimJump, 0, 0f);
            yield return new WaitForSeconds(0.06f);

            // فاز ۲: اوج‌گیری و پرش فیزیکی با قوس و ارتفاع مناسب
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);

            // صبر کوتاه برای عبور از سنسور تماس با زمین
            yield return new WaitForSeconds(0.10f);

            // تا زمانی که کاراکتر به زمین نرسیده، در وضعیت پرش در آسمان باقی می‌ماند
            while (!isGrounded || rb.linearVelocity.y > 0.05f)
            {
                yield return null;
            }

            // فاز ۳: برخورد پاها با زمین (فریم ۲۷ انیمیشن به بعد)!
            // پخش کامل فریم‌های فرود، جذب ضربه روی زانو و برخاستن بدون قطع شدن انیمیشن (۰.۳۰ ثانیه)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            yield return new WaitForSeconds(0.30f);

            isJumping = false;
        }

        private static readonly Coroutine CoroutineRunning = null;
        #endregion

        #region Dash Routine (دش کامل بدون کات شدن انیمیشن و با مسافت کافی)
        private IEnumerator PlayerDashRoutine()
        {
            isDashing = true;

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

            // پخش کامل انیمیشن دش ۴۹ فریمی
            animator.Play(AnimDash, 0, 0f);

            float originalGrav = rb.gravityScale;
            rb.gravityScale = 0f;

            // فازبندی دقیق متناسب با dashDuration (۰.۹۶ ثانیه)
            float windupTime = dashDuration * 0.0625f; // فریم ۰ تا ۷ (~0.06s)
            float rushTime = dashDuration * 0.625f;    // فریم ۸ تا ۳۸ (~0.60s)
            float brakeTime = dashDuration * 0.3125f;  // فریم ۳۹ تا ۴۸ (~0.30s)

            // فاز ۱: خیزش اولیه نینجا رو به جلو
            rb.linearVelocity = new Vector2(facingDirection * 4.0f, 0f);
            yield return new WaitForSeconds(windupTime);

            // فاز ۲: راش فانتوم و پرواز برشی سرعتی
            rb.linearVelocity = new Vector2(facingDirection * dashSpeed, 0f);
            yield return new WaitForSeconds(rushTime);

            // فاز ۳: اسلاید ترمز باوقار و ایستادن کامل
            float brakeElapsed = 0f;
            while (brakeElapsed < brakeTime)
            {
                brakeElapsed += Time.deltaTime;
                float currentVx = Mathf.MoveTowards(rb.linearVelocity.x, 0f, 45f * Time.deltaTime);
                rb.linearVelocity = new Vector2(currentVx, 0f);
                yield return null;
            }

            rb.gravityScale = originalGrav;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            isDashing = false;
        }
        #endregion

        #region Attack Routines (کمبوی سبک ۳ ضربه‌ای و حمله سنگین کاتانا)
        /// <summary>
        /// کمبوی ۳ ضربه‌ای اتک سبک (ranHeavt):
        /// - در فاز بادکشی/آماده‌سازی قبل از برش، کاراکتر کاملاً محکم در جای خود ثابت می‌ماند.
        /// - ضربه ۱: ثانیه ۰.۵۰ (فریم ۱۲)
        /// - ضربه ۲: ثانیه ۰.۵۰ (فریم ۲۷)
        /// - ضربه ۳: ثانیه ۰.۳۳ (فریم ۴۱)
        /// </summary>
        private IEnumerator LightAttackComboRoutine()
        {
            isAttacking = true;
            comboQueued = false;

            // --- HIT 1 ---
            // در حین بالا بردن شمشیر، کاراکتر تکان اضافه نمی‌خورد
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            animator.Play(AnimLight, 0, 0f);

            // فاز شارژ تا ثانیه ۰.۴۶ (بدون تکان خوردن)
            yield return new WaitForSeconds(0.46f);

            // لحظه اصابت ضربه ۱ (ثانیه ۰.۵۰)
            DealAttackDamage(lightDamage1, lightHitboxOffset, lightHitboxSize, "Light Slash 1");
            yield return new WaitForSeconds(0.14f);

            // پنجره کمبو برای ضربه ۲
            if (comboQueued)
            {
                comboQueued = false;

                // --- HIT 2 (چرخش ۳۶۰ درجه و برش معکوس) ---
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

                yield return new WaitForSeconds(0.50f);

                DealAttackDamage(lightDamage2, lightHitboxOffset, lightHitboxSize, "Light Spin Slash 2");
                yield return new WaitForSeconds(0.18f);

                // پنجره کمبو برای ضربه ۳
                if (comboQueued)
                {
                    comboQueued = false;

                    // --- HIT 3 (فینیشر) ---
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

                    yield return new WaitForSeconds(0.40f);

                    DealAttackDamage(lightDamage3, lightHitboxOffset * 1.15f, lightHitboxSize * 1.25f, "Light Finisher 3");
                    yield return new WaitForSeconds(0.30f);
                }
            }

            comboQueued = false;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            isAttacking = false;
        }

        /// <summary>
        /// حمله سنگین کاتانا (RanHeavy):
        /// فاز آماده‌سازی رو به بالا: ۰.۰ تا ۰.۸۰ ثانیه (ثابت در جای خود)
        /// لحظه اصابت سهمگین: ثانیه ۰.۸۳ (فریم ۲۰)
        /// ریکاوری و غلاف: ۱.۰۰ تا ۱.۶۰ ثانیه
        /// </summary>
        private IEnumerator HeavyAttackRoutine()
        {
            isAttacking = true;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            animator.Play(AnimHeavy, 0, 0f);

            // Phase 1: Wind-Up (0.0s -> 0.80s)
            yield return new WaitForSeconds(0.80f);

            // Phase 2: Forward Heavy Katana Cleave Impact (0.83s -> 0.98s)
            DealAttackDamage(heavyDamage, heavyHitboxOffset, heavyHitboxSize, "HEAVY KATANA CLEAVE");

            yield return new WaitForSeconds(0.20f);

            // Phase 3: Hold & Recovery (0.6s)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            yield return new WaitForSeconds(0.60f);

            isAttacking = false;
        }

        private void DealAttackDamage(float damage, Vector2 offset, Vector2 size, string attackName)
        {
            Vector2 center = (Vector2)transform.position + new Vector2(offset.x * facingDirection, offset.y);
            Collider2D[] hits = Physics2D.OverlapBoxAll(center, size, 0f, attackTargetLayers);
            foreach (var hit in hits)
            {
                if (hit != null && hit.gameObject != gameObject && !hit.isTrigger)
                {
                    Debug.Log($"[Ran Host] {attackName} hit: {hit.name} for {damage} damage!");
                }
            }
        }
        #endregion

        private void CheckGround()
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
        public void OnPossessedByPlayer()
        {
            isPossessed = true;
            isKnockedDown = false;
            isJumping = false;
            isDashing = false;
            isAttacking = false;
            SetHighlight(false);

            if (needleAI != null)
            {
                needleAI.enabled = false;
            }

            // Restore physics with gravity for 2D platformer controls
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.simulated = true;
            rb.gravityScale = playerGravityScale;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            // Stand up into Idle
            animator.Play(AnimIdle, 0, 0f);
            Debug.Log($"[HostController] Player took control of host: {hostName}!");
        }

        public void OnEjectedByPlayer()
        {
            isPossessed = false;
            isJumping = false;
            isDashing = false;
            isAttacking = false;
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionY;

            // Rest in KnockedDown/Kneeling pose
            SetKnockedDown(true);
            Debug.Log($"[HostController] Soul ejected. Host {hostName} kneeling.");
        }

        public void SetKnockedDown(bool knocked)
        {
            isKnockedDown = knocked;
            if (isKnockedDown)
            {
                if (needleAI != null)
                {
                    needleAI.KnockDown();
                }
                else
                {
                    SetKnockedDownRestVisual();
                }
                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = 0f;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionY;
            }
        }

        private void SetKnockedDownRestVisual()
        {
            if (animator != null)
            {
                animator.Play(AnimKnockedDownRest, 0, 0f);
                animator.Update(0f);
            }

            Sprite restingSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/RanKnockedDown.png");
            if (restingSprite != null && spriteRenderer != null)
            {
                spriteRenderer.sprite = restingSprite;
            }
        }
        #endregion

        #region Ethereal Aura & Soul Rune Visual Highlight
        private void SetupHighlightVisual()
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
                    runeObj.transform.localScale = new Vector3(1.35f, 0.45f, 1f);

                    SpriteRenderer rSr = runeObj.AddComponent<SpriteRenderer>();
                    rSr.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 10) - 1;
                    rSr.color = new Color(0.4f, 0.9f, 1.0f, 0.75f);

                    Sprite runeSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/SoulPossessRune.png");
                    if (runeSprite != null) rSr.sprite = runeSprite;

                    // 2. Floating Mystic [E] Key Prompt (نشان اثیری تسخیر بالای سر)
                    GameObject promptObj = new GameObject("KeyPrompt");
                    promptObj.transform.SetParent(container.transform);
                    promptObj.transform.localPosition = new Vector3(0f, 2.25f, 0f);
                    promptObj.transform.localScale = new Vector3(0.32f, 0.32f, 1f);

                    SpriteRenderer pSr = promptObj.AddComponent<SpriteRenderer>();
                    pSr.sortingOrder = (spriteRenderer != null ? spriteRenderer.sortingOrder : 10) + 5;
                    pSr.color = Color.white;

                    Sprite promptSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/KeyPromptE.png");
                    if (promptSprite != null) pSr.sprite = promptSprite;

                    highlightVisual = container;
                    runeSpriteRenderer = rSr;
                    promptSpriteRenderer = pSr;
                }
            }

            if (promptSpriteRenderer != null)
            {
                promptSpriteRenderer.transform.localScale = new Vector3(0.32f, 0.32f, 1f);
                promptSpriteRenderer.transform.localPosition = new Vector3(0f, 2.25f, 0f);
                Sprite promptSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/KeyPromptE.png");
                if (promptSprite != null) promptSpriteRenderer.sprite = promptSprite;
            }

            if (highlightVisual != null)
            {
                highlightVisual.SetActive(false);
            }
        }

        public void SetHighlight(bool active)
        {
            if (highlightVisual != null)
            {
                highlightVisual.SetActive(active);
            }
        }

        private void UpdateHighlightVisual()
        {
            if (highlightVisual != null && highlightVisual.activeSelf)
            {
                // Stationary ground rune: DOES NOT ROTATE, soft alpha pulse
                if (runeSpriteRenderer != null)
                {
                    float alpha = 0.55f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed));
                    Color c = new Color(0.45f, 0.88f, 1.0f, alpha);
                    runeSpriteRenderer.color = c;
                }

                // نشان اثیری کلید [E]: شناوری نرم، تنفس ابعادی و درخشش نئونی
                if (promptSpriteRenderer != null)
                {
                    float yOffset = 2.25f + Mathf.Sin(Time.unscaledTime * 3.0f) * 0.08f;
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
        private float GetHorizontalInput()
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

        private bool WasJumpPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.wKey.wasPressedThisFrame || Keyboard.current.upArrowKey.wasPressedThisFrame)) return true;
            return false;
#else
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
#endif
        }

        private bool WasLightAttackPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Keyboard.current != null && Keyboard.current.jKey.wasPressedThisFrame) return true;
            return false;
#else
            return Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J);
#endif
        }

        private bool WasHeavyAttackPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) return true;
            if (Keyboard.current != null && Keyboard.current.uKey.wasPressedThisFrame) return true;
            return false;
#else
            return Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.U);
#endif
        }

        private bool WasDashPressed()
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

        private bool WasEjectPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
            return false;
#else
            return Input.GetKeyDown(KeyCode.E);
#endif
        }
        #endregion

        private void OnDrawGizmosSelected()
        {
            // Ground Check Wire Sphere
            Gizmos.color = Color.green;
            Vector2 checkPos = groundCheckPoint != null ? (Vector2)groundCheckPoint.position : (Vector2)transform.position + Vector2.up * 0.15f;
            Gizmos.DrawWireSphere(checkPos, groundCheckRadius);

            // Light Attack Hitbox
            Gizmos.color = Color.cyan;
            Vector2 lightCenter = (Vector2)transform.position + new Vector2(lightHitboxOffset.x * facingDirection, lightHitboxOffset.y);
            Gizmos.DrawWireCube(lightCenter, lightHitboxSize);

            // Heavy Katana Hitbox
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.7f);
            Vector2 heavyCenter = (Vector2)transform.position + new Vector2(heavyHitboxOffset.x * facingDirection, heavyHitboxOffset.y);
            Gizmos.DrawWireCube(heavyCenter, heavyHitboxSize);
        }
    }
}

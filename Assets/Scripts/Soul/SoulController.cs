using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using HollowHost.Core.StateMachine;
using HollowHost.Soul.States;
using HollowHost.Environment;

namespace HollowHost.Soul
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(SpriteRenderer))]
    public class SoulController : MonoBehaviour
    {
        [Header("Movement Settings (حرکت افقی)")]
        [Tooltip("حداکثر سرعت حرکت افقی روح")]
        [Range(2f, 15f)]
        [SerializeField] private float moveSpeed = 5.5f;

        [Header("Weight & Momentum (میزان سنگینی و لختی)")]
        [Tooltip("شتاب شروع حرکت - مقادیر بالاتر واکنش سریع‌تر و شتاب تیزتر می‌دهند")]
        [Range(5f, 60f)]
        [SerializeField] private float acceleration = 30f;

        [Tooltip("میزان ترمز و ایستادن هنگام رها کردن کلید - مقادیر بالاتر سریع‌تر می‌ایستند و سر خوردن را کم می‌کنند")]
        [Range(5f, 60f)]
        [SerializeField] private float deceleration = 22f;

        [Header("Animation Settings (سرعت انیمیشن)")]
        [Tooltip("ضریب سرعت پخش انیمیشن‌ها - می‌توانید در حین پلی مود هم تست کنید")]
        [Range(0.2f, 2.5f)]
        [SerializeField] private float animationSpeed = 1f;

        [Header("Transformation Settings (تنظیمات ورود و خروج)")]
        [Tooltip("مدت زمان انیمیشن ورود به هاست به ثانیه")]
        [Range(0.3f, 3f)]
        [SerializeField] private float enterHostDuration = 1.083f;

        [Tooltip("مدت زمان انیمیشن خروج از هاست به ثانیه")]
        [Range(0.3f, 3f)]
        [SerializeField] private float exitHostDuration = 1.167f;

        [Header("Floating Settings (شناوری عمودی با کد)")]
        [Tooltip("فعال یا غیرفعال کردن شناوری عمودی با کد")]
        [SerializeField] private bool enableFloating = true;

        [Tooltip("دامنه‌ی بالا-پایین رفتن")]
        [Range(0.01f, 0.3f)]
        [SerializeField] private float floatAmplitude = 0.06f;

        [Tooltip("سرعت نوسان بالا-پایین")]
        [Range(0.5f, 10f)]
        [SerializeField] private float floatFrequency = 2.4f;

        [Tooltip("ترنسفورم ویژوال برای اعمال شناوری")]
        [SerializeField] private Transform visualTransform;

        [Header("Components")]
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Rigidbody2D rb;
        [SerializeField] private Collider2D soulCollider;

        [Header("Debug Info")]
        [SerializeField] private string currentStateName;
        [SerializeField] private float currentSpeedX;
        [SerializeField] private bool isPossessing = false;
        [SerializeField] private bool isTransitioning = false;

        public static readonly int AnimIdle = Animator.StringToHash("Soul_Idle");
        public static readonly int AnimWalk = Animator.StringToHash("Soul_Walk");
        public static readonly int AnimStartWalk = Animator.StringToHash("Soul_StartWalk");
        public static readonly int AnimStopWalk = Animator.StringToHash("Soul_StopWalk");
        public static readonly int AnimEnterHost = Animator.StringToHash("Soul_EnterHost");
        public static readonly int AnimExitHost = Animator.StringToHash("Soul_ExitHost");
        public static readonly int AnimDie = Animator.StringToHash("Soul_Die");

        public StateMachine StateMachine { get; private set; }
        public SoulIdleState IdleState { get; private set; }
        public SoulMoveState MoveState { get; private set; }
        public SoulEnterHostState EnterHostState { get; private set; }
        public SoulExitHostState ExitHostState { get; private set; }
        public SoulDieState DieState { get; private set; }

        public Vector2 CurrentVelocity => rb != null ? rb.linearVelocity : Vector2.zero;
        public bool IsInputEnabled { get; private set; } = true;
        public bool IsPossessing => isPossessing;
        public bool IsTransitioning => isTransitioning;

        // Public getters and setters for dynamic tuning
        public float MoveSpeed { get => moveSpeed; set => moveSpeed = value; }
        public float Acceleration { get => acceleration; set => acceleration = value; }
        public float Deceleration { get => deceleration; set => deceleration = value; }
        public float AnimationSpeed { get => animationSpeed; set => animationSpeed = value; }
        public float EnterHostDuration { get => enterHostDuration; set => enterHostDuration = value; }
        public float ExitHostDuration { get => exitHostDuration; set => exitHostDuration = value; }
        public bool EnableFloating { get => enableFloating; set => enableFloating = value; }
        public float FloatAmplitude { get => floatAmplitude; set => floatAmplitude = value; }
        public float FloatFrequency { get => floatFrequency; set => floatFrequency = value; }
        public Transform VisualTransform { get => visualTransform; set => visualTransform = value; }

        private float targetVelocityX = 0f;
        private int currentAnimHash = 0;
        private float floatTimer = 0f;
        private float currentFloatOffset = 0f;

        private void Awake()
        {
            if (visualTransform == null)
            {
                Transform vChild = transform.Find("Visual");
                if (vChild != null) visualTransform = vChild;
            }

            if (rb == null) rb = GetComponent<Rigidbody2D>();
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (soulCollider == null) soulCollider = GetComponent<Collider2D>();
            if (soulCollider != null)
            {
                // روح حالت اترنال/غیرمادی دارد و نباید با هیچ تریگری (مانند چک‌پوینت‌ها، تله‌ها یا پرامپت‌ها) تعامل داشته باشد
                soulCollider.enabled = false;
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 100;
            }

            if (animator != null)
            {
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            }

            // Strictly freeze Y position so Soul only moves Left and Right
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.constraints = RigidbodyConstraints2D.FreezePositionY | RigidbodyConstraints2D.FreezeRotation;

            // Initialize State Machine
            StateMachine = new StateMachine();
            IdleState = new SoulIdleState(this);
            MoveState = new SoulMoveState(this);
            EnterHostState = new SoulEnterHostState(this);
            ExitHostState = new SoulExitHostState(this);
            DieState = new SoulDieState(this);

            StateMachine.OnStateChanged += state => currentStateName = state.GetType().Name;
        }

        private void Start()
        {
            StateMachine.Initialize(IdleState);
            ApplyAnimationSpeed();
        }

        private float unscaledVelocityX = 0f;
        public float CurrentSpeedX => currentSpeedX;

        private void Update()
        {
            if (HollowHost.UI.PauseMenuController.IsPaused)
            {
                if (animator != null && animator.speed != 0f)
                {
                    animator.speed = 0f;
                }
                return;
            }

            // If PossessionManager is not present, fallback to local test
            if (PossessionManager.Instance == null && !isTransitioning && WasInteractPressed())
            {
                if (isPossessing)
                {
                    StateMachine.ChangeState(ExitHostState);
                }
                else
                {
                    StateMachine.ChangeState(EnterHostState);
                }
            }

            StateMachine.Update();

            // When in Astral mode (Time.timeScale == 0), FixedUpdate doesn't run, so we integrate movement here:
            if (Time.timeScale == 0f && !isPossessing && !isTransitioning)
            {
                UpdateUnscaledMovement();
            }
            else
            {
                currentSpeedX = rb != null ? Mathf.Abs(rb.linearVelocity.x) : 0f;
            }

            ApplyAnimationSpeed();
            UpdateFloating();
        }

        private void UpdateUnscaledMovement()
        {
            Vector2 input = GetMovementInput();
            float dt = Time.unscaledDeltaTime;

            if (input.sqrMagnitude > 0.01f)
            {
                targetVelocityX = input.x * moveSpeed;
                unscaledVelocityX = Mathf.MoveTowards(unscaledVelocityX, targetVelocityX, acceleration * dt);
            }
            else
            {
                targetVelocityX = 0f;
                unscaledVelocityX = Mathf.MoveTowards(unscaledVelocityX, 0f, deceleration * dt);
            }

            if (Mathf.Abs(unscaledVelocityX) > 0.001f)
            {
                Vector3 newPos = transform.position + new Vector3(unscaledVelocityX * dt, 0f, 0f);
                GothicGateSoulBarrier.ClampSoulMovement(this, ref newPos, ref unscaledVelocityX);
                transform.position = newPos;
                currentSpeedX = Mathf.Abs(unscaledVelocityX);
            }
            else
            {
                unscaledVelocityX = 0f;
                currentSpeedX = 0f;
            }
        }

        private void LateUpdate()
        {
            if (HollowHost.UI.PauseMenuController.IsPaused) return;

            if (!isPossessing && !isTransitioning)
            {
                Vector3 curPos = transform.position;
                if (GothicGateSoulBarrier.ClampSoulMovement(this, ref curPos, ref unscaledVelocityX))
                {
                    transform.position = curPos;
                    if (rb != null && rb.linearVelocity.x < 0f)
                    {
                        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                    }
                }
            }
        }

        private void UpdateFloating()
        {
            if (visualTransform == null || HollowHost.UI.PauseMenuController.IsPaused) return;

            // Smooth floating using unscaled delta time so it floats even in Time-Freeze mode
            if (enableFloating && !isPossessing && !isTransitioning)
            {
                floatTimer += Time.unscaledDeltaTime * floatFrequency;
                float targetOffset = Mathf.Sin(floatTimer) * floatAmplitude;
                currentFloatOffset = Mathf.MoveTowards(currentFloatOffset, targetOffset, Time.unscaledDeltaTime * 3f);
                visualTransform.localPosition = new Vector3(0f, currentFloatOffset, 0f);
            }
            else
            {
                // Strictly zero floating during E transition (EnterHost / ExitHost) and while possessing host
                currentFloatOffset = 0f;
                visualTransform.localPosition = Vector3.zero;
            }
        }

        private void FixedUpdate()
        {
            if (HollowHost.UI.PauseMenuController.IsPaused) return;
            StateMachine.FixedUpdate();
        }

        private void ApplyAnimationSpeed()
        {
            if (animator == null) return;
            if (HollowHost.UI.PauseMenuController.IsPaused)
            {
                if (animator.speed != 0f) animator.speed = 0f;
                return;
            }

            if (!Mathf.Approximately(animator.speed, animationSpeed))
            {
                animator.speed = animationSpeed;
            }
        }

        /// <summary>
        /// Reads purely horizontal input (Left & Right, A & D).
        /// Vertical input is strictly disabled.
        /// </summary>
        public Vector2 GetMovementInput()
        {
            if (HollowHost.UI.PauseMenuController.IsPaused || !IsInputEnabled || isTransitioning || isPossessing) return Vector2.zero;

            float horizontal = 0f;

#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) horizontal -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) horizontal += 1f;
            }

            if (Gamepad.current != null && Mathf.Approximately(horizontal, 0f))
            {
                Vector2 stick = Gamepad.current.leftStick.ReadValue();
                if (Mathf.Abs(stick.x) > 0.1f)
                {
                    horizontal = Mathf.Sign(stick.x);
                }
            }
#else
            horizontal = Input.GetAxisRaw("Horizontal");
#endif

            return new Vector2(horizontal, 0f);
        }

        /// <summary>
        /// Checks if E key or interact button was pressed this frame.
        /// </summary>
        public bool WasInteractPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
            if (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame) return true;
            return false;
#else
            return Input.GetKeyDown(KeyCode.E);
#endif
        }

        public void ApplyAcceleration(Vector2 input)
        {
            targetVelocityX = input.x * moveSpeed;
            float currentX = rb.linearVelocity.x;
            float newX = Mathf.MoveTowards(currentX, targetVelocityX, acceleration * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector2(newX, 0f);
        }

        public void ApplyDeceleration()
        {
            targetVelocityX = 0f;
            float currentX = rb.linearVelocity.x;
            float newX = Mathf.MoveTowards(currentX, 0f, deceleration * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector2(newX, 0f);
        }

        public void ResetVelocity()
        {
            if (rb != null) rb.linearVelocity = Vector2.zero;
            targetVelocityX = 0f;
            unscaledVelocityX = 0f;
            currentSpeedX = 0f;
        }

        public void SetFacingDirection(bool faceRight)
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = !faceRight;
            }
        }

        public void PlayAnimation(int animHash, bool force = false)
        {
            if (animator == null) return;
            if (!force && currentAnimHash == animHash) return;
            currentAnimHash = animHash;
            animator.Play(animHash, 0, 0f);
        }

        public void SetInputEnabled(bool enabled)
        {
            IsInputEnabled = enabled;
            if (!enabled)
            {
                targetVelocityX = 0f;
                unscaledVelocityX = 0f;
                currentSpeedX = 0f;
            }
        }

        public void SetVisible(bool visible)
        {
            if (spriteRenderer != null) spriteRenderer.enabled = visible;
            if (soulCollider != null) soulCollider.enabled = visible;
        }

        public void SetTransitioning(bool transitioning)
        {
            isTransitioning = transitioning;
            currentFloatOffset = 0f;
            if (visualTransform != null)
            {
                visualTransform.localPosition = Vector3.zero;
            }
            if (!transitioning)
            {
                floatTimer = 0f;
            }
        }

        public void OnEnterHostComplete()
        {
            isTransitioning = false;
            isPossessing = true;
            SetVisible(false);

            if (PossessionManager.Instance != null)
            {
                PossessionManager.Instance.OnEnterHostAnimationFinished();
            }

            Debug.Log("[SoulController] EnterHost complete. Inside host.");
        }

        public void OnExitHostComplete()
        {
            isTransitioning = false;
            isPossessing = false;
            SetVisible(true);
            SetInputEnabled(true);
            IdleState.SkipStopTransition = true;
            StateMachine.ChangeState(IdleState);
            Debug.Log("[SoulController] ExitHost complete. Re-emerged in world.");
        }

        public void Die()
        {
            StateMachine.ChangeState(DieState);
        }

        public void PossessTarget(Vector3 targetPosition)
        {
            EnterHostState.SetTargetPosition(targetPosition);
            StateMachine.ChangeState(EnterHostState);
        }

        public void PossessTarget(Transform targetHost)
        {
            PossessTarget(targetHost != null ? targetHost.position : transform.position);
        }

        public void EjectFromHost(Vector3 spawnPosition)
        {
            transform.position = spawnPosition;
            gameObject.SetActive(true);
            SetInputEnabled(true);
            StateMachine.ChangeState(ExitHostState);
        }

        /// <summary>
        /// Handles damage when player is in Soul form.
        /// Flashes bright crimson red, spawns impact sparks, and shakes camera.
        /// </summary>
        public void TakeDamage(float damage)
        {
            if (HollowHost.UI.PauseMenuController.IsPaused || HollowHost.UI.VideoCutsceneManager.IsCutsceneActive || isPossessing || isTransitioning) return;

            Debug.Log($"[SoulController] Soul took {damage} damage!");
            if (spriteRenderer != null)
            {
                Combat.CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, new Color(1f, 0.12f, 0.12f, 1f), 0.22f);
            }
            Combat.CombatEffects.Instance.SpawnImpactSparks(transform.position, 6);
            Combat.CombatEffects.Instance.TriggerHitStop(0.05f);
            if (CameraSystem.CameraFollow.Instance != null)
            {
                CameraSystem.CameraFollow.Instance.DoShake(0.12f, 0.08f);
            }
        }
    }
}

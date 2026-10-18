using System.Collections;
using UnityEngine;
using HollowHost.Host;
using HollowHost.Environment;
using HollowHost.Audio;

namespace HollowHost.AI
{
    /// <summary>
    /// Enum representing all behavioral states of the Chime AI.
    /// </summary>
    public enum ChimeState
    {
        Patrol,         // Distance > 10: Patrols between waypoints
        AlertStand,     // Distance <= 10: Stops and faces player (under NO condition chases)
        ThrowAttack,    // Distance 2 - 8: Stationary straight spear throw (alternating A/B)
        PanicDash,      // Distance < 2 (1st time only): Dashes backwards away from player
        KnockedDown     // Distance < 2 (Subsequent times): Completely surrendered & vulnerable
    }

    /// <summary>
    /// Chime AI - Spear-wielding enemy AI.
    /// Features:
    /// - Waypoint patrol when player is far (> 10 units).
    /// - Detect & Face player without chasing when within detection range (<= 10 units).
    /// - Straight horizontal projectile throwing with alternating spear types (Type A / Type B) between 2 and 8 units.
    /// - Critical proximity panic dash on first close encounter (< 2 units).
    /// - Surrender / Knocked-down vulnerable state on repeated close encounters.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class ChimeAI : MonoBehaviour
    {
        [Header("Current State Information")]
        [SerializeField] private ChimeState currentState = ChimeState.Patrol;
        [SerializeField] private bool startKnockedDown = false;
        [SerializeField] private bool hasPerformedPanicDash = false;
        [SerializeField] private bool isSurrendered = false;

        [Header("Health & Stats (سلامتی و جان نیزه‌دار / ژاولین - قابل تنظیم در اینسپکتور)")]
        [Tooltip("حداکثر میزان جان ژاولین در حالت انمی (پیش‌فرض: ۱۱۰)")]
        [SerializeField] private float maxHealth = 110f;
        [Tooltip("میزان جان لحظه‌ای ژاولین")]
        [SerializeField] private float currentHealth = 110f;
        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;
        public bool IsKnockedDown => currentState == ChimeState.KnockedDown;

        [Header("Target & Detection Settings")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private string playerTag = "Player";
        [Tooltip("When player is closer than this distance (default 10 units), Chime stops patrolling and faces the player. DOES NOT CHASE.")]
        [SerializeField] private float detectionRange = 10f;

        [Header("Patrol Settings (Player Distance > 10 Units)")]
        [SerializeField] private Transform[] patrolWaypoints;
        [SerializeField] private float patrolSpeed = 2f;
        [SerializeField] private float waypointThreshold = 0.25f;
        [SerializeField] private float patrolWaitDuration = 1.5f;
        [SerializeField] private float autoPatrolDistance = 3.5f;

        private Vector2 autoPointA;
        private Vector2 autoPointB;
        private Vector2 currentAutoTargetPos;
        private bool isUsingAutoPoints = false;

        [Header("Straight Spear Attack Settings (Range: 2 - 8 Units)")]
        [SerializeField] private float minAttackRange = 2f;
        [SerializeField] private float maxAttackRange = 8f;
        [SerializeField] private float attackCooldown = 2.2f;
        [SerializeField] private float attackWindupDuration = 0.42f;
        [SerializeField] private float attackRecoveryDuration = 0.35f;
        [SerializeField] private Transform spearSpawnPoint;
        [SerializeField] private GameObject spearPrefabTypeA;
        [SerializeField] private GameObject spearPrefabTypeB;
        [SerializeField] private float spearSpeed = 28f;
        [Tooltip("ضریب سرعت پخش انیمیشن اتک ژاولین (1.538 برابر باعث می‌شود انیمیشن کامل در 1.2 ثانیه اجرا شود)")]
        [SerializeField] private float attackAnimSpeed = 1.538f;

        [Header("کاستومایز شخصی (Personal Customization)")]
        [Tooltip("فاصله نقطه اسپان پرتابه تیغه/نیزه از ژاولین (X, Y)")]
        [SerializeField] private Vector3 spearSpawnOffset = new Vector3(0.95f, 0.98f, 0f);
        [Tooltip("دمیج تیغه سبک/عادی")]
        [SerializeField] private float spearDamage = 20f;
        [Tooltip("دمیج تیغه بمبی سنگین")]
        [SerializeField] private float bombSpearDamage = 40f;
        [Tooltip("شعاع انفجار تیغه بمبی")]
        [SerializeField] private float bombRadius = 3.2f;

        [Tooltip("سرعت دش عقب‌نشینی ژاولین")]
        [SerializeField] private float panicDashSpeed = 14.0f;
        [Tooltip("مدت زمان دش ژاولین")]
        [SerializeField] private float panicDashDuration = 0.96f;
        [Tooltip("حداکثر تعداد دفعات مجاز دش رو به عقب هنگام نزدیک شدن پلیر (مثلاً ۱ بار، ۲ بار، یا -1 برای نامحدود)")]
        [SerializeField] private int maxPanicDashCount = 1;
        [Tooltip("تعداد دش‌های رو به عقب انجام‌شده توسط ژاولین انمی")]
        [SerializeField] private int currentPanicDashCount = 0;

        [Tooltip("مجوز استفاده از ابیلیتی سنگین تیغه انفجاری بمبی")]
        [SerializeField] private bool allowHeavyAbility = true;

        [Tooltip("کول‌داون پرتاب تیغه به ثانیه")]
        [SerializeField] private float heavyAbilityCooldown = 2.2f;

        [Tooltip("تنظیم تناوب اتک سنگین: تعداد پرتاب‌های سبک/عادی قبل از شلیک یک تیغه بمبی سنگین (مثلاً ۳ یعنی ۳ تیغه عادی سپس ۱ تیغه بمبی)")]
        [SerializeField] private int lightAttacksBeforeHeavy = 3;

        [Tooltip("قدرت پرش رو به بالا ژاولین (ارتفاع جامپ بر حسب سرعت عمودی)")]
        [SerializeField] private float jumpForce = 11.5f;

        [Tooltip("سرعت پرش رو به جلو ژاولین (خیزش افقی در حین پرش)")]
        [SerializeField] private float jumpForwardSpeed = 4.6f;

        public Vector3 SpearSpawnOffset { get => spearSpawnOffset; set => spearSpawnOffset = value; }
        public float PanicDashSpeed { get => panicDashSpeed; set => panicDashSpeed = value; }
        public float PanicDashDuration { get => panicDashDuration; set => panicDashDuration = value; }
        public int MaxPanicDashCount { get => maxPanicDashCount; set => maxPanicDashCount = value; }
        public int CurrentPanicDashCount { get => currentPanicDashCount; set => currentPanicDashCount = value; }
        public bool AllowHeavyAbility { get => allowHeavyAbility; set => allowHeavyAbility = value; }
        public float HeavyAbilityCooldown { get => heavyAbilityCooldown; set => heavyAbilityCooldown = value; }
        public int LightAttacksBeforeHeavy { get => lightAttacksBeforeHeavy; set => lightAttacksBeforeHeavy = Mathf.Max(0, value); }
        public float JumpForce { get => jumpForce; set => jumpForce = value; }
        public float JumpForwardSpeed { get => jumpForwardSpeed; set => jumpForwardSpeed = value; }
        public float AttackAnimSpeed { get => attackAnimSpeed; set => attackAnimSpeed = Mathf.Max(0.1f, value); }

        [Header("Critical Distance & Panic Dash (دش ۳ فاز فانتوم مشابه هاست)")]
        [Tooltip("Threshold where player gets dangerously close. Triggers backward dash.")]
        [SerializeField] private float criticalDistance = 2.2f;
        [SerializeField] private float postDashRecoveryDuration = 0.2f;

        [Header("Movement & Physics Options")]
        [Tooltip("If true, treats character as a 2D Platformer (moves along X axis, keeps gravity intact). If false, moves freely in 2D (Top-Down).")]
        [SerializeField] private bool isPlatformer2D = true;

        [Header("Animation")]
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer spriteRenderer;

        // References & Internal Variables
        private Rigidbody2D rb;
        private int currentWaypointIndex = 0;
        private bool isWaitingAtWaypoint = false;
        private float attackCooldownTimer = 0f;
        private float dashCooldownTimer = 0f;
        private Coroutine activeActionCoroutine = null;
        private UI.EnemyHealthBar healthBar;

        // Bomb spear counter (تناوب پرتاب همانند حالت هاست: پرتاب‌های زوج انفجاری هستند)
        private int spearThrowCycle = 0;

        // Animator parameter hashes (matches JavelinAnimatorController)
        private static readonly int StateHash = Animator.StringToHash("State");
        private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
        private static readonly int IsPatrollingHash = Animator.StringToHash("IsPatrolling");
        private static readonly int ThrowAttackHash = Animator.StringToHash("ThrowAttack");

        // Public Accessors
        public ChimeState CurrentState => currentState;
        public bool HasPerformedPanicDash => hasPerformedPanicDash;
        public bool IsSurrendered => isSurrendered;

        private void Awake()
        {
            if (maxHealth <= 0f) maxHealth = 110f;
            if (currentHealth <= 0f || currentHealth > maxHealth)
            {
                currentHealth = maxHealth;
            }

            var javelinHost = GetComponent<HollowHost.Host.JavelinHostController>();
            if (javelinHost != null)
            {
                javelinHost.SpearSpawnOffset = spearSpawnOffset;
                javelinHost.DashSpeed = panicDashSpeed;
                javelinHost.DashDuration = panicDashDuration;
                javelinHost.AllowHeavyAbility = allowHeavyAbility;
                javelinHost.HeavyAbilityCooldown = heavyAbilityCooldown;
                javelinHost.JumpForce = jumpForce;
                javelinHost.JumpForwardSpeed = jumpForwardSpeed;
            }

            rb = GetComponent<Rigidbody2D>();
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
                if (spriteRenderer == null)
                {
                    spriteRenderer = GetComponentInChildren<SpriteRenderer>();
                }
            }
            if (animator == null)
            {
                animator = GetComponent<Animator>();
                if (animator == null)
                {
                    animator = GetComponentInChildren<Animator>();
                }
            }

            Collider2D col = GetComponent<Collider2D>();
            if (col != null)
            {
                Combat.CharacterCollisionManager.RegisterCharacter(gameObject);
            }

            var colAdapter = GetComponent<Combat.CharacterColliderAdapter>();
            if (colAdapter == null)
            {
                colAdapter = gameObject.AddComponent<Combat.CharacterColliderAdapter>();
            }


            if (spearPrefabTypeA == null)
            {
#if UNITY_EDITOR
                spearPrefabTypeA = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Javelin/Spear.prefab");
#endif
            }
            if (spearPrefabTypeB == null)
            {
#if UNITY_EDITOR
                spearPrefabTypeB = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Javelin/Spear1.prefab");
#endif
            }

            var host = GetComponent<HollowHost.Host.HostController>();
            if (host != null)
            {
                if (host.StartKnockedDown) startKnockedDown = true;
                jumpForce = host.JumpForce;
                jumpForwardSpeed = host.JumpForwardSpeed;
            }

            if (HollowHost.Save.SaveManager.IsEntitySavedAsKnockedDown(gameObject.name))
            {
                startKnockedDown = true;
            }
        }

        private void OnValidate()
        {
            if (maxHealth <= 0f) maxHealth = 110f;
            if (!Application.isPlaying)
            {
                currentHealth = maxHealth;
            }

            var host = GetComponent<HollowHost.Host.JavelinHostController>();
            if (host != null)
            {
                if (host.SpearSpawnOffset != spearSpawnOffset) host.SpearSpawnOffset = spearSpawnOffset;
                if (host.DashSpeed != panicDashSpeed) host.DashSpeed = panicDashSpeed;
                if (host.DashDuration != panicDashDuration) host.DashDuration = panicDashDuration;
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

            // Physics & Gravity Setup: ensure Javelin falls to and stays grounded on the floor
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.simulated = true;
            rb.gravityScale = 2.0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            // Sorting Order: Active enemy renders behind player (25) and ahead of knocked down (5)
            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 15;
            }

            // Spawn overhead health bar (positioned cleanly right above head)
            healthBar = UI.EnemyHealthBar.Create(transform, 0.35f, "Javelin", maxHealth);
            if (healthBar != null)
            {
                healthBar.SetHealth(currentHealth, maxHealth);
            }

            // Auto-locate player if not assigned in Inspector
            if (playerTransform == null)
            {
                playerTransform = HollowHost.Host.HostController.GetCurrentPlayerTarget();
            }

            // Patrol Target Initialization (Auto-patrol if no waypoints assigned)
            if (patrolWaypoints != null && patrolWaypoints.Length > 0)
            {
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

        private void Update()
        {
            // If in Surrendered / KnockedDown state, completely halt AI logic (ready for Possession / Soul Host)
            if (currentState == ChimeState.KnockedDown)
            {
                StopMovement();
                return;
            }

            // In Astral / Soul mode, Pause, or when world time is frozen, enemies must be completely frozen and never turn towards the Soul
            if (HollowHost.UI.PauseMenuController.IsPaused || Time.timeScale <= 0.001f || (HollowHost.Soul.PossessionManager.Instance != null && HollowHost.Soul.PossessionManager.Instance.IsSoulForm))
            {
                StopMovement();
                return;
            }

            // Dynamic player target tracking (ensures AI tracks player across host changes, ignoring soul form)
            Transform currentTarget = HollowHost.Host.HostController.GetCurrentPlayerTarget();
            if (currentTarget != null && currentTarget != transform && !IsTargetSoul(currentTarget))
            {
                playerTransform = currentTarget;
            }

            // Always face towards the player whenever aware / in combat (never face the soul)
            if (playerTransform != null && !IsTargetSoul(playerTransform))
            {
                FaceTarget(playerTransform.position);
            }

            // Decrement attack & dash cooldowns
            if (attackCooldownTimer > 0f)
            {
                attackCooldownTimer -= Time.deltaTime;
            }
            if (dashCooldownTimer > 0f)
            {
                dashCooldownTimer -= Time.deltaTime;
            }

            // State Machine Tick
            switch (currentState)
            {
                case ChimeState.Patrol:
                    HandlePatrol();
                    break;

                case ChimeState.AlertStand:
                    HandleAlertStand();
                    break;

                case ChimeState.ThrowAttack:
                case ChimeState.PanicDash:
                    // Driven by Coroutines; do not interrupt with regular state polling
                    break;
            }
        }

        #region Patrol Logic
        private void HandlePatrol()
        {
            // Check if player is detected within detection range
            if (IsPlayerDetected())
            {
                TransitionToState(ChimeState.AlertStand);
                return;
            }

            if (isWaitingAtWaypoint)
            {
                StopMovement();
                return;
            }

            Vector2 targetPos;
            if (isUsingAutoPoints)
            {
                targetPos = currentAutoTargetPos;
            }
            else
            {
                if (patrolWaypoints == null || patrolWaypoints.Length == 0)
                {
                    StopMovement();
                    return;
                }

                Transform targetWaypoint = patrolWaypoints[currentWaypointIndex];
                if (targetWaypoint == null)
                {
                    StopMovement();
                    return;
                }
                targetPos = targetWaypoint.position;
            }

            // Move towards the current waypoint/auto target
            MoveTowardsTarget(targetPos, patrolSpeed);

            // Trigger Walk / Patrol Animation
            if (animator != null)
            {
                animator.SetBool(IsPatrollingHash, true);
                animator.SetBool(IsWalkingHash, true);
                animator.SetInteger(StateHash, 1);
            }

            // Check if reached current target
            float distanceToTarget = Mathf.Abs(transform.position.x - targetPos.x);
            if (distanceToTarget <= waypointThreshold)
            {
                StartCoroutine(PatrolWaitRoutine());
            }
        }

        private IEnumerator PatrolWaitRoutine()
        {
            isWaitingAtWaypoint = true;
            StopMovement();

            // Trigger Patrol Idle / Pause Animation
            if (animator != null)
            {
                animator.SetBool(IsPatrollingHash, false);
                animator.SetBool(IsWalkingHash, false);
                animator.SetInteger(StateHash, 0);
            }

            yield return new WaitForSeconds(patrolWaitDuration);

            if (isUsingAutoPoints)
            {
                currentAutoTargetPos = (currentAutoTargetPos == autoPointB) ? autoPointA : autoPointB;
            }
            else if (patrolWaypoints != null && patrolWaypoints.Length > 0)
            {
                currentWaypointIndex = (currentWaypointIndex + 1) % patrolWaypoints.Length;
            }

            isWaitingAtWaypoint = false;
        }
        #endregion

        #region Alert & Stand Logic (NO CHASE)
        private void HandleAlertStand()
        {
            // If player reference is lost, return to patrol
            if (playerTransform == null)
            {
                TransitionToState(ChimeState.Patrol);
                return;
            }

            float distToPlayer = GetDistance(transform.position, playerTransform.position);

            // Player left detection range (> 10 units): Return to Patrol
            if (distToPlayer > detectionRange)
            {
                TransitionToState(ChimeState.Patrol);
                return;
            }

            // STRICT REQUIREMENT: Chime NEVER chases the player.
            // He remains completely stationary in his current spot and only rotates to face the player.
            StopMovement();
            FaceTarget(playerTransform.position);

            // Trigger Alert Idle Animation
            if (animator != null)
            {
                animator.SetBool(IsPatrollingHash, false);
                animator.SetBool(IsWalkingHash, false);
                animator.SetInteger(StateHash, 0);
            }

            // 1. Critical Distance Check (< 2.2 units): Tactical backward dash to maintain distance
            if (distToPlayer < criticalDistance)
            {
                bool canDash = (maxPanicDashCount < 0) || (currentPanicDashCount < maxPanicDashCount);
                if (canDash && dashCooldownTimer <= 0f)
                {
                    TransitionToState(ChimeState.PanicDash);
                    return;
                }
            }

            // 2. Spear Attack Range Check (within maxAttackRange)
            if (distToPlayer <= maxAttackRange && attackCooldownTimer <= 0f)
            {
                TransitionToState(ChimeState.ThrowAttack);
                return;
            }
        }
        #endregion

        #region Straight Spear Throw Attack (Normal Spears & Bomb Spear Cycle - دقیقا مطابق هاست)
        private void EnsureSpearPrefabs()
        {
            if (spearPrefabTypeA == null)
            {
#if UNITY_EDITOR
                spearPrefabTypeA = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Javelin/Spear.prefab");
#endif
            }
            if (spearPrefabTypeB == null)
            {
#if UNITY_EDITOR
                spearPrefabTypeB = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Javelin/Spear1.prefab");
#endif
            }
        }

        private IEnumerator ThrowAttackRoutine()
        {
            StopMovement();

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            float originalAnimSpeed = animator != null ? animator.speed : 1f;
            float currentAnimSpeed = attackAnimSpeed > 0.05f ? attackAnimSpeed : 1.538f;

            // Trigger Spear Throw Attack Animation (Windup through Release)
            if (animator != null)
            {
                animator.speed = currentAnimSpeed;
                animator.SetBool(IsPatrollingHash, false);
                animator.SetBool(IsWalkingHash, false);
                animator.SetInteger(StateHash, 2);
                animator.Play("Attack", 0, 0f);
            }

            // فاز ۱: آماده‌سازی و کشش دست تا لحظه دقیق باز شدن دست (فریم ۱۱ در ثانیه ۰.۴۲ مقیاس‌شده با سرعت)
            yield return new WaitForSeconds(0.42f / currentAnimSpeed);
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // فاز ۲: دقیقاً در لحظه باز شدن دست - پرتاب برق‌آسا و متناوب چاقو/تیغه از آستین
            EnsureSpearPrefabs();
            spearThrowCycle++;
            // تناوب پرتاب: بررسی اتک سنگین طبق تناوب تنظیم شده در کاستومایز شخصی
            bool isBombSpear = false;
            if (allowHeavyAbility)
            {
                if (lightAttacksBeforeHeavy <= 0)
                {
                    isBombSpear = true; // تمام پرتاب‌ها سنگین هستند
                }
                else
                {
                    // اگر مثلاً روی ۳ باشد: پرتاب‌های ۱ و ۲ و ۳ عادی هستند و پرتاب ۴ بمبی سنگین است
                    isBombSpear = (spearThrowCycle % (lightAttacksBeforeHeavy + 1) == 0);
                }
            }

            GameObject chosenSpearPrefab = isBombSpear ? (spearPrefabTypeB != null ? spearPrefabTypeB : spearPrefabTypeA) : (spearPrefabTypeA != null ? spearPrefabTypeA : spearPrefabTypeB);

            // تعیین موقعیت دقیق پرتاب در ارتفاع دست (همگام با هاست)
            Vector3 spawnPos = spearSpawnPoint != null ? spearSpawnPoint.position : transform.position + new Vector3(facingDirection * spearSpawnOffset.x, spearSpawnOffset.y, 0f);
            if (chosenSpearPrefab != null)
            {
                GameObject spearInstance = Instantiate(chosenSpearPrefab, spawnPos, Quaternion.identity);
                ChimeSpearProjectile projectile = spearInstance.GetComponent<ChimeSpearProjectile>();
                if (projectile != null)
                {
                    float speed = spearSpeed > 0f ? spearSpeed : 28.0f;
                    projectile.Initialize(new Vector2(facingDirection, 0f), speed, isBombSpear ? bombSpearDamage : spearDamage, playerTag, GetComponent<Collider2D>(), null, 2.0f);
                    if (isBombSpear)
                    {
                        projectile.SetExplosive(true, bombSpearDamage, bombRadius);
                        GameAudioManager.PlaySpearThrowHeavy(transform.position);
                        Debug.Log("[ChimeAI] Enemy Javelin threw EXPLOSIVE BOMB SPEAR with fiery trail!");
                    }
                    else
                    {
                        GameAudioManager.PlaySpearThrowLight(transform.position);
                    }
                }
            }

            // افکت گرد و خاک در لحظه پرتاب تیغه از آستین دست
            if (Combat.CombatEffects.Instance != null)
            {
                Combat.CombatEffects.Instance.SpawnDustPuff(transform.position, isBombSpear ? 1.4f : 1.0f);
            }

            if (CameraSystem.CameraFollow.Instance != null)
            {
                CameraSystem.CameraFollow.Instance.DoShake(isBombSpear ? 0.14f : 0.09f, isBombSpear ? 0.09f : 0.06f);
            }

            // لگد تیز و مقطعی رو به عقب پرتاب چاقو (دقیقا همانند هاست)
            rb.linearVelocity = new Vector2(-facingDirection * 1.2f, rb.linearVelocity.y);
            yield return new WaitForSeconds(0.10f / currentAnimSpeed);
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // فاز ۳: تکمیل کشش دست و پخش کامل انیمیشن ریکاوری بدون پرش به آیدل (۱.۳۲ ثانیه مقیاس‌شده با سرعت انیمیشن)
            yield return new WaitForSeconds(1.32f / currentAnimSpeed);

            if (animator != null)
            {
                animator.speed = originalAnimSpeed;
                animator.SetInteger(StateHash, 0);
            }

            // تنظیم کول‌داون حمله:
            // اگر اتک بمبی سنگین بود از Heavy Ability Cooldown استفاده می‌شود (حتی اگر 0 باشد)،
            // در غیر این صورت دقیقاً از Attack Cooldown تنظیم شده در اینسپکتور استفاده می‌گردد.
            if (isBombSpear)
            {
                attackCooldownTimer = Mathf.Max(0f, heavyAbilityCooldown);
            }
            else
            {
                attackCooldownTimer = Mathf.Max(0f, attackCooldown);
            }

            activeActionCoroutine = null;
            TransitionToState(ChimeState.AlertStand);
        }
        #endregion

        #region Panic Dash Logic (دش ۳ فاز فانتوم با سایه‌های شبح - دقیقا مشابه هاست)
        private IEnumerator PanicDashRoutine()
        {
            currentPanicDashCount++;
            hasPerformedPanicDash = (maxPanicDashCount >= 0 && currentPanicDashCount >= maxPanicDashCount);
            StopMovement();

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            if (animator != null)
            {
                animator.Play("Dash", 0, 0f);
            }

            // ذخیره رنگ اصلی و تیره/تار کردن کاراکتر در حین دش
            Color originalColor = spriteRenderer != null ? spriteRenderer.color : Color.white;
            Color dashShadowColor = new Color(0.12f, 0.14f, 0.22f, 0.90f);
            if (spriteRenderer != null)
            {
                spriteRenderer.color = dashShadowColor;
            }

            float originalGrav = rb.gravityScale;
            rb.gravityScale = 0f;

            // فازبندی دقیق متناسب با dashDuration (۰.۹۶ ثانیه)
            float dashDuration = 0.96f;
            float dashSpeed = 14.0f;
            float windupTime = dashDuration * 0.0625f; // فریم ۰ تا ۷ (~0.06s)
            float rushTime = dashDuration * 0.625f;    // فریم ۸ تا ۳۸ (~0.60s)
            float brakeTime = dashDuration * 0.3125f;  // فریم ۳۹ تا ۴۸ (~0.30s)

            // ژاولین به عقب دش می‌زند (خلاف جهت نگاه)
            float dashDir = -facingDirection;

            // فاز ۱: خیزش اولیه نینجا
            rb.linearVelocity = new Vector2(dashDir * 4.0f, 0f);
            yield return new WaitForSeconds(windupTime);

            // فاز ۲: راش فانتوم و پرواز برشی سرعتی همراه با رد سایه‌های شبح
            if (Combat.CombatEffects.Instance != null)
            {
                Combat.CombatEffects.Instance.SpawnDustPuff(transform.position, 1.4f);
            }
            GameAudioManager.PlayDash(transform.position);
            rb.linearVelocity = new Vector2(dashDir * dashSpeed, 0f);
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

            dashCooldownTimer = 3.5f;
            activeActionCoroutine = null;
            TransitionToState(ChimeState.AlertStand);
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

        #region Knocked Down / Surrender State
        /// <summary>
        /// Puts Chime into a completely surrendered, vulnerable state.
        /// Chime drops weapons, remains motionless, and cannot attack.
        /// Prepared for Hollow-Host's Soul Possession mechanics.
        /// </summary>
        private void EnterKnockedDownState()
        {
            isSurrendered = true;
            StopMovement();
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

            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 2.0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;

            var host = GetComponent<HollowHost.Host.JavelinHostController>();
            if (host != null)
            {
                host.SetKnockedDown(true);
            }

            if (activeActionCoroutine != null)
            {
                StopCoroutine(activeActionCoroutine);
                activeActionCoroutine = null;
            }

            // Graceful transition: Idle first, then KnockedDown
            if (startKnockedDown)
            {
                // Started knocked down - skip idle transition
                if (animator != null)
                {
                    animator.SetBool(IsPatrollingHash, false);
                    animator.SetBool(IsWalkingHash, false);
                    animator.Play("KnockedDown_Rest", 0, 0f);
                }
            }
            else
            {
                StartCoroutine(JavelinKnockDownRoutine());
            }

            Debug.Log($"[ChimeAI] {gameObject.name} has been defeated and entered KnockedDown / Vulnerable state!");
        }

        /// <summary>
        /// Public method to knock down Chime directly (called by HostController or game events).
        /// </summary>
        public void KnockDown(bool instantRest = false)
        {
            if (instantRest)
            {
                KnockDownDirectRest();
                return;
            }
            TransitionToState(ChimeState.KnockedDown);
        }

        public void KnockDownDirectRest()
        {
            StopAllCoroutines();
            activeActionCoroutine = null;
            StopMovement();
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

            currentState = ChimeState.KnockedDown;
            var host = GetComponent<HollowHost.Host.JavelinHostController>();
            if (host != null && !host.IsKnockedDown)
            {
                host.ForceKnockDownRestDirect();
            }

            if (animator != null)
            {
                animator.SetBool(IsPatrollingHash, false);
                animator.SetBool(IsWalkingHash, false);
                animator.Play("KnockedDown_Rest", 0, 1.0f);
                animator.Update(0f);
            }
        }

        public void ResetToAliveState(float hp, float maxHp)
        {
            StopAllCoroutines();
            activeActionCoroutine = null;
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
                healthBar = UI.EnemyHealthBar.Create(transform, 0.35f, "Javelin", maxHealth);
            }

            playerTransform = HollowHost.Host.HostController.GetCurrentPlayerTarget();
            currentState = ChimeState.Patrol;
            if (isUsingAutoPoints || patrolWaypoints == null || patrolWaypoints.Length == 0)
            {
                isUsingAutoPoints = true;
                autoPointA = new Vector2(transform.position.x - autoPatrolDistance, transform.position.y);
                autoPointB = new Vector2(transform.position.x + autoPatrolDistance, transform.position.y);
                currentAutoTargetPos = autoPointB;
            }
            if (animator != null)
            {
                animator.SetBool(IsPatrollingHash, false);
                animator.SetBool(IsWalkingHash, false);
                animator.SetInteger(StateHash, 0);
                animator.Play("Idle", 0, 0f);
                animator.Update(0f);
            }
            enabled = true;
        }


        /// <summary>
        /// Handles incoming damage, triggers red damage flash and updates health bar without interrupting attacks.
        /// </summary>
        public void TakeDamage(float damage)
        {
            if (currentState == ChimeState.KnockedDown) return;

            currentHealth -= damage;
            Debug.Log($"[ChimeAI] {gameObject.name} took {damage} damage! Remaining Health: {currentHealth}");

            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                Combat.CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, new Color(1f, 0.12f, 0.12f, 1f), 0.20f);
            }

            if (Combat.CombatEffects.Instance != null)
            {
                Combat.CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.2f, 6);
                Combat.CombatEffects.Instance.TriggerHitStop(0.045f);
            }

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

        /// <summary>
        /// Public method to revive or reset Chime from KnockedDown state if needed by gameplay systems.
        /// </summary>
        public void Revive()
        {
            isSurrendered = false;
            currentPanicDashCount = 0;
            hasPerformedPanicDash = false;
            TransitionToState(ChimeState.AlertStand);
        }

        /// <summary>
        /// Restores health and updates UI health bar, used by checkpoint loading.
        /// </summary>
        public void RestoreHealth(float hp, float maxHp = -1f)
        {
            if (maxHp > 0f) maxHealth = maxHp;
            currentHealth = Mathf.Clamp(hp, 0f, maxHealth);
            if (healthBar != null)
            {
                healthBar.SetHealth(currentHealth, maxHealth);
            }
        }

        /// <summary>
        /// Plays full knockdown falling animation upon defeat, then transitions to resting pose.
        /// </summary>
        private IEnumerator JavelinKnockDownRoutine()
        {
            var host = GetComponent<HollowHost.Host.JavelinHostController>();
            if (host != null && host.IsPossessed)
            {
                yield break;
            }

            if (animator != null)
            {
                animator.SetBool(IsPatrollingHash, false);
                animator.SetBool(IsWalkingHash, false);
                animator.Play("KnockedDown", 0, 0f);
            }

            // Javelin_KnockedDown clip is ~1.92s long. Allow complete collapse animation to play.
            float duration = 1.92f;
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
                if (animator != null)
                {
                    animator.Play("KnockedDown_Rest", 0, 0f);
                }
            }
        }
        #endregion

        #region State Transition Manager
        private void TransitionToState(ChimeState newState)
        {
            if (currentState == newState) return;

            // Stop any ongoing attack or dash coroutine before transitioning
            if (activeActionCoroutine != null)
            {
                StopCoroutine(activeActionCoroutine);
                activeActionCoroutine = null;
                if (animator != null) animator.speed = 1f;
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.white;
            }

            currentState = newState;

            switch (currentState)
            {
                case ChimeState.Patrol:
                    isWaitingAtWaypoint = false;
                    break;

                case ChimeState.AlertStand:
                    StopMovement();
                    if (animator != null)
                    {
                        animator.SetBool(IsPatrollingHash, false);
                        animator.SetBool(IsWalkingHash, false);
                        animator.SetInteger(StateHash, 0);
                    }
                    break;

                case ChimeState.ThrowAttack:
                    activeActionCoroutine = StartCoroutine(ThrowAttackRoutine());
                    break;

                case ChimeState.PanicDash:
                    activeActionCoroutine = StartCoroutine(PanicDashRoutine());
                    break;

                case ChimeState.KnockedDown:
                    EnterKnockedDownState();
                    break;
            }
        }
        #endregion

        #region Movement & Physics Helpers
        private void MoveTowardsTarget(Vector2 targetPos, float speed)
        {
            FaceTarget(targetPos);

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
            if (animator != null)
            {
                animator.SetBool(IsWalkingHash, false);
                animator.SetBool(IsPatrollingHash, false);
            }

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

        private int facingDirection = 1;
        public int FacingDirection => facingDirection;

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
                Vector3 scale = transform.localScale;
                scale.x = Mathf.Abs(scale.x);
                transform.localScale = scale;
            }
        }

        private float GetDistance(Vector2 a, Vector2 b)
        {
            return Vector2.Distance(a, b);
        }

        private bool IsPlayerDetected()
        {
            if (playerTransform == null || IsTargetSoul(playerTransform)) return false;

            return GetDistance(transform.position, playerTransform.position) <= detectionRange;
        }

        private bool IsTargetSoul(Transform target)
        {
            if (target == null) return false;
            return target.GetComponent<HollowHost.Soul.SoulController>() != null ||
                   target.GetComponentInParent<HollowHost.Soul.SoulController>() != null ||
                   target.name.ToLower().Contains("soul");
        }
        #endregion

        #region Editor Visualization (Gizmos)
        private void OnDrawGizmosSelected()
        {
            // 1. Hurtbox (محدوده دریافت ضربه ژاولین/چایم)
            Collider2D bodyCol = GetComponent<Collider2D>();
            if (bodyCol != null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.85f); // سبز فسفری
                Gizmos.DrawWireCube(bodyCol.bounds.center, bodyCol.bounds.size);
            }

            // 2. Spear Spawn Point & Straight Trajectory Preview (Bright White - سفید درخشان)
            float gizmoDirX = (spriteRenderer != null && spriteRenderer.flipX) ? -1f : (transform.localScale.x > 0 ? 1f : -1f);
            Vector3 spawnPos = spearSpawnPoint != null ? spearSpawnPoint.position : transform.position + new Vector3(gizmoDirX * spearSpawnOffset.x, spearSpawnOffset.y, 0f);
            Gizmos.color = Color.white; // سفید درخشان
            Gizmos.DrawWireSphere(spawnPos, 0.15f);
            float dirX = transform.localScale.x > 0 ? 1f : -1f;
            Gizmos.DrawRay(spawnPos, new Vector3(dirX * maxAttackRange, 0f, 0f));
        }
        #endregion
    }
}

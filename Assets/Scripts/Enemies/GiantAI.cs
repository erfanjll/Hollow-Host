using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.Combat;
using HollowHost.CameraSystem;
using HollowHost.Host;
using HollowHost.Environment;
using HollowHost.Audio;

namespace HollowHost.AI
{
    public enum GiantState
    {
        Idle,
        Chase,
        SlamAttack,
        MeleeSmash,
        KnockedDown // Prepared for the Soul Host / Possession mechanic
    }

    public enum GiantLevel
    {
        [InspectorName("Level 1 (Easy / ضعیف‌تر -۱۵)")]
        Level1 = 1,
        [InspectorName("Level 2 (Standard / پایه)")]
        Level2 = 2,
        [InspectorName("Level 3 (Hard / قوی‌تر +۱۵)")]
        Level3 = 3
    }

    [System.Serializable]
    public struct GiantLevelConfig
    {
        [Tooltip("دمیج ضربه نزدیک با پتک (Melee Smash Damage)")]
        public float meleeDamage;
        [Tooltip("دمیج کوبش مستقیم سر پتک به هدف (Direct Slam Damage)")]
        public float slamDamage;
        [Tooltip("دمیج پرتابه موج شوک زمینی حاصل از کوبش پتک (Shockwave Damage)")]
        public float shockwaveDamage;

        public GiantLevelConfig(float melee, float slam, float shockwave)
        {
            meleeDamage = melee;
            slamDamage = slam;
            shockwaveDamage = shockwave;
        }
    }

    [RequireComponent(typeof(Rigidbody2D))]
    public class GiantAI : MonoBehaviour
    {
        [Header("State Information")]
        [SerializeField] private GiantState currentState = GiantState.Idle;
        [SerializeField] private bool startKnockedDown = false;

        [Header("Health & Stats (سلامتی و جان جاینت - قابل تنظیم در اینسپکتور)")]
        [Tooltip("حداکثر میزان جان جاینت در حالت انمی (پیش‌فرض: ۱۸۰)")]
        [SerializeField] private float maxHealth = 180f;
        [Tooltip("میزان جان لحظه‌ای جاینت")]
        [SerializeField] private float currentHealth = 180f;
        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;

        #region Level & Difficulty Settings (سیستم سطح‌بندی جاینت دشمن)
        [Header("--- تنظیمات لول انمی (Enemy Level System) ---")]
        [Tooltip("سطح دشواری این جاینت دشمن (فقط برای انمی، نه هاست). با تغییر لول، دمیج‌ها متناسب با پریست لول آپدیت می‌شوند.")]
        [SerializeField] private GiantLevel giantLevel = GiantLevel.Level1;

        [Tooltip("اگر فعال باشد، با تغییر لول در اینسپکتور یا هنگام اجرای بازی، دمیج‌ها خودکار با پریست لول هماهنگ می‌شوند.")]
        [SerializeField] private bool autoSyncDamageWithLevel = true;

        [Header("Level Damage Presets (تنظیمات مقادیر دمیج هر لول در اینسپکتور)")]
        [Tooltip("تنظیمات دمیج لول ۱ (پیش‌فرض: ۱۵ تا کمتر از حالت پایه) -> Melee: 35, Slam: 45, Shockwave: 45")]
        [SerializeField] private GiantLevelConfig level1Config = new GiantLevelConfig(35f, 45f, 45f);

        [Tooltip("تنظیمات دمیج لول ۲ (حالت پایه و نرمال) -> Melee: 50, Slam: 60, Shockwave: 60")]
        [SerializeField] private GiantLevelConfig level2Config = new GiantLevelConfig(50f, 60f, 60f);

        [Tooltip("تنظیمات دمیج لول ۳ (حالت سخت: ۱۵ تا بیشتر از حالت پایه) -> Melee: 65, Slam: 75, Shockwave: 75")]
        [SerializeField] private GiantLevelConfig level3Config = new GiantLevelConfig(65f, 75f, 75f);
        #endregion

        [Header("Target & Detection Settings")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private string playerTag = "Player";
        [Tooltip("Idle threshold distance: Giant stays completely still if player is farther than this distance (default 10 units).")]
        [SerializeField] private float detectionRange = 10f;
        [SerializeField] private LayerMask targetLayer;

        [Header("Heavy Movement Settings")]
        [Tooltip("Slow and heavy walking speed (no dashing).")]
        [SerializeField] private float chaseSpeed = 2.2f;

        [Header("Slam / AOE Attack Settings (Mid-Range 6 - 8 Units)")]
        [SerializeField] private float slamMinRange = 5f;
        [SerializeField] private float slamMaxRange = 8f;
        [Tooltip("شعاع برخورد مستقیم و فیزیکی سر پتک به زمین (فقط اهدافی که دقیقاً زیر سر پتک قرار دارند آسیب مستقیم می‌بینند)")]
        [SerializeField] private float hammerImpactRadius = 1.35f;
        [Tooltip("میزان دمیج مستقیم کوبش فیزیکی پتک روی سر هدف")]
        [SerializeField] private float slamDamage = 45f;
        [Tooltip("میزان دمیج موج شوک زمینی و صاعقه پتک")]
        [SerializeField] private float shockwaveDamage = 45f;
        [SerializeField] private float slamCooldown = 7f;
        [Tooltip("مدت زمان بالا بردن پتک (در انیمیشن ۴۹ فریمی ۲۵ فریم بر ثانیه = ۰.۷۰ ثانیه)")]
        [SerializeField] private float slamWindupTime = 0.70f;
        [Tooltip("مدت زمان ریکاوری و اتمام انیمیشن کوبش پتک (۱.۲۶ ثانیه)")]
        [SerializeField] private float slamRecoveryTime = 1.26f;
        [Header("Shockwave Projectile (موج انرژی دوربرد پتک)")]
        [SerializeField] private GameObject shockwavePrefab;

        [Header("کاستومایز شخصی (Personal Customization)")]
        [Tooltip("فاصله مرکز کولایدر ضربه مشت/اسمش افقی از جاینت (X, Y) - زرد در Scene")]
        [SerializeField] private Vector2 meleeHitboxOffset = new Vector2(1.70f, 1.45f);
        [Tooltip("ابعاد کولایدر ضربه مشت/اسمش افقی (عرض و ارتفاع)")]
        [SerializeField] private Vector2 meleeHitboxSize = new Vector2(3.30f, 2.40f);

        [Tooltip("مجوز استفاده از ابیلیتی سنگین کوبش پتک به زمین (اگر غیرفعال باشد پتک را به زمین نمی‌کوبد)")]
        [SerializeField] private bool allowHeavyAbility = true;

        [Tooltip("کول‌داون ضربه سنگین کوبش پتک به زمین به ثانیه")]
        [SerializeField] private float heavyAbilityCooldown = 7.0f;

        public Vector2 MeleeHitboxOffset { get => meleeHitboxOffset; set => meleeHitboxOffset = value; }
        public Vector2 MeleeHitboxSize { get => meleeHitboxSize; set => meleeHitboxSize = value; }
        public bool AllowHeavyAbility { get => allowHeavyAbility; set => allowHeavyAbility = value; }
        public float HeavyAbilityCooldown { get => heavyAbilityCooldown; set => heavyAbilityCooldown = value; }
        public float ShockwaveDamage { get => shockwaveDamage; set => shockwaveDamage = value; }
        public float MeleeDamage { get => meleeDamage; set => meleeDamage = value; }
        public float SlamDamage { get => slamDamage; set => slamDamage = value; }

        public GiantLevel Level
        {
            get => giantLevel;
            set
            {
                giantLevel = value;
                ApplyLevelConfig();
            }
        }

        public bool AutoSyncDamageWithLevel
        {
            get => autoSyncDamageWithLevel;
            set => autoSyncDamageWithLevel = value;
        }

        public GiantLevelConfig Level1Config { get => level1Config; set => level1Config = value; }
        public GiantLevelConfig Level2Config { get => level2Config; set => level2Config = value; }
        public GiantLevelConfig Level3Config { get => level3Config; set => level3Config = value; }

        public void SetLevel(GiantLevel newLevel, bool forceApply = true)
        {
            giantLevel = newLevel;
            if (forceApply || autoSyncDamageWithLevel)
            {
                ApplyLevelConfig();
            }
        }

        public void ApplyLevelConfig()
        {
            GiantLevelConfig cfg = GetConfigForLevel(giantLevel);
            meleeDamage = cfg.meleeDamage;
            slamDamage = cfg.slamDamage;
            shockwaveDamage = cfg.shockwaveDamage;
        }

        public GiantLevelConfig GetConfigForLevel(GiantLevel lvl)
        {
            switch (lvl)
            {
                case GiantLevel.Level1: return level1Config;
                case GiantLevel.Level2: return level2Config;
                case GiantLevel.Level3: return level3Config;
                default: return level1Config;
            }
        }

        [Header("Melee Smash Settings (Close-Range < 6 Units)")]
        [Tooltip("فاصله پیش‌فرض حمله نزدیک غول. این فاصله به طور پویا با CanMeleeHitPlayer چک می‌شود تا ضربه حتما به هیت‌باکس پلیر بخورد.")]
        [SerializeField] private float meleeSmashRange = 1.95f;
        [Tooltip("میزان دمیج ضربه نزدیک/اسمش پتک")]
        [SerializeField] private float meleeDamage = 35f;
        [SerializeField] private float meleeCooldown = 3.5f;
        [Tooltip("مدت زمان آماده‌سازی چرخش پتک به بغل (۰.۶۰ ثانیه)")]
        [SerializeField] private float meleeWindupTime = 0.60f;
        [Tooltip("مدت زمان ریکاوری و تکمیل چرخش پتک (۱.۰۳۳ ثانیه)")]
        [SerializeField] private float meleeRecoveryTime = 1.033f;

        [Header("Movement Options")]
        [Tooltip("If true, treats character as a 2D Platformer (moves along X axis, keeps gravity intact). If false, moves freely in 2D (Top-Down).")]
        [SerializeField] private bool isPlatformer2D = true;

        [Header("Animation & Visuals")]
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer spriteRenderer;

        // References & Internal State
        private Rigidbody2D rb;
        private Coroutine activeAttackCoroutine = null;
        private UI.EnemyHealthBar healthBar;
        private bool isAttacking = false;
        public bool IsAttacking => isAttacking;

        // Animator parameter hashes (matches GiantAnimatorController)
        private static readonly int StateHash = Animator.StringToHash("State");
        private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");
        private static readonly int MeleeSmashHash = Animator.StringToHash("MeleeSmash");
        private static readonly int SlamAttackHash = Animator.StringToHash("SlamAttack");
        private static readonly int KnockDownHash = Animator.StringToHash("KnockDown");
        private static readonly int RecoverHash = Animator.StringToHash("Recover");

        // Cooldown Timers
        private float slamCooldownTimer = 0f;
        private float meleeCooldownTimer = 0f;

        public GiantState CurrentState => currentState;

        // Position X Freeze during attacks: locks Giant in place while swinging/slamming
        private float freezeAttackX = 0f;

        private void OnDisable()
        {
            if (activeAttackCoroutine != null)
            {
                StopCoroutine(activeAttackCoroutine);
                activeAttackCoroutine = null;
            }
            isAttacking = false;
            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            }
            if (healthBar != null)
            {
                healthBar.SetVisible(false);
            }
        }

        private void FixedUpdate()
        {
            // Horizontal velocity is strictly 0 when attacking or not chasing
            if (isAttacking || currentState != GiantState.Chase)
            {
                if (rb != null)
                {
#if UNITY_6000_0_OR_NEWER
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
#else
                    rb.velocity = new Vector2(0f, rb.velocity.y);
#endif
                }
            }

            if (isAttacking)
            {
                transform.position = new Vector3(freezeAttackX, transform.position.y, transform.position.z);
            }
        }

        private void LateUpdate()
        {
            // Absolute guarantee: transform.position.x cannot be shifted while attacking
            if (isAttacking)
            {
                transform.position = new Vector3(freezeAttackX, transform.position.y, transform.position.z);
            }
        }

        private void Awake()
        {
            if (maxHealth <= 0f) maxHealth = 180f;
            if (currentHealth <= 0f || currentHealth > maxHealth)
            {
                currentHealth = maxHealth;
            }

            if (autoSyncDamageWithLevel)
            {
                ApplyLevelConfig();
            }

            var host = GetComponent<HollowHost.Host.HostController>();
            if (host != null && host.StartKnockedDown)
            {
                startKnockedDown = true;
            }

            var giantHost = GetComponent<HollowHost.Host.GiantHostController>();
            if (giantHost != null)
            {
                meleeHitboxOffset = giantHost.MeleeHitboxOffset;
                meleeHitboxSize = giantHost.MeleeHitboxSize;
                allowHeavyAbility = giantHost.AllowHeavyAbility;
                heavyAbilityCooldown = giantHost.HeavyAbilityCooldown;
            }

            rb = GetComponent<Rigidbody2D>();
            if (animator == null)
            {
                animator = GetComponent<Animator>();
                if (animator == null)
                {
                    animator = GetComponentInChildren<Animator>();
                }
            }
            if (animator != null)
            {
                animator.applyRootMotion = false;
            }
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
                if (spriteRenderer == null)
                {
                    spriteRenderer = GetComponentInChildren<SpriteRenderer>();
                }
            }

            Collider2D myCol = GetComponent<Collider2D>();
            if (myCol != null)
            {
                CharacterCollisionManager.RegisterCharacter(gameObject);
            }

            if (targetLayer == 0)
            {
                targetLayer = ~0; // Include ALL layers so OverlapBox always finds targets; filtering is done by component check
            }

            var colAdapter = GetComponent<Combat.CharacterColliderAdapter>();
            if (colAdapter == null)
            {
                colAdapter = gameObject.AddComponent<Combat.CharacterColliderAdapter>();
            }

            if (HollowHost.Save.SaveManager.IsEntitySavedAsKnockedDown(gameObject.name))
            {
                startKnockedDown = true;
            }
        }

        private void OnValidate()
        {
            if (maxHealth <= 0f) maxHealth = 180f;
            if (!Application.isPlaying)
            {
                currentHealth = maxHealth;
            }

            if (autoSyncDamageWithLevel)
            {
                ApplyLevelConfig();
            }

            var host = GetComponent<HollowHost.Host.GiantHostController>();
            if (host != null)
            {
                host.MeleeHitboxOffset = meleeHitboxOffset;
                host.MeleeHitboxSize = meleeHitboxSize;
                host.AllowHeavyAbility = allowHeavyAbility;
                host.HeavyAbilityCooldown = heavyAbilityCooldown;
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

            // Physics & Gravity Setup: ensure Giant falls to and stays grounded on the floor
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.simulated = true;
            rb.gravityScale = 2.0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            // Sorting Order: Active enemies render behind player (25) and in front of knocked down (5)
            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 15;
            }

            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.Play("Idle", 0);
            }

            // Spawn overhead health bar (positioned cleanly right above head)
            healthBar = UI.EnemyHealthBar.Create(transform, 0.45f, "Giant", maxHealth);
            if (healthBar != null)
            {
                healthBar.SetHealth(currentHealth, maxHealth);
            }

            // Auto-locate player if not assigned in Inspector
            if (playerTransform == null)
            {
                playerTransform = HollowHost.Host.HostController.GetCurrentPlayerTarget();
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
            // KnockedDown state pauses AI actions (for possession)
            if (currentState == GiantState.KnockedDown)
                return;

            // In Astral / Soul mode or when world time is frozen, enemies must be completely frozen and never turn towards the Soul
            if (Time.timeScale <= 0.001f || (HollowHost.Soul.PossessionManager.Instance != null && HollowHost.Soul.PossessionManager.Instance.IsSoulForm))
            {
                StopMovement();
                return;
            }

            // Dynamic player target tracking (ignoring soul form)
            Transform currentTarget = HollowHost.Host.HostController.GetCurrentPlayerTarget();
            if (currentTarget != null && currentTarget != transform && !IsTargetSoul(currentTarget))
            {
                playerTransform = currentTarget;
            }

            // Always face towards the player when not actively executing an attack (never face soul)
            if (playerTransform != null && !isAttacking && !IsTargetSoul(playerTransform))
            {
                FaceTarget(playerTransform.position);
            }

            // Update Cooldowns
            if (slamCooldownTimer > 0f) slamCooldownTimer -= Time.deltaTime;
            if (meleeCooldownTimer > 0f) meleeCooldownTimer -= Time.deltaTime;

            if (isAttacking)
                return;

            // State Machine Tick
            switch (currentState)
            {
                case GiantState.Idle:
                    HandleIdle();
                    break;

                case GiantState.Chase:
                    HandleChase();
                    break;

                case GiantState.SlamAttack:
                case GiantState.MeleeSmash:
                    // Handled exclusively by routines
                    break;
            }
        }

        #region Idle Logic
        private void HandleIdle()
        {
            StopMovement();

            // Trigger Idle Animation (heavy, slow breathing)
            if (animator != null && !isAttacking)
            {
                animator.SetBool(IsWalkingHash, false);
                animator.SetInteger(StateHash, (int)GiantState.Idle);
            }

            if (playerTransform == null || isAttacking)
                return;

            float distToPlayer = GetDistance(transform.position, playerTransform.position);

            // If player enters detection threshold (<= 10 units), evaluate combat action (unless in sanctuary)
            if (distToPlayer <= detectionRange && !Checkpoint.IsPositionInCheckpointSafeZone(playerTransform.position))
            {
                EvaluateCombatDecision(distToPlayer);
            }
        }
        #endregion

        #region Chase Logic
        private void HandleChase()
        {
            if (isAttacking)
            {
                StopMovement();
                return;
            }

            if (playerTransform == null)
            {
                TransitionToState(GiantState.Idle);
                return;
            }

            float distToPlayer = GetDistance(transform.position, playerTransform.position);

            // Player lost or retreated beyond detection range (> 10 units) or in sanctuary -> Return to Idle
            if (distToPlayer > detectionRange || Checkpoint.IsPositionInCheckpointSafeZone(playerTransform.position))
            {
                TransitionToState(GiantState.Idle);
                return;
            }

            float xDist = Mathf.Abs(transform.position.x - playerTransform.position.x);

            // Check Combat Triggers:
            // 1. Close-Range Horizontal Melee Smash
            // تا زمانی که مطمئن نشده ضربه پتک به هیت‌باکس پلیر می‌خورد، متوقف نمی‌شود و به سمت پلیر جلو می‌رود
            if (CanMeleeHitPlayer())
            {
                StopMovement();
                FaceTarget(playerTransform.position);

                if (meleeCooldownTimer <= 0f)
                {
                    TransitionToState(GiantState.MeleeSmash);
                }
                else
                {
                    // اگر در کول‌داون ضربه است، در Idle بماند
                    TransitionToState(GiantState.Idle);
                }
                return;
            }

            // 2. Mid-Range Slam / AOE Shockwave Attack (5 - 8 units)
            if (allowHeavyAbility && distToPlayer >= slamMinRange && distToPlayer <= slamMaxRange && slamCooldownTimer <= 0f)
            {
                StopMovement();
                FaceTarget(playerTransform.position);
                TransitionToState(GiantState.SlamAttack);
                return;
            }

            // اگر تله تیغه‌ای در مسیر تعقیب وجود دارد، حرکت متوقف شده و منتظر بازگشت پلیر می‌ماند
            if (SpikeTrapPlatform.IsTrapAhead(transform.position, playerTransform.position, 1.4f))
            {
                StopMovement();
                FaceTarget(playerTransform.position);
                if (animator != null)
                {
                    animator.SetBool(IsWalkingHash, false);
                    animator.SetInteger(StateHash, (int)GiantState.Idle);
                    animator.Play("Idle", 0, 0f);
                }
                return;
            }

            // فقط در حالت Chase و خارج از فاصله تضمینی اصابت ضربه، حرکت رو به جلو انجام می‌شود تا به هیت‌باکس پلیر برسد
            MoveTowardsTarget(playerTransform.position, chaseSpeed);
        }

        private void EvaluateCombatDecision(float distToPlayer)
        {
            if (isAttacking) return;

            // 1. اگر ضربه مشت/پتک قطعا به هیت‌باکس پلیر اصابت می‌کند
            if (CanMeleeHitPlayer())
            {
                if (meleeCooldownTimer <= 0f)
                {
                    TransitionToState(GiantState.MeleeSmash);
                }
                else
                {
                    // در فاصله نزدیک و زمان کول‌داون، ساکن در Idle بماند و رو به پلیر تنفس کند (بدون Chase)
                    StopMovement();
                    FaceTarget(playerTransform.position);
                }
                return;
            }

            // 2. اگر در فاصله ضربه کوبش پتک است و حمله سنگین مجاز بوده و کول‌داون آماده است
            if (allowHeavyAbility && distToPlayer >= slamMinRange && distToPlayer <= slamMaxRange)
            {
                if (slamCooldownTimer <= 0f)
                {
                    TransitionToState(GiantState.SlamAttack);
                    return;
                }
            }

            // 3. در غیر این صورت برای نزدیک شدن و رساندن هیت‌باکس به پلیر وارد Chase شود
            TransitionToState(GiantState.Chase);
        }
        #endregion

        #region Slam / AOE Attack Logic (Mid-Range: 6 - 8 units)
        private IEnumerator SlamAttackRoutine()
        {
            isAttacking = true;
            StopMovement();
            freezeAttackX = transform.position.x;
            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
#else
                rb.velocity = new Vector2(0f, rb.velocity.y);
#endif
            }

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // 1. Heavy Windup: Raise hammer high overhead
            // Trigger Slam Attack Animation (raising hammer overhead, hammer slam, and recovery)
            if (animator != null)
            {
                animator.SetBool(IsWalkingHash, false);
                animator.ResetTrigger(SlamAttackHash);
                animator.Play("SlamAttack", 0, 0f);
                animator.SetInteger(StateHash, (int)GiantState.SlamAttack);
            }

            // Heavy windup (matching the 49-frame at 25 fps clip overhead motion)
            yield return new WaitForSeconds(slamWindupTime);

            // 2. Impact: Slam hammer with immense force into the ground
            if (CameraSystem.CameraFollow.Instance != null)
            {
                CameraSystem.CameraFollow.Instance.DoShake(0.24f, 0.18f);
            }

            Vector2 impactPosition = GetSlamImpactPosition();
            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.TriggerHitStop(0.08f);
                CombatEffects.Instance.SpawnDustPuff(impactPosition, 2.5f);
                CombatEffects.Instance.SpawnImpactSparks(impactPosition, 12);
            }
            GameAudioManager.PlayHammerHeavy(transform.position);

            // 3. Long-Range Energy Shockwave: Red ground electricity surge traveling towards player
            SpawnShockwave();
            // ضربه فیزیکی مستقیم پتک فقط به اهدافی که مستقیماً زیر سر پتک قرار دارند آسیب می‌زند (نه کسانی که دور هستند)
            ApplyAoeDamage(impactPosition, hammerImpactRadius, slamDamage);

            // 4. Recovery: Finishing the remainder of the 49-frame animation
            yield return new WaitForSeconds(slamRecoveryTime);

            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
#else
                rb.velocity = new Vector2(0f, rb.velocity.y);
#endif
            }

            if (animator != null && currentState != GiantState.KnockedDown)
            {
                animator.ResetTrigger(SlamAttackHash);
                animator.SetInteger(StateHash, (int)GiantState.Idle);
                animator.Play("Idle", 0, 0f);
            }

            isAttacking = false;
            slamCooldownTimer = heavyAbilityCooldown > 0f ? heavyAbilityCooldown : slamCooldown;
            activeAttackCoroutine = null;

            DecideNextStateAfterAttack();
        }

        private void SpawnShockwave()
        {
            Vector3 offset = new Vector3(facingDirection * 1.8f, 0f, 0f);
            Vector3 spawnPos = transform.position + offset;

            GameObject prefabToSpawn = shockwavePrefab;
            if (prefabToSpawn == null)
            {
                prefabToSpawn = Resources.Load<GameObject>("Effects/GiantShockwave");
            }
#if UNITY_EDITOR
            if (prefabToSpawn == null)
            {
                prefabToSpawn = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Effects/GiantShockwave.prefab")
                             ?? UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/GiantShockwave.prefab");
            }
#endif

            if (prefabToSpawn != null)
            {
                GameObject sw = Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);
                GiantShockwave swComp = sw.GetComponent<GiantShockwave>();
                if (swComp != null)
                {
                    swComp.Initialize(facingDirection, shockwaveDamage, targetLayer, transform, offset, hostileToPlayer: true);
                }
                Debug.Log($"[GiantAI] Spawned Hostile GiantShockwave at {spawnPos} facing {facingDirection} with {shockwaveDamage} damage!");
            }
        }
        #endregion

        #region Melee Smash Logic (Close-Range: < 6 units)
        private IEnumerator MeleeSmashRoutine()
        {
            isAttacking = true;
            StopMovement();
            freezeAttackX = transform.position.x;
            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
#else
                rb.velocity = new Vector2(0f, rb.velocity.y);
#endif
            }

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // 1. Windup: Pull hammer backward to the side
            // Trigger Horizontal Melee Smash Animation (pullback windup, swing strike, and recovery)
            if (animator != null)
            {
                animator.SetBool(IsWalkingHash, false);
                animator.ResetTrigger(MeleeSmashHash);
                animator.Play("MeleeSmash", 0, 0f);
                animator.SetInteger(StateHash, (int)GiantState.MeleeSmash);
            }

            // 1. Windup: Pull hammer backward to the side
            yield return new WaitForSeconds(meleeWindupTime);

            // 2. Active Swing: Powerful horizontal strike
            float scaleMul = Mathf.Abs(transform.localScale.x);
            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnDustPuff(transform.position + new Vector3(facingDirection * (1.5f * scaleMul), 0f, 0f), 1.8f * scaleMul);
            }
            SwordSlashVFX.Spawn(SwordSlashType.GiantSweep, transform.position + new Vector3(facingDirection * (1.80f * scaleMul), 1.45f * scaleMul, 0f), facingDirection, 1.75f * scaleMul);
            GameAudioManager.PlayHammerLight(transform.position);
            ApplyMeleeBoxDamage();
            if (CameraSystem.CameraFollow.Instance != null)
            {
                CameraSystem.CameraFollow.Instance.DoShake(0.10f, 0.08f);
            }

            // 3. Recovery: Follow-through and completing the rest of the animation
            yield return new WaitForSeconds(meleeRecoveryTime);

            if (rb != null)
            {
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
#else
                rb.velocity = new Vector2(0f, rb.velocity.y);
#endif
            }

            if (animator != null && currentState != GiantState.KnockedDown)
            {
                animator.ResetTrigger(MeleeSmashHash);
                animator.SetInteger(StateHash, (int)GiantState.Idle);
                animator.Play("Idle", 0, 0f);
            }

            isAttacking = false;

            // Reset Melee Cooldown:
            // اگر پلیر هنوز در فاصله تضمینی ضربه است، کول‌داون ریتمیک (۰.۵۵ ثانیه) اعمال می‌شود
            if (CanMeleeHitPlayer())
            {
                meleeCooldownTimer = 0.55f;
            }
            else
            {
                meleeCooldownTimer = meleeCooldown;
            }

            activeAttackCoroutine = null;

            DecideNextStateAfterAttack();
        }

        private void DecideNextStateAfterAttack()
        {
            if (playerTransform == null)
            {
                TransitionToState(GiantState.Idle);
                return;
            }

            float dist = GetDistance(transform.position, playerTransform.position);
            if (dist > detectionRange)
            {
                TransitionToState(GiantState.Idle);
                return;
            }

            // اگر پلیر هنوز داخل محدوده تضمینی هیت‌باکس ضربه است در Idle بماند؛ در غیر این صورت فورا چیس کند تا فاصله را ببندد
            if (CanMeleeHitPlayer())
            {
                TransitionToState(GiantState.Idle);
            }
            else
            {
                TransitionToState(GiantState.Chase);
            }
        }


        #endregion

        #region Damage Application Logic
        private void ApplyAoeDamage(Vector2 center, float radius, float damage)
        {
            // Use ~0 (all layers) to guarantee we never miss possessed hosts due to layer misconfiguration
            Collider2D[] colliders = Physics2D.OverlapCircleAll(center, radius, ~0);
            HashSet<GameObject> hitRoots = new HashSet<GameObject>();

            foreach (Collider2D hitCollider in colliders)
            {
                if (hitCollider != null && hitCollider.gameObject != gameObject)
                {
                    if (Combat.CharacterCollisionManager.IsKnockedDown(hitCollider.gameObject)) continue;

                    var targetHost = hitCollider.GetComponentInParent<HollowHost.Host.HostController>();
                    var targetSoul = hitCollider.GetComponentInParent<HollowHost.Soul.SoulController>();
                    bool isPlayerTarget = (targetHost != null && targetHost.IsPossessed) ||
                        targetSoul != null ||
                        hitCollider.CompareTag(playerTag) ||
                        (hitCollider.transform.root != null && hitCollider.transform.root.CompareTag(playerTag));

                    if (!isPlayerTarget) continue;

                    GameObject rootObj = hitCollider.transform.root.gameObject;
                    if (hitRoots.Contains(rootObj)) continue;
                    hitRoots.Add(rootObj);

                    Debug.Log($"[GiantAI] AOE Shockwave HIT PLAYER: {hitCollider.name} (Host: {targetHost != null}, Possessed: {targetHost?.IsPossessed}) for {damage} damage!");

                    if (targetHost != null && targetHost.IsPossessed) targetHost.TakeDamage(damage);
                    else if (targetSoul != null) targetSoul.TakeDamage(damage);
                    else if (targetHost != null) targetHost.TakeDamage(damage);
                    else hitCollider.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);

                    if (CameraFollow.Instance != null)
                    {
                        CameraFollow.Instance.DoShake(0.15f, 0.12f);
                    }
                }
            }
        }

        private void ApplyMeleeBoxDamage()
        {
            Vector2 boxCenter = GetMeleeHitboxCenter();
            float scaleMul = Mathf.Abs(transform.localScale.x);
            // Use ~0 (all layers) to guarantee we never miss possessed hosts due to layer misconfiguration
            Collider2D[] colliders = Physics2D.OverlapBoxAll(boxCenter, meleeHitboxSize * scaleMul, 0f, ~0);
            HashSet<GameObject> hitRoots = new HashSet<GameObject>();

            foreach (Collider2D hitCollider in colliders)
            {
                if (hitCollider != null && hitCollider.gameObject != gameObject && !hitCollider.isTrigger)
                {
                    if (Combat.CharacterCollisionManager.IsKnockedDown(hitCollider.gameObject)) continue;

                    var targetHost = hitCollider.GetComponentInParent<HollowHost.Host.HostController>();
                    var targetSoul = hitCollider.GetComponentInParent<HollowHost.Soul.SoulController>();
                    bool isPlayerTarget = (targetHost != null && targetHost.IsPossessed) ||
                        targetSoul != null ||
                        hitCollider.CompareTag(playerTag) ||
                        (hitCollider.transform.root != null && hitCollider.transform.root.CompareTag(playerTag));

                    if (!isPlayerTarget) continue;

                    GameObject rootObj = hitCollider.transform.root.gameObject;
                    if (hitRoots.Contains(rootObj)) continue;
                    hitRoots.Add(rootObj);

                    Debug.Log($"[GiantAI] Melee Smash HIT PLAYER: {hitCollider.name} (Host: {targetHost != null}, Possessed: {targetHost?.IsPossessed}) for {meleeDamage} damage!");

                    if (targetHost != null && targetHost.IsPossessed) targetHost.TakeDamage(meleeDamage);
                    else if (targetSoul != null) targetSoul.TakeDamage(meleeDamage);
                    else if (targetHost != null) targetHost.TakeDamage(meleeDamage);
                    else hitCollider.SendMessageUpwards("TakeDamage", meleeDamage, SendMessageOptions.DontRequireReceiver);

                    if (CameraFollow.Instance != null)
                    {
                        CameraFollow.Instance.DoShake(0.10f, 0.08f);
                    }
                }
            }
        }
        #endregion

        #region State Machine Helpers
        private void TransitionToState(GiantState newState)
        {
            if (currentState == newState) return;

            // Do not interrupt active attack routine unless transitioning to KnockedDown
            if (isAttacking && newState != GiantState.KnockedDown)
            {
                return;
            }

            // Exit previous state
            if (currentState == GiantState.KnockedDown && newState != GiantState.KnockedDown)
            {
                if (animator != null)
                {
                    animator.SetTrigger(RecoverHash);
                }
            }

            if (activeAttackCoroutine != null)
            {
                StopCoroutine(activeAttackCoroutine);
                activeAttackCoroutine = null;
            }

            currentState = newState;

            switch (currentState)
            {
                case GiantState.Idle:
                    isAttacking = false;
                    if (rb != null)
                    {
                        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                    }
                    StopMovement();
                    if (animator != null)
                    {
                        animator.SetBool(IsWalkingHash, false);
                        animator.SetInteger(StateHash, (int)GiantState.Idle);
                    }
                    break;

                case GiantState.Chase:
                    isAttacking = false;
                    if (rb != null)
                    {
                        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                    }
                    if (animator != null)
                    {
                        animator.SetBool(IsWalkingHash, true);
                        animator.SetInteger(StateHash, (int)GiantState.Chase);
                    }
                    break;

                case GiantState.SlamAttack:
                    StopMovement();
                    activeAttackCoroutine = StartCoroutine(SlamAttackRoutine());
                    break;

                case GiantState.MeleeSmash:
                    StopMovement();
                    activeAttackCoroutine = StartCoroutine(MeleeSmashRoutine());
                    break;

                case GiantState.KnockedDown:
                    ExecuteKnockDown();
                    break;
            }
        }

        /// <summary>
        /// Can be called externally when Giant's health reaches zero or is stunned, 
        /// preparing it for the Soul Possession mechanic.
        /// </summary>
        public void KnockDown(bool instantRest = false)
        {
            if (instantRest)
            {
                KnockDownDirectRest();
                return;
            }
            TransitionToState(GiantState.KnockedDown);
        }

        public void KnockDownDirectRest()
        {
            StopAllCoroutines();
            isAttacking = false;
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

            currentState = GiantState.KnockedDown;
            var host = GetComponent<HollowHost.Host.GiantHostController>();
            if (host != null && !host.IsKnockedDown)
            {
                host.ForceKnockDownRestDirect();
            }

            if (animator != null)
            {
                animator.SetBool(IsWalkingHash, false);
                animator.ResetTrigger(KnockDownHash);
                animator.SetInteger(StateHash, (int)GiantState.KnockedDown);
                animator.Play("KnockedDown_Rest", 0, 1.0f);
                animator.Update(0f);
            }
        }

        public void ResetToAliveState(float hp, float maxHp)
        {
            StopAllCoroutines();
            isAttacking = false;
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
                healthBar = UI.EnemyHealthBar.Create(transform, 0.5f, "Giant", maxHealth);
            }

            playerTransform = HollowHost.Host.HostController.GetCurrentPlayerTarget();
            currentState = GiantState.Idle;
            if (animator != null)
            {
                animator.SetBool(IsWalkingHash, false);
                animator.SetInteger(StateHash, (int)GiantState.Idle);
                animator.Play("Idle", 0, 0f);
                animator.Update(0f);
            }
            enabled = true;
        }

        private void ExecuteKnockDown()
        {
            isAttacking = false;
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

            var host = GetComponent<HollowHost.Host.GiantHostController>();
            if (host != null)
            {
                host.SetKnockedDown(true);
            }

            // Graceful transition: if startKnockedDown go directly to rest, else play KnockedDown animation
            if (startKnockedDown)
            {
                // Started knocked down - go directly and permanently to rest pose
                if (animator != null)
                {
                    animator.SetBool(IsWalkingHash, false);
                    animator.ResetTrigger(KnockDownHash);
                    animator.SetInteger(StateHash, (int)GiantState.KnockedDown);
                    animator.Play("KnockedDown_Rest", 0, 0f);
                    animator.Update(0f);
                }
            }
            else
            {
                StartCoroutine(GiantKnockDownRoutine());
            }
        }

        /// <summary>
        /// Plays full knockdown falling animation upon defeat, then transitions to resting pose.
        /// </summary>
        private IEnumerator GiantKnockDownRoutine()
        {
            var host = GetComponent<HollowHost.Host.GiantHostController>();
            if (host != null && host.IsPossessed)
            {
                yield break;
            }

            if (animator != null)
            {
                animator.SetBool(IsWalkingHash, false);
                animator.ResetTrigger(KnockDownHash);
                animator.SetInteger(StateHash, (int)GiantState.KnockedDown);
                animator.Play("KnockedDown", 0, 0f);
            }

            // Giant_KnockedDown clip is ~1.71s long. Allow complete collapse animation to play.
            float duration = 1.71f;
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

        #region Health & Damage
        public bool IsKnockedDown => currentState == GiantState.KnockedDown;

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
            if (currentState == GiantState.KnockedDown) return;

            currentHealth -= damage;
            Debug.Log($"[GiantAI] Took {damage} damage! Remaining Health: {currentHealth}");

            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, new Color(1f, 0.12f, 0.12f, 1f), 0.20f);
            }
            CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.6f, 8);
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
        #endregion

        #region Movement & Physics
        private void MoveTowardsTarget(Vector2 targetPos, float speed)
        {
            // CRITICAL: Movement along X is ONLY permitted when strictly in GiantState.Chase and NOT attacking!
            if (currentState != GiantState.Chase || isAttacking)
            {
                StopMovement();
                return;
            }

            FaceTarget(targetPos);

            if (animator != null)
            {
                animator.SetBool(IsWalkingHash, true);
                animator.SetInteger(StateHash, (int)GiantState.Chase);
                var stateInfo = animator.GetCurrentAnimatorStateInfo(0);
                if (!stateInfo.IsName("Walk") && !stateInfo.IsName("KnockedDown"))
                {
                    animator.Play("Walk", 0);
                }
            }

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
                if (!isAttacking && currentState != GiantState.SlamAttack && currentState != GiantState.MeleeSmash && currentState != GiantState.KnockedDown)
                {
                    animator.SetInteger(StateHash, (int)GiantState.Idle);
                    var stateInfo = animator.GetCurrentAnimatorStateInfo(0);
                    if (stateInfo.IsName("Walk"))
                    {
                        animator.Play("Idle", 0);
                    }
                }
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
            // Do not flip or turn around mid-attack
            if (isAttacking || currentState == GiantState.MeleeSmash || currentState == GiantState.SlamAttack) return;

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

        private bool IsTargetSoul(Transform target)
        {
            if (target == null) return false;
            return target.GetComponent<HollowHost.Soul.SoulController>() != null ||
                   target.GetComponentInParent<HollowHost.Soul.SoulController>() != null ||
                   target.name.ToLower().Contains("soul");
        }

        private Vector2 GetSlamImpactPosition()
        {
            float scaleMul = Mathf.Abs(transform.localScale.x);
            return (Vector2)transform.position + new Vector2(facingDirection * (2.2f * scaleMul), 0f);
        }

        private Vector2 GetMeleeHitboxCenter()
        {
            float scaleMul = Mathf.Abs(transform.localScale.x);
            return (Vector2)transform.position + new Vector2(meleeHitboxOffset.x * facingDirection * scaleMul, meleeHitboxOffset.y * scaleMul);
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
        /// بررسی دقیق و تضمینی اینکه آیا ضربه مشت/پتک غول قطعا به کالایدر و هیت‌باکس پلیر اصابت می‌کند یا خیر.
        /// تا زمانی که ضربه به کالایدر پلیر نرسد، غول متوقف نمی‌شود و به سمت پلیر پیشروی می‌کند.
        /// </summary>
        public bool CanMeleeHitPlayer()
        {
            if (playerTransform == null) return false;

            // بررسی تفاوت ارتفاع (اگر پلیر خیلی در آسمان است ضربه نزند)
            float yDist = Mathf.Abs(transform.position.y - playerTransform.position.y);
            if (yDist > 2.2f) return false;

            Vector2 boxCenter = GetMeleeHitboxCenter();
            float scaleMul = Mathf.Abs(transform.localScale.x);
            Vector2 boxSize = meleeHitboxSize * scaleMul;

            // محدوده هیت‌باکس پتک با یک بافر امنیتی (0.25 متر) برای تضمین نفوذ به داخل هیت‌باکس پلیر
            Bounds meleeBounds = new Bounds(boxCenter, new Vector3(Mathf.Max(0.5f, boxSize.x - 0.25f), boxSize.y, 1f));

            Collider2D pCol = GetPlayerCollider();
            if (pCol != null && pCol.enabled)
            {
                return pCol.bounds.Intersects(meleeBounds);
            }

            // فالبک در صورت عدم دسترسی به کالایدر: محاسبه دقیق بر اساس فاصله افقی و دامنه هیت‌باکس
            float xDist = Mathf.Abs(transform.position.x - playerTransform.position.x);
            float maxEffectiveReach = Mathf.Min(meleeSmashRange, (meleeHitboxOffset.x + meleeHitboxSize.x * 0.5f) * scaleMul - 0.35f);
            return xDist <= maxEffectiveReach;
        }
        #endregion

        #region Editor Visualization (Gizmos)
        private void OnDrawGizmosSelected()
        {
            // 1. Hurtbox (محدوده دریافت ضربه دشمن غول)
            Collider2D bodyCol = GetComponent<Collider2D>();
            if (bodyCol != null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.85f); // سبز فسفری
                Gizmos.DrawWireCube(bodyCol.bounds.center, bodyCol.bounds.size);
            }

            // 2. Horizontal Melee Hitbox (Yellow) - ضربه مشت غول
            Gizmos.color = Color.yellow;
            Vector2 meleeBox = GetMeleeHitboxCenter();
            Gizmos.DrawWireCube(meleeBox, meleeHitboxSize);

            // 3. Hammer Direct Impact Radius & Impact Point (Red / Orange)
            Gizmos.color = new Color(1f, 0.35f, 0.1f, 0.9f);
            Vector2 slamCenter = GetSlamImpactPosition();
            Gizmos.DrawWireSphere(slamCenter, hammerImpactRadius);
            Gizmos.DrawSphere(slamCenter, 0.25f);
        }
        #endregion
    }
}

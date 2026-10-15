using System.Collections;
using UnityEngine;
using HollowHost.Combat;
using HollowHost.CameraSystem;
using HollowHost.Host;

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

    [RequireComponent(typeof(Rigidbody2D))]
    public class GiantAI : MonoBehaviour
    {
        [Header("State Information")]
        [SerializeField] private GiantState currentState = GiantState.Idle;
        [SerializeField] private bool startKnockedDown = false;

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
        [SerializeField] private float shockwaveRadius = 5.5f;
        [SerializeField] private float slamDamage = 45f;
        [SerializeField] private float slamCooldown = 7f;
        [SerializeField] private float slamWindupTime = 0.9f;
        [SerializeField] private float slamRecoveryTime = 0.8f;
        [Header("Shockwave Projectile (موج انرژی دوربرد پتک)")]
        [SerializeField] private GameObject shockwavePrefab;

        [Header("Melee Smash Settings (Close-Range < 6 Units)")]
        [SerializeField] private float meleeSmashRange = 2.8f;
        [SerializeField] private float meleeDamage = 35f;
        [SerializeField] private float meleeCooldown = 3.5f;
        [SerializeField] private float meleeWindupTime = 0.65f;
        [SerializeField] private float meleeActiveTime = 0.25f;
        [SerializeField] private float meleeRecoveryTime = 0.6f;
        [SerializeField] private Vector2 meleeHitboxSize = new Vector2(2.5f, 1.8f);
        [SerializeField] private Vector2 meleeHitboxOffset = new Vector2(1.5f, 0f);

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

        private void Awake()
        {
            var host = GetComponent<HollowHost.Host.HostController>();
            if (host != null && host.StartKnockedDown)
            {
                startKnockedDown = true;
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
                targetLayer = LayerMask.GetMask("Player", "Default");
            }
        }

        private void Start()
        {
            var host = GetComponent<HollowHost.Host.HostController>();
            if (host != null && host.StartKnockedDown)
            {
                startKnockedDown = true;
            }

            if (startKnockedDown)
            {
                ExecuteKnockDown();
                if (animator != null)
                {
                    animator.ResetTrigger(KnockDownHash);
                    animator.Play("KnockedDown_Rest", 0, 0f);
                    animator.Update(0f);
                }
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
                animator.Play("Idle", 0);
            }

            // Spawn overhead health bar (positioned cleanly right above head)
            healthBar = UI.EnemyHealthBar.Create(transform, 0.45f, "Giant", maxHealth);

            // Auto-locate player if not assigned in Inspector
            if (playerTransform == null)
            {
                playerTransform = HollowHost.Host.HostController.GetCurrentPlayerTarget();
            }
        }

        private void Update()
        {
            // KnockedDown state pauses AI actions (for possession)
            if (currentState == GiantState.KnockedDown)
                return;

            // Dynamic player target tracking
            Transform currentTarget = HollowHost.Host.HostController.GetCurrentPlayerTarget();
            if (currentTarget != null && currentTarget != transform)
            {
                playerTransform = currentTarget;
            }

            // Always face towards the player
            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // Update Cooldowns
            if (slamCooldownTimer > 0f) slamCooldownTimer -= Time.deltaTime;
            if (meleeCooldownTimer > 0f) meleeCooldownTimer -= Time.deltaTime;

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
                    // Attack execution is driven by Coroutines
                    break;
            }
        }

        #region Idle Logic
        private void HandleIdle()
        {
            StopMovement();

            // Trigger Idle Animation (heavy, slow breathing)
            if (animator != null)
            {
                animator.SetBool(IsWalkingHash, false);
                animator.SetInteger(StateHash, (int)GiantState.Idle);
            }

            if (playerTransform == null)
                return;

            float distToPlayer = GetDistance(transform.position, playerTransform.position);

            // If player enters detection threshold (<= 10 units), evaluate combat action
            if (distToPlayer <= detectionRange)
            {
                EvaluateCombatDecision(distToPlayer);
            }
        }
        #endregion

        #region Chase Logic
        private void HandleChase()
        {
            if (playerTransform == null)
            {
                TransitionToState(GiantState.Idle);
                return;
            }

            float distToPlayer = GetDistance(transform.position, playerTransform.position);

            // Player lost or retreated beyond detection range (> 10 units) -> Return to Idle
            if (distToPlayer > detectionRange)
            {
                TransitionToState(GiantState.Idle);
                return;
            }

            float xDist = Mathf.Abs(transform.position.x - playerTransform.position.x);

            // Check Combat Triggers:
            // 1. Close-Range Horizontal Melee Smash (<= 2.8 units)
            // وقتی پلیر خیلی نزدیک شد، غول جلوتر نمی‌آید تا داخل بدن پلیر نرود، و ضربات سنگین پتک را پشت سر هم می‌زند
            if (xDist <= meleeSmashRange)
            {
                StopMovement();
                FaceTarget(playerTransform.position);

                if (meleeCooldownTimer <= 0f)
                {
                    TransitionToState(GiantState.MeleeSmash);
                    return;
                }
                else
                {
                    // حفظ فاصله ایمن و تنفس سنگین رو در روی پلیر
                    if (animator != null)
                    {
                        animator.SetBool(IsWalkingHash, false);
                        animator.SetInteger(StateHash, (int)GiantState.Idle);
                    }
                    return;
                }
            }

            // 2. Mid-Range Slam / AOE Shockwave Attack (5 - 8 units)
            if (distToPlayer >= slamMinRange && distToPlayer <= slamMaxRange && slamCooldownTimer <= 0f)
            {
                StopMovement();
                FaceTarget(playerTransform.position);
                TransitionToState(GiantState.SlamAttack);
                return;
            }

            // گام سنگین رو به جلو تا رسیدن به فاصله ضربه پتک
            MoveTowardsTarget(playerTransform.position, chaseSpeed);
        }

        private void EvaluateCombatDecision(float distToPlayer)
        {
            // Trigger Slam Attack if within 6 to 8 units and cooldown is ready
            if (distToPlayer >= slamMinRange && distToPlayer <= slamMaxRange && slamCooldownTimer <= 0f)
            {
                TransitionToState(GiantState.SlamAttack);
            }
            // Otherwise, begin heavy chase to close the distance
            else
            {
                TransitionToState(GiantState.Chase);
            }
        }
        #endregion

        #region Slam / AOE Attack Logic (Mid-Range: 6 - 8 units)
        private IEnumerator SlamAttackRoutine()
        {
            StopMovement();

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // 1. Heavy Windup: Raise hammer high overhead
            // Trigger Slam Attack Animation (raising hammer overhead, hammer slam, and recovery)
            if (animator != null)
            {
                animator.SetBool(IsWalkingHash, false);
                animator.SetTrigger(SlamAttackHash);
                animator.Play("SlamAttack", 0, 0f);
                animator.SetInteger(StateHash, (int)GiantState.SlamAttack);
            }
            // // TODO: Spawn Ground Crack Warning / Telegraph VFX here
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
                CombatEffects.Instance.SpawnDustPuff(impactPosition, 2.2f);
                CombatEffects.Instance.SpawnImpactSparks(impactPosition, 12);
            }

            // 3. Long-Range Energy Shockwave: Red ground electricity surge traveling towards player
            SpawnShockwave();
            ApplyAoeDamage(impactPosition, shockwaveRadius, slamDamage);

            // 4. Recovery: Heavy pause while pulling hammer out of cracked ground
            yield return new WaitForSeconds(slamRecoveryTime);

            // Reset Slam Cooldown & Determine next state
            slamCooldownTimer = slamCooldown;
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
#if UNITY_EDITOR
                prefabToSpawn = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/GiantShockwave.prefab");
#endif
            }

            if (prefabToSpawn != null)
            {
                GameObject sw = Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);
                GiantShockwave swComp = sw.GetComponent<GiantShockwave>();
                if (swComp != null)
                {
                    swComp.Initialize(facingDirection, slamDamage, targetLayer, transform, offset, hostileToPlayer: true);
                }
                Debug.Log($"[GiantAI] Spawned Hostile GiantShockwave at {spawnPos} facing {facingDirection}!");
            }
        }
        #endregion

        #region Melee Smash Logic (Close-Range: < 6 units)
        private IEnumerator MeleeSmashRoutine()
        {
            StopMovement();

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // 1. Windup: Pull hammer backward to the side
            // Trigger Horizontal Melee Smash Animation (pullback windup, swing strike, and recovery)
            if (animator != null)
            {
                animator.SetBool(IsWalkingHash, false);
                animator.SetTrigger(MeleeSmashHash);
                animator.Play("MeleeSmash", 0, 0f);
                animator.SetInteger(StateHash, (int)GiantState.MeleeSmash);
            }
            // // TODO: Play Heavy Weapon Swing Pre-Whoosh SFX
            yield return new WaitForSeconds(meleeWindupTime);

            // 2. Active Swing: Powerful horizontal strike
            // Re-face player right before melee impact to ensure correct attack direction
            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }
            SwordSlashVFX.Spawn(SwordSlashType.GiantSweep, transform.position + new Vector3(facingDirection * 1.80f, 1.45f, 0f), facingDirection, 1.75f);
            ApplyMeleeBoxDamage();

            yield return new WaitForSeconds(meleeActiveTime);

            // 3. Recovery: Swing follow-through and regaining stance
            yield return new WaitForSeconds(meleeRecoveryTime);

            // Reset Melee Cooldown:
            // اگر پلیر هنوز در فاصله ضربه نزدیک است، کول‌داون بسیار کوتاه (۰.۴۵ ثانیه) می‌شود تا ضربات را پشت سر هم و بی‌وقفه بزند
            float currentDist = playerTransform != null ? Mathf.Abs(transform.position.x - playerTransform.position.x) : 999f;
            if (currentDist <= meleeSmashRange + 0.6f)
            {
                meleeCooldownTimer = 0.45f;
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
            Collider2D[] colliders = Physics2D.OverlapCircleAll(center, radius, targetLayer);

            foreach (Collider2D hitCollider in colliders)
            {
                if (hitCollider != null && hitCollider.gameObject != gameObject && !hitCollider.isTrigger)
                {
                    if (Combat.CharacterCollisionManager.IsKnockedDown(hitCollider.gameObject)) continue;

                    var targetHost = hitCollider.GetComponent<HollowHost.Host.HostController>();
                    bool isPlayerTarget = hitCollider.CompareTag(playerTag) ||
                        (targetHost != null && targetHost.IsPossessed) ||
                        hitCollider.GetComponent<HollowHost.Soul.SoulController>() != null;

                    if (!isPlayerTarget) continue;

                    hitCollider.SendMessage("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
                    if (CameraFollow.Instance != null)
                    {
                        CameraFollow.Instance.DoShake(0.15f, 0.12f);
                    }
                    Debug.Log($"[GiantAI] AOE Shockwave Hit Player for {damage} damage!");
                }
            }
        }

        private void ApplyMeleeBoxDamage()
        {
            Vector2 boxCenter = GetMeleeHitboxCenter();
            Collider2D[] colliders = Physics2D.OverlapBoxAll(boxCenter, meleeHitboxSize, 0f, targetLayer);

            foreach (Collider2D hitCollider in colliders)
            {
                if (hitCollider != null && hitCollider.gameObject != gameObject && !hitCollider.isTrigger)
                {
                    if (Combat.CharacterCollisionManager.IsKnockedDown(hitCollider.gameObject)) continue;

                    var targetHost = hitCollider.GetComponent<HollowHost.Host.HostController>();
                    bool isPlayerTarget = hitCollider.CompareTag(playerTag) ||
                        (targetHost != null && targetHost.IsPossessed) ||
                        hitCollider.GetComponent<HollowHost.Soul.SoulController>() != null;

                    if (!isPlayerTarget) continue;

                    hitCollider.SendMessage("TakeDamage", meleeDamage, SendMessageOptions.DontRequireReceiver);
                    if (CameraFollow.Instance != null)
                    {
                        CameraFollow.Instance.DoShake(0.08f, 0.06f);
                    }
                    Debug.Log($"[GiantAI] Horizontal Melee Smash Hit Player for {meleeDamage} damage!");
                }
            }
        }
        #endregion

        #region State Machine Helpers
        private void TransitionToState(GiantState newState)
        {
            if (currentState == newState) return;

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

            // Enter new state
            switch (currentState)
            {
                case GiantState.Idle:
                    StopMovement();
                    if (animator != null)
                    {
                        animator.SetBool(IsWalkingHash, false);
                        animator.SetInteger(StateHash, (int)GiantState.Idle);
                    }
                    break;

                case GiantState.Chase:
                    if (animator != null)
                    {
                        animator.SetBool(IsWalkingHash, true);
                        animator.SetInteger(StateHash, (int)GiantState.Chase);
                    }
                    break;

                case GiantState.SlamAttack:
                    activeAttackCoroutine = StartCoroutine(SlamAttackRoutine());
                    break;

                case GiantState.MeleeSmash:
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
        public void KnockDown()
        {
            TransitionToState(GiantState.KnockedDown);
        }

        private void ExecuteKnockDown()
        {
            StopMovement();
            gameObject.tag = "Untagged";

            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 5;
            }

            if (healthBar != null)
            {
                healthBar.gameObject.SetActive(false);
            }

            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 2.0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;

            var host = GetComponent<HollowHost.Host.GiantHostController>();
            if (host != null)
            {
                host.SetKnockedDown(true);
            }

            // Graceful transition: Idle first, then KnockedDown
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
                StartCoroutine(GiantIdleToKnockDownRoutine());
            }
        }

        /// <summary>
        /// Graceful knockdown: briefly show Idle animation before triggering KnockedDown.
        /// </summary>
        private IEnumerator GiantIdleToKnockDownRoutine()
        {
            if (animator != null)
            {
                animator.SetBool(IsWalkingHash, false);
                animator.SetInteger(StateHash, (int)GiantState.Idle);
                animator.Play("Idle", 0, 0f);
            }

            yield return new WaitForSeconds(0.15f);

            if (animator != null)
            {
                animator.Play("KnockedDown", 0, 0f);
                animator.SetInteger(StateHash, (int)GiantState.KnockedDown);
            }
        }

        #region Health & Damage
        [Header("Health & Damage")]
        [SerializeField] private float maxHealth = 250f;
        [SerializeField] private float currentHealth = 250f;
        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;

        public void TakeDamage(float damage)
        {
            if (currentState == GiantState.KnockedDown) return;

            currentHealth -= damage;
            Debug.Log($"[GiantAI] Took {damage} damage! Remaining Health: {currentHealth}");

            // Red damage flash without interrupting animations
            if (spriteRenderer != null)
            {
                CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, new Color(1f, 0.25f, 0.25f, 1f), 0.08f);
            }
            CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.6f, 8);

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
            FaceTarget(targetPos);

            if (animator != null)
            {
                animator.SetBool(IsWalkingHash, true);
                animator.SetInteger(StateHash, (int)GiantState.Chase);
                var stateInfo = animator.GetCurrentAnimatorStateInfo(0);
                if (!stateInfo.IsName("Walk") && !stateInfo.IsName("MeleeSmash") && !stateInfo.IsName("SlamAttack") && !stateInfo.IsName("KnockedDown"))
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
                animator.SetInteger(StateHash, (int)GiantState.Idle);
                var stateInfo = animator.GetCurrentAnimatorStateInfo(0);
                if (stateInfo.IsName("Walk"))
                {
                    animator.Play("Idle", 0);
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

        private Vector2 GetSlamImpactPosition()
        {
            return (Vector2)transform.position + new Vector2(facingDirection * 2.2f, 0f);
        }

        private Vector2 GetMeleeHitboxCenter()
        {
            return (Vector2)transform.position + new Vector2(meleeHitboxOffset.x * facingDirection, meleeHitboxOffset.y);
        }
        #endregion

        #region Editor Visualization (Gizmos)
        private void OnDrawGizmosSelected()
        {
            // 1. Detection Range (Yellow)
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRange);

            // 2. Slam Attack Min/Max Range (Cyan)
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, slamMinRange);
            Gizmos.DrawWireSphere(transform.position, slamMaxRange);

            // 3. AOE Shockwave Radius (Orange)
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.8f);
            Vector2 slamCenter = GetSlamImpactPosition();
            Gizmos.DrawWireSphere(slamCenter, shockwaveRadius);
            Gizmos.DrawSphere(slamCenter, 0.25f);

            // 4. Melee Attack Range (Red)
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, meleeSmashRange);

            // 5. Horizontal Melee Hitbox (Transparent Red)
            Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
            Vector2 meleeBox = GetMeleeHitboxCenter();
            Gizmos.DrawWireCube(meleeBox, meleeHitboxSize);
        }
        #endregion
    }
}

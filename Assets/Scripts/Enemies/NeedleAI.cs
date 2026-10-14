using System.Collections;
using UnityEngine;
using HollowHost.Combat;

namespace HollowHost.AI
{
    public enum NeedleState
    {
        Patrol,
        Chase,
        HeavyAttack,
        DashAttack,
        KnockedDown // Prepared for the Soul Host / Possession mechanic
    }

    [RequireComponent(typeof(Rigidbody2D))]
    public class NeedleAI : MonoBehaviour
    {
        [Header("State Information")]
        [SerializeField] private NeedleState currentState = NeedleState.Patrol;
        [Tooltip("اگر تیک خورده باشد، از همان شروع بازی ناک‌اوت است")]
        [SerializeField] private bool startKnockedDown = false;

        [Header("Patrol Settings (گشت‌زنی پیوسته بین دو نقطه)")]
        [SerializeField] private Transform patrolPointA;
        [SerializeField] private Transform patrolPointB;
        [SerializeField] private float patrolSpeed = 2.5f;
        [SerializeField] private float waypointThreshold = 0.25f;
        [Tooltip("اگر نقاط A و B ست نشده باشند، به صورت خودکار به اندازه این مسافت به چپ و راست گشت می‌زند")]
        [SerializeField] private float autoPatrolDistance = 3.5f;

        [Header("Target & Detection Settings (تشخیص پلیر)")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private string playerTag = "Player";
        [SerializeField] private float detectionRange = 9f;
        [Tooltip("فعلا به روح حمله نمی‌کند و به پاترول ادامه می‌دهد")]
        [SerializeField] private bool ignoreSoul = true;

        [Header("Chase Settings (تعقیب پلیر)")]
        [SerializeField] private float chaseSpeed = 4.5f;

        [Header("Heavy Attack Settings (حمله سنگین کاتانا با گام رو به جلو)")]
        [SerializeField] private float heavyAttackRange = 3.2f;
        [SerializeField] private float heavyDamage = 35f;
        [SerializeField] private float heavyCooldown = 3.5f;
        [Tooltip("میزان پیشروی رو به جلو در لحظه لانژ و ضربه شمشیر")]
        [SerializeField] private float heavyLungeDistance = 1.0f;
        [SerializeField] private float heavyLungeDuration = 0.25f;

        [Header("Heavy Attack Hitbox (کولایدر و محدوده اصابت تیغه)")]
        [SerializeField] private Collider2D heavyAttackHitbox;
        [SerializeField] private Vector2 hitboxOffset = new Vector2(1.10f, 0.85f);
        [SerializeField] private Vector2 hitboxSize = new Vector2(1.60f, 1.50f);
        [SerializeField] private LayerMask targetLayers;

        [Header("Dash Attack Settings (دش سرعتی در برد میانی)")]
        [SerializeField] private float dashMinRange = 4f;
        [SerializeField] private float dashMaxRange = 6.5f;
        [SerializeField] private float dashSpeed = 16f;
        [SerializeField] private float dashSlashPauseTime = 0.2f;
        [SerializeField] private float dashDamage = 25f;
        [SerializeField] private float dashCooldown = 5f;

        [Header("Movement Options")]
        [Tooltip("در حالت پلتفرمر دو‌بعدی، کاراکتر فقط در افق حرکت کرده و فیزیک عمودی/گرانش حفظ می‌شود.")]
        [SerializeField] private bool isPlatformer2D = true;

        [Header("Components")]
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer spriteRenderer;

        public static readonly int AnimIdle = Animator.StringToHash("Ran_Idle");
        public static readonly int AnimWalk = Animator.StringToHash("Ran_Walk");
        public static readonly int AnimHeavy = Animator.StringToHash("Ran_Attack_Heavy");
        public static readonly int AnimDash = Animator.StringToHash("Ran_Dash");
        public static readonly int AnimJump = Animator.StringToHash("Ran_Jump");
        public static readonly int AnimKnockedDown = Animator.StringToHash("Ran_KnockedDown");
        public static readonly int AnimKnockedDownRest = Animator.StringToHash("Ran_KnockedDown_Rest");

        // References & Internal State
        private Rigidbody2D rb;
        private Transform currentPatrolTarget;
        private Vector2 autoPointA;
        private Vector2 autoPointB;
        private Vector2 currentAutoTargetPos;
        private bool isUsingAutoPoints = false;
        private Coroutine activeAttackCoroutine = null;
        private int currentAnimHash = 0;
        private int facingDirection = 1; // 1 = Right, -1 = Left

        // Cooldown Timers
        private float heavyCooldownTimer = 0f;
        private float dashCooldownTimer = 0f;

        public NeedleState CurrentState => currentState;
        public bool IsKnockedDown => currentState == NeedleState.KnockedDown;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            if (animator == null) animator = GetComponent<Animator>();
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

            // Setup layer mask fallback for Player if not configured
            if (targetLayers == 0)
            {
                targetLayers = LayerMask.GetMask("Player", "Default");
            }

            // Ensure attack hitbox starts disabled
            if (heavyAttackHitbox != null)
            {
                heavyAttackHitbox.gameObject.SetActive(false);
            }

            if (startKnockedDown && animator != null)
            {
                PlayAnimation(AnimKnockedDownRest, true);
                animator.Update(0f);
            }
        }

        private void Start()
        {
            if (startKnockedDown)
            {
                KnockDown();
                return;
            }

            // Auto-locate player if not assigned in Inspector
            if (playerTransform == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag(playerTag);
                if (playerObj != null)
                {
                    playerTransform = playerObj.transform;
                }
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

        private void Update()
        {
            // KnockedDown state halts all AI logic (ready for Soul Possession)
            if (currentState == NeedleState.KnockedDown)
                return;

            // Update Cooldowns
            if (heavyCooldownTimer > 0f) heavyCooldownTimer -= Time.deltaTime;
            if (dashCooldownTimer > 0f) dashCooldownTimer -= Time.deltaTime;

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
                case NeedleState.DashAttack:
                    // Attack execution is driven by Coroutines
                    break;
            }
        }

        #region Patrol Logic (گشت‌زنی پیوسته بدون وقفه آیدل)
        private void HandlePatrol()
        {
            // Transition to Chase if Player is detected within detectionRange
            if (IsPlayerDetected())
            {
                TransitionToState(NeedleState.Chase);
                return;
            }

            // Move continuously towards current patrol waypoint (either assigned Transform or auto-patrol position)
            Vector2 targetPos = isUsingAutoPoints ? currentAutoTargetPos : (Vector2)currentPatrolTarget.position;
            MoveTowardsTarget(targetPos, patrolSpeed);

            // Check if waypoint reached
            float distToWaypoint = Mathf.Abs(transform.position.x - targetPos.x);
            if (distToWaypoint <= waypointThreshold)
            {
                // Smoothly switch waypoint and continue walking immediately without idling
                if (isUsingAutoPoints)
                {
                    currentAutoTargetPos = (currentAutoTargetPos == autoPointA) ? autoPointB : autoPointA;
                }
                else
                {
                    currentPatrolTarget = (currentPatrolTarget == patrolPointA) ? patrolPointB : patrolPointA;
                }
            }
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
            if (distToPlayer > detectionRange * 1.3f)
            {
                TransitionToState(NeedleState.Patrol);
                return;
            }

            // Combat Trigger 1: Close-Range Heavy Attack
            if (distToPlayer <= heavyAttackRange && heavyCooldownTimer <= 0f)
            {
                TransitionToState(NeedleState.HeavyAttack);
                return;
            }

            // Combat Trigger 2: Mid-Range Dash Attack
            if (distToPlayer >= dashMinRange && distToPlayer <= dashMaxRange && dashCooldownTimer <= 0f)
            {
                TransitionToState(NeedleState.DashAttack);
                return;
            }

            // Continue Chasing
            FaceTarget(playerTransform.position);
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

            // Play Heavy Attack Animation (49 frames at 24fps = ~2.04s)
            PlayAnimation(AnimHeavy, true);

            // Phase 1: Wind-Up & Stance Preparation (~0.65s, frames 0 - 15)
            yield return new WaitForSeconds(0.65f);

            // Phase 2: Forward Lunge & Thrust Strike (~0.25s, frames 16 - 22)
            // Lunge forward slightly during the thrust
            Vector2 lungeTarget = (Vector2)transform.position + new Vector2(facingDirection * heavyLungeDistance, 0f);
            float lungeElapsed = 0f;
            Vector2 startPos = transform.position;

            // Enable Hitbox
            if (heavyAttackHitbox != null) heavyAttackHitbox.gameObject.SetActive(true);

            // Check damage on thrust impact
            CheckAndApplyHeavyAttackDamage();

            while (lungeElapsed < heavyLungeDuration)
            {
                lungeElapsed += Time.deltaTime;
                float t = Mathf.Clamp01(lungeElapsed / heavyLungeDuration);
                float newX = Mathf.Lerp(startPos.x, lungeTarget.x, t);
                SetVelocity(new Vector2((newX - transform.position.x) / Mathf.Max(0.001f, Time.deltaTime), GetCurrentVerticalVelocity()));
                yield return null;
            }

            StopMovement();

            // Phase 3: Blade Impact Hold (~0.45s, frames 23 - 34)
            yield return new WaitForSeconds(0.45f);

            // Disable Hitbox
            if (heavyAttackHitbox != null) heavyAttackHitbox.gameObject.SetActive(false);

            // Phase 4: Recovery & Katana Sheathing (~0.65s, frames 35 - 48)
            yield return new WaitForSeconds(0.65f);

            // Reset Cooldown & Return to Chase
            heavyCooldownTimer = heavyCooldown;
            activeAttackCoroutine = null;
            TransitionToState(NeedleState.Chase);
        }

        private void CheckAndApplyHeavyAttackDamage()
        {
            Vector2 boxCenter = GetHitboxCenter();
            Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, hitboxSize, 0f, targetLayers);
            foreach (Collider2D hit in hits)
            {
                if (hit != null && hit.gameObject != gameObject && hit.CompareTag(playerTag))
                {
                    ApplyDamageToTarget(heavyDamage);
                    break;
                }
            }
        }
        #endregion

        #region Dash Attack Logic (دش سرعتی و بازگشت)
        private IEnumerator DashAttackRoutine()
        {
            StopMovement();
            Vector2 returnPosition = transform.position;
            Vector2 targetPosition = playerTransform != null ? (Vector2)playerTransform.position : (returnPosition + Vector2.right * 3f);

            if (isPlatformer2D)
            {
                targetPosition.y = transform.position.y;
            }

            FaceTarget(targetPosition);
            PlayAnimation(AnimDash, true);

            // 1. Rapid Dash to Target
            yield return StartCoroutine(MoveToPositionRoutine(targetPosition, dashSpeed));

            // 2. Perform Sword Strike at the target position
            ApplyDamageToTarget(dashDamage);

            yield return new WaitForSeconds(dashSlashPauseTime);

            // 3. Immediately Dash Back to Original Position
            FaceTarget(returnPosition);
            yield return StartCoroutine(MoveToPositionRoutine(returnPosition, dashSpeed));

            // Reset Dash Cooldown & Return to Chase
            dashCooldownTimer = dashCooldown;
            activeAttackCoroutine = null;
            TransitionToState(NeedleState.Chase);
        }

        private IEnumerator MoveToPositionRoutine(Vector2 destination, float speed)
        {
            while (Vector2.Distance(transform.position, destination) > 0.15f)
            {
                if (isPlatformer2D)
                {
                    SetVelocity(new Vector2((destination.x - transform.position.x > 0 ? 1 : -1) * speed, GetCurrentVerticalVelocity()));
                }
                else
                {
                    SetVelocity((destination - (Vector2)transform.position).normalized * speed);
                }
                yield return null;
            }

            StopMovement();
            transform.position = destination;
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

                case NeedleState.DashAttack:
                    activeAttackCoroutine = StartCoroutine(DashAttackRoutine());
                    break;

                case NeedleState.KnockedDown:
                    ExecuteKnockDown();
                    break;
            }
        }

        /// <summary>
        /// Call this externally when Ran is defeated, stunned, or ready for possession.
        /// </summary>
        public void KnockDown()
        {
            TransitionToState(NeedleState.KnockedDown);
        }

        private void ExecuteKnockDown()
        {
            StopMovement();
            if (heavyAttackHitbox != null) heavyAttackHitbox.gameObject.SetActive(false);

            // Play the resting knocked-down frame if starting knocked down, else play fall-to-knee animation
            if (startKnockedDown)
            {
                PlayAnimation(AnimKnockedDownRest, true);
            }
            else
            {
                PlayAnimation(AnimKnockedDown, true);
            }
            Debug.Log("[Ran / NeedleAI] Ran has been knocked down! Ready for Soul Possession (Press E).");
        }
        #endregion

        #region Movement & Animation Control
        public void PlayAnimation(int animHash, bool force = false)
        {
            if (animator == null) return;
            if (!force && currentAnimHash == animHash) return;
            currentAnimHash = animHash;
            animator.Play(animHash);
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
        [Header("Health & Damage")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float currentHealth = 100f;
        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;

        public void TakeDamage(float damage)
        {
            if (currentState == NeedleState.KnockedDown) return;

            currentHealth -= damage;
            Debug.Log($"[NeedleAI] Took {damage} damage! Remaining Health: {currentHealth}");

            if (spriteRenderer != null)
            {
                CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, Color.white, 0.08f);
            }
            CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 0.9f, 6);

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
        #endregion

        #region Editor Visualization (Gizmos)
        private void OnDrawGizmosSelected()
        {
            // 1. Detection Range (Yellow)
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRange);

            // 2. Dash Attack Min/Max Range (Cyan)
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, dashMinRange);
            Gizmos.DrawWireSphere(transform.position, dashMaxRange);

            // 3. Heavy Attack Range (Red Wire Sphere)
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, heavyAttackRange);

            // 4. Heavy Katana Thrust Hitbox (Red Solid/Wire Box)
            Gizmos.color = new Color(1f, 0.1f, 0.1f, 0.6f);
            int dir = spriteRenderer != null && spriteRenderer.flipX ? -1 : 1;
            Vector2 boxCenter = (Vector2)transform.position + new Vector2(hitboxOffset.x * dir, hitboxOffset.y);
            Gizmos.DrawWireCube(boxCenter, hitboxSize);

            // 5. Patrol Waypoints (Green)
            Gizmos.color = Color.green;
            if (patrolPointA != null && patrolPointB != null)
            {
                Gizmos.DrawLine(patrolPointA.position, patrolPointB.position);
                Gizmos.DrawWireSphere(patrolPointA.position, 0.3f);
                Gizmos.DrawWireSphere(patrolPointB.position, 0.3f);
            }
            else
            {
                Vector3 pA = Application.isPlaying && isUsingAutoPoints ? (Vector3)autoPointA : transform.position + Vector3.left * autoPatrolDistance;
                Vector3 pB = Application.isPlaying && isUsingAutoPoints ? (Vector3)autoPointB : transform.position + Vector3.right * autoPatrolDistance;
                Gizmos.DrawLine(pA, pB);
                Gizmos.DrawWireSphere(pA, 0.3f);
                Gizmos.DrawWireSphere(pB, 0.3f);
            }
        }
        #endregion
    }
}

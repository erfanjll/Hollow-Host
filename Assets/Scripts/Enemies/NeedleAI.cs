using System.Collections;
using UnityEngine;

namespace HollowHost.AI
{
    public enum NeedleState
    {
        Patrol,
        Chase,
        DashAttack,
        MeleeCombo,
        KnockedDown // Prepared for the Soul Host / Possession mechanic
    }

    [RequireComponent(typeof(Rigidbody2D))]
    public class NeedleAI : MonoBehaviour
    {
        [Header("State Information")]
        [SerializeField] private NeedleState currentState = NeedleState.Patrol;

        [Header("Patrol Settings")]
        [SerializeField] private Transform patrolPointA;
        [SerializeField] private Transform patrolPointB;
        [SerializeField] private float patrolSpeed = 2.5f;
        [SerializeField] private float waypointThreshold = 0.2f;
        [SerializeField] private float patrolWaitDuration = 0.5f;

        [Header("Target & Detection Settings")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private string playerTag = "Player";
        [SerializeField] private float detectionRange = 10f;

        [Header("Chase Settings")]
        [SerializeField] private float chaseSpeed = 5f;

        [Header("Dash Attack Settings (Mid-Range 4 - 6 Units)")]
        [SerializeField] private float dashMinRange = 4f;
        [SerializeField] private float dashMaxRange = 6f;
        [SerializeField] private float dashSpeed = 16f;
        [SerializeField] private float dashSlashPauseTime = 0.2f;
        [SerializeField] private float dashDamage = 25f;
        [SerializeField] private float dashCooldown = 5f;

        [Header("Melee Combo Settings (Close-Range < 4 Units)")]
        [SerializeField] private float meleeAttackRange = 4f;
        [SerializeField] private float timeBetweenComboHits = 0.3f;
        [SerializeField] private float comboRecoveryTime = 0.4f;
        [SerializeField] private float meleeComboCooldown = 2f;
        [SerializeField] private float hit1Damage = 10f;
        [SerializeField] private float hit2Damage = 12f;
        [SerializeField] private float hit3Damage = 20f;

        [Header("Movement Options")]
        [Tooltip("If true, treats character as a 2D Platformer (moves along X axis, keeps gravity intact). If false, moves freely in 2D (Top-Down).")]
        [SerializeField] private bool isPlatformer2D = true;

        [Header("Components")]
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer spriteRenderer;

        public static readonly int AnimIdle = Animator.StringToHash("Ran_Idle");
        public static readonly int AnimWalk = Animator.StringToHash("Ran_Walk");

        // References & Internal State
        private Rigidbody2D rb;
        private Transform currentPatrolTarget;
        private bool isWaitingAtWaypoint = false;
        private Coroutine activeAttackCoroutine = null;
        private int currentAnimHash = 0;

        // Cooldown Timers
        private float dashCooldownTimer = 0f;
        private float meleeCooldownTimer = 0f;

        public NeedleState CurrentState => currentState;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            if (animator == null) animator = GetComponent<Animator>();
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void Start()
        {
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
            currentPatrolTarget = patrolPointA != null ? patrolPointA : transform;
        }

        private void Update()
        {
            // KnockedDown state pauses AI actions (for possession)
            if (currentState == NeedleState.KnockedDown)
                return;

            // Update Cooldowns
            if (dashCooldownTimer > 0f) dashCooldownTimer -= Time.deltaTime;
            if (meleeCooldownTimer > 0f) meleeCooldownTimer -= Time.deltaTime;

            // State Machine Tick
            switch (currentState)
            {
                case NeedleState.Patrol:
                    HandlePatrol();
                    break;

                case NeedleState.Chase:
                    HandleChase();
                    break;

                case NeedleState.DashAttack:
                case NeedleState.MeleeCombo:
                    // Attack execution is driven by Coroutines
                    break;
            }
        }

        #region Patrol Logic
        private void HandlePatrol()
        {
            // Transition to Chase if Player is detected within detectionRange
            if (IsPlayerDetected())
            {
                TransitionToState(NeedleState.Chase);
                return;
            }

            if (isWaitingAtWaypoint || patrolPointA == null || patrolPointB == null)
            {
                StopMovement();
                return;
            }

            // Move towards current patrol waypoint
            MoveTowardsTarget(currentPatrolTarget.position, patrolSpeed);

            // Check if waypoint reached
            float distToWaypoint = GetDistance(transform.position, currentPatrolTarget.position);
            if (distToWaypoint <= waypointThreshold)
            {
                StartCoroutine(PatrolWaitRoutine());
            }
        }

        private IEnumerator PatrolWaitRoutine()
        {
            isWaitingAtWaypoint = true;
            StopMovement();

            // // TODO: Trigger Idle / Patrol Pause Animation here

            yield return new WaitForSeconds(patrolWaitDuration);

            // Switch to the other waypoint
            currentPatrolTarget = (currentPatrolTarget == patrolPointA) ? patrolPointB : patrolPointA;
            isWaitingAtWaypoint = false;
        }
        #endregion

        #region Chase Logic
        private void HandleChase()
        {
            if (playerTransform == null)
            {
                TransitionToState(NeedleState.Patrol);
                return;
            }

            float distToPlayer = GetDistance(transform.position, playerTransform.position);

            // Lost player: return to Patrol
            // if (distToPlayer > detectionRange)
            // {
            //     TransitionToState(NeedleState.Patrol);
            //     return;
            // }

            // Check Combat Triggers:
            // 1. Close-Range Attack (< 4 units)
            if (distToPlayer < meleeAttackRange && meleeCooldownTimer <= 0f)
            {
                TransitionToState(NeedleState.MeleeCombo);
                return;
            }

            // 2. Mid-Range Dash Attack (4 - 6 units)
            if (distToPlayer >= dashMinRange && distToPlayer <= dashMaxRange && dashCooldownTimer <= 0f)
            {
                TransitionToState(NeedleState.DashAttack);
                return;
            }

            // Continue Chasing
            FaceTarget(playerTransform.position);
            MoveTowardsTarget(playerTransform.position, chaseSpeed);

            // // TODO: Trigger Run / Chase Animation here
        }
        #endregion

        #region Dash Attack Logic (Mid-Range: 4 - 6 units)
        private IEnumerator DashAttackRoutine()
        {
            StopMovement();
            Vector2 returnPosition = transform.position;
            Vector2 targetPosition = playerTransform != null ? (Vector2)playerTransform.position : (returnPosition + Vector2.right * 3f);

            // Adjust target if in platformer mode (dash horizontally towards target X)
            if (isPlatformer2D)
            {
                targetPosition.y = transform.position.y;
            }

            FaceTarget(targetPosition);

            // // TODO: Trigger Dash-Forward Windup / Trail VFX here

            // 1. Rapid Dash to Target
            yield return StartCoroutine(MoveToPositionRoutine(targetPosition, dashSpeed));

            // 2. Perform Sword Strike at the target position
            // // TODO: Trigger Sword Slash Animation here
            // // TODO: Enable Dash Slash Hitbox (Damage: dashDamage)
            ApplyDamageToTarget(dashDamage);

            yield return new WaitForSeconds(dashSlashPauseTime);

            // // TODO: Disable Dash Slash Hitbox here
            // // TODO: Trigger Dash-Backward Animation / VFX here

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
                Vector2 newPos = Vector2.MoveTowards(transform.position, destination, speed * Time.deltaTime);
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

        #region Melee Combo Logic (Close-Range: < 4 units, 3 Hits)
        private IEnumerator MeleeComboRoutine()
        {
            StopMovement();

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // --- HIT 1 ---
            // // TODO: Trigger Katana Attack 1 Animation here
            // // TODO: Enable Hitbox 1 (Damage: hit1Damage)
            ApplyDamageToTarget(hit1Damage);
            yield return new WaitForSeconds(timeBetweenComboHits);
            // // TODO: Disable Hitbox 1

            if (playerTransform != null) FaceTarget(playerTransform.position);

            // --- HIT 2 ---
            // // TODO: Trigger Katana Attack 2 Animation here
            // // TODO: Enable Hitbox 2 (Damage: hit2Damage)
            ApplyDamageToTarget(hit2Damage);
            yield return new WaitForSeconds(timeBetweenComboHits);
            // // TODO: Disable Hitbox 2

            if (playerTransform != null) FaceTarget(playerTransform.position);

            // --- HIT 3 (Finisher) ---
            // // TODO: Trigger Katana Attack 3 (Finisher) Animation here
            // // TODO: Enable Hitbox 3 (Damage: hit3Damage)
            ApplyDamageToTarget(hit3Damage);
            yield return new WaitForSeconds(comboRecoveryTime);
            // // TODO: Disable Hitbox 3

            // Reset Melee Cooldown & Return to Chase
            meleeCooldownTimer = meleeComboCooldown;
            activeAttackCoroutine = null;
            TransitionToState(NeedleState.Chase);
        }
        #endregion

        #region State Machine Helpers
        private void TransitionToState(NeedleState newState)
        {
            if (currentState == newState) return;

            // Exit previous state
            if (activeAttackCoroutine != null)
            {
                StopCoroutine(activeAttackCoroutine);
                activeAttackCoroutine = null;
            }

            currentState = newState;

            // Enter new state
            switch (currentState)
            {
                case NeedleState.Patrol:
                    break;

                case NeedleState.Chase:
                    break;

                case NeedleState.DashAttack:
                    activeAttackCoroutine = StartCoroutine(DashAttackRoutine());
                    break;

                case NeedleState.MeleeCombo:
                    activeAttackCoroutine = StartCoroutine(MeleeComboRoutine());
                    break;

                case NeedleState.KnockedDown:
                    StopMovement();
                    // // TODO: Trigger Knockdown / Stun Animation here (Available for Soul Possession)
                    break;
            }
        }

        /// <summary>
        /// Can be called externally when Needle's health reaches zero or is stunned, 
        /// preparing it for the Soul Possession mechanic.
        /// </summary>
        public void KnockDown()
        {
            TransitionToState(NeedleState.KnockedDown);
        }
        #endregion

        #region Movement & Physics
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
            PlayAnimation(AnimIdle);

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
                if (spriteRenderer != null)
                {
                    spriteRenderer.flipX = directionX < 0;
                }
                else
                {
                    Vector3 scale = transform.localScale;
                    scale.x = directionX > 0 ? Mathf.Abs(scale.x) : -Mathf.Abs(scale.x);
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
            if (playerTransform == null) return false;
            return GetDistance(transform.position, playerTransform.position) <= detectionRange;
        }

        private void ApplyDamageToTarget(float damage)
        {
            // Placeholder damage application (hook up to your Health / IDamageable component)
            // Example:
            // if (playerTransform != null && GetDistance(transform.position, playerTransform.position) <= 2.5f)
            // {
            //     IDamageable damageable = playerTransform.GetComponent<IDamageable>();
            //     damageable?.TakeDamage(damage);
            // }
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

            // 3. Melee Attack Range (Red)
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, meleeAttackRange);

            // 4. Patrol Waypoints (Green)
            if (patrolPointA != null && patrolPointB != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(patrolPointA.position, patrolPointB.position);
                Gizmos.DrawWireSphere(patrolPointA.position, 0.3f);
                Gizmos.DrawWireSphere(patrolPointB.position, 0.3f);
            }
        }
        #endregion
    }
}

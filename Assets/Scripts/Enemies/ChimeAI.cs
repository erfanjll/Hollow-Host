using System.Collections;
using UnityEngine;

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
        [SerializeField] private bool hasPerformedPanicDash = false;
        [SerializeField] private bool isSurrendered = false;

        [Header("Target & Detection Settings")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private string playerTag = "Player";
        [Tooltip("When player is closer than this distance (default 10 units), Chime stops patrolling and faces the player. DOES NOT CHASE.")]
        [SerializeField] private float detectionRange = 10f;

        [Header("Patrol Settings (Player Distance > 10 Units)")]
        [SerializeField] private Transform[] patrolWaypoints;
        [SerializeField] private float patrolSpeed = 2f;
        [SerializeField] private float waypointThreshold = 0.25f;
        [SerializeField] private float patrolWaitDuration = 1f;

        [Header("Straight Spear Attack Settings (Range: 2 - 8 Units)")]
        [SerializeField] private float minAttackRange = 2f;
        [SerializeField] private float maxAttackRange = 8f;
        [SerializeField] private float attackCooldown = 2.5f;
        [SerializeField] private float attackWindupDuration = 0.45f;
        [SerializeField] private float attackRecoveryDuration = 0.35f;
        [SerializeField] private Transform spearSpawnPoint;
        [SerializeField] private GameObject spearPrefabTypeA;
        [SerializeField] private GameObject spearPrefabTypeB;
        [Tooltip("Tracks which spear type will be thrown next (Alternates between A and B).")]
        [SerializeField] private bool nextIsTypeA = true;
        [SerializeField] private float spearSpeed = 14f;
        [SerializeField] private float spearDamage = 20f;

        [Header("Critical Distance & Surrender Settings (Range < 2 Units)")]
        [Tooltip("Threshold where player gets dangerously close. Triggers backward dash (1st time) or surrender (subsequent times).")]
        [SerializeField] private float criticalDistance = 2f;
        [SerializeField] private float panicDashSpeed = 12f;
        [SerializeField] private float panicDashDuration = 0.3f;
        [SerializeField] private float postDashRecoveryDuration = 0.2f;

        [Header("Movement & Physics Options")]
        [Tooltip("If true, treats character as a 2D Platformer (moves along X axis, keeps gravity intact). If false, moves freely in 2D (Top-Down).")]
        [SerializeField] private bool isPlatformer2D = true;

        [Header("Animation")]
        [SerializeField] private Animator animator;

        // References & Internal Variables
        private Rigidbody2D rb;
        private int currentWaypointIndex = 0;
        private bool isWaitingAtWaypoint = false;
        private float attackCooldownTimer = 0f;
        private Coroutine activeActionCoroutine = null;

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
            rb = GetComponent<Rigidbody2D>();
            if (animator == null)
            {
                animator = GetComponent<Animator>();
                if (animator == null)
                {
                    animator = GetComponentInChildren<Animator>();
                }
            }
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
        }

        private void Update()
        {
            // If in Surrendered / KnockedDown state, completely halt AI logic (ready for Possession / Soul Host)
            if (currentState == ChimeState.KnockedDown)
            {
                StopMovement();
                return;
            }

            // Decrement attack cooldown
            if (attackCooldownTimer > 0f)
            {
                attackCooldownTimer -= Time.deltaTime;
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

            // Check if waypoints are properly configured
            if (patrolWaypoints == null || patrolWaypoints.Length == 0 || isWaitingAtWaypoint)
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

            // Move towards the current waypoint
            MoveTowardsTarget(targetWaypoint.position, patrolSpeed);

            // Trigger Walk / Patrol Animation
            if (animator != null)
            {
                animator.SetBool(IsPatrollingHash, true);
                animator.SetBool(IsWalkingHash, true);
                animator.SetInteger(StateHash, 1);
            }

            // Check if reached current waypoint
            float distanceToWaypoint = GetDistance(transform.position, targetWaypoint.position);
            if (distanceToWaypoint <= waypointThreshold)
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
            // // TODO: Play Footstep Stop SFX here

            yield return new WaitForSeconds(patrolWaitDuration);

            // Advance to next waypoint (loops around)
            if (patrolWaypoints != null && patrolWaypoints.Length > 0)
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

            // 1. Critical Distance Check (< 2 units)
            if (distToPlayer < criticalDistance)
            {
                if (!hasPerformedPanicDash)
                {
                    // First time: Panic Dash backwards
                    TransitionToState(ChimeState.PanicDash);
                }
                else
                {
                    // Subsequent times: Surrender & enter KnockedDown state
                    TransitionToState(ChimeState.KnockedDown);
                }
                return;
            }

            // 2. Spear Attack Range Check (Between 2 and 8 units)
            if (distToPlayer >= minAttackRange && distToPlayer <= maxAttackRange && attackCooldownTimer <= 0f)
            {
                TransitionToState(ChimeState.ThrowAttack);
                return;
            }
        }
        #endregion

        #region Straight Spear Throw Attack (Alternating Type A & Type B)
        private IEnumerator ThrowAttackRoutine()
        {
            StopMovement();

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // Determine which spear type to throw this turn
            GameObject chosenSpearPrefab = nextIsTypeA ? spearPrefabTypeA : spearPrefabTypeB;
            string spearTypeName = nextIsTypeA ? "Spear Type A" : "Spear Type B";

            // Trigger Spear Throw Attack Animation (Windup through Release)
            if (animator != null)
            {
                animator.SetBool(IsPatrollingHash, false);
                animator.SetBool(IsWalkingHash, false);
                animator.SetTrigger(ThrowAttackHash);
                animator.SetInteger(StateHash, 2);
            }
            // // TODO: Play Spear Windup Sound Effect / Weapon Raise Audio here
            // // TODO: Show Throw Indicator / Aim Line VFX if desired

            yield return new WaitForSeconds(attackWindupDuration);

            // Re-align facing before shooting
            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // Calculate straight horizontal direction based on facing scale
            float facingDirX = transform.localScale.x > 0 ? 1f : -1f;
            Vector2 fireDirection = new Vector2(facingDirX, 0f);

            // Determine spawn location
            Vector3 spawnPos = spearSpawnPoint != null ? spearSpawnPoint.position : transform.position + new Vector3(facingDirX * 0.7f, 0.2f, 0f);

            // Instantiate and launch the chosen spear
            if (chosenSpearPrefab != null)
            {
                GameObject spearInstance = Instantiate(chosenSpearPrefab, spawnPos, Quaternion.identity);

                // Initialize projectile straight flight
                ChimeSpearProjectile projectile = spearInstance.GetComponent<ChimeSpearProjectile>();
                if (projectile != null)
                {
                    projectile.Initialize(fireDirection, spearSpeed, spearDamage, playerTag);
                }
                else
                {
                    // Fallback if generic Rigidbody2D is used
                    Rigidbody2D spearRb = spearInstance.GetComponent<Rigidbody2D>();
                    if (spearRb != null)
                    {
                        spearRb.gravityScale = 0f;
#if UNITY_6000_0_OR_NEWER
                        spearRb.linearVelocity = fireDirection * spearSpeed;
#else
                        spearRb.velocity = fireDirection * spearSpeed;
#endif
                    }
                }
            }
            else
            {
                Debug.LogWarning($"[ChimeAI] {spearTypeName} prefab is not assigned in the Inspector!", this);
            }

            // // TODO: Trigger Spear Throw Release Animation here (e.g. animator.SetTrigger("SpearRelease"))
            // // TODO: Play Spear Throw Whoosh / Launch Audio here
            // // TODO: Spawn Spear Throw Muzzle Flash / Dust VFX here

            // Toggle alternating spear type for next attack
            nextIsTypeA = !nextIsTypeA;

            yield return new WaitForSeconds(attackRecoveryDuration);

            // Set attack cooldown
            attackCooldownTimer = attackCooldown;

            activeActionCoroutine = null;
            TransitionToState(ChimeState.AlertStand);
        }
        #endregion

        #region Panic Dash Logic (First time distance < 2 units)
        private IEnumerator PanicDashRoutine()
        {
            // Mark that the panic dash has been used once
            hasPerformedPanicDash = true;

            StopMovement();

            // Calculate backward direction: strictly away from the player
            float backwardDirectionX = 0f;
            if (playerTransform != null)
            {
                // If player is on the right, backward is left (-1); if on the left, backward is right (+1)
                backwardDirectionX = Mathf.Sign(transform.position.x - playerTransform.position.x);
                // Keep eyes on the player even while dashing backwards
                FaceTarget(playerTransform.position);
            }
            else
            {
                // Fallback: dash opposite to current facing direction
                backwardDirectionX = transform.localScale.x > 0 ? -1f : 1f;
            }

            // // TODO: Trigger Panic Dash / Backstep Animation here (e.g. animator.SetTrigger("PanicDash"))
            // // TODO: Play Panic Gasp / Dash Audio here
            // // TODO: Spawn Dash Dust / Trail VFX here

            // Execute rapid backward dash
            float elapsed = 0f;
            while (elapsed < panicDashDuration)
            {
                elapsed += Time.deltaTime;

                if (isPlatformer2D)
                {
                    SetVelocity(new Vector2(backwardDirectionX * panicDashSpeed, GetCurrentVerticalVelocity()));
                }
                else
                {
                    SetVelocity(new Vector2(backwardDirectionX * panicDashSpeed, 0f));
                }

                yield return null;
            }

            StopMovement();

            // Brief recovery pause after dashing
            yield return new WaitForSeconds(postDashRecoveryDuration);

            activeActionCoroutine = null;
            TransitionToState(ChimeState.AlertStand);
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

            if (activeActionCoroutine != null)
            {
                StopCoroutine(activeActionCoroutine);
                activeActionCoroutine = null;
            }

            // // TODO: Trigger Surrender / Knocked Down / Hands Up Animation here (e.g. animator.SetTrigger("Surrender"))
            // // TODO: Play Surrender Groan / Weapon Drop SFX here
            // // TODO: Spawn Surrender / Vulnerable State VFX (e.g. Sweat drops, broken spear, soul glow)
            // // TODO: Enable Soul Host interaction prompt (IDamageable or IPossessable)

            Debug.Log($"[ChimeAI] {gameObject.name} has surrendered and entered KnockedDown / Vulnerable state!");
        }

        /// <summary>
        /// Public method to revive or reset Chime from KnockedDown state if needed by gameplay systems.
        /// </summary>
        public void Revive()
        {
            isSurrendered = false;
            hasPerformedPanicDash = false;
            TransitionToState(ChimeState.AlertStand);

            // // TODO: Trigger Stand Up / Recovery Animation here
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

        private void FaceTarget(Vector2 targetPosition)
        {
            float directionX = targetPosition.x - transform.position.x;
            if (Mathf.Abs(directionX) > 0.05f)
            {
                Vector3 scale = transform.localScale;
                scale.x = directionX > 0 ? Mathf.Abs(scale.x) : -Mathf.Abs(scale.x);
                transform.localScale = scale;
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
        #endregion

        #region Editor Visualization (Gizmos)
        private void OnDrawGizmosSelected()
        {
            Vector3 center = transform.position;

            // 1. Detection Range (Yellow) - 10 Units
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(center, detectionRange);

            // 2. Spear Attack Range (Cyan) - Between 2 and 8 Units
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(center, minAttackRange);
            Gizmos.DrawWireSphere(center, maxAttackRange);

            // 3. Critical Distance (Red) - Less than 2 Units
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(center, criticalDistance);

            // 4. Spear Spawn Point & Straight Trajectory Preview (Blue)
            Vector3 spawnPos = spearSpawnPoint != null ? spearSpawnPoint.position : transform.position + new Vector3((transform.localScale.x > 0 ? 1 : -1) * 0.7f, 0.2f, 0f);
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(spawnPos, 0.15f);
            float dirX = transform.localScale.x > 0 ? 1f : -1f;
            Gizmos.DrawRay(spawnPos, new Vector3(dirX * maxAttackRange, 0f, 0f));

            // 5. Patrol Waypoints & Paths (Green)
            if (patrolWaypoints != null && patrolWaypoints.Length > 0)
            {
                Gizmos.color = Color.green;
                for (int i = 0; i < patrolWaypoints.Length; i++)
                {
                    if (patrolWaypoints[i] != null)
                    {
                        Gizmos.DrawWireSphere(patrolWaypoints[i].position, 0.25f);

                        // Draw path line to next waypoint
                        int nextIdx = (i + 1) % patrolWaypoints.Length;
                        if (patrolWaypoints[nextIdx] != null)
                        {
                            Gizmos.DrawLine(patrolWaypoints[i].position, patrolWaypoints[nextIdx].position);
                        }
                    }
                }
            }
        }
        #endregion
    }
}

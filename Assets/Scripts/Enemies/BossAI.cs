using System.Collections;
using UnityEngine;
using HollowHost.Combat;

namespace HollowHost.AI
{
    public enum BossPhase
    {
        Phase1, // Health > 50%: Standard movement, 2-hit sword combo, backstep disengage, special ability every 3 strikes
        Phase2  // Health <= 50%: Enhanced patterns, special ability empowers sword for 3 skill-draining strikes
    }

    public enum BossState
    {
        Idle,               // Stationary when player is out of detection range
        Chase,              // Running towards player
        EngageSequence,     // Forward rush -> 2-Hit Sword Combo -> Backstep disengage
        SpecialAbility,     // High-impact special ability executed every 3 sword attacks
        PhaseTransition,    // Invulnerable transition sequence when entering Phase 2
        KnockedDown         // Vulnerable state for Soul Possession / defeat
    }

    [RequireComponent(typeof(Rigidbody2D))]
    public class BossAI : MonoBehaviour
    {
        [Header("Phase & State Information")]
        [SerializeField] private BossPhase currentPhase = BossPhase.Phase1;
        [SerializeField] private BossState currentState = BossState.Idle;
        [Tooltip("Percentage threshold of max health to trigger Phase 2 (default 0.5 = 50%).")]
        [Range(0.1f, 0.9f)]
        [SerializeField] private float phase2HealthThreshold = 0.5f;

        [Header("Health & Damage Settings")]
        [SerializeField] private float maxHealth = 500f;
        [SerializeField] private float currentHealth = 500f;
        [SerializeField] private bool isInvulnerable = false;

        [Header("Target & Detection Settings")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private string playerTag = "Player";
        [Tooltip("Distance threshold to detect and begin pursuing the player.")]
        [SerializeField] private float detectionRange = 12f;
        [Tooltip("Distance threshold (< 4 units) to trigger forward rush and sword engagement.")]
        [SerializeField] private float engageDistanceThreshold = 4f;
        [SerializeField] private LayerMask targetLayers;

        [Header("Movement Settings")]
        [SerializeField] private float chaseSpeed = 3.5f;
        [Tooltip("Speed when dashing/rushing forward into melee range.")]
        [SerializeField] private float rushSpeed = 7.5f;
        [SerializeField] private float rushDuration = 0.25f;
        [Tooltip("Speed when backstepping away from player after the combo.")]
        [SerializeField] private float backstepSpeed = 6.5f;
        [SerializeField] private float backstepDuration = 0.35f;
        [Tooltip("Cooldown period between complete attack sequences.")]
        [SerializeField] private float attackSequenceCooldown = 1.5f;

        [Header("Sword Combo Settings (2 Consecutive Strikes)")]
        [SerializeField] private float slash1Damage = 25f;
        [SerializeField] private float slash2Damage = 35f;
        [SerializeField] private float slash1Windup = 0.25f;
        [SerializeField] private float comboInterval = 0.2f;
        [SerializeField] private float slash2Windup = 0.3f;
        [SerializeField] private float comboRecoveryTime = 0.35f;
        [SerializeField] private Vector2 swordHitboxSize = new Vector2(2.2f, 1.6f);
        [SerializeField] private Vector2 swordHitboxOffset = new Vector2(1.2f, 0.5f);

        [Header("Special Ability Settings")]
        [Tooltip("Number of successful sword combo sequences required to trigger the Special Ability (default 3).")]
        [SerializeField] private int swordAttacksToTriggerSpecial = 3;
        [Tooltip("Current counter tracking completed sword attacks.")]
        [SerializeField] private int currentSwordAttackCount = 0;
        [SerializeField] private float specialAbilityWindup = 0.8f;
        [SerializeField] private float specialAbilityDuration = 1.2f;
        [SerializeField] private float specialAbilityDamage = 60f;

        [Header("Phase 2: Empowered Sword & Skill-Drain Settings")]
        [Tooltip("True when the sword is empowered with skill-draining energy.")]
        [SerializeField] private bool isSwordEmpowered = false;
        [Tooltip("Number of empowered skill-drain strikes granted after Special Ability in Phase 2.")]
        [SerializeField] private int maxEmpoweredStrikes = 3;
        [Tooltip("Remaining empowered strikes before sword returns to normal state.")]
        [SerializeField] private int empoweredStrikesRemaining = 0;
        [Tooltip("Bonus damage dealt by each empowered strike in Phase 2.")]
        [SerializeField] private float empoweredBonusDamage = 15f;
        [Tooltip("Duration in seconds that the player's skill is drained / disabled.")]
        [SerializeField] private float skillDrainDuration = 4.0f;

        [Header("Phase Transition Settings")]
        [Tooltip("Duration of the invulnerable Phase 2 roar / transition sequence.")]
        [SerializeField] private float phaseTransitionDuration = 1.6f;

        [Header("Movement Options")]
        [Tooltip("If true, treats character as a 2D Platformer (moves along X axis, keeps gravity intact). If false, moves freely in 2D (Top-Down).")]
        [SerializeField] private bool isPlatformer2D = true;

        [Header("Animation Settings")]
        [SerializeField] private Animator animator;

        // References & Internal State
        private Rigidbody2D rb;
        private SpriteRenderer spriteRenderer;
        private Coroutine activeActionRoutine = null;
        private float attackCooldownTimer = 0f;
        private bool hasEnteredPhase2 = false;

        // Animation Hashes & Parameters
        private static readonly int AnimIdle = Animator.StringToHash("Idle");
        private static readonly int AnimWalk = Animator.StringToHash("Walk");
        private static readonly int AnimRun = Animator.StringToHash("Run");
        private static readonly int AnimNormalAttack = Animator.StringToHash("NormalAttack");
        private static readonly int AnimSwordRaise = Animator.StringToHash("SwordRaise");
        private static readonly int AnimSwordLower = Animator.StringToHash("SwordLower");
        private static readonly int AnimNock = Animator.StringToHash("Nock");

        private static readonly int ParamIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int ParamIsRunning = Animator.StringToHash("IsRunning");

        private int currentAnimHash = 0;

        // Public Properties
        public BossPhase CurrentPhase => currentPhase;
        public BossState CurrentState => currentState;
        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public bool IsSwordEmpowered => isSwordEmpowered;
        public int CurrentSwordAttackCount => currentSwordAttackCount;
        public int EmpoweredStrikesRemaining => empoweredStrikesRemaining;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            spriteRenderer = GetComponent<SpriteRenderer>();

            if (animator == null)
            {
                animator = GetComponent<Animator>();
                if (animator == null)
                {
                    animator = GetComponentInChildren<Animator>();
                }
            }

            if (targetLayers == 0)
            {
                targetLayers = LayerMask.GetMask("Default", "Player");
                if (targetLayers == 0)
                {
                    targetLayers = ~0;
                }
            }
        }

        private void Start()
        {
            currentHealth = maxHealth;

            // Auto-locate player if not assigned in Inspector
            if (playerTransform == null)
            {
                playerTransform = GetPlayerTarget();
            }
        }

        private void Update()
        {
            if (currentState == BossState.KnockedDown || currentState == BossState.PhaseTransition)
                return;

            // Update Cooldown Timer
            if (attackCooldownTimer > 0f)
                attackCooldownTimer -= Time.deltaTime;  

            // State Machine Tick
            switch (currentState)
            {
                case BossState.Idle:
                    HandleIdle();
                    break;

                case BossState.Chase:
                    HandleChase();
                    break;

                case BossState.EngageSequence:
                case BossState.SpecialAbility:
                    // Combat execution is controlled by active Coroutines
                    break;
            }
        }

        #region Player Target Helper
        private Transform GetPlayerTarget()
        {
            if (playerTransform != null && playerTransform.gameObject.activeInHierarchy)
            {
                return playerTransform;
            }

            Transform dynamicTarget = HollowHost.Host.HostController.GetCurrentPlayerTarget();
            if (dynamicTarget != null)
            {
                playerTransform = dynamicTarget;
                return playerTransform;
            }

            GameObject playerObj = GameObject.FindGameObjectWithTag(playerTag);
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
                return playerTransform;
            }

            return null;
        }
        #endregion

        #region Idle Logic
        private void HandleIdle()
        {
            StopMovement();
            PlayAnimation(AnimIdle);

            Transform target = GetPlayerTarget();
            if (target == null)
                return;

            float distToPlayer = GetDistance(transform.position, target.position);
            if (distToPlayer <= detectionRange)
            {
                TransitionToState(BossState.Chase);
            }
        }
        #endregion

        #region Chase Logic
        private void HandleChase()
        {
            Transform target = GetPlayerTarget();
            if (target == null)
            {
                TransitionToState(BossState.Idle);
                return;
            }

            float distToPlayer = GetDistance(transform.position, target.position);

            // Lost player / outside arena bounds -> Return to Idle
            if (distToPlayer > detectionRange)
            {
                TransitionToState(BossState.Idle);
                return;
            }

            // Engage condition: Distance < 4 units and attack cooldown has elapsed
            if (distToPlayer < engageDistanceThreshold && attackCooldownTimer <= 0f)
            {
                TransitionToState(BossState.EngageSequence);
                return;
            }

            // Continue chasing player
            MoveTowardsTarget(target.position, chaseSpeed);
            PlayAnimation(AnimRun);
        }
        #endregion

        #region Engage Sequence (Forward Rush -> 2-Hit Sword Combo -> Backstep)
        /// <summary>
        /// Executes the complete engagement loop:
        /// 1. Forward Rush towards player to close the gap
        /// 2. 2 Consecutive Sword Strikes (Hit 1 -> Pause -> Hit 2)
        /// 3. In Phase 2, if empowered, hits also drain player skill and decrement empowered count
        /// 4. Backstep / Disengage away from player to create space
        /// 5. Checks counter: If 3 successful attacks reached -> triggers Special Ability
        /// </summary>
        private IEnumerator EngageSequenceRoutine()
        {
            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // --- STEP 1: FORWARD RUSH ---
            // // TODO: Trigger Forward Rush / Sprint Animation & Trail VFX here
            float rushTimer = 0f;
            Vector2 rushDirection = playerTransform != null ? GetHorizontalDirection(playerTransform.position) : (Vector2)transform.right;

            while (rushTimer < rushDuration)
            {
                rushTimer += Time.deltaTime;
                SetMovementVelocity(rushDirection * rushSpeed);
                yield return null;
            }

            StopMovement();

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // --- STEP 2: SWORD STRIKE 1 ---
            PlayAnimation(AnimNormalAttack, true);
            // // TODO: Play Sword Swing SFX
            yield return new WaitForSeconds(slash1Windup);

            ExecuteSwordHit(slash1Damage);

            // Brief pause between combo hits
            yield return new WaitForSeconds(comboInterval);

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // --- STEP 3: SWORD STRIKE 2 ---
            // // TODO: Trigger Sword Slash 2 Animation here
            // // TODO: Play Sword Heavy Slash SFX
            yield return new WaitForSeconds(slash2Windup);

            ExecuteSwordHit(slash2Damage);

            yield return new WaitForSeconds(comboRecoveryTime);

            // --- STEP 4: BACKSTEP / DISENGAGE ---
            // // TODO: Trigger Backstep / Dodge Animation & Shadow Trail VFX here
            float backstepTimer = 0f;
            Vector2 backstepDirection = playerTransform != null ? -GetHorizontalDirection(playerTransform.position) : -(Vector2)transform.right;

            while (backstepTimer < backstepDuration)
            {
                backstepTimer += Time.deltaTime;
                SetMovementVelocity(backstepDirection * backstepSpeed);
                yield return null;
            }

            StopMovement();

            // --- STEP 5: COUNTER CHECK & SPECIAL ABILITY TRIGGER ---
            currentSwordAttackCount++;

            // If 3 sword attack sequences completed -> Trigger Special Ability
            if (currentSwordAttackCount >= swordAttacksToTriggerSpecial)
            {
                currentSwordAttackCount = 0;
                activeActionRoutine = null;
                TransitionToState(BossState.SpecialAbility);
                yield break;
            }

            // Cooldown before next sequence
            attackCooldownTimer = attackSequenceCooldown;
            activeActionRoutine = null;
            TransitionToState(BossState.Chase);
        }

        private void ExecuteSwordHit(float baseDamage)
        {
            float totalDamage = baseDamage;
            if (isSwordEmpowered)
            {
                totalDamage += empoweredBonusDamage;
            }

            Vector2 hitboxCenter = GetSwordHitboxCenter();
            Collider2D[] hits = Physics2D.OverlapBoxAll(hitboxCenter, swordHitboxSize, 0f, targetLayers);

            bool hitPlayer = false;

            foreach (Collider2D hit in hits)
            {
                bool isPlayer = hit.CompareTag(playerTag) || (hit.transform.root != null && hit.transform.root.CompareTag(playerTag));
                if (isPlayer)
                {
                    hitPlayer = true;

                    // Apply Damage (via SendMessageUpwards to reach root / host component)
                    hit.SendMessageUpwards("TakeDamage", totalDamage, SendMessageOptions.DontRequireReceiver);

                    // If sword is empowered in Phase 2, drain/steal player skill
                    if (isSwordEmpowered)
                    {
                        DrainPlayerSkill(hit.transform);
                    }

                    // Trigger combat juice effects
                    if (CombatEffects.Instance != null)
                    {
                        CombatEffects.Instance.TriggerHitStop(isSwordEmpowered ? 0.08f : 0.05f);
                        CombatEffects.Instance.SpawnImpactSparks(hitboxCenter, isSwordEmpowered ? 10 : 6);
                    }

                    // // TODO: Trigger Sword Impact VFX & SFX
                    Debug.Log($"[BossAI] Sword hit player for {totalDamage} damage! Empowered: {isSwordEmpowered}");
                }
            }

            // Consume an empowered strike if active and landed
            if (isSwordEmpowered && hitPlayer)
            {
                empoweredStrikesRemaining--;
                Debug.Log($"[BossAI] Empowered strikes remaining: {empoweredStrikesRemaining}");

                if (empoweredStrikesRemaining <= 0)
                {
                    DeactivateEmpoweredState();
                }
            }
        }
        #endregion

        #region Special Ability Logic
        /// <summary>
        /// Triggered every 3 successful sword attack cycles.
        /// In Phase 1: High-impact AOE or ultimate strike.
        /// In Phase 2: Unleashes the special ability, then ignites the sword into Empowered State (Skill-Drain mode) for 3 strikes.
        /// </summary>
        private IEnumerator SpecialAbilityRoutine()
        {
            StopMovement();

            if (playerTransform != null)
            {
                FaceTarget(playerTransform.position);
            }

            // 1. Windup & Telegraph: SwordRaise Animation
            PlayAnimation(AnimSwordRaise, true);
            // // TODO: Play Special Ability Charge SFX & Warning VFX
            yield return new WaitForSeconds(specialAbilityWindup);

            // 2. Execution of Special Ability
            // // TODO: Implement Special Ability VFX & Hitbox
            ExecuteSpecialAbilityAttack();

            if (currentPhase == BossPhase.Phase2)
            {
                ActivateEmpoweredState();
            }

            // 3. SwordLower Animation & Return to baseline state
            PlayAnimation(AnimSwordLower, true);
            yield return new WaitForSeconds(specialAbilityDuration);

            // Finish and return to Chase
            attackCooldownTimer = attackSequenceCooldown;
            activeActionRoutine = null;
            TransitionToState(BossState.Chase);
        }

        private void ExecuteSpecialAbilityAttack()
        {
            // // TODO: Implement Special Ability VFX & Hitbox
            // Placeholder: Applies radial special damage to player if within range
            if (playerTransform != null)
            {
                float dist = GetDistance(transform.position, playerTransform.position);
                if (dist <= 5.5f)
                {
                    playerTransform.SendMessage("TakeDamage", specialAbilityDamage, SendMessageOptions.DontRequireReceiver);
                    if (CombatEffects.Instance != null)
                    {
                        CombatEffects.Instance.TriggerHitStop(0.1f);
                        CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up, 12);
                    }
                    Debug.Log($"[BossAI] Special Ability hit player for {specialAbilityDamage} damage!");
                }
            }

            // // TODO: Trigger Screenshake & Ground Rupture VFX
        }
        #endregion

        #region Phase 2 & Skill-Drain Mechanics
        /// <summary>
        /// Activates the Empowered State for the boss's sword in Phase 2.
        /// Grants up to 3 skill-draining strikes.
        /// </summary>
        public void ActivateEmpoweredState()
        {
            isSwordEmpowered = true;
            empoweredStrikesRemaining = maxEmpoweredStrikes;

            // // TODO: Trigger Empowered Sword Ignition VFX (flames / dark aura) & SFX here
            Debug.Log("[BossAI] Sword enters EMPOWERED state! (Skill-Drain active for 3 strikes)");
        }

        /// <summary>
        /// Deactivates the Empowered State and returns sword to normal.
        /// </summary>
        public void DeactivateEmpoweredState()
        {
            isSwordEmpowered = false;
            empoweredStrikesRemaining = 0;

            // // TODO: Disable Empowered Sword VFX (flames extinguish) here
            Debug.Log("[BossAI] Empowered state expired. Sword returns to normal.");
        }

        /// <summary>
        /// Modular logic to drain / steal / disable the player's skill or abilities.
        /// </summary>
        private void DrainPlayerSkill(Transform target)
        {
            // 1. Check for ISkillDrainable interface on target or parent
            ISkillDrainable drainable = target.GetComponent<ISkillDrainable>() ?? target.GetComponentInParent<ISkillDrainable>();
            if (drainable != null)
            {
                drainable.DrainSkill(skillDrainDuration);
            }
            else
            {
                // Fallback message for loose coupling with player components
                target.SendMessageUpwards("DrainSkill", skillDrainDuration, SendMessageOptions.DontRequireReceiver);
            }

            // // TODO: Trigger Skill Drain Visual Effect (soul particles streaming from player to boss)
            // // TODO: Play Skill Drain Audio Cue / Stolen Skill SFX
            // // TODO: Trigger UI Prompt / Icon on HUD showing sealed ability
            Debug.Log($"[BossAI] Skill Drain applied to {target.name} for {skillDrainDuration} seconds!");
        }
        #endregion

        #region Phase Transition & Health Management
        /// <summary>
        /// Called when the boss takes damage. Handles health reduction, damage flashes,
        /// and transitions into Phase 2 when crossing 50% health.
        /// </summary>
        public void TakeDamage(float damage)
        {
            if (isInvulnerable || currentState == BossState.KnockedDown)
                return;

            currentHealth -= damage;
            if (currentHealth < 0f) currentHealth = 0f;

            Debug.Log($"[BossAI] Took {damage} damage! Remaining Health: {currentHealth}/{maxHealth} ({(currentHealth / maxHealth) * 100f:F1}%)");

            // Damage flash and sparks
            if (spriteRenderer != null && CombatEffects.Instance != null)
            {
                CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, Color.white, 0.08f);
            }
            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.2f, 8);
            }

            // Phase 2 Transition Check (Health <= 50%)
            if (!hasEnteredPhase2 && (currentHealth / maxHealth) <= phase2HealthThreshold)
            {
                if (currentHealth < 1f) currentHealth = 1f;
                TriggerPhase2Transition();
                return;
            }

            // Death / Knockdown Check
            if (currentHealth <= 0f)
            {
                KnockDown();
            }
        }

        private void TriggerPhase2Transition()
        {
            hasEnteredPhase2 = true;
            currentPhase = BossPhase.Phase2;

            Debug.Log("[BossAI] >>> ENTERING PHASE 2! <<<");
            TransitionToState(BossState.PhaseTransition);
        }

        private IEnumerator PhaseTransitionRoutine()
        {
            isInvulnerable = true;
            StopMovement();

            // // TODO: Trigger Phase 2 Roar / Power Surge Animation here
            // // TODO: Trigger Strong Camera Shake & Arena Shockwave VFX
            // // TODO: Play Phase 2 Theme Music Shift / Roar SFX

            yield return new WaitForSeconds(phaseTransitionDuration);

            isInvulnerable = false;
            activeActionRoutine = null;

            // Immediately resume combat in Phase 2
            TransitionToState(BossState.Chase);
        }

        /// <summary>
        /// Can be called externally or on health depletion, preparing boss for defeat or Soul Possession.
        /// </summary>
        public void KnockDown()
        {
            TransitionToState(BossState.KnockedDown);
        }
        #endregion

        #region State Machine Helpers
        private void TransitionToState(BossState newState)
        {
            if (currentState == newState)
                return;

            // Exit previous state coroutine if active
            if (activeActionRoutine != null)
            {
                StopCoroutine(activeActionRoutine);
                activeActionRoutine = null;
            }

            // Ensure invulnerability is cleared if exiting Phase Transition
            if (currentState == BossState.PhaseTransition)
            {
                isInvulnerable = false;
            }

            currentState = newState;

            // Enter new state
            switch (currentState)
            {
                case BossState.Idle:
                    StopMovement();
                    PlayAnimation(AnimIdle);
                    break;

                case BossState.Chase:
                    PlayAnimation(AnimRun);
                    break;

                case BossState.EngageSequence:
                    activeActionRoutine = StartCoroutine(EngageSequenceRoutine());
                    break;

                case BossState.SpecialAbility:
                    activeActionRoutine = StartCoroutine(SpecialAbilityRoutine());
                    break;

                case BossState.PhaseTransition:
                    activeActionRoutine = StartCoroutine(PhaseTransitionRoutine());
                    break;

                case BossState.KnockedDown:
                    StopMovement();
                    PlayAnimation(AnimNock, true);
                    break;
            }
        }
        #endregion

        #region Animation Control
        public void PlayAnimation(int animHash, bool force = false)
        {
            if (animator == null) return;
            if (!force && currentAnimHash == animHash) return;
            currentAnimHash = animHash;

            if (animHash == AnimRun)
            {
                animator.SetBool(ParamIsRunning, true);
                animator.SetBool(ParamIsWalking, false);
            }
            else if (animHash == AnimWalk)
            {
                animator.SetBool(ParamIsWalking, true);
                animator.SetBool(ParamIsRunning, false);
            }
            else
            {
                animator.SetBool(ParamIsRunning, false);
                animator.SetBool(ParamIsWalking, false);
            }

            animator.Play(animHash, 0, 0f);
        }
        #endregion

        #region Movement & Physics
        private void MoveTowardsTarget(Vector2 targetPos, float speed)
        {
            FaceTarget(targetPos);

            if (isPlatformer2D)
            {
                float directionX = Mathf.Sign(targetPos.x - transform.position.x);
                SetMovementVelocity(new Vector2(directionX * speed, GetCurrentVerticalVelocity()));
            }
            else
            {
                Vector2 direction = (targetPos - (Vector2)transform.position).normalized;
                SetMovementVelocity(direction * speed);
            }
        }

        private void StopMovement()
        {
            if (isPlatformer2D)
            {
                SetMovementVelocity(new Vector2(0f, GetCurrentVerticalVelocity()));
            }
            else
            {
                SetMovementVelocity(Vector2.zero);
            }
        }

        private void SetMovementVelocity(Vector2 velocity)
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

        private Vector2 GetHorizontalDirection(Vector2 targetPosition)
        {
            float directionX = Mathf.Sign(targetPosition.x - transform.position.x);
            return new Vector2(directionX, 0f);
        }

        private float GetDistance(Vector2 a, Vector2 b)
        {
            return Vector2.Distance(a, b);
        }

        private Vector2 GetSwordHitboxCenter()
        {
            float facingDirection = Mathf.Sign(transform.localScale.x);
            return (Vector2)transform.position + new Vector2(swordHitboxOffset.x * facingDirection, swordHitboxOffset.y);
        }
        #endregion

        #region Editor Visualization (Gizmos)
        private void OnDrawGizmosSelected()
        {
            // 1. Detection Range (Yellow)
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRange);

            // 2. Engage Distance Threshold (< 4 units) (Cyan)
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, engageDistanceThreshold);

            // 3. Sword Hitbox (Red / Magenta if Empowered)
            Gizmos.color = isSwordEmpowered ? new Color(0.8f, 0.2f, 1f, 0.6f) : new Color(1f, 0f, 0f, 0.5f);
            Vector2 hitboxCenter = GetSwordHitboxCenter();
            Gizmos.DrawWireCube(hitboxCenter, swordHitboxSize);

            // 4. Backstep Direction Visualizer (Magenta Line)
            float facingDirection = Mathf.Sign(transform.localScale.x);
            Vector3 backstepTarget = transform.position - new Vector3(facingDirection * (backstepSpeed * backstepDuration), 0f, 0f);
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(transform.position, backstepTarget);
            Gizmos.DrawWireSphere(backstepTarget, 0.2f);
        }
        #endregion
    }
}

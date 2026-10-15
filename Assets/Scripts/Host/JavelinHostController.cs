using System.Collections;
using UnityEngine;
using HollowHost.AI;
using HollowHost.CameraSystem;
using HollowHost.Combat;
using HollowHost.Soul;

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
        [SerializeField] private Vector3 spearSpawnOffset = new Vector3(0.95f, 0.95f, 0f);

        [Header("Spear Attack Settings")]
        [SerializeField] private float thrustDamage = 38f;
        [SerializeField] private Vector2 thrustHitboxOffset = new Vector2(1.35f, 1.15f);
        [SerializeField] private Vector2 thrustHitboxSize = new Vector2(1.90f, 1.10f);

        [SerializeField] private float throwDamage = 42f;
        [SerializeField] private float throwSpearSpeed = 12f;
        private int spearThrowCycle = 0;

        // Javelin Animation State Hashes
        private static readonly int AnimJavelinIdle = Animator.StringToHash("Idle");
        private static readonly int AnimJavelinWalk = Animator.StringToHash("Walk");
        private static readonly int AnimJavelinAttack = Animator.StringToHash("Attack");
        private static readonly int AnimJavelinDash = Animator.StringToHash("Dash");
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

        protected override void Awake()
        {
            // Configure Javelin Host Identity & Agile Stats (Normalized to Ran size)
            hostName = "Javelin (The Pierce)";
            allowJump = false;
            allowDash = true;
            moveSpeed = 3.2f;
            groundAcceleration = 20f;
            groundDeceleration = 24f;
            airMoveSpeed = 3.1f;
            airAcceleration = 18f;
            jumpForce = 12.0f;
            playerGravityScale = 2.0f;
            dashSpeed = 14.0f;
            dashDuration = 0.96f;
            promptYOffset = 2.15f;
            runeScale = new Vector3(1.5f, 0.5f, 1f);
            spearSpawnOffset = new Vector3(0.85f, 1.25f, 0f);
            thrustHitboxOffset = new Vector2(1.15f, 1.20f);
            thrustHitboxSize = new Vector2(1.80f, 1.00f);
            throwSpearSpeed = 28.0f;

            if (chimeAI == null)
            {
                chimeAI = GetComponent<ChimeAI>();
            }

            Collider2D col = GetComponent<Collider2D>();
            if (col != null)
            {
                CharacterCollisionManager.RegisterCharacter(gameObject);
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

            base.Awake();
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
        /// کاراکتر ژاولین فاقد قابلیت پرش است.
        /// </summary>
        protected override IEnumerator PlayerJumpRoutine()
        {
            isJumping = false;
            jumpBufferCounter = 0f;
            coyoteTimeCounter = 0f;
            yield break;
        }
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
            currentActionRoutine = StartCoroutine(JavelinSpearThrowRoutine());
        }

        /// <summary>
        /// اتک سبک نیزه (Spear Thrust - کلیک چپ):
        /// - خیزش و گام رو به جلو کاملاً هماهنگ با انیمیشن پا
        /// - شلیک چاقوی پرسرعت از آستین دقیقاً در فریم ۱۳ (یک فریم قبل از صاف شدن کامل دست)
        /// </summary>
        private IEnumerator JavelinMeleeThrustRoutine()
        {
            isAttacking = true;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            if (animator != null)
            {
                animator.SetBool(ParamIsWalking, false);
                animator.SetInteger(ParamState, 2);
                animator.Play(AnimJavelinAttack, 0, 0f);
            }

            // فاز ۱: آماده‌سازی و بردن دست به پشت شانه (فریم ۰ تا ۸: ۰.۳۰ ثانیه)
            yield return new WaitForSeconds(0.30f);

            // فاز ۲: گام رو به جلو همگام با انیمیشن پا تا فریم ۱۳ (۰.۲۰ ثانیه)
            float stepElapsed = 0f;
            float stepDuration = 0.20f;
            while (stepElapsed < stepDuration)
            {
                stepElapsed += Time.deltaTime;
                rb.linearVelocity = new Vector2(facingDirection * 1.9f, rb.linearVelocity.y);
                yield return null;
            }
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // فاز ۳: دقیقاً در فریم ۱۳ (ثانیه ۰.۵۰) - یک فریم قبل از صاف شدن کامل دست
            DealAttackDamage(thrustDamage, thrustHitboxOffset, thrustHitboxSize, "JAVELIN MELEE THRUST");

            // پرتاب چاقوی پرسرعت (Spear Type B) از آستین
            EnsureSpearPrefabs();
            GameObject thrustSpear = spearPrefabTypeB != null ? spearPrefabTypeB : spearPrefabTypeA;
            if (thrustSpear != null)
            {
                SpawnSingleSpear(thrustSpear, 0f);
            }

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnDustPuff(transform.position, 0.8f);
            }

            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(0.06f, 0.04f);
            }

            // فاز ۴: تکمیل پوز ضربه و بازگشت نرم به حالت آیدل (۰.۴۰ ثانیه)
            yield return new WaitForSeconds(0.40f);

            // فاز ۵: ریکاوری نهایی (۰.۲۰ ثانیه)
            yield return new WaitForSeconds(0.20f);

            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (animator != null)
            {
                animator.SetInteger(ParamState, 0);
                animator.Play(AnimJavelinIdle, 0, 0f);
            }
            isAttacking = false;
        }

        /// <summary>
        /// پرتاب چاقوی سنگین سرخ از آستین دست (Spear Throw - کلیک راست):
        /// - خیزش هماهنگ با انیمیشن پا
        /// - پرتاب چاقوی باریک، پرسرعت و سرخ دقیقاً در فریم ۱۳ (یک فریم قبل از صاف شدن کامل دست)
        /// - هاله و افکت برشی تیز (SwordSlashVFX) در لحظه رها شدن چاقو از آستین
        /// </summary>
        private IEnumerator JavelinSpearThrowRoutine()
        {
            isAttacking = true;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            if (animator != null)
            {
                animator.SetBool(ParamIsWalking, false);
                animator.SetInteger(ParamState, 2);
                animator.Play(AnimJavelinAttack, 0, 0f);
            }

            // فاز ۱: آماده‌سازی و چرخش دست به پشت شانه (۰.۳۰ ثانیه)
            yield return new WaitForSeconds(0.30f);

            // فاز ۲: گام کوتاه رو به جلو همگام با انیمیشن پا تا فریم ۱۳ (۰.۲۰ ثانیه)
            float stepElapsed = 0f;
            float stepDuration = 0.20f;
            while (stepElapsed < stepDuration)
            {
                stepElapsed += Time.deltaTime;
                rb.linearVelocity = new Vector2(facingDirection * 1.8f, rb.linearVelocity.y);
                yield return null;
            }
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // فاز ۳: دقیقاً در فریم ۱۳ (ثانیه ۰.۵۰) - یک فریم قبل از صاف شدن کامل دست: پرتاب برق‌آسای چاقو/تیغه از آستین
            EnsureSpearPrefabs();
            spearThrowCycle++;
            // تناوب پرتاب: پرتاب‌های زوج تیغه انفجاری بمبی هستند
            bool isBombSpear = (spearThrowCycle % 2 == 0);
            GameObject spearToThrow = isBombSpear ? (spearPrefabTypeB != null ? spearPrefabTypeB : spearPrefabTypeA) : (spearPrefabTypeA != null ? spearPrefabTypeA : spearPrefabTypeB);
            SpawnSingleSpear(spearToThrow, 0f, isBombSpear);

            // افکت اسلش تیز و هاله چاقو در لحظه پرتاب از آستین دست
            Vector3 vfxPos = transform.position + new Vector3(facingDirection * 1.15f, 1.25f, 0f);
            SwordSlashVFX.Spawn(SwordSlashType.Heavy, vfxPos, facingDirection, isBombSpear ? 1.15f : 0.85f, 31);

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnDustPuff(transform.position, isBombSpear ? 1.4f : 1.0f);
            }

            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(isBombSpear ? 0.14f : 0.09f, isBombSpear ? 0.09f : 0.06f);
            }

            // لگد تیز و مقطعی رو به عقب پرتاب چاقو
            rb.linearVelocity = new Vector2(-facingDirection * 1.2f, rb.linearVelocity.y);
            yield return new WaitForSeconds(0.10f);
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // فاز ۴: تکمیل کشش دست (فریم ۱۴) و ریکاوری به آیدل (۰.۴۵ ثانیه)
            yield return new WaitForSeconds(0.45f);

            if (animator != null)
            {
                animator.SetInteger(ParamState, 0);
                animator.Play(AnimJavelinIdle, 0, 0f);
            }
            isAttacking = false;
        }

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
                proj.Initialize(new Vector2(facingDirection, 0f), throwSpearSpeed, throwDamage, "Enemy", myCol, attackTargetLayers);
                if (isBombSpear)
                {
                    proj.SetExplosive(true, throwDamage * 1.5f, 2.8f);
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

            Debug.Log($"[{hostName}] Took {damage} damage!");
            if (spriteRenderer != null)
            {
                CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, new Color(1f, 0.35f, 0.35f, 1f), 0.08f);
            }
            CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.2f, 6);
        }
        #endregion

        #region Possession Transition Handlers
        public override void OnPossessedByPlayer()
        {
            isPossessed = true;
            isKnockedDown = false;
            allowJump = false;
            isJumping = false;
            isDashing = false;
            isAttacking = false;
            SetHighlight(false);
            gameObject.tag = "Player";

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
            if (spriteRenderer != null) spriteRenderer.sortingOrder = 5;
            CharacterCollisionManager.RefreshIgnoreFor(gameObject);

            if (chimeAI != null)
            {
                chimeAI.KnockDown();
            }

            StartCoroutine(JavelinKnockedDownCollapseRoutine());
            Debug.Log($"[JavelinHostController] Player ejected. Javelin collapsing into knocked down state.");
        }

        private IEnumerator JavelinKnockedDownCollapseRoutine()
        {
            isKnockedDown = true;
            if (spriteRenderer != null) spriteRenderer.sortingOrder = 5;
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
        }

        public override void SetKnockedDown(bool knocked)
        {
            isKnockedDown = knocked;
            if (isKnockedDown)
            {
                gameObject.tag = "Untagged";
                if (spriteRenderer != null) spriteRenderer.sortingOrder = 5;
                if (chimeAI != null)
                {
                    chimeAI.KnockDown();
                }
                SetKnockedDownRestVisual();

                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = playerGravityScale;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
                CharacterCollisionManager.RefreshIgnoreFor(gameObject);
            }
        }

        protected override void SetKnockedDownRestVisual()
        {
            if (spriteRenderer != null) spriteRenderer.sortingOrder = 5;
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
        private void OnDrawGizmosSelected()
        {
            // Ground Check Wire Sphere
            Gizmos.color = Color.green;
            Vector2 checkPos = groundCheckPoint != null ? (Vector2)groundCheckPoint.position : (Vector2)transform.position + Vector2.up * 0.15f;
            Gizmos.DrawWireSphere(checkPos, groundCheckRadius);

            // Melee Thrust Hitbox (Cyan)
            Gizmos.color = new Color(0.1f, 0.9f, 1f, 0.8f);
            Vector2 thrustCenter = (Vector2)transform.position + new Vector2(thrustHitboxOffset.x * facingDirection, thrustHitboxOffset.y);
            Gizmos.DrawWireCube(thrustCenter, thrustHitboxSize);

            // Spear Throw Spawn & Line (Yellow)
            Gizmos.color = Color.yellow;
            Vector3 spOrigin = transform.position + new Vector3(facingDirection * spearSpawnOffset.x, spearSpawnOffset.y, 0f);
            Gizmos.DrawWireSphere(spOrigin, 0.15f);
            Gizmos.DrawLine(spOrigin, spOrigin + new Vector3(facingDirection * 8f, 0f, 0f));
        }
        #endregion
    }
}

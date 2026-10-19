using System.Collections;
using UnityEngine;
using HollowHost.AI;
using HollowHost.CameraSystem;
using HollowHost.Combat;
using HollowHost.Soul;
using HollowHost.Audio;

namespace HollowHost.Host
{
    /// <summary>
    /// Specialized HostController for Giant (The Colossus).
    /// Features:
    /// - Heavy, weighted movement without jumping or dashing.
    /// - Reverse-knockdown StandUp upon possession, and knockdown collapse on ejection.
    /// - Horizontal Melee Smash (Light Attack / Left Click).
    /// - Dual-mode Hammer Slam (Heavy Attack / Right Click):
    ///     * Direct Enemy Hit: Deals high damage (85) and immediately reverses hammer swing (SlamAttack_Return) to quickly return to idle.
    ///     * Ground Slam: Shakes the earth and emits a red energy shockwave projectile traveling forward along the ground (35 damage).
    /// </summary>
    public class GiantHostController : HostController
    {
        [Header("Giant Combat Settings")]
        [SerializeField] private GiantAI giantAI;
        [SerializeField] private GameObject shockwavePrefab;

        [Header("کاستومایز شخصی هاست (Host Customization)")]
        [Tooltip("میزان دمیج ضربه مشت و چرخش افقی پتک با کلیک چپ")]
        [SerializeField] private float meleeSmashDamage = 50f;

        [Tooltip("میزان دمیج برخورد مستقیم و سنگین پتک به هدف در کوبش")]
        [SerializeField] private float slamDirectDamage = 75f;

        [Tooltip("میزان دمیج موج شوک زمینی حاصل از کوبیدن پتک به زمین")]
        [SerializeField] private float shockwaveDamage = 40f;

        [Tooltip("سرعت حرکت زمینی جاینت")]
        [SerializeField] private float giantMoveSpeed = 2.45f;

        [Tooltip("ضریب سرعت انیمیشن‌ها و اجرای ضربات پتک جاینت (1.2 یعنی حدود ۲۰٪ سریع‌تر و روان‌تر)")]
        [SerializeField] private float giantAttackSpeed = 1.22f;

        [Tooltip("درصد مقاومت غیرفعال جاینت در برابر دمیج دریافتی به عنوان تانک (۰.۲۰ یعنی ۲۰٪ دمیج کمتر)")]
        [Range(0f, 0.5f)]
        [SerializeField] private float damageResistancePercent = 0.20f;

        [Tooltip("مجوز اجرای ابیلیتی سنگین کوبش پتک به زمین با کلیک راست")]
        [SerializeField] private bool giantAllowHeavyAbility = true;

        [Tooltip("زمان خنک‌شدن و شارژ مجدد ابیلیتی کوبش پتک به زمین به ثانیه")]
        [SerializeField] private float giantHeavyAbilityCooldown = 4.8f;

        [Header("Ground Shockwave Settings (موج انرژی ساطع شونده)")]
        [SerializeField] private float groundSlamYOffset = 0.0f;

        // کولایدرها و هیت‌باکس‌ها مستقیماً از تنظیمات انمی (GiantAI) همگام‌سازی می‌شوند و در اینسپکتور هاست مخفی هستند
        [HideInInspector] [SerializeField] private Vector2 meleeHitboxOffset = new Vector2(1.70f, 1.45f);
        [HideInInspector] [SerializeField] private Vector2 meleeHitboxSize = new Vector2(3.30f, 2.40f);
        [HideInInspector] [SerializeField] private Vector2 slamDirectHitOffset = new Vector2(2.35f, 1.70f);
        [HideInInspector] [SerializeField] private Vector2 slamDirectHitSize = new Vector2(2.40f, 3.60f);

        public Vector2 MeleeHitboxOffset { get => meleeHitboxOffset; set => meleeHitboxOffset = value; }
        public Vector2 MeleeHitboxSize { get => meleeHitboxSize; set => meleeHitboxSize = value; }
        public Vector2 SlamDirectHitOffset { get => slamDirectHitOffset; set => slamDirectHitOffset = value; }
        public Vector2 SlamDirectHitSize { get => slamDirectHitSize; set => slamDirectHitSize = value; }
        public float MeleeSmashDamage { get => meleeSmashDamage; set => meleeSmashDamage = value; }
        public float SlamDirectDamage { get => slamDirectDamage; set => slamDirectDamage = value; }
        public float ShockwaveDamage { get => shockwaveDamage; set => shockwaveDamage = value; }

        // Giant Animation State Hashes
        private static readonly int AnimGiantIdle = Animator.StringToHash("Idle");
        private static readonly int AnimGiantWalk = Animator.StringToHash("Walk");
        private static readonly int AnimGiantMelee = Animator.StringToHash("MeleeSmash");
        private static readonly int AnimGiantSlam = Animator.StringToHash("SlamAttack");
        private static readonly int AnimGiantSlamReturn = Animator.StringToHash("SlamAttack_Return");
        private static readonly int AnimGiantKnockedDown = Animator.StringToHash("KnockedDown");
        private static readonly int AnimGiantKnockedDownRest = Animator.StringToHash("KnockedDown_Rest");
        private static readonly int AnimGiantStandUp = Animator.StringToHash("StandUp");

        // Animator Parameters
        private static readonly int ParamIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int ParamState = Animator.StringToHash("State");

        public override HostCharacterType CharacterType => HostCharacterType.Giant;

        protected override void SyncHitboxesFromEnemy()
        {
            if (giantAI == null) giantAI = GetComponent<GiantAI>();
            if (giantAI != null)
            {
                meleeHitboxOffset = giantAI.MeleeHitboxOffset;
                meleeHitboxSize = giantAI.MeleeHitboxSize;
            }
        }

        protected override void Awake()
        {
            // Configure Giant Host Identity & Stats
            hostName = "Giant (The Colossus)";
            allowJump = false;
            allowDash = false;
            moveSpeed = giantMoveSpeed;
            groundAcceleration = 13f;
            groundDeceleration = 17f;
            playerGravityScale = 2.4f;
            promptYOffset = 3.6f;
            runeScale = new Vector3(2.1f, 0.65f, 1f);

            allowHeavyAbility = giantAllowHeavyAbility;
            heavyAbilityCooldown = giantHeavyAbilityCooldown;

            if (giantAI == null)
            {
                giantAI = GetComponent<GiantAI>();
            }
            SyncHitboxesFromEnemy();

            Collider2D col = GetComponent<Collider2D>();
            if (col != null)
            {
                CharacterCollisionManager.RegisterCharacter(gameObject);
            }

            base.Awake();
            if (maxHealth <= 0f)
            {
                maxHealth = 400f;
            }
            if (!hasEverBeenPossessed && (currentHealth <= 0f || currentHealth > maxHealth))
            {
                currentHealth = maxHealth;
            }
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            allowHeavyAbility = giantAllowHeavyAbility;
            heavyAbilityCooldown = giantHeavyAbilityCooldown;
            SyncHitboxesFromEnemy();
            if (maxHealth <= 0f)
            {
                maxHealth = 400f;
            }
            if (!Application.isPlaying && !hasEverBeenPossessed)
            {
                currentHealth = maxHealth;
            }
        }

        #region Player Movement & Action Guards (حرکت نرم، وزین و قفل کامل ورودی‌ها در حین اتک)
        protected override void HandlePlayerMovement()
        {
            // در حین اتک، استندآپ یا دش، غول کاملاً ثابت می‌ماند و بازیکن نمی‌تواند انیمیشن را قطع کند
            if (isAttacking || isStandingUp || isDashing)
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                if (animator != null)
                {
                    animator.SetBool(ParamIsWalking, false);
                }
                return;
            }

            float inputX = GetHorizontalInput();

            // حرکت زمینی: شتاب و ترمز سنگین و ملموس غول
            float targetSpeedX = inputX * moveSpeed;
            float accelRate = Mathf.Abs(inputX) > 0.01f ? groundAcceleration : groundDeceleration;
            float currentX = Mathf.MoveTowards(rb.linearVelocity.x, targetSpeedX, accelRate * Time.deltaTime);
            rb.linearVelocity = new Vector2(currentX, rb.linearVelocity.y);

            // چرخش و انیمیشن راه رفتن سنگین
            if (Mathf.Abs(inputX) > 0.05f)
            {
                facingDirection = inputX > 0 ? 1 : -1;
                if (spriteRenderer != null)
                {
                    spriteRenderer.flipX = facingDirection < 0;
                }

                if (animator != null)
                {
                    animator.speed = 1.25f;
                    animator.SetBool(ParamIsWalking, true);
                    animator.SetInteger(ParamState, 1);
                    PlayAnimationIfNotPlaying(AnimGiantWalk);
                }
            }
            else
            {
                if (animator != null)
                {
                    animator.speed = 1.0f;
                    animator.SetBool(ParamIsWalking, false);
                    animator.SetInteger(ParamState, 0);
                    PlayAnimationIfNotPlaying(AnimGiantIdle);
                }
            }
        }

        protected override void HandlePlayerActions()
        {
            if (WasEjectPressed())
            {
                ejectBufferTimer = EjectBufferDuration;
            }

            // در حین ضربه زدن یا بلند شدن، هیچ اکشن دیگری (اتک مجدد و...) مجاز نیست تا انیمیشن کامل شود
            if (isAttacking || isStandingUp) return;
            base.HandlePlayerActions();
        }
        #endregion

        #region Attack Overrides (اتک‌های اختصاصی پتک غول)
        protected override void StartLightAttack()
        {
            currentActionRoutine = StartCoroutine(GiantMeleeSmashRoutine());
        }

        protected override void StartHeavyAttack()
        {
            if (!allowHeavyAbility)
            {
                // Heavy hammer slam ability is disabled by customization
                return;
            }
            currentActionRoutine = StartCoroutine(GiantSlamAttackRoutine());
        }

        /// <summary>
        /// اتک نزدیک برد پتک (Melee Smash - کلیک چپ):
        /// چرخش افقی پتک به بغل (۴۹ فریم کامل در ۳۰ فریم بر ثانیه = ۱.۶۳۳ ثانیه).
        /// </summary>
        private IEnumerator GiantMeleeSmashRoutine()
        {
            isAttacking = true;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // شروع انیمیشن چرخش افقی پتک
            if (animator != null)
            {
                animator.speed = giantAttackSpeed;
                animator.SetBool(ParamIsWalking, false);
                animator.SetInteger(ParamState, 3);
                animator.ResetTrigger(AnimGiantMelee);
                animator.Play(AnimGiantMelee, 0, 0f);
            }

            // فاز ۱: گام رو به جلو و آماده‌سازی تاب دادن پتک
            float effectiveWindup = 0.60f / giantAttackSpeed;
            float stepElapsed = 0f;
            while (stepElapsed < effectiveWindup)
            {
                stepElapsed += Time.deltaTime;
                if (stepElapsed < 0.22f)
                {
                    rb.linearVelocity = new Vector2(facingDirection * 1.5f, rb.linearVelocity.y);
                }
                else
                {
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                }
                yield return null;
            }
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // فاز ۲: لحظه اصابت ضربه افقی همراه با گرد و خاک ضربه و افکت هلالی عظیم چرخش پتک
            float scaleMul = Mathf.Abs(transform.localScale.x);
            CombatEffects.Instance.SpawnDustPuff(transform.position + new Vector3(facingDirection * (1.5f * scaleMul), 0f, 0f), 1.8f * scaleMul);
            GameAudioManager.PlayHammerLight(transform.position);
            SwordSlashVFX.Spawn(SwordSlashType.GiantSweep, transform.position + new Vector3(facingDirection * (1.80f * scaleMul), 1.45f * scaleMul, 0f), facingDirection, 1.75f * scaleMul);
            DealAttackDamage(meleeSmashDamage, meleeHitboxOffset * scaleMul, meleeHitboxSize * scaleMul, "GIANT MELEE SMASH");
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(0.10f, 0.07f);
            }

            // فاز ۳: دنبال کردن ضربه و پایان انیمیشن
            float effectiveRecovery = 1.033f / giantAttackSpeed;
            yield return new WaitForSeconds(effectiveRecovery);

            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (animator != null)
            {
                animator.speed = 1.0f;
                animator.ResetTrigger(AnimGiantMelee);
                animator.SetInteger(ParamState, 0);
                animator.Play(AnimGiantIdle, 0, 0f);
            }
            isAttacking = false;
        }

        /// <summary>
        /// اتک سنگین و دوربرد پتک (Hammer Slam - کلیک راست):
        /// غول پتک عظیم خود را بالا برده و به زمین می‌کوبد (۴۹ فریم کامل در ۲۵ فریم بر ثانیه = ۱.۹۶ ثانیه):
        /// ۱. اگر مستقیم به انمی برخورد کرد: دمیج سنگین (۸۵) + ریورس شدن سریع انیمیشن برای برگشت سریع به آیدل.
        /// ۲. اگر به زمین برخورد کرد: لرزش زمین + ساطع شدن موج انرژی سرخ (GiantShockwave) به جلو روی زمین.
        /// </summary>
        private IEnumerator GiantSlamAttackRoutine()
        {
            isAttacking = true;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            // شروع انیمیشن فرود پتک
            if (animator != null)
            {
                animator.speed = giantAttackSpeed;
                animator.SetBool(ParamIsWalking, false);
                animator.SetInteger(ParamState, 2);
                animator.ResetTrigger(AnimGiantSlam);
                animator.Play(AnimGiantSlam, 0, 0f);
            }

            // فاز ۱: بالا بردن پتک عظیم بالای سر تا لحظه فرود
            yield return new WaitForSeconds(0.70f / giantAttackSpeed);

            float scaleMul = Mathf.Abs(transform.localScale.x);
            // فرود پتک: غبار و خاک کوبش عظیم پتک بر زمین
            CombatEffects.Instance.SpawnDustPuff(transform.position + new Vector3(facingDirection * (1.8f * scaleMul), 0f, 0f), 2.5f * scaleMul);
            GameAudioManager.PlayHammerHeavy(transform.position);

            // فاز ۲: لحظه فرود پتک - بررسی دقیق اصابت به انمی (نه به زمین یا دیوار!)
            Vector2 hitCenter = (Vector2)transform.position + new Vector2(slamDirectHitOffset.x * facingDirection * scaleMul, slamDirectHitOffset.y * scaleMul);
            Collider2D[] directHits = Physics2D.OverlapBoxAll(hitCenter, slamDirectHitSize * scaleMul, 0f, attackTargetLayers);

            bool hitEnemyDirectly = false;
            foreach (var hit in directHits)
            {
                if (hit == null || hit.gameObject == gameObject || hit.isTrigger) continue;
                if (hit.transform.root == transform.root || hit.transform.IsChildOf(transform)) continue;

                string nameLower = hit.gameObject.name.ToLower();

                // زمین، پلتفرم و تایل‌مپ انمی محسوب نمی‌شوند
                if (hit.gameObject.tag == "Ground" || hit.gameObject.layer == LayerMask.NameToLayer("Ground") ||
                    nameLower.Contains("ground") || nameLower.Contains("square") || nameLower.Contains("tilemap") || nameLower.Contains("platform"))
                {
                    continue;
                }

                // خود بازیکن و روح هم انمی نیستند
                if (hit.gameObject.tag == "Player" || nameLower.Contains("soul"))
                {
                    continue;
                }

                // دشمن معتبر (کاراکترهای دیگر، انمی‌ها یا هاست‌های دیگر)
                bool isValidEnemy = hit.gameObject.tag == "Enemy" ||
                                    hit.GetComponent<NeedleAI>() != null ||
                                    hit.GetComponent<GiantAI>() != null ||
                                    hit.GetComponent<HollowHost.AI.ChimeAI>() != null ||
                                    hit.GetComponent<HostController>() != null;

                if (isValidEnemy)
                {
                    // Ignore knocked-down / surrendered characters (completely invulnerable, no damage, no red flash)
                    if (Combat.CharacterCollisionManager.IsKnockedDown(hit.gameObject))
                    {
                        continue;
                    }

                    hitEnemyDirectly = true;
                    hit.SendMessage("TakeDamage", slamDirectDamage, SendMessageOptions.DontRequireReceiver);
                    CombatEffects.Instance.SpawnImpactSparks(hit.bounds.center, 10);
                    CombatEffects.Instance.TriggerHitStop(0.10f);
                    Debug.Log($"[Giant Host] DIRECT HAMMER SLAM HIT ENEMY: {hit.name} for {slamDirectDamage} damage!");
                }
            }

            if (hitEnemyDirectly)
            {
                // حالت اول: اصابت مستقیم به دشمن
                if (CameraFollow.Instance != null)
                {
                    CameraFollow.Instance.DoShake(0.22f, 0.16f);
                }

                // ریورس کردن انیمیشن برای بازگشت سریع پتک به حالت آماده‌باش و آیدل
                animator.Play(AnimGiantSlamReturn, 0, 0f);
                yield return new WaitForSeconds(0.50f / giantAttackSpeed);

                if (animator != null)
                {
                    animator.speed = 1.0f;
                    animator.ResetTrigger(AnimGiantSlam);
                    animator.SetInteger(ParamState, 0);
                    animator.Play(AnimGiantIdle, 0, 0f);
                }
                isAttacking = false;
            }
            else
            {
                // حالت دوم: کوبیده شدن پتک به زمین (بدون اصابت مستقیم به انمی)
                if (CameraFollow.Instance != null)
                {
                    CameraFollow.Instance.DoShake(0.16f, 0.12f);
                }

                // تولید و ساطع شدن موج انرژی سرخ رو به جلو روی زمین
                SpawnShockwave();

                // غول ضربه زمین را تا انتهای ۴۹ فریم دنبال کرده و پتک را به آرامی از زمین برمی‌دارد
                yield return new WaitForSeconds(1.26f / giantAttackSpeed);

                if (animator != null)
                {
                    animator.speed = 1.0f;
                    animator.ResetTrigger(AnimGiantSlam);
                    animator.SetInteger(ParamState, 0);
                    animator.Play(AnimGiantIdle, 0, 0f);
                }
                isAttacking = false;
            }
        }

        private void SpawnShockwave()
        {
            float scaleMul = Mathf.Abs(transform.localScale.x);
            Vector3 offset = new Vector3(facingDirection * (1.8f * scaleMul), groundSlamYOffset, 0f);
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
                    swComp.Initialize(facingDirection, shockwaveDamage, attackTargetLayers, transform, offset);
                }
                Debug.Log($"[GiantHostController] Spawned GiantShockwave at {spawnPos} facing {facingDirection}!");
            }
            else
            {
                Debug.LogError("[GiantHostController] Failed to find GiantShockwave prefab!");
            }
        }

        public override void TakeDamage(float damage)
        {
            // Knocked-down characters are invulnerable - no damage, no red flash.
            // Also only handle damage here when currently possessed by player (GiantAI handles enemy damage).
            if (isKnockedDown || !isPossessed) return;

            // کاهش ۲۰ درصدی دمیج دریافتی غیرفعال به عنوان تانک
            float reducedDamage = damage * (1f - damageResistancePercent);

            currentHealth = Mathf.Max(0f, currentHealth - reducedDamage);
            SyncAIHealth();
            Debug.Log($"[{hostName}] Took {reducedDamage:F1} damage (Resisted {(damage - reducedDamage):F1})! Remaining HP: {currentHealth}/{maxHealth}");

            if (UI.PlayerHUD.Instance != null)
            {
                UI.PlayerHUD.Instance.OnHostDamaged(currentHealth, maxHealth);
            }

            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                CombatEffects.Instance.TriggerDamageFlash(spriteRenderer, new Color(1f, 0.12f, 0.12f, 1f), 0.22f);
            }
            CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.6f, 8);
            CombatEffects.Instance.TriggerHitStop(0.06f);
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(0.14f, 0.10f);
            }

            if (currentHealth <= 0f)
            {
                HandlePlayerHostDefeated();
            }
        }

        #endregion

        #region Possession Transition Handlers (بلند شدن برعکس ناک‌داون و خوابیدن هنگام خروج)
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

            // Check if this host is possessed for the first time or re-entering with saved health
            bool isFirstPossession = !hasEverBeenPossessed;
            if (isFirstPossession || currentHealth <= 0f)
            {
                if (inspectorConfiguredMaxHealth > 0f) maxHealth = inspectorConfiguredMaxHealth;
                else if (maxHealth <= 0f) maxHealth = 400f;
                currentHealth = maxHealth;
                hasEverBeenPossessed = true;
                isFirstPossession = true;
            }
            else
            {
                if (inspectorConfiguredMaxHealth > 0f) maxHealth = inspectorConfiguredMaxHealth;
                currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
            }

            if (UI.PlayerHUD.Instance != null)
            {
                UI.PlayerHUD.Instance.SetHost(hostName, currentHealth, maxHealth, isFirstPossession);
            }

            if (giantAI != null)
            {
                giantAI.enabled = false;
            }

            // Immediately destroy any enemy overhead health bar for Giant
            UI.EnemyHealthBar.DestroyOrHideBarFor(transform);

            if (animator != null)
            {
                animator.ResetTrigger(AnimGiantMelee);
                animator.ResetTrigger(AnimGiantSlam);
                animator.ResetTrigger(AnimGiantKnockedDown);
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

            StartCoroutine(GiantStandUpRoutine());
            Debug.Log($"[GiantHostController] Player possessed Giant! Playing reverse knockdown StandUp.");
        }

        public override void InitializePossessedInstant(float savedHp = -1f, float savedMaxHp = -1f)
        {
            base.InitializePossessedInstant(savedHp, savedMaxHp);
            allowJump = false;
            if (giantAI != null) giantAI.enabled = false;
            UI.EnemyHealthBar.DestroyOrHideBarFor(transform);
            if (animator != null)
            {
                animator.ResetTrigger(AnimGiantMelee);
                animator.ResetTrigger(AnimGiantSlam);
                animator.ResetTrigger(AnimGiantKnockedDown);
                animator.SetInteger(ParamState, 0);
                animator.SetBool(ParamIsWalking, false);
                animator.Play(AnimGiantIdle, 0, 0f);
            }
        }

        private IEnumerator GiantStandUpRoutine()
        {
            isStandingUp = true;
            rb.linearVelocity = Vector2.zero;

            // پخش انیمیشن معکوس ناک‌داون (Giant_StandUp: ۴۹ فریم معکوس کامل در ۳۰ فریم بر ثانیه = ۱.۶۳ ثانیه)
            if (animator != null)
            {
                animator.SetBool(ParamIsWalking, false);
                animator.SetInteger(ParamState, 0);
                animator.Play(AnimGiantStandUp, 0, 0f);
            }

            yield return new WaitForSeconds(1.63f);

            // غول کامل سرپا شد! ورود به حالت استراحت/تنفس آیدل
            if (animator != null)
            {
                animator.SetBool(ParamIsWalking, false);
                animator.SetInteger(ParamState, 0);
                animator.Play(AnimGiantIdle, 0, 0f);
            }
            isStandingUp = false;

            // دوربین آرام و نرم به فاصله استاندارد هاست دور می‌شود
            if (CameraFollow.Instance != null)
            {
                float targetZoom = PossessionManager.Instance != null ? PossessionManager.Instance.HostNormalZoom : 5.0f;
                CameraFollow.Instance.SetZoom(targetZoom, 1.5f);
            }

            Debug.Log($"[GiantHostController] Giant is now fully standing and ready for combat!");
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
            currentKnockdownOrder = GetNextKnockedDownSortingOrder();
            if (spriteRenderer != null) spriteRenderer.sortingOrder = currentKnockdownOrder;
            CharacterCollisionManager.RefreshIgnoreFor(gameObject);

            if (giantAI != null)
            {
                giantAI.StopAllCoroutines();
                giantAI.enabled = false;
                giantAI.KnockDownDirectRest();
            }

            StartCoroutine(GiantKnockedDownCollapseRoutine());
            Debug.Log($"[GiantHostController] Player ejected. Giant collapsing into knocked down state.");
        }

        private IEnumerator GiantKnockedDownCollapseRoutine()
        {
            isKnockedDown = true;
            if (spriteRenderer != null) spriteRenderer.sortingOrder = currentKnockdownOrder;
            AnimatorUpdateMode prevUpdateMode = animator != null ? animator.updateMode : AnimatorUpdateMode.Normal;
            if (animator != null)
            {
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.Play(AnimGiantKnockedDown, 0, 0f);
            }

            float duration = 1.75f;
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

            if (giantAI != null)
            {
                giantAI.StopAllCoroutines();
                giantAI.enabled = false;
            }
        }

        public override void SetKnockedDown(bool knocked)
        {
            isKnockedDown = knocked;
            if (isKnockedDown)
            {
                gameObject.tag = "Untagged";
                currentKnockdownOrder = GetNextKnockedDownSortingOrder();
                if (spriteRenderer != null) spriteRenderer.sortingOrder = currentKnockdownOrder;
                if (giantAI != null)
                {
                    giantAI.KnockDown();
                }
                else
                {
                    SetKnockedDownRestVisual();
                }

                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = playerGravityScale;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
                CharacterCollisionManager.RefreshIgnoreFor(gameObject);
            }
        }

        public override void SetHealthDirect(float hp, float maxHp = -1f)
        {
            if (maxHp > 0f)
            {
                maxHealth = maxHp;
            }
            else if (maxHealth <= 0f)
            {
                maxHealth = 400f;
            }

            currentHealth = Mathf.Clamp(hp, 0f, maxHealth);
        }

        public override void SyncHealthFromAI()
        {
            // عمداً خالی است: سلامت هاست غول (۴۰۰) مستقل از سلامت هوش مصنوعی دشمن است.
        }

        public override void SyncAIHealth()
        {
            // عمداً خالی است.
        }

        public override void ForceKnockDownInstant()
        {
            ForceKnockDownRestDirect();
        }

        public override void ForceKnockDownRestDirect()
        {
            StopAllCoroutines();
            isPossessed = false;
            isJumping = false;
            isDashing = false;
            isAttacking = false;
            isStandingUp = false;
            isKnockedDown = true;
            gameObject.tag = "Untagged";
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = playerGravityScale;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
            }
            currentKnockdownOrder = GetNextKnockedDownSortingOrder();
            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = currentKnockdownOrder;
                spriteRenderer.color = Color.white;
                if (CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }
            CharacterCollisionManager.RefreshIgnoreFor(gameObject);

            if (giantAI != null && giantAI.CurrentState != GiantState.KnockedDown)
            {
                giantAI.KnockDownDirectRest();
            }
            SetKnockedDownRestVisual();
            SetHighlight(false);
        }

        public override void ResetToAliveState(float hp, float maxHp)
        {
            StopAllCoroutines();
            isPossessed = false;
            isJumping = false;
            isDashing = false;
            isAttacking = false;
            isStandingUp = false;
            isKnockedDown = false;
            gameObject.tag = "Enemy";

            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = playerGravityScale;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 20;
                spriteRenderer.color = Color.white;
                if (CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.ResetFlash(spriteRenderer, Color.white);
                }
            }

            if (currentHealth <= 0f)
            {
                currentHealth = maxHealth;
            }
            SetHighlight(false);

            if (giantAI != null)
            {
                giantAI.ResetToAliveState(hp, maxHp);
            }
            else if (animator != null)
            {
                animator.Play(AnimGiantIdle, 0, 0f);
            }

            CharacterCollisionManager.RefreshIgnoreFor(gameObject);
        }

        public override void ForceKnockDownState()
        {
            ForceKnockDownRestDirect();
        }

        protected override void SetKnockedDownRestVisual()
        {
            if (spriteRenderer != null) spriteRenderer.sortingOrder = currentKnockdownOrder;
            if (animator != null)
            {
                animator.ResetTrigger("KnockDown");
                animator.Play(AnimGiantKnockedDownRest, 0, 1.0f);
                animator.Update(0f);
            }

#if UNITY_EDITOR
            // فریم خوابیده روی زمین: GiantDie_48
            var allSprites = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Giant/GiantNock.png");
            if (allSprites != null)
            {
                foreach (var obj in allSprites)
                {
                    if (obj is Sprite s && s.name == "GiantDie_48")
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
        protected override void OnDrawGizmosSelected()
        {
            // 1. Hurtbox (محدوده دریافت ضربه / کالبد فیزیکی غول)
            Collider2D bodyCol = GetComponent<Collider2D>();
            if (bodyCol != null)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.85f); // سبز فسفری
                Gizmos.DrawWireCube(bodyCol.bounds.center, bodyCol.bounds.size);
            }

            // 2. Horizontal Melee Smash Hitbox (Yellow) - ضربه مشت سبک غول
            Gizmos.color = Color.yellow;
            Vector2 meleeCenter = (Vector2)transform.position + new Vector2(meleeHitboxOffset.x * facingDirection, meleeHitboxOffset.y);
            Gizmos.DrawWireCube(meleeCenter, meleeHitboxSize);

            // 3. Direct Hammer Slam Hitbox (Red / Orange) - کوبش مستقیم پتک غول
            Gizmos.color = new Color(1f, 0.35f, 0.1f, 0.9f);
            Vector2 slamCenter = (Vector2)transform.position + new Vector2(slamDirectHitOffset.x * facingDirection, slamDirectHitOffset.y);
            Gizmos.DrawWireCube(slamCenter, slamDirectHitSize);

            // 4. Shockwave Spawn & Ground Reach (Orange Line from hammer out to 3.45m) - مسیر و برد شوک‌ویو
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.8f);
            Vector3 swOrigin = transform.position + new Vector3(facingDirection * 1.8f, groundSlamYOffset, 0f);
            Vector3 swEnd = swOrigin + new Vector3(facingDirection * 3.45f, 0f, 0f);
            Gizmos.DrawLine(swOrigin, swEnd);
            Gizmos.DrawWireSphere(swOrigin, 0.15f);
        }
        #endregion
    }
}

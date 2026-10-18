using System.Collections;
using UnityEngine;
using HollowHost.Combat;
using HollowHost.Host;
using HollowHost.Audio;

namespace HollowHost.AI
{
    /// <summary>
    /// Represents a straight-flying spear projectile fired by Chime.
    /// Moves strictly horizontally/forward with zero ballistic arc or gravity.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public class ChimeSpearProjectile : MonoBehaviour
    {
        [Header("Projectile Properties")]
        [SerializeField] private float speed = 28f;
        [SerializeField] private float damage = 18f;
        [Tooltip("مدت زمان ماندگاری بلید بر حسب ثانیه قبل از ناپدید شدن یا انفجار خودکار (پیش‌فرض ۲ ثانیه - قابل تنظیم در اینسپکتور)")]
        [SerializeField] private float maxLifetime = 2.0f;
        [SerializeField] private string targetTag = "Player";
        [SerializeField] private LayerMask obstacleLayer;

        [Header("Target & Hit Detection")]
        [SerializeField] private LayerMask targetLayers;

        [Header("Bomb / Explosive Settings")]
        [SerializeField] private bool isExplosive = false;
        [SerializeField] private GameObject explosionPrefab;
        [SerializeField] private float explosionDamage = 22f;
        [SerializeField] private float explosionRadius = 2.4f;

        [Header("Spear Visuals & Rotation")]
        [Tooltip("If true, rotates the sprite to point left/right based on initial direction.")]
        [SerializeField] private bool autoAlignRotation = true;

        [Header("Trail Settings (تنظیمات دنباله بلید)")]
        [Tooltip("طول زمان دنباله بر حسب ثانیه (پیش‌فرض ۰.۰۵ ثانیه برای دنباله‌ای ظریف و جمع‌وجور)")]
        [SerializeField] private float trailTime = 0.05f;
        [Tooltip("ضخامت ابتدای دنباله متصل به بدنه تیغه")]
        [SerializeField] private float trailStartWidth = 0.045f;
        [Tooltip("ضخامت انتهای دنباله")]
        [SerializeField] private float trailEndWidth = 0.002f;

        private Rigidbody2D rb;
        private Collider2D col;
        private Vector2 travelDirection = Vector2.right;
        private bool isInitialized = false;
        private GameObject shooter;
        private float spawnTime;
        private Coroutine lifetimeCoroutine;
        private bool isExpired = false;

        public float MaxLifetime { get => maxLifetime; set => maxLifetime = Mathf.Max(0.1f, value); }

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            col = GetComponent<Collider2D>();
            spawnTime = Time.time;

            if (maxLifetime <= 0f) maxLifetime = 2.0f;
            // پاکسازی قطعی بعد از ۲ ثانیه در لایه داخلی موتور یونیتی
            Destroy(gameObject, maxLifetime);

            if (explosionPrefab == null)
            {
#if UNITY_EDITOR
                explosionPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/ExplosionEffect.prefab");
#endif
            }

            // Enforce zero gravity so the spear travels in a completely straight horizontal line
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer != -1)
            {
                obstacleLayer = 1 << groundLayer;
            }
            else
            {
                obstacleLayer = LayerMask.GetMask("Ground");
            }

            if (targetLayers == 0)
            {
                targetLayers = LayerMask.GetMask("Player", "Enemy", "Default");
            }
        }

        private void Start()
        {
            // Auto destroy / explode after configured lifetime (default 2s)
            lifetimeCoroutine = StartCoroutine(LifetimeRoutine());
        }

        private IEnumerator LifetimeRoutine()
        {
            yield return new WaitForSeconds(maxLifetime);
            OnLifetimeExpired();
        }

        private void OnLifetimeExpired()
        {
            if (isExpired) return;
            isExpired = true;

            if (isExplosive)
            {
                // Bomb blade EXPLODES after maxLifetime (default 2 seconds)!
                TriggerExplosion(transform.position);
            }
            else
            {
                // Normal blade disappears with cutting spark & anime slash effect!
                SpawnNormalBladeDisappearEffect(transform.position);
            }
            Destroy(gameObject);
        }

        private void SpawnNormalBladeDisappearEffect(Vector3 pos)
        {
            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnImpactSparks(pos, 8);
                CombatEffects.Instance.SpawnDustPuff(pos, 0.9f);
            }
        }

        /// <summary>
        /// Initializes the spear with direction, velocity, and damage.
        /// </summary>
        public void Initialize(Vector2 direction, float spearSpeed, float spearDamage, string targetTagOverride = null, Collider2D ignoreCollider = null, LayerMask? targetLayersOverride = null, float lifetime = 2.0f)
        {
            spawnTime = Time.time;
            if (lifetime > 0f)
            {
                maxLifetime = lifetime;
            }

            // Enforce purely horizontal straight trajectory (Direct Forward without arc)
            float dirX = Mathf.Sign(direction.x);
            if (Mathf.Approximately(direction.x, 0f))
            {
                dirX = 1f;
            }

            travelDirection = new Vector2(dirX, 0f).normalized;
            speed = spearSpeed;
            damage = spearDamage;

            if (!string.IsNullOrEmpty(targetTagOverride))
            {
                targetTag = targetTagOverride;
            }

            if (targetLayersOverride.HasValue)
            {
                targetLayers = targetLayersOverride.Value;
            }

            if (col == null)
            {
                col = GetComponent<Collider2D>();
            }

            if (ignoreCollider != null)
            {
                shooter = ignoreCollider.gameObject;
                if (col != null)
                {
                    Collider2D[] shooterCols = shooter.GetComponentsInChildren<Collider2D>(true);
                    foreach (var sCol in shooterCols)
                    {
                        if (sCol != null)
                        {
                            Physics2D.IgnoreCollision(col, sCol, true);
                        }
                    }
                }
            }

            // Align orientation based on horizontal direction
            if (autoAlignRotation)
            {
                Vector3 curScale = transform.localScale;
                float sign = travelDirection.x < 0 ? -1f : 1f;
                transform.localScale = new Vector3(sign * Mathf.Abs(curScale.x), curScale.y, curScale.z);
                transform.rotation = Quaternion.identity;
            }

            // Setup vibrant glowing red trail behind the spear
            SetupTrail();

            // Apply linear velocity
            ApplyVelocity();
            isInitialized = true;
            Debug.Log($"[ChimeSpearProjectile] Launched from {transform.position} with dir {travelDirection} at speed {speed}");
        }

        private void SetupTrail()
        {
            TrailRenderer tr = GetComponent<TrailRenderer>();
            if (tr == null)
            {
                tr = gameObject.AddComponent<TrailRenderer>();
            }

            Shader unlitShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit");
            tr.material = new Material(unlitShader);
            tr.minVertexDistance = 0.04f;
            tr.autodestruct = false;

            if (isExplosive)
            {
                // Bomb blade: fiery crimson-red trail (ظریف و باریک)
                tr.time = trailTime * 1.35f;
                tr.startWidth = trailStartWidth * 1.30f;
                tr.endWidth = trailEndWidth * 2f;
                tr.sortingLayerName = "Default";
                tr.sortingOrder = 33;

                Gradient grad = new Gradient();
                grad.SetKeys(
                    new GradientColorKey[] { 
                        new GradientColorKey(new Color(1f, 0.35f, 0.15f), 0.0f), 
                        new GradientColorKey(new Color(0.90f, 0.08f, 0.05f), 1.0f) 
                    },
                    new GradientAlphaKey[] { 
                        new GradientAlphaKey(0.70f, 0.0f), 
                        new GradientAlphaKey(0.0f, 1.0f) 
                    }
                );
                tr.colorGradient = grad;
            }
            else
            {
                // Normal blade: sharp silver-white sleek cutting streak with subtle fade
                tr.time = trailTime;
                tr.startWidth = trailStartWidth;
                tr.endWidth = trailEndWidth;
                tr.sortingLayerName = "Default";
                tr.sortingOrder = 32;

                Gradient grad = new Gradient();
                grad.SetKeys(
                    new GradientColorKey[] { 
                        new GradientColorKey(new Color(0.95f, 0.98f, 1.0f), 0.0f), 
                        new GradientColorKey(new Color(0.70f, 0.85f, 1.0f), 1.0f) 
                    },
                    new GradientAlphaKey[] { 
                        new GradientAlphaKey(0.60f, 0.0f), 
                        new GradientAlphaKey(0.0f, 1.0f) 
                    }
                );
                tr.colorGradient = grad;
            }
        }

        private void FixedUpdate()
        {
            if (HollowHost.UI.PauseMenuController.IsPaused) return;

            // Ensure constant straight velocity
            if (isInitialized)
            {
                ApplyVelocity();
            }
        }

        private void ApplyVelocity()
        {
            Vector2 targetVel = travelDirection * speed;
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = targetVel;
#else
            rb.velocity = targetVel;
#endif
        }

        private void OnTriggerEnter2D(Collider2D collision)
        {
            HandleImpact(collision.gameObject);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            HandleImpact(collision.gameObject);
        }

        private void HandleImpact(GameObject hitObject)
        {
            if (hitObject == null || hitObject == gameObject) return;
            if (HollowHost.UI.PauseMenuController.IsPaused) return;

            // 0. Completely ignore the shooter and all of shooter's children/parents
            if (shooter != null)
            {
                if (hitObject == shooter || 
                    hitObject.transform.IsChildOf(shooter.transform) || 
                    shooter.transform.IsChildOf(hitObject.transform))
                {
                    return;
                }
            }

            // Check for character components anywhere in parent hierarchy
            var targetHost = hitObject.GetComponentInParent<HollowHost.Host.HostController>();
            var targetSoul = hitObject.GetComponentInParent<HollowHost.Soul.SoulController>();
            var targetNeedle = hitObject.GetComponentInParent<HollowHost.AI.NeedleAI>();
            var targetGiant = hitObject.GetComponentInParent<HollowHost.AI.GiantAI>();
            var targetChime = hitObject.GetComponentInParent<HollowHost.AI.ChimeAI>();
            bool isCharacter = targetHost != null || targetSoul != null || targetNeedle != null || targetGiant != null || targetChime != null;

            Collider2D hitCol = hitObject.GetComponent<Collider2D>();

            // If it's a trigger and not a character body, ignore it (e.g. prompt trigger, zone trigger)
            if (hitCol != null && hitCol.isTrigger && !isCharacter)
            {
                return;
            }

            // 1. Environment Obstacle Check (solid ground/walls) - ONLY if not a character
            if (!isCharacter)
            {
                string nameLower = hitObject.name.ToLower();
                bool isEnvironment = hitObject.gameObject.tag == "Ground" || 
                                     hitObject.layer == LayerMask.NameToLayer("Ground") ||
                                     nameLower.Contains("ground") || 
                                     nameLower.Contains("square") || 
                                     nameLower.Contains("tilemap") || 
                                     nameLower.Contains("platform") ||
                                     nameLower.Contains("wall");

                if (isEnvironment)
                {
                    if (Time.time - spawnTime < 0.04f)
                    {
                        return;
                    }

                    if (isExplosive)
                    {
                        TriggerExplosion(transform.position);
                    }
                    else
                    {
                        GameAudioManager.PlaySpearHit(transform.position);
                        if (CombatEffects.Instance != null)
                        {
                            CombatEffects.Instance.SpawnDustPuff(transform.position, 1.0f);
                            CombatEffects.Instance.SpawnImpactSparks(transform.position, 8);
                        }
                    }
                    if (lifetimeCoroutine != null) StopCoroutine(lifetimeCoroutine);
                    Destroy(gameObject);
                    return;
                }
            }

            // 2. Combat Target Check (Enemies, Players, Hosts)
            bool isTarget = false;
            if (targetTag == "Enemy")
            {
                isTarget = (targetHost != null && !targetHost.IsPossessed) ||
                           targetNeedle != null || targetGiant != null || targetChime != null ||
                           hitObject.CompareTag("Enemy") || (hitObject.transform.root != null && hitObject.transform.root.CompareTag("Enemy"));
            }
            else if (targetTag == "Player")
            {
                isTarget = (targetHost != null && targetHost.IsPossessed) ||
                           targetSoul != null ||
                           hitObject.CompareTag("Player") || (hitObject.transform.root != null && hitObject.transform.root.CompareTag("Player"));
            }
            else
            {
                isTarget = hitObject.CompareTag(targetTag) || (hitObject.transform.root != null && hitObject.transform.root.CompareTag(targetTag));
            }

            if (isTarget)
            {
                // Ignore knocked-down / surrendered characters (invulnerable)
                if (Combat.CharacterCollisionManager.IsKnockedDown(hitObject) || (targetHost != null && targetHost.IsKnockedDown))
                {
                    return;
                }

                // Apply damage directly to component for 100% reliable execution
                if (targetTag == "Enemy")
                {
                    // Prioritize AI components because dormant HostController ignores damage on unpossessed enemies!
                    var targetBoss = hitObject.GetComponentInParent<BossAI>() ?? hitObject.GetComponent<BossAI>();
                    if (targetBoss != null) targetBoss.TakeDamage(damage);
                    else if (targetNeedle != null) targetNeedle.TakeDamage(damage);
                    else if (targetGiant != null) targetGiant.TakeDamage(damage);
                    else if (targetChime != null) targetChime.TakeDamage(damage);
                    else if (targetHost != null && !targetHost.IsPossessed) targetHost.TakeDamage(damage);
                    else hitObject.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
                }
                else // targetTag == "Player"
                {
                    if (targetHost != null && targetHost.IsPossessed) targetHost.TakeDamage(damage);
                    else if (targetSoul != null) targetSoul.TakeDamage(damage);
                    else hitObject.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
                }

                if (isExplosive)
                {
                    Vector3 expPos = hitCol != null ? hitCol.bounds.center : transform.position;
                    TriggerExplosion(expPos, playExplosionSound: true);
                }
                else
                {
                    Vector3 sparkPos = hitCol != null ? hitCol.bounds.center : transform.position;
                    GameAudioManager.PlaySpearHit(sparkPos);
                    if (CombatEffects.Instance != null)
                    {
                        CombatEffects.Instance.SpawnImpactSparks(sparkPos, 14);
                        CombatEffects.Instance.SpawnDustPuff(sparkPos, 1.2f);
                        CombatEffects.Instance.TriggerHitStop(0.05f);
                    }
                }

                if (lifetimeCoroutine != null) StopCoroutine(lifetimeCoroutine);
                Destroy(gameObject);
                return;
            }
        }

        private float flameParticleTimer = 0f;

        private void Update()
        {
            // نابودی خودکار تیرها پس از مدت زمان مشخص (پیش‌فرض ۲ ثانیه)
            if (Time.time - spawnTime >= maxLifetime)
            {
                OnLifetimeExpired();
                return;
            }

            if (isExplosive && CombatEffects.Instance != null)
            {
                flameParticleTimer += Time.deltaTime;
                if (flameParticleTimer >= 0.035f)
                {
                    flameParticleTimer = 0f;
                    Vector3 backPos = transform.position - (Vector3)travelDirection * 0.30f;
                    CombatEffects.Instance.SpawnImpactSparks(backPos, 2);
                }
            }
        }

        public void SetExplosive(bool explosive, float aoeDamage = 45f, float radius = 2.4f)
        {
            isExplosive = explosive;
            explosionDamage = aoeDamage;
            explosionRadius = radius;
            SetupTrail();

            if (isExplosive)
            {
                // رنگ بدنه تیغه به سرخ زرشکی
                SpriteRenderer sr = GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    sr.color = new Color(1.0f, 0.25f, 0.25f, 1f);
                }
            }
        }

        private void TriggerExplosion(Vector3 hitPos, bool playExplosionSound = false)
        {
            if (explosionPrefab == null)
            {
                explosionPrefab = Resources.Load<GameObject>("Effects/ExplosionEffect");
#if UNITY_EDITOR
                if (explosionPrefab == null)
                {
                    explosionPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/ExplosionEffect.prefab");
                }
#endif
            }

            if (explosionPrefab != null)
            {
                GameObject exp = Instantiate(explosionPrefab, hitPos, Quaternion.identity);
                ExplosionEffect effect = exp.GetComponent<ExplosionEffect>();
                if (effect != null)
                {
                    effect.Initialize(explosionDamage > 0 ? explosionDamage : damage, explosionRadius, targetTag);
                }
                SpriteRenderer expSr = exp.GetComponent<SpriteRenderer>();
                if (expSr != null)
                {
                    expSr.sortingOrder = 35; // Guarantee explosion is visibly rendered in front
                }
            }
            else
            {
                // Fallback runtime spawn: guarantee explosion VFX ALWAYS spawns even if prefab reference is missing!
                GameObject exp = new GameObject("BombExplosionEffect");
                exp.transform.position = hitPos;
                ExplosionEffect effect = exp.AddComponent<ExplosionEffect>();
                effect.Initialize(explosionDamage > 0 ? explosionDamage : damage, explosionRadius, targetTag);
            }

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnImpactSparks(hitPos, 16);
                CombatEffects.Instance.SpawnDustPuff(hitPos, 1.8f);
                CombatEffects.Instance.TriggerHitStop(0.06f);
            }

            // فقط در صورت اصابت مستقیم به کاراکتر پلیر یا انمی، افکت صوتی انفجار بمب پخش می‌شود
            if (playExplosionSound)
            {
                GameAudioManager.PlayBombSpearExplosion(hitPos);
            }

            if (CameraSystem.CameraFollow.Instance != null)
            {
                CameraSystem.CameraFollow.Instance.DoShake(0.18f, 0.12f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (col == null) col = GetComponent<Collider2D>();
            if (col != null)
            {
                Gizmos.color = isExplosive ? new Color(1f, 0.35f, 0.1f, 0.9f) : Color.yellow;
                Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
            }

            if (isExplosive)
            {
                Gizmos.color = Color.red; // شعاع انفجار بمبی
                Gizmos.DrawWireSphere(transform.position, explosionRadius);
            }
        }
    }
}

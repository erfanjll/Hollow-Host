using System.Collections;
using UnityEngine;
using HollowHost.Combat;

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
        [SerializeField] private float damage = 20f;
        [SerializeField] private float maxLifetime = 5f;
        [SerializeField] private string targetTag = "Player";
        [SerializeField] private LayerMask obstacleLayer;

        [Header("Target & Hit Detection")]
        [SerializeField] private LayerMask targetLayers;

        [Header("Bomb / Explosive Settings")]
        [SerializeField] private bool isExplosive = false;
        [SerializeField] private GameObject explosionPrefab;
        [SerializeField] private float explosionDamage = 45f;
        [SerializeField] private float explosionRadius = 2.4f;

        [Header("Spear Visuals & Rotation")]
        [Tooltip("If true, rotates the sprite to point left/right based on initial direction.")]
        [SerializeField] private bool autoAlignRotation = true;

        private Rigidbody2D rb;
        private Collider2D col;
        private Vector2 travelDirection = Vector2.right;
        private bool isInitialized = false;
        private GameObject shooter;
        private float spawnTime;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            col = GetComponent<Collider2D>();
            spawnTime = Time.time;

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
            // Auto destroy after lifetime
            Destroy(gameObject, maxLifetime);
        }

        /// <summary>
        /// Initializes the spear with direction, velocity, and damage.
        /// </summary>
        public void Initialize(Vector2 direction, float spearSpeed, float spearDamage, string targetTagOverride = null, Collider2D ignoreCollider = null, LayerMask? targetLayersOverride = null)
        {
            spawnTime = Time.time;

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

            tr.time = 0.18f;
            tr.startWidth = 0.20f;
            tr.endWidth = 0.02f;
            tr.sortingLayerName = "Default";
            tr.sortingOrder = 32;

            // Vibrant ethereal glowing red trail for standard spear
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(1.0f, 0.35f, 0.40f), 0.0f), new GradientColorKey(new Color(0.95f, 0.15f, 0.20f), 1.0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.85f, 0.0f), new GradientAlphaKey(0.0f, 1.0f) }
            );
            tr.colorGradient = grad;
            tr.autodestruct = false;
        }

        private void FixedUpdate()
        {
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

            Collider2D hitCol = hitObject.GetComponent<Collider2D>();

            // If it's a trigger and not a solid body (e.g. prompt trigger, zone trigger, soul detection), ignore it!
            if (hitCol != null && hitCol.isTrigger)
            {
                return;
            }

            // 1. Environment Obstacle Check (solid ground/walls) - NEVER a combat target!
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
                // Grace period: allow 0.04s for the spear to leave immediate vicinity of shooter
                if (Time.time - spawnTime < 0.04f)
                {
                    return;
                }

                if (isExplosive)
                {
                    TriggerExplosion(transform.position);
                }
                else if (CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.SpawnDustPuff(transform.position, 0.8f);
                    CombatEffects.Instance.SpawnImpactSparks(transform.position, 3);
                }
                Destroy(gameObject);
                return;
            }

            // 2. Combat Target Check (Enemies, Players, Hosts)
            bool isTarget = false;
            if (targetTag == "Enemy")
            {
                isTarget = hitObject.gameObject.tag == "Enemy" || 
                           hitObject.GetComponent<HollowHost.AI.NeedleAI>() != null || 
                           hitObject.GetComponent<HollowHost.AI.GiantAI>() != null ||
                           hitObject.GetComponent<HollowHost.AI.ChimeAI>() != null;
            }
            else if (targetTag == "Player")
            {
                isTarget = hitObject.gameObject.tag == "Player" || 
                           hitObject.GetComponent<HollowHost.Host.HostController>() != null || 
                           hitObject.GetComponent<HollowHost.Soul.SoulController>() != null;
            }
            else
            {
                isTarget = hitObject.gameObject.tag == targetTag;
            }

            if (isTarget)
            {
                // Ignore knocked-down / surrendered characters (completely invulnerable, no damage, no red flash)
                if (Combat.CharacterCollisionManager.IsKnockedDown(hitObject))
                {
                    return;
                }

                Debug.Log($"[ChimeSpearProjectile] Hit target: {hitObject.name} for {damage} damage!");
                hitObject.SendMessage("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);

                if (isExplosive)
                {
                    Vector3 expPos = hitCol != null ? hitCol.bounds.center : transform.position;
                    TriggerExplosion(expPos);
                }
                else if (CombatEffects.Instance != null)
                {
                    Vector3 sparkPos = hitCol != null ? hitCol.bounds.center : transform.position;
                    CombatEffects.Instance.SpawnImpactSparks(sparkPos, 6);
                    CombatEffects.Instance.TriggerHitStop(0.045f);
                }

                Destroy(gameObject);
                return;
            }
        }

        private float flameParticleTimer = 0f;

        private void Update()
        {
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

            if (isExplosive)
            {
                TrailRenderer tr = GetComponent<TrailRenderer>();
                if (tr == null)
                {
                    tr = gameObject.AddComponent<TrailRenderer>();
                }
                Shader unlitShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit");
                tr.material = new Material(unlitShader);
                tr.time = 0.28f;
                tr.startWidth = 0.40f;
                tr.endWidth = 0.05f;
                tr.sortingLayerName = "Default";
                tr.sortingOrder = 33;

                // Glowing fiery orange-red gradient for explosive projectile
                Gradient grad = new Gradient();
                grad.SetKeys(
                    new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.70f, 0.15f), 0.0f), new GradientColorKey(new Color(0.95f, 0.20f, 0.05f), 1.0f) },
                    new GradientAlphaKey[] { new GradientAlphaKey(0.95f, 0.0f), new GradientAlphaKey(0.0f, 1.0f) }
                );
                tr.colorGradient = grad;

                // Tint blade sprite to fiery crimson/orange
                SpriteRenderer sr = GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    sr.color = new Color(1.0f, 0.45f, 0.25f, 1f);
                }
            }
        }

        private void TriggerExplosion(Vector3 hitPos)
        {
            if (explosionPrefab == null)
            {
#if UNITY_EDITOR
                explosionPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/ExplosionEffect.prefab");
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
            if (CameraSystem.CameraFollow.Instance != null)
            {
                CameraSystem.CameraFollow.Instance.DoShake(0.18f, 0.12f);
            }
        }
    }
}

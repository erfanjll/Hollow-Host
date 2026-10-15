using System.Collections;
using UnityEngine;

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
        [SerializeField] private float speed = 14f;
        [SerializeField] private float damage = 20f;
        [SerializeField] private float maxLifetime = 5f;
        [SerializeField] private string targetTag = "Player";
        [SerializeField] private LayerMask obstacleLayer;

        [Header("Spear Visuals & Rotation")]
        [Tooltip("If true, rotates the sprite to point left/right based on initial direction.")]
        [SerializeField] private bool autoAlignRotation = true;

        private Rigidbody2D rb;
        private Vector2 travelDirection = Vector2.right;
        private bool isInitialized = false;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            // Enforce zero gravity so the spear travels in a completely straight horizontal line
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        private void Start()
        {
            // Auto destroy after lifetime
            Destroy(gameObject, maxLifetime);
        }

        /// <summary>
        /// Initializes the spear with direction, velocity, and damage.
        /// </summary>
        public void Initialize(Vector2 direction, float spearSpeed, float spearDamage, string targetTagOverride = null)
        {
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

            // Align rotation based on direction
            if (autoAlignRotation)
            {
                float angle = travelDirection.x > 0 ? 0f : 180f;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }

            // Apply linear velocity
            ApplyVelocity();
            isInitialized = true;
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
            // Check if player was hit
            if (hitObject.CompareTag(targetTag))
            {
                // // TODO: Apply damage to player component (e.g. IDamageable / PlayerHealth)
                // Example:
                // var damageable = hitObject.GetComponent<IDamageable>();
                // damageable?.TakeDamage(damage);

                // // TODO: Spawn Player Hit VFX / Blood Spark Particle here
                // // TODO: Play Player Hit SFX (e.g. Spear Pierce Sound)

                Destroy(gameObject);
                return;
            }

            // Check if hit obstacle/environment layer or solid ground
            if (((1 << hitObject.layer) & obstacleLayer) != 0 || hitObject.CompareTag("Ground"))
            {
                // // TODO: Spawn Wall/Ground impact dust or spark VFX here
                // // TODO: Play Spear Clang / Ground Embed SFX here

                Destroy(gameObject);
            }
        }
    }
}

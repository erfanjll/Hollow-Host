using System.Collections.Generic;
using UnityEngine;
using HollowHost.Host;
using HollowHost.Soul;
using HollowHost.CameraSystem;
using HollowHost.AI;
using HollowHost.Save;

namespace HollowHost.Environment
{
    /// <summary>
    /// Flexible Pendulum Trap controller.
    /// Handles realistic harmonic pendulum swinging, blade sprite looping animations,
    /// player/enemy damage, knockback, screen shake, and scene view gizmos.
    /// </summary>
    [SelectionBase]
    public class PendulumTrap : MonoBehaviour
    {
        [Header("Hierarchy References")]
        [Tooltip("The Transform that rotates around the Z-axis (pivot point). If unassigned, looks for a child named 'Pivot' or uses this Transform.")]
        [SerializeField] private Transform pivotTransform;

        [Tooltip("SpriteRenderer on the swinging blade arm. Automatically assigned if found in children.")]
        [SerializeField] private SpriteRenderer bladeRenderer;

        [Tooltip("Trigger Collider2D on the blade. Automatically assigned if found in children.")]
        [SerializeField] private Collider2D bladeCollider;

        [Header("Pendulum Motion Settings")]
        [Tooltip("Maximum swing angle in degrees from vertical. 90 degrees is fully horizontal.")]
        [Range(10f, 95f)]
        [SerializeField] private float maxSwingAngle = 80f;

        [Tooltip("Speed multiplier of the pendulum swing. Configurable in real-time from the Inspector.")]
        [Min(0.1f)]
        [SerializeField] private float swingSpeed = 2.0f;

        [Tooltip("Starting phase offset in degrees (0 - 360). Used to desynchronize multiple traps in the same corridor.")]
        [Range(0f, 360f)]
        [SerializeField] private float phaseOffsetDegrees = 0f;

        [Tooltip("If true, the swing starts from the horizontal left (-maxSwingAngle) towards the right.")]
        [SerializeField] private bool startFromLeft = true;

        [Tooltip("Optional hold/pause time at the peak of each swing (in seconds). 0 = continuous smooth harmonic motion.")]
        [Range(0f, 2f)]
        [SerializeField] private float pauseAtPeak = 0f;

        [Header("Blade Sprite Animation (Glowing Axe Loop)")]
        [Tooltip("Enable for axes that have a multi-frame glowing/pulsing animation loop (e.g., Axe.png).")]
        [SerializeField] private bool isAnimatedBlade = false;

        [Tooltip("Array of animation frames for the blade sprite loop (e.g. 49 frames of glowing Axe).")]
        [SerializeField] private Sprite[] bladeFrames;

        [Tooltip("Frame rate (FPS) for the blade sprite animation loop.")]
        [Min(1f)]
        [SerializeField] private float animationFps = 24f;

        [Tooltip("If true, the sprite animation loops indefinitely.")]
        [SerializeField] private bool loopAnimation = true;

        [Tooltip("Randomize starting frame index to desynchronize multiple animated axes.")]
        [SerializeField] private bool randomizeStartFrame = false;

        [Header("Combat & Damage")]
        [Tooltip("If true, the axe instantly kills the player and any non-knocked-down enemy entering the blade.")]
        [SerializeField] private bool instantKill = true;

        [Tooltip("Damage dealt to characters entering the blade collider if instantKill is false.")]
        [SerializeField] private float damage = 40f;

        [Tooltip("Knockback impulse force applied to victims.")]
        [SerializeField] private float knockbackForce = 12f;

        [Tooltip("Minimum time between consecutive hits on the same target (seconds).")]
        [SerializeField] private float hitCooldown = 0.8f;

        [Tooltip("Layers that can be hit by the trap blade.")]
        [SerializeField] private LayerMask targetLayers = ~0;

        [Header("Camera & Visual Impact")]
        [Tooltip("Camera screen shake is disabled as requested.")]
        [SerializeField] private bool triggerScreenShake = false;
        [SerializeField] private float shakeDuration = 0f;
        [SerializeField] private float shakeMagnitude = 0f;

        [Header("Audio (Optional)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip swingWhooshSound;
        [SerializeField] private AudioClip hitSound;

        [Header("Gizmos & Editor Visuals")]
        [SerializeField] private bool showGizmos = true;
        [SerializeField] private Color gizmoArcColor = new Color(1f, 0.25f, 0.2f, 0.6f);
        [SerializeField] private float gizmoArmLength = 6f;

        // Runtime state
        private float accumulatedPhase = 0f;
        private float currentAngle = 0f;
        private float angularVelocity = 0f;
        private float pauseTimer = 0f;
        private bool isPausedAtPeak = false;
        private float lastWhooshTime = -10f;

        // Animation state
        private float animTimer = 0f;
        private int currentFrameIndex = 0;

        // Hit cooldown tracking per root object
        private readonly Dictionary<GameObject, float> recentHits = new Dictionary<GameObject, float>();

        // Properties for external scripts/inspectors
        public float SwingSpeed
        {
            get => swingSpeed;
            set => swingSpeed = Mathf.Max(0.1f, value);
        }

        public float MaxSwingAngle
        {
            get => maxSwingAngle;
            set => maxSwingAngle = Mathf.Clamp(value, 10f, 95f);
        }

        public float CurrentAngle => currentAngle;

        private void Reset()
        {
            AutoAssignReferences();
        }

        private void OnValidate()
        {
            maxSwingAngle = Mathf.Clamp(maxSwingAngle, 10f, 95f);
            swingSpeed = Mathf.Max(0.1f, swingSpeed);
            animationFps = Mathf.Max(1f, animationFps);

            if (pivotTransform == null)
            {
                AutoAssignReferences();
            }
        }

        private void AutoAssignReferences()
        {
            if (pivotTransform == null)
            {
                Transform foundPivot = transform.Find("Pivot");
                pivotTransform = foundPivot != null ? foundPivot : transform;
            }

            if (bladeRenderer == null)
            {
                bladeRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (bladeCollider == null)
            {
                bladeCollider = GetComponentInChildren<Collider2D>();
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
            }
        }

        private void Awake()
        {
            AutoAssignReferences();

            // Initialize phase from degrees
            accumulatedPhase = phaseOffsetDegrees * Mathf.Deg2Rad;

            // Initialize animation frame
            if (isAnimatedBlade && bladeFrames != null && bladeFrames.Length > 0)
            {
                if (randomizeStartFrame)
                {
                    currentFrameIndex = Random.Range(0, bladeFrames.Length);
                }
                else
                {
                    currentFrameIndex = 0;
                }

                if (bladeRenderer != null && bladeFrames[currentFrameIndex] != null)
                {
                    bladeRenderer.sprite = bladeFrames[currentFrameIndex];
                }
            }

            // Ensure child blade collider has hitbox forwarder if it is on a child object
            if (bladeCollider != null && bladeCollider.gameObject != gameObject)
            {
                PendulumBladeHitbox hitbox = bladeCollider.GetComponent<PendulumBladeHitbox>();
                if (hitbox == null)
                {
                    hitbox = bladeCollider.gameObject.AddComponent<PendulumBladeHitbox>();
                }
                hitbox.SetParentTrap(this);
            }
        }

        private void Update()
        {
            if (HollowHost.UI.PauseMenuController.IsPaused) return;

            UpdatePendulumMotion(Time.deltaTime);
            UpdateBladeAnimation(Time.deltaTime);
        }

        private void UpdatePendulumMotion(float dt)
        {
            if (pivotTransform == null) return;

            // Handle optional pause at peak extremes
            if (pauseAtPeak > 0f && isPausedAtPeak)
            {
                pauseTimer -= dt;
                if (pauseTimer <= 0f)
                {
                    isPausedAtPeak = false;
                }
                else
                {
                    return;
                }
            }

            float prevAngle = currentAngle;

            // Accumulate smooth phase (rate independent of speed changes)
            accumulatedPhase += swingSpeed * dt;

            // Pendulum simple harmonic formula:
            // Cos(phase) oscillates between +1 and -1.
            // If startFromLeft is true, -Cos(0) starts at -maxSwingAngle (left extreme).
            float sign = startFromLeft ? -1f : 1f;
            currentAngle = sign * maxSwingAngle * Mathf.Cos(accumulatedPhase);

            // Calculate instantaneous angular velocity (degrees/sec)
            angularVelocity = (currentAngle - prevAngle) / Mathf.Max(0.0001f, dt);

            // Apply rotation to pivot
            pivotTransform.localRotation = Quaternion.Euler(0f, 0f, currentAngle);

            // Check if reached extreme peak to trigger pause
            if (pauseAtPeak > 0f)
            {
                float normalizedCos = Mathf.Abs(Mathf.Cos(accumulatedPhase));
                if (normalizedCos > 0.998f)
                {
                    isPausedAtPeak = true;
                    pauseTimer = pauseAtPeak;
                }
            }

            // Play whoosh sound near bottom dead-center (angle near 0)
            if (audioSource != null && swingWhooshSound != null)
            {
                if (Mathf.Abs(currentAngle) < 8f && Time.time - lastWhooshTime > 0.4f)
                {
                    audioSource.PlayOneShot(swingWhooshSound, 0.7f);
                    lastWhooshTime = Time.time;
                }
            }
        }

        private void UpdateBladeAnimation(float dt)
        {
            if (!isAnimatedBlade || bladeRenderer == null || bladeFrames == null || bladeFrames.Length == 0)
                return;

            animTimer += dt;
            float frameDuration = 1f / Mathf.Max(1f, animationFps);

            if (animTimer >= frameDuration)
            {
                animTimer -= frameDuration;
                currentFrameIndex++;

                if (currentFrameIndex >= bladeFrames.Length)
                {
                    if (loopAnimation)
                    {
                        currentFrameIndex = 0;
                    }
                    else
                    {
                        currentFrameIndex = bladeFrames.Length - 1;
                    }
                }

                if (bladeFrames[currentFrameIndex] != null)
                {
                    bladeRenderer.sprite = bladeFrames[currentFrameIndex];
                }
            }
        }

        /// <summary>
        /// Handles collision trigger events when a character hits the blade.
        /// Can be called directly by OnTriggerEnter2D on this object or forwarded by PendulumBladeHitbox.
        /// </summary>
        public void HandleBladeTrigger(Collider2D collision)
        {
            if (collision == null) return;
            if (HollowHost.UI.PauseMenuController.IsPaused) return;

            // Check layer mask
            if (((1 << collision.gameObject.layer) & targetLayers) == 0) return;

            // ۱. اگر کاراکتر قبلاً ناک‌داون شده، تبر به هیچ وجه به آن ضربه نزند
            if (IsTargetKnockedDown(collision))
            {
                return;
            }

            // Identify root target to prevent multi-collider hit spamming
            GameObject rootObj = collision.transform.root.gameObject;

            // Check cooldown
            if (recentHits.TryGetValue(rootObj, out float lastHitTime))
            {
                if (Time.time - lastHitTime < hitCooldown) return;
            }

            // ۲. بررسی برخورد با پلیر (هاست تحت تسخیر یا روح) -> مرگ قطعی و لود آخرین چک‌پوینت
            bool isPlayer = false;
            if (collision.CompareTag("Player") || collision.transform.root.CompareTag("Player"))
            {
                isPlayer = true;
            }

            HostController host = collision.GetComponentInParent<HostController>();
            if (host != null && host.IsPossessed)
            {
                isPlayer = true;
            }

            SoulController soul = collision.GetComponentInParent<SoulController>();
            if (soul != null)
            {
                isPlayer = true;
            }

            if (isPlayer)
            {
                recentHits[rootObj] = Time.time;
                PlayHitEffects(collision);

                if (host != null && host.IsPossessed)
                {
                    host.KillInstant();
                }
                else if (soul != null)
                {
                    soul.TakeDamage(99999f);
                }

                if (SaveManager.Instance != null)
                {
                    SaveManager.Instance.TriggerPlayerDeathAndRespawn();
                }
                return;
            }

            // ۳. برخورد با انمی‌ها -> مرگ / ناک‌داون فوری (حالت پذیرای هاست و بدون ضربه مجدد)
            recentHits[rootObj] = Time.time;
            PlayHitEffects(collision);

            float damageToDeal = instantKill ? 99999f : damage;

            NeedleAI needle = collision.GetComponentInParent<NeedleAI>();
            if (needle != null)
            {
                needle.TakeDamage(damageToDeal);
            }
            else
            {
                GiantAI giant = collision.GetComponentInParent<GiantAI>();
                if (giant != null)
                {
                    giant.TakeDamage(damageToDeal);
                }
                else
                {
                    ChimeAI chime = collision.GetComponentInParent<ChimeAI>();
                    if (chime != null)
                    {
                        chime.TakeDamage(damageToDeal);
                    }
                    else
                    {
                        BossAI boss = collision.GetComponentInParent<BossAI>();
                        if (boss != null)
                        {
                            boss.TakeDamage(damageToDeal);
                        }
                        else
                        {
                            HostController unpossessedHost = collision.GetComponentInParent<HostController>();
                            if (unpossessedHost != null && !unpossessedHost.IsPossessed)
                            {
                                if (instantKill)
                                {
                                    unpossessedHost.ForceKnockDownInstant();
                                }
                                else
                                {
                                    unpossessedHost.TakeDamage(damageToDeal);
                                }
                            }
                            else
                            {
                                collision.SendMessageUpwards("TakeDamage", damageToDeal, SendMessageOptions.DontRequireReceiver);
                            }
                        }
                    }
                }
            }
        }

        private bool IsTargetKnockedDown(Collider2D collision)
        {
            if (collision == null) return false;

            // ۱. اگر کاراکتر متعلق به پلیر است (هاست تسخیر شده یا روح)، به هیچ وجه ناک‌داون محسوب نمی‌شود و تبر باید به او آسیب بزند
            if (collision.CompareTag("Player") || (collision.transform.root != null && collision.transform.root.CompareTag("Player")))
            {
                return false;
            }

            var host = collision.GetComponentInParent<HostController>();
            if (host != null && host.IsPossessed)
            {
                return false;
            }

            var soul = collision.GetComponentInParent<SoulController>();
            if (soul != null)
            {
                return false;
            }

            // ۲. بررسی سراسری ناک‌داون
            if (Combat.CharacterCollisionManager.IsKnockedDown(collision.gameObject)) return true;

            // ۳. بررسی HostController (فقط اگر تسخیر نشده باشد)
            if (host != null && host.IsKnockedDown && !host.IsPossessed) return true;

            // ۴. بررسی اسکریپت‌های انمی (فقط زمانی که اسکریپت فعال است؛ اسکریپت غیرفعال روی هاست پلیر نباید بررسی شود)
            var chime = collision.GetComponentInParent<ChimeAI>();
            if (chime != null && chime.enabled && (chime.IsKnockedDown || chime.IsSurrendered)) return true;

            var giant = collision.GetComponentInParent<GiantAI>();
            if (giant != null && giant.enabled && giant.IsKnockedDown) return true;

            var needle = collision.GetComponentInParent<NeedleAI>();
            if (needle != null && needle.enabled && needle.IsKnockedDown) return true;

            var boss = collision.GetComponentInParent<BossAI>();
            if (boss != null && boss.enabled && boss.IsKnockedDown) return true;

            return false;
        }

        private void PlayHitEffects(Collider2D collision)
        {
            // Apply directional knockback based on swing trajectory
            ApplyKnockback(collision);

            // Screen shake
            if (triggerScreenShake && CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(shakeDuration, shakeMagnitude);
            }

            // Play hit audio
            if (audioSource != null && hitSound != null)
            {
                audioSource.PlayOneShot(hitSound);
            }
        }

        private void ApplyKnockback(Collider2D collision)
        {
            Rigidbody2D targetRb = collision.attachedRigidbody ?? collision.GetComponentInParent<Rigidbody2D>();
            if (targetRb == null || targetRb.bodyType != RigidbodyType2D.Dynamic) return;

            // Direction follows blade horizontal movement
            float moveDirX = Mathf.Sign(angularVelocity);
            if (Mathf.Abs(angularVelocity) < 0.1f)
            {
                // If hit right at the apex, push away from pivot X
                float pivotX = pivotTransform != null ? pivotTransform.position.x : transform.position.x;
                moveDirX = collision.transform.position.x >= pivotX ? 1f : -1f;
            }

            Vector2 impulse = new Vector2(moveDirX * 0.85f, 0.5f).normalized * knockbackForce;
            targetRb.AddForce(impulse, ForceMode2D.Impulse);
        }

        private void OnTriggerEnter2D(Collider2D collision)
        {
            HandleBladeTrigger(collision);
        }

        private void OnTriggerStay2D(Collider2D collision)
        {
            HandleBladeTrigger(collision);
        }

        private void OnDrawGizmosSelected()
        {
            if (!showGizmos) return;

            Vector3 pivotPos = pivotTransform != null ? pivotTransform.position : transform.position;

            // Highlight Pivot point clearly
            Gizmos.color = new Color(1f, 0.9f, 0f, 0.95f);
            Gizmos.DrawSphere(pivotPos, 0.18f);
            Gizmos.color = Color.white;
            Gizmos.DrawLine(pivotPos + Vector3.left * 0.4f, pivotPos + Vector3.right * 0.4f);
            Gizmos.DrawLine(pivotPos + Vector3.down * 0.4f, pivotPos + Vector3.up * 0.4f);

            // Calculate arm length to blade if available
            float armLen = gizmoArmLength;
            if (bladeCollider != null)
            {
                armLen = Vector3.Distance(pivotPos, bladeCollider.bounds.center);
                if (armLen < 0.5f) armLen = gizmoArmLength;
            }

            // Draw swing arc
            Gizmos.color = gizmoArcColor;
            int segments = 24;
            Vector3 prevPt = Vector3.zero;

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float angle = Mathf.Lerp(-maxSwingAngle, maxSwingAngle, t);
                float rad = (angle - 90f) * Mathf.Deg2Rad;
                Vector3 pt = pivotPos + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * armLen;

                if (i > 0)
                {
                    Gizmos.DrawLine(prevPt, pt);
                }
                prevPt = pt;
            }

            // Draw left and right extreme limit lines
            float leftRad = (-maxSwingAngle - 90f) * Mathf.Deg2Rad;
            Vector3 leftPt = pivotPos + new Vector3(Mathf.Cos(leftRad), Mathf.Sin(leftRad), 0f) * armLen;
            Gizmos.color = new Color(1f, 0.5f, 0f, 0.8f);
            Gizmos.DrawLine(pivotPos, leftPt);

            float rightRad = (maxSwingAngle - 90f) * Mathf.Deg2Rad;
            Vector3 rightPt = pivotPos + new Vector3(Mathf.Cos(rightRad), Mathf.Sin(rightRad), 0f) * armLen;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
            Gizmos.DrawLine(pivotPos, rightPt);

            // Draw current angle line
            float currRad = (currentAngle - 90f) * Mathf.Deg2Rad;
            Vector3 currPt = pivotPos + new Vector3(Mathf.Cos(currRad), Mathf.Sin(currRad), 0f) * armLen;
            Gizmos.color = Color.red;
            Gizmos.DrawLine(pivotPos, currPt);
            Gizmos.DrawWireSphere(currPt, 0.35f);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using HollowHost.Combat;

namespace HollowHost.Host
{
    /// <summary>
    /// Hammer-anchored ground electric surge visual effect and attack for Giant (The Colossus).
    /// Features:
    /// - Stays permanently anchored to the hammer impact point; never flies away disconnected.
    /// - Front head of the electric surge advances forward along the ground from 0 to ~3.45 meters.
    /// - Dynamic BoxCollider2D that expands in lockstep with the advancing electric head.
    /// - Smooth 10-frame high-resolution red lightning animation with subtle electric flickering and fadeout.
    /// </summary>
    public class GiantShockwave : MonoBehaviour
    {
        [Header("Damage & Targeting")]
        [SerializeField] private float damage = 50f;
        [SerializeField] private LayerMask targetLayers;

        [Header("Surge Animation & Timing")]
        [SerializeField] private float animationFps = 11f;
        [SerializeField] private float lifetime = 0.95f;

        [Header("Animation Frames (10 Frames Red Ground Lightning)")]
        [SerializeField] private Sprite[] animationFrames;

        private int direction = 1;
        private Vector3 startPosition;
        private Transform anchorTransform;
        private Vector3 anchorOffset;
        private readonly HashSet<Collider2D> hitColliders = new HashSet<Collider2D>();
        private SpriteRenderer spriteRenderer;
        private BoxCollider2D boxCollider;
        private float animTimer = 0f;
        private float lifetimeTimer = 0f;
        private int currentFrameIndex = -1;
        private bool isHostileToPlayer = false;

        // Reach of advancing electric head per frame (in world units from hammer contact point)
        private static readonly float[] FrameReaches = new float[]
        {
            0.95f, // Frame 0: Impact spark right under the hammer
            1.15f, // Frame 1: Electric arc shoots out forward
            2.15f, // Frame 2: Ground wave spreads across the floor
            3.15f, // Frame 3: Wave reaches 3 meters
            3.35f, // Frame 4: Wave crests
            3.45f, // Frame 5: Max extension along the ground
            3.45f, // Frame 6: Full intensity crackling current
            3.40f, // Frame 7: Electric fractures
            3.20f, // Frame 8: Dissipating sparks
            2.80f  // Frame 9: Residual ground embers
        };

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            boxCollider = GetComponent<BoxCollider2D>();
        }

        public void Initialize(int facingDir, float shockDamage, LayerMask layers, Transform anchor = null, Vector3 offset = default, bool hostileToPlayer = false)
        {
            direction = facingDir;
            damage = shockDamage;
            targetLayers = layers;
            anchorTransform = anchor;
            anchorOffset = offset;
            startPosition = transform.position;
            isHostileToPlayer = hostileToPlayer;

            // Flip visual & collider cleanly if facing left
            // Since sprite pivot is at x=0.015 (hammer point), flipping scale.x keeps origin at the hammer
            if (direction < 0)
            {
                transform.localScale = new Vector3(-1f, 1f, 1f);
            }
            else
            {
                transform.localScale = new Vector3(1f, 1f, 1f);
            }

            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (boxCollider == null) boxCollider = GetComponent<BoxCollider2D>();

            UpdateFrameReach(0);
        }

        private void Start()
        {
            if (startPosition == Vector3.zero)
            {
                startPosition = transform.position;
            }
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }
            if (boxCollider == null)
            {
                boxCollider = GetComponent<BoxCollider2D>();
            }

            // Auto-load 10 frames from GiantShockwave sprite sheet if not assigned
            if (animationFrames == null || animationFrames.Length == 0)
            {
                // ۱. بارگذاری مستقیم از فولدر Resources (پشتیبانی کامل در ادیتور و بیلد نهایی)
                var resSprites = Resources.LoadAll<Sprite>("VFX/GiantShockwave");
                if (resSprites != null && resSprites.Length >= 10)
                {
                    var list = new List<Sprite>();
                    for (int i = 0; i < 10; i++)
                    {
                        string targetName = "GiantShockwave_" + i;
                        foreach (var s in resSprites)
                        {
                            if (s != null && s.name == targetName)
                            {
                                list.Add(s);
                                break;
                            }
                        }
                    }
                    if (list.Count == 10) animationFrames = list.ToArray();
                }

                // ۲. فال‌بک جستجو در حافظه و اسِت‌دیتابیس در محیط ادیتور
                if (animationFrames == null || animationFrames.Length == 0)
                {
                    var list = new List<Sprite>();
                    var allAssets = Resources.FindObjectsOfTypeAll<Sprite>();
                    for (int i = 0; i < 10; i++)
                    {
                        string targetName = "GiantShockwave_" + i;
                        Sprite found = null;
                        foreach (var s in allAssets)
                        {
                            if (s != null && s.name == targetName)
                            {
                                found = s;
                                break;
                            }
                        }
#if UNITY_EDITOR
                        if (found == null)
                        {
                            var editorAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/VFX/GiantShockwave.png") ??
                                               UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Giant/GiantShockwave.png");
                            if (editorAssets != null)
                            {
                                foreach (var a in editorAssets)
                                {
                                    if (a is Sprite sp && sp.name == targetName)
                                    {
                                        found = sp;
                                        break;
                                    }
                                }
                            }
                        }
#endif
                        if (found != null)
                        {
                            list.Add(found);
                        }
                    }
                    if (list.Count > 0)
                    {
                        animationFrames = list.ToArray();
                    }
                }
            }

            if (animationFrames != null && animationFrames.Length > 0 && spriteRenderer != null)
            {
                spriteRenderer.sprite = animationFrames[0];
            }

            UpdateFrameReach(0);
        }

        private void Update()
        {
            if (HollowHost.UI.PauseMenuController.IsPaused) return;

            // Maintain anchor to hammer position (or Giant transform if moved)
            if (anchorTransform != null)
            {
                transform.position = anchorTransform.position + anchorOffset;
            }
            else
            {
                transform.position = startPosition;
            }

            lifetimeTimer += Time.deltaTime;
            animTimer += Time.deltaTime;

            // 10-frame anchored ground surge animation
            if (animationFrames != null && animationFrames.Length > 0 && spriteRenderer != null)
            {
                int targetFrame = Mathf.FloorToInt(animTimer * animationFps);
                if (targetFrame < animationFrames.Length)
                {
                    if (targetFrame != currentFrameIndex)
                    {
                        currentFrameIndex = targetFrame;
                        spriteRenderer.sprite = animationFrames[currentFrameIndex];
                        UpdateFrameReach(currentFrameIndex);
                    }
                }
                else
                {
                    // Finished all 10 frames -> destroy
                    Destroy(gameObject);
                    return;
                }
            }

            // Electric crackling flicker effect & soft fadeout near the end
            if (spriteRenderer != null)
            {
                float flicker = Random.Range(0.92f, 1.15f);
                float baseAlpha = 1f;

                // Smooth fade during the last 0.25 seconds of lifetime
                if (lifetimeTimer >= lifetime * 0.75f)
                {
                    float t = (lifetimeTimer - (lifetime * 0.75f)) / (lifetime * 0.25f);
                    baseAlpha = Mathf.Lerp(1f, 0f, t);
                }

                spriteRenderer.color = new Color(flicker, 0.90f + Random.Range(-0.06f, 0.06f), 0.90f + Random.Range(-0.06f, 0.06f), baseAlpha);
            }

            if (lifetimeTimer >= lifetime)
            {
                Destroy(gameObject);
            }
        }

        /// <summary>
        /// Expands the BoxCollider2D from the hammer point out to the current advancing tip of the electric surge.
        /// </summary>
        private void UpdateFrameReach(int frameIndex)
        {
            if (boxCollider == null) return;

            float reach = 3.4f;
            if (frameIndex >= 0 && frameIndex < FrameReaches.Length)
            {
                reach = FrameReaches[frameIndex];
            }

            // Generous collider size (+0.25m past the visual head, 1.4m height)
            float colWidth = reach + 0.25f;
            boxCollider.size = new Vector2(colWidth, 1.4f);
            boxCollider.offset = new Vector2(colWidth * 0.5f, 0.65f);
        }

        private void OnTriggerEnter2D(Collider2D collision)
        {
            HandleCollision(collision);
        }

        private void OnTriggerStay2D(Collider2D collision)
        {
            // Also hit any enemy that steps into the active ground electricity
            HandleCollision(collision);
        }

        private void HandleCollision(Collider2D collision)
        {
            // Never hit own caster
            if (anchorTransform != null && (collision.transform == anchorTransform || collision.transform.root == anchorTransform.root))
            {
                return;
            }

            // Prevent duplicate hits on same collider (critical: was missing Contains check)
            if (hitColliders.Contains(collision))
            {
                return;
            }

            string objName = collision.gameObject.name.ToLower();

            // Ignore Ground and environment
            if (collision.gameObject.tag == "Ground" || collision.gameObject.layer == LayerMask.NameToLayer("Ground") ||
                objName.Contains("ground") || objName.Contains("square") || objName.Contains("tilemap") || objName.Contains("platform"))
            {
                return;
            }

            // Ignore knocked-down / surrendered characters (invulnerable)
            if (Combat.CharacterCollisionManager.IsKnockedDown(collision.gameObject))
            {
                return;
            }

            // Distinguish Player vs Enemy target
            var hostComp = collision.GetComponentInParent<HostController>();
            var soulComp = collision.GetComponentInParent<Soul.SoulController>();
            var needleComp = collision.GetComponentInParent<AI.NeedleAI>();
            var giantComp = collision.GetComponentInParent<AI.GiantAI>();
            var chimeComp = collision.GetComponentInParent<AI.ChimeAI>();

            bool isPlayerTarget = collision.gameObject.CompareTag("Player") ||
                (collision.transform.root != null && collision.transform.root.CompareTag("Player")) ||
                (hostComp != null && hostComp.IsPossessed) ||
                soulComp != null ||
                objName.Contains("soul");

            if (isHostileToPlayer)
            {
                // Enemy Giant cast this: must ONLY damage Player / Host!
                if (!isPlayerTarget) return;
            }
            else
            {
                // Player Giant cast this: must ONLY damage enemies!
                if (isPlayerTarget) return;
            }

            hitColliders.Add(collision);
            Debug.Log($"[GiantShockwave] Anchored Ground Surge hit {collision.gameObject.name} for {damage} damage! (HostileToPlayer: {isHostileToPlayer})");

            // Route damage to the correct component with proper priority
            if (isHostileToPlayer)
            {
                // Hitting the player/host
                if (hostComp != null && hostComp.IsPossessed) hostComp.TakeDamage(damage);
                else if (soulComp != null) soulComp.TakeDamage(damage);
                else if (hostComp != null) hostComp.TakeDamage(damage);
                else collision.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
            }
            else
            {
                // Hitting enemies — prioritize AI components since dormant HostController ignores damage
                if (needleComp != null) needleComp.TakeDamage(damage);
                else if (giantComp != null) giantComp.TakeDamage(damage);
                else if (chimeComp != null) chimeComp.TakeDamage(damage);
                else if (hostComp != null) hostComp.TakeDamage(damage);
                else collision.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
            }

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnImpactSparks(collision.bounds.center, 6);
                CombatEffects.Instance.TriggerHitStop(0.045f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (boxCollider == null) boxCollider = GetComponent<BoxCollider2D>();
            if (boxCollider != null)
            {
                Gizmos.color = new Color(1f, 0.45f, 0f, 0.85f); // نارنجی - باکس آسیب شوک‌ویو
                Gizmos.DrawWireCube(boxCollider.bounds.center, boxCollider.bounds.size);
            }
        }
    }
}

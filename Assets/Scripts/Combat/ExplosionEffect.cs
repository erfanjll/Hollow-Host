using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.CameraSystem;

namespace HollowHost.Combat
{
    /// <summary>
    /// Handles the fiery bomb spear explosion VFX, glowing shockwave blast, screen shake, and AOE blast damage.
    /// </summary>
    public class ExplosionEffect : MonoBehaviour
    {
        [Header("Explosion Settings")]
        [SerializeField] private float duration = 0.50f;
        [SerializeField] private float damage = 40f;
        [SerializeField] private float damageRadius = 2.4f;
        [SerializeField] private LayerMask targetLayers;
        [SerializeField] private string targetTag = "Player";
        [SerializeField] private bool dealDamageOnSpawn = true;
        [SerializeField] private float screenShakeMagnitude = 0.12f;
        [SerializeField] private float screenShakeDuration = 0.15f;

        private static Sprite cachedCircleSprite;
        private static Sprite GetCircleSprite()
        {
            if (cachedCircleSprite == null)
            {
                int res = 64;
                Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
                tex.filterMode = FilterMode.Bilinear;
                float center = res * 0.5f;
                float radius = res * 0.48f;

                for (int y = 0; y < res; y++)
                {
                    for (int x = 0; x < res; x++)
                    {
                        float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                        if (dist <= radius)
                        {
                            float alpha = Mathf.Clamp01(1f - (dist / radius));
                            alpha = Mathf.Pow(alpha, 0.7f); // smooth radial falloff
                            tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                        }
                        else
                        {
                            tex.SetPixel(x, y, Color.clear);
                        }
                    }
                }
                tex.Apply();
                cachedCircleSprite = Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), 100f);
            }
            return cachedCircleSprite;
        }

        private static Sprite[] smokeSprites;
        private static Sprite[] GetSmokeSprites()
        {
            if (smokeSprites == null || smokeSprites.Length < 5)
            {
                var resSprites = Resources.LoadAll<Sprite>("Effects/Explosion_5Frames");
                if (resSprites != null && resSprites.Length >= 5)
                {
                    var list = new List<Sprite>(resSprites);
                    list.Sort((a, b) => string.Compare(a.name, b.name));
                    smokeSprites = list.ToArray();
                }

#if UNITY_EDITOR
                if (smokeSprites == null || smokeSprites.Length < 5)
                {
                    var all = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Effects/Explosion_5Frames.png");
                    var list = new List<Sprite>();
                    if (all != null)
                    {
                        foreach (var obj in all)
                        {
                            if (obj is Sprite sp) list.Add(sp);
                        }
                    }
                    list.Sort((a, b) => string.Compare(a.name, b.name));
                    if (list.Count >= 5)
                    {
                        smokeSprites = list.ToArray();
                    }
                }
#endif
            }
            return smokeSprites;
        }

        private void Start()
        {
            if (targetLayers == 0)
            {
                targetLayers = ~0; // Include all layers so explosion detection never misses targets
            }

            // Screen Shake & HitStop
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(screenShakeDuration, screenShakeMagnitude);
            }

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.TriggerHitStop(0.06f);
                CombatEffects.Instance.SpawnDustPuff(transform.position, 1.8f);
            }

            // Ensure SpriteRenderer renders with sortingOrder = 35 (in front of characters)
            SpriteRenderer sr = GetComponent<SpriteRenderer>();
            if (sr == null)
            {
                sr = gameObject.AddComponent<SpriteRenderer>();
            }
            sr.sortingOrder = 35;

            // If Animator is missing, drive the 5-frame smoky explosion via coroutine
            Animator anim = GetComponent<Animator>();
            if (anim == null)
            {
                StartCoroutine(AnimateSmokeFrames(sr));
            }

            SpawnEmberBurst();

            // AOE Damage
            if (dealDamageOnSpawn)
            {
                ApplyAoeDamage();
            }

            Destroy(gameObject, duration);
        }

        public void Initialize(float aoeDamage, float radius, string damageTag)
        {
            damage = aoeDamage;
            damageRadius = radius;
            targetTag = damageTag;
        }

        private IEnumerator AnimateSmokeFrames(SpriteRenderer sr)
        {
            Sprite[] frames = GetSmokeSprites();
            if (frames != null && frames.Length > 0)
            {
                float[] delays = new float[] { 0.08f, 0.10f, 0.12f, 0.10f, 0.10f };
                for (int i = 0; i < frames.Length && i < delays.Length; i++)
                {
                    if (sr != null) sr.sprite = frames[i];
                    yield return new WaitForSeconds(delays[i]);
                }
            }
        }

        private void SpawnEmberBurst()
        {
            int emberCount = 14;
            for (int i = 0; i < emberCount; i++)
            {
                GameObject ember = new GameObject("ExplosionEmber");
                ember.transform.position = transform.position;
                ember.transform.SetParent(transform);

                SpriteRenderer sr = ember.AddComponent<SpriteRenderer>();
                sr.sprite = GetCircleSprite();
                sr.sortingOrder = 37;
                sr.color = Random.value > 0.5f ? new Color(1f, 0.8f, 0.2f, 1f) : new Color(1f, 0.3f, 0.05f, 1f);

                float size = Random.Range(0.12f, 0.26f);
                ember.transform.localScale = Vector3.one * size;

                float angle = (i / (float)emberCount) * 360f + Random.Range(-15f, 15f);
                float rad = angle * Mathf.Deg2Rad;
                float speed = Random.Range(4.5f, 8.5f);
                Vector2 velocity = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * speed;

                StartCoroutine(AnimateEmber(ember, sr, velocity));
            }
        }

        private IEnumerator AnimateEmber(GameObject ember, SpriteRenderer sr, Vector2 velocity)
        {
            float life = Random.Range(0.25f, 0.45f);
            float elapsed = 0f;
            Color startColor = sr.color;

            while (elapsed < life && ember != null)
            {
                elapsed += Time.deltaTime;
                ember.transform.position += (Vector3)velocity * Time.deltaTime;
                velocity *= 0.88f; // Air resistance

                float t = elapsed / life;
                sr.color = new Color(startColor.r, startColor.g * (1f - t), startColor.b * (1f - t), 1f - t);
                yield return null;
            }

            if (ember != null) Destroy(ember);
        }

        private void ApplyAoeDamage()
        {
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, damageRadius, targetLayers);
            HashSet<GameObject> damagedRoots = new HashSet<GameObject>();

            foreach (var hit in hits)
            {
                if (hit == null) continue;

                var targetHost = hit.GetComponentInParent<Host.HostController>();
                var targetSoul = hit.GetComponentInParent<Soul.SoulController>();
                var targetNeedle = hit.GetComponentInParent<AI.NeedleAI>();
                var targetGiant = hit.GetComponentInParent<AI.GiantAI>();
                var targetChime = hit.GetComponentInParent<AI.ChimeAI>();

                bool isChar = targetHost != null || targetSoul != null || targetNeedle != null || targetGiant != null || targetChime != null;
                if (!isChar && hit.isTrigger) continue;

                // Identify root object to prevent duplicate hits from multiple colliders on same character
                GameObject rootObj = hit.transform.root.gameObject;
                if (damagedRoots.Contains(rootObj)) continue;

                if (CharacterCollisionManager.IsKnockedDown(hit.gameObject) || (targetHost != null && targetHost.IsKnockedDown)) continue;

                // Target filtering and priority damage routing
                if (targetTag == "Enemy")
                {
                    bool isEnemy = (targetHost != null && !targetHost.IsPossessed) || targetNeedle != null || targetGiant != null || targetChime != null || hit.CompareTag("Enemy") || rootObj.CompareTag("Enemy");
                    if (!isEnemy) continue;

                    damagedRoots.Add(rootObj);

                    // When targeting enemies, prioritize AI components first since dormant HostController ignores damage on unpossessed hosts!
                    var targetBoss = hit.GetComponentInParent<AI.BossAI>() ?? hit.GetComponent<AI.BossAI>();
                    if (targetBoss != null) targetBoss.TakeDamage(damage);
                    else if (targetNeedle != null) targetNeedle.TakeDamage(damage);
                    else if (targetGiant != null) targetGiant.TakeDamage(damage);
                    else if (targetChime != null) targetChime.TakeDamage(damage);
                    else if (targetHost != null && !targetHost.IsPossessed) targetHost.TakeDamage(damage);
                    else hit.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
                }
                else // targetTag == "Player"
                {
                    bool isPlayer = (targetHost != null && targetHost.IsPossessed) || targetSoul != null || hit.CompareTag("Player") || rootObj.CompareTag("Player");
                    if (!isPlayer) continue;

                    damagedRoots.Add(rootObj);

                    if (targetHost != null && targetHost.IsPossessed) targetHost.TakeDamage(damage);
                    else if (targetSoul != null) targetSoul.TakeDamage(damage);
                    else hit.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, damageRadius);
        }
    }
}

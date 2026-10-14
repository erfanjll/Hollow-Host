using System.Collections;
using UnityEngine;

namespace HollowHost.Combat
{
    /// <summary>
    /// Central manager for high-impact combat juice:
    /// - HitStop (Micro-freeze on weapon contact)
    /// - Damage Flash (Sprite flash on taking damage)
    /// - Impact Sparks (Red sparks bursting on contact)
    /// - Ground Dust (Dust kickups on dash / heavy step / hammer slam)
    /// </summary>
    public class CombatEffects : MonoBehaviour
    {
        private static CombatEffects instance;
        public static CombatEffects Instance
        {
            get
            {
                if (instance == null)
                {
                    GameObject go = new GameObject("CombatEffects_Manager");
                    instance = go.AddComponent<CombatEffects>();
                    DontDestroyOnLoad(go);
                }
                return instance;
            }
        }

        private Coroutine activeHitStopRoutine;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
        }

        /// <summary>
        /// Micro-freezes time for a fraction of a second to give attacks bone-crushing weight.
        /// Light attacks: ~0.04s - 0.05s
        /// Heavy attacks / Hammer slams: ~0.08s - 0.10s
        /// </summary>
        public void TriggerHitStop(float duration = 0.05f)
        {
            if (activeHitStopRoutine != null)
            {
                StopCoroutine(activeHitStopRoutine);
                Time.timeScale = 1f;
            }
            activeHitStopRoutine = StartCoroutine(HitStopRoutine(duration));
        }

        private IEnumerator HitStopRoutine(float duration)
        {
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(duration);
            Time.timeScale = 1f;
            activeHitStopRoutine = null;
        }

        /// <summary>
        /// Flashes the target SpriteRenderer bright white/crimson for duration, then restores original color.
        /// </summary>
        public void TriggerDamageFlash(SpriteRenderer sr, Color flashColor = default, float duration = 0.08f)
        {
            if (sr == null) return;
            if (flashColor == default) flashColor = new Color(1f, 0.35f, 0.35f, 1f); // Neon red flash

            StartCoroutine(DamageFlashRoutine(sr, flashColor, duration));
        }

        private IEnumerator DamageFlashRoutine(SpriteRenderer sr, Color flashColor, float duration)
        {
            Color original = sr.color;
            sr.color = flashColor;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (sr != null)
            {
                sr.color = original;
            }
        }

        /// <summary>
        private static Sprite cachedParticleSprite;
        private static Sprite GetParticleSprite()
        {
            if (cachedParticleSprite == null)
            {
                Texture2D tex = Texture2D.whiteTexture;
                cachedParticleSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            return cachedParticleSprite;
        }

        /// <summary>
        /// Spawns a sharp crimson impact spark burst at the hit point.
        /// </summary>
        public void SpawnImpactSparks(Vector3 position, int count = 4)
        {
            for (int i = 0; i < count; i++)
            {
                GameObject spark = new GameObject("ImpactSpark");
                spark.transform.position = position;

                SpriteRenderer sr = spark.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 25;
                sr.color = new Color(1f, 0.2f, 0.2f, 1f);
                sr.sprite = GetParticleSprite();

                spark.transform.localScale = Vector3.one * Random.Range(0.08f, 0.16f);

                // Random burst velocity
                float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                float speed = Random.Range(4f, 9f);
                Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;

                StartCoroutine(AnimateSpark(spark, sr, vel));
            }
        }

        private IEnumerator AnimateSpark(GameObject spark, SpriteRenderer sr, Vector2 velocity)
        {
            float lifetime = Random.Range(0.12f, 0.20f);
            float elapsed = 0f;
            Color startCol = sr.color;

            while (elapsed < lifetime)
            {
                elapsed += Time.deltaTime;
                spark.transform.position += (Vector3)velocity * Time.deltaTime;
                velocity *= 0.88f; // drag

                float a = Mathf.Lerp(1f, 0f, elapsed / lifetime);
                sr.color = new Color(startCol.r, startCol.g, startCol.b, a);
                yield return null;
            }

            Destroy(spark);
        }

        /// <summary>
        /// Spawns a fast dust puff at ground level (for dash, heavy step, or hammer slam).
        /// </summary>
        public void SpawnDustPuff(Vector3 position, float scale = 1.0f)
        {
            int particles = 3;
            for (int i = 0; i < particles; i++)
            {
                GameObject dust = new GameObject("GroundDust");
                dust.transform.position = position + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0f, 0.15f), 0f);

                SpriteRenderer sr = dust.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 8;
                sr.color = new Color(0.75f, 0.72f, 0.70f, 0.65f); // Soft ground dust gray
                sr.sprite = GetParticleSprite();

                dust.transform.localScale = Vector3.one * (Random.Range(0.12f, 0.22f) * scale);

                Vector2 vel = new Vector2(Random.Range(-1.5f, 1.5f), Random.Range(1.0f, 2.8f));
                StartCoroutine(AnimateDust(dust, sr, vel));
            }
        }

        private IEnumerator AnimateDust(GameObject dust, SpriteRenderer sr, Vector2 velocity)
        {
            float lifetime = 0.25f;
            float elapsed = 0f;
            Color startCol = sr.color;
            Vector3 startScale = dust.transform.localScale;

            while (elapsed < lifetime)
            {
                elapsed += Time.deltaTime;
                dust.transform.position += (Vector3)velocity * Time.deltaTime;
                velocity = Vector2.Lerp(velocity, Vector2.zero, Time.deltaTime * 6f);

                float t = elapsed / lifetime;
                float a = Mathf.Lerp(startCol.a, 0f, t);
                sr.color = new Color(startCol.r, startCol.g, startCol.b, a);
                dust.transform.localScale = Vector3.Lerp(startScale, startScale * 1.5f, t);
                yield return null;
            }

            Destroy(dust);
        }
    }
}

using System.Collections;
using UnityEngine;
using HollowHost.Combat;
using HollowHost.CameraSystem;
using HollowHost.Host;
using HollowHost.Soul;

namespace HollowHost.AI
{
    /// <summary>
    /// صاعقه آسمانی باس (Boss Lightning Strike from Sky):
    /// ۱. فاز تلگراف و هشدار: ایجاد حلقه جادویی و جرقه روی زمین در نقطه پلیر به مدت مشخص (برای فرصت فرار پلیر)
    /// ۲. شلیک صاعقه آسمانی: فرود برق‌آسای رعد و برق چندشاخه از آسمان به زمین با شیک دوربین و افکت‌های ضربه
    /// ۳. اعمال دمیج به کاراکتر تسخیر شده یا روح در صورت حضور در محدوده
    /// </summary>
    public class BossLightningStrike : MonoBehaviour
    {
        [Header("Damage & Radius")]
        [SerializeField] private float damage = 50f;
        [SerializeField] private float strikeRadius = 2.2f;
        [SerializeField] private LayerMask targetLayers = ~0;

        [Header("Telegraph & Timing")]
        [SerializeField] private float telegraphDuration = 1.1f;
        [SerializeField] private float strikeDuration = 0.22f;

        [Header("Skill Drain (Phase 2)")]
        [SerializeField] private bool drainSkillOnHit = false;
        [SerializeField] private float skillDrainDuration = 3.5f;

        [Header("Visual Colors")]
        [SerializeField] private Color telegraphColor = new Color(1f, 0.25f, 0.25f, 0.85f);
        [SerializeField] private Color boltCoreColor = Color.white;
        [SerializeField] private Color boltGlowColor = new Color(0.45f, 0.85f, 1f, 1f);

        private SpriteRenderer telegraphRune;
        private LineRenderer boltRenderer;

        public static BossLightningStrike Create(Vector3 groundPosition, float damage, float radius, float telegraphDelay, LayerMask layers, bool drainSkill = false, float drainDuration = 3.5f)
        {
            GameObject go = new GameObject("BossLightningStrike");
            go.transform.position = groundPosition;

            BossLightningStrike strike = go.AddComponent<BossLightningStrike>();
            strike.damage = damage;
            strike.strikeRadius = radius;
            strike.telegraphDuration = telegraphDelay;
            strike.targetLayers = layers;
            strike.drainSkillOnHit = drainSkill;
            strike.skillDrainDuration = drainDuration;

            return strike;
        }

        private void Start()
        {
            StartCoroutine(ExecuteStrikeRoutine());
        }

        private IEnumerator ExecuteStrikeRoutine()
        {
            // --- فاز ۱: ایجاد دایره هشدار و تلگراف روی زمین (فرصت فرار پلیر) ---
            GameObject runeObj = new GameObject("TelegraphRune");
            runeObj.transform.SetParent(transform);
            runeObj.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            runeObj.transform.localScale = new Vector3(strikeRadius * 1.8f, strikeRadius * 0.9f, 1f);

            telegraphRune = runeObj.AddComponent<SpriteRenderer>();
            telegraphRune.sortingOrder = 4;
            telegraphRune.color = telegraphColor;

            Sprite runeSprite = null;
#if UNITY_EDITOR
            runeSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/HostSelectRune.png");
            if (runeSprite == null)
            {
                runeSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/SoulPossessRune.png");
            }
#endif
            if (runeSprite != null)
            {
                telegraphRune.sprite = runeSprite;
            }

            float elapsed = 0f;
            Vector3 baseScale = runeObj.transform.localScale;

            while (elapsed < telegraphDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / telegraphDuration);

                // پالس سریع هشدار و افزایش درخشش
                float pulse = 0.6f + 0.4f * Mathf.Sin(elapsed * 18f);
                Color c = Color.Lerp(telegraphColor, Color.white, t * 0.4f);
                c.a = pulse;
                telegraphRune.color = c;

                // انقباض ملایم برای نمایش زمان برخورد
                float scaleMod = 1f + (1f - t) * 0.25f;
                runeObj.transform.localScale = baseScale * scaleMod;

                // هر چند فریم یک جرقه هشدار
                if (Random.value < 0.25f && CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 0.3f, 2);
                }

                yield return null;
            }

            // پاک‌سازی تلگراف قبل از اصابت صاعقه
            if (runeObj != null) Destroy(runeObj);

            // --- فاز ۲: فرود صاعقه چندشاخه از آسمان به زمین ---
            GameObject boltObj = new GameObject("LightningBolt");
            boltObj.transform.SetParent(transform);
            boltObj.transform.localPosition = Vector3.zero;

            boltRenderer = boltObj.AddComponent<LineRenderer>();
            boltRenderer.sortingOrder = 22;
            boltRenderer.useWorldSpace = true;
            boltRenderer.startWidth = 0.32f;
            boltRenderer.endWidth = 0.45f;
            boltRenderer.startColor = boltCoreColor;
            boltRenderer.endColor = boltGlowColor;

            Material lineMat = new Material(Shader.Find("Sprites/Default"));
            boltRenderer.material = lineMat;

            // ایجاد مسیر زیگ‌زاگی طبیعی صاعقه از آسمان (Y + 14) به زمین
            Vector3 startPos = transform.position + new Vector3(Random.Range(-0.5f, 0.5f), 14f, 0f);
            Vector3 endPos = transform.position;
            int segments = 12;
            boltRenderer.positionCount = segments;

            for (int i = 0; i < segments; i++)
            {
                float frac = (float)i / (segments - 1);
                Vector3 p = Vector3.Lerp(startPos, endPos, frac);
                if (i > 0 && i < segments - 1)
                {
                    float jitterX = (Mathf.PerlinNoise(i * 1.5f, Time.time * 10f) - 0.5f) * 1.2f;
                    p.x += jitterX;
                }
                boltRenderer.SetPosition(i, p);
            }

            // افکت‌های صوتی و بصری اصابت صاعقه به زمین
            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 0.6f, 22);
                CombatEffects.Instance.SpawnDustPuff(transform.position, 2.2f);
                CombatEffects.Instance.TriggerHitStop(0.08f);
            }

            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(0.35f, 0.22f);
            }

            // --- فاز ۳: اعمال دمیج به پلیر در محدوده شعاع صاعقه ---
            Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, strikeRadius, targetLayers);
            bool playerHit = false;

            foreach (var col in hits)
            {
                if (col == null) continue;

                var host = col.GetComponentInParent<HostController>() ?? col.GetComponent<HostController>();
                var soul = col.GetComponentInParent<SoulController>() ?? col.GetComponent<SoulController>();

                if (host != null && host.IsPossessed && !host.IsKnockedDown)
                {
                    playerHit = true;
                    host.TakeDamage(damage);
                    if (drainSkillOnHit)
                    {
                        host.DrainSkill(skillDrainDuration);
                    }
                    Debug.Log($"<color=yellow>[BossLightning] Lightning STRUCK possessed host {host.HostName} for {damage} damage!</color>");
                }
                else if (soul != null)
                {
                    playerHit = true;
                    soul.TakeDamage(damage);
                    Debug.Log($"<color=yellow>[BossLightning] Lightning STRUCK soul for {damage} damage!</color>");
                }
                else if (col.CompareTag("Player") || (col.attachedRigidbody != null && col.attachedRigidbody.CompareTag("Player")))
                {
                    playerHit = true;
                    col.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
                    if (drainSkillOnHit)
                    {
                        col.SendMessageUpwards("DrainSkill", skillDrainDuration, SendMessageOptions.DontRequireReceiver);
                    }
                    Debug.Log($"<color=yellow>[BossLightning] Lightning STRUCK Player tag object {col.name} for {damage} damage!</color>");
                }
            }

            if (playerHit && CombatEffects.Instance != null)
            {
                CombatEffects.Instance.TriggerHitStop(0.12f);
            }

            // نوسان خط رعد و برق برای چند فریم
            float boltElapsed = 0f;
            while (boltElapsed < strikeDuration)
            {
                boltElapsed += Time.deltaTime;
                boltRenderer.startWidth = Random.Range(0.20f, 0.45f);
                boltRenderer.endWidth = Random.Range(0.35f, 0.60f);
                yield return null;
            }

            Destroy(gameObject);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.7f);
            Gizmos.DrawWireSphere(transform.position, strikeRadius);
        }
    }
}

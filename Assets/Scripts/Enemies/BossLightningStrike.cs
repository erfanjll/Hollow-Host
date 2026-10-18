using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.Combat;
using HollowHost.CameraSystem;
using HollowHost.Host;
using HollowHost.Soul;

namespace HollowHost.AI
{
    /// <summary>
    /// صاعقه آسمانی سرخ باس (Boss Red Celestial Lightning Strike):
    /// ۱. فاز تلگراف مینیاتوری سرخ در کنار پای پلیر:
    ///    - سایز دقیقاً مطابق نشانگر تسخیر کاراکتر (کلید E): رونی بیضوی و جمع‌وجور (1.35x, 0.45y)
    ///    - رنگ زرشکی/قرمز خونی الکتریکی درخشان
    ///    - در ابتدا رتیکل هشدار دقیقاً روی سطح زمین پای پلیر را تعقیب می‌کند
    ///    - در لحظه آخر (Lock Phase) روی زمین قفل شده و با تپش سریع هشدار فرار می‌دهد
    /// ۲. شلیک صاعقه سرخ طبیعی ۱۶ فریمی با کیفیت اولترا:
    ///    - توالی ۱۶ فریمی فرود صاعقه سرخ از آسمان به زمین با انشعابات پلاسمای سرکش
    ///    - لحظه انفجار برگشتی (Return Stroke Explosion) در فریم ۸ با لرزش دوربین، ترقه‌ها و هیت‌استاپ
    ///    - بدون هیچ‌گونه سطح مربعی یا کات خوردگی روی زمین
    /// </summary>
    public class BossLightningStrike : MonoBehaviour
    {
        [Header("Damage & Radius")]
        [SerializeField] private float damage = 40f;
        [SerializeField] private float strikeRadius = 2.2f;
        [SerializeField] private LayerMask targetLayers = ~0;
        [SerializeField] private LayerMask groundLayers = ~0;

        [Header("Telegraph & Timing")]
        [Tooltip("مدت زمان ماندگاری نشانگر هشدار روی زمین و فرصت فرار بازیکن (ثانیه)")]
        [SerializeField] private float telegraphDuration = 1.25f;
        [Tooltip("آیا نشانگر در پوزیشن اولیه قفل باشد و پلیر را تعقیب نکند؟ (همواره روشن جهت امکان فرار پلیر)")]
        [SerializeField] private bool lockInitialPosition = true;
        [Tooltip("آیا نشانگر تلگراف دارای انیمیشن (تپش، پالس نوری، تغییر سایز و جرقه‌ها) باشد یا کاملاً بدون انیمیشن و استاتیک باشد؟")]
        [SerializeField] private bool animatedTelegraph = true;
        [SerializeField] private float animationFps = 22f;

        [Header("Render Order & Layers (لایه و ترتیب رندر)")]
        [Tooltip("آیا رعد و برق در جلوی کاراکترها رندر شود؟ (اگر تیک بخورد، صاعقه با Sorting Order بالاتر، جلوتر از همه کاراکترها و باس رندر می‌شود)")]
        [SerializeField] private bool renderInFrontOfCharacters = true;
        [Tooltip("ترتیب رندر (Sorting Order) صاعقه هنگام نمایش در جلوی کاراکترها (پیش‌فرض ۵۰ - بالاتر از باس و هاست‌ها)")]
        [SerializeField] private int sortingOrderInFront = 50;
        [Tooltip("ترتیب رندر (Sorting Order) صاعقه هنگام نمایش در پشت کاراکترها (پیش‌فرض ۸ - پشت کاراکترها)")]
        [SerializeField] private int sortingOrderBehind = 8;
        [Tooltip("نام Sorting Layer رعد و برق")]
        [SerializeField] private string sortingLayerName = "Default";
        [Tooltip("آیا نشانگر تلگراف روی زمین هم در جلوی کاراکترها رندر شود؟")]
        [SerializeField] private bool telegraphInFront = false;
        [Tooltip("ترتیب رندر نشانگر تلگراف روی زمین وقتی جلو است")]
        [SerializeField] private int telegraphSortingOrderFront = 35;
        [Tooltip("ترتیب رندر نشانگر تلگراف روی زمین وقتی پشت است")]
        [SerializeField] private int telegraphSortingOrderBehind = 6;

        public bool RenderInFrontOfCharacters { get => renderInFrontOfCharacters; set => renderInFrontOfCharacters = value; }
        public int SortingOrderInFront { get => sortingOrderInFront; set => sortingOrderInFront = value; }
        public int SortingOrderBehind { get => sortingOrderBehind; set => sortingOrderBehind = value; }
        public string SortingLayerName { get => sortingLayerName; set => sortingLayerName = value; }
        public bool TelegraphInFront { get => telegraphInFront; set => telegraphInFront = value; }

        [Header("Skill Drain (Phase 2)")]
        [SerializeField] private bool drainSkillOnHit = false;
        [SerializeField] private float skillDrainDuration = 3.5f;

        [Header("Visual Sprites")]
        [SerializeField] private Sprite telegraphSprite;
        [SerializeField] private Sprite[] animationFrames;

        private Transform targetTransform;
        private Vector3 lockedGroundPosition;
        private bool isLocked = false;

        public static BossLightningStrike Create(
            Transform target,
            Vector3 initialGroundPos,
            float damage,
            float radius,
            float telegraphDelay,
            LayerMask layers,
            bool drainSkill = false,
            float drainDuration = 3.5f,
            bool animated = true,
            bool inFront = true,
            int orderFront = 50,
            string sortLayer = "Default",
            bool telegraphFront = false,
            GameObject customPrefab = null)
        {
            GameObject prefab = customPrefab;
            if (prefab == null)
            {
                prefab = Resources.Load<GameObject>("Effects/BossLightningStrike");
            }
#if UNITY_EDITOR
            if (prefab == null)
            {
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Effects/BossLightningStrike.prefab");
            }
#endif
            GameObject go;
            BossLightningStrike strike;
            if (prefab != null)
            {
                go = Instantiate(prefab, initialGroundPos, Quaternion.identity);
                strike = go.GetComponent<BossLightningStrike>();
            }
            else
            {
                go = new GameObject("BossLightningStrike");
                go.transform.position = initialGroundPos;
                strike = go.AddComponent<BossLightningStrike>();
            }

            strike.targetTransform = target;
            strike.damage = damage;
            strike.strikeRadius = radius;
            strike.telegraphDuration = telegraphDelay;
            strike.targetLayers = (layers.value != 0) ? layers : (LayerMask)(~0);
            strike.drainSkillOnHit = drainSkill;
            strike.skillDrainDuration = drainDuration;
            strike.animatedTelegraph = animated;
            strike.renderInFrontOfCharacters = inFront;
            strike.sortingOrderInFront = orderFront;
            if (!string.IsNullOrEmpty(sortLayer)) strike.sortingLayerName = sortLayer;
            strike.telegraphInFront = telegraphFront;

            return strike;
        }

        public static BossLightningStrike Create(
            Vector3 groundPosition,
            float damage,
            float radius,
            float telegraphDelay,
            LayerMask layers,
            bool drainSkill = false,
            float drainDuration = 3.5f,
            bool animated = true,
            bool inFront = true,
            int orderFront = 50,
            string sortLayer = "Default",
            bool telegraphFront = false,
            GameObject customPrefab = null)
        {
            return Create(null, groundPosition, damage, radius, telegraphDelay, layers, drainSkill, drainDuration, animated, inFront, orderFront, sortLayer, telegraphFront, customPrefab);
        }

        private void Awake()
        {
            LoadSpritesIfNeeded();
        }

        private void Start()
        {
            StartCoroutine(ExecuteStrikeSequenceRoutine());
        }

        private void LoadSpritesIfNeeded()
        {
            if (telegraphSprite == null)
            {
                telegraphSprite = Resources.Load<Sprite>("Sprites/BOSS/Lightning/BossLightningTelegraphRed") ??
                                  Resources.Load<Sprite>("Sprites/BOSS/Lightning/BossLightningTelegraph");
#if UNITY_EDITOR
                if (telegraphSprite == null)
                {
                    telegraphSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/BOSS/Lightning/BossLightningTelegraphRed.png") ??
                                      UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/HostSelectRune.png");
                }
#endif
            }

            if (animationFrames == null || animationFrames.Length < 16)
            {
                var framesList = new List<Sprite>();
                for (int i = 0; i < 16; i++)
                {
                    var sp = Resources.Load<Sprite>($"Sprites/BOSS/Lightning/BossLightning_{i}");
                    if (sp != null)
                    {
                        framesList.Add(sp);
                    }
                }

                if (framesList.Count == 16)
                {
                    animationFrames = framesList.ToArray();
                }
                else
                {
                    // Fallback to Resources sheet
                    var allSheetSprites = Resources.LoadAll<Sprite>("Sprites/BOSS/Lightning/BossLightningSheet");
                    if (allSheetSprites != null && allSheetSprites.Length >= 16)
                    {
                        framesList.Clear();
                        for (int i = 0; i < 16; i++)
                        {
                            string frameName = "BossLightning_" + i;
                            foreach (var sp in allSheetSprites)
                            {
                                if (sp != null && sp.name == frameName)
                                {
                                    framesList.Add(sp);
                                    break;
                                }
                            }
                        }
                        if (framesList.Count == 16)
                        {
                            animationFrames = framesList.ToArray();
                        }
                    }

#if UNITY_EDITOR
                    if (animationFrames == null || animationFrames.Length < 16)
                    {
                        framesList.Clear();
                        for (int i = 0; i < 16; i++)
                        {
                            var sp = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Sprites/BOSS/Lightning/BossLightning_{i}.png");
                            if (sp != null)
                            {
                                framesList.Add(sp);
                            }
                        }

                        if (framesList.Count == 16)
                        {
                            animationFrames = framesList.ToArray();
                        }
                        else
                        {
                            // Fallback to sliced sheet
                            var allAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/BOSS/Lightning/BossLightningSheet.png");
                            framesList.Clear();
                            for (int i = 0; i < 16; i++)
                            {
                                string frameName = "BossLightning_" + i;
                                foreach (var a in allAssets)
                                {
                                    if (a is Sprite sp && sp.name == frameName)
                                    {
                                        framesList.Add(sp);
                                        break;
                                    }
                                }
                            }
                            if (framesList.Count == 16)
                            {
                                animationFrames = framesList.ToArray();
                            }
                        }
                    }
#endif
                }
            }
        }

        /// <summary>
        /// تشخیص دقیق پوزیشن سطح زمین در کنار پای پلیر
        /// </summary>
        public Vector3 ResolveFeetPosition(Transform target)
        {
            if (target == null) return transform.position;

            Vector3 pos = target.position;

            // ۱. بررسی انتهای پایینی کولایدر پلیر
            Collider2D col = target.GetComponentInChildren<Collider2D>();
            if (col != null)
            {
                pos.y = col.bounds.min.y;
            }

            // ۲. ری‌کست به سمت پایین برای پیدا کردن سطح دقیق زمین
            Vector2 rayOrigin = new Vector2(pos.x, pos.y + 0.45f);
            RaycastHit2D[] hits = Physics2D.RaycastAll(rayOrigin, Vector2.down, 5.0f);
            float bestY = pos.y;
            bool foundGround = false;

            foreach (var hit in hits)
            {
                if (hit.collider != null && !hit.collider.isTrigger &&
                    !hit.collider.transform.IsChildOf(target) &&
                    !hit.collider.transform.IsChildOf(transform) &&
                    !hit.collider.CompareTag("Player") &&
                    !hit.collider.CompareTag("Enemy"))
                {
                    bestY = hit.point.y;
                    foundGround = true;
                    break;
                }
            }

            if (foundGround)
            {
                pos.y = bestY;
            }

            return pos;
        }

        private IEnumerator ExecuteStrikeSequenceRoutine()
        {
            // ۱. ثبت و قفل فوری پوزیشن اولیه پلیر روی زمین بدون تعقیب
            lockedGroundPosition = (targetTransform != null) ? ResolveFeetPosition(targetTransform) : transform.position;
            transform.position = lockedGroundPosition;
            isLocked = true;

            // --- فاز ۱: ایجاد نشانگر مینیاتوری سرخ در محل اولیه پای پلیر (مشابه نشانگر تسخیر با کلید E) ---
            GameObject runeObj = new GameObject("TelegraphRune");
            runeObj.transform.SetParent(transform);
            runeObj.transform.localPosition = new Vector3(0f, 0.03f, 0f);

            // مقیاس بیضوی جمع‌وجور دقیقاً مطابق سایز رونی تسخیر کاراکتر در هاست کنترلر (1.35x, 0.45y)
            Vector3 baseScale = new Vector3(1.35f, 0.45f, 1f);
            runeObj.transform.localScale = baseScale;

            SpriteRenderer telegraphRune = runeObj.AddComponent<SpriteRenderer>();
            int telegraphOrder = telegraphInFront ? telegraphSortingOrderFront : telegraphSortingOrderBehind;
            telegraphRune.sortingOrder = telegraphOrder;
            if (!string.IsNullOrEmpty(sortingLayerName))
            {
                telegraphRune.sortingLayerName = sortingLayerName;
            }
            // رنگ سرخ آتشین/زرشکی درخشان
            telegraphRune.color = new Color(1f, 0.15f, 0.2f, 0.90f);

            if (telegraphSprite != null)
            {
                telegraphRune.sprite = telegraphSprite;
            }

            float elapsed = 0f;

            // شمارش معکوس کول‌داون تلگراف جهت فرار پلیر از نشانگر
            while (elapsed < telegraphDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / telegraphDuration);

                // پوزیشن نشانگر همواره در پوزیشن اولیه ثابت و قفل می‌ماند و پلیر را تعقیب نمی‌کند
                transform.position = lockedGroundPosition;

                if (animatedTelegraph)
                {
                    // حالت با انیمیشن: تپش فزاینده، تغییر رنگ متناوب به سفید، پالس سایز و جرقه‌های هشدار
                    float flashSpeed = Mathf.Lerp(12f, 36f, progress);
                    float flash = 0.5f + 0.5f * Mathf.Sin(elapsed * flashSpeed);
                    Color flashCol = Color.Lerp(new Color(1f, 0.15f, 0.2f, 0.85f), Color.white, flash * progress);
                    telegraphRune.color = flashCol;

                    float pulseScale = 1f + 0.08f * Mathf.Sin(elapsed * flashSpeed);
                    runeObj.transform.localScale = baseScale * pulseScale;

                    if (progress > 0.45f && Random.value < 0.35f && CombatEffects.Instance != null)
                    {
                        CombatEffects.Instance.SpawnImpactSparks(lockedGroundPosition + Vector3.up * 0.15f, 2);
                    }
                }
                else
                {
                    // حالت بدون انیمیشن: کاملاً ثابت، بدون تپش، بدون تغییر اندازه و بدون جرقه
                    telegraphRune.color = new Color(1f, 0.15f, 0.2f, 0.90f);
                    runeObj.transform.localScale = baseScale;
                }

                yield return null;
            }

            // پاک‌سازی نشانگر تلگراف
            if (runeObj != null)
            {
                Destroy(runeObj);
            }

            // --- فاز ۲: انیمیشن ۱۶ فریمی صاعقه سرخ آسمانی ---
            yield return StartCoroutine(PlayLightningAnimationRoutine(lockedGroundPosition));

            // پایان چرخه و حذف ابجکت صاعقه
            Destroy(gameObject);
        }

        private IEnumerator PlayLightningAnimationRoutine(Vector3 strikePos)
        {
            transform.position = strikePos;

            GameObject boltObj = new GameObject("LightningBoltSprite");
            boltObj.transform.SetParent(transform);
            boltObj.transform.position = strikePos;

            SpriteRenderer boltSr = boltObj.AddComponent<SpriteRenderer>();
            int boltOrder = renderInFrontOfCharacters ? sortingOrderInFront : sortingOrderBehind;
            boltSr.sortingOrder = boltOrder;
            if (!string.IsNullOrEmpty(sortingLayerName))
            {
                boltSr.sortingLayerName = sortingLayerName;
            }
            boltSr.color = Color.white;

            int frameCount = (animationFrames != null) ? animationFrames.Length : 0;
            float frameInterval = 1f / Mathf.Max(5f, animationFps);

            bool damageApplied = false;

            if (frameCount >= 16)
            {
                for (int i = 0; i < frameCount; i++)
                {
                    boltSr.sprite = animationFrames[i];

                    // لحظه برخورد اصلی صاعقه برگشتی سرخ (Return Stroke Explosion) در فریم ۸
                    if (i == 8 && !damageApplied)
                    {
                        damageApplied = true;
                        TriggerStrikeImpact(strikePos);
                        HollowHost.Audio.GameAudioManager.PlayBossLightningStrike(strikePos);
                    }

                    yield return new WaitForSeconds(frameInterval);
                }
            }
            else
            {
                // حالت فال‌بک
                TriggerStrikeImpact(strikePos);
                HollowHost.Audio.GameAudioManager.PlayBossLightningStrike(strikePos);
                yield return new WaitForSeconds(0.4f);
            }

            if (boltObj != null)
            {
                Destroy(boltObj);
            }
        }

        private void TriggerStrikeImpact(Vector3 strikePos)
        {
            // ۱. لرزش شدید دوربین
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(0.42f, 0.25f);
            }

            // ۲. جرقه‌های انفجاری سرخ در نقطه برخورد (ترکیدن بدون ذرات مربعی داکت)
            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnImpactSparks(strikePos + Vector3.up * 0.4f, 28);
                CombatEffects.Instance.TriggerHitStop(0.10f);
            }

            // ۳. اعمال دمیج و تخلیه اسکیل در شعاع مشخص و ستون عمودی صاعقه
            if (targetLayers.value == 0)
            {
                targetLayers = ~0;
            }

            HashSet<Collider2D> uniqueHits = new HashSet<Collider2D>();

            // الف) بررسی دایره‌ای روی زمین
            Collider2D[] circleHits = Physics2D.OverlapCircleAll(strikePos, strikeRadius, targetLayers);
            if (circleHits != null)
            {
                foreach (var c in circleHits)
                {
                    if (c != null) uniqueHits.Add(c);
                }
            }

            // ب) ستون عمودی صاعقه آسمانی (ارتفاع ۸ متر جهت برخورد به کاراکترهای بلند مثل جاینت یا در حال پرش)
            Vector2 boxCenter = new Vector2(strikePos.x, strikePos.y + 4.0f);
            Vector2 boxSize = new Vector2(strikeRadius * 2.0f, 8.5f);
            Collider2D[] boxHits = Physics2D.OverlapBoxAll(boxCenter, boxSize, 0f, targetLayers);
            if (boxHits != null)
            {
                foreach (var b in boxHits)
                {
                    if (b != null) uniqueHits.Add(b);
                }
            }

            bool playerHit = false;
            HashSet<GameObject> processedRoots = new HashSet<GameObject>();

            foreach (var col in uniqueHits)
            {
                if (col == null) continue;

                var host = col.GetComponentInParent<HostController>() ?? col.GetComponent<HostController>();
                var soul = col.GetComponentInParent<SoulController>() ?? col.GetComponent<SoulController>();

                GameObject rootObj = host != null ? host.gameObject : (soul != null ? soul.gameObject : (col.transform.root != null ? col.transform.root.gameObject : col.gameObject));
                if (processedRoots.Contains(rootObj)) continue;

                if (host != null && host.IsPossessed && !host.IsKnockedDown)
                {
                    processedRoots.Add(rootObj);
                    playerHit = true;
                    host.TakeDamage(damage);
                    if (drainSkillOnHit)
                    {
                        host.DrainSkill(skillDrainDuration);
                    }
                    Debug.Log($"<color=red>[BossLightning] 16-Frame RED Lightning STRUCK possessed host {host.HostName} for {damage} damage!</color>");
                }
                else if (soul != null)
                {
                    processedRoots.Add(rootObj);
                    playerHit = true;
                    soul.TakeDamage(damage);
                    Debug.Log($"<color=red>[BossLightning] 16-Frame RED Lightning STRUCK soul for {damage} damage!</color>");
                }
                else if (col.CompareTag("Player") || (col.attachedRigidbody != null && col.attachedRigidbody.CompareTag("Player")))
                {
                    processedRoots.Add(rootObj);
                    playerHit = true;
                    col.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
                    if (drainSkillOnHit)
                    {
                        col.SendMessageUpwards("DrainSkill", skillDrainDuration, SendMessageOptions.DontRequireReceiver);
                    }
                    Debug.Log($"<color=red>[BossLightning] 16-Frame RED Lightning STRUCK Player tag object {col.name} for {damage} damage!</color>");
                }
            }

            // ۴. فال‌بک تکمیلی مستقیم برای ترنسفورم تارگت (در صورتی که در ستون صاعقه باشد)
            if (!playerHit && targetTransform != null)
            {
                float dx = Mathf.Abs(targetTransform.position.x - strikePos.x);
                float dy = targetTransform.position.y - strikePos.y;
                if (dx <= strikeRadius && dy >= -1.0f && dy <= 8.0f)
                {
                    var host = targetTransform.GetComponentInParent<HostController>() ?? targetTransform.GetComponent<HostController>();
                    var soul = targetTransform.GetComponentInParent<SoulController>() ?? targetTransform.GetComponent<SoulController>();

                    if (host != null && host.IsPossessed && !host.IsKnockedDown)
                    {
                        playerHit = true;
                        host.TakeDamage(damage);
                        if (drainSkillOnHit) host.DrainSkill(skillDrainDuration);
                        Debug.Log($"<color=red>[BossLightning] Direct column proximity STRUCK host {host.HostName} for {damage} damage!</color>");
                    }
                    else if (soul != null)
                    {
                        playerHit = true;
                        soul.TakeDamage(damage);
                        Debug.Log($"<color=red>[BossLightning] Direct column proximity STRUCK soul for {damage} damage!</color>");
                    }
                }
            }

            if (playerHit && CombatEffects.Instance != null)
            {
                CombatEffects.Instance.TriggerHitStop(0.12f);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.7f);
            Gizmos.DrawWireSphere(transform.position, strikeRadius);
        }
    }
}

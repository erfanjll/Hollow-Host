using System.Collections;
using UnityEngine;

namespace HollowHost.UI
{
    /// <summary>
    /// World-space floating health bar above enemy heads.
    /// Features:
    /// - Clean dark border, crimson health bar, and trailing catchup bar.
    /// - Only visible when in Enemy mode and alive.
    /// - Automatically positions itself above the character collider.
    /// </summary>
    public class EnemyHealthBar : MonoBehaviour
    {
        [Header("Dimensions & Placement")]
        [SerializeField] private float barWidth = 1.30f;
        [SerializeField] private float barHeight = 0.14f;
        [SerializeField] private float yOffsetAboveHead = 0.35f;

        [Header("Colors")]
        [SerializeField] private Color borderColor = new Color(0.05f, 0.05f, 0.08f, 0.95f);
        [SerializeField] private Color healthColor = new Color(0.90f, 0.15f, 0.15f, 1.0f);
        [SerializeField] private Color trailColor = new Color(1.0f, 0.65f, 0.20f, 0.85f);

        private Transform targetTransform;
        public Transform TargetTransform => targetTransform;
        private Collider2D targetCollider;

        private GameObject barRoot;
        private Transform fillTransform;
        private Transform trailTransform;
        private SpriteRenderer fillRenderer;
        private SpriteRenderer trailRenderer;
        private SpriteRenderer borderRenderer;

        private float currentHealth = 100f;
        private float maxHealth = 100f;
        private float targetFillRatio = 1f;
        private float currentFillRatio = 1f;
        private float trailFillRatio = 1f;

        private static Sprite cachedQuadSprite;

        private static Sprite GetQuadSprite()
        {
            if (cachedQuadSprite == null)
            {
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.SetPixels(new Color[] { Color.white, Color.white, Color.white, Color.white });
                tex.Apply();
                cachedQuadSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
            }
            return cachedQuadSprite;
        }

        public static EnemyHealthBar Create(Transform target, float customYOffset, string characterName, float maxHp)
        {
            if (target == null) return null;
            var host = target.GetComponent<HollowHost.Host.HostController>() ?? target.GetComponentInParent<HollowHost.Host.HostController>();
            if (host != null && host.IsPossessed) return null;
            if (target.CompareTag("Player")) return null;

            // باس دارای UI نوار سلامت اختصاصی بالای صفحه است و نباید هلث‌بار معلق بالای سر داشته باشد
            if (characterName.IndexOf("Boss", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                target.GetComponent<HollowHost.AI.BossAI>() != null ||
                target.GetComponentInParent<HollowHost.AI.BossAI>() != null)
            {
                DestroyOrHideBarFor(target);
                return null;
            }

            // نابودسازی هرگونه نوار سلامت قبلی یا تکراری برای این هدف
            DestroyOrHideBarFor(target);

            GameObject barObj = new GameObject($"HealthBar_{characterName}");
            EnemyHealthBar bar = barObj.AddComponent<EnemyHealthBar>();
            Collider2D col = target.GetComponent<Collider2D>();
            bar.Initialize(target, col, maxHp, maxHp, customYOffset);
            return bar;
        }

        /// <summary>
        /// نابودسازی تمام نوارهای سلامت معلق بالای سر باس در صحنه
        /// </summary>
        public static void DestroyAllBossOverheadBars()
        {
            var bars = FindObjectsByType<EnemyHealthBar>(FindObjectsInactive.Include);
            foreach (var bar in bars)
            {
                if (bar != null)
                {
                    bool isBossBar = bar.gameObject.name.IndexOf("Boss", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!isBossBar && bar.targetTransform != null)
                    {
                        isBossBar = bar.targetTransform.GetComponent<HollowHost.AI.BossAI>() != null ||
                                    bar.targetTransform.name.IndexOf("Boss", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                    if (isBossBar)
                    {
                        bar.SetVisible(false);
                        Destroy(bar.gameObject);
                    }
                }
            }
            var rootBar = GameObject.Find("HealthBar_Boss");
            if (rootBar != null) Destroy(rootBar);
        }

        /// <summary>
        /// Permanently removes any floating enemy health bar tracking the given character (used upon possession).
        /// </summary>
        public static void DestroyOrHideBarFor(Transform target)
        {
            if (target == null) return;
            var bars = FindObjectsByType<EnemyHealthBar>(FindObjectsInactive.Include);
            foreach (var bar in bars)
            {
                if (bar != null && (bar.targetTransform == null || bar.targetTransform == target || (bar.targetTransform != null && (bar.targetTransform.root == target.root || target.root == bar.targetTransform.root))))
                {
                    bar.SetVisible(false);
                    Destroy(bar.gameObject);
                }
            }
        }

        public void Initialize(Transform target, Collider2D col, float initialHealth, float maxHp, float customYOffset = 0.35f)
        {
            targetTransform = target;
            targetCollider = col;
            currentHealth = initialHealth;
            maxHealth = maxHp;
            yOffsetAboveHead = customYOffset;

            BuildVisuals();
            UpdateBarImmediate();

            if (ShouldHideHealthBar())
            {
                SetVisible(false);
                var host = targetTransform != null ? (targetTransform.GetComponent<HollowHost.Host.HostController>() ?? targetTransform.GetComponentInParent<HollowHost.Host.HostController>()) : null;
                if ((host != null && host.IsPossessed) || (targetTransform != null && targetTransform.CompareTag("Player")))
                {
                    Destroy(gameObject);
                }
            }
        }

        private void BuildVisuals()
        {
            if (barRoot != null) return;

            Sprite quad = GetQuadSprite();

            barRoot = new GameObject("HealthBar_Root");
            barRoot.transform.SetParent(transform, false);

            // 1. Dark Border / Background
            GameObject borderObj = new GameObject("Border");
            borderObj.transform.SetParent(barRoot.transform, false);
            borderRenderer = borderObj.AddComponent<SpriteRenderer>();
            borderRenderer.sprite = quad;
            borderRenderer.color = borderColor;
            borderRenderer.sortingLayerName = "Default";
            borderRenderer.sortingOrder = 45;
            borderObj.transform.localScale = new Vector3(barWidth + 0.06f, barHeight + 0.06f, 1f);

            // 2. Trailing damage catchup bar
            GameObject trailObj = new GameObject("Trail");
            trailObj.transform.SetParent(barRoot.transform, false);
            trailTransform = trailObj.transform;
            trailRenderer = trailObj.AddComponent<SpriteRenderer>();
            trailRenderer.sprite = quad;
            trailRenderer.color = trailColor;
            trailRenderer.sortingLayerName = "Default";
            trailRenderer.sortingOrder = 46;
            trailObj.transform.localScale = new Vector3(barWidth, barHeight, 1f);

            // 3. Foreground Crimson Health Fill
            GameObject fillObj = new GameObject("Fill");
            fillObj.transform.SetParent(barRoot.transform, false);
            fillTransform = fillObj.transform;
            fillRenderer = fillObj.AddComponent<SpriteRenderer>();
            fillRenderer.sprite = quad;
            fillRenderer.color = healthColor;
            fillRenderer.sortingLayerName = "Default";
            fillRenderer.sortingOrder = 47;
            fillObj.transform.localScale = new Vector3(barWidth, barHeight, 1f);
        }

        public void SetHealth(float current, float max)
        {
            currentHealth = Mathf.Max(0f, current);
            maxHealth = Mathf.Max(1f, max);
            targetFillRatio = Mathf.Clamp01(currentHealth / maxHealth);
        }

        public void SetVisible(bool visible)
        {
            if (barRoot != null)
            {
                barRoot.SetActive(visible);
            }
        }

        private bool ShouldHideHealthBar()
        {
            if (targetTransform == null || !targetTransform.gameObject.activeInHierarchy)
                return true;

            // 1. If target is possessed by the player -> Must hide
            var host = targetTransform.GetComponent<HollowHost.Host.HostController>() ?? targetTransform.GetComponentInParent<HollowHost.Host.HostController>();
            if (host != null && host.IsPossessed)
                return true;

            // 2. If target is tagged Player or matches CurrentHost in PossessionManager
            if (targetTransform.CompareTag("Player"))
                return true;

            if (HollowHost.Soul.PossessionManager.Instance != null &&
                HollowHost.Soul.PossessionManager.Instance.CurrentHost != null &&
                (HollowHost.Soul.PossessionManager.Instance.CurrentHost.transform == targetTransform ||
                 HollowHost.Soul.PossessionManager.Instance.CurrentHost.gameObject == targetTransform.gameObject))
            {
                return true;
            }

            // 3. If target is in knocked down state or dead -> Hide
            if (Combat.CharacterCollisionManager.IsKnockedDown(targetTransform.gameObject))
                return true;

            if (host != null && host.IsKnockedDown)
                return true;

            return false;
        }

        private void LateUpdate()
        {
            if (ShouldHideHealthBar())
            {
                if (barRoot != null && barRoot.activeSelf)
                {
                    barRoot.SetActive(false);
                }

                // If target is destroyed, possessed, or player, destroy this enemy overhead bar completely
                if (targetTransform == null)
                {
                    Destroy(gameObject);
                    return;
                }

                var host = targetTransform.GetComponent<HollowHost.Host.HostController>() ?? targetTransform.GetComponentInParent<HollowHost.Host.HostController>();
                if ((host != null && host.IsPossessed) || targetTransform.CompareTag("Player"))
                {
                    Destroy(gameObject);
                    return;
                }

                if (HollowHost.Soul.PossessionManager.Instance != null &&
                    HollowHost.Soul.PossessionManager.Instance.CurrentHost != null &&
                    (HollowHost.Soul.PossessionManager.Instance.CurrentHost.transform == targetTransform ||
                     HollowHost.Soul.PossessionManager.Instance.CurrentHost.gameObject == targetTransform.gameObject ||
                     (targetTransform.root != null && HollowHost.Soul.PossessionManager.Instance.CurrentHost.transform.root == targetTransform.root)))
                {
                    Destroy(gameObject);
                    return;
                }
                return;
            }
            else
            {
                if (barRoot != null && !barRoot.activeSelf)
                {
                    barRoot.SetActive(true);
                }
            }

            // Follow position strictly above character's head
            Vector3 pos = targetTransform.position;
            if (targetCollider != null)
            {
                pos.x = targetCollider.bounds.center.x;
                pos.y = targetCollider.bounds.max.y + yOffsetAboveHead;
            }
            else
            {
                pos.y += 1.8f + yOffsetAboveHead;
            }
            transform.position = pos;

            // Smooth fill & trailing catchup
            currentFillRatio = Mathf.MoveTowards(currentFillRatio, targetFillRatio, 3.5f * Time.deltaTime);
            trailFillRatio = Mathf.MoveTowards(trailFillRatio, targetFillRatio, 1.2f * Time.deltaTime);

            UpdateBarTransforms();
        }

        private void UpdateBarImmediate()
        {
            targetFillRatio = Mathf.Clamp01(currentHealth / maxHealth);
            currentFillRatio = targetFillRatio;
            trailFillRatio = targetFillRatio;
            UpdateBarTransforms();
        }

        private void UpdateBarTransforms()
        {
            if (fillTransform == null || trailTransform == null) return;

            // Anchor left: offset x by -(barWidth * (1 - ratio)) * 0.5f
            float fillW = barWidth * currentFillRatio;
            float fillOffset = -(barWidth - fillW) * 0.5f;
            fillTransform.localScale = new Vector3(Mathf.Max(0.001f, fillW), barHeight, 1f);
            fillTransform.localPosition = new Vector3(fillOffset, 0f, 0f);

            float trailW = barWidth * trailFillRatio;
            float trailOffset = -(barWidth - trailW) * 0.5f;
            trailTransform.localScale = new Vector3(Mathf.Max(0.001f, trailW), barHeight, 1f);
            trailTransform.localPosition = new Vector3(trailOffset, 0f, 0f);
        }
    }
}

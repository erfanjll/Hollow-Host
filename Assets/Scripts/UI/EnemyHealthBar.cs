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
            GameObject barObj = new GameObject($"HealthBar_{characterName}");
            EnemyHealthBar bar = barObj.AddComponent<EnemyHealthBar>();
            Collider2D col = target.GetComponent<Collider2D>();
            bar.Initialize(target, col, maxHp, maxHp, customYOffset);
            return bar;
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

        private void LateUpdate()
        {
            if (targetTransform == null || !targetTransform.gameObject.activeInHierarchy || Combat.CharacterCollisionManager.IsKnockedDown(targetTransform.gameObject))
            {
                if (barRoot != null && barRoot.activeSelf)
                {
                    barRoot.SetActive(false);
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

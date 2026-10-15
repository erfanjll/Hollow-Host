using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.Combat;
using HollowHost.Save;
using HollowHost.Soul;
using HollowHost.Host;

namespace HollowHost.Environment
{
    /// <summary>
    /// کنترلر دروازه جادویی چک‌پوینت (Checkpoint Portal):
    /// - انیمیشن وضعیت خاموش (Off - ۲۵ فریم)
    /// - انیمیشن وضعیت روشن/فعال (On - ۲۵ فریم)
    /// - فقط و فقط با ورود هاست‌های تحت کنترل پلیر فعال و سیو می‌شود
    /// - در حالت روح تحت هیچ شرایطی ذخیره‌سازی انجام نمی‌گیرد
    /// - ذخیره دائمی حالت فعال در فایل ذخیره (پس از ورود مجدد به بازی فعال باقی می‌ماند)
    /// - پر شدن کامل هلث هاست و پلیر و شارژ کامل ابیلیتی‌ها
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Checkpoint : MonoBehaviour
    {
        [Header("Checkpoint Identification")]
        [SerializeField] private string checkpointId = "Checkpoint_Main";
        [SerializeField] private bool isActivated = false;

        [Header("Animation Settings")]
        [SerializeField] private float animationFps = 18f;
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Header("Animation Frames")]
        [SerializeField] private Sprite[] offFrames;
        [SerializeField] private Sprite[] onFrames;

        [Header("Feedback")]
        [SerializeField] private float healAmount = 300f;

        private float timer;
        private int currentFrameIndex;

        public string CheckpointId => checkpointId;
        public bool IsActivated => isActivated;

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
                if (spriteRenderer == null)
                {
                    spriteRenderer = GetComponentInChildren<SpriteRenderer>();
                }
            }

            ResolveSprites();
        }

        private void Start()
        {
            // اگر قبلاً در این چک‌پوینت بازی ذخیره شده بود، از ابتدا به صورت فعال و روشن نمایش داده شود
            if (SaveManager.Instance != null && SaveManager.Instance.IsCheckpointSavedAsActive(checkpointId))
            {
                isActivated = true;
            }

            UpdateVisual();
        }

        private void Update()
        {
            Sprite[] currentAnimation = isActivated ? onFrames : offFrames;
            if (currentAnimation == null || currentAnimation.Length == 0 || spriteRenderer == null) return;

            timer += Time.deltaTime;
            float frameInterval = 1f / Mathf.Max(1f, animationFps);
            if (timer >= frameInterval)
            {
                timer -= frameInterval;
                currentFrameIndex = (currentFrameIndex + 1) % currentAnimation.Length;
                spriteRenderer.sprite = currentAnimation[currentFrameIndex];
            }
        }

        private void OnTriggerEnter2D(Collider2D collision)
        {
            // ۱. قانون اساسی: در حالت روح، هیچ‌وقت سیو یا فعال نشود
            if (PossessionManager.Instance != null && PossessionManager.Instance.IsSoulForm)
            {
                return;
            }

            // ۲. بررسی نفوذ کلایدر روح
            if (collision.GetComponentInParent<SoulController>() != null ||
                collision.GetComponent<SoulController>() != null)
            {
                return;
            }

            // ۳. فقط در صورتی که کاراکتر (هاست) تسخیر شده توسط پلیر وارد شود، سیو شود
            HostController host = collision.GetComponentInParent<HostController>();
            if (host != null && host.IsPossessed && !host.IsKnockedDown)
            {
                ActivateCheckpoint();
            }
        }

        public void ActivateCheckpoint(bool silent = false)
        {
            bool wasAlreadyActive = isActivated;
            isActivated = true;

            if (!wasAlreadyActive && !silent)
            {
                currentFrameIndex = 0;
                UpdateVisual();

                // افکت‌های فعال‌سازی پرتال (جرقه‌های آسمانی، دود و شیک ملایم)
                if (CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.8f, 15);
                    CombatEffects.Instance.SpawnDustPuff(transform.position, 2.0f);
                }
                Debug.Log($"<color=cyan>[Checkpoint] Checkpoint '{checkpointId}' activated with celestial energy!</color>");
            }

            // ذخیره وضعیت در فایل JSON
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.Save(checkpointId, transform.position);
            }
        }

        public void SetState(bool active)
        {
            isActivated = active;
            currentFrameIndex = 0;
            UpdateVisual();
        }

        private void UpdateVisual()
        {
            Sprite[] currentAnimation = isActivated ? onFrames : offFrames;
            if (currentAnimation != null && currentAnimation.Length > 0 && spriteRenderer != null)
            {
                if (currentFrameIndex >= currentAnimation.Length) currentFrameIndex = 0;
                spriteRenderer.sprite = currentAnimation[currentFrameIndex];
            }
        }

        private void ResolveSprites()
        {
#if UNITY_EDITOR
            if (offFrames == null || offFrames.Length == 0)
            {
                var objs = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/CheckPoint/Off-CheckPoint.png");
                var list = new List<Sprite>();
                foreach (var obj in objs)
                {
                    if (obj is Sprite s) list.Add(s);
                }
                list.Sort((a, b) => ExtractFrameIndex(a.name).CompareTo(ExtractFrameIndex(b.name)));
                if (list.Count > 0) offFrames = list.ToArray();
            }

            if (onFrames == null || onFrames.Length == 0)
            {
                var objs = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/CheckPoint/On-CheckPoint.png");
                var list = new List<Sprite>();
                foreach (var obj in objs)
                {
                    if (obj is Sprite s) list.Add(s);
                }
                list.Sort((a, b) => ExtractFrameIndex(a.name).CompareTo(ExtractFrameIndex(b.name)));
                if (list.Count > 0) onFrames = list.ToArray();
            }
#endif
        }

        private static int ExtractFrameIndex(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            int lastUnderscore = name.LastIndexOf('_');
            if (lastUnderscore >= 0 && int.TryParse(name.Substring(lastUnderscore + 1), out int idx))
            {
                return idx;
            }
            return 0;
        }
    }
}

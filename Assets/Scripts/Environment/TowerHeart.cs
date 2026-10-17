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
    /// تاور هارت (Tower Heart):
    /// - سازه جادویی با ۴۹ فریم انیمیشن (از فریم ۰ قلب تپنده و روشن تا فریم ۴۸ خاموش و تخلیه‌شده).
    /// - با عبور پلیر (در فرم هاست یا روح)، انیمیشن تخلیه انرژی پخش می‌شود.
    /// - سلامت (HP) پلیر به طور کامل بازیابی و ماکزیمم می‌شود.
    /// - پس از مصرف، تاور برای همیشه در فریم ۴۸ خاموش باقی می‌ماند.
    /// - وضعیت مصرف در فایل سیو ذخیره شده و پس از بارگذاری یا بازگشت از چک‌پوینت، امکان استفاده مجدد ندارد.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class TowerHeart : MonoBehaviour
    {
        [Header("Tower Identification")]
        [Tooltip("شناسه یکتا برای ذخیره و لود وضعیت تاور")]
        [SerializeField] private string towerId = "TowerHeart_1";
        [SerializeField] private bool isUsed = false;

        [Header("Animation Settings")]
        [Tooltip("سرعت پخش انیمیشن تخلیه انرژی بر حسب فریم بر ثانیه")]
        [SerializeField] private float animationFps = 24f;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Animator animator;
        [SerializeField] private Collider2D triggerCollider;

        [Header("Healing Settings")]
        [Tooltip("آیا اچ‌پی پلیر به طور کامل تا سقف MaxHealth پر شود؟")]
        [SerializeField] private bool healToFull = true;

        [Header("Sprite Sheet Frames (49 Frames: 0=Lit, 48=Extinguished)")]
        [SerializeField] private Sprite[] heartFrames;

        private bool isTransitioning = false;

        public string TowerId
        {
            get
            {
                if (!string.IsNullOrEmpty(towerId) && towerId != "TowerHeart_1")
                {
                    return towerId;
                }
                return $"{gameObject.name}_{Mathf.RoundToInt(transform.position.x)}_{Mathf.RoundToInt(transform.position.y)}";
            }
        }

        public bool IsUsed => isUsed;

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

            if (animator == null)
            {
                animator = GetComponent<Animator>();
                if (animator == null)
                {
                    animator = GetComponentInChildren<Animator>();
                }
            }

            if (triggerCollider == null)
            {
                triggerCollider = GetComponent<Collider2D>();
            }

            ResolveSprites();
        }

        private void OnValidate()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
                if (spriteRenderer == null)
                {
                    spriteRenderer = GetComponentInChildren<SpriteRenderer>();
                }
            }

            if (triggerCollider == null)
            {
                triggerCollider = GetComponent<Collider2D>();
            }

            ResolveSprites();

            if (spriteRenderer != null && (spriteRenderer.sprite == null || !isUsed))
            {
                SetFrame(0);
            }
        }

        private void Start()
        {
            // بررسی وضعیت ذخیره شده در سیستم SaveManager بر اساس آخرین چک‌پوینت
            if (SaveManager.Instance != null && SaveManager.Instance.IsTowerHeartSavedAsUsed(TowerId))
            {
                SetUsedDirect();
            }
            else
            {
                ResetToActive();
            }
        }

        private void OnTriggerEnter2D(Collider2D collision)
        {
            TryActivateTowerHeart(collision);
        }

        private void OnTriggerStay2D(Collider2D collision)
        {
            TryActivateTowerHeart(collision);
        }

        private void TryActivateTowerHeart(Collider2D collision)
        {
            if (isUsed || isTransitioning) return;

            if (SaveManager.Instance != null && SaveManager.Instance.IsTowerHeartSavedAsUsed(TowerId))
            {
                SetUsedDirect();
                return;
            }

            // ۱. بررسی هاست تسخیر شده توسط پلیر
            HostController host = collision.GetComponentInParent<HostController>();
            if (host != null && host.IsPossessed && !host.IsKnockedDown)
            {
                StartCoroutine(DrainAndHealRoutine(host));
                return;
            }

            // ۲. بررسی پلیر در فرم روح
            SoulController soul = collision.GetComponentInParent<SoulController>() ?? collision.GetComponent<SoulController>();
            if (soul != null)
            {
                var curHost = PossessionManager.Instance != null ? PossessionManager.Instance.CurrentHost : null;
                StartCoroutine(DrainAndHealRoutine(curHost));
                return;
            }

            // ۳. بررسی تگ Player
            if (collision.CompareTag("Player") || (collision.attachedRigidbody != null && collision.attachedRigidbody.CompareTag("Player")))
            {
                var curHost = PossessionManager.Instance != null ? PossessionManager.Instance.CurrentHost : null;
                StartCoroutine(DrainAndHealRoutine(curHost));
                return;
            }
        }

        private IEnumerator DrainAndHealRoutine(HostController host)
        {
            isTransitioning = true;
            isUsed = true;

            Debug.Log($"<color=magenta>[TowerHeart] TowerHeart '{TowerId}' activated! Restoring HP immediately and playing drain animation...</color>");

            // بازیابی درجا و آنی اچ‌پی پلیر به محض رسیدن به تاور
            RestorePlayerHealth(host);

            // ثبت در سشن فعلی (ذخیره روی دیسک فقط با رسیدن به چک‌پوینت انجام خواهد شد)
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.RegisterUsedTowerHeart(TowerId);
            }

            if (triggerCollider != null)
            {
                triggerCollider.enabled = false;
            }

            // افکت‌های شروع فعال‌سازی
            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 2f, 12);
                CombatEffects.Instance.SpawnDustPuff(transform.position, 1.4f);
            }

            // پخش انیمیشن تخلیه انرژی از فریم ۰ تا ۴۸
            int lastIndex = GetLastFrameIndex();
            float frameInterval = 1f / Mathf.Max(1f, animationFps);

            if (animator != null)
            {
                animator.speed = 1f;
                animator.Play("TowerHeart", 0, 0f);
            }

            for (int i = 0; i <= lastIndex; i++)
            {
                SetFrame(i);
                yield return new WaitForSeconds(frameInterval);
            }

            // تثبیت دائمی روی فریم ۴۸ (خاموش)
            SetFrame(lastIndex);
            if (animator != null)
            {
                animator.Play("TowerHeart", 0, 1.0f);
                animator.speed = 0f;
            }

            isTransitioning = false;
        }

        private void RestorePlayerHealth(HostController host)
        {
            HostController targetHost = host;
            if (targetHost == null && PossessionManager.Instance != null)
            {
                targetHost = PossessionManager.Instance.CurrentHost;
            }

            if (targetHost != null)
            {
                float healAmount = healToFull ? targetHost.MaxHealth : targetHost.CurrentHealth + 100f;
                targetHost.SetHealthDirect(healAmount);
                targetHost.RestoreHealth(healAmount);

                if (UI.PlayerHUD.Instance != null)
                {
                    UI.PlayerHUD.Instance.UpdateHealth(targetHost.CurrentHealth, targetHost.MaxHealth, animate: true);
                }

                // جلوه‌های بصری شفا (سبز/طلایی درخشان)
                var sr = targetHost.GetComponentInChildren<SpriteRenderer>();
                if (sr != null && CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.TriggerDamageFlash(sr, new Color(0.2f, 1.0f, 0.45f, 1f), 0.35f);
                    CombatEffects.Instance.SpawnImpactSparks(targetHost.transform.position + Vector3.up * 1f, 18);
                    CombatEffects.Instance.SpawnDustPuff(targetHost.transform.position, 1.2f);
                }

                Debug.Log($"<color=green>[TowerHeart] Player healed to full HP ({targetHost.CurrentHealth}/{targetHost.MaxHealth})!</color>");
            }
            else
            {
                // در صورتی که در حالت روح باشد
                if (UI.PlayerHUD.Instance != null)
                {
                    UI.PlayerHUD.Instance.UpdateHealth(UI.PlayerHUD.Instance.MaxHealth, UI.PlayerHUD.Instance.MaxHealth, animate: true);
                }
                if (CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.5f, 16);
                }
            }
        }

        /// <summary>
        /// تنظیم مستقیم تاور به حالت مصرف شده و خاموش
        /// </summary>
        public void SetUsedDirect()
        {
            isUsed = true;
            isTransitioning = false;
            SetFrame(GetLastFrameIndex());

            if (triggerCollider != null)
            {
                triggerCollider.enabled = false;
            }

            if (animator != null)
            {
                animator.Play("TowerHeart", 0, 1.0f);
                animator.speed = 0f;
            }
        }

        /// <summary>
        /// بازگرداندن تاور به حالت روشن و فعال (در صورتی که پلیر بدون رسیدن به چک‌پوینت جدید بمیرد و لود شود)
        /// </summary>
        public void ResetToActive()
        {
            isUsed = false;
            isTransitioning = false;
            SetFrame(0);

            if (triggerCollider != null)
            {
                triggerCollider.enabled = true;
            }

            if (animator != null)
            {
                animator.Play("TowerHeart", 0, 0f);
                animator.speed = 0f;
            }
        }

        private void SetFrame(int index)
        {
            if (heartFrames != null && heartFrames.Length > 0 && spriteRenderer != null)
            {
                int clamped = Mathf.Clamp(index, 0, heartFrames.Length - 1);
                spriteRenderer.sprite = heartFrames[clamped];
            }
        }

        private int GetLastFrameIndex()
        {
            return heartFrames != null && heartFrames.Length > 0 ? heartFrames.Length - 1 : 48;
        }

        public void ResolveSprites()
        {
#if UNITY_EDITOR
            if (heartFrames == null || heartFrames.Length < 49)
            {
                var objs = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Tower-Heart 1.png");
                var list = new List<Sprite>();
                foreach (var obj in objs)
                {
                    if (obj is Sprite s) list.Add(s);
                }
                list.Sort((a, b) => ExtractFrameIndex(a.name).CompareTo(ExtractFrameIndex(b.name)));
                if (list.Count > 0)
                {
                    heartFrames = list.ToArray();
                }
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

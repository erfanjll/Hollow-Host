using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.Host;
using HollowHost.Soul;
using HollowHost.AI;
using HollowHost.Save;
using HollowHost.Combat;

namespace HollowHost.Environment
{
    /// <summary>
    /// نابودکننده سقوط به پرتگاه و کف مرحله (DownKiller / Abyss Fall Hazard):
    /// - به محض افتادن از روی پلتفرم‌ها و برخورد با این محدوده:
    ///   ۱. پلیر (چه در فرم هاست و چه در فرم روح) درجا کشته شده و افکت محو شدن صفحه (سیاهی ۱ ثانیه‌ای) و بازگشت به آخرین چک‌پوینت اجرا می‌شود.
    ///   ۲. انمی‌ها درجا کشته شده (دمیج مرگبار) و از ورطه سقوط حذف می‌شوند تا در کف مرحله انباشته نشوند.
    /// - هم از OnTriggerEnter2D و هم از OnCollisionEnter2D پشتیبانی می‌کند و خودکار کولایدر را Trigger تنظیم می‌کند.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class DownKiller : MonoBehaviour
    {
        [Header("Hazard Settings")]
        [Tooltip("آیا این مانع کاراکترها را بلافاصله می‌کشد؟")]
        [SerializeField] private bool instantKill = true;

        [Tooltip("میزان دمیج وارده در صورت غیرفعال بودن مرگ آنی")]
        [SerializeField] private float damage = 99999f;

        [Tooltip("لایه‌های هدف برای بررسی برخورد")]
        [SerializeField] private LayerMask targetLayers = ~0;

        [Tooltip("آیا انمی‌های سقوط‌کرده پس از مرگ از ورطه حذف شوند؟")]
        [SerializeField] private bool destroyFallingEnemies = true;

        [Tooltip("کول‌داون برخورد برای جلوگیری از پردازش مکرر در یک فریم")]
        [SerializeField] private float hitCooldown = 0.5f;

        private Dictionary<GameObject, float> recentHits = new Dictionary<GameObject, float>();
        private bool isPlayerDying = false;

        private void Reset()
        {
            Collider2D col = GetComponent<Collider2D>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void Awake()
        {
            Collider2D col = GetComponent<Collider2D>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            HandleKill(other);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision != null && collision.collider != null)
            {
                HandleKill(collision.collider);
            }
        }

        public void HandleKill(Collider2D col)
        {
            if (col == null) return;
            if (HollowHost.UI.PauseMenuController.IsPaused) return;

            // بررسی لایه‌های هدف
            if (((1 << col.gameObject.layer) & targetLayers) == 0) return;

            GameObject rootObj = col.transform.root.gameObject;
            if (rootObj == null) rootObj = col.gameObject;

            // بررسی کول‌داون
            if (recentHits.TryGetValue(rootObj, out float lastHitTime))
            {
                if (Time.time - lastHitTime < hitCooldown) return;
            }

            // ۱. بررسی اینکه آیا هدف پلیر است (هاست تسخیر شده، فرم روح، یا تگ Player)
            bool isPlayer = false;
            if (col.CompareTag("Player") || (col.transform.root != null && col.transform.root.CompareTag("Player")))
            {
                isPlayer = true;
            }

            HostController host = col.GetComponentInParent<HostController>();
            if (host != null && host.IsPossessed)
            {
                isPlayer = true;
            }

            SoulController soul = col.GetComponentInParent<SoulController>();
            if (soul != null)
            {
                isPlayer = true;
            }

            if (isPlayer)
            {
                if (isPlayerDying) return;
                isPlayerDying = true;
                recentHits[rootObj] = Time.time;

                Debug.Log($"<color=red>[DownKiller] Player fell into abyss! Killing instant and triggering respawn...</color>");

                // متوقف کردن سرعت سقوط تا کاراکتر به بی‌نهایت پرتاب نشود
                Rigidbody2D rb = rootObj.GetComponent<Rigidbody2D>();
                if (rb == null && host != null) rb = host.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
#if UNITY_6000_0_OR_NEWER
                    rb.linearVelocity = Vector2.zero;
#else
                    rb.velocity = Vector2.zero;
#endif
                    rb.bodyType = RigidbodyType2D.Kinematic;
                }

                // پخش افکت ضربه
                if (CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.SpawnImpactSparks(col.transform.position, 10);
                    CombatEffects.Instance.TriggerHitStop(0.06f);
                }

                // مرگ فوری هاست یا روح
                if (host != null && host.IsPossessed)
                {
                    host.KillInstant();
                }
                else if (soul != null)
                {
                    soul.TakeDamage(instantKill ? 99999f : damage);
                }

                // اجرای افکت محو سیاه ۱ ثانیه‌ای و بازیابی آخرین چک‌پوینت
                if (SaveManager.Instance != null)
                {
                    SaveManager.Instance.TriggerPlayerDeathAndRespawn();
                }

                StartCoroutine(ResetPlayerDyingFlag());
                return;
            }

            // ۲. برخورد با انمی‌ها (Needle, Giant, Chime, Boss یا هاست‌های غیرتسخیر شده)
            recentHits[rootObj] = Time.time;

            float damageToDeal = instantKill ? 99999f : damage;

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnImpactSparks(col.transform.position, 8);
            }

            NeedleAI needle = col.GetComponentInParent<NeedleAI>();
            if (needle != null)
            {
                needle.TakeDamage(damageToDeal);
            }
            else
            {
                GiantAI giant = col.GetComponentInParent<GiantAI>();
                if (giant != null)
                {
                    giant.TakeDamage(damageToDeal);
                }
                else
                {
                    ChimeAI chime = col.GetComponentInParent<ChimeAI>();
                    if (chime != null)
                    {
                        chime.TakeDamage(damageToDeal);
                    }
                    else
                    {
                        BossAI boss = col.GetComponentInParent<BossAI>();
                        if (boss != null)
                        {
                            boss.TakeDamage(damageToDeal);
                        }
                        else
                        {
                            HostController unpossessedHost = col.GetComponentInParent<HostController>();
                            if (unpossessedHost != null && !unpossessedHost.IsPossessed)
                            {
                                unpossessedHost.ForceKnockDownInstant();
                            }
                            else
                            {
                                col.SendMessageUpwards("TakeDamage", damageToDeal, SendMessageOptions.DontRequireReceiver);
                            }
                        }
                    }
                }
            }

            // حذف انمی سقوط کرده از ورطه تا در زیر مپ انباشته نشود
            if (destroyFallingEnemies && rootObj != null)
            {
                if (SaveManager.Instance != null)
                {
                    SaveManager.Instance.RegisterDestroyedEntity(rootObj.name);
                }
                Destroy(rootObj, 0.25f);
            }
        }

        private IEnumerator ResetPlayerDyingFlag()
        {
            yield return new WaitForSecondsRealtime(2f);
            isPlayerDying = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoEnsureDownKillerExists()
        {
            GameObject[] rootObjects = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var root in rootObjects)
            {
                var allKillers = root.GetComponentsInChildren<Transform>(true);
                foreach (var t in allKillers)
                {
                    if (t.gameObject.name.Equals("DownKiller", System.StringComparison.OrdinalIgnoreCase))
                    {
                        if (t.GetComponent<DownKiller>() == null)
                        {
                            t.gameObject.AddComponent<DownKiller>();
                            Debug.Log($"[DownKiller] ✓ Auto-attached DownKiller component to '{t.gameObject.name}'");
                        }
                    }
                }
            }
        }
    }
}

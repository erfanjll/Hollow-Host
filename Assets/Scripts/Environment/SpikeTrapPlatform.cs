using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.AI;
using HollowHost.Combat;
using HollowHost.Host;
using HollowHost.Save;
using HollowHost.Soul;
using HollowHost.CameraSystem;

namespace HollowHost.Environment
{
    /// <summary>
    /// تله تیغه‌های پلتفرم (Spike Trap Platform):
    /// - برخورد پلیر (هاست یا روح) -> پخش افکت جرقه خونین، مرگ فوری، تیره شدن صفحه و ریسپاون از آخرین چک‌پوینت.
    /// - برخورد انمی‌ها (Needle, Giant, Chime, Boss یا هاست‌های دیگر) -> دمیج کشنده، ناک‌داون و بیهوشی.
    /// - پشتیبانی کامل از هر دو حالت Trigger و Solid Collider.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class SpikeTrapPlatform : MonoBehaviour
    {
        [Header("Trap Damage Settings")]
        [Tooltip("کشتن فوری بازیکن در صورت تماس با تیغه‌ها")]
        [SerializeField] private bool instantKillPlayer = true;

        [Tooltip("میزان دمیج به انمی‌ها (پیش‌فرض 99999 برای ناک‌دان فوری)")]
        [SerializeField] private float damageToEnemies = 99999f;

        [Tooltip("فاصله زمانی مجاز بین هر ضربه به یک موجود (ثانیه)")]
        [SerializeField] private float hitCooldown = 0.5f;

        [Header("VFX & Feedback Settings")]
        [Tooltip("تعداد جرقه‌های ضربه هنگام برخورد")]
        [SerializeField] private int sparkCount = 12;

        [Tooltip("مدت زمان مکث ضربه (Hit Stop)")]
        [SerializeField] private float hitStopDuration = 0.06f;

        [Tooltip("شدت لرزش دوربین")]
        [SerializeField] private float cameraShakeMagnitude = 0.12f;

        private Dictionary<GameObject, float> recentHits = new Dictionary<GameObject, float>();
        private bool isPlayerDying = false;

        private static readonly List<SpikeTrapPlatform> s_AllSpikeTraps = new List<SpikeTrapPlatform>();
        public static IReadOnlyList<SpikeTrapPlatform> AllSpikeTraps => s_AllSpikeTraps;

        private Collider2D trapCollider;
        public Collider2D TrapCollider
        {
            get
            {
                if (trapCollider == null) trapCollider = GetComponent<Collider2D>();
                return trapCollider;
            }
        }

        private void OnEnable()
        {
            if (!s_AllSpikeTraps.Contains(this))
            {
                s_AllSpikeTraps.Add(this);
            }
        }

        private void OnDisable()
        {
            s_AllSpikeTraps.Remove(this);
        }

        /// <summary>
        /// بررسی اینکه آیا تله تیغه‌ای در مسیر حرکت انمی به سمت پلیر قرار دارد و فاصله با آن در آستانه خطر (حدود ۱ واحد) است یا خیر.
        /// در صورت مسدود بودن مسیر، انمی تعقیب را متوقف کرده و پشت تیغه منتظر بازگشت پلیر می‌ماند.
        /// </summary>
        public static bool IsTrapAhead(Vector2 enemyPos, Vector2 playerPos, float stopDistance = 1.0f)
        {
            float dirToPlayer = Mathf.Sign(playerPos.x - enemyPos.x);
            if (dirToPlayer == 0f) return false;

            for (int i = s_AllSpikeTraps.Count - 1; i >= 0; i--)
            {
                if (s_AllSpikeTraps[i] == null)
                {
                    s_AllSpikeTraps.RemoveAt(i);
                }
            }

            foreach (var trap in s_AllSpikeTraps)
            {
                if (trap == null || !trap.isActiveAndEnabled) continue;

                Collider2D col = trap.TrapCollider;
                if (col == null) continue;

                Bounds bounds = col.bounds;

                // تله باید در همان تراز ارتفاعی انمی باشد
                if (Mathf.Abs(bounds.center.y - enemyPos.y) > 1.8f) continue;

                // تله باید دقیقاً بین انمی و پلیر واقع شده باشد (نه پشت سر یا سمت دیگر)
                bool isBetween;
                if (dirToPlayer > 0f)
                {
                    isBetween = (bounds.max.x > enemyPos.x) && (bounds.min.x < playerPos.x);
                }
                else
                {
                    isBetween = (bounds.min.x < enemyPos.x) && (bounds.max.x > playerPos.x);
                }

                if (!isBetween) continue;

                // محاسبه فاصله افقی تا لبه ورودی ترپ
                float distanceToTrap;
                if (dirToPlayer > 0f)
                {
                    distanceToTrap = bounds.min.x - enemyPos.x;
                }
                else
                {
                    distanceToTrap = enemyPos.x - bounds.max.x;
                }

                if (distanceToTrap <= stopDistance && distanceToTrap >= -0.3f)
                {
                    return true;
                }
            }

            return false;
        }

        private void Awake()
        {
            // اطمینان از وجود کولایدر
            Collider2D col = GetComponent<Collider2D>();
            if (col == null)
            {
                col = gameObject.AddComponent<BoxCollider2D>();
            }
        }

        private void OnTriggerEnter2D(Collider2D collision)
        {
            HandleSpikeContact(collision, collision.bounds.center);
        }

        private void OnTriggerStay2D(Collider2D collision)
        {
            HandleSpikeContact(collision, collision.bounds.center);
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            Vector2 point = collision.contactCount > 0 ? collision.GetContact(0).point : (Vector2)collision.collider.bounds.center;
            HandleSpikeContact(collision.collider, point);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            Vector2 point = collision.contactCount > 0 ? collision.GetContact(0).point : (Vector2)collision.collider.bounds.center;
            HandleSpikeContact(collision.collider, point);
        }

        private void HandleSpikeContact(Collider2D col, Vector2 contactPoint)
        {
            if (col == null) return;
            if (HollowHost.UI.PauseMenuController.IsPaused) return;

            GameObject rootObj = col.transform.root.gameObject;

            // چک کردن کول‌داون برای جلوگیری از اسپم فریم به فریم
            if (recentHits.TryGetValue(rootObj, out float lastTime))
            {
                if (Time.time - lastTime < hitCooldown) return;
            }

            // ۱. بررسی برخورد با پلیر (هاست تحت تسخیر یا فرم روح)
            bool isPlayer = false;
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

            if (col.CompareTag("Player") || rootObj.CompareTag("Player"))
            {
                isPlayer = true;
            }

            if (isPlayer)
            {
                if (isPlayerDying) return;
                isPlayerDying = true;
                recentHits[rootObj] = Time.time;

                Debug.Log($"<color=red>[SpikeTrapPlatform] Player hit spikes '{gameObject.name}'! Killing instant and respawning from checkpoint...</color>");

                // توقف شتاب فیزیکی کاراکتر
                Rigidbody2D rb = rootObj.GetComponent<Rigidbody2D>();
                if (rb == null && host != null) rb = host.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
                    rb.linearVelocity = Vector2.zero;
                }

                // پخش افکت‌های اصابت تیغه (جرقه، لرزش دوربین، مکث ضربه)
                if (CombatEffects.Instance != null)
                {
                    CombatEffects.Instance.SpawnImpactSparks(contactPoint, sparkCount);
                    CombatEffects.Instance.TriggerHitStop(hitStopDuration);
                }

                if (CameraFollow.Instance != null)
                {
                    CameraFollow.Instance.DoShake(0.15f, cameraShakeMagnitude);
                }

                // مرگ فوری بازیکن
                if (host != null && host.IsPossessed)
                {
                    host.KillInstant();
                }
                else if (soul != null)
                {
                    soul.TakeDamage(instantKillPlayer ? 99999f : 100f);
                }

                // اجرای افکت صفحه سیاه و لود آخرین چک‌پوینت
                if (SaveManager.Instance != null)
                {
                    SaveManager.Instance.TriggerPlayerDeathAndRespawn();
                }

                StartCoroutine(ResetPlayerDyingFlag());
                return;
            }

            // ۲. برخورد با انمی‌ها (Needle, Giant, Chime, Boss یا هاست‌های غیرتسخیر شده)
            recentHits[rootObj] = Time.time;

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnImpactSparks(contactPoint, sparkCount);
            }

            NeedleAI needle = col.GetComponentInParent<NeedleAI>();
            if (needle != null)
            {
                needle.TakeDamage(damageToEnemies);
                return;
            }

            GiantAI giant = col.GetComponentInParent<GiantAI>();
            if (giant != null)
            {
                giant.TakeDamage(damageToEnemies);
                return;
            }

            ChimeAI chime = col.GetComponentInParent<ChimeAI>();
            if (chime != null)
            {
                chime.TakeDamage(damageToEnemies);
                return;
            }

            BossAI boss = col.GetComponentInParent<BossAI>();
            if (boss != null)
            {
                boss.TakeDamage(damageToEnemies);
                return;
            }

            HostController unpossessedHost = col.GetComponentInParent<HostController>();
            if (unpossessedHost != null && !unpossessedHost.IsPossessed)
            {
                unpossessedHost.ForceKnockDownInstant();
                return;
            }

            // ارسال سیگنال عمومی دمیج
            col.SendMessageUpwards("TakeDamage", damageToEnemies, SendMessageOptions.DontRequireReceiver);
        }

        private IEnumerator ResetPlayerDyingFlag()
        {
            yield return new WaitForSecondsRealtime(2.0f);
            isPlayerDying = false;
        }

        /// <summary>
        /// اسکن خودکار در زمان اجرای صحنه برای تضمین وجود SpikeTrapPlatform روی تمام پلتفرم‌های تیغه‌دار
        /// حتی اگر به صورت Unpacked در صحنه چیده شده باشند.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttachToAllSpikePlatforms()
        {
            Collider2D[] allColliders = FindObjectsByType<Collider2D>();
            foreach (var col in allColliders)
            {
                if (col == null) continue;
                string objName = col.gameObject.name;
                if (objName.Contains("Trap_Platform_Spikes") || objName.Contains("Platform_Spikes"))
                {
                    if (col.GetComponent<SpikeTrapPlatform>() == null)
                    {
                        col.gameObject.AddComponent<SpikeTrapPlatform>();
                        Debug.Log($"[SpikeTrapPlatform] Auto-attached SpikeTrapPlatform to '{objName}'");
                    }
                }
            }
        }
    }
}

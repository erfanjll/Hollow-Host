using System.Collections.Generic;
using UnityEngine;
using HollowHost.Host;
using HollowHost.Soul;
using HollowHost.AI;
using HollowHost.Combat;

namespace HollowHost.Environment
{
    /// <summary>
    /// تریگر زون فعال‌ساز پلتفرم (Platform Trigger Zone):
    /// - این اسکریپت روی یک GameObject با Collider2D (به عنوان Trigger) قرار می‌گیرد.
    /// - تا زمانی که انمی مشخص در پلتفرم کشته/ناک‌داون نشده باشد، تریگر قفل و غیرفعال است.
    /// - پس از کشته شدن انمی، تریگر آنلاک شده و ورود کاراکترها را بررسی می‌کند.
    /// - در صورت دوم، این تریگر نه تنها پلیر فعال، بلکه بدنه‌های هاست رها شده (Knocked Down)
    ///   را نیز به عنوان سرنشین/وزنه معتبر تشخیص می‌دهد تا پلیر بتواند با ترک یک هاست روی
    ///   این صفحه فشاری و تسخیر یک هاست دیگر، پلتفرم را فعال نگه دارد.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class PlatformTriggerZone : MonoBehaviour
    {
        [Header("Connected Platform (پلتفرم متصل)")]
        [Tooltip("پلتفرمی که این تریگر آن را کنترل می‌کند (در صورت خالی بودن، به صورت خودکار در صحنه جستجو می‌شود)")]
        [SerializeField] private VerticalMovingPlatform connectedPlatform;

        [Header("Occupant Filtering (فیلتر کاراکترهای مجاز روی تریگر)")]
        [Tooltip("آیا پلیر در فرم روح (Soul) می‌تواند تریگر را فعال کند؟")]
        [SerializeField] private bool allowSoul = true;

        [Tooltip("آیا هاست در حال کنترل بازیکن می‌تواند تریگر را فعال کند؟")]
        [SerializeField] private bool allowPossessedHost = true;

        [Tooltip("آیا بدنه‌های هاست رها شده و ناک‌داون (بدنه‌های انمی‌ها روی زمین) می‌توانند تریگر را فعال نگه دارند؟")]
        [SerializeField] private bool allowKnockedDownHosts = true;

        [Tooltip("اگر فعال باشد، فقط بدنه‌هایی که حداقل یک‌بار توسط پلیر تسخیر شده‌اند تریگر را فعال نگه می‌دارند")]
        [SerializeField] private bool requireEverBeenPossessedForBodies = false;

        [Header("Visual Feedback (فیدبک‌های بصری تریگر - اختیاری)")]
        [Tooltip("آبجکت یا نوری که وقتی تریگر آنلاک و آماده است روشن می‌شود")]
        [SerializeField] private GameObject unlockedVisual;

        [Tooltip("آبجکت یا نوری که قبل از کشته شدن انمی (حالت قفل) نمایش داده می‌شود")]
        [SerializeField] private GameObject lockedVisual;

        [Tooltip("آبجکت، افکت یا نوری که وقتی شخصی روی تریگر ایستاده نمایش داده می‌شود")]
        [SerializeField] private GameObject pressedVisual;

        [Header("Audio Feedback (صداهای تریگر - اختیاری)")]
        [SerializeField] private AudioSource triggerAudioSource;
        [SerializeField] private AudioClip stepOnClip;
        [SerializeField] private AudioClip stepOffClip;

        // سرنشینان و موجودات فعلی داخل تریگر
        private readonly HashSet<Collider2D> currentOccupants = new HashSet<Collider2D>();
        private Collider2D triggerCollider;
        private bool wasOccupied = false;

        public bool IsOccupied => currentOccupants.Count > 0;
        public int OccupantsCount => currentOccupants.Count;
        public VerticalMovingPlatform ConnectedPlatform => connectedPlatform;

        public void SetConnectedPlatform(VerticalMovingPlatform platform)
        {
            connectedPlatform = platform;
        }

        private void Awake()
        {
            triggerCollider = GetComponent<Collider2D>();
            if (triggerCollider != null)
            {
                triggerCollider.isTrigger = true;
            }

            if (connectedPlatform == null)
            {
                connectedPlatform = FindFirstObjectByType<VerticalMovingPlatform>();
            }

            if (triggerAudioSource == null)
            {
                triggerAudioSource = GetComponent<AudioSource>();
            }
        }

        private void Update()
        {
            // پاکسازی آبجکت‌های حذف یا غیرفعال شده
            CleanDestroyedOccupants();

            // مدیریت فیدبک بصری و صدا
            UpdateVisuals();

            bool isNowOccupied = IsOccupied;
            if (isNowOccupied != wasOccupied)
            {
                wasOccupied = isNowOccupied;
                OnOccupancyChanged(isNowOccupied);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null || other.isTrigger) return;

            // اگر انمی شرطی هنوز کشته نشده باشد، ورود را نادیده بگیر
            if (connectedPlatform != null && !connectedPlatform.IsEnemyConditionMet())
            {
                return;
            }

            if (IsValidOccupant(other))
            {
                currentOccupants.Add(other);
                if (connectedPlatform != null)
                {
                    connectedPlatform.OnTriggerZoneEnter(this, other);
                }
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other == null) return;

            if (currentOccupants.Contains(other))
            {
                currentOccupants.Remove(other);
                if (connectedPlatform != null)
                {
                    connectedPlatform.OnTriggerZoneExit(this, other);
                }
            }
        }

        /// <summary>
        /// بررسی اینکه آیا این کولایدر متعلق به یک موجود مجاز (پلیر، روح، هاست تسخیر شده یا بدنه رها شده) است یا خیر
        /// </summary>
        public bool IsValidOccupant(Collider2D col)
        {
            if (col == null || col.isTrigger) return false;

            GameObject rootObj = col.transform.root.gameObject;

            // ۱. فرم روح پلیر
            if (allowSoul)
            {
                if (col.GetComponentInParent<SoulController>() != null || rootObj.GetComponentInChildren<SoulController>() != null)
                {
                    return true;
                }
            }

            // ۲. بررسی HostController (پلیر فعال یا کالبد هاست رها شده)
            var host = col.GetComponentInParent<HostController>() ?? rootObj.GetComponentInChildren<HostController>();
            if (host != null)
            {
                // هاست در حال کنترل بازیکن
                if (host.IsPossessed || col.CompareTag("Player") || rootObj.CompareTag("Player"))
                {
                    if (allowPossessedHost) return true;
                }

                // بدنه هاست رها شده یا ناک‌داون (حتی با تگ Untagged)
                if (allowKnockedDownHosts)
                {
                    if (requireEverBeenPossessedForBodies)
                    {
                        if (host.HasEverBeenPossessed && (host.IsKnockedDown || CharacterCollisionManager.IsKnockedDown(rootObj)))
                            return true;
                    }
                    else
                    {
                        if (host.IsKnockedDown || CharacterCollisionManager.IsKnockedDown(rootObj) || host.HasEverBeenPossessed)
                            return true;
                    }
                }
            }

            // ۳. بررسی تگ مستقیم پلیر
            if (col.CompareTag("Player") || rootObj.CompareTag("Player"))
            {
                return true;
            }

            // ۴. بررسی دشمنان ناک‌داون شده عمومی در صورت مجاز بودن
            if (allowKnockedDownHosts && !requireEverBeenPossessedForBodies)
            {
                if (CharacterCollisionManager.IsKnockedDown(rootObj))
                {
                    return true;
                }
            }

            return false;
        }

        private void CleanDestroyedOccupants()
        {
            if (currentOccupants.Count == 0) return;

            currentOccupants.RemoveWhere(col => col == null || !col.gameObject.activeInHierarchy);
        }

        private void OnOccupancyChanged(bool occupied)
        {
            if (triggerAudioSource != null)
            {
                if (occupied && stepOnClip != null)
                {
                    triggerAudioSource.PlayOneShot(stepOnClip);
                }
                else if (!occupied && stepOffClip != null)
                {
                    triggerAudioSource.PlayOneShot(stepOffClip);
                }
            }
        }

        private void UpdateVisuals()
        {
            bool unlocked = connectedPlatform == null || connectedPlatform.IsEnemyConditionMet();
            bool occupied = IsOccupied;

            if (lockedVisual != null) lockedVisual.SetActive(!unlocked);
            if (unlockedVisual != null) unlockedVisual.SetActive(unlocked && !occupied);
            if (pressedVisual != null) pressedVisual.SetActive(unlocked && occupied);
        }

        private void OnDrawGizmos()
        {
            Collider2D col = GetComponent<Collider2D>();
            if (col == null) return;

            bool isUnlocked = connectedPlatform == null || connectedPlatform.IsEnemyConditionMet();
            bool occupied = Application.isPlaying ? IsOccupied : false;

            if (!isUnlocked)
            {
                Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.45f); // قرمز: قفل چون انمی زنده است
            }
            else if (occupied)
            {
                Gizmos.color = new Color(0.2f, 1f, 0.9f, 0.75f); // فیروزه‌ای: فشرده/اشغال شده
            }
            else
            {
                Gizmos.color = new Color(0.2f, 0.9f, 0.3f, 0.45f); // سبز: آماده و آنلاک
            }

            Gizmos.DrawCube(col.bounds.center, col.bounds.size);
            Gizmos.color = Color.white;
            Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);

            if (connectedPlatform != null)
            {
                Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.6f);
                Gizmos.DrawLine(col.bounds.center, connectedPlatform.transform.position);
            }
        }
    }
}

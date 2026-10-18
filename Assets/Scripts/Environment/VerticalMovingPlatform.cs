using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.Host;
using HollowHost.Soul;
using HollowHost.AI;
using HollowHost.Combat;

namespace HollowHost.Environment
{
    /// <summary>
    /// پلتفرم متحرک عمودی دو وضعیتی (Vertical Moving Platform):
    /// 
    /// - این پلتفرم در محور عمودی (Y) به اندازه مسافت مشخص شده (travelDistance) رفت و آمد می‌کند.
    /// - پیش‌شرط فعال‌سازی: انمی مشخصی (targetEnemy) باید کشته، ناک‌داون یا تسخیر شده باشد.
    /// - پس از رفع پیش‌شرط، تریگر فعال می‌شود.
    /// 
    /// دارای ۲ حالت کاری قابل انتخاب در اینسپکتور (طبق درخواست):
    /// 
    /// ۱) صورت اول (mode1_ContinuousOnTrigger):
    ///    با یک‌بار ورود پلیر به تریگر، پلتفرم شروع به حرکت رفت و برگشتی می‌کند
    ///    و حتی اگر پلیر از تریگر خارج شود هم به حرکت خود ادامه می‌دهد.
    /// 
    /// ۲) صورت دوم (mode2_MoveOnlyWhileOccupied):
    ///    پلتفرم فقط تا زمانی که تریگر اشغال باشد حرکت می‌کند. با خروج افراد متوقف می‌شود.
    ///    (این حالت با سیستم تسخیر هاست سازگار است؛ پلیر می‌تواند کالبد یک انمی را درون تریگر
    ///    ترک کرده و سپس با روح خارج شده، انمی دیگری را تسخیر کند و سوار پلتفرم شود!)
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class VerticalMovingPlatform : MonoBehaviour
    {
        public enum PlatformState
        {
            Locked,     // انمی شرطی هنوز کشته نشده و تریگر غیرفعال است
            IdleAtStart,// آماده، منتظر ورود به تریگر در نقطه شروع
            MovingToEnd,// در حال حرکت به سمت مقصد (بالا)
            WaitingAtEnd,// توقف کوتاه در بالاترین نقطه
            MovingToStart,// در حال بازگشت به نقطه شروع (پایین)
            WaitingAtStart,// توقف کوتاه در پایین‌ترین نقطه
            PausedMidWay   // متوقف شده در بین مسیر به خاطر خالی شدن تریگر در صورت دوم
        }

        #region Inspector Fields: Behavior Modes
        [Header("--- انتخاب صورت و حالت رفتار پلتفرم ---")]
        [Tooltip("صورت اول: با یکبار ورود به تریگر، پلتفرم تا ابد به حرکت مداوم ادامه می‌دهد (حتی پس از خروج پلیر)")]
        [SerializeField] private bool mode1_ContinuousOnTrigger = false;

        [Tooltip("صورت دوم: پلتفرم فقط هنگام حضور در تریگر حرکت می‌کند و با خروج متوقف می‌شود (مناسب مکانیک رها کردن هاست روی تریگر)")]
        [SerializeField] private bool mode2_MoveOnlyWhileOccupied = true;
        #endregion

        #region Inspector Fields: Prerequisite Enemy
        [Header("--- پیش‌شرط: انمی هدف (Target Enemy) ---")]
        [Tooltip("انمی مشخصی که برای فعال‌سازی تریگر باید کشته، ناک‌داون یا تسخیر شود")]
        [SerializeField] private GameObject targetEnemy;

        [Tooltip("اگر هیچ انمی‌ای اختصاص داده نشود، آیا تریگر از همان ابتدا فعال باشد؟")]
        [SerializeField] private bool activeIfNoEnemyAssigned = false;
        #endregion

        #region Inspector Fields: Trigger References
        [Header("--- تریگر فعال‌ساز (Trigger Connection) ---")]
        [Tooltip("کامپوننت تریگر زون در صحنه (اگر خالی باشد، از فیلد triggerCollider استفاده شده یا در صحنه جستجو می‌شود)")]
        [SerializeField] private PlatformTriggerZone triggerZone;

        [Tooltip("کولایدر تریگر خاص در صحنه (در صورت مشخص شدن، کامپوننت PlatformTriggerZone به صورت خودکار به آن متصل می‌شود)")]
        [SerializeField] private Collider2D triggerCollider;
        #endregion

        #region Inspector Fields: Movement Settings
        [Header("--- تنظیمات حرکت عمودی (Movement Settings) ---")]
        [Tooltip("میزان جابجایی عمودی (فاصله به واحد یونیتی). عدد مثبت = به سمت بالا، عدد منفی = به سمت پایین")]
        [SerializeField] private float travelDistance = 5.0f;

        [Tooltip("سرعت حرکت عمودی پلتفرم (واحد بر ثانیه)")]
        [SerializeField] private float moveSpeed = 2.5f;

        [Tooltip("مدت زمان مکث و توقف پلتفرم در بالاترین و پایین‌ترین نقطه (ثانیه)")]
        [SerializeField] private float waitTimeAtEnds = 1.0f;

        [Tooltip("حرکت نرم و کاهش شتاب در نزدیکی نقاط انتها (SmoothStep)")]
        [SerializeField] private bool useSmoothStep = true;

        [Tooltip("آیا پلتفرم پس از رسیدن به مقصد به طور مداوم رفت و برگشت کند؟")]
        [SerializeField] private bool autoPingPong = true;
        #endregion

        #region Inspector Fields: Mode 2 Extra Settings
        [Header("--- تنظیمات تکمیلی صورت دوم (Mode 2 Options) ---")]
        [Tooltip("هنگامی که تریگر خالی شود: آیا پلتفرم در جای فعلی خود توقف کند (false) یا به آرامی به نقطه شروع بازگردد (true)؟")]
        [SerializeField] private bool returnToStartWhenEmpty = false;

        [Tooltip("سرعت بازگشت پلتفرم به نقطه شروع در صورت خالی شدن تریگر")]
        [SerializeField] private float returnSpeed = 2.5f;
        #endregion

        #region Inspector Fields: Rider & Audio Options
        [Header("--- سرنشینان و افکت‌ها (Riders & Audio) ---")]
        [Tooltip("لایه‌های سرنشینان جهت همراهی فیزیکی دقیق روی پلتفرم")]
        [SerializeField] private LayerMask riderLayers = ~0;

        [Tooltip("صدای حرکت مداوم پلتفرم (لوپ)")]
        [SerializeField] private AudioSource loopMoveAudio;

        [Tooltip("صدای توقف یا رسیدن به انتها")]
        [SerializeField] private AudioSource reachEndAudio;
        #endregion

        // وضعیت داخلی
        private Vector3 startPosition;
        private Vector3 endPosition;
        private Vector3 previousPosition;
        private PlatformState currentState = PlatformState.Locked;
        private bool hasTriggeredOnce = false;
        private float waitTimer = 0f;
        private float moveProgress = 0f; // 0 = start, 1 = end
        private int moveDirection = 1;   // 1 = towards end, -1 = towards start

        private Collider2D platformCollider;
        private Rigidbody2D platformRb;

        public bool Mode1_Continuous => mode1_ContinuousOnTrigger;
        public bool Mode2_OccupiedOnly => mode2_MoveOnlyWhileOccupied;
        public PlatformState CurrentState => currentState;
        public Vector3 StartPosition => startPosition;
        public Vector3 EndPosition => endPosition;

#if UNITY_EDITOR
        private bool prevMode1;
        private bool prevMode2;
#endif

        private void OnValidate()
        {
#if UNITY_EDITOR
            // حفظ انحصار دوجانبه فیلدها در اینسپکتور (Mutually Exclusive Toggles)
            if (mode1_ContinuousOnTrigger != prevMode1)
            {
                mode2_MoveOnlyWhileOccupied = !mode1_ContinuousOnTrigger;
            }
            else if (mode2_MoveOnlyWhileOccupied != prevMode2)
            {
                mode1_ContinuousOnTrigger = !mode2_MoveOnlyWhileOccupied;
            }

            if (!mode1_ContinuousOnTrigger && !mode2_MoveOnlyWhileOccupied)
            {
                mode2_MoveOnlyWhileOccupied = true;
            }

            prevMode1 = mode1_ContinuousOnTrigger;
            prevMode2 = mode2_MoveOnlyWhileOccupied;
#endif
        }

        private void Awake()
        {
            startPosition = transform.position;
            endPosition = startPosition + Vector3.up * travelDistance;
            previousPosition = transform.position;

            platformCollider = GetComponent<Collider2D>();
            platformRb = GetComponent<Rigidbody2D>();

            if (platformRb != null)
            {
                platformRb.bodyType = RigidbodyType2D.Kinematic;
                platformRb.simulated = true;
            }

            SetupTriggerReference();
        }

        private void Start()
        {
            previousPosition = transform.position;
            currentState = IsEnemyConditionMet() ? PlatformState.IdleAtStart : PlatformState.Locked;
        }

        private void SetupTriggerReference()
        {
            // ۱. اگر تریگر زون به طور مستقیم ست شده باشد
            if (triggerZone != null)
            {
                triggerZone.SetConnectedPlatform(this);
                return;
            }

            // ۲. اگر کولایدر تریگر به تنهایی ست شده باشد
            if (triggerCollider != null)
            {
                triggerZone = triggerCollider.GetComponent<PlatformTriggerZone>();
                if (triggerZone == null)
                {
                    triggerZone = triggerCollider.gameObject.AddComponent<PlatformTriggerZone>();
                }
                triggerZone.SetConnectedPlatform(this);
                return;
            }

            // ۳. اگر هیچ‌کدام ست نشده باشد، در صحنه جستجو می‌کنیم
            triggerZone = FindFirstObjectByType<PlatformTriggerZone>();
            if (triggerZone != null)
            {
                triggerZone.SetConnectedPlatform(this);
            }
        }

        private void FixedUpdate()
        {
            if (HollowHost.UI.PauseMenuController.IsPaused) return;

            // ۱. بررسی شرط مرگ انمی
            bool enemyCleared = IsEnemyConditionMet();

            if (!enemyCleared)
            {
                currentState = PlatformState.Locked;
                StopMoveAudio();
                return;
            }
            else if (currentState == PlatformState.Locked)
            {
                currentState = PlatformState.IdleAtStart;
            }

            // ۲. تعیین وضعیت فعال بودن پلتفرم بر اساس حالت انتخابی
            bool isPlatformActive = false;

            if (mode1_ContinuousOnTrigger)
            {
                // صورت اول: اگر یک‌بار فعال شد، برای همیشه حرکت می‌کند
                isPlatformActive = hasTriggeredOnce;
            }
            else // mode2_MoveOnlyWhileOccupied
            {
                // صورت دوم: فقط تا زمانی که تریگر اشغال است فعال است
                bool isOccupied = triggerZone != null && triggerZone.IsOccupied;
                isPlatformActive = isOccupied;
            }

            // ۳. اجرای حرکت پلتفرم بر اساس وضعیت
            HandlePlatformMovement(isPlatformActive);

            // ۴. جابجایی دقیق سرنشینان بالای پلتفرم بدون لغزش یا افت فیزیک
            MoveRidersSmoothly();

            previousPosition = transform.position;
        }

        /// <summary>
        /// بررسی جامع اینکه آیا انمی هدف کشته، ناک‌داون یا نابود شده است یا خیر
        /// </summary>
        public bool IsEnemyConditionMet()
        {
            if (targetEnemy == null)
            {
                return activeIfNoEnemyAssigned;
            }

            // دیستروی شده یا غیرفعال در صحنه
            if (!targetEnemy.activeInHierarchy) return true;

            // تسخیر شده یا ناک‌داون در سیستم HostController
            var host = targetEnemy.GetComponentInChildren<HostController>() ?? targetEnemy.GetComponentInParent<HostController>();
            if (host != null)
            {
                if (host.IsPossessed || host.IsKnockedDown || host.gameObject.CompareTag("Player"))
                    return true;
            }

            // سیستم سراسری مدیریت برخورد و ناک‌داون
            if (CharacterCollisionManager.IsKnockedDown(targetEnemy))
                return true;

            // هوش مصنوعی‌های اختصاصی دشمنان
            var needle = targetEnemy.GetComponentInChildren<NeedleAI>() ?? targetEnemy.GetComponentInParent<NeedleAI>();
            if (needle != null && (!needle.enabled || needle.CurrentHealth <= 0))
                return true;

            var giant = targetEnemy.GetComponentInChildren<GiantAI>() ?? targetEnemy.GetComponentInParent<GiantAI>();
            if (giant != null && (!giant.enabled || giant.CurrentState == GiantState.KnockedDown || giant.CurrentHealth <= 0))
                return true;

            var chime = targetEnemy.GetComponentInChildren<ChimeAI>() ?? targetEnemy.GetComponentInParent<ChimeAI>();
            if (chime != null && (!chime.enabled || chime.IsKnockedDown || chime.IsSurrendered || chime.CurrentHealth <= 0))
                return true;

            var boss = targetEnemy.GetComponentInChildren<BossAI>() ?? targetEnemy.GetComponentInParent<BossAI>();
            if (boss != null && (!boss.enabled || boss.CurrentState == BossState.KnockedDown || boss.CurrentHealth <= 0))
                return true;

            // تغییر تگ دشمن از Enemy به Untagged
            if (!targetEnemy.CompareTag("Enemy") && (host != null || chime != null || giant != null || needle != null))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// فعال‌سازی پلتفرم توسط صفحه فشاری (Pressure Plate) یا تریگر خارجی به همراه شروع حرکت پیوسته
        /// </summary>
        /// <param name="bypassEnemyCondition">در صورت true بودن، شرط مرگ انمی نادیده گرفته شده و پلتفرم آنلاک می‌شود</param>
        public void TriggerPlatform(bool bypassEnemyCondition = true)
        {
            if (bypassEnemyCondition)
            {
                activeIfNoEnemyAssigned = true;
                targetEnemy = null;
            }

            hasTriggeredOnce = true;
            mode1_ContinuousOnTrigger = true;
            mode2_MoveOnlyWhileOccupied = false;

            if (currentState == PlatformState.Locked || currentState == PlatformState.IdleAtStart || currentState == PlatformState.PausedMidWay)
            {
                currentState = PlatformState.MovingToEnd;
            }
        }

        /// <summary>
        /// فراخوانی شده از PlatformTriggerZone هنگام ورود هر موجود مجاز
        /// </summary>
        public void OnTriggerZoneEnter(PlatformTriggerZone zone, Collider2D occupant)
        {
            if (!IsEnemyConditionMet()) return;

            if (mode1_ContinuousOnTrigger)
            {
                hasTriggeredOnce = true;
                if (currentState == PlatformState.IdleAtStart || currentState == PlatformState.PausedMidWay)
                {
                    currentState = PlatformState.MovingToEnd;
                }
            }
            else // Mode 2
            {
                if (currentState == PlatformState.IdleAtStart || currentState == PlatformState.PausedMidWay)
                {
                    currentState = moveDirection >= 0 ? PlatformState.MovingToEnd : PlatformState.MovingToStart;
                }
            }
        }

        /// <summary>
        /// فراخوانی شده از PlatformTriggerZone هنگام خروج موجود
        /// </summary>
        public void OnTriggerZoneExit(PlatformTriggerZone zone, Collider2D occupant)
        {
            if (!mode1_ContinuousOnTrigger && mode2_MoveOnlyWhileOccupied)
            {
                // در صورت دوم، اگر تریگر کاملاً خالی شد، پلتفرم متوقف شده یا به نقطه شروع بازمی‌گردد
                if (zone != null && !zone.IsOccupied)
                {
                    if (returnToStartWhenEmpty)
                    {
                        currentState = PlatformState.MovingToStart;
                    }
                    else
                    {
                        currentState = PlatformState.PausedMidWay;
                    }
                }
            }
        }

        #region Movement Logic
        private void HandlePlatformMovement(bool isPlatformActive)
        {
            float totalDistance = Mathf.Abs(travelDistance);
            if (totalDistance < 0.001f) return;

            // در صورتی که پلتفرم غیرفعال شده باشد (در حالت ۲ با خالی شدن تریگر)
            if (!isPlatformActive)
            {
                if (mode2_MoveOnlyWhileOccupied && returnToStartWhenEmpty)
                {
                    // بازگشت نرم به نقطه شروع
                    if (Vector3.Distance(transform.position, startPosition) > 0.01f)
                    {
                        PlayMoveAudio();
                        float step = (returnSpeed / totalDistance) * Time.fixedDeltaTime;
                        moveProgress = Mathf.MoveTowards(moveProgress, 0f, step);
                        ApplyPosition();
                        return;
                    }
                    else
                    {
                        transform.position = startPosition;
                        moveProgress = 0f;
                        moveDirection = 1;
                        currentState = PlatformState.IdleAtStart;
                        StopMoveAudio();
                        return;
                    }
                }
                else
                {
                    // توقف در جا
                    StopMoveAudio();
                    if (currentState == PlatformState.MovingToEnd || currentState == PlatformState.MovingToStart)
                    {
                        currentState = PlatformState.PausedMidWay;
                    }
                    return;
                }
            }

            // پلتفرم فعال است: اجرای رفتار ماشین وضعیت
            PlayMoveAudio();

            switch (currentState)
            {
                case PlatformState.IdleAtStart:
                case PlatformState.PausedMidWay:
                    currentState = moveDirection >= 0 ? PlatformState.MovingToEnd : PlatformState.MovingToStart;
                    break;

                case PlatformState.MovingToEnd:
                    {
                        float step = (moveSpeed / totalDistance) * Time.fixedDeltaTime;
                        moveProgress = Mathf.MoveTowards(moveProgress, 1f, step);
                        ApplyPosition();

                        if (moveProgress >= 1f)
                        {
                            transform.position = endPosition;
                            PlayReachEndAudio();

                            if (autoPingPong)
                            {
                                currentState = PlatformState.WaitingAtEnd;
                                waitTimer = waitTimeAtEnds;
                            }
                            else
                            {
                                currentState = PlatformState.PausedMidWay;
                            }
                        }
                    }
                    break;

                case PlatformState.WaitingAtEnd:
                    {
                        waitTimer -= Time.fixedDeltaTime;
                        StopMoveAudio();

                        if (waitTimer <= 0f)
                        {
                            moveDirection = -1;
                            currentState = PlatformState.MovingToStart;
                        }
                    }
                    break;

                case PlatformState.MovingToStart:
                    {
                        float step = (moveSpeed / totalDistance) * Time.fixedDeltaTime;
                        moveProgress = Mathf.MoveTowards(moveProgress, 0f, step);
                        ApplyPosition();

                        if (moveProgress <= 0f)
                        {
                            transform.position = startPosition;
                            PlayReachEndAudio();

                            if (autoPingPong)
                            {
                                currentState = PlatformState.WaitingAtStart;
                                waitTimer = waitTimeAtEnds;
                            }
                            else
                            {
                                currentState = PlatformState.IdleAtStart;
                            }
                        }
                    }
                    break;

                case PlatformState.WaitingAtStart:
                    {
                        waitTimer -= Time.fixedDeltaTime;
                        StopMoveAudio();

                        if (waitTimer <= 0f)
                        {
                            moveDirection = 1;
                            currentState = PlatformState.MovingToEnd;
                        }
                    }
                    break;
            }
        }

        private void ApplyPosition()
        {
            float t = moveProgress;
            if (useSmoothStep)
            {
                t = Mathf.SmoothStep(0f, 1f, t);
            }

            Vector3 targetPos = Vector3.Lerp(startPosition, endPosition, t);

            if (platformRb != null)
            {
                platformRb.MovePosition(targetPos);
            }
            else
            {
                transform.position = targetPos;
            }
        }
        #endregion

        #region Rider Movement Compensation
        /// <summary>
        /// همراه کردن کاراکترهای ایستاده بر روی پلتفرم با جابجایی پلتفرم
        /// برای جلوگیری از لغزش، پرش، یا افتادن در هنگام فرود پلتفرم
        /// </summary>
        private void MoveRidersSmoothly()
        {
            Vector3 deltaMove = transform.position - previousPosition;
            if (deltaMove.sqrMagnitude < 0.000001f || platformCollider == null) return;

            Bounds bounds = platformCollider.bounds;
            // بررسی ناحیه بالای سطح پلتفرم
            Vector2 checkCenter = new Vector2(bounds.center.x, bounds.max.y + 0.12f);
            Vector2 checkSize = new Vector2(bounds.size.x * 0.96f, 0.24f);

            Collider2D[] hits = Physics2D.OverlapBoxAll(checkCenter, checkSize, 0f, riderLayers);
            HashSet<Transform> movedRoots = new HashSet<Transform>();

            foreach (var hit in hits)
            {
                if (hit == null || hit == platformCollider || hit.isTrigger) continue;

                Transform rootTransform = hit.transform.root;
                if (movedRoots.Contains(rootTransform)) continue;
                movedRoots.Add(rootTransform);

                // اگر کاراکتر در حال پرش مستقیم به بالا باشد، به اجبار به پایین کشیده نشود
                Rigidbody2D riderRb = hit.attachedRigidbody;
                if (riderRb != null && riderRb.bodyType == RigidbodyType2D.Dynamic)
                {
                    if (deltaMove.y < 0 && riderRb.linearVelocity.y > 0.15f)
                    {
                        continue;
                    }
                    riderRb.position += (Vector2)deltaMove;
                }
                else
                {
                    rootTransform.position += deltaMove;
                }
            }
        }
        #endregion

        #region Audio Helpers
        private void PlayMoveAudio()
        {
            if (loopMoveAudio != null && !loopMoveAudio.isPlaying)
            {
                loopMoveAudio.Play();
            }
        }

        private void StopMoveAudio()
        {
            if (loopMoveAudio != null && loopMoveAudio.isPlaying)
            {
                loopMoveAudio.Stop();
            }
        }

        private void PlayReachEndAudio()
        {
            if (reachEndAudio != null)
            {
                reachEndAudio.Play();
            }
        }
        #endregion

        #region Editor Gizmos
        private void OnDrawGizmos()
        {
            Vector3 start = Application.isPlaying ? startPosition : transform.position;
            Vector3 end = Application.isPlaying ? endPosition : (start + Vector3.up * travelDistance);

            // ۱. خط مسیر حرکت عمودی
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.85f);
            Gizmos.DrawLine(start, end);

            // ۲. نقاط شروع و پایان
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(start, 0.25f);
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(end, 0.25f);

            // ۳. کادر شبیه‌سازی ابعاد پلتفرم در نقطه مقصد
            Collider2D col = GetComponent<Collider2D>();
            if (col != null)
            {
                Vector3 offsetToEnd = end - start;
                Gizmos.color = new Color(1f, 0.2f, 0.9f, 0.35f);
                Gizmos.DrawWireCube(col.bounds.center + offsetToEnd, col.bounds.size);
            }

            // ۴. فلش نشان‌دهنده جهت حرکت اولیه
            Gizmos.color = travelDistance >= 0 ? Color.green : Color.red;
            Vector3 midPoint = (start + end) * 0.5f;
            Vector3 arrowDir = travelDistance >= 0 ? Vector3.up : Vector3.down;
            Gizmos.DrawRay(midPoint, arrowDir * 0.75f);

            // ۵. خط اتصال به انمی هدف
            if (targetEnemy != null)
            {
                Gizmos.color = new Color(1f, 0.3f, 0.1f, 0.6f);
                Gizmos.DrawLine(start, targetEnemy.transform.position);
            }

            // ۶. خط اتصال به تریگر
            Transform triggerTransform = triggerZone != null ? triggerZone.transform : (triggerCollider != null ? triggerCollider.transform : null);
            if (triggerTransform != null)
            {
                Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.6f);
                Gizmos.DrawLine(start, triggerTransform.position);
            }
        }
        #endregion
    }
}

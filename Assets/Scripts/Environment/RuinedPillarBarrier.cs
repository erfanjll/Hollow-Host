using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.Host;
using HollowHost.AI;
using HollowHost.CameraSystem;
using HollowHost.Combat;
using HollowHost.Save;

namespace HollowHost.Environment
{
    /// <summary>
    /// کنترلر موانع ستونی خراب‌شده (DarkBack1_Prop_Ruined_Pillar):
    /// - اول بازی ستون پایین است و مسیر پلیر را کاملاً مسدود نگه می‌دارد تا مانع پیشروی شود.
    /// - وقتی انمی‌های لیست اینسپکتور ناک شوند (از حالت انمی به حالت پذیرای هاست بروند)، ستون همچنان پایین می‌ماند.
    /// - وقتی پلیر به ستون نزدیک شد، تریگر بررسی می‌کند که آیا تمام انمی‌ها ناک شده‌اند یا خیر:
    ///    * اگر نشدن: ستون بالا نمی‌رود و بسته می‌ماند.
    ///    * اگر شدن: ستون به نرمی به بالا حرکت کرده و راه را باز می‌کند.
    /// - پس از رد شدن پلیر از ستون، ستون پایین آمده، با گرد و خاک و لرزش فرود می‌آید و برای همیشه قفل می‌شود.
    /// - تمام انمی‌ها و هاست‌های ناک‌شده قبل از ستون برای بهینه‌سازی دیستروی می‌شوند.
    /// - وضعیت عبور از ستون با سیستم چک‌پوینت و Save/Load هماهنگ و ماندگار است.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class RuinedPillarBarrier : MonoBehaviour
    {
        public enum PillarState
        {
            Closed,
            Opening,
            Open,
            Closing,
            LockedDown
        }

        [Header("Pillar Identification & Persistence (شناسه یکتای ستون)")]
        [Tooltip("شناسه یکتای ستون برای ذخیره‌سازی وضعیت عبور در فایل Save چک‌پوینت")]
        [SerializeField] private string pillarId = "RuinedPillar_1";

        [Header("Opening Requirements (انمی‌های شرط باز شدن)")]
        [Tooltip("لیست انمی‌هایی که برای بالا رفتن ستون باید ناک‌داون (پذیرای هاست) یا تسخیر یا نابود شوند")]
        [SerializeField] private List<GameObject> requiredEnemies = new List<GameObject>();

        [Tooltip("اگر هیچ انمی‌ای در لیست نباشد، ستون بسته و مسدود باقی بماند تا مانع پیشروی بازیکن در اول بازی شود")]
        [SerializeField] private bool stayClosedIfNoEnemiesAssigned = true;

        [Header("Approach Trigger Settings (تنظیمات تشخیص نزدیکی و تریگر بررسی انمی‌ها)")]
        [Tooltip("فاصله افقی (X) از ستون به سمت چپ که وقتی پلیر وارد آن شد، شرط ناک بودن انمی‌ها بررسی می‌شود")]
        [SerializeField] private float approachDistance = 4.2f;

        [Tooltip("محدوده عمودی (Y) برای تشخیص حضور بازیکن در مقابل ستون")]
        [SerializeField] private float approachVerticalRange = 4.5f;

        [Tooltip("اگر مایلید از یک کولایدر تریگر دلخواه در صحنه استفاده کنید، می‌توانید آن را اینجا قرار دهید")]
        [SerializeField] private Collider2D customApproachTrigger = null;

        [Header("Movement Settings (تنظیمات حرکت عمودی ستون)")]
        [Tooltip("میزان ارتفاعی که ستون به سمت بالا باز می‌شود تا راه عبور باز شود")]
        [SerializeField] private float openHeightOffset = 5.8f;

        [Tooltip("سرعت حرکت عمودی ستون به سمت بالا")]
        [SerializeField] private float openSpeed = 3.2f;

        [Tooltip("سرعت فرود و بسته شدن ستون پس از عبور پلیر")]
        [SerializeField] private float closeSpeed = 5.0f;

        [Header("Passage & Permanent Lock (تشخیص عبور و قفل دائمی)")]
        [Tooltip("فاصله X بعد از ستون که پس از عبور پلیر، ستون فرود آمده و برای همیشه قفل می‌شود")]
        [SerializeField] private float passThresholdDistance = 1.6f;

        [Tooltip("آیا تمام انمی‌ها و هاست‌های ناک‌شده قبل از این ستون پس از عبور پلیر برای بهینه‌سازی حذف شوند؟")]
        [SerializeField] private bool autoCleanupEntitiesBeforePillar = true;

        [Tooltip("لیست دستی اشیاء اضافی قبل از ستون جهت حذف پس از عبور پلیر")]
        [SerializeField] private List<GameObject> extraObjectsToCleanup = new List<GameObject>();

        [Header("Effects & Feedback")]
        [SerializeField] private bool screenShakeOnClose = true;
        [SerializeField] private float shakeMagnitude = 0.12f;

        [Header("Warning UI (نمایش بنر هشدار گوتیک در صورت عدم صعود ستون)")]
        [Tooltip("آیا در صورت نزدیک شدن بازیکن و آماده نبودن شرایط (ناک نشدن انمی‌ها)، پنل هشدار گوتیک ۳ ثانیه در صفحه نشان داده شود؟")]
        [SerializeField] private bool showWarningPanelOnBlocked = true;

        [Tooltip("مقیاس اندازه پنل هشدار گوتیک (تنظیم سایز در اینسپکتور)")]
        [Range(0.1f, 3.5f)]
        [SerializeField] private float warningPanelScale = 0.55f;

        [Tooltip("موقعیت عمودی (Y) پنل هشدار نسبت به مرکز صفحه (به پیکسل بر مبنای رزولوشن 1080p). مقادیر مثبت بنر را بالاتر می‌برند.")]
        [Range(-600f, 600f)]
        [SerializeField] private float warningPanelOffsetY = 240f;

        [Tooltip("فاصله زمانی بین تکرار نمایش هشدار به ثانیه برای جلوگیری از اسپم شدن")]
        [SerializeField] private float warningCooldown = 3.5f;

        // وضعیت داخلی
        private PillarState currentState = PillarState.Closed;
        private Vector3 closedPosition;
        private Vector3 openTargetPosition;
        private bool isInitialized = false;
        private bool isPlayerInTriggerZone = false;
        private float lastLogTime = -10f;
        private float lastWarningTime = -10f;

        public string PillarId
        {
            get
            {
                if (!string.IsNullOrEmpty(pillarId) && pillarId != "RuinedPillar" && pillarId != "RuinedPillar_1")
                {
                    return pillarId;
                }
                return $"{gameObject.name}_{Mathf.RoundToInt(transform.position.x)}";
            }
        }
        public PillarState CurrentState => currentState;
        public bool IsLockedDown => currentState == PillarState.LockedDown;

        private void Awake()
        {
            closedPosition = transform.position;
            openTargetPosition = closedPosition + new Vector3(0f, openHeightOffset, 0f);

            var rb = GetComponent<Rigidbody2D>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody2D>();
            }
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            EnsureApproachTriggerExists();
        }

        private void Start()
        {
            InitializeFromSave();
        }

        /// <summary>
        /// اطمینان از وجود یک Trigger Collider2D روی فرزند ستون برای ثبت فیزیکی ورود بازیکن
        /// </summary>
        private void EnsureApproachTriggerExists()
        {
            if (customApproachTrigger != null) return;

            Transform child = transform.Find("ApproachTrigger");
            if (child != null)
            {
                customApproachTrigger = child.GetComponent<Collider2D>();
                var bridge = child.GetComponent<RuinedPillarTriggerBridge>();
                if (bridge == null)
                {
                    bridge = child.gameObject.AddComponent<RuinedPillarTriggerBridge>();
                }
                bridge.Initialize(this);
                return;
            }

            // ایجاد خودکار آبجکت تریگر با BoxCollider2D روبروی ستون
            GameObject triggerObj = new GameObject("ApproachTrigger");
            triggerObj.transform.SetParent(transform, false);

            float scaleX = Mathf.Max(0.001f, Mathf.Abs(transform.localScale.x));
            float scaleY = Mathf.Max(0.001f, Mathf.Abs(transform.localScale.y));

            triggerObj.transform.localPosition = new Vector3(-approachDistance * 0.5f / scaleX, 0f, 0f);
            triggerObj.layer = gameObject.layer;

            BoxCollider2D boxCol = triggerObj.AddComponent<BoxCollider2D>();
            boxCol.isTrigger = true;
            boxCol.size = new Vector2(approachDistance / scaleX, (approachVerticalRange * 2f) / scaleY);

            var newBridge = triggerObj.AddComponent<RuinedPillarTriggerBridge>();
            newBridge.Initialize(this);

            customApproachTrigger = boxCol;
        }

        /// <summary>
        /// بررسی وضعیت ذخیره در فایل SaveManager:
        /// اگر بازیکن قبلاً از این ستون رد شده و به چک‌پوینت رسیده باشد، ستون فوراً پایین و قفل قرار می‌گیرد.
        /// </summary>
        public void InitializeFromSave()
        {
            if (isInitialized) return;

            if (SaveManager.Instance != null && SaveManager.Instance.HasPassedPillar(PillarId))
            {
                transform.position = closedPosition;
                currentState = PillarState.LockedDown;
                CleanupPreviousEntities();
                isInitialized = true;
                return;
            }

            isInitialized = true;
        }

        private void Update()
        {
            switch (currentState)
            {
                case PillarState.Closed:
                    // ۱. ستون در شروع بازی و در حین مبارزه پایین و مانع است.
                    // ۲. حتی پس از ناک شدن انمی‌ها، ستون پایین می‌ماند تا زمانی که پلیر نزدیک شود.
                    // ۳. وقتی پلیر به ستون نزدیک شد، تریگر بررسی می‌کند:
                    //    - اگر انمی‌ها ناک نشده باشند -> بالا نمی‌رود.
                    //    - اگر تمام انمی‌ها ناک شده باشند -> بالا می‌رود.
                    if (IsPlayerApproaching())
                    {
                        if (AreAllRequiredEnemiesCleared(out int remainingActive))
                        {
                            StartOpening();
                        }
                        else
                        {
                            // اگر نشدن بالا نره و بنر ۳ ثانیه‌ای هشدار گوتیک در وسط صفحه ظاهر شود
                            if (showWarningPanelOnBlocked && Time.time - lastWarningTime >= warningCooldown)
                            {
                                lastWarningTime = Time.time;
                                HollowHost.UI.GothicWarningUI.ShowWarning(3.0f, warningPanelScale, warningPanelOffsetY);
                            }

                            if (Time.time - lastLogTime > 4.0f)
                            {
                                lastLogTime = Time.time;
                                Debug.Log($"<color=orange>[RuinedPillarBarrier] Player approached '{PillarId}', but {remainingActive} enemies are still active (not knocked down). Pillar stays CLOSED.</color>");
                            }
                        }
                    }
                    break;

                case PillarState.Opening:
                    transform.position = Vector3.MoveTowards(transform.position, openTargetPosition, openSpeed * Time.deltaTime);
                    if (Vector3.Distance(transform.position, openTargetPosition) < 0.02f)
                    {
                        transform.position = openTargetPosition;
                        currentState = PillarState.Open;
                        Debug.Log($"<color=cyan>[RuinedPillarBarrier] Pillar '{PillarId}' is now fully OPEN. Awaiting player passage.</color>");
                    }
                    break;

                case PillarState.Open:
                    CheckPlayerPassage();
                    break;

                case PillarState.Closing:
                    transform.position = Vector3.MoveTowards(transform.position, closedPosition, closeSpeed * Time.deltaTime);
                    if (Vector3.Distance(transform.position, closedPosition) < 0.02f)
                    {
                        transform.position = closedPosition;
                        OnFullyClosedAndLocked();
                    }
                    break;

                case PillarState.LockedDown:
                    // ستون برای همیشه قفل و غیرقابل بازگشت است
                    break;
            }
        }

        /// <summary>
        /// بررسی اینکه آیا بازیکن به محدوده تریگر نزدیکی ستون رسیده است یا خیر
        /// (هم با تریگر فیزیکی و هم با محاسبه فاصله مطمئن)
        /// </summary>
        public bool IsPlayerApproaching()
        {
            if (isPlayerInTriggerZone) return true;

            Transform playerT = GetCurrentPlayerTransform();
            if (playerT == null) return false;

            if (customApproachTrigger != null)
            {
                var playerCols = playerT.GetComponentsInChildren<Collider2D>();
                foreach (var col in playerCols)
                {
                    if (col != null && !col.isTrigger && customApproachTrigger.IsTouching(col))
                    {
                        return true;
                    }
                }
            }

            float dx = transform.position.x - playerT.position.x;
            float dy = Mathf.Abs(transform.position.y - playerT.position.y);

            // بازیکن قبل از ستون (dx >= -0.5f) و در محدوده approachDistance باشد
            return dx >= -0.5f && dx <= approachDistance && dy <= approachVerticalRange;
        }

        /// <summary>
        /// بررسی اینکه آیا یک شیء دشمن ناک‌داون، تسخیر، کشته یا پذیرای هاست شده است یا خیر
        /// </summary>
        public bool IsEnemyCleared(GameObject enemyObj, Transform playerT)
        {
            if (enemyObj == null) return true; // دیستروی شده است
            if (!enemyObj.activeInHierarchy) return true; // غیرفعال در هایرارکی

            // ۱. اگر این آبجکت همان کاراکتر فعلی بازیکن باشد (مثلا پلیر هاست را عوض کرده و درون این بدن است)
            if (playerT != null)
            {
                if (enemyObj == playerT.gameObject || enemyObj.transform.root == playerT.root || enemyObj.transform.IsChildOf(playerT))
                    return true;
            }
            if (enemyObj.CompareTag("Player"))
                return true;

            // ۲. بررسی HostController (آیا تسخیر شده یا ناک‌داون است؟)
            var host = enemyObj.GetComponentInChildren<HostController>() ?? enemyObj.GetComponentInParent<HostController>();
            if (host != null)
            {
                if (host.IsPossessed || host.IsKnockedDown || host.gameObject.CompareTag("Player"))
                    return true;
            }

            // ۳. بررسی CharacterCollisionManager (ثبت حالت ناک‌داون سراسری)
            if (CharacterCollisionManager.IsKnockedDown(enemyObj))
                return true;

            // ۴. بررسی هوش مصنوعی ChimeAI (جاولین)
            var chime = enemyObj.GetComponentInChildren<ChimeAI>() ?? enemyObj.GetComponentInParent<ChimeAI>();
            if (chime != null)
            {
                if (chime.IsKnockedDown || chime.IsSurrendered || !chime.enabled)
                    return true;
            }

            // ۵. بررسی هوش مصنوعی GiantAI (غول)
            var giant = enemyObj.GetComponentInChildren<GiantAI>() ?? enemyObj.GetComponentInParent<GiantAI>();
            if (giant != null)
            {
                if (giant.IsKnockedDown || !giant.enabled)
                    return true;
            }

            // ۶. بررسی هوش مصنوعی NeedleAI (ران / کاتانا)
            var needle = enemyObj.GetComponentInChildren<NeedleAI>() ?? enemyObj.GetComponentInParent<NeedleAI>();
            if (needle != null)
            {
                if (needle.IsKnockedDown || !needle.enabled)
                    return true;
            }

            // ۷. بررسی هوش مصنوعی BossAI (باس)
            var boss = enemyObj.GetComponentInChildren<BossAI>() ?? enemyObj.GetComponentInParent<BossAI>();
            if (boss != null)
            {
                if (boss.IsKnockedDown || !boss.enabled)
                    return true;
            }

            // ۸. بررسی تغییر تگ از Enemy به Untagged (تمام انمی‌ها به محض ناک شدن Untagged می‌شوند)
            if (!enemyObj.CompareTag("Enemy"))
            {
                if (host != null || chime != null || giant != null || needle != null)
                    return true;
            }

            // ۹. بررسی وضعیت انیماتور: آیا انیمیشن KnockedDown یا Rest در حال پخش است؟
            var anim = enemyObj.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                var state = anim.GetCurrentAnimatorStateInfo(0);
                if (state.IsName("KnockedDown") || state.IsName("KnockedDown_Rest") || state.IsName("Rest"))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// بررسی شرط باز شدن: آیا تمام انمی‌های پیش‌نیاز ناک‌داون یا پاک‌سازی شده‌اند؟
        /// </summary>
        public bool AreAllRequiredEnemiesCleared(out int remainingActiveCount)
        {
            remainingActiveCount = 0;
            Transform playerT = GetCurrentPlayerTransform();

            // جمع‌آوری انمی‌ها از requiredEnemies و extraObjectsToCleanup (تا اگر کاربر در هر کدام گذاشت کار کند)
            List<GameObject> enemiesToCheck = new List<GameObject>();
            if (requiredEnemies != null)
            {
                for (int i = 0; i < requiredEnemies.Count; i++)
                {
                    if (requiredEnemies[i] != null && !enemiesToCheck.Contains(requiredEnemies[i]))
                        enemiesToCheck.Add(requiredEnemies[i]);
                }
            }
            if (extraObjectsToCleanup != null)
            {
                for (int i = 0; i < extraObjectsToCleanup.Count; i++)
                {
                    if (extraObjectsToCleanup[i] != null && !enemiesToCheck.Contains(extraObjectsToCleanup[i]))
                        enemiesToCheck.Add(extraObjectsToCleanup[i]);
                }
            }

            // اگر هیچ انمی‌ای در لیست‌ها تعریف نشده باشد، تمام انمی‌های صحنه قبل از این ستون را خودکار بررسی کن
            if (enemiesToCheck.Count == 0)
            {
                float pillarX = transform.position.x;
                foreach (var n in FindObjectsByType<NeedleAI>(FindObjectsInactive.Exclude))
                {
                    if (n != null && n.transform.position.x < pillarX && !enemiesToCheck.Contains(n.gameObject))
                        enemiesToCheck.Add(n.gameObject);
                }
                foreach (var c in FindObjectsByType<ChimeAI>(FindObjectsInactive.Exclude))
                {
                    if (c != null && c.transform.position.x < pillarX && !enemiesToCheck.Contains(c.gameObject))
                        enemiesToCheck.Add(c.gameObject);
                }
                foreach (var g in FindObjectsByType<GiantAI>(FindObjectsInactive.Exclude))
                {
                    if (g != null && g.transform.position.x < pillarX && !enemiesToCheck.Contains(g.gameObject))
                        enemiesToCheck.Add(g.gameObject);
                }
                foreach (var b in FindObjectsByType<BossAI>(FindObjectsInactive.Exclude))
                {
                    if (b != null && b.transform.position.x < pillarX && !enemiesToCheck.Contains(b.gameObject))
                        enemiesToCheck.Add(b.gameObject);
                }
                foreach (var t in GameObject.FindGameObjectsWithTag("Enemy"))
                {
                    if (t != null && t.transform.position.x < pillarX && !enemiesToCheck.Contains(t))
                        enemiesToCheck.Add(t);
                }

                if (enemiesToCheck.Count == 0)
                {
                    if (stayClosedIfNoEnemiesAssigned)
                    {
                        remainingActiveCount = 1;
                        return false;
                    }
                    return true;
                }
            }

            for (int i = 0; i < enemiesToCheck.Count; i++)
            {
                GameObject enemyObj = enemiesToCheck[i];
                if (IsEnemyCleared(enemyObj, playerT))
                {
                    continue;
                }

                // این انمی هنوز زنده، سرپا و فعال است و هنوز ناک نشده است
                remainingActiveCount++;
            }

            return remainingActiveCount == 0;
        }

        public bool AreAllRequiredEnemiesCleared()
        {
            return AreAllRequiredEnemiesCleared(out _);
        }

        private void StartOpening()
        {
            currentState = PillarState.Opening;
            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnDustPuff(transform.position, 1.5f);
            }
            if (screenShakeOnClose && CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(0.15f, 0.06f);
            }
            Debug.Log($"<color=green>[RuinedPillarBarrier] All required enemies for '{PillarId}' are knocked down! Pillar is rising up...</color>");
        }

        /// <summary>
        /// بررسی اینکه آیا بازیکن از محل ستون به سمت جلو عبور کرده است یا خیر
        /// </summary>
        private void CheckPlayerPassage()
        {
            Transform playerT = GetCurrentPlayerTransform();
            if (playerT == null) return;

            // اگر بازیکن از موقعیت ستون به اندازه passThresholdDistance در جهت X رد شد
            if (playerT.position.x > transform.position.x + passThresholdDistance)
            {
                TriggerClosing();
            }
        }

        private void TriggerClosing()
        {
            currentState = PillarState.Closing;
            Debug.Log($"<color=yellow>[RuinedPillarBarrier] Player passed pillar '{PillarId}'. Dropping pillar to lock entrance permanently!</color>");
        }

        private void OnFullyClosedAndLocked()
        {
            currentState = PillarState.LockedDown;

            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnDustPuff(transform.position, 2.2f);
            }
            if (screenShakeOnClose && CameraFollow.Instance != null)
            {
                CameraFollow.Instance.DoShake(0.20f, shakeMagnitude);
            }

            // پاک‌سازی تمام انمی‌ها و کاراکترهای ناک‌شده قبل از ستون برای بهینه‌سازی بازی
            CleanupPreviousEntities();

            // ثبت شناسه ستون در SaveManager تا در اولین چک‌پوینت ذخیره شود
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.RegisterPassedPillar(PillarId);
            }

            Debug.Log($"<color=red>[RuinedPillarBarrier] Pillar '{PillarId}' slammed shut and LOCKED DOWN permanently. Pre-barrier area sanitized.</color>");
        }

        /// <summary>
        /// پاک‌سازی کامل کاراکترها و انمی‌های قبل از ستون پس از عبور بازیکن
        /// دقیقاً مطابق خواست کاربر:
        /// ۱. بررسی موقعیت X تمام انمی‌های موجود در صحنه قبل از ستون (X < pillar.X)
        /// ۲. محافظت قطعی از هاست فعلی بازیکن (هر هاستی که بازیکن تسخیر کرده باشد هرگز حذف نمی‌شود)
        /// ۳. حذف ایمن بقیه انمی‌های قبل از ستون همراه با مدیریت خطا (اگر مشکلی بود کاری نکن و فقط ستون را ببند)
        /// </summary>
        public void CleanupPreviousEntities()
        {
            Transform playerT = GetCurrentPlayerTransform();
            float pillarX = transform.position.x;

            HashSet<GameObject> objectsToDestroy = new HashSet<GameObject>();

            // الف) افزودن موارد داخل لیست‌های دستی
            if (requiredEnemies != null)
            {
                foreach (var e in requiredEnemies)
                {
                    if (e != null) objectsToDestroy.Add(e);
                }
                requiredEnemies.Clear();
            }
            if (extraObjectsToCleanup != null)
            {
                foreach (var obj in extraObjectsToCleanup)
                {
                    if (obj != null) objectsToDestroy.Add(obj);
                }
                extraObjectsToCleanup.Clear();
            }

            // ب) پویش خودکار در تمام انمی‌ها و هاست‌های صحنه که قبل از ستون (X < pillar.X) قرار دارند
            if (autoCleanupEntitiesBeforePillar)
            {
                foreach (var n in FindObjectsByType<NeedleAI>(FindObjectsInactive.Include))
                {
                    if (n != null && n.transform.position.x < pillarX - 0.2f)
                        objectsToDestroy.Add(n.gameObject);
                }
                foreach (var c in FindObjectsByType<ChimeAI>(FindObjectsInactive.Include))
                {
                    if (c != null && c.transform.position.x < pillarX - 0.2f)
                        objectsToDestroy.Add(c.gameObject);
                }
                foreach (var g in FindObjectsByType<GiantAI>(FindObjectsInactive.Include))
                {
                    if (g != null && g.transform.position.x < pillarX - 0.2f)
                        objectsToDestroy.Add(g.gameObject);
                }
                foreach (var b in FindObjectsByType<BossAI>(FindObjectsInactive.Include))
                {
                    if (b != null && b.transform.position.x < pillarX - 0.2f)
                        objectsToDestroy.Add(b.gameObject);
                }
                foreach (var t in GameObject.FindGameObjectsWithTag("Enemy"))
                {
                    if (t != null && t.transform.position.x < pillarX - 0.2f)
                        objectsToDestroy.Add(t);
                }
                foreach (var h in FindObjectsByType<HostController>(FindObjectsInactive.Include))
                {
                    if (h != null && !h.IsPossessed && h.transform.position.x < pillarX - 0.2f)
                        objectsToDestroy.Add(h.gameObject);
                }
            }

            // ج) اجرای ایمن عملیات نابودی بدون آسیب رساندن به هاست فعلی بازیکن
            foreach (var targetObj in objectsToDestroy)
            {
                if (targetObj == null) continue;

                // محافظت اکید از هاست یا روح بازیکن:
                if (playerT != null)
                {
                    if (targetObj == playerT.gameObject || targetObj.transform.root == playerT.root || targetObj.transform.IsChildOf(playerT))
                        continue;
                }
                if (targetObj.CompareTag("Player"))
                    continue;

                var host = targetObj.GetComponent<HostController>() ?? targetObj.GetComponentInParent<HostController>();
                if (host != null && host.IsPossessed)
                    continue;

                // تلاش برای حذف ایمن با try-catch (اگر نشد بیخیال شو و بدون ارور رد شو)
                try
                {
                    if (SaveManager.Instance != null)
                    {
                        SaveManager.Instance.RegisterDestroyedEntity(targetObj.name);
                    }
                    Destroy(targetObj);
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[RuinedPillarBarrier] Could not destroy '{targetObj.name}' before pillar: {ex.Message}. Skipping safely.");
                }
            }
        }

        #region Trigger Callbacks
        public void OnTriggerEntered(Collider2D other)
        {
            if (IsPlayerCollider(other))
            {
                isPlayerInTriggerZone = true;
                if (currentState == PillarState.Closed)
                {
                    if (AreAllRequiredEnemiesCleared(out int remaining))
                    {
                        StartOpening();
                    }
                    else
                    {
                        if (showWarningPanelOnBlocked && Time.time - lastWarningTime >= warningCooldown)
                        {
                            lastWarningTime = Time.time;
                            HollowHost.UI.GothicWarningUI.ShowWarning(3.0f, warningPanelScale, warningPanelOffsetY);
                        }

                        if (Time.time - lastLogTime > 3.0f)
                        {
                            lastLogTime = Time.time;
                            Debug.Log($"<color=orange>[RuinedPillarBarrier] Player reached approach trigger of '{PillarId}', but {remaining} required enemies are not yet knocked down. Pillar stays CLOSED.</color>");
                        }
                    }
                }
            }
        }

        public void OnTriggerStayed(Collider2D other)
        {
            if (IsPlayerCollider(other))
            {
                isPlayerInTriggerZone = true;
                if (currentState == PillarState.Closed)
                {
                    if (AreAllRequiredEnemiesCleared(out _))
                    {
                        StartOpening();
                    }
                    else
                    {
                        if (showWarningPanelOnBlocked && Time.time - lastWarningTime >= warningCooldown)
                        {
                            lastWarningTime = Time.time;
                            HollowHost.UI.GothicWarningUI.ShowWarning(3.0f, warningPanelScale, warningPanelOffsetY);
                        }
                    }
                }
            }
        }

        public void OnTriggerExited(Collider2D other)
        {
            if (IsPlayerCollider(other))
            {
                isPlayerInTriggerZone = false;
            }
        }

        private void OnTriggerEnter2D(Collider2D other) => OnTriggerEntered(other);
        private void OnTriggerStay2D(Collider2D other) => OnTriggerStayed(other);
        private void OnTriggerExit2D(Collider2D other) => OnTriggerExited(other);

        public static bool IsPlayerCollider(Collider2D col)
        {
            if (col == null) return false;

            if (col.CompareTag("Player")) return true;

            var host = col.GetComponentInParent<HostController>();
            if (host != null && host.IsPossessed) return true;

            var soul = col.GetComponentInParent<Soul.SoulController>();
            if (soul != null) return true;

            Transform target = HostController.GetCurrentPlayerTarget();
            if (target != null && (col.transform == target || col.transform.IsChildOf(target)))
            {
                return true;
            }

            return false;
        }
        #endregion

        private Transform GetCurrentPlayerTransform()
        {
            Transform p = HostController.GetCurrentPlayerTarget();
            if (p != null) return p;

            var soul = FindAnyObjectByType<Soul.SoulController>();
            if (soul != null) return soul.transform;

            GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
            if (playerGo != null) return playerGo.transform;

            return null;
        }

        #region Editor Visualization & Context Menus
#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!Application.isPlaying)
            {
                Transform childT = transform.Find("ApproachTrigger");
                if (childT != null)
                {
                    float scaleX = Mathf.Max(0.001f, Mathf.Abs(transform.localScale.x));
                    float scaleY = Mathf.Max(0.001f, Mathf.Abs(transform.localScale.y));
                    childT.localPosition = new Vector3(-approachDistance * 0.5f / scaleX, 0f, 0f);
                    var boxCol = childT.GetComponent<BoxCollider2D>();
                    if (boxCol != null)
                    {
                        boxCol.isTrigger = true;
                        boxCol.size = new Vector2(approachDistance / scaleX, (approachVerticalRange * 2f) / scaleY);
                    }
                }
            }
        }
#endif

        [ContextMenu("Debug: Force Open Pillar")]
        public void DebugForceOpen()
        {
            StartOpening();
        }

        [ContextMenu("Debug: Force Close & Lock Pillar")]
        public void DebugForceCloseAndLock()
        {
            TriggerClosing();
        }

        [ContextMenu("Debug: Knock Down All Required Enemies")]
        public void DebugKnockDownAllRequiredEnemies()
        {
            if (requiredEnemies == null) return;
            foreach (var enemy in requiredEnemies)
            {
                if (enemy == null) continue;
                var needle = enemy.GetComponentInChildren<NeedleAI>();
                if (needle != null) needle.KnockDown();

                var chime = enemy.GetComponentInChildren<ChimeAI>();
                if (chime != null) chime.KnockDown();

                var giant = enemy.GetComponentInChildren<GiantAI>();
                if (giant != null) giant.KnockDown();

                var boss = enemy.GetComponentInChildren<BossAI>();
                if (boss != null) boss.KnockDown();

                var host = enemy.GetComponentInChildren<HostController>();
                if (host != null) host.SetKnockedDown(true);
            }
            Debug.Log($"[RuinedPillarBarrier] Knocked down all required enemies for '{PillarId}'.");
        }

        [ContextMenu("Debug: Check Enemies Knockdown Status")]
        public void DebugCheckStatus()
        {
            bool cleared = AreAllRequiredEnemiesCleared(out int remaining);
            Debug.Log($"[RuinedPillarBarrier] '{PillarId}' Cleared: {cleared}, Remaining Active Enemies: {remaining}, Player Approaching: {IsPlayerApproaching()}");
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 basePos = Application.isPlaying ? closedPosition : transform.position;
            Vector3 openPos = basePos + new Vector3(0f, openHeightOffset, 0f);

            // ۱. خط مسیر بالا رفتن ستون
            Gizmos.color = Color.green;
            Gizmos.DrawLine(basePos, openPos);
            Gizmos.DrawWireSphere(openPos, 0.4f);

            // ۲. محدوده تریگر نزدیکی پلیر (Approach Trigger Zone)
            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.45f);
            Vector3 approachCenter = basePos + new Vector3(-approachDistance * 0.5f, 0f, 0f);
            Vector3 approachSize = new Vector3(approachDistance, approachVerticalRange * 2f, 1f);
            Gizmos.DrawWireCube(approachCenter, approachSize);

            // ۳. خط آستانه عبور بازیکن
            Gizmos.color = Color.yellow;
            Vector3 passLine = basePos + new Vector3(passThresholdDistance, 0f, 0f);
            Gizmos.DrawLine(passLine + Vector3.up * 4f, passLine + Vector3.down * 2f);
        }
        #endregion
    }

    /// <summary>
    /// پل ارتباطی بین کانتینر تریگر فرزند و اسکریپت اصلی RuinedPillarBarrier
    /// </summary>
    public class RuinedPillarTriggerBridge : MonoBehaviour
    {
        [SerializeField] private RuinedPillarBarrier barrier;

        public void Initialize(RuinedPillarBarrier owner)
        {
            barrier = owner;
        }

        private void Awake()
        {
            if (barrier == null) barrier = GetComponentInParent<RuinedPillarBarrier>();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (barrier != null) barrier.OnTriggerEntered(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (barrier != null) barrier.OnTriggerStayed(other);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (barrier != null) barrier.OnTriggerExited(other);
        }
    }
}

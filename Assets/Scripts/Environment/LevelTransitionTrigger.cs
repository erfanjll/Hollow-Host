using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using HollowHost.Host;
using HollowHost.Soul;
using HollowHost.CameraSystem;

namespace HollowHost.Environment
{
    /// <summary>
    /// تریگر انتقال بین لول‌ها و بخش‌های نقشه (Level / Biome Transition Trigger).
    /// با ورود پلیر به این تریگر:
    /// ۱. یک ترنزیشن بصری همراه با عکس اختصاصی به صورت فید نرم ظاهر می‌شود (Fade In).
    /// ۲. در زمان پوشش کامل صفحه (حدود ۱ ثانیه):
    ///    - هاست یا روحی که پلیر در آن است به مختصات مقصد منتقل (تلپورت) می‌شود.
    ///    - باند جدید دوربین (Min & Max Bounds) اعمال شده و دوربین بلافاصله به موقعیت جدید اسنپ می‌شود.
    ///    - اسپریت پس‌زمینه جدید روی سیستم پارالاکس اعمال شده و مبدا پارالاکس بازنشانی می‌گردد.
    /// ۳. تصویر ترنزیشن به آرامی محو می‌شود (Fade Out) و پلیر کنترل کالبد خود را در مرحله جدید به دست می‌گیرد.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LevelTransitionTrigger : MonoBehaviour
    {
        [Header("تصویر و انیمیشن ترنزیشن (Transition Visual & Timing)")]
        [Tooltip("عکس دلخواه ترنزیشن بین دو مرحله (در حین ترنزیشن روی صفحه نمایش داده می‌شود)")]
        [SerializeField] private Sprite transitionImage;

        [Tooltip("رنگ پس‌زمینه پشت عکس ترنزیشن (مشکی کامل برای پنهان کردن انتقال دنیا)")]
        [SerializeField] private Color backdropColor = Color.black;

        [Tooltip("مدت زمان واضح شدن تصویر از صفر تا صد (Fade In به ثانیه)")]
        [SerializeField] private float fadeInDuration = 1.0f;

        [Tooltip("مدت زمان ماندگاری تصویر در حالت کاملاً واضح قبل از شروع محو شدن (مکث به ثانیه)")]
        [SerializeField] private float holdDuration = 0.25f;

        [Tooltip("مدت زمان محو شدن تصویر (Fade Out به ثانیه)")]
        [SerializeField] private float fadeOutDuration = 1.0f;

        [Tooltip("آیا عکس ترنزیشن با حفظ تناسب ابعاد (Preserve Aspect) نمایش یابد؟")]
        [SerializeField] private bool preserveAspect = true;

        [Tooltip("ابعاد دستی عکس در کادر (در صورت صفر بودن، تمام صفحه یا به اندازه رزولوشن اصلی تصویر فیت می‌شود)")]
        [SerializeField] private Vector2 customImageSize = Vector2.zero;

        [Header("مختصات مقصد تلپورت پلیر (Player Teleport Destination)")]
        [Tooltip("مختصات دستی مقصد (X, Y, Z) برای انتقال هاست و روحی که پلیر در اختیار دارد")]
        [SerializeField] private Vector3 targetPosition;

        [Tooltip("یا یک آبجکت ترنسفورم مقصد (اختیاری - در صورت تعیین، این نقطه اولویت خواهد داشت)")]
        [SerializeField] private Transform targetSpawnTransform;

        [Header("باند جدید دوربین (New Camera Bounds)")]
        [Tooltip("آیا باند و محدوده دید دوربین برای مرحله جدید تغییر کند؟")]
        [SerializeField] private bool updateCameraBounds = true;

        [Tooltip("حداقل باند افقی و عمودی دوربین در مرحله جدید (X = چپ‌ترین، Y = پایین‌ترین)")]
        [SerializeField] private Vector2 newMinBounds = new Vector2(0f, -5f);

        [Tooltip("حداکثر باند افقی و عمودی دوربین در مرحله جدید (X = راست‌ترین، Y = بالاترین)")]
        [SerializeField] private Vector2 newMaxBounds = new Vector2(250f, 15f);

        [Header("بک‌گراند مرحله جدید (New Level Background Prefab / GameObject)")]
        [Tooltip("پریفب یا گیم‌آبجکت کامل بک‌گراند مرحله جدید (مشابه Scene-1_0) که خودتان چیده‌اید")]
        [SerializeField] private GameObject newBackgroundObject;

        [Tooltip("گیم‌آبجکت بک‌گراند مرحله قبلی که هنگام ترنزیشن خاموش می‌شود (اختیاری - در صورت خالی بودن، آبجکت قبلی مثل Scene-1_0 خودکار پیدا و خاموش می‌شود)")]
        [SerializeField] private GameObject oldBackgroundToDisable;

        [Tooltip("اسپریت بک‌گراند اختیاری (در صورتی که به جای پریفب، فقط یک اسپریت تکی برای تعویض داشته باشید)")]
        [SerializeField] private Sprite newBackgroundSprite;

        [Header("تنظیمات پارالاکس مرحله جدید (Level 2 Parallax Auto-Fitting)")]
        [Tooltip("تنظیم خودکار پارالاکس: بک‌گراند دقیقاً از ابتدای باند دوربین (newMinBounds.x) شروع شده و در انتهای باند (newMaxBounds.x) به پایان می‌رسد")]
        [SerializeField] private bool autoFitParallaxToBounds = true;

        [Tooltip("آفست دستی افقی برای جابجایی جزئی بک‌گراند به چپ یا راست")]
        [SerializeField] private float horizontalFineTuneOffset = 0f;

        [Tooltip("آفست عمودی بک‌گراند در مرحله جدید (مثبت = بالاتر، منفی = پایین‌تر)")]
        [SerializeField] private float verticalOffset = 0f;

        [Tooltip("ضریب لغزش عمودی بک‌گراند در مرحله جدید")]
        [SerializeField] private float verticalDriftSpeed = 0.00165f;

        [Tooltip("تنظیم دستی عرض بک‌گراند در صورت تمایل (در صورت 0 بودن، خودکار از ابعاد اسپریت و اسکیل پریفب خوانده می‌شود)")]
        [SerializeField] private float customBackgroundWidth = 0f;

        [Tooltip("عمق رندر بک‌گراند در محور Z")]
        [SerializeField] private float backgroundDepthZ = 15f;

        [Tooltip("ترتیب رندر اسپریت بک‌گراند (مقادیر منفی پشت همه کاراکترها و موانع رندر می‌شوند)")]
        [SerializeField] private int backgroundSortingOrder = -50;

        [Header("تنظیمات دستی پیشرفته پارالاکس (Manual Override - اختیاری)")]
        [Tooltip("در صورت تیک زدن، محاسبه خودکار خاموش شده و مقادیر دستی زیر اعمال می‌شوند")]
        [SerializeField] private bool manualSpeedOverride = false;

        [SerializeField] private float manualHorizontalDriftSpeed = 0.0108f;
        [SerializeField] private float manualSpeedMultiplier = 5.37f;
        [SerializeField] private float manualHorizontalOffset = 3.72f;

        [Header("تنظیمات تریگر و ذخیره‌سازی (Trigger & Save Settings)")]
        [Tooltip("شناسه یکتای تریگر انتقال (در صورت خالی بودن نام گیم‌آبجکت استفاده می‌شود)")]
        [SerializeField] private string triggerId = "";

        [Tooltip("آیا تریگر فقط یک‌بار کار کند؟")]
        [SerializeField] private bool triggerOnce = true;

        [Tooltip("آیا هنگام رسیدن به مرحله جدید، چک‌پوینت بازی در مقصد ذخیره شود؟")]
        [SerializeField] private bool saveCheckpointAtDestination = true;

        private bool hasTriggered = false;
        private GameObject spawnedBackgroundInstance;
        private static Canvas globalTransitionCanvas;
        private static CanvasGroup globalCanvasGroup;
        private static Image globalBackdropImage;
        private static Image globalForegroundImage;

        public string TriggerId => !string.IsNullOrEmpty(triggerId) ? triggerId : gameObject.name;
        public bool HasTriggered => hasTriggered;
        public Vector3 TargetPosition { get => targetPosition; set => targetPosition = value; }
        public Vector2 NewMinBounds { get => newMinBounds; set => newMinBounds = value; }
        public Vector2 NewMaxBounds { get => newMaxBounds; set => newMaxBounds = value; }
        public Sprite TransitionImage { get => transitionImage; set => transitionImage = value; }
        public GameObject NewBackgroundObject { get => newBackgroundObject; set => newBackgroundObject = value; }
        public GameObject OldBackgroundToDisable { get => oldBackgroundToDisable; set => oldBackgroundToDisable = value; }
        public Sprite NewBackgroundSprite { get => newBackgroundSprite; set => newBackgroundSprite = value; }

        public bool AutoFitParallaxToBounds { get => autoFitParallaxToBounds; set => autoFitParallaxToBounds = value; }
        public float HorizontalFineTuneOffset { get => horizontalFineTuneOffset; set => horizontalFineTuneOffset = value; }
        public float VerticalOffset { get => verticalOffset; set => verticalOffset = value; }
        public float VerticalDriftSpeed { get => verticalDriftSpeed; set => verticalDriftSpeed = value; }
        public float CustomBackgroundWidth { get => customBackgroundWidth; set => customBackgroundWidth = value; }
        public float BackgroundDepthZ { get => backgroundDepthZ; set => backgroundDepthZ = value; }
        public int BackgroundSortingOrder { get => backgroundSortingOrder; set => backgroundSortingOrder = value; }
        public bool ManualSpeedOverride { get => manualSpeedOverride; set => manualSpeedOverride = value; }
        public float ManualHorizontalDriftSpeed { get => manualHorizontalDriftSpeed; set => manualHorizontalDriftSpeed = value; }
        public float ManualSpeedMultiplier { get => manualSpeedMultiplier; set => manualSpeedMultiplier = value; }
        public float ManualHorizontalOffset { get => manualHorizontalOffset; set => manualHorizontalOffset = value; }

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

        private void Start()
        {
            // اگر قبلاً از این تریگر رد شده‌ایم و در سیو ذخیره شده است، ترنزیشن را بدون فید سیاه فوری اعمال کن
            if (Save.SaveManager.Instance != null && Save.SaveManager.Instance.IsTransitionSavedAsActive(TriggerId))
            {
                ApplyTransitionInstant();
            }
        }

        public void MarkAsTriggered()
        {
            hasTriggered = true;
        }

        /// <summary>
        /// اعمال فوری ترنزیشن (بدون انیمیشن فید سیاه) برای لودینگ از چک‌پوینت یا بازیابی وضعیت لول
        /// </summary>
        public void ApplyTransitionInstant()
        {
            hasTriggered = true;
            Vector3 destination = targetSpawnTransform != null ? targetSpawnTransform.position : targetPosition;

            // ۱. تنظیم باند دوربین
            if (updateCameraBounds && CameraFollow.Instance != null)
            {
                CameraFollow.Instance.SetBounds(newMinBounds, newMaxBounds, true);
            }

            // ۲. تعویض پس‌زمینه
            SwitchBackground(destination);

            // ۳. اسنپ دوربین
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.SnapToTarget();
            }

            Debug.Log($"<color=cyan>[LevelTransitionTrigger] ✓ Applied instant biome transition '{TriggerId}'! Camera bounds: Min={newMinBounds}, Max={newMaxBounds}</color>");
        }

        /// <summary>
        /// بازگردانی ترنزیشن به حالت اولیه در صورت ریست سیو با کلید J
        /// </summary>
        public void ResetTransition()
        {
            hasTriggered = false;
            if (spawnedBackgroundInstance != null)
            {
                Destroy(spawnedBackgroundInstance);
                spawnedBackgroundInstance = null;
            }

            if (oldBackgroundToDisable != null)
            {
                oldBackgroundToDisable.SetActive(true);
            }
            else
            {
                GameObject defaultOld = GameObject.Find("Scene-1_0");
                if (defaultOld != null)
                {
                    defaultOld.SetActive(true);
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (hasTriggered && triggerOnce) return;

            // تشخیص اینکه آیا ورودی متعلق به پلیر (هاست تحت کنترل یا فرم روح) است
            if (IsPlayerCollider(other))
            {
                StartTransition();
            }
        }

        private bool IsPlayerCollider(Collider2D col)
        {
            if (col == null) return false;

            // ۱. بررسی تگ Player
            if (col.CompareTag("Player") || (col.transform.root != null && col.transform.root.CompareTag("Player")))
            {
                return true;
            }

            // ۲. بررسی هاست تسخیر شده
            var host = col.GetComponentInParent<HostController>();
            if (host != null && host.IsPossessed)
            {
                return true;
            }

            // ۳. بررسی فرم روح
            var soul = col.GetComponentInParent<SoulController>();
            if (soul != null)
            {
                return true;
            }

            return false;
        }

        public void StartTransition()
        {
            if (hasTriggered && triggerOnce) return;
            hasTriggered = true;

            StartCoroutine(TransitionRoutine());
        }

        private IEnumerator TransitionRoutine()
        {
            EnsureTransitionCanvasCreated();

            // تنظیم تصویر و رنگ پس‌زمینه
            if (globalBackdropImage != null)
            {
                globalBackdropImage.color = backdropColor;
            }

            if (globalForegroundImage != null)
            {
                globalForegroundImage.sprite = transitionImage;
                globalForegroundImage.enabled = (transitionImage != null);
                globalForegroundImage.preserveAspect = preserveAspect;

                var rt = globalForegroundImage.rectTransform;
                if (customImageSize.x > 0f && customImageSize.y > 0f)
                {
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.sizeDelta = customImageSize;
                }
                else
                {
                    // تمام صفحه یا اندازه مناسب
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.sizeDelta = Vector2.zero;
                }
            }

            // فعال‌سازی بوم ترنزیشن
            if (globalTransitionCanvas != null)
            {
                globalTransitionCanvas.gameObject.SetActive(true);
            }

            if (globalCanvasGroup != null)
            {
                globalCanvasGroup.blocksRaycasts = true;
            }

            // فاز ۱: پدیدار شدن نرم تصویر ترنزیشن (Fade In)
            float elapsed = 0f;
            while (elapsed < fadeInDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeInDuration));
                if (globalCanvasGroup != null)
                {
                    globalCanvasGroup.alpha = t;
                }
                yield return null;
            }

            if (globalCanvasGroup != null) globalCanvasGroup.alpha = 1f;

            // فاز ۲: اجرای انتقال‌ها و جابجایی پشت صحنه در تاریکی کامل
            ExecuteTransitionPayload();

            // مکث کوتاه برای تثبیت فیزیک و دوربین
            if (holdDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(holdDuration);
            }

            // فاز ۳: محو شدن نرم تصویر ترنزیشن و نمایان شدن مرحله جدید (Fade Out)
            elapsed = 0f;
            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeOutDuration));
                if (globalCanvasGroup != null)
                {
                    globalCanvasGroup.alpha = 1f - t;
                }
                yield return null;
            }

            if (globalCanvasGroup != null)
            {
                globalCanvasGroup.alpha = 0f;
                globalCanvasGroup.blocksRaycasts = false;
            }

            if (globalTransitionCanvas != null)
            {
                globalTransitionCanvas.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// انتقال پلیر، به‌روزرسانی باند دوربین، و تعویض پس‌زمینه پارالاکس
        /// </summary>
        private void ExecuteTransitionPayload()
        {
            Vector3 destination = targetSpawnTransform != null ? targetSpawnTransform.position : targetPosition;

            // ۱. انتقال هاست تحت کنترل یا فرم روح
            TeleportPlayer(destination);

            // ۲. به‌روزرسانی باند دوربین و اسنپ به موقعیت جدید
            if (updateCameraBounds && CameraFollow.Instance != null)
            {
                CameraFollow.Instance.SetBounds(newMinBounds, newMaxBounds, true);
                CameraFollow.Instance.SnapToTarget();
            }

            // ۳. غیرفعال کردن بک‌گراند قبلی و فعال‌سازی/اسپاون بک‌گراند جدید پریفب شما
            SwitchBackground(destination);

            // ۴. ذخیره چک‌پوینت جدید (در صورت فعال بودن) به همراه باند دوربین و بایوم
            if (saveCheckpointAtDestination && Save.SaveManager.Instance != null)
            {
                string checkpointId = $"BiomeTransition_{TriggerId}_{Mathf.RoundToInt(destination.x)}";
                Save.SaveManager.Instance.SaveWithBiome(checkpointId, destination, TriggerId, newMinBounds, newMaxBounds);
            }
        }

        private void SwitchBackground(Vector3 destination)
        {
            // ۱. غیرفعال کردن بک‌گراند مرحله قبلی
            if (oldBackgroundToDisable != null)
            {
                oldBackgroundToDisable.SetActive(false);
                if (Save.SaveManager.Instance != null)
                {
                    Save.SaveManager.Instance.RegisterDisabledBackground(oldBackgroundToDisable.name);
                }
            }
            else
            {
                GameObject defaultOld = GameObject.Find("Scene-1_0");
                if (defaultOld != null)
                {
                    defaultOld.SetActive(false);
                    if (Save.SaveManager.Instance != null)
                    {
                        Save.SaveManager.Instance.RegisterDisabledBackground("Scene-1_0");
                    }
                }
                else if (ParallaxBackground.Instance != null && ParallaxBackground.Instance.gameObject != newBackgroundObject)
                {
                    ParallaxBackground.Instance.gameObject.SetActive(false);
                    if (Save.SaveManager.Instance != null)
                    {
                        Save.SaveManager.Instance.RegisterDisabledBackground(ParallaxBackground.Instance.gameObject.name);
                    }
                }
            }

            // ۲. فعال‌سازی یا اسپاون پریفب بک‌گراند مرحله جدید
            if (newBackgroundObject != null)
            {
                GameObject activeNewBg = null;
                // بررسی اینکه آیا یک فایل پریفب از پنجره پروژه است یا یک گیم‌آبجکت از داخل صحنه
                bool isPrefab = !newBackgroundObject.scene.IsValid() || newBackgroundObject.scene.rootCount == 0;
                if (isPrefab)
                {
                    if (spawnedBackgroundInstance != null)
                    {
                        activeNewBg = spawnedBackgroundInstance;
                    }
                    else
                    {
                        string cloneName = newBackgroundObject.name + "(Clone)";
                        GameObject existingClone = GameObject.Find(cloneName);
                        if (existingClone == null) existingClone = GameObject.Find(newBackgroundObject.name);

                        if (existingClone != null)
                        {
                            activeNewBg = existingClone;
                        }
                        else
                        {
                            activeNewBg = Instantiate(newBackgroundObject);
                        }
                        spawnedBackgroundInstance = activeNewBg;
                    }
                }
                else
                {
                    activeNewBg = newBackgroundObject;
                }

                if (activeNewBg != null)
                {
                    activeNewBg.SetActive(true);

                    // همگام‌سازی و پیکربندی دقیق سیستم پارالاکس بک‌گراند جدید
                    var pb = activeNewBg.GetComponentInChildren<ParallaxBackground>(true);
                    if (pb == null)
                    {
                        pb = activeNewBg.AddComponent<ParallaxBackground>();
                    }

                    if (pb != null)
                    {
                        pb.enabled = true;

                        if (autoFitParallaxToBounds && !manualSpeedOverride)
                        {
                            pb.ConfigureBoundFitting(
                                newMinBounds.x,
                                newMaxBounds.x,
                                customBackgroundWidth,
                                horizontalFineTuneOffset,
                                verticalOffset,
                                verticalDriftSpeed,
                                backgroundDepthZ,
                                backgroundSortingOrder
                            );
                        }
                        else if (manualSpeedOverride)
                        {
                            pb.ConfigureManual(
                                manualHorizontalOffset,
                                verticalOffset,
                                manualHorizontalDriftSpeed,
                                verticalDriftSpeed,
                                manualSpeedMultiplier,
                                backgroundDepthZ,
                                backgroundSortingOrder
                            );
                            Vector3 camPos = CameraFollow.Instance != null ? CameraFollow.Instance.transform.position : destination;
                            pb.ResetParallaxOrigin(new Vector3(newMinBounds.x, camPos.y, camPos.z));
                        }
                        else
                        {
                            Vector3 camPos = CameraFollow.Instance != null ? CameraFollow.Instance.transform.position : destination;
                            pb.ResetParallaxOrigin(camPos);
                        }

                        Vector3 currentCam = CameraFollow.Instance != null ? CameraFollow.Instance.transform.position : destination;
                        pb.UpdatePositionFromCamera(currentCam);
                    }
                }
            }
            else if (newBackgroundSprite != null)
            {
                // فالبک در صورتی که فقط یک عکس اسپریت تکی داده شده باشد
                ParallaxBackground parallax = ParallaxBackground.Instance;
                if (parallax != null)
                {
                    parallax.SetBackgroundSprite(newBackgroundSprite);
                    if (autoFitParallaxToBounds && !manualSpeedOverride)
                    {
                        parallax.ConfigureBoundFitting(
                            newMinBounds.x,
                            newMaxBounds.x,
                            customBackgroundWidth,
                            horizontalFineTuneOffset,
                            verticalOffset,
                            verticalDriftSpeed,
                            backgroundDepthZ,
                            backgroundSortingOrder
                        );
                    }
                    Vector3 currentCamPos = CameraFollow.Instance != null ? CameraFollow.Instance.transform.position : destination;
                    parallax.UpdatePositionFromCamera(currentCamPos);
                }
            }
        }

        private void TeleportPlayer(Vector3 dest)
        {
            // همگام‌سازی هاست تسخیر شده
            if (PossessionManager.Instance != null && PossessionManager.Instance.CurrentHost != null && PossessionManager.Instance.CurrentHost.IsPossessed)
            {
                var host = PossessionManager.Instance.CurrentHost;
                host.transform.position = dest;
                var rb = host.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
#if UNITY_6000_0_OR_NEWER
                    rb.linearVelocity = Vector2.zero;
#else
                    rb.velocity = Vector2.zero;
#endif
                }

                // روح را هم با هاست به موقعیت جدید می‌آوریم تا هنگام اجکت در جای درست ظاهر شود
                if (PossessionManager.Instance.Soul != null)
                {
                    PossessionManager.Instance.Soul.transform.position = dest;
                }
            }
            // اگر در فرم روح است
            else if (PossessionManager.Instance != null && PossessionManager.Instance.Soul != null)
            {
                var soul = PossessionManager.Instance.Soul;
                soul.transform.position = dest;
                var rb = soul.GetComponent<Rigidbody2D>();
                if (rb != null)
                {
#if UNITY_6000_0_OR_NEWER
                    rb.linearVelocity = Vector2.zero;
#else
                    rb.velocity = Vector2.zero;
#endif
                }
            }
            // فالبک از تارگت فعلی
            else
            {
                Transform target = HostController.GetCurrentPlayerTarget();
                if (target != null)
                {
                    target.position = dest;
                    var rb = target.GetComponent<Rigidbody2D>();
                    if (rb != null)
                    {
#if UNITY_6000_0_OR_NEWER
                        rb.linearVelocity = Vector2.zero;
#else
                        rb.velocity = Vector2.zero;
#endif
                    }
                }
            }
        }

        private void EnsureTransitionCanvasCreated()
        {
            if (globalTransitionCanvas != null) return;

            // جستجو در صحنه در صورتی که قبلاً ساخته شده باشد
            var existing = FindAnyObjectByType<Canvas>();
            var foundCanvas = GameObject.Find("[LevelTransition_Canvas]");
            if (foundCanvas != null)
            {
                globalTransitionCanvas = foundCanvas.GetComponent<Canvas>();
                globalCanvasGroup = foundCanvas.GetComponent<CanvasGroup>();
                var images = foundCanvas.GetComponentsInChildren<Image>(true);
                foreach (var img in images)
                {
                    if (img.gameObject.name.Contains("Backdrop")) globalBackdropImage = img;
                    else if (img.gameObject.name.Contains("Image")) globalForegroundImage = img;
                }
                return;
            }

            // ساخت بوم ترنزیشن به صورت کاملاً خودکار و مستقل
            GameObject canvasGo = new GameObject("[LevelTransition_Canvas]");
            DontDestroyOnLoad(canvasGo);

            globalTransitionCanvas = canvasGo.AddComponent<Canvas>();
            globalTransitionCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            globalTransitionCanvas.sortingOrder = 9999;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            canvasGo.AddComponent<GraphicRaycaster>();
            globalCanvasGroup = canvasGo.AddComponent<CanvasGroup>();
            globalCanvasGroup.alpha = 0f;
            globalCanvasGroup.blocksRaycasts = false;

            // لایه ۱: پس‌زمینه رنگی کامل (Backdrop)
            GameObject bgObj = new GameObject("Backdrop");
            bgObj.transform.SetParent(canvasGo.transform, false);
            globalBackdropImage = bgObj.AddComponent<Image>();
            globalBackdropImage.color = backdropColor;
            var bgRt = globalBackdropImage.rectTransform;
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.sizeDelta = Vector2.zero;

            // لایه ۲: تصویر ترنزیشن (Foreground Picture)
            GameObject fgObj = new GameObject("TransitionImage");
            fgObj.transform.SetParent(canvasGo.transform, false);
            globalForegroundImage = fgObj.AddComponent<Image>();
            globalForegroundImage.color = Color.white;
            globalForegroundImage.preserveAspect = preserveAspect;
            var fgRt = globalForegroundImage.rectTransform;
            fgRt.anchorMin = Vector2.zero;
            fgRt.anchorMax = Vector2.one;
            fgRt.sizeDelta = Vector2.zero;

            canvasGo.SetActive(false);
        }

        #region Editor Visualization (Gizmos)
        private void OnDrawGizmos()
        {
            // ۱. رسم محدوده تریگر (سبز فسفری)
            Collider2D col = GetComponent<Collider2D>();
            if (col != null)
            {
                Gizmos.color = new Color(0.1f, 1f, 0.4f, 0.45f);
                Gizmos.DrawCube(col.bounds.center, col.bounds.size);
                Gizmos.color = new Color(0.1f, 1f, 0.4f, 0.95f);
                Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
            }

            // ۲. رسم خط به مقصد تلپورت و نقطه فرود پلیر (طلایی / زرد)
            Vector3 dest = targetSpawnTransform != null ? targetSpawnTransform.position : targetPosition;
            if (dest != Vector3.zero)
            {
                Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
                Gizmos.DrawLine(transform.position, dest);
                Gizmos.DrawSphere(dest, 0.45f);
                Gizmos.DrawWireSphere(dest, 0.85f);
            }

            // ۳. رسم محدوده جدید دید دوربین (بنفش نئون)
            if (updateCameraBounds)
            {
                Gizmos.color = new Color(0.85f, 0.25f, 1f, 0.75f);
                Vector3 camCenter = new Vector3((newMinBounds.x + newMaxBounds.x) * 0.5f, (newMinBounds.y + newMaxBounds.y) * 0.5f, 0f);
                Vector3 camSize = new Vector3(newMaxBounds.x - newMinBounds.x, newMaxBounds.y - newMinBounds.y, 0.1f);
                Gizmos.DrawWireCube(camCenter, camSize);

                // ۴. رسم محدوده قرارگیری بک‌گراند در ابتدای باند (آبی آسمانی) و انتهای باند (نارنجی)
                if (autoFitParallaxToBounds)
                {
                    float camHalfWidth = 3.42f * (16f / 9f);
                    if (Camera.main != null && Camera.main.orthographic)
                    {
                        camHalfWidth = Camera.main.orthographicSize * Camera.main.aspect;
                    }

                    float bgWidth = customBackgroundWidth;
                    if (bgWidth <= 0f && newBackgroundObject != null)
                    {
                        var sr = newBackgroundObject.GetComponentInChildren<SpriteRenderer>();
                        if (sr != null && sr.sprite != null)
                        {
                            float sx = Mathf.Abs(newBackgroundObject.transform.localScale.x);
                            if (sx < 0.001f) sx = 1f;
                            bgWidth = (sr.sprite.rect.width / sr.sprite.pixelsPerUnit) * sx;
                        }
                    }

                    if (bgWidth > 0f)
                    {
                        float slack = Mathf.Max(0f, bgWidth - (2f * camHalfWidth));
                        float startBgCenter = newMinBounds.x + (slack * 0.5f) + horizontalFineTuneOffset;
                        float endBgCenter = newMaxBounds.x - (slack * 0.5f) + horizontalFineTuneOffset;
                        float centerY = (newMinBounds.y + newMaxBounds.y) * 0.5f + verticalOffset;
                        float height = (newMaxBounds.y - newMinBounds.y);

                        // کادر شروع بک‌گراند در ابتدای باند دوربین (Cyan)
                        Gizmos.color = new Color(0f, 0.9f, 1f, 0.75f);
                        Gizmos.DrawWireCube(new Vector3(startBgCenter, centerY, backgroundDepthZ), new Vector3(bgWidth, height, 0.1f));

                        // کادر پایان بک‌گراند در انتهای باند دوربین (Orange)
                        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.75f);
                        Gizmos.DrawWireCube(new Vector3(endBgCenter, centerY, backgroundDepthZ), new Vector3(bgWidth, height, 0.1f));
                    }
                }
            }
        }
        #endregion

        /// <summary>
        /// تست و چاپ محاسبات دقیق پارالاکس در کنسول برای بررسی سرعت و آفست
        /// </summary>
        [ContextMenu("محاسبه و نمایش مقادیر پارالاکس در کنسول (Test Parallax Values)")]
        public void LogParallaxCalculation()
        {
            float camTravel = newMaxBounds.x - newMinBounds.x;
            float camWidth = 2f * 3.42f * (16f / 9f);
            if (Camera.main != null && Camera.main.orthographic)
            {
                camWidth = 2f * Camera.main.orthographicSize * Camera.main.aspect;
            }

            float bgWidth = customBackgroundWidth;
            if (bgWidth <= 0f && newBackgroundObject != null)
            {
                var sr = newBackgroundObject.GetComponentInChildren<SpriteRenderer>();
                if (sr != null && sr.sprite != null)
                {
                    float sx = Mathf.Abs(newBackgroundObject.transform.localScale.x);
                    if (sx < 0.001f) sx = 1f;
                    bgWidth = (sr.sprite.rect.width / sr.sprite.pixelsPerUnit) * sx;
                }
            }

            float slack = Mathf.Max(0f, bgWidth - camWidth);
            float hOffset = (slack * 0.5f) + horizontalFineTuneOffset;
            float effectiveSpeed = camTravel > 0.001f ? (slack / camTravel) : 0f;

            Debug.Log($"<color=#00ffff>[Parallax Fit]</color> Camera Bounds: {newMinBounds.x} to {newMaxBounds.x} (Travel Range: {camTravel})\n" +
                      $"Background Width: {bgWidth}, Camera Viewport Width: {camWidth}, Scrollable Slack: {slack}\n" +
                      $"Calculated Horizontal Offset: {hOffset}, Calculated Drift Speed: {effectiveSpeed:F5}");
        }
    }
}

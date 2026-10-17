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

        [Header("پس‌زمینه و پارالاکس مرحله جدید (New Background & Parallax)")]
        [Tooltip("اسپریت بک‌گراند جدید برای مرحله دوم (در صورت خالی بودن، بک‌گراند قبلی حفظ می‌شود)")]
        [SerializeField] private Sprite newBackgroundSprite;

        [Tooltip("اسکریپت پارالاکس هدف (اختیاری - در صورت خالی بودن به طور خودکار در صحنه پیدا می‌شود)")]
        [SerializeField] private ParallaxBackground targetParallaxBackground;

        [Tooltip("آیا آفست‌های کادربندی چپ/راست و بالا/پایین پس‌زمینه جدید تغییر داده شوند؟")]
        [SerializeField] private bool updateParallaxOffsets = false;

        [SerializeField] private float newHorizontalOffset = 0f;
        [SerializeField] private float newVerticalOffset = 0f;

        [Header("تنظیمات تریگر و ذخیره‌سازی (Trigger & Save Settings)")]
        [Tooltip("آیا تریگر فقط یک‌بار کار کند؟")]
        [SerializeField] private bool triggerOnce = true;

        [Tooltip("آیا هنگام رسیدن به مرحله جدید، چک‌پوینت بازی در مقصد ذخیره شود؟")]
        [SerializeField] private bool saveCheckpointAtDestination = true;

        private bool hasTriggered = false;
        private static Canvas globalTransitionCanvas;
        private static CanvasGroup globalCanvasGroup;
        private static Image globalBackdropImage;
        private static Image globalForegroundImage;

        public Vector3 TargetPosition { get => targetPosition; set => targetPosition = value; }
        public Vector2 NewMinBounds { get => newMinBounds; set => newMinBounds = value; }
        public Vector2 NewMaxBounds { get => newMaxBounds; set => newMaxBounds = value; }
        public Sprite TransitionImage { get => transitionImage; set => transitionImage = value; }
        public Sprite NewBackgroundSprite { get => newBackgroundSprite; set => newBackgroundSprite = value; }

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

            // ۳. تعویض بک‌گراند و بازنشانی پارالاکس
            ParallaxBackground parallax = targetParallaxBackground != null ? targetParallaxBackground : ParallaxBackground.Instance;
            if (parallax != null)
            {
                if (newBackgroundSprite != null)
                {
                    parallax.SetBackgroundSprite(newBackgroundSprite);
                }

                if (updateParallaxOffsets)
                {
                    parallax.SetOffsets(newHorizontalOffset, newVerticalOffset);
                }

                Vector3 currentCamPos = CameraFollow.Instance != null ? CameraFollow.Instance.transform.position : destination;
                parallax.ResetParallaxOrigin(currentCamPos);
            }

            // ۴. ذخیره چک‌پوینت جدید (در صورت فعال بودن)
            if (saveCheckpointAtDestination && Save.SaveManager.Instance != null)
            {
                string checkpointId = $"BiomeTransition_{gameObject.name}_{Mathf.RoundToInt(destination.x)}";
                Save.SaveManager.Instance.Save(checkpointId, destination);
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
            var existing = FindFirstObjectByType<Canvas>();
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
            }
        }
        #endregion
    }
}

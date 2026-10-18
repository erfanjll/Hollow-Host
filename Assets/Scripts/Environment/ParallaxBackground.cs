using UnityEngine;

namespace HollowHost.Environment
{
    /// <summary>
    /// سیستم پارالاکس پس‌زمینه تک‌لایه با کنترل دقیق کادربندی و سرعت.
    /// به همراه قابلیت جابجایی دستی به چپ و راست (Horizontal Offset) برای کادربندی دلخواه،
    /// و اسلایدرهای اختصاصی تنظیم سرعت لغزش نسبت به حرکت دوربین.
    /// </summary>
    public class ParallaxBackground : MonoBehaviour
    {
        public static ParallaxBackground Instance { get; private set; }

        [Header("دوربین هدف (اختیاری - در صورت خالی بودن Main Camera انتخاب می‌شود)")]
        [SerializeField] private Transform targetCamera;

        [Header("تنظیم خودکار بر اساس باند دوربین (Camera Bound Fitting)")]
        [Tooltip("اگر فعال باشد، موقعیت بک‌گراند بر اساس حرکت دوربین از MinBound تا MaxBound مپ می‌شود تا دقیقاً از اول شروع و در آخر باند تمام شود")]
        [SerializeField] private bool useBoundFitting = false;

        [Tooltip("حداقل باند افقی دوربین (ابتدای مرحله)")]
        [SerializeField] private float boundMinX = 0f;

        [Tooltip("حداکثر باند افقی دوربین (انتهای مرحله)")]
        [SerializeField] private float boundMaxX = 100f;

        [Tooltip("تنظیم دستی عرض بک‌گراند (در صورت 0 بودن، عرض از روی ابعاد اسپریت و اسکیل خوانده می‌شود)")]
        [SerializeField] private float customBackgroundWidth = 0f;

        [Header("کادربندی و موقعیت دستی (Framing & Offset)")]
        [Tooltip("تنظیم موقعیت افقی تصویر در کادر (برای بردن پس‌زمینه به چپ یا راست دلخواه)")]
        [SerializeField] private float horizontalOffset = 0f;

        [Tooltip("تنظیم موقعیت عمودی تصویر در کادر (برای بردن پس‌زمینه به بالا یا پایین دلخواه)")]
        [SerializeField] private float verticalOffset = 0f;

        [Header("تنظیم‌گر سرعت لغزش پارالاکس (Parallax Speed Tuner)")]
        [Tooltip("ضریب لغزش افقی بک‌گراند نسبت به حرکت دوربین:\n" +
                 "• ۰ = کاملاً فیکس به کادر دوربین (هیچ حرکتی ندارد)\n" +
                 "• ۰.۰۰۴ = فوق‌العاده آرام و دوردست (پیش‌فرض: ۱ متر جابجایی در ۲۵۰ متر دویدن)\n" +
                 "• ۰.۰۱۵ = ملایم و دلنشین\n" +
                 "• ۰.۰۴ = سرعت متوسط به بالا")]
        [Range(0f, 0.05f)]
        [SerializeField] private float horizontalDriftSpeed = 0.004f;

        [Tooltip("ضریب لغزش عمودی بک‌گراند (پیش‌فرض ۰ برای ثابت ماندن موقعیت عمودی تصویر هنگام پرش و سقوط)")]
        [Range(0f, 0.02f)]
        [SerializeField] private float verticalDriftSpeed = 0.0f;

        [Tooltip("ضریب کلی سرعت برای تست سریع و آسان در ادیتور (۱ = عادی، ۰.۵ = نصف سرعت، ۲ = دو برابر سرعت، ۰ = فریز کامل)")]
        [Range(0f, 15f)]
        [SerializeField] private float speedMultiplier = 1.0f;

        [Header("تنظیمات ابعاد، عمق و لایه‌بندی")]
        [Tooltip("موقعیت در محور Z برای قرارگیری در پشت تمامی کاراکترها و موانع")]
        [SerializeField] private float depthZ = 15.0f;

        [Tooltip("ترتیب رندر در لایه‌های اسپریت (مقادیر منفی پشت تمام آبجکت‌ها قرار می‌گیرند)")]
        [SerializeField] private int sortingOrder = -50;

        [Tooltip("ابعاد بزرگ‌نمایی تصویر")]
        [SerializeField] private Vector3 backgroundScale = new Vector3(0.93f, 0.93f, 0.93f);

        private Vector3 startCameraPos;
        private Vector2 worldOffsetFromTransformToCenter;
        private SpriteRenderer spriteRenderer;
        private bool isInitialized = false;
        private int lastUpdatedFrame = -1;

        public bool UseBoundFitting { get => useBoundFitting; set => useBoundFitting = value; }
        public float BoundMinX { get => boundMinX; set => boundMinX = value; }
        public float BoundMaxX { get => boundMaxX; set => boundMaxX = value; }
        public float CustomBackgroundWidth { get => customBackgroundWidth; set => customBackgroundWidth = value; }
        public float HorizontalOffset { get => horizontalOffset; set => horizontalOffset = value; }
        public float VerticalOffset { get => verticalOffset; set => verticalOffset = value; }
        public float HorizontalDriftSpeed { get => horizontalDriftSpeed; set => horizontalDriftSpeed = value; }
        public float VerticalDriftSpeed { get => verticalDriftSpeed; set => verticalDriftSpeed = value; }
        public float SpeedMultiplier { get => speedMultiplier; set => speedMultiplier = value; }
        public float DepthZ { get => depthZ; set => depthZ = value; }
        public int SortingOrder { get => sortingOrder; set => sortingOrder = value; }

        /// <summary>
        /// پیکربندی خودکار پارالاکس بر اساس باند دوربین مرحله جدید
        /// بک‌گراند دقیقاً از ابتدای باند minBoundX شروع و در انتهای maxBoundX به پایان می‌رسد.
        /// </summary>
        public void ConfigureBoundFitting(
            float minBoundX,
            float maxBoundX,
            float customWidth = 0f,
            float hOffset = 0f,
            float vOffset = 0f,
            float vDrift = 0.00165f,
            float depth = 15f,
            int sortOrder = -50)
        {
            useBoundFitting = true;
            boundMinX = minBoundX;
            boundMaxX = maxBoundX;
            customBackgroundWidth = customWidth;
            horizontalOffset = hOffset;
            verticalOffset = vOffset;
            verticalDriftSpeed = vDrift;
            depthZ = depth;
            sortingOrder = sortOrder;

            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null) spriteRenderer.sortingOrder = sortingOrder;

            EnsureCoverageAndScale();
            CalculateCenterOffset();

            // محاسبه مقادیر کلاسیک برای هماهنگی با اینسپکتور
            float bgWidth = GetBackgroundWidth();
            float camWidth = GetCameraViewportWidth();
            float slack = Mathf.Max(0f, bgWidth - camWidth);
            float camTravel = maxBoundX - minBoundX;

            horizontalDriftSpeed = (camTravel > 0.001f) ? (slack / camTravel) : 0f;
            speedMultiplier = 1f;

            if (targetCamera == null && Camera.main != null)
            {
                targetCamera = Camera.main.transform;
            }

            Vector3 camPos = targetCamera != null ? targetCamera.position : new Vector3(minBoundX, 0f, 0f);
            startCameraPos = new Vector3(minBoundX, camPos.y, camPos.z);
            isInitialized = true;

            UpdatePosition(camPos);
        }

        /// <summary>
        /// اطمینان از اینکه اسکیل بک‌گراند حداقل تمام کادر عمودی و افقی دوربین را به طور کامل پوشش می‌دهد
        /// </summary>
        public void EnsureCoverageAndScale()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null && spriteRenderer.sprite != null)
            {
                float nativeW = spriteRenderer.sprite.rect.width / spriteRenderer.sprite.pixelsPerUnit;
                float nativeH = spriteRenderer.sprite.rect.height / spriteRenderer.sprite.pixelsPerUnit;
                float camW = GetCameraViewportWidth();
                float camH = GetCameraViewportHeight();

                if (nativeW > 0.001f && nativeH > 0.001f)
                {
                    // در حالت باند فیتینگ، عرض باید حداقل 1.05 برابر عرض کادر دوربین باشد تا اسلک برای حرکت از اول تا آخر فراهم شود
                    float minScaleX = (camW * 1.05f) / nativeW;
                    float minScaleY = (camH * 1.05f) / nativeH;
                    float fitScale = Mathf.Max(1.0f, Mathf.Max(minScaleX, minScaleY));

                    if (transform.localScale.x < fitScale || transform.localScale.y < fitScale)
                    {
                        transform.localScale = new Vector3(fitScale, fitScale, 1f);
                    }
                }
            }
        }

        /// <summary>
        /// پیکربندی دستی سرعت‌ها و آفست‌ها
        /// </summary>
        public void ConfigureManual(
            float hOffset,
            float vOffset,
            float hDriftSpeed,
            float vDriftSpeed,
            float speedMult,
            float depth = 15f,
            int sortOrder = -50)
        {
            useBoundFitting = false;
            horizontalOffset = hOffset;
            verticalOffset = vOffset;
            horizontalDriftSpeed = hDriftSpeed;
            verticalDriftSpeed = vDriftSpeed;
            speedMultiplier = speedMult;
            depthZ = depth;
            sortingOrder = sortOrder;

            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null) spriteRenderer.sortingOrder = sortingOrder;

            CalculateCenterOffset();
        }

        /// <summary>
        /// محاسبه عرض فیزیکی بک‌گراند در مختصات جهانی
        /// </summary>
        public float GetBackgroundWidth()
        {
            if (customBackgroundWidth > 0f) return customBackgroundWidth;

            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null && spriteRenderer.sprite != null)
            {
                float scaleX = Mathf.Abs(transform.lossyScale.x);
                if (scaleX < 0.0001f) scaleX = 1f;
                return (spriteRenderer.sprite.rect.width / spriteRenderer.sprite.pixelsPerUnit) * scaleX;
            }

            return 20f;
        }

        /// <summary>
        /// محاسبه عرض کادر قابل رویت دوربین در مختصات جهانی
        /// </summary>
        public float GetCameraViewportWidth()
        {
            Camera cam = targetCamera != null ? targetCamera.GetComponent<Camera>() : (Camera.main != null ? Camera.main : null);
            if (cam != null && cam.orthographic)
            {
                return 2f * cam.orthographicSize * cam.aspect;
            }
            if (HollowHost.CameraSystem.CameraFollow.Instance != null && HollowHost.CameraSystem.CameraFollow.Instance.MainCam != null)
            {
                var cfCam = HollowHost.CameraSystem.CameraFollow.Instance.MainCam;
                return 2f * cfCam.orthographicSize * cfCam.aspect;
            }
            return 2f * 3.42f * (16f / 9f);
        }

        /// <summary>
        /// محاسبه ارتفاع کادر قابل رویت دوربین در مختصات جهانی
        /// </summary>
        public float GetCameraViewportHeight()
        {
            Camera cam = targetCamera != null ? targetCamera.GetComponent<Camera>() : (Camera.main != null ? Camera.main : null);
            if (cam != null && cam.orthographic)
            {
                return 2f * cam.orthographicSize;
            }
            if (HollowHost.CameraSystem.CameraFollow.Instance != null && HollowHost.CameraSystem.CameraFollow.Instance.MainCam != null)
            {
                var cfCam = HollowHost.CameraSystem.CameraFollow.Instance.MainCam;
                return 2f * cfCam.orthographicSize;
            }
            return 2f * 3.82f;
        }

        /// <summary>
        /// تعویض اسپریت پس‌زمینه (مثلاً هنگام ترنزیشن به لول جدید)
        /// </summary>
        public void SetBackgroundSprite(Sprite newSprite)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null && newSprite != null)
            {
                spriteRenderer.sprite = newSprite;
                CalculateCenterOffset();
            }
        }

        /// <summary>
        /// بازنشانی مبدا پارالاکس به موقعیت جدید دوربین بدون پرش تصویر در تلپورت
        /// </summary>
        public void ResetParallaxOrigin(Vector3 currentCamPos)
        {
            startCameraPos = currentCamPos;
            isInitialized = true;
            UpdatePosition(currentCamPos);
        }

        /// <summary>
        /// تنظیم آفست‌های کادربندی برای بک‌گراند جدید
        /// </summary>
        public void SetOffsets(float hOffset, float vOffset)
        {
            horizontalOffset = hOffset;
            verticalOffset = vOffset;
            if (targetCamera != null)
            {
                UpdatePosition(targetCamera.position);
            }
        }

        private void Awake()
        {
            if (Instance == null || !Instance.gameObject.activeInHierarchy)
            {
                Instance = this;
            }

            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = sortingOrder;
            }

            if (backgroundScale != Vector3.zero)
            {
                transform.localScale = backgroundScale;
            }
            CalculateCenterOffset();
        }

        private void OnEnable()
        {
            Instance = this;
        }

        private void OnDisable()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            if (targetCamera == null && Camera.main != null)
            {
                targetCamera = Camera.main.transform;
            }

            if (targetCamera != null)
            {
                if (!isInitialized)
                {
                    startCameraPos = targetCamera.position;
                    isInitialized = true;
                }
                UpdatePosition(targetCamera.position);
            }
        }

        private void OnValidate()
        {
            if (backgroundScale != Vector3.zero)
            {
                transform.localScale = backgroundScale;
            }
            CalculateCenterOffset();
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }
            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = sortingOrder;
            }

            if (targetCamera == null && Camera.main != null)
            {
                targetCamera = Camera.main.transform;
            }

            if (targetCamera != null)
            {
                if (!isInitialized) startCameraPos = targetCamera.position;
                UpdatePosition(targetCamera.position);
            }
        }

        private void CalculateCenterOffset()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (spriteRenderer != null && spriteRenderer.sprite != null)
            {
                Sprite s = spriteRenderer.sprite;
                Vector2 pivotPixels = s.pivot;
                Vector2 rectSize = s.rect.size;
                float ppu = s.pixelsPerUnit > 0 ? s.pixelsPerUnit : 100f;

                Vector2 normalizedPivot = new Vector2(pivotPixels.x / rectSize.x, pivotPixels.y / rectSize.y);
                float localCenterX = (0.5f - normalizedPivot.x) * (rectSize.x / ppu);
                float localCenterY = (0.5f - normalizedPivot.y) * (rectSize.y / ppu);

                worldOffsetFromTransformToCenter = new Vector2(
                    localCenterX * transform.localScale.x,
                    localCenterY * transform.localScale.y
                );
            }
            else
            {
                worldOffsetFromTransformToCenter = Vector2.zero;
            }
        }

        /// <summary>
        /// همگام‌سازی لحظه‌ای بدون تاخیر مستقیماً از CameraFollow در همان فریم
        /// </summary>
        public void UpdatePositionFromCamera(Vector3 camPos)
        {
            if (!isInitialized)
            {
                startCameraPos = camPos;
                isInitialized = true;
            }

            lastUpdatedFrame = Time.frameCount;
            UpdatePosition(camPos);
        }

        private void LateUpdate()
        {
            if (lastUpdatedFrame == Time.frameCount) return;

            if (!isInitialized)
            {
                if (targetCamera == null && Camera.main != null)
                {
                    targetCamera = Camera.main.transform;
                }

                if (targetCamera != null)
                {
                    startCameraPos = targetCamera.position;
                    isInitialized = true;
                }
                else
                {
                    return;
                }
            }

            if (targetCamera != null)
            {
                UpdatePosition(targetCamera.position);
            }
        }

        private void UpdatePosition(Vector3 currentCamPos)
        {
            float desiredCenterX;
            float desiredCenterY;

            if (useBoundFitting)
            {
                float camRange = boundMaxX - boundMinX;
                float t = (camRange > 0.001f) ? Mathf.Clamp01((currentCamPos.x - boundMinX) / camRange) : 0f;

                float bgWidth = GetBackgroundWidth();
                float camWidth = GetCameraViewportWidth();
                float slack = Mathf.Max(0f, bgWidth - camWidth);

                float bgCenterAtMin = boundMinX + (slack * 0.5f);
                float bgCenterAtMax = boundMaxX - (slack * 0.5f);

                desiredCenterX = Mathf.Lerp(bgCenterAtMin, bgCenterAtMax, t) + horizontalOffset;

                float camTravelY = currentCamPos.y - startCameraPos.y;
                float driftY = camTravelY * (verticalDriftSpeed * speedMultiplier);
                desiredCenterY = currentCamPos.y + verticalOffset - driftY;
            }
            else
            {
                Vector3 camTravel = currentCamPos - startCameraPos;

                float effectiveFactorX = horizontalDriftSpeed * speedMultiplier;
                float effectiveFactorY = verticalDriftSpeed * speedMultiplier;

                float driftX = camTravel.x * effectiveFactorX;
                float driftY = camTravel.y * effectiveFactorY;

                // موقعیت مرکز مطلوب با احتساب آفست دستی چپ/راست و بالا/پایین
                desiredCenterX = currentCamPos.x + horizontalOffset - driftX;
                desiredCenterY = currentCamPos.y + verticalOffset - driftY;
            }

            transform.position = new Vector3(
                desiredCenterX - worldOffsetFromTransformToCenter.x,
                desiredCenterY - worldOffsetFromTransformToCenter.y,
                depthZ
            );
        }
    }
}

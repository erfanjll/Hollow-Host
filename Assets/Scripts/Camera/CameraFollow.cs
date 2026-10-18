using UnityEngine;

namespace HollowHost.CameraSystem
{
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        public static CameraFollow Instance { get; private set; }

        [Header("Target Tracking")]
        [SerializeField] private Transform target;
        [Tooltip("آفست دستی عمودی نسبت به پلیر (فقط در صورت غیرفعال بودن AnchorGroundToBottom استفاده می‌شود)")]
        [SerializeField] private float yOffset = 1.2f;
        [Tooltip("آفست سه‌بعدی دوربین نسبت به هدف")]
        [SerializeField] private Vector3 offset = new Vector3(0f, 1.2f, -10f);
        [SerializeField] private float smoothTime = 0.2f;

        [Header("Ground / Platform Anchoring (تثبیت پلتفرم در پایین دوربین)")]
        [Tooltip("آیا پلتفرم/زمین همیشه در بخش پایینی کادر دوربین قفل بماند؟")]
        [SerializeField] private bool anchorGroundToBottom = true;

        [Tooltip("درصد ارتفاع کادر دوربین که پلتفرم در آن قرار می‌گیرد (0.16 یعنی پلتفرم همیشه در 16 درصدی پایین صفحه است)")]
        [Range(0.05f, 0.40f)]
        [SerializeField] private float groundScreenY = 0.16f;

        [Tooltip("لایه‌هایی که به عنوان زمین/پلتفرم شناسایی می‌شوند")]
        [SerializeField] private LayerMask groundLayers;

        [Tooltip("تنظیم دستی ارتفاع پلتفرم در صورت نیاز به جابجایی جزئی")]
        [SerializeField] private float groundOffsetAdjustment = 0f;

        [Header("Soul & Host Camera Y Settings (تنظیم اختصاصی ارتفاع دوربین در حالت روح و هاست)")]
        [Tooltip("آیا در حالت روح، ارتفاع Y دوربین قفل و کاملاً ثابت باشد تا با عبور از روی موانع و پلتفرم‌ها هرگز تکان نخورد؟")]
        [SerializeField] private bool lockSoulCameraY = true;

        [Tooltip("ارتفاع عمودی ثابت دوربین در حالت روح (تغییر این عدد در اینسپکتور ارتفاع دوربین روح را در صحنه تنظیم می‌کند)")]
        [SerializeField] private float soulCameraFixedY = -0.5f;

        [Tooltip("آفست دستی عمودی دوربین در حالت روح (در صورت غیرفعال بودن LockSoulCameraY)")]
        [SerializeField] private float soulYOffset = 0.5f;

        [Tooltip("آفست اولیه عمودی دوربین در حالت هاست (تنظیم ارتفاع پایه دوربین هاست)")]
        [SerializeField] private float hostInitialYOffset = 0.0f;

        [Tooltip("تنظیم میزان جابجایی عمودی پلتفرم در حالت هاست")]
        [SerializeField] private float hostGroundAdjustment = 0f;

        public bool LockSoulCameraY { get => lockSoulCameraY; set => lockSoulCameraY = value; }
        public float SoulCameraFixedY { get => soulCameraFixedY; set => soulCameraFixedY = value; }
        public float SoulYOffset { get => soulYOffset; set => soulYOffset = value; }
        public float HostInitialYOffset { get => hostInitialYOffset; set => hostInitialYOffset = value; }
        public float HostGroundAdjustment { get => hostGroundAdjustment; set => hostGroundAdjustment = value; }

        [Tooltip("حداکثر فاصله برای جستجوی زمین با ری‌کست به سمت پایین")]
        [SerializeField] private float maxGroundCheckDistance = 25f;

        [Tooltip("فاصله پیش‌فرض پای روح تا زمین در صورت عدم وجود کلایدر")]
        [SerializeField] private float defaultFeetOffset = 1.2f;

        public float YOffset
        {
            get => yOffset;
            set
            {
                yOffset = value;
                offset.y = value;
            }
        }

        public bool AnchorGroundToBottom
        {
            get => anchorGroundToBottom;
            set => anchorGroundToBottom = value;
        }

        public float GroundScreenY
        {
            get => groundScreenY;
            set => groundScreenY = Mathf.Clamp(value, 0.05f, 0.45f);
        }

        public float GroundOffsetAdjustment
        {
            get => groundOffsetAdjustment;
            set => groundOffsetAdjustment = value;
        }

        [Header("Host Jump Camera Deadzone (کنترل حرکت عمودی دوربین در حین پرش هاست)")]
        [Tooltip("آیا در حین پرش هاست، دوربین در پرش‌های عادی ثابت بماند و فقط بعد از عبور از ارتفاع مشخصی بالا برود؟")]
        [SerializeField] private bool enableJumpVerticalThreshold = true;

        [Tooltip("آستانه ارتفاعی Y برای شروع حرکت عمودی دوربین به بالا (مثلاً عدد 2.0 باعث می‌شود پریدن روی سنگ معلق اول بازی با ارتفاع 0.8 دوربین را بالا نبرد)")]
        [SerializeField] private float jumpCameraThresholdY = 2.0f;

        public bool EnableJumpVerticalThreshold { get => enableJumpVerticalThreshold; set => enableJumpVerticalThreshold = value; }
        public float JumpCameraThresholdY { get => jumpCameraThresholdY; set => jumpCameraThresholdY = value; }

        [Header("Camera Size / Zoom (تنظیم سایز دوربین در حالت روح و هاست)")]
        [Tooltip("سایز ارتوگرافیک دوربین در حالت روح")]
        [SerializeField] private float soulCameraSize = 3.5f;

        [Tooltip("سایز ارتوگرافیک دوربین در حالت هاست")]
        [SerializeField] private float hostCameraSize = 3.42f;

        public float SoulCameraSize
        {
            get => soulCameraSize;
            set
            {
                soulCameraSize = value;
                if (IsSoulTarget())
                {
                    targetOrthoSize = value;
                    if (cam != null && cam.orthographic)
                    {
                        cam.orthographicSize = value;
                    }
                }
            }
        }

        public float HostCameraSize
        {
            get => hostCameraSize;
            set
            {
                hostCameraSize = value;
                if (!IsSoulTarget())
                {
                    targetOrthoSize = value;
                    if (cam != null && cam.orthographic)
                    {
                        cam.orthographicSize = value;
                    }
                }
            }
        }

        [Header("Horizontal Framing & Offset (کادربندی افقی روح و هاست)")]
        [Tooltip("میزان آفست افقی دوربین نسبت به هاست (عدد مثبت هاست را در سمت چپ کادر قرار می‌دهد تا جلوی دید به سمت راست بازتر باشد)")]
        [SerializeField] private float hostCameraOffsetX = 2.0f;

        [Tooltip("میزان آفست افقی دوربین نسبت به روح (پیش‌فرض ۰ برای قرارگیری دقیق در مرکز تصویر)")]
        [SerializeField] private float soulCameraOffsetX = 0f;

        public float HostCameraOffsetX { get => hostCameraOffsetX; set => hostCameraOffsetX = value; }
        public float SoulCameraOffsetX { get => soulCameraOffsetX; set => soulCameraOffsetX = value; }

        [Header("Camera Vertical Limits & Lower Clamp (محدودیت‌های عمودی و حداقل ارتفاع)")]
        [Tooltip("آیا قفل حداقل ارتفاع فعال باشد تا دوربین هرگز پایین‌تر از این حد یا ارتفاع اولیه بازی نرود؟")]
        [SerializeField] private bool clampMinCameraY = true;

        [Tooltip("حداقل ارتفاع مجاز دوربین (پیش‌فرض -0.5 یا ارتفاع اولیه در شروع بازی)")]
        [SerializeField] private float minCameraY = -0.5f;

        public bool ClampMinCameraY { get => clampMinCameraY; set => clampMinCameraY = value; }
        public float MinCameraY { get => minCameraY; set => minCameraY = value; }

        [Header("Boss Arena Camera Settings (تنظیمات اختصاصی دوربین مپ باس)")]
        [Tooltip("آیا در مپ باس حرکت عمودی دوربین کاملاً قفل باشد تا هیچ بالا و پایینی نداشته باشد؟")]
        [SerializeField] private bool lockBossCameraY = true;

        [Tooltip("ارتفاع عمودی ثابت و بدون تغییر دوربین در مپ باس")]
        [SerializeField] private float bossCameraFixedY = -0.5f;

        [Tooltip("مختصات شروع مپ باس بر روی محور افقی X")]
        [SerializeField] private float bossArenaStartX = 370f;

        public bool LockBossCameraY { get => lockBossCameraY; set => lockBossCameraY = value; }
        public float BossCameraFixedY { get => bossCameraFixedY; set => bossCameraFixedY = value; }
        public float BossArenaStartX { get => bossArenaStartX; set => bossArenaStartX = value; }

        public bool IsBossArena()
        {
            if (useBounds && minBounds.x >= bossArenaStartX) return true;
            if (target != null && target.position.x >= bossArenaStartX) return true;
            if (transform.position.x >= bossArenaStartX) return true;
            return false;
        }

        [Header("UpLimit Settings (محدودیت ارتفاعی با آبجکت UpLimit)")]
        [Tooltip("ترانسفورم آبجکت UpLimit در صحنه (اگر خالی باشد خودکار جستجو می‌شود)")]
        [SerializeField] private Transform upLimitTarget;

        [Tooltip("آستانه پیش‌فرض Y در صورتی که آبجکت UpLimit در صحنه یافت نشود")]
        [SerializeField] private float defaultUpLimitY = 4.98f;

        [Tooltip("آیا سیستم UpLimit فعال باشد؟ (تا رسیدن پلیر به این ارتفاع، دوربین به بالا حرکت نمی‌کند)")]
        [SerializeField] private bool useUpLimitThreshold = true;

        [Tooltip("ضریب دنبال‌کردن ارتفاع اضافی بعد از عبور از UpLimit")]
        [SerializeField] private float upLimitFollowRatio = 1.0f;

        public Transform UpLimitTarget { get => upLimitTarget; set => upLimitTarget = value; }
        public float DefaultUpLimitY { get => defaultUpLimitY; set => defaultUpLimitY = value; }
        public bool UseUpLimitThreshold { get => useUpLimitThreshold; set => useUpLimitThreshold = value; }
        public float UpLimitFollowRatio { get => upLimitFollowRatio; set => upLimitFollowRatio = value; }

        public void FindUpLimitTarget()
        {
            if (upLimitTarget != null) return;
            GameObject upObj = GameObject.Find("UpLimit");
            if (upObj != null)
            {
                upLimitTarget = upObj.transform;
            }
        }

        [Header("Boundaries & Deadzone")]
        [SerializeField] private bool useBounds = false;
        [SerializeField] private Vector2 minBounds = new Vector2(-100f, -100f);
        [SerializeField] private Vector2 maxBounds = new Vector2(100f, 100f);

        [Header("Zoom Settings")]
        [SerializeField] private float defaultOrthoSize = 5f;
        [SerializeField] private float zoomSpeed = 3f;

        private Camera cam;
        private Vector3 currentVelocity = Vector3.zero;
        private float targetOrthoSize;
        private float lastDetectedGroundY = float.MinValue;
        private float lastGroundedTargetY = float.MinValue;
        private float lastMainGroundY = float.MinValue;

        // Screen Shake variables
        private float shakeDuration = 0f;
        private float shakeMagnitude = 0.1f;
        private Vector3 shakeOffset = Vector3.zero;

        public Transform CurrentTarget => target;
        public Camera MainCam => cam;
        public float TargetOrthoSize => targetOrthoSize;
        public bool UseBounds { get => useBounds; set => useBounds = value; }
        public Vector2 MinBounds { get => minBounds; set => minBounds = value; }
        public Vector2 MaxBounds { get => maxBounds; set => maxBounds = value; }

        private Vector2 initialMinBounds;
        private Vector2 initialMaxBounds;
        private bool initialUseBounds;

        public Vector2 InitialMinBounds => initialMinBounds;
        public Vector2 InitialMaxBounds => initialMaxBounds;
        public bool InitialUseBounds => initialUseBounds;

        public void ResetToInitialBounds()
        {
            SetBounds(initialMinBounds, initialMaxBounds, initialUseBounds);
        }

        public void SetBounds(Vector2 min, Vector2 max, bool enableBounds = true)
        {
            minBounds = min;
            maxBounds = max;
            useBounds = enableBounds;
        }

        public void SnapToTarget()
        {
            if (target != null)
            {
                lastDetectedGroundY = GetPlatformY();
                lastMainGroundY = lastDetectedGroundY;
                transform.position = CalculateDesiredPosition();
                currentVelocity = Vector3.zero;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            initialMinBounds = minBounds;
            initialMaxBounds = maxBounds;
            initialUseBounds = useBounds;

            cam = GetComponent<Camera>();
            if (cam.orthographic)
            {
                defaultOrthoSize = cam.orthographicSize;
                bool isSoul = IsSoulTarget();
                targetOrthoSize = isSoul ? soulCameraSize : hostCameraSize;
                cam.orthographicSize = targetOrthoSize;
            }

            if (clampMinCameraY && minCameraY <= -99f)
            {
                minCameraY = transform.position.y;
            }

            if (groundLayers == 0)
            {
                groundLayers = LayerMask.GetMask("Default", "Ground");
            }

            // Ensure ParallaxBackground is attached to Scene-1_0
            GameObject scene1 = GameObject.Find("Scene-1_0");
            if (scene1 != null && scene1.GetComponent<HollowHost.Environment.ParallaxBackground>() == null)
            {
                scene1.AddComponent<HollowHost.Environment.ParallaxBackground>();
            }

            // Ensure AstralAtmosphere is present on Camera
            if (GetComponent<AstralAtmosphere>() == null)
            {
                gameObject.AddComponent<AstralAtmosphere>();
            }

            // Ensure BackgroundDustAtmosphere is present on Camera
            if (GetComponentInChildren<HollowHost.Environment.BackgroundDustAtmosphere>() == null)
            {
                GameObject dustObj = new GameObject("BackgroundDustAtmosphere");
                dustObj.transform.SetParent(transform, false);
                dustObj.AddComponent<HollowHost.Environment.BackgroundDustAtmosphere>();
            }
        }

        private void Start()
        {
            FindUpLimitTarget();

            if (target == null)
            {
                // Auto-detect player or soul if available
                FindDefaultTarget();
            }

            if (target != null)
            {
                lastDetectedGroundY = GetPlatformY();
            }
        }

        private void OnValidate()
        {
            offset.y = yOffset;
            if (cam == null) cam = GetComponent<Camera>();
            if (cam != null && cam.orthographic)
            {
                bool isSoul = IsSoulTarget();
                float desired = isSoul ? soulCameraSize : hostCameraSize;
                targetOrthoSize = desired;
                cam.orthographicSize = desired;
            }
        }

        private void LateUpdate()
        {
            if (HollowHost.UI.PauseMenuController.IsPaused)
            {
                return;
            }

            if (target == null)
            {
                FindDefaultTarget();
                if (target == null) return;
            }

            // Sync inspector yOffset
            offset.y = yOffset;

            // 1. Clean, rock-solid orthographic zoom handling (تغییر نرم سایز دوربین بین روح و هاست)
            bool isSoul = IsSoulTarget();
            float desiredZoom = isSoul ? soulCameraSize : hostCameraSize;
            targetOrthoSize = desiredZoom;

            if (cam != null && cam.orthographic)
            {
                float effectiveSpeed = Mathf.Max(zoomSpeed, 2.5f);
                if (Mathf.Abs(cam.orthographicSize - targetOrthoSize) > 0.002f)
                {
                    cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetOrthoSize, Time.unscaledDeltaTime * effectiveSpeed);
                }
                else
                {
                    cam.orthographicSize = targetOrthoSize;
                }
            }

            bool isBossArena = lockBossCameraY && IsBossArena();

            // 2. Compute target position with ground anchoring & limits
            Vector3 desiredPosition = CalculateDesiredPosition();

            Vector3 smoothedPosition = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

            if (isBossArena)
            {
                // در مپ باس، حرکت عمودی دوربین کاملاً قفل است و هیچ بالا و پایینی رخ نمی‌دهد
                smoothedPosition.y = bossCameraFixedY;
            }
            else if (clampMinCameraY && smoothedPosition.y < minCameraY)
            {
                smoothedPosition.y = minCameraY;
            }

            // 3. Screen shake computation
            if (shakeDuration > 0f)
            {
                shakeOffset = Random.insideUnitCircle * shakeMagnitude;
                shakeDuration -= Time.unscaledDeltaTime;
                if (isBossArena)
                {
                    shakeOffset.y = 0f; // عدم لرزش یا پرش عمودی در مپ باس
                }
            }
            else
            {
                shakeOffset = Vector3.zero;
            }

            smoothedPosition.x += shakeOffset.x;
            if (isBossArena)
            {
                smoothedPosition.y = bossCameraFixedY;
            }
            else
            {
                smoothedPosition.y += shakeOffset.y;
            }
            transform.position = smoothedPosition;

            // 4. Direct zero-latency parallax background update
            if (HollowHost.Environment.ParallaxBackground.Instance != null)
            {
                HollowHost.Environment.ParallaxBackground.Instance.UpdatePositionFromCamera(smoothedPosition);
            }
        }

        /// <summary>
        /// موقعیت هدف دوربین با در نظر گرفتن لنگر شدن پلتفرم به پایین صفحه و زوم لحظه‌ای
        /// </summary>
        public Vector3 CalculateDesiredPosition()
        {
            if (target == null) return transform.position;

            bool isSoul = IsSoulTarget();

            // در مپ باس حرکت عمودی کاملاً قفل و فقط در راستای X است
            if (lockBossCameraY && IsBossArena())
            {
                float activeBossOffsetX = isSoul ? soulCameraOffsetX : hostCameraOffsetX;
                float bossDesiredX = target.position.x + activeBossOffsetX;
                Vector3 bossDesired = new Vector3(bossDesiredX, bossCameraFixedY, offset.z);
                if (useBounds)
                {
                    bossDesired.x = Mathf.Clamp(bossDesired.x, minBounds.x, maxBounds.x);
                }
                return bossDesired;
            }

            float currentOrtho = cam != null && cam.orthographic ? cam.orthographicSize : defaultOrthoSize;
            float targetY;

            if (!isSoul && target != null)
            {
                var host = target.GetComponent<HollowHost.Host.HostController>() ?? target.GetComponentInParent<HollowHost.Host.HostController>();
                if (host != null)
                {
                    if (!host.IsJumping)
                    {
                        lastGroundedTargetY = target.position.y;
                    }
                }
                else
                {
                    var rb2d = target.GetComponent<Rigidbody2D>();
                    if (rb2d == null || Mathf.Abs(rb2d.linearVelocity.y) < 0.1f)
                    {
                        lastGroundedTargetY = target.position.y;
                    }
                }
            }

            if (isSoul)
            {
                // در حالت روح، حرکت تنها در راستای چپ و راست است.
                // قفل بودن Y باعث می‌شود با عبور از روی پلتفرم‌ها یا انمی‌ها، دوربین هرگز به بالا و پایین تکان نخورد.
                if (lockSoulCameraY)
                {
                    targetY = soulCameraFixedY;
                }
                else
                {
                    targetY = target.position.y + soulYOffset;
                }
            }
            else
            {
                // در حالت هاست:
                // UpLimit تنها در بایوم اول (قبل از مختصات x = 130) معتبر است؛ در بایوم ۲ و میدان باس زمین و پلتفرم‌ها دوربین را کنترل می‌کنند
                bool isUpLimitApplicable = useUpLimitThreshold && target.position.x < 130f;
                if (isUpLimitApplicable)
                {
                    if (upLimitTarget == null) FindUpLimitTarget();
                    float upThresholdY = (upLimitTarget != null) ? upLimitTarget.position.y : defaultUpLimitY;

                    // تا زمانی که پلیر به ارتفاع UpLimit نرسیده، دوربین به بالا نمی‌رود و روی حداقل ارتفاع تثبیت می‌ماند
                    if (target.position.y <= upThresholdY)
                    {
                        targetY = minCameraY;
                    }
                    else
                    {
                        // وقتی پلیر از این ارتفاع بالاتر رفت یا از روی آن ارتفاع جامپ زد، دوربین به نسبت مازاد بالا می‌رود
                        float excess = target.position.y - upThresholdY;
                        targetY = minCameraY + (excess * upLimitFollowRatio);
                    }
                }
                else if (anchorGroundToBottom)
                {
                    float platformY = GetPlatformY();

                    if (enableJumpVerticalThreshold)
                    {
                        // ۱. ثبت و تثبیت ارتفاع زمین اصلی:
                        if (lastMainGroundY <= float.MinValue + 100f)
                        {
                            lastMainGroundY = platformY;
                        }
                        else
                        {
                            bool isGrounded = true;
                            var host = target.GetComponent<HollowHost.Host.HostController>() ?? target.GetComponentInParent<HollowHost.Host.HostController>();
                            if (host != null)
                            {
                                isGrounded = host.IsGrounded;
                            }

                            if (isGrounded)
                            {
                                // همگام‌سازی نرم ارتفاع زمین وقتی هاست روی زمین مستقر است
                                lastMainGroundY = Mathf.Lerp(lastMainGroundY, platformY, Time.unscaledDeltaTime * 6.0f);
                            }
                        }

                        // ارتفاع پایه دوربین دقیقاً روی زمین اصلی لنگر می‌ماند
                        targetY = lastMainGroundY + currentOrtho * (1f - 2f * groundScreenY) + groundOffsetAdjustment + hostGroundAdjustment + hostInitialYOffset;

                        // فقط زمانی که هاست در حین پرش بیشتر از آستانه (jumpCameraThresholdY) از زمین فاصله بگیرد، دوربین بالا می‌رود
                        float jumpElevation = target.position.y - lastMainGroundY;
                        if (jumpElevation > jumpCameraThresholdY)
                        {
                            targetY += (jumpElevation - jumpCameraThresholdY);
                        }
                    }
                    else
                    {
                        // فرمول لنگر شدن پلتفرم به همراه آفست اولیه هاست
                        targetY = platformY + currentOrtho * (1f - 2f * groundScreenY) + groundOffsetAdjustment + hostGroundAdjustment + hostInitialYOffset;

                        // محدوده ایمن ارتفاعی پیش‌فرض
                        float camBottom = targetY - currentOrtho;
                        float topSafeLimit = camBottom + (2f * currentOrtho) * 0.72f;
                        if (target.position.y > topSafeLimit)
                        {
                            targetY += (target.position.y - topSafeLimit);
                        }
                    }
                }
                else
                {
                    // در صورت غیرفعال بودن AnchorGroundToBottom:
                    float baseY = (lastGroundedTargetY != float.MinValue) ? lastGroundedTargetY : target.position.y;
                    targetY = baseY + offset.y + hostInitialYOffset;

                    if (enableJumpVerticalThreshold)
                    {
                        // در پرش‌های عادی دوربین روی زمین قفل می‌ماند و فقط بعد از عبور از jumpCameraThresholdY بالا می‌رود
                        if (target.position.y > jumpCameraThresholdY)
                        {
                            targetY += (target.position.y - jumpCameraThresholdY);
                        }
                    }
                    else
                    {
                        targetY = target.position.y + offset.y + hostInitialYOffset;
                    }
                }
            }

            // قفل حداقل ارتفاع: دوربین هرگز پایین‌تر از minCameraY نخواهد رفت (به‌ویژه هنگام سقوط پلیر)
            if (clampMinCameraY)
            {
                targetY = Mathf.Max(targetY, minCameraY);
            }

            // کادربندی افقی: در فرم روح دقیقاً وسط و در فرم هاست متمایل به چپ با آفست قابل تنظیم hostCameraOffsetX
            float activeOffsetX = isSoul ? soulCameraOffsetX : hostCameraOffsetX;
            float desiredX = target.position.x + activeOffsetX;

            Vector3 desired = new Vector3(desiredX, targetY, offset.z);

            if (useBounds)
            {
                desired.x = Mathf.Clamp(desired.x, minBounds.x, maxBounds.x);
                desired.y = Mathf.Clamp(desired.y, minBounds.y, maxBounds.y);
            }

            if (clampMinCameraY)
            {
                desired.y = Mathf.Max(desired.y, minCameraY);
            }

            return desired;
        }

        public bool IsSoulTarget()
        {
            if (target == null) return false;
            if (target.GetComponent<HollowHost.Host.HostController>() != null || target.GetComponentInParent<HollowHost.Host.HostController>() != null)
                return false;
            if (Soul.PossessionManager.Instance != null && Soul.PossessionManager.Instance.IsSoulForm) return true;
            if (target.GetComponent<Soul.SoulController>() != null || target.GetComponentInParent<Soul.SoulController>() != null) return true;
            return false;
        }

        /// <summary>
        /// تشخیص دقیق ارتفاع پلتفرم یا زمین زیر پای تارگت
        /// </summary>
        public float GetPlatformY()
        {
            if (target == null) return transform.position.y;

            Vector2 rayOrigin = target.position;
            Collider2D targetCol = target.GetComponent<Collider2D>();
            if (targetCol != null)
            {
                rayOrigin = new Vector2(targetCol.bounds.center.x, targetCol.bounds.min.y + 0.35f);
            }

            RaycastHit2D[] hits = Physics2D.RaycastAll(rayOrigin, Vector2.down, maxGroundCheckDistance, groundLayers);
            float highestGroundY = float.MinValue;
            bool foundGround = false;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit2D hit = hits[i];
                if (hit.collider == null || hit.collider.isTrigger) continue;

                // نادیده گرفتن کلایدرهای خود تارگت
                if (hit.collider.gameObject == target.gameObject || hit.collider.transform.root == target.root)
                    continue;

                // نادیده گرفتن دشمنان و پلیرها (فقط زمین و سطوح محیطی مد نظر است)
                if (hit.collider.CompareTag("Enemy") || hit.collider.CompareTag("Player"))
                    continue;

                // نادیده گرفتن هاست‌ها و کاراکترها (تا هنگام عبور روح از روی کاراکترها، بدن آن‌ها به عنوان زمین شناخته نشود)
                if (hit.collider.GetComponentInParent<HollowHost.Host.HostController>() != null ||
                    hit.collider.GetComponentInParent<HollowHost.Soul.SoulController>() != null ||
                    hit.collider.GetComponentInParent<HollowHost.AI.NeedleAI>() != null ||
                    hit.collider.GetComponentInParent<HollowHost.AI.ChimeAI>() != null ||
                    hit.collider.GetComponentInParent<HollowHost.AI.GiantAI>() != null ||
                    hit.collider.GetComponentInParent<HollowHost.AI.BossAI>() != null)
                {
                    continue;
                }

                // نادیده گرفتن هر انتیتی دارای ریجیدبادی غیر استاتیک (شامل تمام کاراکترها، انیمال‌ها و پرتابه‌ها)
                if (hit.collider.attachedRigidbody != null && hit.collider.attachedRigidbody.bodyType != RigidbodyType2D.Static)
                {
                    continue;
                }

                // بررسی اینکه سطح برخورد در زیر مبدا ری‌کست باشد
                if (hit.point.y <= rayOrigin.y + 0.1f)
                {
                    if (hit.point.y > highestGroundY)
                    {
                        highestGroundY = hit.point.y;
                        foundGround = true;
                    }
                }
            }

            if (foundGround)
            {
                lastDetectedGroundY = highestGroundY;
                return highestGroundY;
            }

            // در صورتی که موقتاً در حال پرش بر روی گودال هستیم از آخرین ارتفاع معتبر استفاده شود
            if (lastDetectedGroundY > float.MinValue + 100f && Mathf.Abs(target.position.y - lastDetectedGroundY) < maxGroundCheckDistance)
            {
                return lastDetectedGroundY;
            }

            if (targetCol != null)
            {
                return targetCol.bounds.min.y;
            }

            return target.position.y - defaultFeetOffset;
        }

        public void SetTarget(Transform newTarget, bool snapImmediately = false)
        {
            target = newTarget;
            if (target != null)
            {
                lastDetectedGroundY = GetPlatformY();
                lastMainGroundY = lastDetectedGroundY;
            }

            if (snapImmediately && target != null)
            {
                Vector3 snapPos = CalculateDesiredPosition();
                transform.position = snapPos;
                currentVelocity = Vector3.zero;
            }
        }

        public void SetZoom(float newOrthoSize, float speed = 3f)
        {
            targetOrthoSize = newOrthoSize;
            if (speed <= 0f)
            {
                if (cam == null) cam = GetComponent<Camera>();
                if (cam != null && cam.orthographic) cam.orthographicSize = newOrthoSize;
                zoomSpeed = 3f;
            }
            else
            {
                zoomSpeed = speed;
            }
        }

        public void SetBreathingSway(bool enabled, float amplitude = 0f, float frequency = 0f)
        {
            // Breathing sway completely disabled for steady, clear view
        }

        public void ResetZoom(float speed = 3f)
        {
            targetOrthoSize = defaultOrthoSize;
            zoomSpeed = speed;
        }

        public void DoShake(float duration, float magnitude)
        {
            shakeDuration = duration;
            shakeMagnitude = magnitude;
        }

        private void FindDefaultTarget()
        {
            // Look for tagged player or SoulController
            GameObject soulObj = GameObject.FindWithTag("Player");
            if (soulObj != null)
            {
                target = soulObj.transform;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (useBounds)
            {
                Gizmos.color = Color.cyan;
                Vector3 center = new Vector3((minBounds.x + maxBounds.x) * 0.5f, (minBounds.y + maxBounds.y) * 0.5f, 0f);
                Vector3 size = new Vector3(maxBounds.x - minBounds.x, maxBounds.y - minBounds.y, 0.1f);
                Gizmos.DrawWireCube(center, size);
            }

            if (anchorGroundToBottom && target != null)
            {
                float platformY = Application.isPlaying ? lastDetectedGroundY : GetPlatformY();
                if (platformY > float.MinValue + 100f)
                {
                    Gizmos.color = Color.green;
                    Gizmos.DrawLine(new Vector3(target.position.x - 5f, platformY, 0f), new Vector3(target.position.x + 5f, platformY, 0f));
                }
            }
        }
    }
}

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

            cam = GetComponent<Camera>();
            if (cam.orthographic)
            {
                defaultOrthoSize = cam.orthographicSize;
                targetOrthoSize = defaultOrthoSize;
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
        }

        private void Start()
        {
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
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                FindDefaultTarget();
                if (target == null) return;
            }

            // Sync inspector yOffset
            offset.y = yOffset;

            // 1. Clean, rock-solid orthographic zoom handling
            if (cam != null && cam.orthographic)
            {
                if (Mathf.Abs(cam.orthographicSize - targetOrthoSize) > 0.005f)
                {
                    cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetOrthoSize, Time.unscaledDeltaTime * zoomSpeed);
                }
            }

            // 2. Compute target position with ground anchoring
            Vector3 desiredPosition = CalculateDesiredPosition();

            Vector3 smoothedPosition = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

            // 3. Screen shake computation
            if (shakeDuration > 0f)
            {
                shakeOffset = Random.insideUnitCircle * shakeMagnitude;
                shakeDuration -= Time.unscaledDeltaTime;
            }
            else
            {
                shakeOffset = Vector3.zero;
            }

            smoothedPosition.x += shakeOffset.x;
            smoothedPosition.y += shakeOffset.y;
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

            float currentOrtho = cam != null && cam.orthographic ? cam.orthographicSize : defaultOrthoSize;
            float targetY;

            bool isSoul = IsSoulTarget();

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
                if (anchorGroundToBottom)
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

                    float camBottom2 = targetY - currentOrtho;
                    float bottomSafeLimit = camBottom2 + (2f * currentOrtho) * 0.06f;
                    if (target.position.y < bottomSafeLimit)
                    {
                        targetY -= (bottomSafeLimit - target.position.y);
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

            Vector3 desired = new Vector3(target.position.x + offset.x, targetY, offset.z);

            if (useBounds)
            {
                desired.x = Mathf.Clamp(desired.x, minBounds.x, maxBounds.x);
                desired.y = Mathf.Clamp(desired.y, minBounds.y, maxBounds.y);
            }

            return desired;
        }

        public bool IsSoulTarget()
        {
            if (target == null) return false;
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
            zoomSpeed = speed;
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

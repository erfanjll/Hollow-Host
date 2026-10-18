using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.Host;
using HollowHost.Soul;
using HollowHost.Combat;

namespace HollowHost.Environment
{
    /// <summary>
    /// صفحه فشاری مکانیکی (Pressure Plate):
    /// - شامل بدنه پایه (Plate) و دکمه متحرک بالایی (Up).
    /// - با پا گذاشتن کاراکتر (پلیر در فرم روح، هاست تسخیر شده، یا کالبد انمی‌های ناک‌داون شده)
    ///   دکمه Up به نرمی و با یک حس مکانیکی ملموس به سمت پایین فشرده می‌شود.
    /// - به همراه فرورفتن دکمه، کاراکترهای ایستاده بر روی آن نیز همگام با جابجایی دکمه (deltaMove)
    ///   به سمت پایین منتقل می‌شوند تا پلیر فرورفتن فیزیکی صفحه را به صورت محسوس احساس کند.
    /// - با فشرده شدن، آسانسور متصل (VerticalMovingPlatform) فعال شده و تا ابد به صورت خودکار
    ///   رفت و برگشت می‌کند (حالت پیوسته).
    /// </summary>
    public class PressurePlate : MonoBehaviour
    {
        #region Inspector Fields
        [Header("--- پلتفرم متصل (Connected Platform / Elevator) ---")]
        [Tooltip("پلتفرمی که با فشرده شدن این صفحه فعال شده و حرکت می‌کند")]
        [SerializeField] private VerticalMovingPlatform connectedPlatform;

        [Header("--- بخش متحرک دکمه (Up Part Animation) ---")]
        [Tooltip("ترنسفورم بخش دکمه Up که به پایین فشرده می‌شود (در صورت خالی بودن خودکار پیدا می‌شود)")]
        [SerializeField] private Transform upPartTransform;

        [Tooltip("کولایدر بخش پایه دکمه Plate (برای جلوگیری از گیر کردن کاراکتر روی لبه پایه در هنگام فرورفتن)")]
        [SerializeField] private Collider2D plateCollider;

        [Tooltip("میزان جابجایی دکمه به سمت پایین در محور Y محلی (مقدار مناسب و محسوس: 0.04 الی 0.05)")]
        [SerializeField] private float pressDownDistance = 0.045f;

        [Tooltip("مدت زمان انیمیشن فشرده شدن دکمه (ثانیه)")]
        [SerializeField] private float pressDuration = 0.10f;

        [Tooltip("آیا پس از یک‌بار فشرده شدن، دکمه برای همیشه پایین بماند؟")]
        [SerializeField] private bool stayPressedPermanently = true;

        [Header("--- فیلتر موجودات مجاز (Occupant Filter) ---")]
        [Tooltip("آیا پلیر در فرم روح (Soul) می‌تواند صفحه را فشار دهد؟")]
        [SerializeField] private bool allowSoul = true;

        [Tooltip("آیا هاست در حال کنترل بازیکن می‌تواند صفحه را فشار دهد؟")]
        [SerializeField] private bool allowPossessedHost = true;

        [Tooltip("آیا بدنه‌های هاست رها شده و ناک‌داون (انمی‌های بیهوش روی زمین) می‌توانند صفحه را فشار دهند؟")]
        [SerializeField] private bool allowKnockedDownBodies = true;

        [Tooltip("آیا هر آبجکت فیزیکی دارای Rigidbody2D می‌تواند صفحه را فشار دهد؟")]
        [SerializeField] private bool allowAnyPhysicsObject = false;

        [Header("--- صدا و افکت‌ها (Audio Feedback) ---")]
        [Tooltip("منبع پخش صدا")]
        [SerializeField] private AudioSource audioSource;

        [Tooltip("صدای کلیک یا فشرده شدن مکانیکی دکمه")]
        [SerializeField] private AudioClip pressClip;
        #endregion

        private Vector3 initialUpLocalPos;
        private Vector3 pressedUpLocalPos;
        private Collider2D upCollider;
        private bool isPressed = false;
        private bool isInitialPosCached = false;
        private Coroutine animateCoroutine;
        private readonly HashSet<Collider2D> currentOccupants = new HashSet<Collider2D>();

        public bool IsPressed => isPressed;
        public VerticalMovingPlatform ConnectedPlatform => connectedPlatform;
        public Transform UpPartTransform => upPartTransform;
        public float PressDownDistance { get => pressDownDistance; set => pressDownDistance = value; }

        private void Awake()
        {
            // ۱. یافتن خودکار بخش Up در صورت خالی بودن
            if (upPartTransform == null)
            {
                upPartTransform = transform.Find("Up");
                if (upPartTransform == null)
                {
                    foreach (Transform child in transform)
                    {
                        if (child.name.Equals("Up", System.StringComparison.OrdinalIgnoreCase))
                        {
                            upPartTransform = child;
                            break;
                        }
                    }
                }
            }

            if (upPartTransform != null && !isInitialPosCached)
            {
                initialUpLocalPos = upPartTransform.localPosition;
                pressedUpLocalPos = initialUpLocalPos - new Vector3(0f, pressDownDistance, 0f);
                upCollider = upPartTransform.GetComponent<Collider2D>();
                isInitialPosCached = true;
            }

            // ۲. یافتن خودکار کولایدر بدنه Plate
            if (plateCollider == null)
            {
                Transform plateChild = transform.Find("Plate");
                if (plateChild != null)
                {
                    plateCollider = plateChild.GetComponent<Collider2D>();
                }
            }

            // ۳. یافتن خودکار پلتفرم در صورت خالی بودن
            if (connectedPlatform == null)
            {
                connectedPlatform = FindAnyObjectByType<VerticalMovingPlatform>();
            }

            // ۴. راه‌اندازی پخش صدا
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.playOnAwake = false;
                    audioSource.spatialBlend = 0.4f;
                }
            }

            if (pressClip == null)
            {
                pressClip = Resources.Load<AudioClip>("Audio/Click");
            }

            // ۵. راه‌اندازی سنسورها روی تمام فرزندان دارای کولایدر (مانند Up و Plate)
            SetupChildColliderForwarders();
        }

        private void Start()
        {
            if (upPartTransform != null && !isInitialPosCached)
            {
                initialUpLocalPos = upPartTransform.localPosition;
                pressedUpLocalPos = initialUpLocalPos - new Vector3(0f, pressDownDistance, 0f);
                if (upCollider == null) upCollider = upPartTransform.GetComponent<Collider2D>();
                isInitialPosCached = true;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (upPartTransform != null && !Application.isPlaying)
            {
                initialUpLocalPos = upPartTransform.localPosition;
                pressedUpLocalPos = initialUpLocalPos - new Vector3(0f, pressDownDistance, 0f);
            }
        }
#endif

        private void SetupChildColliderForwarders()
        {
            var allColliders = GetComponentsInChildren<Collider2D>(true);
            foreach (var col in allColliders)
            {
                if (col.gameObject != this.gameObject)
                {
                    var forwarder = col.GetComponent<PressurePlateColliderForwarder>();
                    if (forwarder == null)
                    {
                        forwarder = col.gameObject.AddComponent<PressurePlateColliderForwarder>();
                    }

                    bool isButton = (upPartTransform != null && (col.transform == upPartTransform || col.transform.IsChildOf(upPartTransform)));
                    forwarder.Initialize(this, isButton);
                }
            }
        }

        #region Collision & Trigger Handlers
        private void OnCollisionEnter2D(Collision2D collision)
        {
            HandleEnter(collision.collider, isButtonPart: true);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            HandleStay(collision.collider, isButtonPart: true);
        }

        private void OnCollisionExit2D(Collision2D collision)
        {
            HandleExit(collision.collider, isButtonPart: true);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            HandleEnter(other, isButtonPart: true);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            HandleStay(other, isButtonPart: true);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            HandleExit(other, isButtonPart: true);
        }

        public void ForwardCollisionEnter(Collider2D col, bool isButtonPart) => HandleEnter(col, isButtonPart);
        public void ForwardCollisionStay(Collider2D col, bool isButtonPart) => HandleStay(col, isButtonPart);
        public void ForwardCollisionExit(Collider2D col, bool isButtonPart) => HandleExit(col, isButtonPart);
        public void ForwardTriggerEnter(Collider2D col, bool isButtonPart) => HandleEnter(col, isButtonPart);
        public void ForwardTriggerStay(Collider2D col, bool isButtonPart) => HandleStay(col, isButtonPart);
        public void ForwardTriggerExit(Collider2D col, bool isButtonPart) => HandleExit(col, isButtonPart);

        private void HandleEnter(Collider2D col, bool isButtonPart)
        {
            if (col == null || col.isTrigger) return;

            if (IsValidOccupant(col))
            {
                currentOccupants.Add(col);

                if (IsTouchingButton(col, isButtonPart))
                {
                    TriggerPress();
                }
            }
        }

        private void HandleStay(Collider2D col, bool isButtonPart)
        {
            if (col == null || col.isTrigger) return;

            if (!isPressed && IsValidOccupant(col))
            {
                currentOccupants.Add(col);

                if (IsTouchingButton(col, isButtonPart))
                {
                    TriggerPress();
                }
            }
        }

        private void HandleExit(Collider2D col, bool isButtonPart)
        {
            if (col == null) return;

            if (currentOccupants.Contains(col))
            {
                currentOccupants.Remove(col);
            }

            if (!stayPressedPermanently && currentOccupants.Count == 0 && isPressed)
            {
                // بازگرداندن وضعیت برخورد با بدنه Plate
                Transform root = col.transform.root;
                if (plateCollider != null && root != null)
                {
                    var rootColliders = root.GetComponentsInChildren<Collider2D>();
                    foreach (var c in rootColliders)
                    {
                        if (c != null && !c.isTrigger)
                        {
                            Physics2D.IgnoreCollision(plateCollider, c, false);
                        }
                    }
                }

                ReleasePress();
            }
        }

        /// <summary>
        /// بررسی اینکه آیا آبجکت واقعاً روی سطح دکمه Up قرار گرفته است
        /// </summary>
        private bool IsTouchingButton(Collider2D col, bool reportedFromButton)
        {
            if (reportedFromButton) return true;
            if (upPartTransform == null) return true;

            if (upCollider == null) upCollider = upPartTransform.GetComponent<Collider2D>();
            if (upCollider != null)
            {
                Bounds upBounds = upCollider.bounds;
                Bounds colBounds = col.bounds;
                // هم‌پوشانی افقی با بخش دکمه
                return (colBounds.max.x >= upBounds.min.x && colBounds.min.x <= upBounds.max.x);
            }

            return true;
        }
        #endregion

        #region Occupant Validation
        /// <summary>
        /// بررسی اعتبار موجود یا کاراکتر قرار گرفته روی صفحه فشاری
        /// </summary>
        public bool IsValidOccupant(Collider2D col)
        {
            if (col == null) return false;

            GameObject rootObj = col.transform.root.gameObject;

            // ۱. فرم روح پلیر (Soul) هرگز نباید دکمه‌های فشاری را فعال کند
            if (col.GetComponentInParent<SoulController>() != null || rootObj.GetComponentInChildren<SoulController>() != null)
            {
                return false;
            }

            // ۲. بررسی HostController (هاست تحت تسخیر پلیر یا بدنه ناک‌داون)
            var host = col.GetComponentInParent<HostController>() ?? rootObj.GetComponentInChildren<HostController>();
            if (host != null)
            {
                // هاست در کنترل بازیکن
                if (allowPossessedHost && (host.IsPossessed || col.CompareTag("Player") || rootObj.CompareTag("Player")))
                {
                    return true;
                }

                // بدنه رها شده یا انمی ناک‌داون
                if (allowKnockedDownBodies && (host.IsKnockedDown || CharacterCollisionManager.IsKnockedDown(rootObj) || host.HasEverBeenPossessed))
                {
                    return true;
                }
            }

            // ۳. بررسی تگ مستقیم پلیر
            if (col.CompareTag("Player") || rootObj.CompareTag("Player"))
            {
                return true;
            }

            // ۴. سیستم سراسری مدیریت ناک‌داون
            if (allowKnockedDownBodies && CharacterCollisionManager.IsKnockedDown(rootObj))
            {
                return true;
            }

            // ۵. هر آبجکت فیزیکی دارای Rigidbody2D
            if (allowAnyPhysicsObject && col.attachedRigidbody != null)
            {
                return true;
            }

            return false;
        }
        #endregion

        #region Activation & Animation
        /// <summary>
        /// اعمال فشرده شدن دکمه و فعال‌سازی آسانسور
        /// </summary>
        public void TriggerPress()
        {
            if (isPressed) return;
            isPressed = true;

            // پخش صدای کلیک مکانیکی
            if (audioSource != null && pressClip != null)
            {
                audioSource.PlayOneShot(pressClip);
            }

            // فعال‌سازی پلتفرم و شروع حرکت پیوسته آن
            if (connectedPlatform != null)
            {
                connectedPlatform.TriggerPlatform(bypassEnemyCondition: true);
            }

            // انیمیشن نرم فرو رفتن دکمه Up و همراه کردن کاراکتر با آن
            if (upPartTransform != null)
            {
                if (animateCoroutine != null) StopCoroutine(animateCoroutine);
                animateCoroutine = StartCoroutine(AnimateButtonPosition(pressedUpLocalPos));
            }
        }

        /// <summary>
        /// بازگشت دکمه به بالا در صورت عدم قفل دائمی
        /// </summary>
        public void ReleasePress()
        {
            isPressed = false;

            if (upPartTransform != null)
            {
                if (animateCoroutine != null) StopCoroutine(animateCoroutine);
                animateCoroutine = StartCoroutine(AnimateButtonPosition(initialUpLocalPos));
            }
        }

        /// <summary>
        /// انیمیشن جابجایی دکمه به همراه انتقال همزمان کاراکترهای روی آن در فیزیک FixedUpdate
        /// </summary>
        private IEnumerator AnimateButtonPosition(Vector3 targetLocalPos)
        {
            Vector3 startLocalPos = upPartTransform.localPosition;
            Vector3 prevWorldPos = upPartTransform.position;
            float elapsed = 0f;
            float duration = Mathf.Max(0.02f, pressDuration);

            while (elapsed < duration)
            {
                yield return new WaitForFixedUpdate();

                elapsed += Time.fixedDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                // انیمیشن نرم با کاهش سرعت در انتها (Sine Ease-Out)
                float smoothT = Mathf.Sin(t * Mathf.PI * 0.5f);
                upPartTransform.localPosition = Vector3.Lerp(startLocalPos, targetLocalPos, smoothT);
                Physics2D.SyncTransforms();

                Vector3 currentWorldPos = upPartTransform.position;
                Vector3 deltaWorld = currentWorldPos - prevWorldPos;
                prevWorldPos = currentWorldPos;

                if (Mathf.Abs(deltaWorld.y) > 0.000001f)
                {
                    MoveRiders(deltaWorld.y);
                }
            }

            upPartTransform.localPosition = targetLocalPos;
            Physics2D.SyncTransforms();

            Vector3 finalDeltaWorld = upPartTransform.position - prevWorldPos;
            if (Mathf.Abs(finalDeltaWorld.y) > 0.000001f)
            {
                MoveRiders(finalDeltaWorld.y);
            }

            animateCoroutine = null;
        }

        /// <summary>
        /// انتقال همزمان کاراکترهای ایستاده بر روی دکمه Up متناسب با مقدار فرورفتن دکمه
        /// </summary>
        private void MoveRiders(float deltaY)
        {
            HashSet<Transform> movedRoots = new HashSet<Transform>();

            // ۱. جابجایی اشغال‌کنندگان ثبت شده در لیست برخورد
            foreach (var occ in currentOccupants)
            {
                if (occ == null) continue;
                Transform root = occ.transform.root;
                if (movedRoots.Contains(root)) continue;

                ApplyDeltaToRider(occ, root, deltaY);
                movedRoots.Add(root);
            }

            // ۲. بررسی محدوده فضایی مستقیم بالای سطح دکمه Up
            if (upCollider == null && upPartTransform != null) upCollider = upPartTransform.GetComponent<Collider2D>();
            if (upCollider != null)
            {
                Bounds b = upCollider.bounds;
                Vector2 checkCenter = new Vector2(b.center.x, b.max.y + 0.15f);
                Vector2 checkSize = new Vector2(b.size.x * 1.15f, 0.45f);
                Collider2D[] hits = Physics2D.OverlapBoxAll(checkCenter, checkSize, 0f);

                foreach (var hit in hits)
                {
                    if (hit == null || hit == upCollider || hit.transform.IsChildOf(transform)) continue;
                    Transform root = hit.transform.root;
                    if (movedRoots.Contains(root)) continue;

                    if (IsValidOccupant(hit))
                    {
                        ApplyDeltaToRider(hit, root, deltaY);
                        movedRoots.Add(root);
                    }
                }
            }
        }

        /// <summary>
        /// اعمال جابجایی Y به کاراکتر
        /// </summary>
        private void ApplyDeltaToRider(Collider2D occupantCol, Transform root, float deltaY)
        {
            // نادیده گرفتن برخورد کاراکتر با کولایدر پایه Plate تا لبه پایه مانع فرورفتن کامل کاراکتر نشود
            if (plateCollider != null && root != null)
            {
                var rootColliders = root.GetComponentsInChildren<Collider2D>();
                foreach (var c in rootColliders)
                {
                    if (c != null && !c.isTrigger)
                    {
                        Physics2D.IgnoreCollision(plateCollider, c, true);
                    }
                }
            }

            Rigidbody2D riderRb = occupantCol != null ? occupantCol.attachedRigidbody : null;
            if (riderRb == null && root != null)
            {
                riderRb = root.GetComponent<Rigidbody2D>() ?? root.GetComponentInChildren<Rigidbody2D>();
            }

            if (riderRb != null && riderRb.bodyType == RigidbodyType2D.Dynamic)
            {
                // اگر کاراکتر در حال پرش مستقیم به بالا با سرعت قابل توجه باشد، به پایین کشیده نشود
                if (deltaY < 0f && riderRb.linearVelocity.y > 0.3f)
                {
                    return;
                }

                riderRb.position += new Vector2(0f, deltaY);
            }
        }
        #endregion

        private void OnDrawGizmosSelected()
        {
            if (upPartTransform != null)
            {
                Gizmos.color = isPressed ? Color.green : Color.yellow;
                Gizmos.DrawWireSphere(upPartTransform.position, 0.1f);
            }

            if (connectedPlatform != null)
            {
                Gizmos.color = new Color(0f, 1f, 0.8f, 0.7f);
                Gizmos.DrawLine(transform.position, connectedPlatform.transform.position);
            }
        }
    }

    /// <summary>
    /// کامپوننت کمکی جهت ارجاع رویدادهای برخورد کولایدرهای فرزند (Up و Plate) به کامپوننت اصلی PressurePlate
    /// </summary>
    public class PressurePlateColliderForwarder : MonoBehaviour
    {
        private PressurePlate masterPlate;
        private bool isButtonPart;

        public void Initialize(PressurePlate plate, bool buttonPart)
        {
            masterPlate = plate;
            isButtonPart = buttonPart;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (masterPlate != null) masterPlate.ForwardCollisionEnter(collision.collider, isButtonPart);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (masterPlate != null) masterPlate.ForwardCollisionStay(collision.collider, isButtonPart);
        }

        private void OnCollisionExit2D(Collision2D collision)
        {
            if (masterPlate != null) masterPlate.ForwardCollisionExit(collision.collider, isButtonPart);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (masterPlate != null) masterPlate.ForwardTriggerEnter(other, isButtonPart);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (masterPlate != null) masterPlate.ForwardTriggerStay(other, isButtonPart);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (masterPlate != null) masterPlate.ForwardTriggerExit(other, isButtonPart);
        }
    }
}

using UnityEngine;

namespace HollowHost.CameraSystem
{
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        public static CameraFollow Instance { get; private set; }

        [Header("Target Tracking")]
        [SerializeField] private Transform target;
        [Tooltip("آفست عمودی دوربین نسبت به پلیر - در اینسپکتور قابل تغییر است")]
        [SerializeField] private float yOffset = 1.2f;
        [Tooltip("آفست سه‌بعدی دوربین نسبت به هدف")]
        [SerializeField] private Vector3 offset = new Vector3(0f, 1.2f, -10f);
        [SerializeField] private float smoothTime = 0.2f;

        public float YOffset
        {
            get => yOffset;
            set
            {
                yOffset = value;
                offset.y = value;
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

        // Screen Shake variables
        private float shakeDuration = 0f;
        private float shakeMagnitude = 0.1f;
        private Vector3 shakeOffset = Vector3.zero;

        public Transform CurrentTarget => target;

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

            // Smooth position follow
            Vector3 desiredPosition = target.position + offset;

            if (useBounds)
            {
                desiredPosition.x = Mathf.Clamp(desiredPosition.x, minBounds.x, maxBounds.x);
                desiredPosition.y = Mathf.Clamp(desiredPosition.y, minBounds.y, maxBounds.y);
            }

            Vector3 smoothedPosition = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);

            // Screen shake computation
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

            // Direct zero-latency parallax background update
            if (HollowHost.Environment.ParallaxBackground.Instance != null)
            {
                HollowHost.Environment.ParallaxBackground.Instance.UpdatePositionFromCamera(smoothedPosition);
            }

            // Clean, rock-solid orthographic zoom handling
            if (cam != null && cam.orthographic)
            {
                if (Mathf.Abs(cam.orthographicSize - targetOrthoSize) > 0.005f)
                {
                    cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetOrthoSize, Time.unscaledDeltaTime * zoomSpeed);
                }
            }
        }

        public void SetTarget(Transform newTarget, bool snapImmediately = false)
        {
            target = newTarget;
            if (snapImmediately && target != null)
            {
                Vector3 snapPos = target.position + offset;
                snapPos.z = offset.z;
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
        }
    }
}

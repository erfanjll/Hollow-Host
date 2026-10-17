using System.Collections;
using UnityEngine;

namespace HollowHost.Environment
{
    /// <summary>
    /// سیستم اتمسفر ذرات معلق و غبار سرخ بسیار ریز روی بک‌گراند (Ambient Red Dust Motes / Speckles).
    /// ویژگی‌ها:
    /// - رندر در لایه پشت تمام عناصر گیم‌پلی (سکوها، موانع، کاراکتر، دشمنان) و درست روی تصویر پس‌زمینه (SortingOrder = -20).
    /// - همراهی پیوسته با دوربین و پوشش کامل زاویه دید (Viewport) به شکل پویا.
    /// - ذرات فوق‌العاده ریز (Micro-speckles) با رنگ سرخ ملایم و محو.
    /// - استفاده از Unscaled Time تا در حالت روح (توقف زمان / TimeScale = 0) پارتیکل‌ها متوقف نشوند و شناوری پیوسته داشته باشند.
    /// - پخش کامل و یکنواخت در سراسر کادر دید دوربین در بدو شروع بازی (بدون تجمع اولیه در مرکز).
    /// </summary>
    [DisallowMultipleComponent]
    public class BackgroundDustAtmosphere : MonoBehaviour
    {
        public static BackgroundDustAtmosphere Instance { get; private set; }

        [Header("لایه رندر و اولویت چینش (Layering & Sorting)")]
        [Tooltip("ترتیب رندر در لایه اسپریت. برای قرارگیری در پشت همه چیز و روی بک‌گراند، مقادیر منفی مانند -20 استفاده می‌شود")]
        [SerializeField] private int sortingOrder = -20;

        [Tooltip("نام لایه رندر (پیش‌فرض Default)")]
        [SerializeField] private string sortingLayerName = "Default";

        [Header("طیف رنگ ذرات ریز غبار سرخ محو (Faint Red Ambient Motes)")]
        [Tooltip("رنگ اصلی ذرات غبار سرخ مات و محو")]
        [SerializeField] private Color primaryDustColor = new Color(0.92f, 0.20f, 0.24f, 0.22f);

        [Tooltip("رنگ ثانویه ذرات غبار شرابی محو")]
        [SerializeField] private Color secondaryDustColor = new Color(0.85f, 0.12f, 0.18f, 0.15f);

        [Tooltip("آیا ترکیب رنگی ذرات فعال باشد؟")]
        [SerializeField] private bool includeColorVariation = true;

        [Tooltip("رنگ جانبی ذرات یاقوتی بسیار ملایم")]
        [SerializeField] private Color ambientWarmColor = new Color(0.96f, 0.28f, 0.32f, 0.20f);

        [Header("تراکم و اندازه ذرات (Density & Dimensions)")]
        [Tooltip("تعداد ذرات تولید شده در هر ثانیه")]
        [SerializeField] private float emissionRate = 12f;

        [Tooltip("حداکثر ذرات زنده در کل صحنه به طور هم‌زمان")]
        [SerializeField] private int maxParticles = 80;

        [Tooltip("حداقل اندازه ذرات گرد و غبار (بسیار ریز - دون دون های سرخ)")]
        [SerializeField] private float minParticleSize = 0.025f;

        [Tooltip("حداکثر اندازه ذرات غبار معلق")]
        [SerializeField] private float maxParticleSize = 0.055f;

        [Tooltip("طول عمر ذرات به ثانیه")]
        [SerializeField] private Vector2 particleLifetime = new Vector2(5.5f, 9.5f);

        [Header("حرکت آرام و شناوری معلق (Gentle Drift & Turbulence)")]
        [Tooltip("سرعت رانش و شناوری عمودی ذرات")]
        [SerializeField] private float driftSpeedY = 0.12f;

        [Tooltip("سرعت رانش و وزش افقی ذرات")]
        [SerializeField] private float driftSpeedX = 0.08f;

        [Tooltip("فعال‌سازی ماژول آشفتگی و امواج نرم نویز در مسیر حرکت")]
        [SerializeField] private bool enableTurbulence = true;

        [Tooltip("شدت آشفتگی نویز")]
        [SerializeField] private float turbulenceStrength = 0.12f;

        [Tooltip("فرکانس نویز")]
        [SerializeField] private float turbulenceFrequency = 0.18f;

        private ParticleSystem ps;
        private ParticleSystemRenderer psRenderer;
        private Camera targetCamera;
        private Material runtimeMaterial;
        private Texture2D runtimeMoteTex;

        public int SortingOrder
        {
            get => sortingOrder;
            set
            {
                sortingOrder = value;
                if (psRenderer != null) psRenderer.sortingOrder = sortingOrder;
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

            FindTargetCamera();
            if (targetCamera != null)
            {
                Vector3 camPos = targetCamera.transform.position;
                transform.position = new Vector3(camPos.x, camPos.y, camPos.z + 5f);
            }

            InitializeParticleSystem();
        }

        private void Start()
        {
            UpdateEmitterBounds();
        }

        private void LateUpdate()
        {
            if (targetCamera == null)
            {
                FindTargetCamera();
                if (targetCamera == null) return;
            }

            // نگه‌داشتن مرکز امیتور دقیقاً در مرکز کادر دید دوربین
            Vector3 camPos = targetCamera.transform.position;
            transform.position = new Vector3(camPos.x, camPos.y, camPos.z + 5f);

            UpdateEmitterBounds();
        }

        private void FindTargetCamera()
        {
            targetCamera = GetComponentInParent<Camera>();
            if (targetCamera == null && Camera.main != null)
            {
                targetCamera = Camera.main;
            }
        }

        private void UpdateEmitterBounds()
        {
            if (ps == null || targetCamera == null) return;

            float ortho = targetCamera.orthographic ? targetCamera.orthographicSize : 5f;
            float aspect = targetCamera.aspect > 0.01f ? targetCamera.aspect : (16f / 9f);

            // کادر امیتور کمی بزرگتر از دید دوربین تنظیم می‌شود (1.35x) تا در حین حرکت کادر خالی نماند
            float height = ortho * 2f * 1.35f;
            float width = height * aspect;

            var shape = ps.shape;
            shape.scale = new Vector3(width, height, 2f);
        }

        private void InitializeParticleSystem()
        {
            ps = GetComponent<ParticleSystem>();
            if (ps == null)
            {
                ps = gameObject.AddComponent<ParticleSystem>();
            }

            psRenderer = GetComponent<ParticleSystemRenderer>();
            if (psRenderer == null)
            {
                psRenderer = gameObject.AddComponent<ParticleSystemRenderer>();
            }

            // ۱. تولید بافت نقطه/دون‌دون ریز بسیار لطیف (Micro-dot Mote Texture)
            runtimeMoteTex = GenerateDustMoteTexture(16);
            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit");
            runtimeMaterial = new Material(shader);
            runtimeMaterial.mainTexture = runtimeMoteTex;

            // ۲. تنظیمات لایه رندرینگ - دقیقاً بین پس‌زمینه (-50) و سکوها (0)
            psRenderer.material = runtimeMaterial;
            psRenderer.sortingLayerName = sortingLayerName;
            psRenderer.sortingOrder = sortingOrder;
            psRenderer.renderMode = ParticleSystemRenderMode.Billboard;

            // ۳. پیکربندی ماژول اصلی (Main Module)
            var main = ps.main;
            main.playOnAwake = true;
            main.prewarm = true; // پر کردن آنی کل تصویر بدون مکث اولیه
            main.loop = true;
            main.useUnscaledTime = true; // عدم توقف در حالت روح (حتی با Time.timeScale = 0 ذرات به شکل زنده در حرکتند)
            main.simulationSpace = ParticleSystemSimulationSpace.World; // شناوری در فضا برای حس عمق پارالاکس
            main.startLifetime = new ParticleSystem.MinMaxCurve(particleLifetime.x, particleLifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startSize = new ParticleSystem.MinMaxCurve(minParticleSize, maxParticleSize);
            main.maxParticles = maxParticles;

            // شیب رنگ‌های سرخ بسیار مات و محو
            main.startColor = new ParticleSystem.MinMaxGradient(
                primaryDustColor,
                includeColorVariation ? ambientWarmColor : secondaryDustColor
            );

            // ۴. پیکربندی انتشار (Emission Module)
            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = emissionRate;

            // ۵. پیکربندی شکل جعبه‌ای امیتور در سراسر صفحه (Shape Module)
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.boxThickness = new Vector3(1f, 1f, 1f); // توزیع در کل حجم مکعب دید
            UpdateEmitterBounds();

            // ۶. سرعت و شناوری بر حسب زمان (Velocity Over Lifetime)
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-driftSpeedX, driftSpeedX);
            vel.y = new ParticleSystem.MinMaxCurve(0.02f, driftSpeedY);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            // ۷. محو شدگی نرم و بسیار شفاف (Color Over Lifetime)
            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(Color.white, 0.0f),
                    new GradientColorKey(Color.white, 1.0f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(0.0f, 0.0f),
                    new GradientAlphaKey(0.70f, 0.20f),
                    new GradientAlphaKey(0.70f, 0.75f),
                    new GradientAlphaKey(0.0f, 1.0f)
                }
            );
            colLife.color = grad;

            // ۸. تغییر ابعاد طبیعی با گذر زمان (Size Over Lifetime)
            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve();
            sizeCurve.AddKey(0f, 0.40f);
            sizeCurve.AddKey(0.25f, 1.0f);
            sizeCurve.AddKey(0.75f, 1.0f);
            sizeCurve.AddKey(1f, 0.35f);
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            // ۹. امواج آشفتگی و نویز آرام (Noise Module)
            if (enableTurbulence)
            {
                var noise = ps.noise;
                noise.enabled = true;
                noise.quality = ParticleSystemNoiseQuality.Low;
                noise.strength = turbulenceStrength;
                noise.frequency = turbulenceFrequency;
                noise.scrollSpeed = 0.15f;
                noise.damping = true;
            }

            // ۱۰. شبیه‌سازی آنی چند ثانیه از قبل تا در بدو شروع بازی، ذرات به طور کامل و یکنواخت در تمام کادر پخش شده باشند
            ps.Play();
            ps.Simulate(7f, true, true, true);
            ps.Play();
        }

        private Texture2D GenerateDustMoteTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            float radius = size * 0.44f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center);
                    float norm = Mathf.Clamp01(dist / radius);
                    float alpha = Mathf.SmoothStep(1f, 0f, norm);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }

        private void OnDestroy()
        {
            if (runtimeMoteTex != null)
            {
                Destroy(runtimeMoteTex);
            }
            if (runtimeMaterial != null)
            {
                Destroy(runtimeMaterial);
            }
        }

        /// <summary>
        /// تضمین اجرای خودکار در صورت لود شدن هر صحنه با Main Camera
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoEnsureAtmosphere()
        {
            if (Camera.main != null && Camera.main.GetComponentInChildren<BackgroundDustAtmosphere>() == null)
            {
                GameObject dustObj = new GameObject("BackgroundDustAtmosphere");
                dustObj.transform.SetParent(Camera.main.transform, false);
                dustObj.AddComponent<BackgroundDustAtmosphere>();
            }
        }
    }
}

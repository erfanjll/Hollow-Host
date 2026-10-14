using UnityEngine;
using UnityEngine.UI;

namespace HollowHost.CameraSystem
{
    /// <summary>
    /// اتمسفر اثیری و اضطراب حالت روح (Astral Atmosphere).
    /// شامل محو شدگی و تیرگی نرم لبه‌های تصویر (Peripheral Blur & Vignette)،
    /// تنفس و تپش اضطراب‌آلود اثیری (Anxiety Pulse) و زوم عمیق‌تر دوربین روی روح.
    /// کاملاً قابل تنظیم در اینسپکتور.
    /// </summary>
    public class AstralAtmosphere : MonoBehaviour
    {
        public static AstralAtmosphere Instance { get; private set; }

        [Header("تنظیمات شدت محو شدگی و تیرگی (Vignette & Blur Fade)")]
        [Tooltip("میزان شدت تیرگی و تاری لبه‌های صفحه در حالت روح")]
        [Range(0.1f, 0.8f)]
        [SerializeField] private float baseVignetteAlpha = 0.42f;

        [Tooltip("رنگ اثیری هاله تاری لبه‌های تصویر (طیف شبانه/اثیری)")]
        [SerializeField] private Color etherealTint = new Color(0.02f, 0.04f, 0.09f, 1.0f);

        [Header("تنظیمات حس اضطراب و تپش (Anxiety Heartbeat Pulse)")]
        [Tooltip("فعال یا غیرفعال بودن تپش ضربان‌دار اضطراب در لبه‌ها")]
        [SerializeField] private bool enableAnxietyPulse = true;

        [Tooltip("دامنه‌ی نوسان تپش اضطراب")]
        [Range(0.01f, 0.15f)]
        [SerializeField] private float pulseAmount = 0.06f;

        [Tooltip("سرعت نوسان تپش اضطراب")]
        [Range(0.5f, 4.0f)]
        [SerializeField] private float pulseSpeed = 1.6f;

        [Header("زمان‌بندی محو شدن (Fade Timers)")]
        [Tooltip("مدت زمان ظاهر شدن افکت هنگام خروج روح")]
        [SerializeField] private float fadeInDuration = 0.65f;

        [Tooltip("مدت زمان محو شدن افکت هنگام ورود به هاست")]
        [SerializeField] private float fadeOutDuration = 0.75f;

        private Canvas atmosphereCanvas;
        private Image vignetteImage;
        private Texture2D radialVignetteTexture;
        private bool isAstralActive = false;
        private float currentMasterAlpha = 0f;

        public bool IsAstralActive => isAstralActive;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            CreateVignetteOverlay();
        }

        private void CreateVignetteOverlay()
        {
            // Create dedicated screen-space overlay canvas
            GameObject canvasObj = new GameObject("AstralAtmosphereCanvas");
            canvasObj.transform.SetParent(transform);
            atmosphereCanvas = canvasObj.AddComponent<Canvas>();
            atmosphereCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            atmosphereCanvas.sortingOrder = 999; // Above scene, below debug UI

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            // Create Fullscreen Vignette Image
            GameObject imgObj = new GameObject("VignetteOverlay");
            imgObj.transform.SetParent(canvasObj.transform, false);
            vignetteImage = imgObj.AddComponent<Image>();

            RectTransform rt = vignetteImage.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;

            // Generate high-resolution procedural smooth radial vignette texture
            radialVignetteTexture = GenerateRadialVignetteTexture(256, 256);
            Sprite vignetteSprite = Sprite.Create(
                radialVignetteTexture,
                new Rect(0, 0, radialVignetteTexture.width, radialVignetteTexture.height),
                new Vector2(0.5f, 0.5f)
            );

            vignetteImage.sprite = vignetteSprite;
            vignetteImage.color = Color.clear;
            vignetteImage.raycastTarget = false;
        }

        private Texture2D GenerateRadialVignetteTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] colors = new Color[width * height];
            Vector2 center = new Vector2(0.5f, 0.5f);

            for (int y = 0; y < height; y++)
            {
                float ny = (float)y / (height - 1);
                for (int x = 0; x < width; x++)
                {
                    float nx = (float)x / (width - 1);
                    float dist = Vector2.Distance(new Vector2(nx, ny), center) * 1.4142f; // 0 at center, ~1 at corners

                    // Center clear, smooth cubic falloff towards borders
                    float alpha = 0f;
                    if (dist > 0.32f)
                    {
                        float t = Mathf.Clamp01((dist - 0.32f) / 0.68f);
                        alpha = t * t * (3f - 2f * t); // Smoothstep curve
                    }

                    colors[y * width + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(colors);
            tex.Apply();
            return tex;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (isAstralActive)
            {
                currentMasterAlpha = Mathf.MoveTowards(currentMasterAlpha, 1f, dt / Mathf.Max(0.1f, fadeInDuration));
            }
            else
            {
                currentMasterAlpha = Mathf.MoveTowards(currentMasterAlpha, 0f, dt / Mathf.Max(0.1f, fadeOutDuration));
            }

            if (vignetteImage != null)
            {
                if (currentMasterAlpha > 0.001f)
                {
                    float pulse = 0f;
                    if (enableAnxietyPulse)
                    {
                        // Slow, uneasy heartbeat sine
                        pulse = Mathf.Sin(Time.unscaledTime * pulseSpeed) * pulseAmount;
                    }

                    float finalAlpha = Mathf.Clamp01((baseVignetteAlpha + pulse) * currentMasterAlpha);
                    vignetteImage.color = new Color(etherealTint.r, etherealTint.g, etherealTint.b, finalAlpha);
                }
                else
                {
                    vignetteImage.color = Color.clear;
                }
            }
        }

        /// <summary>
        /// فعال یا غیرفعال کردن اتمسفر حالت روح به همراه انیمیشن نرم محو شدگی
        /// </summary>
        public void SetAstralActive(bool active)
        {
            isAstralActive = active;
        }

        private void OnDestroy()
        {
            if (radialVignetteTexture != null)
            {
                Destroy(radialVignetteTexture);
            }
        }
    }
}

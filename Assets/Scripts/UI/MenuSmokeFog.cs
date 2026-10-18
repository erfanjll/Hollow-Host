using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HollowHost.UI
{
    /// <summary>
    /// سیستم پیشرفته دود و مه اتمسفریک منوی بازی؛ توده‌های نرم مه از پایین صفحه به بالا صعود کرده،
    /// به آرامی پیچ و تاب خورده و گسترش می‌یابند و سپس در میانه تصویر محو (Fade) می‌شوند.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class MenuSmokeFog : MonoBehaviour
    {
        [Header("اسپرایت‌های دود و مه (Smoke & Fog Textures)")]
        [Header("اسپرایت‌های مه ارگانیک (Mist Textures)")]
        [Tooltip("اسپرایت‌های توده‌های مه ارگانیک (در صورت خالی بودن خودکار از پروژه لود می‌شوند)")]
        [SerializeField] private Sprite[] smokeSprites;

        [Header("تعداد و ابعاد توده‌های مه (پخش و نرم)")]
        [Range(4, 25)]
        [SerializeField] private int smokeCount = 12;

        [Tooltip("حداقل اندازه اولیه توده مه در پایین صفحه")]
        [SerializeField] private float minStartSize = 380f;

        [Tooltip("حداکثر اندازه اولیه توده مه در پایین صفحه")]
        [SerializeField] private float maxStartSize = 600f;

        [Tooltip("میزان پخش و بزرگ‌تر شدن مه هنگام صعود")]
        [Range(1.1f, 2.0f)]
        [SerializeField] private float expansionFactor = 1.45f;

        [Header("سرعت و صعود نرم و ملایم")]
        [SerializeField] private float minSpeedY = 12f;
        [SerializeField] private float maxSpeedY = 28f;
        [SerializeField] private float minRotSpeed = -5f;
        [SerializeField] private float maxRotSpeed = 5f;

        [Tooltip("دامنه پیچ و تاب افقی مه")]
        [SerializeField] private float swayAmount = 30f;

        [Tooltip("سرعت نوسان افقی مه")]
        [SerializeField] private float swaySpeed = 0.5f;

        [Header("ارتفاع و محو شدن (Fade)")]
        [Tooltip("حداکثر ارتفاعی که مه تا آنجا صعود کرده و محو می‌شود (نسبت به مرکز صفحه)")]
        [SerializeField] private float maxRiseOffsetY = 60f;

        [Header("رنگ‌بندی طوسی آبی ملایم (بدون قرمز)")]
        [Tooltip("حداکثر شفافیت مه (بسیار ملایم و فید برای زیبایی پس‌زمینه)")]
        [Range(0.04f, 0.35f)]
        [SerializeField] private float maxOpacity = 0.12f;

        [Tooltip("رنگ اصلی مه: طوسی آبی مه‌آلود دارک‌فانتزی")]
        [SerializeField] private Color primaryMistColor = new Color(0.60f, 0.70f, 0.82f, 1f);

        [Tooltip("رنگ دوم مه: طوسی نقره‌ای اثیری")]
        [SerializeField] private Color secondaryMistColor = new Color(0.72f, 0.78f, 0.86f, 1f);

        [Header("نوار مه ملایم کف (Ground Mist Strip)")]
        [SerializeField] private bool enableGroundFogStrip = true;
        [SerializeField] private float groundFogHeight = 140f;
        [Range(0.02f, 0.25f)]
        [SerializeField] private float groundFogAlpha = 0.08f;

        private class SmokePuffData
        {
            public RectTransform rect;
            public Image image;
            public float startX;
            public float currentX;
            public float currentY;
            public float startY;
            public float targetTopY;
            public float totalDistance;
            public float speedY;
            public float rotationSpeed;
            public float swayOffset;
            public float startSize;
            public float targetSize;
            public float maxAlpha;
            public Color baseColor;
            public float progress; // 0 (پایین) تا 1 (بالا)
        }

        private SmokePuffData[] activePuffs;
        private Image groundFogImage;
        private RectTransform canvasRect;
        private static Sprite cachedFallbackSmoke;

        private void Awake()
        {
            // جلوگیری از نمایش مربع سفید روی خود آبجکت سرگروه
            Image rootImage = GetComponent<Image>();
            if (rootImage != null)
            {
                rootImage.enabled = false;
            }

            // فیکس در مرکز Canvas
            RectTransform myRt = GetComponent<RectTransform>();
            if (myRt != null)
            {
                myRt.anchorMin = new Vector2(0.5f, 0.5f);
                myRt.anchorMax = new Vector2(0.5f, 0.5f);
                myRt.anchoredPosition = Vector2.zero;
            }

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                canvasRect = canvas.GetComponent<RectTransform>();

                // جداسازی رندر مه در Sub-Canvas اختصاصی جهت حفظ عملکرد و عدم Rebuild کل Canvas منو
                if (GetComponent<Canvas>() == null)
                {
                    Canvas subCanvas = gameObject.AddComponent<Canvas>();
                    subCanvas.overrideSorting = false;
                }
            }

            AutoLoadSpritesIfEmpty();
        }

        private void AutoLoadSpritesIfEmpty()
        {
            if (smokeSprites == null || smokeSprites.Length == 0)
            {
                var s1 = Resources.Load<Sprite>("Sprites/Menu/Elements/Smoke_Puff_1");
                var s2 = Resources.Load<Sprite>("Sprites/Menu/Elements/Smoke_Puff_2");
                var s3 = Resources.Load<Sprite>("Sprites/Menu/Elements/Smoke_Puff_3");
                var list = new List<Sprite>();
                if (s1 != null) list.Add(s1);
                if (s2 != null) list.Add(s2);
                if (s3 != null) list.Add(s3);
                if (list.Count > 0) smokeSprites = list.ToArray();
            }

            #if UNITY_EDITOR
            if (smokeSprites == null || smokeSprites.Length == 0)
            {
                var s1 = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Menu/Elements/Smoke_Puff_1.png");
                var s2 = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Menu/Elements/Smoke_Puff_2.png");
                var s3 = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Menu/Elements/Smoke_Puff_3.png");
                var list = new List<Sprite>();
                if (s1 != null) list.Add(s1);
                if (s2 != null) list.Add(s2);
                if (s3 != null) list.Add(s3);
                if (list.Count > 0) smokeSprites = list.ToArray();
            }
            #endif

            // فال‌بک تضمینی: اگر هیچ اسپرایتی در پروژه یا اینسپکتور نبود، یک اسپرایت نرم در حافظه ساخته می‌شود
            if (smokeSprites == null || smokeSprites.Length == 0)
            {
                if (cachedFallbackSmoke == null) cachedFallbackSmoke = GenerateProceduralSmokeSprite();
                smokeSprites = new Sprite[] { cachedFallbackSmoke };
            }
        }

        private Sprite GenerateProceduralSmokeSprite()
        {
            int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            float maxR = size * 0.48f;

            Color[] colors = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center);
                    float norm = Mathf.Clamp01(dist / maxR);
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - norm), 2.5f);
                    colors[y * size + x] = new Color(0.9f, 0.9f, 0.95f, alpha);
                }
            }
            tex.SetPixels(colors);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private void Start()
        {
            SpawnAllSmoke();
            if (enableGroundFogStrip)
            {
                CreateGroundFogBanner();
            }
        }

        private void SpawnAllSmoke()
        {
            ClearAllSmoke();

            Vector2 screenBounds = GetScreenSize();
            float halfHeight = screenBounds.y * 0.5f;
            float halfWidth = screenBounds.x * 0.5f;

            activePuffs = new SmokePuffData[smokeCount];

            for (int i = 0; i < smokeCount; i++)
            {
                activePuffs[i] = CreateSmokePuff(i, halfWidth, halfHeight, true);
            }
        }

        private SmokePuffData CreateSmokePuff(int index, float halfWidth, float halfHeight, bool randomInitialProgress)
        {
            Sprite spriteToUse = (smokeSprites != null && smokeSprites.Length > 0)
                ? smokeSprites[Random.Range(0, smokeSprites.Length)]
                : cachedFallbackSmoke;

            GameObject puffObj = new GameObject($"SmokePuff_{index}", typeof(RectTransform), typeof(Image));
            puffObj.transform.SetParent(transform, false);

            RectTransform rt = puffObj.GetComponent<RectTransform>();
            Image img = puffObj.GetComponent<Image>();
            img.raycastTarget = false;
            img.sprite = spriteToUse;

            float startSize = Random.Range(minStartSize, maxStartSize);
            float targetSize = startSize * expansionFactor;

            // موقعیت افقی (X)
            float spawnX = Random.Range(-halfWidth * 0.92f, halfWidth * 0.92f);

            // رنگ بر اساس موقعیت منو
            // رنگ طوسی آبی دارک فانتزی آرامش‌بخش
            float colorT = Random.Range(0f, 1f);
            Color baseColor = Color.Lerp(primaryMistColor, secondaryMistColor, colorT);

            float spawnY = -halfHeight - Random.Range(40f, 120f);
            float topY = Random.Range(-40f, maxRiseOffsetY);
            float totalDist = topY - spawnY;

            float initProgress = randomInitialProgress ? Random.Range(0f, 0.95f) : 0f;
            float currentY = Mathf.Lerp(spawnY, topY, initProgress);
            float currentScale = Mathf.Lerp(startSize, targetSize, initProgress);

            rt.sizeDelta = new Vector2(currentScale, currentScale);
            rt.anchoredPosition = new Vector2(spawnX, currentY);
            rt.localEulerAngles = new Vector3(0, 0, Random.Range(0f, 360f));

            SmokePuffData puff = new SmokePuffData
            {
                rect = rt,
                image = img,
                startX = spawnX,
                currentX = spawnX,
                startY = spawnY,
                currentY = currentY,
                targetTopY = topY,
                totalDistance = totalDist,
                speedY = Random.Range(minSpeedY, maxSpeedY),
                rotationSpeed = Random.Range(minRotSpeed, maxRotSpeed),
                swayOffset = Random.Range(0f, Mathf.PI * 2f),
                startSize = startSize,
                targetSize = targetSize,
                maxAlpha = Random.Range(maxOpacity * 0.7f, maxOpacity * 1.15f),
                baseColor = baseColor,
                progress = initProgress
            };

            UpdatePuffVisuals(puff, 0f);
            return puff;
        }

        private void CreateGroundFogBanner()
        {
            if (groundFogImage != null) return;

            GameObject bannerObj = new GameObject("GroundFogBanner", typeof(RectTransform), typeof(Image));
            bannerObj.transform.SetParent(transform, false);
            bannerObj.transform.SetAsFirstSibling(); // پشت توده‌های در حال صعود

            RectTransform rt = bannerObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, groundFogHeight);

            groundFogImage = bannerObj.GetComponent<Image>();
            groundFogImage.raycastTarget = false;

            // اسپرایت محو نرم افقی
            if (smokeSprites != null && smokeSprites.Length > 0)
            {
                groundFogImage.sprite = smokeSprites[smokeSprites.Length - 1];
            }
            groundFogImage.color = new Color(primaryMistColor.r, primaryMistColor.g, primaryMistColor.b, groundFogAlpha);
        }

        private void Update()
        {
            if (activePuffs == null) return;

            float dt = Time.unscaledDeltaTime;
            float time = Time.unscaledTime;
            Vector2 screenBounds = GetScreenSize();
            float halfHeight = screenBounds.y * 0.5f;
            float halfWidth = screenBounds.x * 0.5f;

            for (int i = 0; i < activePuffs.Length; i++)
            {
                SmokePuffData puff = activePuffs[i];
                if (puff == null || puff.rect == null) continue;

                // ۱. حرکت رو به بالا
                puff.currentY += puff.speedY * dt;
                puff.progress = Mathf.Clamp01((puff.currentY - puff.startY) / puff.totalDistance);

                // ۲. پیچ و تاب افقی با موج سینوسی نرم
                float sway = Mathf.Sin((time * swaySpeed) + puff.swayOffset) * swayAmount;
                puff.currentX = puff.startX + sway;

                // ۳. چرخش ملایم و بزرگ شدن توده دود هنگام متفرق شدن
                puff.rect.Rotate(0, 0, puff.rotationSpeed * dt);
                float currentSize = Mathf.Lerp(puff.startSize, puff.targetSize, puff.progress);
                puff.rect.sizeDelta = new Vector2(currentSize, currentSize);
                puff.rect.anchoredPosition = new Vector2(puff.currentX, puff.currentY);

                // ۴. محاسبه محو شدن فوق‌العاده نرم (Sinusoidal Bell Curve)
                UpdatePuffVisuals(puff, time);

                // ۵. بازگشت به پایین صفحه پس از محو کامل
                if (puff.currentY >= puff.targetTopY || puff.progress >= 1f)
                {
                    ResetPuffToBottom(puff, halfWidth, halfHeight);
                }
            }

            // موج ملایم نوار مه کف
            if (groundFogImage != null)
            {
                float pulse = 0.85f + (Mathf.Sin(time * 0.4f) * 0.15f);
                Color c = groundFogImage.color;
                c.a = groundFogAlpha * pulse;
                groundFogImage.color = c;
            }
        }

        private void UpdatePuffVisuals(SmokePuffData puff, float time)
        {
            // منحنی نرم زنگوله‌ای: از صفر در پایین شروع شده، در میانه به اوج ملایم خود می‌رسد و در بالا به آرامی ناپدید می‌شود
            float bell = Mathf.Sin(puff.progress * Mathf.PI);
            float smoothAlpha = Mathf.SmoothStep(0f, 1f, bell) * puff.maxAlpha;

            Color c = puff.baseColor;
            c.a = smoothAlpha;
            puff.image.color = c;
        }

        private void ResetPuffToBottom(SmokePuffData puff, float halfWidth, float halfHeight)
        {
            puff.startX = Random.Range(-halfWidth * 0.92f, halfWidth * 0.92f);
            puff.startY = -halfHeight - Random.Range(40f, 120f);
            puff.currentY = puff.startY;
            puff.currentX = puff.startX;
            puff.targetTopY = Random.Range(-40f, maxRiseOffsetY);
            puff.totalDistance = puff.targetTopY - puff.startY;
            puff.progress = 0f;

            // رنگ طوسی آبی دارک فانتزی آرامش‌بخش بدون هیچ ته‌رنگ قرمز
            float colorT = Random.Range(0f, 1f);
            puff.baseColor = Color.Lerp(primaryMistColor, secondaryMistColor, colorT);

            puff.speedY = Random.Range(minSpeedY, maxSpeedY);
            puff.rotationSpeed = Random.Range(minRotSpeed, maxRotSpeed);
            puff.swayOffset = Random.Range(0f, Mathf.PI * 2f);
            puff.rect.sizeDelta = new Vector2(puff.startSize, puff.startSize);
            puff.rect.anchoredPosition = new Vector2(puff.currentX, puff.currentY);
        }

        private Vector2 GetScreenSize()
        {
            if (canvasRect != null)
            {
                return canvasRect.sizeDelta;
            }
            return new Vector2(Screen.width, Screen.height);
        }

        private void ClearAllSmoke()
        {
            foreach (Transform child in transform)
            {
                if (Application.isPlaying)
                {
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
                }
            }
            activePuffs = null;
            groundFogImage = null;
        }

        private void OnDisable()
        {
            ClearAllSmoke();
        }

        private void OnDestroy()
        {
            ClearAllSmoke();
        }
    }
}

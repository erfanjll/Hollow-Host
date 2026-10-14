using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HollowHost.UI
{
    /// <summary>
    /// سیستم ذرات اتمسفریک پیشرفته منو با جرقه‌های آتش قرمز و ارواح آبی هماهنگ با پس‌زمینه
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class MenuAtmosphericDust : MonoBehaviour
    {
        [Header("اسپرایت‌های ذرات قرمز (آتش، خاکستر و جرقه‌های خونی)")]
        [SerializeField] private Sprite[] redSprites;

        [Header("اسپرایت‌های ذرات آبی (ارواح، شکاف‌های جادویی و نور فیروزه‌ای)")]
        [SerializeField] private Sprite[] blueSprites;

        [Header("تعداد ذرات")]
        [Range(10, 60)]
        [SerializeField] private int redParticleCount = 20;

        [Range(10, 60)]
        [SerializeField] private int blueParticleCount = 20;

        [Header("تنظیم رنگ و شفافیت")]
        [SerializeField] private Color redColor = new Color(1f, 0.85f, 0.8f, 0.85f);
        [SerializeField] private Color blueColor = new Color(0.85f, 0.95f, 1f, 0.85f);

        [Header("اندازه ذرات")]
        [SerializeField] private float minSize = 8f;
        [SerializeField] private float maxSize = 24f;

        [Header("سرعت و نوسان")]
        [SerializeField] private float minSpeedY = 20f;
        [SerializeField] private float maxSpeedY = 55f;
        [SerializeField] private float swayAmount = 25f;
        [SerializeField] private float swaySpeed = 1.3f;

        [Header("پراکندگی بر اساس پس‌زمینه (Dual Theme)")]
        [Tooltip("اگر فعال باشد، ذرات آبی بیشتر سمت چپ (شکاف‌های جادویی) و ذرات قرمز بیشتر سمت راست (تخت پادشاهی) ظاهر می‌شوند")]
        [SerializeField] private bool matchBackgroundZones = true;

        private class ParticleData
        {
            public RectTransform rect;
            public Image image;
            public Vector2 position;
            public float speedY;
            public float rotationSpeed;
            public float swayOffset;
            public float lifeProgress;
            public float lifeSpeed;
            public float maxAlpha;
            public bool isBlue;
        }

        private List<ParticleData> activeParticles = new List<ParticleData>();
        private RectTransform canvasRect;

        private void Awake()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                canvasRect = canvas.GetComponent<RectTransform>();

                // جداسازی رندر ذرات معلق در Sub-Canvas اختصاصی برای حذف لگ Canvas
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
            // بارگذاری خودکار اسپرایت‌ها اگر در اینسپکتور خالی باشند
            #if UNITY_EDITOR
            if (redSprites == null || redSprites.Length == 0)
            {
                var r1 = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Elements/Ember_Red.png");
                var r2 = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Elements/Cinder_Red.png");
                var list = new List<Sprite>();
                if (r1 != null) list.Add(r1);
                if (r2 != null) list.Add(r2);
                redSprites = list.ToArray();
            }

            if (blueSprites == null || blueSprites.Length == 0)
            {
                var b1 = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Elements/Ember_Blue.png");
                var b2 = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Elements/Cinder_Blue.png");
                var list = new List<Sprite>();
                if (b1 != null) list.Add(b1);
                if (b2 != null) list.Add(b2);
                blueSprites = list.ToArray();
            }
            #endif
        }

        private void Start()
        {
            SpawnAllParticles();
        }

        private void SpawnAllParticles()
        {
            ClearParticles();

            Vector2 screenBounds = GetScreenSize();

            // ساخت ذرات قرمز
            for (int i = 0; i < redParticleCount; i++)
            {
                CreateSingleParticle(false, i, screenBounds);
            }

            // ساخت ذرات آبی
            for (int i = 0; i < blueParticleCount; i++)
            {
                CreateSingleParticle(true, i, screenBounds);
            }
        }

        private void CreateSingleParticle(bool isBlue, int index, Vector2 screenBounds)
        {
            Sprite spriteToUse = null;
            if (isBlue && blueSprites != null && blueSprites.Length > 0)
            {
                spriteToUse = blueSprites[Random.Range(0, blueSprites.Length)];
            }
            else if (!isBlue && redSprites != null && redSprites.Length > 0)
            {
                spriteToUse = redSprites[Random.Range(0, redSprites.Length)];
            }

            GameObject obj = new GameObject($"Particle_{(isBlue ? "Blue" : "Red")}_{index}", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(transform, false);

            RectTransform rt = obj.GetComponent<RectTransform>();
            Image img = obj.GetComponent<Image>();
            img.raycastTarget = false;

            if (spriteToUse != null)
            {
                img.sprite = spriteToUse;
            }

            float size = Random.Range(minSize, maxSize);
            rt.sizeDelta = new Vector2(size, size);

            float halfW = screenBounds.x * 0.5f;
            float spawnX;

            if (matchBackgroundZones)
            {
                if (isBlue)
                {
                    // ذرات آبی: بیشتر سمت چپ تا کمی بعد از مرکز صفحه
                    spawnX = Random.Range(-halfW, halfW * 0.15f);
                }
                else
                {
                    // ذرات قرمز: بیشتر از مرکز تا سمت راست صفحه
                    spawnX = Random.Range(-halfW * 0.15f, halfW);
                }
            }
            else
            {
                spawnX = Random.Range(-halfW, halfW);
            }

            ParticleData p = new ParticleData
            {
                rect = rt,
                image = img,
                isBlue = isBlue,
                speedY = Random.Range(minSpeedY, maxSpeedY),
                rotationSpeed = Random.Range(-45f, 45f),
                swayOffset = Random.Range(0f, Mathf.PI * 2f),
                lifeProgress = Random.Range(0f, 1f),
                lifeSpeed = Random.Range(0.25f, 0.65f),
                maxAlpha = Random.Range(0.35f, 0.85f),
                position = new Vector2(spawnX, Random.Range(-screenBounds.y * 0.5f, screenBounds.y * 0.5f))
            };

            rt.anchoredPosition = p.position;
            rt.localEulerAngles = new Vector3(0, 0, Random.Range(0f, 360f));
            activeParticles.Add(p);
        }

        private void Update()
        {
            Vector2 screenBounds = GetScreenSize();
            float halfWidth = screenBounds.x * 0.5f;
            float halfHeight = screenBounds.y * 0.5f;
            float dt = Time.unscaledDeltaTime;

            for (int i = 0; i < activeParticles.Count; i++)
            {
                ParticleData p = activeParticles[i];
                if (p.rect == null) continue;

                // حرکت رو به بالا و موج‌دار
                p.position.y += p.speedY * dt;
                float currentSway = Mathf.Sin((Time.unscaledTime * swaySpeed) + p.swayOffset) * swayAmount;
                p.rect.anchoredPosition = new Vector2(p.position.x + currentSway, p.position.y);

                // چرخش ملایم ذره در هوا
                p.rect.Rotate(0, 0, p.rotationSpeed * dt);

                // درخشش و محو شدن نرم (Fade)
                p.lifeProgress += p.lifeSpeed * dt;
                float pulse = Mathf.Sin(p.lifeProgress * Mathf.PI);
                float alpha = Mathf.Clamp01(pulse * p.maxAlpha);

                Color baseColor = p.isBlue ? blueColor : redColor;
                baseColor.a = alpha;
                p.image.color = baseColor;

                // خروج از بالای کادر و بازگشت از پایین
                if (p.position.y > halfHeight + 35f)
                {
                    p.position.y = -halfHeight - Random.Range(10f, 50f);
                    if (matchBackgroundZones)
                    {
                        p.position.x = p.isBlue 
                            ? Random.Range(-halfWidth, halfWidth * 0.15f) 
                            : Random.Range(-halfWidth * 0.15f, halfWidth);
                    }
                    else
                    {
                        p.position.x = Random.Range(-halfWidth, halfWidth);
                    }
                    p.lifeProgress = 0f;
                }
            }
        }

        private Vector2 GetScreenSize()
        {
            if (canvasRect != null)
            {
                return canvasRect.sizeDelta;
            }
            return new Vector2(Screen.width, Screen.height);
        }

        private void ClearParticles()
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
            activeParticles.Clear();
        }

        private void OnDisable()
        {
            ClearParticles();
        }

        private void OnDestroy()
        {
            ClearParticles();
        }
    }
}

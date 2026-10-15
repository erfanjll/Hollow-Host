using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace HollowHost.UI
{
    /// <summary>
    /// انیماتور فوق‌العاده سبک، روان و بهینه‌سازی شده برای آتش و جلوه‌های منو (بدون لگ و افت فریم)
    /// </summary>
    public class UISpriteSheetAnimator : MonoBehaviour
    {
        [Header("فریم‌های انیمیشن")]
        [Tooltip("فریم‌های اسپرایت آتش")]
        [SerializeField] private List<Sprite> frames = new List<Sprite>();

        [Header("سرعت پخش (FPS)")]
        [Range(10f, 60f)]
        [Tooltip("سرعت پخش انیمیشن. برای آتش نرم و روان، عدد 20 تا 24 توصیه می‌شود")]
        [SerializeField] private float frameRate = 22f;

        [Tooltip("آیا انیمیشن بی‌نهایت تکرار شود؟")]
        [SerializeField] private bool loop = true;

        [Tooltip("آیا از فریم اول شروع شود؟")]
        [SerializeField] private bool startFromFirstFrame = true;

        [Header("بهینه‌سازی پیشرفته رندر (Sub-Canvas)")]
        [Tooltip("جداسازی رندر آتش از کل صفحه جهت حذف ۱۰۰ درصدی لگ Canvas")]
        [SerializeField] private bool isolateCanvasRebuild = true;

        private Image uiImage;
        private SpriteRenderer spriteRenderer;
        private int currentFrameIndex = 0;
        private float frameTimer = 0f;
        private bool isPlaying = false;

        private void Awake()
        {
            uiImage = GetComponent<Image>();
            spriteRenderer = GetComponent<SpriteRenderer>();

            // جداسازی رندر این آبجکت از Canvas اصلی برای از بین بردن کامل افت فریم در یونیتی
            if (isolateCanvasRebuild && uiImage != null)
            {
                Canvas parentCanvas = GetComponentInParent<Canvas>();
                if (parentCanvas != null && GetComponent<Canvas>() == null)
                {
                    // افزودن Sub-Canvas مانع از Rebuild شدن بک‌گراند و بقیه المان‌ها می‌شود
                    Canvas subCanvas = gameObject.AddComponent<Canvas>();
                    subCanvas.overrideSorting = false;
                }
            }

            // مرتب‌سازی عددی فریم‌ها و پاکسازی موارد خالی
            CleanAndSortFrames();
        }

        private void OnEnable()
        {
            Play();
        }

        private void OnDisable()
        {
            Stop();
        }

        /// <summary>
        /// مرتب‌سازی و پاک‌سازی خودکار فریم‌های خالی
        /// </summary>
        [ContextMenu("مرتب‌سازی عددی فریم‌ها")]
        public void CleanAndSortFrames()
        {
            if (frames == null || frames.Count == 0) return;

            // حذف فریم‌های null یا خراب
            frames.RemoveAll(item => item == null);

            frames.Sort((a, b) =>
            {
                int numA = ExtractTrailingNumber(a.name);
                int numB = ExtractTrailingNumber(b.name);
                return numA.CompareTo(numB);
            });
        }

        private int ExtractTrailingNumber(string name)
        {
            Match match = Regex.Match(name, @"\d+$");
            if (match.Success && int.TryParse(match.Value, out int result))
            {
                return result;
            }
            return 0;
        }

        public void Play()
        {
            if (frames == null || frames.Count == 0) return;

            if (startFromFirstFrame)
            {
                currentFrameIndex = 0;
            }

            frameTimer = 0f;
            isPlaying = true;
            SetCurrentSprite(frames[currentFrameIndex]);
        }

        public void Stop()
        {
            isPlaying = false;
            frameTimer = 0f;
        }

        /// <summary>
        /// سیستم پخش با زمان‌بندی دقیق در Update بدون کوچک‌ترین Garbage Collection یا لکنت
        /// </summary>
        private void Update()
        {
            if (!isPlaying || frames == null || frames.Count <= 1) return;

            float interval = 1f / Mathf.Max(frameRate, 1f);
            frameTimer += Time.unscaledDeltaTime;

            if (frameTimer >= interval)
            {
                // محاسبه دقیق تعداد فریم‌های جهش یافته برای جلوگیری از افت سرعت
                int framesToAdvance = (int)(frameTimer / interval);
                frameTimer %= interval;

                currentFrameIndex += framesToAdvance;

                if (currentFrameIndex >= frames.Count)
                {
                    if (loop)
                    {
                        currentFrameIndex %= frames.Count;
                    }
                    else
                    {
                        currentFrameIndex = frames.Count - 1;
                        isPlaying = false;
                    }
                }

                SetCurrentSprite(frames[currentFrameIndex]);
            }
        }

        private void SetCurrentSprite(Sprite sprite)
        {
            if (sprite == null) return;

            if (uiImage != null)
            {
                uiImage.sprite = sprite;
            }
            else if (spriteRenderer != null)
            {
                spriteRenderer.sprite = sprite;
            }
        }

        public void SetFrameRate(float newRate)
        {
            frameRate = Mathf.Max(newRate, 1f);
        }
    }
}

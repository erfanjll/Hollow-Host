using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace HollowHost.UI
{
    /// <summary>
    /// انیماتور دقیق و اصلاح‌شده اسپرایت‌شیت با قابلیت مرتب‌سازی خودکار ترتیبی (Numeric Sorting)
    /// </summary>
    public class UISpriteSheetAnimator : MonoBehaviour
    {
        [Header("فریم‌های انیمیشن")]
        [Tooltip("فریم‌های اسپرایت آتش را اینجا بریزید (اسکریپت خودش ترتیب عددی آن‌ها را اصلاح می‌کند)")]
        [SerializeField] private List<Sprite> frames = new List<Sprite>();

        [Header("تنظیمات پخش")]
        [Tooltip("سرعت پخش فریم بر ثانیه (برای آتش 14 الی 20 عالی است)")]
        [SerializeField] private float frameRate = 18f;

        [Tooltip("آیا انیمیشن بی‌نهایت تکرار شود؟")]
        [SerializeField] private bool loop = true;

        [Tooltip("آیا از فریم اول شروع شود؟ (خاموش کردن حالت تصادفی برای تست دقیق روان بودن)")]
        [SerializeField] private bool startFromFirstFrame = true;

        [Header("افکت لرزش (Flicker)")]
        [Tooltip("تغییرات نوری/اندازه شعله (برای تست روان بودن انیمیشن فعلاً خاموش باشد)")]
        [SerializeField] private bool enableFlicker = false;
        [SerializeField] private float flickerIntensity = 0.03f;

        private Image uiImage;
        private SpriteRenderer spriteRenderer;
        private Coroutine animCoroutine;
        private int currentFrameIndex = 0;
        private Vector3 initialScale;

        private void Awake()
        {
            uiImage = GetComponent<Image>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            initialScale = transform.localScale;

            // مرتب‌سازی عددی فریم‌ها تا باگ الفبایی یونیتی (1, 10, 11, ... 2) کاملاً رفع شود
            SortFramesNumerically();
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
        /// مرتب‌سازی فریم‌ها بر اساس عدد انتهای نام آن‌ها
        /// </summary>
        [ContextMenu("مرتب‌سازی عددی فریم‌ها (Fix Number Order)")]
        public void SortFramesNumerically()
        {
            if (frames == null || frames.Count <= 1) return;

            // حذف فریم‌های خالی احتمالی
            frames.RemoveAll(item => item == null);

            frames.Sort((a, b) =>
            {
                int numA = ExtractTrailingNumber(a.name);
                int numB = ExtractTrailingNumber(b.name);
                return numA.CompareTo(numB);
            });

            // چاپ ترتیب در کنسول برای اطمینان کاربر
            string orderPreview = $"[FireAnimator - {gameObject.name}] تعداد {frames.Count} فریم به این ترتیب مرتب شدند:\n";
            for (int i = 0; i < Mathf.Min(frames.Count, 8); i++)
            {
                orderPreview += $"{frames[i].name} -> ";
            }
            orderPreview += $"... -> {frames[frames.Count - 1].name}";
            Debug.Log(orderPreview);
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

            if (animCoroutine != null)
            {
                StopCoroutine(animCoroutine);
            }

            if (startFromFirstFrame)
            {
                currentFrameIndex = 0;
            }

            animCoroutine = StartCoroutine(AnimateRoutine());
        }

        public void Stop()
        {
            if (animCoroutine != null)
            {
                StopCoroutine(animCoroutine);
                animCoroutine = null;
            }
            transform.localScale = initialScale;
        }

        private IEnumerator AnimateRoutine()
        {
            float frameInterval = 1f / Mathf.Max(frameRate, 1f);

            while (true)
            {
                if (currentFrameIndex >= 0 && currentFrameIndex < frames.Count)
                {
                    SetCurrentSprite(frames[currentFrameIndex]);
                }

                if (enableFlicker)
                {
                    float flicker = 1f + UnityEngine.Random.Range(-flickerIntensity, flickerIntensity);
                    transform.localScale = new Vector3(initialScale.x * flicker, initialScale.y * (1f + UnityEngine.Random.Range(0f, flickerIntensity)), initialScale.z);
                }

                currentFrameIndex++;
                if (currentFrameIndex >= frames.Count)
                {
                    if (loop)
                    {
                        currentFrameIndex = 0;
                    }
                    else
                    {
                        break;
                    }
                }

                yield return new WaitForSecondsRealtime(frameInterval);
            }

            animCoroutine = null;
        }

        private void SetCurrentSprite(Sprite sprite)
        {
            if (uiImage != null)
            {
                uiImage.sprite = sprite;
            }
            else if (spriteRenderer != null)
            {
                spriteRenderer.sprite = sprite;
            }
        }
    }
}

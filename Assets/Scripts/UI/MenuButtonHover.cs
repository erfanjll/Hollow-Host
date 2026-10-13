using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace HollowHost.UI
{
    /// <summary>
    /// مدیریت افکت هاور و تعویض اسپرایت (Sprite Swap) برای دکمه‌های منو
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class MenuButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Header("اسپرایت‌های دکمه")]
        [Tooltip("اسپرایت حالت عادی (موس روی دکمه نیست)")]
        [SerializeField] private Sprite offSprite;

        [Tooltip("اسپرایت حالت فعال / هاور (موس روی دکمه است)")]
        [SerializeField] private Sprite onSprite;

        [Header("انیمیشن بزرگ‌نمایی (Scale Animation)")]
        [Tooltip("آیا دکمه هنگام رفتن موس روش کمی بزرگ شود؟")]
        [SerializeField] private bool enableScaleEffect = true;

        [Tooltip("مقیاس دکمه هنگام هاور (مثلاً 1.06 یعنی ۶ درصد بزرگ‌تر)")]
        [SerializeField] private float hoverScale = 1.06f;

        [Tooltip("سرعت انیمیشن تغییر اندازه (بر حسب ثانیه)")]
        [SerializeField] private float animationDuration = 0.12f;

        [Header("صداها (اختیاری)")]
        [SerializeField] private AudioClip hoverSound;
        [SerializeField] private AudioClip clickSound;

        private Image buttonImage;
        private Vector3 originalScale;
        private Coroutine scaleCoroutine;
        private AudioSource audioSource;

        private void Awake()
        {
            buttonImage = GetComponent<Image>();
            originalScale = transform.localScale;

            // تلاش برای پیدا کردن یا ساختن AudioSource برای پخش صدای کلیک و هاور
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null && (hoverSound != null || clickSound != null))
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
            }

            // اگر اسپرایت Off تنظیم شده بود، تصویر پیش‌فرض رو بذاریم روی Off
            if (offSprite != null && buttonImage != null)
            {
                buttonImage.sprite = offSprite;
            }
        }

        private void OnEnable()
        {
            // وقتی آبجکت فعال میشه به اندازه و اسپرایت اولیه برگرده
            transform.localScale = originalScale;
            SetSprite(offSprite);
        }

        private void OnDisable()
        {
            transform.localScale = originalScale;
            if (scaleCoroutine != null)
            {
                StopCoroutine(scaleCoroutine);
                scaleCoroutine = null;
            }
        }

        // وقتی نشانه موس وارد محدوده دکمه می‌شود
        public void OnPointerEnter(PointerEventData eventData)
        {
            SetSprite(onSprite);

            if (enableScaleEffect)
            {
                StartScaleAnimation(originalScale * hoverScale);
            }

            PlaySound(hoverSound);
        }

        // وقتی نشانه موس از محدوده دکمه خارج می‌شود
        public void OnPointerExit(PointerEventData eventData)
        {
            SetSprite(offSprite);

            if (enableScaleEffect)
            {
                StartScaleAnimation(originalScale);
            }
        }

        // وقتی کاربر روی دکمه کلیک می‌کند (فشار می‌دهد)
        public void OnPointerDown(PointerEventData eventData)
        {
            if (enableScaleEffect)
            {
                // هنگام فشردن کمی کوچکتر می‌شود برای حس فیزیکی دکمه
                StartScaleAnimation(originalScale * (hoverScale * 0.95f));
            }
        }

        // وقتی دست از کلیک برمی‌دارد
        public void OnPointerUp(PointerEventData eventData)
        {
            PlaySound(clickSound);

            if (enableScaleEffect)
            {
                StartScaleAnimation(originalScale * hoverScale);
            }
        }

        private void SetSprite(Sprite targetSprite)
        {
            if (targetSprite != null && buttonImage != null)
            {
                buttonImage.sprite = targetSprite;
            }
        }

        private void StartScaleAnimation(Vector3 targetScale)
        {
            if (scaleCoroutine != null)
            {
                StopCoroutine(scaleCoroutine);
            }
            scaleCoroutine = StartCoroutine(ScaleRoutine(targetScale));
        }

        private IEnumerator ScaleRoutine(Vector3 targetScale)
        {
            Vector3 startScale = transform.localScale;
            float elapsed = 0f;

            while (elapsed < animationDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / animationDuration);
                // انیمیشن نرم با منحنی SmoothStep
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                transform.localScale = Vector3.Lerp(startScale, targetScale, smoothT);
                yield return null;
            }

            transform.localScale = targetScale;
            scaleCoroutine = null;
        }

        private void PlaySound(AudioClip clip)
        {
            if (clip == null) return;

            if (audioSource != null)
            {
                audioSource.PlayOneShot(clip);
            }
            else
            {
                AudioSource.PlayClipAtPoint(clip, Camera.main != null ? Camera.main.transform.position : Vector3.zero);
            }
        }

        /// <summary>
        /// تنظیم سریع اسپرایت‌ها از کد یا اینسپکتور
        /// </summary>
        public void SetupSprites(Sprite normalOff, Sprite hoverOn)
        {
            offSprite = normalOff;
            onSprite = hoverOn;
            if (buttonImage != null && offSprite != null)
            {
                buttonImage.sprite = offSprite;
            }
        }
    }
}

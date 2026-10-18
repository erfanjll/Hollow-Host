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

        [Header("تنظیمات دکمه")]
        [Tooltip("اگر این دکمه Play است تیک را بزنید تا به جای صدای کلیک معمولی، صدای حماسی Enter-Play پخش شود")]
        [SerializeField] private bool isPlayButton = false;

        [Header("صداهای اختصاصی (در صورت خالی بودن از MenuAudioManager استفاده می‌شود)")]
        [SerializeField] private AudioClip hoverSound;
        [SerializeField] private AudioClip clickSound;

        [Header("تنظیم محدوده کلیک و هاور (Hit Box)")]
        [Tooltip("آیا فضای خالی بالا و پایین دکمه فشرده شود تا هاور بیجا فعال نشود؟")]
        [SerializeField] private bool autoTrimPadding = true;
        [Tooltip("میزان برش محدوده کلیک (X: چپ، Y: پایین، Z: راست، W: بالا)")]
        [SerializeField] private Vector4 raycastPadding = new Vector4(10f, 25f, 10f, 25f);

        [Tooltip("تشخیص میلی‌متری موس فقط روی خود پیکسل‌های نقاشی دکمه (نیازمند فعال بودن Read/Write روی عکس دکمه)")]
        [SerializeField] private bool usePixelPerfectHitTest = false;

        private Image buttonImage;
        private Vector3 originalScale;
        private Coroutine scaleCoroutine;
        private AudioSource audioSource;

        private void Awake()
        {
            buttonImage = GetComponent<Image>();
            originalScale = transform.localScale;

            // تشخیص خودکار دکمه Play از روی نام آبجکت در صورت فعال نبودن دستی تیک
            if (!isPlayButton && gameObject.name.ToLower().Contains("play"))
            {
                isPlayButton = true;
            }

            // فیت کردن محدوده کلیک دقیقاً روی متن دکمه و حذف فضاهای خالی دور آن
            if (buttonImage != null)
            {
                if (autoTrimPadding)
                {
                    buttonImage.raycastPadding = raycastPadding;
                }

                if (usePixelPerfectHitTest)
                {
                    buttonImage.alphaHitTestMinimumThreshold = 0.1f;
                }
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

        /// <summary>
        /// بازگرداندن کامل اندازه و اسپرایت دکمه به حالت عادی اولیه
        /// </summary>
        public void ResetToNormalState()
        {
            if (scaleCoroutine != null)
            {
                StopCoroutine(scaleCoroutine);
                scaleCoroutine = null;
            }
            transform.localScale = originalScale;
            SetSprite(offSprite);
        }

        private bool IsInteractionBlocked()
        {
            // اگر پنجره ستینگ باز باشد و این دکمه متعلق به درون پنجره ستینگ نباشد، مسدود است
            if (SettingsMenuManager.IsPopupOpen && SettingsMenuManager.ActiveInstance != null && SettingsMenuManager.ActiveInstance.gameObject.activeInHierarchy)
            {
                if (!transform.IsChildOf(SettingsMenuManager.ActiveInstance.transform))
                {
                    return true;
                }
            }
            return false;
        }

        // وقتی نشانه موس وارد محدوده دکمه می‌شود
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (IsInteractionBlocked()) return;

            SetSprite(onSprite);

            if (enableScaleEffect)
            {
                StartScaleAnimation(originalScale * hoverScale);
            }

            // پخش صدای هاور
            if (hoverSound != null)
            {
                PlaySound(hoverSound);
            }
            else if (MenuAudioManager.Instance != null)
            {
                MenuAudioManager.Instance.PlayHover();
            }
        }

        // وقتی نشانه موس از محدوده دکمه خارج می‌شود
        public void OnPointerExit(PointerEventData eventData)
        {
            if (IsInteractionBlocked())
            {
                ResetToNormalState();
                return;
            }

            SetSprite(offSprite);

            if (enableScaleEffect)
            {
                StartScaleAnimation(originalScale);
            }
        }

        // وقتی کاربر روی دکمه کلیک می‌کند (فشار می‌دهد)
        public void OnPointerDown(PointerEventData eventData)
        {
            if (IsInteractionBlocked()) return;

            if (enableScaleEffect)
            {
                // هنگام فشردن کمی کوچکتر می‌شود برای حس فیزیکی دکمه
                StartScaleAnimation(originalScale * (hoverScale * 0.95f));
            }
        }

        // وقتی دست از کلیک برمی‌دارد
        public void OnPointerUp(PointerEventData eventData)
        {
            if (IsInteractionBlocked()) return;

            if (enableScaleEffect)
            {
                StartScaleAnimation(originalScale * hoverScale);
            }

            // برای دکمه‌های غیر از پلی، صدای کلیک معمولی پخش شود
            if (!isPlayButton)
            {
                if (clickSound != null)
                {
                    PlaySound(clickSound);
                }
                else if (MenuAudioManager.Instance != null)
                {
                    MenuAudioManager.Instance.PlayClick();
                }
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

        /// <summary>
        /// فعال یا غیرفعال کردن برش محدوده کلیک و تنظیم مقادیر حاشیه
        /// </summary>
        public void SetAutoTrimPadding(bool enable, Vector4 padding = default)
        {
            autoTrimPadding = enable;
            raycastPadding = padding;
            if (buttonImage == null)
            {
                buttonImage = GetComponent<Image>();
            }
            if (buttonImage != null)
            {
                buttonImage.raycastPadding = enable ? padding : Vector4.zero;
            }
        }
    }
}

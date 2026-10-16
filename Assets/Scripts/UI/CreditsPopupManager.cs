using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace HollowHost.UI
{
    /// <summary>
    /// مدیریت پاپ‌آپ Credits با قابلیت ویژه خروج خودکار هنگام کلیک روی فضای بیرونی (Click Outside to Close)
    /// و کلید Escape کیبورد (سازگار با سیستم ورودی جدید New Input System).
    /// </summary>
    public class CreditsPopupManager : MonoBehaviour
    {
        [Header("تنظیمات خروج آسان (Outside Click & ESC)")]
        [Tooltip("آیا کلیک روی فضای بیرونی پاپ‌آپ (پس‌زمینه تیره) باعث بسته شدن شود؟")]
        [SerializeField] private bool closeOnOutsideClick = true;

        [Tooltip("آیا فشردن کلید Escape کیبورد باعث بستن پنجره شود؟")]
        [SerializeField] private bool closeOnEscapeKey = true;

        [Tooltip("آیا هنگام بسته شدن با کلیک بیرون، صدای کلیک پخش شود؟")]
        [SerializeField] private bool playSoundOnClose = true;

        [Header("تنظیمات پرده تیره پس‌زمینه (Backdrop Blocker)")]
        [Tooltip("میزان تیرگی پس‌زمینه سینمایی پشت پاپ‌آپ")]
        [SerializeField] private Color backdropColor = new Color(0f, 0f, 0f, 0.75f);

        [Header("تنظیمات انیمیشن باز شدن (Pop & Fade Animation)")]
        [Tooltip("آیا انیمیشن ملایم بزرگ‌نمایی و ظاهر شدن اجرا شود؟")]
        [SerializeField] private bool enablePopAnimation = true;

        [Tooltip("مدت زمان انیمیشن باز شدن (ثانیه)")]
        [SerializeField] private float animationDuration = 0.18f;

        [Tooltip("مقیاس شروع انیمیشن باز شدن")]
        [SerializeField] private Vector3 startScale = new Vector3(0.92f, 0.92f, 1f);

        private GameObject modalBlocker;
        private CanvasGroup canvasGroup;
        private Coroutine animCoroutine;
        private bool isClosing = false;

        private void Awake()
        {
            SetupRaycastBlockerOnSelf();
            SetupCanvasGroup();
        }

        private void OnEnable()
        {
            isClosing = false;
            EnsureModalBlockerExists();
            ResetBackgroundButtons();

            if (enablePopAnimation)
            {
                if (animCoroutine != null) StopCoroutine(animCoroutine);
                animCoroutine = StartCoroutine(OpenAnimationRoutine());
            }
            else
            {
                transform.localScale = Vector3.one;
                if (canvasGroup != null) canvasGroup.alpha = 1f;
            }
        }

        private void OnDisable()
        {
            if (modalBlocker != null)
            {
                modalBlocker.SetActive(false);
            }
        }

        private void Update()
        {
            if (closeOnEscapeKey && IsEscapePressed())
            {
                CloseCredits();
            }
        }

        /// <summary>
        /// بررسی فشردن دکمه Escape با پشتیبانی کامل از New Input System بدون ایجاد خطا
        /// </summary>
        private bool IsEscapePressed()
        {
            try
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    return true;
                }
            }
            catch { }

            return false;
        }

        /// <summary>
        /// اطمینان از اینکه خود کادر پاپ‌آپ رویدادهای موس را جذب کند تا کلیک داخل پنجره باعث بسته شدن نشود
        /// </summary>
        private void SetupRaycastBlockerOnSelf()
        {
            Image img = GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
                img.preserveAspect = true;

                RectTransform rt = GetComponent<RectTransform>();
                if (rt != null && (rt.sizeDelta.x <= 150f || rt.sizeDelta.y <= 150f))
                {
                    rt.sizeDelta = new Vector2(1000f, 885f);
                }
            }
            else
            {
                Graphic graphic = GetComponent<Graphic>();
                if (graphic == null)
                {
                    Image blocker = gameObject.AddComponent<Image>();
                    blocker.color = new Color(0f, 0f, 0f, 0f);
                    blocker.raycastTarget = true;
                }
                else
                {
                    graphic.raycastTarget = true;
                }
            }
        }

        private void SetupCanvasGroup()
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
        }

        /// <summary>
        /// ساخت یا فعال‌سازی لایه پرده تیره تمام‌صفحه پشت پاپ‌آپ Credits با قابلیت کلیک بیرون جهت خروج
        /// </summary>
        private void EnsureModalBlockerExists()
        {
            if (modalBlocker == null)
            {
                Transform parentCanvas = transform.parent;
                if (parentCanvas != null)
                {
                    Transform existing = parentCanvas.Find("CreditsModalBlocker");
                    if (existing != null)
                    {
                        modalBlocker = existing.gameObject;
                    }
                    else
                    {
                        modalBlocker = new GameObject("CreditsModalBlocker", typeof(RectTransform), typeof(Image), typeof(Button));
                        modalBlocker.transform.SetParent(parentCanvas, false);

                        Image blockerImg = modalBlocker.GetComponent<Image>();
                        blockerImg.color = backdropColor;
                        blockerImg.raycastTarget = true;

                        RectTransform rt = modalBlocker.GetComponent<RectTransform>();
                        rt.anchorMin = Vector2.zero;
                        rt.anchorMax = Vector2.one;
                        rt.offsetMin = Vector2.zero;
                        rt.offsetMax = Vector2.zero;

                        Button btn = modalBlocker.GetComponent<Button>();
                        btn.transition = Selectable.Transition.None;
                        btn.onClick.AddListener(() =>
                        {
                            if (closeOnOutsideClick)
                            {
                                CloseCredits();
                            }
                        });
                    }
                }
            }

            if (modalBlocker != null)
            {
                modalBlocker.SetActive(true);
                // پرده تیره دقیقاً پشت پاپ‌آپ قرار می‌گیرد
                modalBlocker.transform.SetSiblingIndex(Mathf.Max(0, transform.GetSiblingIndex()));
                transform.SetAsLastSibling();
            }
        }

        /// <summary>
        /// انیمیشن ملایم و نرم باز شدن پاپ‌آپ (Scale & Alpha)
        /// </summary>
        private IEnumerator OpenAnimationRoutine()
        {
            float elapsed = 0f;
            transform.localScale = startScale;
            if (canvasGroup != null) canvasGroup.alpha = 0f;

            while (elapsed < animationDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / animationDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                transform.localScale = Vector3.Lerp(startScale, Vector3.one, smoothT);
                if (canvasGroup != null) canvasGroup.alpha = smoothT;

                yield return null;
            }

            transform.localScale = Vector3.one;
            if (canvasGroup != null) canvasGroup.alpha = 1f;
        }

        /// <summary>
        /// بازگرداندن دکمه‌های منوی اصلی به حالت نرمال تا افکت هاور آن‌ها معلق نماند
        /// </summary>
        private void ResetBackgroundButtons()
        {
            MenuButtonHover[] allHoverButtons = FindObjectsByType<MenuButtonHover>();
            for (int i = 0; i < allHoverButtons.Length; i++)
            {
                if (allHoverButtons[i] != null && !allHoverButtons[i].transform.IsChildOf(transform))
                {
                    allHoverButtons[i].ResetToNormalState();
                }
            }
        }

        /// <summary>
        /// باز کردن دستی پاپ‌آپ از بیرون
        /// </summary>
        public void OpenCredits()
        {
            gameObject.SetActive(true);
        }

        /// <summary>
        /// عملکرد بستن پاپ‌آپ هنگام کلیک روی بیرون یا فشردن دکمه ESC
        /// </summary>
        public void CloseCredits()
        {
            if (isClosing) return;
            isClosing = true;

            Debug.Log("<color=cyan>[CreditsPopup]</color> خروج از پاپ‌آپ Credits (کلیک بیرون یا ESC)");

            if (playSoundOnClose && MenuAudioManager.Instance != null)
            {
                MenuAudioManager.Instance.PlayClick();
            }

            StartCoroutine(CloseAnimationRoutine());
        }

        private IEnumerator CloseAnimationRoutine()
        {
            float elapsed = 0f;
            float duration = animationDuration * 0.75f;
            Vector3 targetScale = startScale;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                transform.localScale = Vector3.Lerp(Vector3.one, targetScale, smoothT);
                if (canvasGroup != null) canvasGroup.alpha = 1f - smoothT;

                yield return null;
            }

            if (modalBlocker != null)
            {
                modalBlocker.SetActive(false);
            }

            gameObject.SetActive(false);
        }
    }
}

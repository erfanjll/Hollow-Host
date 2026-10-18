using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace HollowHost.UI
{
    /// <summary>
    /// کنترلر نمایش بنر ذخیره بازی (SaveGame) که توسط کاربر در UI طراحی و جانمایی شده است.
    /// موقعیت، سایز و مقیاس دقیق آبجکت کاربر کاملاً حفظ شده و فقط انیمیشن Fade شفافیت اعمال می‌شود.
    /// </summary>
    public class GameSavedUI : MonoBehaviour
    {
        public static GameSavedUI Instance { get; private set; }

        [Header("Animation Settings")]
        [SerializeField] private float fadeInDuration = 0.25f;
        [SerializeField] private float holdDuration = 1.00f;
        [SerializeField] private float fadeOutDuration = 0.30f;

        [Header("Target UI")]
        [SerializeField] private GameObject saveGameObj;
        [SerializeField] private CanvasGroup canvasGroup;

        private Coroutine activeRoutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitializeSaveGameUI();
        }

        /// <summary>
        /// فراخوانی نمایش اعلان ذخیره بازی هنگام فعال شدن چک‌پوینت یا ذخیره در SaveManager
        /// </summary>
        public static void ShowSavedNotification()
        {
            if (Instance == null)
            {
                GameObject obj = new GameObject("GameSavedUI");
                Instance = obj.AddComponent<GameSavedUI>();
                DontDestroyOnLoad(obj);
            }
            Instance.Show();
        }

        public void Show()
        {
            InitializeSaveGameUI();

            if (saveGameObj == null || canvasGroup == null)
            {
                Debug.LogWarning("[GameSavedUI] SaveGame UI object not found to display notification.");
                return;
            }

            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
            }
            activeRoutine = StartCoroutine(FadeBannerRoutine());
        }

        private void InitializeSaveGameUI()
        {
            if (saveGameObj != null && canvasGroup != null) return;

            // ۱. جستجو برای یافتن آبجکت SaveGame ساخته شده توسط کاربر در صحنه (حتی اگر غیرفعال باشد)
            if (saveGameObj == null)
            {
                // ابتدا بررسی در Canvas اصلی (PlayerHUD)
                Canvas canvas = null;
                if (PlayerHUD.Instance != null)
                {
                    canvas = PlayerHUD.Instance.GetComponentInParent<Canvas>();
                }
                if (canvas == null)
                {
                    canvas = FindAnyObjectByType<Canvas>();
                }

                if (canvas != null)
                {
                    // جستجو میان فرزندان برای نام SaveGame
                    Transform found = canvas.transform.Find("SaveGame");
                    if (found == null)
                    {
                        // جستجوی بازگشتی در تمام زیرشاخه‌های Canvas
                        foreach (Transform child in canvas.GetComponentsInChildren<Transform>(true))
                        {
                            if (child.name == "SaveGame")
                            {
                                found = child;
                                break;
                            }
                        }
                    }

                    if (found != null)
                    {
                        saveGameObj = found.gameObject;
                    }
                }

                // جستجوی عمومی در صورت پیدا نشدن
                if (saveGameObj == null)
                {
                    GameObject[] allRoots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
                    foreach (var root in allRoots)
                    {
                        foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                        {
                            if (tr.name == "SaveGame")
                            {
                                saveGameObj = tr.gameObject;
                                break;
                            }
                        }
                        if (saveGameObj != null) break;
                    }
                }
            }

            // ۲. در صورتی که در مرحله دیگری آبجکت SaveGame وجود نداشت، از تنظیمات و عکس کاربر نسخه ایجاد کن
            if (saveGameObj == null)
            {
                Canvas targetCanvas = null;
                if (PlayerHUD.Instance != null) targetCanvas = PlayerHUD.Instance.GetComponentInParent<Canvas>();
                if (targetCanvas == null) targetCanvas = FindAnyObjectByType<Canvas>();

                if (targetCanvas != null)
                {
                    GameObject newObj = new GameObject("SaveGame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
                    newObj.transform.SetParent(targetCanvas.transform, false);

                    RectTransform rt = newObj.GetComponent<RectTransform>();
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = new Vector2(0f, 177.4f);
                    rt.sizeDelta = new Vector2(216.9f, 100f);
                    rt.localScale = new Vector3(0.52f, 0.52f, 0.52f);

                    Image img = newObj.GetComponent<Image>();
                    img.sprite = Resources.Load<Sprite>("Sprites/UI/GameSaved! Gothic Hellfire Emblem");
#if UNITY_EDITOR
                    if (img.sprite == null)
                    {
                        img.sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/GameSaved! Gothic Hellfire Emblem.png");
                    }
#endif
                    saveGameObj = newObj;
                }
            }

            // ۳. تضمین وجود CanvasGroup برای کنترل شفافیت (Fade)
            if (saveGameObj != null)
            {
                canvasGroup = saveGameObj.GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                {
                    canvasGroup = saveGameObj.AddComponent<CanvasGroup>();
                }

                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
                saveGameObj.SetActive(false);
            }
        }

        private IEnumerator FadeBannerRoutine()
        {
            saveGameObj.SetActive(true);
            canvasGroup.alpha = 0f;

            // فاز ۱: پدیدار شدن نرم (Fade In)
            float elapsed = 0f;
            while (elapsed < fadeInDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                canvasGroup.alpha = Mathf.Clamp01(elapsed / fadeInDuration);
                yield return null;
            }
            canvasGroup.alpha = 1f;

            // فاز ۲: ماندگاری بدون تغییر مقیاس یا جابجایی (Hold)
            float holdElapsed = 0f;
            while (holdElapsed < holdDuration)
            {
                holdElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            // فاز ۳: محو شدن نرم (Fade Out)
            elapsed = 0f;
            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                canvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / fadeOutDuration);
                yield return null;
            }

            canvasGroup.alpha = 0f;
            saveGameObj.SetActive(false);
            activeRoutine = null;
        }
    }
}

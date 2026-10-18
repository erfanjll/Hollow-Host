using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace HollowHost.UI
{
    /// <summary>
    /// مدیریت پاپ‌آپ تنظیمات با تب‌های گرافیک و صدا (حالت سفید/قرمز)، دراپ‌داون‌ها، اسلایدرها و دکمه‌های Apply و Close
    /// </summary>
    public class SettingsMenuManager : MonoBehaviour
    {
        [Header("پنل‌های گرافیک و صدا")]
        [Tooltip("پنل گرافیک شامل عکس PopUp-Graphics و دراپ‌داون‌ها")]
        [SerializeField] private GameObject graphicsPanel;

        [Tooltip("پنل صدا شامل عکس PopUp-Audio و اسلایدرها")]
        [SerializeField] private GameObject audioPanel;

        [Header("دکمه تب گرافیک")]
        [SerializeField] private Button graphicsTabButton;
        [SerializeField] private Image graphicsTabImage;
        [SerializeField] private Sprite graphicsWhiteSprite;
        [SerializeField] private Sprite graphicsRedSprite;

        [Header("دکمه تب صدا (Audio)")]
        [SerializeField] private Button audioTabButton;
        [SerializeField] private Image audioTabImage;
        [SerializeField] private Sprite audioWhiteSprite;
        [SerializeField] private Sprite audioRedSprite;

        [Header("کنترل‌های بخش گرافیک")]
        [SerializeField] private TMP_Dropdown displayModeDropdown;
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private TMP_Dropdown qualityDropdown;

        [Header("کنترل‌های بخش صدا")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;

        [Header("دکمه‌های اقدام (پایین پنجره)")]
        [SerializeField] private Button applyButton;
        [SerializeField] private Button closeButton;

        private Resolution[] availableResolutions;
        private List<Resolution> filteredResolutions = new List<Resolution>();
        private int selectedResolutionIndex = 0;
        private int selectedQualityIndex = 0;
        private int selectedDisplayModeIndex = 0;

        private const string PREF_RES_INDEX = "HH_ResolutionIndex";
        private const string PREF_QUALITY = "HH_QualityLevel";
        private const string PREF_DISPLAY_MODE = "HH_DisplayMode";
        private const string PREF_VOL_MASTER = "HH_MasterVol";
        private const string PREF_VOL_MUSIC = "HH_MusicVol";
        private const string PREF_VOL_SFX = "HH_SFXVol";

        /// <summary>
        /// وضعیت باز بودن پنجره ستینگ؛ در صورت باز بودن دسترسی به دکمه‌های منوی اصلی مسدود می‌شود
        /// </summary>
        public static bool IsPopupOpen { get; private set; } = false;
        public static SettingsMenuManager ActiveInstance { get; private set; }

        public static void ResetPopupState()
        {
            IsPopupOpen = false;
            if (ActiveInstance != null && ActiveInstance.gameObject != null && ActiveInstance.gameObject.activeInHierarchy)
            {
                ActiveInstance.gameObject.SetActive(false);
            }
        }

        private GameObject modalBlocker;

        private void Awake()
        {
            ActiveInstance = this;
            AutoLoadSpritesIfEmpty();
            SetupTabButtons();
            SetupDisplayModeDropdown();
            SetupResolutionsDropdown();
            SetupQualityDropdown();
            SetupAudioSliders();
            SetupActionButtons();
            StyleAllDropdowns();
            StyleAllSliders();
        }

        private void OnEnable()
        {
            ActiveInstance = this;
            IsPopupOpen = true;

            EnsureModalBlockerExists();
            ResetBackgroundButtons();
            StyleAllDropdowns();
            StyleAllSliders();

            if (displayModeDropdown != null) displayModeDropdown.RefreshShownValue();
            if (resolutionDropdown != null) resolutionDropdown.RefreshShownValue();
            if (qualityDropdown != null) qualityDropdown.RefreshShownValue();

            // با باز شدن منو، تب گرافیک انتخاب شود بدون پخش مجدد صدای کلیک
            SelectGraphicsTab(false);
            LoadSavedSettings();
        }

        private void Update()
        {
            if (IsEscapePressed())
            {
                CloseSettings();
            }
        }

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

        private void OnDisable()
        {
            IsPopupOpen = false;
            if (modalBlocker != null)
            {
                modalBlocker.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (ActiveInstance == this)
            {
                IsPopupOpen = false;
                ActiveInstance = null;
            }

            if (modalBlocker != null)
            {
                Destroy(modalBlocker);
            }
        }

        private void AutoLoadSpritesIfEmpty()
        {
            if (graphicsWhiteSprite == null)
                graphicsWhiteSprite = Resources.Load<Sprite>("Sprites/Menu/Botton/Off/Graphics-White");

            if (graphicsRedSprite == null)
                graphicsRedSprite = Resources.Load<Sprite>("Sprites/Menu/Botton/On/Graphics-Red");

            if (audioWhiteSprite == null)
                audioWhiteSprite = Resources.Load<Sprite>("Sprites/Menu/Botton/Off/Audio-White");

            if (audioRedSprite == null)
                audioRedSprite = Resources.Load<Sprite>("Sprites/Menu/Botton/On/Audio-Red");

            #if UNITY_EDITOR
            if (graphicsWhiteSprite == null)
                graphicsWhiteSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Menu/Botton/Off/Graphics-White.png");

            if (graphicsRedSprite == null)
                graphicsRedSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Menu/Botton/On/Graphics-Red.png");

            if (audioWhiteSprite == null)
                audioWhiteSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Menu/Botton/Off/Audio-White.png");

            if (audioRedSprite == null)
                audioRedSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Menu/Botton/On/Audio-Red.png");
            #endif

            if (graphicsTabButton != null && graphicsTabImage == null)
            {
                graphicsTabImage = graphicsTabButton.GetComponent<Image>();
            }

            if (audioTabButton != null && audioTabImage == null)
            {
                audioTabImage = audioTabButton.GetComponent<Image>();
            }
        }

        #region مدیریت تب‌ها (Graphics & Audio)

        private void SetupTabButtons()
        {
            if (graphicsTabButton != null)
            {
                graphicsTabButton.onClick.RemoveAllListeners();
                graphicsTabButton.onClick.AddListener(() => SelectGraphicsTab(true));
            }

            if (audioTabButton != null)
            {
                audioTabButton.onClick.RemoveAllListeners();
                audioTabButton.onClick.AddListener(() => SelectAudioTab(true));
            }
        }

        /// <summary>
        /// انتخاب تب گرافیک (گرافیک قرمز / فعال - صدا سفید / غیرفعال)
        /// </summary>
        public void SelectGraphicsTab(bool playSound = true)
        {
            if (graphicsPanel != null) graphicsPanel.SetActive(true);
            if (audioPanel != null) audioPanel.SetActive(false);

            if (graphicsTabImage != null && graphicsRedSprite != null)
            {
                graphicsTabImage.sprite = graphicsRedSprite;
            }

            if (audioTabImage != null && audioWhiteSprite != null)
            {
                audioTabImage.sprite = audioWhiteSprite;
            }

            if (playSound) PlayClickSound();
        }

        /// <summary>
        /// انتخاب تب صدا (صدا قرمز / فعال - گرافیک سفید / غیرفعال)
        /// </summary>
        public void SelectAudioTab(bool playSound = true)
        {
            if (graphicsPanel != null) graphicsPanel.SetActive(false);
            if (audioPanel != null) audioPanel.SetActive(true);

            if (graphicsTabImage != null && graphicsWhiteSprite != null)
            {
                graphicsTabImage.sprite = graphicsWhiteSprite;
            }

            if (audioTabImage != null && audioRedSprite != null)
            {
                audioTabImage.sprite = audioRedSprite;
            }

            if (playSound) PlayClickSound();
        }

        #endregion

        #region Setup Dropdowns & Sliders

        private void SetupDisplayModeDropdown()
        {
            if (displayModeDropdown == null) return;

            displayModeDropdown.ClearOptions();
            List<string> options = new List<string> { "Fullscreen", "Borderless", "Windowed" };
            displayModeDropdown.AddOptions(options);

            int savedMode = PlayerPrefs.GetInt(PREF_DISPLAY_MODE, 0);
            selectedDisplayModeIndex = Mathf.Clamp(savedMode, 0, options.Count - 1);

            displayModeDropdown.value = selectedDisplayModeIndex;
            displayModeDropdown.RefreshShownValue();

            displayModeDropdown.onValueChanged.AddListener(index =>
            {
                selectedDisplayModeIndex = index;
                PlayClickSound();
            });
        }

        private void SetupResolutionsDropdown()
        {
            if (resolutionDropdown == null) return;

            resolutionDropdown.ClearOptions();
            availableResolutions = Screen.resolutions;
            filteredResolutions.Clear();

            List<string> options = new List<string>();
            int currentResIndex = 0;

            for (int i = 0; i < availableResolutions.Length; i++)
            {
                Resolution res = availableResolutions[i];
                bool isDuplicate = false;
                for (int j = 0; j < filteredResolutions.Count; j++)
                {
                    if (filteredResolutions[j].width == res.width && filteredResolutions[j].height == res.height)
                    {
                        isDuplicate = true;
                        break;
                    }
                }

                if (!isDuplicate)
                {
                    filteredResolutions.Add(res);
                    string option = $"{res.width} x {res.height}";
                    options.Add(option);

                    if (res.width == Screen.currentResolution.width && res.height == Screen.currentResolution.height)
                    {
                        currentResIndex = filteredResolutions.Count - 1;
                    }
                }
            }

            if (options.Count == 0)
            {
                Resolution[] fallbackRes = new Resolution[]
                {
                    new Resolution { width = 1920, height = 1080 },
                    new Resolution { width = 1600, height = 900 },
                    new Resolution { width = 1366, height = 768 },
                    new Resolution { width = 1280, height = 720 }
                };
                for (int k = 0; k < fallbackRes.Length; k++)
                {
                    filteredResolutions.Add(fallbackRes[k]);
                    options.Add($"{fallbackRes[k].width} x {fallbackRes[k].height}");
                }
            }

            resolutionDropdown.AddOptions(options);

            int savedIndex = PlayerPrefs.GetInt(PREF_RES_INDEX, currentResIndex);
            selectedResolutionIndex = Mathf.Clamp(savedIndex, 0, filteredResolutions.Count - 1);
            resolutionDropdown.value = selectedResolutionIndex;
            resolutionDropdown.RefreshShownValue();

            resolutionDropdown.onValueChanged.AddListener(index =>
            {
                selectedResolutionIndex = index;
                PlayClickSound();
            });
        }

        private void SetupQualityDropdown()
        {
            if (qualityDropdown == null) return;

            qualityDropdown.ClearOptions();
            string[] names = QualitySettings.names;
            List<string> options = new List<string>(names);
            if (options.Count == 0)
            {
                options = new List<string> { "Low", "Medium", "High", "Ultra" };
            }
            qualityDropdown.AddOptions(options);

            int currentQuality = QualitySettings.GetQualityLevel();
            int savedQuality = PlayerPrefs.GetInt(PREF_QUALITY, currentQuality);
            selectedQualityIndex = Mathf.Clamp(savedQuality, 0, options.Count - 1);

            qualityDropdown.value = selectedQualityIndex;
            qualityDropdown.RefreshShownValue();

            qualityDropdown.onValueChanged.AddListener(index =>
            {
                selectedQualityIndex = index;
                PlayClickSound();
            });
        }

        private void ValidateAndOrderAudioSliders()
        {
            if (sfxVolumeSlider == null || musicVolumeSlider == null) return;

            // در طراحی گرافیکی پنل صدا:
            // سطر ۱: Master Volume (بالا)
            // سطر ۲: SFX Volume (وسط)
            // سطر ۳: Music Volume (پایین)
            // اگر به هر دلیلی اسلایدرها برعکس متصل شده باشند، بر اساس موقعیت Y اصلاح می‌شوند
            if (sfxVolumeSlider.transform.localPosition.y < musicVolumeSlider.transform.localPosition.y)
            {
                Slider temp = sfxVolumeSlider;
                sfxVolumeSlider = musicVolumeSlider;
                musicVolumeSlider = temp;
            }
        }

        private void SetupAudioSliders()
        {
            ValidateAndOrderAudioSliders();

            float savedMaster = PlayerPrefs.GetFloat(PREF_VOL_MASTER, 1f);
            float savedMusic = PlayerPrefs.GetFloat(PREF_VOL_MUSIC, 0.60f);
            if (savedMusic >= 0.75f) savedMusic = 0.60f;
            float savedSfx = PlayerPrefs.GetFloat(PREF_VOL_SFX, 1f);

            // ۱. اسلایدر Master Volume (ولوم کل بازی)
            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.value = savedMaster;
                AudioListener.volume = savedMaster;
                masterVolumeSlider.onValueChanged.RemoveAllListeners();
                masterVolumeSlider.onValueChanged.AddListener(val =>
                {
                    AudioListener.volume = val;
                    PlayerPrefs.SetFloat(PREF_VOL_MASTER, val);
                });
            }

            // ۲. اسلایدر Sound Effects (SFX - سطر دوم / وسط، ولوم افکت‌های صوتی)
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.value = savedSfx;
                if (MenuAudioManager.Instance != null) MenuAudioManager.Instance.SFXVolume = savedSfx;
                sfxVolumeSlider.onValueChanged.RemoveAllListeners();
                sfxVolumeSlider.onValueChanged.AddListener(val =>
                {
                    PlayerPrefs.SetFloat(PREF_VOL_SFX, val);
                    if (MenuAudioManager.Instance != null)
                    {
                        MenuAudioManager.Instance.SFXVolume = val;
                    }
                });
            }

            // ۳. اسلایدر Music Volume (سطر سوم / پایین، ولوم موسیقی متن)
            if (musicVolumeSlider != null)
            {
                musicVolumeSlider.value = savedMusic;
                if (MenuAudioManager.Instance != null) MenuAudioManager.Instance.MusicVolume = savedMusic;
                if (Audio.MusicManager.Instance != null) Audio.MusicManager.Instance.MasterVolume = savedMusic;
                musicVolumeSlider.onValueChanged.RemoveAllListeners();
                musicVolumeSlider.onValueChanged.AddListener(val =>
                {
                    PlayerPrefs.SetFloat(PREF_VOL_MUSIC, val);
                    if (MenuAudioManager.Instance != null)
                    {
                        MenuAudioManager.Instance.MusicVolume = val;
                    }
                    if (Audio.MusicManager.Instance != null)
                    {
                        Audio.MusicManager.Instance.MasterVolume = val;
                    }
                });
            }
        }

        private void SetupActionButtons()
        {
            if (applyButton != null)
            {
                applyButton.onClick.RemoveAllListeners();
                applyButton.onClick.AddListener(ApplySettings);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(CloseSettings);
            }
        }

        #endregion

        #region اعمال و بستن (Apply & Close)

        public void ApplySettings()
        {
            PlayClickSound();

            // ۱. اعمال رزولوشن و دیسپلی مود
            if (filteredResolutions != null && selectedResolutionIndex >= 0 && selectedResolutionIndex < filteredResolutions.Count)
            {
                Resolution targetRes = filteredResolutions[selectedResolutionIndex];
                FullScreenMode mode = FullScreenMode.ExclusiveFullScreen;
                switch (selectedDisplayModeIndex)
                {
                    case 0: mode = FullScreenMode.ExclusiveFullScreen; break;
                    case 1: mode = FullScreenMode.FullScreenWindow; break;
                    case 2: mode = FullScreenMode.Windowed; break;
                }

                Screen.SetResolution(targetRes.width, targetRes.height, mode);
                PlayerPrefs.SetInt(PREF_RES_INDEX, selectedResolutionIndex);
                PlayerPrefs.SetInt(PREF_DISPLAY_MODE, selectedDisplayModeIndex);
                Debug.Log($"<color=green>[Settings]</color> رزولوشن به {targetRes.width}x{targetRes.height} و حالت به {mode} تنظیم شد. (توجه: تغییر ابعاد کامل مانیتور و فول‌اسکرین در خروجی Standalone Build .exe مشاهده می‌شود).");
            }

            // ۲. اعمال کیفیت گرافیک
            QualitySettings.SetQualityLevel(selectedQualityIndex, true);
            PlayerPrefs.SetInt(PREF_QUALITY, selectedQualityIndex);

            // ۳. ذخیره صداها
            if (masterVolumeSlider != null)
            {
                PlayerPrefs.SetFloat(PREF_VOL_MASTER, masterVolumeSlider.value);
                AudioListener.volume = masterVolumeSlider.value;
            }
            if (musicVolumeSlider != null)
            {
                PlayerPrefs.SetFloat(PREF_VOL_MUSIC, musicVolumeSlider.value);
                if (MenuAudioManager.Instance != null) MenuAudioManager.Instance.MusicVolume = musicVolumeSlider.value;
                if (Audio.MusicManager.Instance != null) Audio.MusicManager.Instance.MasterVolume = musicVolumeSlider.value;
            }
            if (sfxVolumeSlider != null)
            {
                PlayerPrefs.SetFloat(PREF_VOL_SFX, sfxVolumeSlider.value);
                if (MenuAudioManager.Instance != null) MenuAudioManager.Instance.SFXVolume = sfxVolumeSlider.value;
            }

            PlayerPrefs.Save();
            Debug.Log("<color=cyan>[Settings]</color> تنظیمات با موفقیت اعمال و ذخیره شد.");
        }

        public void CloseSettings()
        {
            PlayClickSound();
            if (modalBlocker != null)
            {
                modalBlocker.SetActive(false);
            }
            gameObject.SetActive(false);
        }

        private void LoadSavedSettings()
        {
            ValidateAndOrderAudioSliders();

            float savedMaster = PlayerPrefs.GetFloat(PREF_VOL_MASTER, 1f);
            AudioListener.volume = savedMaster;
            if (masterVolumeSlider != null) masterVolumeSlider.value = savedMaster;

            float savedMusic = PlayerPrefs.GetFloat(PREF_VOL_MUSIC, 0.8f);
            if (MenuAudioManager.Instance != null) MenuAudioManager.Instance.MusicVolume = savedMusic;
            if (Audio.MusicManager.Instance != null) Audio.MusicManager.Instance.MasterVolume = savedMusic;
            if (musicVolumeSlider != null) musicVolumeSlider.value = savedMusic;

            float savedSfx = PlayerPrefs.GetFloat(PREF_VOL_SFX, 1f);
            if (MenuAudioManager.Instance != null) MenuAudioManager.Instance.SFXVolume = savedSfx;
            if (sfxVolumeSlider != null) sfxVolumeSlider.value = savedSfx;
        }

        private void PlayClickSound()
        {
            if (MenuAudioManager.Instance != null)
            {
                MenuAudioManager.Instance.PlayClick();
            }
        }

        #endregion

        #region مسدودکننده پاپ‌آپ (Modal Blocker) و ریست دکمه‌های پس‌زمینه

        /// <summary>
        /// ساخت یا فعال‌سازی لایه مسدودکننده تمام صفحه پشت پاپ‌آپ همراه با قابلیت خروج با کلیک روی فضای بیرونی
        /// </summary>
        private void EnsureModalBlockerExists()
        {
            if (modalBlocker == null)
            {
                Transform parentCanvas = transform.parent;
                if (parentCanvas != null)
                {
                    Transform existing = parentCanvas.Find("SettingsModalBlocker");
                    if (existing != null)
                    {
                        modalBlocker = existing.gameObject;
                    }
                    else
                    {
                        modalBlocker = new GameObject("SettingsModalBlocker", typeof(RectTransform), typeof(Image), typeof(Button));
                        modalBlocker.transform.SetParent(parentCanvas, false);

                        Image blockerImg = modalBlocker.GetComponent<Image>();
                        blockerImg.color = new Color(0f, 0f, 0f, 0.70f); // تیرگی سینمایی شیک پشت پاپ‌آپ
                        blockerImg.raycastTarget = true; // جذب کامل تمامی رویدادهای موس

                        RectTransform rt = modalBlocker.GetComponent<RectTransform>();
                        rt.anchorMin = Vector2.zero;
                        rt.anchorMax = Vector2.one;
                        rt.offsetMin = Vector2.zero;
                        rt.offsetMax = Vector2.zero;
                    }
                }
            }

            if (modalBlocker != null)
            {
                // پشتیبانی از بستن پاپ‌آپ ستینگ هنگام کلیک روی پس‌زمینه تیره بیرونی
                Button blockerBtn = modalBlocker.GetComponent<Button>();
                if (blockerBtn == null) blockerBtn = modalBlocker.AddComponent<Button>();
                blockerBtn.transition = Selectable.Transition.None;
                blockerBtn.onClick.RemoveAllListeners();
                blockerBtn.onClick.AddListener(CloseSettings);

                modalBlocker.SetActive(true);
                // قرارگیری مسدودکننده دقیقاً یک لایه پشت سر پاپ‌آپ ستینگ
                modalBlocker.transform.SetSiblingIndex(Mathf.Max(0, transform.GetSiblingIndex()));
                transform.SetAsLastSibling();
            }
        }

        /// <summary>
        /// بازگرداندن دکمه‌های منوی اصلی به حالت عادی در لحظه باز شدن پاپ‌آپ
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

        #endregion

        #region استایل‌دهی دارک‌فانتزی دراپ‌داون‌ها و اسلایدرها (حل باگ ناخوانا بودن فونت سفید)

        /// <summary>
        /// اعمال رنگ‌های تاریک با کنتراست بالا و متن طلایی/سفید روی تمام دراپ‌داون‌ها
        /// </summary>
        private void StyleAllDropdowns()
        {
            StyleDropdown(displayModeDropdown);
            StyleDropdown(resolutionDropdown);
            StyleDropdown(qualityDropdown);

            if (graphicsPanel != null)
            {
                TMP_Dropdown[] allGfxDropdowns = graphicsPanel.GetComponentsInChildren<TMP_Dropdown>(true);
                for (int i = 0; i < allGfxDropdowns.Length; i++)
                {
                    StyleDropdown(allGfxDropdowns[i]);
                }
            }
        }

        private static TMP_FontAsset cachedDefaultFont;

        private TMP_FontAsset GetDefaultFont()
        {
            if (cachedDefaultFont != null) return cachedDefaultFont;

            cachedDefaultFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

            if (cachedDefaultFont == null)
            {
                try
                {
                    if (TMP_Settings.defaultFontAsset != null)
                    {
                        cachedDefaultFont = TMP_Settings.defaultFontAsset;
                    }
                }
                catch { }
            }

            #if UNITY_EDITOR
            if (cachedDefaultFont == null)
            {
                cachedDefaultFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            }
            #endif

            return cachedDefaultFont;
        }

        private void StyleDropdown(TMP_Dropdown dd)
        {
            if (dd == null) return;

            TMP_FontAsset font = GetDefaultFont();

            // ۱. رنگ پس‌زمینه خود کادر دراپ‌داون (مشکی متالیک تیره)
            Image bgImage = dd.GetComponent<Image>();
            if (bgImage != null)
            {
                bgImage.color = new Color(0.08f, 0.08f, 0.12f, 0.95f);
            }

            // ۲. وضعیت‌های رنگی دکمه دراپ‌داون
            ColorBlock cb = dd.colors;
            cb.normalColor = new Color(0.12f, 0.12f, 0.16f, 1f);
            cb.highlightedColor = new Color(0.32f, 0.12f, 0.15f, 1f); // هاله زرشکی هنگام هاور
            cb.pressedColor = new Color(0.50f, 0.15f, 0.18f, 1f);
            cb.selectedColor = new Color(0.20f, 0.15f, 0.20f, 1f);
            cb.colorMultiplier = 1f;
            dd.colors = cb;

            // ۳. رنگ متن انتخاب شده و انتساب قطعی فونت (حل باگ عدم نمایش اعداد و متن)
            if (dd.captionText != null)
            {
                if (dd.captionText.font == null && font != null)
                {
                    dd.captionText.font = font;
                }
                dd.captionText.color = new Color(0.97f, 0.95f, 0.91f, 1f);
                dd.captionText.fontStyle = FontStyles.Bold;
                if (dd.captionText.fontSize < 18f) dd.captionText.fontSize = 20f;
            }

            // ۴. رنگ فلش دراپ‌داون (طلایی گرم)
            Transform arrowTransform = dd.transform.Find("Arrow");
            if (arrowTransform != null)
            {
                Image arrowImg = arrowTransform.GetComponent<Image>();
                if (arrowImg != null)
                {
                    arrowImg.color = new Color(0.95f, 0.80f, 0.45f, 1f);
                }
            }

            // ۵. شخصی‌سازی لیست کشویی (Template)
            if (dd.template != null)
            {
                if (font != null)
                {
                    TMP_Text[] allTemplateTexts = dd.template.GetComponentsInChildren<TMP_Text>(true);
                    for (int i = 0; i < allTemplateTexts.Length; i++)
                    {
                        if (allTemplateTexts[i].font == null) allTemplateTexts[i].font = font;
                    }
                }

                // پس‌زمینه لیست کشویی کاملاً تیره
                Image templateBg = dd.template.GetComponent<Image>();
                if (templateBg != null)
                {
                    templateBg.color = new Color(0.06f, 0.06f, 0.09f, 0.98f);
                }

                Transform viewport = dd.template.Find("Viewport");
                if (viewport != null)
                {
                    Image vpImg = viewport.GetComponent<Image>();
                    if (vpImg != null) vpImg.color = new Color(0.05f, 0.05f, 0.08f, 0.98f);
                }

                // رنگ متن گزینه‌ها در لیست باز شده
                if (dd.itemText != null)
                {
                    if (dd.itemText.font == null && font != null)
                    {
                        dd.itemText.font = font;
                    }
                    dd.itemText.color = new Color(0.93f, 0.93f, 0.96f, 1f);
                }

                // هایلایت گزینه‌ها هنگام رفتن موس روی آن‌ها (قرمز یاقوتی)
                Toggle itemToggle = dd.template.GetComponentInChildren<Toggle>(true);
                if (itemToggle != null)
                {
                    ColorBlock tcb = itemToggle.colors;
                    tcb.normalColor = new Color(0.08f, 0.08f, 0.12f, 0f);
                    tcb.highlightedColor = new Color(0.40f, 0.12f, 0.14f, 0.95f);
                    tcb.pressedColor = new Color(0.60f, 0.15f, 0.18f, 1f);
                    tcb.selectedColor = new Color(0.35f, 0.10f, 0.12f, 0.9f);
                    itemToggle.colors = tcb;

                    Transform checkmark = itemToggle.transform.Find("Item Checkmark");
                    if (checkmark != null)
                    {
                        Image cmImg = checkmark.GetComponent<Image>();
                        if (cmImg != null)
                        {
                            cmImg.color = new Color(0.95f, 0.30f, 0.30f, 1f); // تیک قرمز براق
                        }
                    }
                }
            }
        }

        /// <summary>
        /// استایل‌دهی نوار اسلایدرهای صدا با تم قرمز تیره و طلایی هماهنگ با گرافیک بازی
        /// </summary>
        private void StyleAllSliders()
        {
            StyleSingleSlider(masterVolumeSlider);
            StyleSingleSlider(musicVolumeSlider);
            StyleSingleSlider(sfxVolumeSlider);
        }

        private void StyleSingleSlider(Slider slider)
        {
            if (slider == null) return;

            // ۱. رنگ پس‌زمینه اسلایدر (خاکستری تیره)
            Transform bgTransform = slider.transform.Find("Background");
            if (bgTransform != null)
            {
                Image bg = bgTransform.GetComponent<Image>();
                if (bg != null) bg.color = new Color(0.12f, 0.12f, 0.16f, 0.9f);
            }

            // ۲. رنگ پرشدگی اسلایدر (قرمز خونین نجیب)
            if (slider.fillRect != null)
            {
                Image fill = slider.fillRect.GetComponent<Image>();
                if (fill != null) fill.color = new Color(0.85f, 0.18f, 0.20f, 1f);
            }

            // ۳. دستگیره اسلایدر
            if (slider.handleRect != null)
            {
                Image handle = slider.handleRect.GetComponent<Image>();
                if (handle != null) handle.color = new Color(0.96f, 0.94f, 0.90f, 1f);
            }
        }

        #endregion
    }
}

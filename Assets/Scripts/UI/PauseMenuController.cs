using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HollowHost.UI
{
    /// <summary>
    /// کنترلر مرکزی منوی توقف (Pause Menu)
    /// مدیریت توقف کامل بازی با کلید ESC، فعال/غیرفعال‌سازی پنل، دکمه‌های Resume، Restart و Main Menu،
    /// همراه با تعویض اسپرایت‌ها، انیمیشن هاور و پخش صداهای منو.
    /// </summary>
    public class PauseMenuController : MonoBehaviour
    {
        public static PauseMenuController Instance { get; private set; }

        /// <summary>
        /// آیا بازی هم‌اکنون در وضعیت توقف (Pause) قرار دارد؟
        /// سایر سیستم‌ها (مانند کنترل بازیکن، روح و هوش مصنوعی) با این فلگ از دریافت ورودی متوقف می‌شوند.
        /// </summary>
        public static bool IsPaused { get; set; }

        public static void ResetPauseState()
        {
            IsPaused = false;
            OnPauseStateChanged?.Invoke(false);
        }

        public static event Action<bool> OnPauseStateChanged;

        [Header("پنل توقف")]
        [Tooltip("آبجکت اصلی پنل توقف (در صورت خالی بودن خود این شیء یا pausePanel در نظر گرفته می‌شود)")]
        [SerializeField] private GameObject panelRoot;

        [Tooltip("کامپوننت گروه بصری جهت کنترل نرم و بدون باگ آلفا و کلیک‌پذیری")]
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("دکمه‌های رابط کاربری")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button mainMenuButton;

        [Header("اسپرایت‌های دکمه‌ها (Off / On)")]
        [SerializeField] private Sprite resumeOffSprite;
        [SerializeField] private Sprite resumeOnSprite;
        [SerializeField] private Sprite restartOffSprite;
        [SerializeField] private Sprite restartOnSprite;
        [SerializeField] private Sprite mainMenuOffSprite;
        [SerializeField] private Sprite mainMenuOnSprite;

        [Header("صداهای دکمه‌ها")]
        [SerializeField] private AudioClip hoverSound;
        [SerializeField] private AudioClip clickSound;

        private float previousTimeScale = 1.0f;
        private bool isInitialized = false;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(this);
                return;
            }

            InitializePauseMenu();
        }

        private void Start()
        {
            EnsureInputWatcher();
            // تضمین اولیه پنهان بودن پنل توقف در آغاز بازی
            if (!IsPaused)
            {
                SetPanelVisible(false);
            }
        }

        /// <summary>
        /// راه‌اندازی و کانفیگ خودکار دکمه‌ها، اسپرایت‌ها و صداها
        /// </summary>
        public void InitializePauseMenu()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            if (isInitialized) return;
            isInitialized = true;

            if (panelRoot == null)
            {
                panelRoot = this.gameObject;
            }

            if (panelRoot != null)
            {
                Canvas pauseCanvas = panelRoot.GetComponent<Canvas>();
                if (pauseCanvas == null)
                {
                    pauseCanvas = panelRoot.AddComponent<Canvas>();
                }
                pauseCanvas.overrideSorting = true;
                pauseCanvas.sortingOrder = 32760;

                GraphicRaycaster raycaster = panelRoot.GetComponent<GraphicRaycaster>();
                if (raycaster == null)
                {
                    panelRoot.AddComponent<GraphicRaycaster>();
                }
            }

            if (canvasGroup == null && panelRoot != null)
            {
                canvasGroup = panelRoot.GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                {
                    canvasGroup = panelRoot.AddComponent<CanvasGroup>();
                }
            }

            AutoFindButtonsIfNull();
            AutoLoadSpritesIfNull();
            AutoLoadAudioIfNull();

            // تنظیم دکمه Resume
            if (resumeButton != null)
            {
                resumeButton.onClick.RemoveListener(OnResumeClicked);
                resumeButton.onClick.AddListener(OnResumeClicked);
                SetupButtonHover(resumeButton, resumeOffSprite, resumeOnSprite);
            }

            // تنظیم دکمه Restart
            if (restartButton != null)
            {
                restartButton.onClick.RemoveListener(OnRestartClicked);
                restartButton.onClick.AddListener(OnRestartClicked);
                SetupButtonHover(restartButton, restartOffSprite, restartOnSprite);
            }

            // تنظیم دکمه Main Menu
            if (mainMenuButton != null)
            {
                mainMenuButton.onClick.RemoveListener(OnMainMenuClicked);
                mainMenuButton.onClick.AddListener(OnMainMenuClicked);
                SetupButtonHover(mainMenuButton, mainMenuOffSprite, mainMenuOnSprite);
            }

            // وضعیت اولیه: مخفی
            SetPanelVisible(false);
            IsPaused = false;
        }

        private void AutoFindButtonsIfNull()
        {
            Transform searchParent = panelRoot != null ? panelRoot.transform : transform;
            Button[] allButtons = searchParent.GetComponentsInChildren<Button>(true);

            foreach (var btn in allButtons)
            {
                string bName = btn.name.ToLower();
                Image img = btn.GetComponent<Image>();
                string spriteName = (img != null && img.sprite != null) ? img.sprite.name.ToLower() : "";

                if (resumeButton == null && (bName.Contains("resume") || spriteName.Contains("resume")))
                {
                    resumeButton = btn;
                }
                else if (restartButton == null && (bName.Contains("restart") || spriteName.Contains("restart")))
                {
                    restartButton = btn;
                }
                else if (mainMenuButton == null && (bName.Contains("main") || bName.Contains("menu") || spriteName.Contains("main") || spriteName.Contains("menu")))
                {
                    mainMenuButton = btn;
                }
            }

            // تطبیق بر اساس ترتیب فرزندان در صورت عدم یافتن بر اساس نام
            if (allButtons.Length >= 1 && resumeButton == null) resumeButton = allButtons[0];
            if (allButtons.Length >= 2 && restartButton == null) restartButton = allButtons[1];
            if (allButtons.Length >= 3 && mainMenuButton == null) mainMenuButton = allButtons[2];
        }

        private void AutoLoadSpritesIfNull()
        {
            // اسپرایت‌های Off از روی ایمیج فعلی دکمه‌ها در صورت تهی بودن خوانده می‌شوند
            if (resumeOffSprite == null && resumeButton != null)
            {
                Image img = resumeButton.GetComponent<Image>();
                if (img != null) resumeOffSprite = img.sprite;
            }
            if (restartOffSprite == null && restartButton != null)
            {
                Image img = restartButton.GetComponent<Image>();
                if (img != null) restartOffSprite = img.sprite;
            }
            if (mainMenuOffSprite == null && mainMenuButton != null)
            {
                Image img = mainMenuButton.GetComponent<Image>();
                if (img != null) mainMenuOffSprite = img.sprite;
            }

            // لود اسپرایت‌های On از Resources یا دایرکتوری در ادیتور
            if (resumeOnSprite == null)
            {
                resumeOnSprite = Resources.Load<Sprite>("Sprites/UI/Resume-on");
            }
            if (restartOnSprite == null)
            {
                restartOnSprite = Resources.Load<Sprite>("Sprites/UI/Restart-on");
            }
            if (mainMenuOnSprite == null)
            {
                mainMenuOnSprite = Resources.Load<Sprite>("Sprites/UI/MainMenu-On");
            }

#if UNITY_EDITOR
            if (resumeOnSprite == null)
            {
                resumeOnSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Resume-on.png");
            }
            if (restartOnSprite == null)
            {
                restartOnSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI/Restart-on.png");
            }
            if (mainMenuOnSprite == null)
            {
                var allAssets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/UI/MainMenu-On.png");
                mainMenuOnSprite = allAssets?.OfType<Sprite>().FirstOrDefault();
            }
#endif
        }

        private void AutoLoadAudioIfNull()
        {
            if (hoverSound == null)
            {
                hoverSound = Resources.Load<AudioClip>("Sound/SFX/Hover") ?? Resources.Load<AudioClip>("Audio/Hover");
            }
            if (clickSound == null)
            {
                clickSound = Resources.Load<AudioClip>("Sound/SFX/Click") ?? Resources.Load<AudioClip>("Audio/Click");
            }

#if UNITY_EDITOR
            if (hoverSound == null)
            {
                hoverSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Hover.wav");
            }
            if (clickSound == null)
            {
                clickSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Click.mp3");
            }
#endif
        }

        private void SetupButtonHover(Button btn, Sprite offSp, Sprite onSp)
        {
            if (btn == null) return;

            // غیرفعال‌سازی افکت Color Tint خود یونیتی تا تغییر اسپرایت خالص بماند
            btn.transition = Selectable.Transition.None;

            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.raycastPadding = Vector4.zero;
                if (offSp != null) img.sprite = offSp;
            }

            MenuButtonHover hover = btn.GetComponent<MenuButtonHover>();
            if (hover == null)
            {
                hover = btn.gameObject.AddComponent<MenuButtonHover>();
            }

            hover.SetAutoTrimPadding(false, Vector4.zero);
            hover.SetupSprites(offSp, onSp);
        }

        private void Update()
        {
            if (IsPaused)
            {
                // تضمین قطعی فریز ماندن مقیاس زمان در زمان توقف (جلوگیری از برگرداندن ناخواسته timeScale توسط سایر اسکریپت‌ها یا افکت‌ها)
                if (Time.timeScale != 0f)
                {
                    Time.timeScale = 0f;
                }
            }
        }

        /// <summary>
        /// تشخیص زده شدن دکمه ESC با سیستم ورودی جدید و پشتیبانی از نسخه قدیم
        /// </summary>
        public static bool IsEscapePressed()
        {
            try
            {
#if ENABLE_INPUT_SYSTEM
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    return true;
                }
#endif
            }
            catch { }

            try
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    return true;
                }
            }
            catch { }

            return false;
        }

        /// <summary>
        /// تغییر وضعیت بین توقف و ادامه بازی
        /// </summary>
        public void TogglePause()
        {
            if (IsPaused)
            {
                ResumeGame();
            }
            else
            {
                PauseGame();
            }
        }

        /// <summary>
        /// توقف بازی: فریز کردن زمان دنیا (timeScale = 0)، غیرفعال‌سازی شبیه‌سازی فیزیک، سکوت صداهای دنیا، ظاهر کردن پنل و نمایش نشانگر موس
        /// </summary>
        public void PauseGame()
        {
            if (IsPaused) return;

            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            IsPaused = true;

            // توقف کامل شبیه‌سازی فیزیک دو بعدی
            try
            {
                Physics2D.simulationMode = SimulationMode2D.Script;
            }
            catch { }

            // توقف تمامی صداهای دنیای بازی (صداهای UI به خاطر ignoreListenerPause فعال می‌مانند)
            AudioListener.pause = true;

            SetPanelVisible(true);

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            ResetAllButtonsVisuals();

            OnPauseStateChanged?.Invoke(true);
        }

        /// <summary>
        /// ادامه بازی: محو کردن پنل، فعال‌سازی مجدد فیزیک و صدا، و بازگرداندن مقیاس زمان به حالت عادی
        /// </summary>
        public void ResumeGame()
        {
            if (!IsPaused) return;

            SetPanelVisible(false);

            // بازگردانی کامل شبیه‌سازی فیزیک دو بعدی
            try
            {
                Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
            }
            catch { }

            // وصل مجدد صداهای بازی
            AudioListener.pause = false;

            // اگر در حالت روح قرار داشتیم، زمان دنیا در حالت روح صفر است
            if (HollowHost.Soul.PossessionManager.Instance != null && HollowHost.Soul.PossessionManager.Instance.IsSoulForm)
            {
                Time.timeScale = 0f;
            }
            else
            {
                Time.timeScale = previousTimeScale > 0.001f ? previousTimeScale : 1f;
            }

            IsPaused = false;
            ResetAllButtonsVisuals();

            OnPauseStateChanged?.Invoke(false);
        }

        /// <summary>
        /// رویداد کلیک دکمه Resume: پخش صدا و ادامه بازی
        /// </summary>
        public void OnResumeClicked()
        {
            PlayClickSound();
            ResumeGame();
        }

        /// <summary>
        /// رویداد کلیک دکمه Restart: پخش صدا، پنهان‌سازی پنل، برگرداندن timeScale به 1 و ریسپاون از آخرین چک‌پوینت
        /// </summary>
        public void OnRestartClicked()
        {
            PlayClickSound();
            AudioListener.pause = false;
            try
            {
                Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
            }
            catch { }

            IsPaused = false;
            SetPanelVisible(false);
            Time.timeScale = 1f;

            if (HollowHost.Save.SaveManager.Instance != null)
            {
                HollowHost.Save.SaveManager.Instance.TriggerPlayerDeathAndRespawn();
            }
            else
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        /// <summary>
        /// رویداد کلیک دکمه Main Menu: پخش صدا، برگرداندن timeScale به 1 و بازگشت به صحنه منو (M)
        /// </summary>
        public void OnMainMenuClicked()
        {
            PlayClickSound();
            AudioListener.pause = false;
            try
            {
                Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
            }
            catch { }

            IsPaused = false;
            SetPanelVisible(false);
            Time.timeScale = 1f;

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            // پاک‌سازی پرده‌ها و تمامی کنواس‌های موقت قبل از لود صحنه منو
            SceneTransitionBridge.DismissPersistentBlackCurtain();

            try
            {
                Canvas[] allCanvases = Resources.FindObjectsOfTypeAll<Canvas>();
                foreach (var c in allCanvases)
                {
                    if (c != null && c.gameObject.scene.name == "DontDestroyOnLoad")
                    {
                        Destroy(c.gameObject);
                    }
                }
            }
            catch { }

            string[] blockers = new string[]
            {
                "[SceneTransition_BlackCurtain]",
                "DeathFadeCanvas",
                "[LevelTransition_Canvas]",
                "ScreenPromptCanvas",
                "GothicWarningCanvas",
                "[GothicWarningCanvas]",
                "SettingsModalBlocker",
                "CreditsModalBlocker"
            };

            foreach (var b in blockers)
            {
                GameObject obj = GameObject.Find(b);
                if (obj != null) Destroy(obj);
            }

            try
            {
                if (MenuAudioManager.Instance != null && MenuAudioManager.Instance.gameObject.scene.name == "DontDestroyOnLoad")
                {
                    Destroy(MenuAudioManager.Instance.gameObject);
                }
            }
            catch { }

            SettingsMenuManager.ResetPopupState();

            SceneManager.LoadScene("M");
        }

        private void SetPanelVisible(bool visible)
        {
            if (panelRoot != null)
            {
                if (visible)
                {
                    panelRoot.SetActive(true);
                    Canvas pauseCanvas = panelRoot.GetComponent<Canvas>();
                    if (pauseCanvas == null)
                    {
                        pauseCanvas = panelRoot.AddComponent<Canvas>();
                    }
                    pauseCanvas.overrideSorting = true;
                    pauseCanvas.sortingOrder = 32760;
                    panelRoot.transform.SetAsLastSibling();
                }

                if (canvasGroup != null)
                {
                    canvasGroup.alpha = visible ? 1f : 0f;
                    canvasGroup.interactable = visible;
                    canvasGroup.blocksRaycasts = visible;
                }

                if (!visible)
                {
                    // اگر panelRoot شیء دیگری جز این آبجکت است، غیرفعالش کن؛ در غیر اینصورت با CanvasGroup کنترل می‌شود تا کامپوننت زنده بماند
                    if (panelRoot != this.gameObject)
                    {
                        panelRoot.SetActive(false);
                    }
                }
            }

            // اطمینان از فعال ماندن همیشگی خود کامپوننت کنترلر
            if (!this.gameObject.activeSelf)
            {
                this.gameObject.SetActive(true);
            }
        }

        private void ResetAllButtonsVisuals()
        {
            if (resumeButton != null)
            {
                var h = resumeButton.GetComponent<MenuButtonHover>();
                if (h != null) h.ResetToNormalState();
            }
            if (restartButton != null)
            {
                var h = restartButton.GetComponent<MenuButtonHover>();
                if (h != null) h.ResetToNormalState();
            }
            if (mainMenuButton != null)
            {
                var h = mainMenuButton.GetComponent<MenuButtonHover>();
                if (h != null) h.ResetToNormalState();
            }
        }

        private void PlayClickSound()
        {
            if (MenuAudioManager.Instance != null)
            {
                MenuAudioManager.Instance.PlayClick();
            }
            else if (clickSound != null)
            {
                AudioSource.PlayClipAtPoint(clickSound, Camera.main != null ? Camera.main.transform.position : Vector3.zero);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitBeforeSceneLoad()
        {
            EnsureInputWatcher();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InitAfterSceneLoad()
        {
            EnsureInputWatcher();
        }

        public static void EnsureInputWatcher()
        {
            PauseInputWatcher existing = FindAnyObjectByType<PauseInputWatcher>(FindObjectsInactive.Include);
            if (existing == null)
            {
                GameObject watcherObj = new GameObject("[PauseInputWatcher]");
                watcherObj.AddComponent<PauseInputWatcher>();
                DontDestroyOnLoad(watcherObj);
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            string sceneName = scene.name.ToLower();
            if (sceneName == "m" || sceneName.Contains("menu")) return;

            EnsureInputWatcher();

            var controller = FindAnyObjectByType<PauseMenuController>(FindObjectsInactive.Include);
            if (controller == null)
            {
                controller = LocateAndAttachToPausePanel();
            }

            if (controller != null)
            {
                if (!controller.gameObject.activeInHierarchy)
                {
                    controller.gameObject.SetActive(true);
                }
                controller.InitializePauseMenu();
            }
        }

        public static PauseMenuController LocateAndAttachToPausePanel()
        {
            // جستجو در تمام ریشه‌های صحنه حتی اشیاء غیرفعال
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.isLoaded) return null;

            GameObject[] roots = activeScene.GetRootGameObjects();
            foreach (var root in roots)
            {
                Transform found = FindChildRecursive(root.transform, "pausePanel");
                if (found != null)
                {
                    if (!found.gameObject.activeSelf)
                    {
                        found.gameObject.SetActive(true);
                    }
                    var comp = found.GetComponent<PauseMenuController>();
                    if (comp == null) comp = found.gameObject.AddComponent<PauseMenuController>();
                    return comp;
                }
            }

            return null;
        }

        private static Transform FindChildRecursive(Transform parent, string childName)
        {
            if (parent.name.Equals(childName, StringComparison.OrdinalIgnoreCase))
            {
                return parent;
            }

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform res = FindChildRecursive(parent.GetChild(i), childName);
                if (res != null) return res;
            }

            return null;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                AudioListener.pause = false;
                try
                {
                    Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
                }
                catch { }

                Instance = null;
                IsPaused = false;
            }
        }
    }

    /// <summary>
    /// واچر سبک و دائم‌فعال جهت تشخیص کلید ESC حتی در صورت غیرفعال بودن GameObject پنل توقف
    /// </summary>
    internal class PauseInputWatcher : MonoBehaviour
    {
        private float lastToggleTime = -10f;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            string activeScene = SceneManager.GetActiveScene().name.ToLower();
            if (activeScene == "m" || activeScene.Contains("menu")) return;

            if (PauseMenuController.IsEscapePressed())
            {
                if (Time.unscaledTime - lastToggleTime < 0.25f) return;
                lastToggleTime = Time.unscaledTime;

                PauseMenuController controller = PauseMenuController.Instance;
                if (controller == null)
                {
                    controller = FindAnyObjectByType<PauseMenuController>(FindObjectsInactive.Include);
                    if (controller == null)
                    {
                        controller = PauseMenuController.LocateAndAttachToPausePanel();
                    }
                }

                if (controller != null)
                {
                    if (!controller.gameObject.activeInHierarchy)
                    {
                        controller.gameObject.SetActive(true);
                    }
                    controller.InitializePauseMenu();
                    controller.TogglePause();
                }
            }
        }
    }
}

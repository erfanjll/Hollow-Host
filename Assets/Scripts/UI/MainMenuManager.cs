using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HollowHost.UI
{
    /// <summary>
    /// مدیریت عملکردهای اصلی منو، ترنزیشن محو شدن به رنگ سیاه (Fade To Black) و شروع بازی
    /// </summary>
    public class MainMenuManager : MonoBehaviour
    {
        [Header("تنظیمات صحنه بازی")]
        [Tooltip("نام صحنه‌ای که هنگام زدن Play باید لود شود")]
        [SerializeField] private string gameSceneName = "SampleScene";

        [Header("افکت سیاه شدن صفحه (Fade To Black)")]
        [Tooltip("عکس لایه مشکی (اگر خالی باشد، اسکریپت خودش خودکار در زمان اجرا می‌سازد)")]
        [SerializeField] private Image fadeOverlay;

        [Tooltip("مدت زمان محو شدن آرام صفحه به رنگ سیاه (بر حسب ثانیه)")]
        [Range(0.5f, 5f)]
        [SerializeField] private float fadeDuration = 1.5f;

        [Tooltip("آیا تا پایان کامل صدای ورود به بازی در تاریکی صبر کند؟ (اگر تیک برداشته شود، بلافاصله پس از سیاه شدن صفحه صحنه لود می‌شود)")]
        [SerializeField] private bool waitForAudioToEnd = false;

        [Tooltip("مکث کوتاه در سیاهی پس از پایان فید قبل از لود صحنه (ثانیه)")]
        [Range(0f, 2f)]
        [SerializeField] private float blackHoldDuration = 0.2f;

        [Header("دکمه‌های منو (در صورت خالی بودن به صورت خودکار شناسایی و متصل می‌شوند)")]
        [SerializeField] private Button playButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button exitButton;

        [Header("پنل‌های منو (اختیاری در این مرحله)")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject creditsPanel;

        public static MainMenuManager Instance { get; private set; }

        private bool isStartingGame = false;
        private bool isExiting = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Instance.gameObject != this.gameObject)
                {
                    Destroy(Instance.gameObject);
                }
            }
            Instance = this;

            RestartAndCleanMenuState();
        }

        private void Start()
        {
            RestartAndCleanMenuState();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// ریستارت و تمیزکاری جامع تمام سیستم‌ها، متغیرها، ایونت سیستم و دکمه‌ها در لحظه لود شدن صحنه منو (M)
        /// </summary>
        public void RestartAndCleanMenuState()
        {
            // ۱. تضمین اجرای روان منو روی ۶۰ فریم بر ثانیه
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 1;

            // ۲. ریست قطعی مقیاس زمان، شبیه‌سازی فیزیک، سکوت صدا و وضعیت نشانگر موس
            Time.timeScale = 1f;
            AudioListener.pause = false;
            try
            {
                Physics2D.simulationMode = SimulationMode2D.FixedUpdate;
            }
            catch { }

            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            // ۳. ریست فلگ‌های داخلی اجرای بازی و خروج
            isStartingGame = false;
            isExiting = false;

            // ۴. ریست فلگ‌های استاتیک سایر منوها و پاپ‌آپ‌ها
            PauseMenuController.IsPaused = false;
            SettingsMenuManager.ResetPopupState();

            // ۵. پاک‌سازی کامل اشیاء اضافی و بارهای مزاحم DontDestroyOnLoad و صحنه
            CleanupLeftoverPersistentCanvases();
            CleanupDontDestroyOnLoadOrphans();

            // ۶. تضمین سلامت، فعال بودن و عدم تداخل در EventSystem
            EnsureHealthyEventSystem();

            // ۷. آماده‌سازی و اتصال کد به دکمه‌های اصلی منو و تضمین کلیک‌پذیری
            EnsureButtonsWiredAndInteractive();

            // ۸. اطمینان از مخفی بودن پاپ‌آپ‌ها در ابتدای ورود به منو
            if (settingsPanel != null && settingsPanel.activeSelf)
            {
                settingsPanel.SetActive(false);
            }

            GameObject credits = FindCreditsPanel();
            if (credits != null && credits.activeSelf)
            {
                credits.SetActive(false);
            }

            // ۹. اطمینان از وجود و آماده‌سازی FadeOverlay و فید ملایم به منو
            EnsureFadeOverlayExists();

            if (SceneTransitionBridge.IsCurtainActive)
            {
                SceneTransitionBridge.DismissPersistentBlackCurtain();
                StartCoroutine(FadeInFromBlackRoutine());
            }
            else if (fadeOverlay != null)
            {
                fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
                fadeOverlay.raycastTarget = false;
            }
        }

        private void EnsureHealthyEventSystem()
        {
            var allES = FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            UnityEngine.EventSystems.EventSystem activeSceneES = null;

            foreach (var es in allES)
            {
                if (es == null) continue;
                if (es.gameObject.scene.name == "DontDestroyOnLoad")
                {
                    Destroy(es.gameObject);
                }
                else if (activeSceneES == null && es.gameObject.scene == gameObject.scene)
                {
                    activeSceneES = es;
                }
                else if (es.gameObject.scene == gameObject.scene && es != activeSceneES)
                {
                    Destroy(es.gameObject);
                }
            }

            if (activeSceneES == null)
            {
                GameObject esObj = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                activeSceneES = esObj.GetComponent<UnityEngine.EventSystems.EventSystem>();
            }

            if (activeSceneES != null)
            {
                activeSceneES.gameObject.SetActive(true);
                activeSceneES.enabled = true;
                UnityEngine.EventSystems.EventSystem.current = activeSceneES;

                var inputModule = activeSceneES.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                if (inputModule != null)
                {
                    inputModule.enabled = true;
                    if (inputModule.actionsAsset != null)
                    {
                        inputModule.actionsAsset.Enable();
                    }
                }
            }
        }

        private void EnsureButtonsWiredAndInteractive()
        {
            if (playButton == null) playButton = FindButtonByNameOrTag("play");
            if (playButton != null)
            {
                SetupMenuButton(playButton, OnPlayClicked);
            }

            if (settingsButton == null) settingsButton = FindButtonByNameOrTag("setting");
            if (settingsButton != null)
            {
                SetupMenuButton(settingsButton, OnSettingsClicked);
            }

            if (creditsButton == null) creditsButton = FindButtonByNameOrTag("credit");
            if (creditsButton != null)
            {
                SetupMenuButton(creditsButton, OnCreditsClicked);
            }

            if (exitButton == null) exitButton = FindButtonByNameOrTag("exit", "quit");
            if (exitButton != null)
            {
                SetupMenuButton(exitButton, OnExitClicked);
            }

            ResetAllMenuButtons();
        }

        private Button FindButtonByNameOrTag(params string[] keywords)
        {
            Button[] allButtons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var btn in allButtons)
            {
                if (btn == null) continue;
                string bName = btn.name.ToLower();
                foreach (var kw in keywords)
                {
                    if (bName.Contains(kw.ToLower()))
                    {
                        return btn;
                    }
                }
            }
            return null;
        }

        private void SetupMenuButton(Button btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null) return;

            btn.gameObject.SetActive(true);
            btn.interactable = true;

            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.raycastTarget = true;
            }

            btn.onClick.RemoveListener(action);
            btn.onClick.AddListener(action);

            var hover = btn.GetComponent<MenuButtonHover>();
            if (hover != null)
            {
                hover.ResetToNormalState();
            }
        }

        private void CleanupDontDestroyOnLoadOrphans()
        {
            try
            {
                GameObject temp = new GameObject();
                DontDestroyOnLoad(temp);
                Scene ddolScene = temp.scene;
                Destroy(temp);

                if (ddolScene.isLoaded)
                {
                    GameObject[] roots = ddolScene.GetRootGameObjects();
                    foreach (var root in roots)
                    {
                        if (root == null) continue;
                        string lowerName = root.name.ToLower();

                        if (lowerName.Contains("menu-manager") || root.GetComponent<MainMenuManager>() != null)
                        {
                            if (root != gameObject)
                            {
                                Destroy(root);
                            }
                            continue;
                        }

                        if (root.GetComponent<UnityEngine.EventSystems.EventSystem>() != null)
                        {
                            Destroy(root);
                            continue;
                        }

                        if (lowerName.Contains("blocker") || lowerName.Contains("curtain") || lowerName.Contains("deathfade") || lowerName.Contains("leveltransition"))
                        {
                            Destroy(root);
                            continue;
                        }
                    }
                }
            }
            catch { }
        }

        private void CleanupLeftoverPersistentCanvases()
        {
            // ۱. پاک‌سازی کامل هرگونه Canvas پایدار در DontDestroyOnLoad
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

            // ۲. حذف صریح تمامی پرده‌ها و پاپ‌آپ‌های مسدودکننده احتمالی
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

            foreach (var name in blockers)
            {
                GameObject obj = GameObject.Find(name);
                if (obj != null)
                {
                    Destroy(obj);
                }
            }
        }

        private void ResetAllMenuButtons()
        {
            MenuButtonHover[] allHoverButtons = FindObjectsByType<MenuButtonHover>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var h in allHoverButtons)
            {
                if (h != null)
                {
                    h.ResetToNormalState();
                }
            }
        }

        private IEnumerator FadeInFromBlackRoutine()
        {
            if (fadeOverlay != null)
            {
                fadeOverlay.color = Color.black;
                fadeOverlay.raycastTarget = true;
                float elapsed = 0f;
                float duration = 0.4f;

                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / duration);
                    float smoothT = Mathf.SmoothStep(0f, 1f, t);
                    fadeOverlay.color = new Color(0f, 0f, 0f, 1f - smoothT);
                    yield return null;
                }

                fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
                fadeOverlay.raycastTarget = false;
            }
        }

        private void EnsureFadeOverlayExists()
        {
            if (fadeOverlay == null)
            {
                // جستجو برای پیدا کردن آبجکت موجود
                GameObject existing = GameObject.Find("FadeOverlay");
                if (existing != null)
                {
                    fadeOverlay = existing.GetComponent<Image>();
                }
            }

            if (fadeOverlay == null)
            {
                // ساخت خودکار لایه سیاه تمام صفحه روی بالاترین لایه Canvas
                Canvas canvas = FindAnyObjectByType<Canvas>();
                if (canvas != null)
                {
                    GameObject fadeObj = new GameObject("FadeOverlay", typeof(RectTransform), typeof(Image));
                    fadeObj.transform.SetParent(canvas.transform, false);
                    fadeObj.transform.SetAsLastSibling(); // روی تمام المان‌ها قرار گیرد

                    fadeOverlay = fadeObj.GetComponent<Image>();
                    fadeOverlay.color = new Color(0f, 0f, 0f, 0f); // کاملاً شفاف در ابتدا
                    fadeOverlay.raycastTarget = false;

                    RectTransform rt = fadeOverlay.rectTransform;
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
            }
            else
            {
                fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
                fadeOverlay.raycastTarget = false;
            }
        }

        /// <summary>
        /// عملکرد دکمه Play با افکت محو شدن و انتقال سریع به صحنه بازی
        /// </summary>
        public void OnPlayClicked()
        {
            if (isStartingGame) return;
            isStartingGame = true;

            Debug.Log("<color=green>[MainMenu]</color> دکمه Play فشرده شد! انتقال سریع به بازی...");

            // علامت‌گذاری اینکه ورود به بازی از منوی اصلی انجام می‌شود
            VideoCutsceneManager.SetComingFromMainMenu(true);

            // پخش صدای دراماتیک ورود به بازی
            if (MenuAudioManager.Instance != null)
            {
                MenuAudioManager.Instance.PlayEnterGame();
                MenuAudioManager.Instance.StopMenuMusic();
            }

            // محو شدن تدریجی موزیک منو همگام با تاریک شدن سریع صفحه
            if (Audio.MusicManager.Instance != null)
            {
                Audio.MusicManager.Instance.FadeOutMusic(0.35f);
            }

            StartCoroutine(FadeToBlackAndStartGameRoutine());
        }

        private IEnumerator FadeToBlackAndStartGameRoutine()
        {
            // مسدود کردن کلیک‌های کاربر هنگام ترنزیشن
            if (fadeOverlay != null)
            {
                fadeOverlay.raycastTarget = true;
                fadeOverlay.transform.SetAsLastSibling();
            }

            // ۱. فید سریع و نرم به رنگ مشکی (حدود ۰.۳۵ ثانیه)
            float elapsed = 0f;
            float actualFadeTime = 0.35f;

            while (elapsed < actualFadeTime)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / actualFadeTime);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (fadeOverlay != null)
                {
                    fadeOverlay.color = new Color(0f, 0f, 0f, smoothT);
                }

                yield return null;
            }

            if (fadeOverlay != null)
            {
                fadeOverlay.color = Color.black;
            }

            Debug.Log("<color=green>[MainMenu]</color> در حال بارگذاری سریع صحنه: " + gameSceneName);

            // ایجاد پرده سیاه پایدار بین صحنه‌ای
            SceneTransitionBridge.ShowPersistentBlackCurtain();

            // ۲. لود صحنه بازی به صورت Async
            if (Application.CanStreamedLevelBeLoaded(gameSceneName))
            {
                var asyncOp = SceneManager.LoadSceneAsync(gameSceneName);
                while (!asyncOp.isDone)
                {
                    yield return null;
                }
            }
            else
            {
                Debug.LogWarning($"[MainMenu] صحنه ای با نام '{gameSceneName}' پیدا نشد یا در Build Settings اد نشده است.");
                SceneTransitionBridge.DismissPersistentBlackCurtain();
                isStartingGame = false;
                if (fadeOverlay != null)
                {
                    fadeOverlay.raycastTarget = false;
                    fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
                }
            }
        }

        /// <summary>
        /// عملکرد دکمه Setting
        /// </summary>
        public void OnSettingsClicked()
        {
            Debug.Log("<color=cyan>[MainMenu]</color> دکمه Setting فشرده شد!");
            if (settingsPanel != null)
            {
                settingsPanel.SetActive(true);
            }
        }

        /// <summary>
        /// بستن پنل Setting
        /// </summary>
        public void OnCloseSettingsClicked()
        {
            if (settingsPanel != null)
            {
                settingsPanel.SetActive(false);
            }
        }

        /// <summary>
        /// جستجوی هوشمند برای پیدا کردن آبجکت پاپ‌آپ Credits در صورتی که در اینسپکتور ست نشده باشد
        /// </summary>
        private GameObject FindCreditsPanel()
        {
            if (creditsPanel != null) return creditsPanel;

            // ۱. جستجو برای کامپوننت CreditsPopupManager در صحنه (حتی غیرفعال‌ها)
            CreditsPopupManager popupMgr = FindAnyObjectByType<CreditsPopupManager>(FindObjectsInactive.Include);
            if (popupMgr != null)
            {
                creditsPanel = popupMgr.gameObject;
                return creditsPanel;
            }

            // ۲. جستجو در فرزندان مستقیم Canvas برای آبجکتی که نامش شامل credit باشد ولی دکمه نباشد
            Canvas canvas = FindAnyObjectByType<Canvas>();
            if (canvas != null)
            {
                for (int i = 0; i < canvas.transform.childCount; i++)
                {
                    Transform child = canvas.transform.GetChild(i);
                    string lower = child.name.ToLower();
                    if (lower.Contains("credit") && !lower.Contains("button"))
                    {
                        creditsPanel = child.gameObject;
                        return creditsPanel;
                    }
                }
            }

            // ۳. جستجو بر اساس نام‌های استاندارد
            string[] candidateNames = { "Credits-Popup", "CreditsPopup", "Credits_Popup", "Credits-Panel", "CreditsPanel", "Credits" };
            for (int i = 0; i < candidateNames.Length; i++)
            {
                GameObject obj = GameObject.Find(candidateNames[i]);
                if (obj != null && !obj.name.ToLower().Contains("button"))
                {
                    creditsPanel = obj;
                    return creditsPanel;
                }
            }

            return creditsPanel;
        }

        /// <summary>
        /// عملکرد دکمه Credits همراه با انیمیشن و قابلیت خروج با کلیک بیرون
        /// </summary>
        public void OnCreditsClicked()
        {
            Debug.Log("<color=yellow>[MainMenu]</color> دکمه Credits فشرده شد!");

            // پخش صدای کلیک
            if (MenuAudioManager.Instance != null)
            {
                MenuAudioManager.Instance.PlayClick();
            }

            GameObject panel = FindCreditsPanel();
            if (panel != null)
            {
                // اطمینان از وجود کامپوننت هوشمند CreditsPopupManager روی پاپ‌آپ
                CreditsPopupManager popup = panel.GetComponent<CreditsPopupManager>();
                if (popup == null)
                {
                    popup = panel.AddComponent<CreditsPopupManager>();
                }

                popup.OpenCredits();
            }
            else
            {
                Debug.LogWarning("<color=orange>[MainMenu]</color> آبجکت پاپ‌آپ Credits پیدا نشد! لطفاً مطمئن شوید نام آن شامل Credits-Popup است یا در اینسپکتور به فیلد Credits Panel متصل شده است.");
            }
        }

        /// <summary>
        /// بستن پنل Credits
        /// </summary>
        public void OnCloseCreditsClicked()
        {
            GameObject panel = FindCreditsPanel();
            if (panel != null)
            {
                CreditsPopupManager popup = panel.GetComponent<CreditsPopupManager>();
                if (popup != null)
                {
                    popup.CloseCredits();
                }
                else
                {
                    panel.SetActive(false);
                }
            }
        }

        [Header("تنظیمات خروج از بازی")]
        [Tooltip("تاخیر کوتاه جهت پخش کامل صدای کلیک قبل از بسته شدن بازی (ثانیه)")]
        [SerializeField] private float exitDelay = 0.35f;

        /// <summary>
        /// عملکرد دکمه Exit همراه با پخش کامل صدای کلیک
        /// </summary>
        public void OnExitClicked()
        {
            if (isExiting) return;
            isExiting = true;

            Debug.Log("<color=red>[MainMenu]</color> دکمه Exit فشرده شد! پخش صدای کلیک و سپس خروج...");

            // پخش صدای کلیک
            if (MenuAudioManager.Instance != null)
            {
                MenuAudioManager.Instance.PlayClick();
            }

            StartCoroutine(ExitGameRoutine());
        }

        private IEnumerator ExitGameRoutine()
        {
            // مهلت کوتاه برای شنیده شدن صدای کلیک
            yield return new WaitForSecondsRealtime(exitDelay);

            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }
    }
}

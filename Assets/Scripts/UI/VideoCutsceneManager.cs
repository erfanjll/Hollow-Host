using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using HollowHost.Save;
using HollowHost.Audio;

namespace HollowHost.UI
{
    /// <summary>
    /// مدیریت و پخش کات‌سین ویدیویی در ابتدای صحنه با ترنزیشن فید مشکی کاملاً پیوسته و یکپارچه.
    /// مانع از هرگونه فلش، افت فریم، یا دیده شدن موقت هازاردها، باس و آبجکت‌های بازی حین تعویض سین می‌شود.
    /// همچنین با سیستم چک‌پوینت و ترپ‌ها هماهنگ است و مانع از پخش مجدد کات‌سین با مرگ یا ریسپاون می‌شود.
    /// </summary>
    public class VideoCutsceneManager : MonoBehaviour
    {
        public enum VideoSourceType
        {
            [Tooltip("فایل کلیپ مستقیم در یونیتی (توصیه‌شده - کافیست فیلم را در فیلد Video Clip درگ کنید)")]
            VideoClip,

            [Tooltip("فایل در پوشه StreamingAssets بدون نیاز به فشرده‌سازی یونیتی")]
            StreamingAssetsFile,

            [Tooltip("آدرس مستقیم اینترنتی یا مسیر فایل روی حافظه")]
            DirectUrl
        }

        public enum PostCutsceneAction
        {
            [Tooltip("نمایش و آشکارسازی نرم گیم‌پلی همین صحنه")]
            RevealGameplayInCurrentScene,

            [Tooltip("لود کردن خودکار صحنه بعدی پس از پایان فیلم")]
            LoadNextScene,

            [Tooltip("فقط غیرفعال کردن کات‌سین")]
            DisableOnly
        }

        [Header("تنظیمات صحنه (Scene Configuration)")]
        [Tooltip("نام صحنه‌ای که کات‌سین برای آن در نظر گرفته شده است")]
        [SerializeField] private string targetSceneName = "SampleScene";

        [Tooltip("اگر تیک خورده باشد، فقط در صورتی که نام صحنه با targetSceneName یکی باشد کات‌سین اجرا می‌شود")]
        [SerializeField] private bool matchSceneNameOnly = false;

        [Header("تنظیمات تکرار کات‌سین (Play Once & Respawn Protection)")]
        [Tooltip("کات‌سین فقط یک‌بار در طول بازی یا سشن پخش شود و با مرگ روی ترپ یا لود چک‌پوینت تکرار نشود")]
        [SerializeField] private bool playOnlyOncePerSession = true;

        [Tooltip("اگر بازیکن در حال لود مجدد از چک‌پوینت یا مرگ (مثل ترپ) باشد، کات‌سین اجرا نشود")]
        [SerializeField] private bool bypassOnCheckpointRespawn = true;

        [Tooltip("شناسه اختیاری برای این کات‌سین (خالی = نام صحنه فعال استفاده می‌شود)")]
        [SerializeField] private string cutsceneId = "";

        [Header("مدیریت موزیک و صداهای صحنه در حین کات‌سین")]
        [Tooltip("آیا موزیک متن پس‌زمینه (MusicManager) در حین پخش کات‌سین قطع شود؟")]
        [SerializeField] private bool pauseSceneMusicDuringCutscene = true;

        [Tooltip("آیا سایر AudioSourceهای متفرقه صحنه حین کات‌سین میوت شوند؟")]
        [SerializeField] private bool muteOtherAudioSourcesDuringCutscene = true;

        [Header("منبع ویدیو (Video Source)")]
        [Tooltip("نحوه انتخاب و آدرس‌دهی فیلم کات‌سین")]
        [SerializeField] private VideoSourceType sourceType = VideoSourceType.VideoClip;

        [Tooltip("فایل کلیپ ویدیویی (مثلاً فایل .mp4 در پوشه Assets/Videos/)")]
        [SerializeField] private VideoClip videoClip;

        [Tooltip("نام فایل در پوشه StreamingAssets همراه با پسوند (مثلاً cutscene.mp4)")]
        [SerializeField] private string streamingAssetsFileName = "cutscene.mp4";

        [Tooltip("آدرس مستقیم وب یا فایل در صورت انتخاب DirectUrl")]
        [SerializeField] private string directUrl = "";

        [Header("زمان‌بندی و فید (Fade & Timing)")]
        [Tooltip("مدت زمان ماندن در تاریکی مطلق قبل از شروع وضوح فیلم (ثانیه)")]
        [Range(0f, 3f)]
        [SerializeField] private float blackHoldBeforeFadeIn = 0.35f;

        [Tooltip("مدت زمان محو شدن پرده سیاه و آشکار شدن تصویر ویدیو (Fade In بر حسب ثانیه)")]
        [Range(0.2f, 5f)]
        [SerializeField] private float fadeInDuration = 1.2f;

        [Tooltip("مدت زمان محو شدن ویدیو به رنگ سیاه در پایان (Fade Out بر حسب ثانیه)")]
        [Range(0.2f, 5f)]
        [SerializeField] private float fadeOutDuration = 1.0f;

        [Tooltip("مدت زمان محو شدن پرده سیاه جهت نمایان شدن بازی پس از کات‌سین")]
        [Range(0.2f, 5f)]
        [SerializeField] private float gameRevealFadeDuration = 1.0f;

        [Header("تنظیمات صدا (Audio)")]
        [Tooltip("آیا صدای فیلم پخش شود؟")]
        [SerializeField] private bool playAudio = true;

        [Tooltip("بلندی صدای فیلم")]
        [Range(0f, 1f)]
        [SerializeField] private float volume = 1f;

        [Tooltip("آیا بلندی صدا همگام با فید تصویر به آرامی کم و زیاد شود؟")]
        [SerializeField] private bool fadeAudioWithVideo = true;

        [Header("امکان رد کردن ویدیو (Skip Cutscene)")]
        [Tooltip("آیا بازیکن بتواند با فشردن کلید کات‌سین را رد کند؟")]
        [SerializeField] private bool allowSkip = false;

        [Tooltip("کلیدهای مجاز برای اسکیپ کردن کات‌سین")]
        [SerializeField] private KeyCode[] skipKeys = new KeyCode[] { KeyCode.Space, KeyCode.Escape, KeyCode.Return };

        [Tooltip("آیا متن راهنمای رد کردن فیلم نمایش داده شود؟")]
        [SerializeField] private bool showSkipPrompt = true;

        [Tooltip("متن راهنمای اسکیپ")]
        [SerializeField] private string skipPromptMessage = "Press [Space] to Skip";

        [Header("کنترل آبجکت‌های بازی حین کات‌سین")]
        [Tooltip("آبجکت‌هایی که در زمان پخش ویدیو غیرفعال می‌مانند تا هازارد، باس یا صداهای متفرقه عمل نکنند")]
        [SerializeField] private GameObject[] objectsToDisableDuringCutscene;

        [Tooltip("آبجکت‌هایی که بلافاصله پس از اتمام کات‌سین روشن می‌شوند (مثل پلیر، HUD، دوربین اصلی و...)")]
        [SerializeField] private GameObject[] objectsToEnableAfterCutscene;

        [Header("عملیات پس از پایان فیلم")]
        [SerializeField] private PostCutsceneAction postCutsceneAction = PostCutsceneAction.RevealGameplayInCurrentScene;

        [Tooltip("در صورت انتخاب LoadNextScene نام صحنه بعدی را اینجا بنویسید")]
        [SerializeField] private string nextSceneName = "";

        [Header("رویدادها (Events)")]
        [SerializeField] private UnityEvent onCutsceneStart;
        [SerializeField] private UnityEvent onCutsceneFinished;

        [Header("المان‌های UI (در صورت خالی بودن خودکار ساخته می‌شوند)")]
        [SerializeField] private Canvas cutsceneCanvas;
        [SerializeField] private RawImage videoDisplay;
        [SerializeField] private Image blackOverlay;
        [SerializeField] private VideoPlayer videoPlayer;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private Text skipPromptText;
        [SerializeField] private RenderTexture customRenderTexture;

        public static bool IsCutsceneActive { get; private set; } = false;

        private RenderTexture runtimeRenderTexture;
        private bool isCutsceneRunning = false;
        private bool isSkipping = false;
        private float cutsceneActiveTimer = 0f;
        private Coroutine cutsceneCoroutine;

        // متغیرهای استاتیک جهت رهگیری سشن و جلوگیری از پخش مجدد با مرگ یا ترپ
        private static readonly HashSet<string> playedCutsceneIds = new HashSet<string>();
        private static bool hasPlayedAnyCutsceneInSession = false;
        private static bool isComingFromMainMenu = false;

        private readonly List<AudioSource> mutedAudioSources = new List<AudioSource>();

        public static void SetComingFromMainMenu(bool value)
        {
            isComingFromMainMenu = value;
        }

        public static void ResetCutsceneHistory(string id = null)
        {
            if (string.IsNullOrEmpty(id))
            {
                playedCutsceneIds.Clear();
                hasPlayedAnyCutsceneInSession = false;
            }
            else
            {
                playedCutsceneIds.Remove(id);
                if (playedCutsceneIds.Count == 0)
                {
                    hasPlayedAnyCutsceneInSession = false;
                }
            }
        }

        public const string IntroCutsceneSaveKey = "HasPlayedIntroCutscene";

        /// <summary>
        /// آیا کات‌سین شروع قبلاً پخش شده است؟ (فقط در صورتی بله است که به چک‌پوینت اول رسیده و بازی سیو شده باشد)
        /// </summary>
        public static bool HasSeenIntroCutscene()
        {
            return SaveManager.HasSavedCheckpoint();
        }

        public static void MarkIntroCutsceneSeen()
        {
            PlayerPrefs.SetInt(IntroCutsceneSaveKey, 1);
            PlayerPrefs.Save();
        }

        public static void ClearIntroCutsceneSave()
        {
            PlayerPrefs.DeleteKey(IntroCutsceneSaveKey);
            PlayerPrefs.Save();
            ResetCutsceneHistory();
        }

        private string EffectiveCutsceneId => !string.IsNullOrEmpty(cutsceneId) ? cutsceneId : SceneManager.GetActiveScene().name;

        /// <summary>
        /// بررسی شرایط رد کردن کات‌سین (مرگ توسط ترپ، لود چک‌پوینت، یا پخش مجدد)
        /// </summary>
        private bool ShouldSkipCutscene()
        {
            // قانون طلایی و قطعی: اگر بازیکن هنوز به چک‌پوینت اول نرسیده و هیچ سیوی ندارد،
            // کات‌سین شروع بازی تحت هیچ شرایطی (حتی لود یا ریسپاون) نباید رد (skip) شود!
            if (!SaveManager.HasSavedCheckpoint())
            {
                Debug.Log("<color=green>[VideoCutsceneManager]</color> ورود اولیه بدون سیو چک‌پوینت: پخش کامل کات‌سین شروع الزامی است و تحت هیچ شرایطی رد نمی‌شود.");
                return false;
            }

            // فقط در صورتی که سیو معتبر از چک‌پوینت وجود دارد:
            if (bypassOnCheckpointRespawn && SaveManager.Instance != null && SaveManager.Instance.IsRespawning)
            {
                Debug.Log("<color=yellow>[VideoCutsceneManager]</color> دور زدن کات‌سین: بازیکن در حال ریسپاون از چک‌پوینت است.");
                return true;
            }

            if (isComingFromMainMenu)
            {
                Debug.Log("<color=yellow>[VideoCutsceneManager]</color> دور زدن کات‌سین: بازیکن دارای سیو معتبر چک‌پوینت است و از چک‌پوینت ادامه می‌دهد.");
                return true;
            }

            if (playOnlyOncePerSession && (hasPlayedAnyCutsceneInSession || playedCutsceneIds.Contains(EffectiveCutsceneId)))
            {
                Debug.Log("<color=yellow>[VideoCutsceneManager]</color> دور زدن کات‌سین: این کات‌سین قبلاً در این سشن پخش شده است.");
                return true;
            }

            return true;
        }

        /// <summary>
        /// دور زدن کامل کات‌سین و پاک‌سازی هرگونه پرده سیاه یا تأخیر جهت ادامه فوری گیم‌پلی
        /// </summary>
        private void BypassCutsceneCompletely()
        {
            IsCutsceneActive = false;
            isCutsceneRunning = false;
            isComingFromMainMenu = false;

            // فعال کردن تمام آبجکت‌های گیم‌پلی در صورت غیرفعال بودن
            EnableGameplayObjects();

            // بستن و پنهان کردن تمام المان‌های UI کات‌سین
            if (videoDisplay != null)
            {
                videoDisplay.texture = null;
                videoDisplay.gameObject.SetActive(false);
            }

            if (cutsceneCanvas == null)
            {
                cutsceneCanvas = GetComponentInChildren<Canvas>(true);
            }

            if (blackOverlay == null && cutsceneCanvas != null)
            {
                Transform overlayT = cutsceneCanvas.transform.Find("BlackFadeOverlay");
                if (overlayT != null) blackOverlay = overlayT.GetComponent<Image>();
            }

            if (blackOverlay != null)
            {
                blackOverlay.color = new Color(0f, 0f, 0f, 0f);
                blackOverlay.raycastTarget = false;
                blackOverlay.gameObject.SetActive(false);
            }

            if (cutsceneCanvas != null)
            {
                cutsceneCanvas.gameObject.SetActive(false);
            }

            // برچیدن پرده سیاه مشترک ترنزیشن
            SceneTransitionBridge.DismissPersistentBlackCurtain();

            UnmuteOtherAudioSources();
            if (pauseSceneMusicDuringCutscene && MusicManager.Instance != null)
            {
                MusicManager.Instance.CheckAndPlaySceneMusic();
            }

            // غیرفعال کردن اسکریپت تا مانع یا تداخلی ایجاد نکند
            this.enabled = false;
        }

        private void MuteOtherAudioSources()
        {
            if (!muteOtherAudioSourcesDuringCutscene) return;
            mutedAudioSources.Clear();
            var allSources = FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude);
            for (int i = 0; i < allSources.Length; i++)
            {
                var src = allSources[i];
                if (src == null || src == audioSource) continue;
                if (MusicManager.Instance != null && (src.gameObject == MusicManager.Instance.gameObject || src.transform.IsChildOf(MusicManager.Instance.transform))) continue;
                if (src.isPlaying && !src.mute)
                {
                    src.mute = true;
                    mutedAudioSources.Add(src);
                }
            }
        }

        private void UnmuteOtherAudioSources()
        {
            for (int i = 0; i < mutedAudioSources.Count; i++)
            {
                if (mutedAudioSources[i] != null)
                {
                    mutedAudioSources[i].mute = false;
                }
            }
            mutedAudioSources.Clear();
        }

        private void Awake()
        {
            if (matchSceneNameOnly && !string.IsNullOrEmpty(targetSceneName))
            {
                if (SceneManager.GetActiveScene().name != targetSceneName)
                {
                    return;
                }
            }

            // در صورتی که قرار است کات‌سین رد شود (ریسپاون ترپ / لود چک‌پوینت / پخش مجدد)، فوراً همه چیز غیرفعال شود
            if (ShouldSkipCutscene())
            {
                IsCutsceneActive = false;
                BypassCutsceneCompletely();
                return;
            }

            IsCutsceneActive = true;

            // تضمین مسدودسازی آبجکت‌های مزاحم در فریم اول لود
            DisableGameplayObjectsImmediately();

            // ساخت یا تنظیم ساختار UI کات‌سین و تثبیت پرده سیاه صحنه در فریم اول
            EnsureUIHierarchy();

            if (blackOverlay != null)
            {
                blackOverlay.color = Color.black;
                blackOverlay.gameObject.SetActive(true);
            }
        }

        private void Start()
        {
            if (matchSceneNameOnly && !string.IsNullOrEmpty(targetSceneName))
            {
                if (SceneManager.GetActiveScene().name != targetSceneName)
                {
                    // صحنه تطابق ندارد، پرده سیاه پل را اگر باز مانده ببندیم
                    SceneTransitionBridge.DismissPersistentBlackCurtain();
                    return;
                }
            }

            if (ShouldSkipCutscene())
            {
                IsCutsceneActive = false;
                BypassCutsceneCompletely();
                return;
            }

            IsCutsceneActive = true;

            // ثبت اینکه کات‌سین شروع به پخش شد تا بعد از مرگ روی ترپ یا لود چک‌پوینت دیگر تکرار نشود
            if (playOnlyOncePerSession)
            {
                playedCutsceneIds.Add(EffectiveCutsceneId);
                hasPlayedAnyCutsceneInSession = true;
            }
            isComingFromMainMenu = false;

            // قطع موقت موزیک متن تا کات‌سین با صدای اختصاصی پخش شود
            if (pauseSceneMusicDuringCutscene && MusicManager.Instance != null)
            {
                MusicManager.Instance.StopMusic(0f);
            }

            // میوت موقت سایر منابع صدای محیط
            MuteOtherAudioSources();

            // اکنون که پرده سیاه خود صحنه با آلفای ۱ فعال است، می‌توان پرده سیاه پل را با خیالی آسوده برچید
            SceneTransitionBridge.DismissPersistentBlackCurtain();

            cutsceneCoroutine = StartCoroutine(PlayCutsceneRoutine());
        }

        private bool IsSkipKeyPressed()
        {
#if ENABLE_INPUT_SYSTEM
            try
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    if (kb.spaceKey.wasPressedThisFrame ||
                        kb.escapeKey.wasPressedThisFrame ||
                        kb.enterKey.wasPressedThisFrame ||
                        kb.numpadEnterKey.wasPressedThisFrame)
                    {
                        return true;
                    }
                }
            }
            catch { }
#else
            try
            {
                if (skipKeys != null)
                {
                    for (int i = 0; i < skipKeys.Length; i++)
                    {
                        if (Input.GetKeyDown(skipKeys[i]))
                        {
                            return true;
                        }
                    }
                }
            }
            catch { }
#endif
            return false;
        }

        private void Update()
        {
            // طبق دستور کاربر، کات‌سین شروع تحت هیچ شرایطی اسکیپ نمی‌شود
            if (!allowSkip) return;
            if (!isCutsceneRunning || isSkipping) return;

            cutsceneActiveTimer += Time.unscaledDeltaTime;
            if (cutsceneActiveTimer < 0.5f) return;

            if (IsSkipKeyPressed())
            {
                SkipCutscene();
            }
        }

        private void OnDestroy()
        {
            if (runtimeRenderTexture != null)
            {
                if (runtimeRenderTexture.IsCreated())
                {
                    runtimeRenderTexture.Release();
                }
                Destroy(runtimeRenderTexture);
                runtimeRenderTexture = null;
            }
        }

        /// <summary>
        /// غیرفعال‌سازی سریع آبجکت‌های هازارد/پلیر در فریم اول لود
        /// </summary>
        private void DisableGameplayObjectsImmediately()
        {
            if (objectsToDisableDuringCutscene != null)
            {
                for (int i = 0; i < objectsToDisableDuringCutscene.Length; i++)
                {
                    if (objectsToDisableDuringCutscene[i] != null)
                    {
                        objectsToDisableDuringCutscene[i].SetActive(false);
                    }
                }
            }
        }

        /// <summary>
        /// فعال‌سازی آبجکت‌های مورد نظر پس از پایان نمایش کات‌سین
        /// </summary>
        private void EnableGameplayObjects()
        {
            if (objectsToEnableAfterCutscene != null)
            {
                for (int i = 0; i < objectsToEnableAfterCutscene.Length; i++)
                {
                    if (objectsToEnableAfterCutscene[i] != null)
                    {
                        objectsToEnableAfterCutscene[i].SetActive(true);
                    }
                }
            }

            // همچنین آبجکت‌هایی که غیرفعال شده بودند اگر در لیست فعال‌سازی نباشند فعال شوند
            if (objectsToDisableDuringCutscene != null)
            {
                for (int i = 0; i < objectsToDisableDuringCutscene.Length; i++)
                {
                    if (objectsToDisableDuringCutscene[i] != null)
                    {
                        objectsToDisableDuringCutscene[i].SetActive(true);
                    }
                }
            }
        }

        /// <summary>
        /// ساخت خودکار ساختار UI و لایه‌های کات‌سین در صورتی که در اینسپکتور ست نشده باشند
        /// </summary>
        public void EnsureUIHierarchy()
        {
            // ۱. Canvas کات‌سین
            if (cutsceneCanvas == null)
            {
                cutsceneCanvas = GetComponentInChildren<Canvas>();
            }

            if (cutsceneCanvas == null)
            {
                GameObject canvasObj = new GameObject("CutsceneCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasObj.transform.SetParent(transform, false);

                cutsceneCanvas = canvasObj.GetComponent<Canvas>();
                cutsceneCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                cutsceneCanvas.sortingOrder = 9999; // بالاتر از کل بازی و HUD

                var scaler = canvasObj.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }
            else
            {
                cutsceneCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                cutsceneCanvas.sortingOrder = 9999;
            }

            // ۲. پس‌زمینه مشکی پشت ویدیو (Letterbox / Pillarbox)
            Transform bgTransform = cutsceneCanvas.transform.Find("BlackBackdrop");
            if (bgTransform == null)
            {
                GameObject bgObj = new GameObject("BlackBackdrop", typeof(RectTransform), typeof(Image));
                bgObj.transform.SetParent(cutsceneCanvas.transform, false);
                bgObj.transform.SetAsFirstSibling();

                var bgImg = bgObj.GetComponent<Image>();
                bgImg.color = Color.black;
                bgImg.raycastTarget = true;

                var rt = bgImg.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }

            // ۳. نمایشگر ویدیو (RawImage)
            if (videoDisplay == null)
            {
                videoDisplay = cutsceneCanvas.GetComponentInChildren<RawImage>();
            }

            if (videoDisplay == null)
            {
                GameObject displayObj = new GameObject("VideoDisplay", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                displayObj.transform.SetParent(cutsceneCanvas.transform, false);

                videoDisplay = displayObj.GetComponent<RawImage>();
                videoDisplay.color = Color.white;
                videoDisplay.raycastTarget = false;

                var rt = videoDisplay.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;

                var fitter = displayObj.GetComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fitter.aspectRatio = 16f / 9f;
            }

            // ۴. پرده سیاه فید (Black Overlay)
            if (blackOverlay == null)
            {
                Transform overlayT = cutsceneCanvas.transform.Find("BlackFadeOverlay");
                if (overlayT != null)
                {
                    blackOverlay = overlayT.GetComponent<Image>();
                }
            }

            if (blackOverlay == null)
            {
                GameObject overlayObj = new GameObject("BlackFadeOverlay", typeof(RectTransform), typeof(Image));
                overlayObj.transform.SetParent(cutsceneCanvas.transform, false);
                overlayObj.transform.SetAsLastSibling();

                blackOverlay = overlayObj.GetComponent<Image>();
                blackOverlay.color = Color.black;
                blackOverlay.raycastTarget = true;

                var rt = blackOverlay.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            else
            {
                blackOverlay.transform.SetAsLastSibling();
            }

            // ۵. متن راهنمای اسکیپ (اختیاری)
            if (showSkipPrompt && skipPromptText == null)
            {
                Transform promptT = cutsceneCanvas.transform.Find("SkipPrompt");
                if (promptT != null)
                {
                    skipPromptText = promptT.GetComponent<Text>();
                }
                else
                {
                    GameObject promptObj = new GameObject("SkipPrompt", typeof(RectTransform), typeof(Text));
                    promptObj.transform.SetParent(cutsceneCanvas.transform, false);

                    skipPromptText = promptObj.GetComponent<Text>();
                    skipPromptText.text = skipPromptMessage;
                    Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    if (defaultFont == null) defaultFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                    if (defaultFont == null) defaultFont = Font.CreateDynamicFontFromOSFont("Arial", 18);
                    skipPromptText.font = defaultFont;
                    skipPromptText.fontSize = 20;
                    skipPromptText.alignment = TextAnchor.LowerRight;
                    skipPromptText.color = new Color(1f, 1f, 1f, 0.45f);
                    skipPromptText.raycastTarget = false;

                    var rt = skipPromptText.rectTransform;
                    rt.anchorMin = new Vector2(0.5f, 0f);
                    rt.anchorMax = new Vector2(1f, 0.1f);
                    rt.offsetMin = new Vector2(0f, 20f);
                    rt.offsetMax = new Vector2(-30f, 0f);

                    promptObj.transform.SetSiblingIndex(blackOverlay.transform.GetSiblingIndex());
                }
            }

            // ۶. کامپوننت VideoPlayer و AudioSource
            if (videoPlayer == null)
            {
                videoPlayer = GetComponent<VideoPlayer>();
                if (videoPlayer == null)
                {
                    videoPlayer = gameObject.AddComponent<VideoPlayer>();
                }
            }

            videoPlayer.playOnAwake = false;
            videoPlayer.waitForFirstFrame = true;
            videoPlayer.skipOnDrop = false;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;

            if (playAudio)
            {
                if (audioSource == null)
                {
                    audioSource = GetComponent<AudioSource>();
                    if (audioSource == null)
                    {
                        audioSource = gameObject.AddComponent<AudioSource>();
                    }
                }
                audioSource.playOnAwake = false;
                audioSource.volume = volume;

                videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
                videoPlayer.EnableAudioTrack(0, true);
                videoPlayer.SetTargetAudioSource(0, audioSource);
            }
            else
            {
                videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            }
        }

        /// <summary>
        /// روال اصلی اجرای کات‌سین: آماده‌سازی بدون لرزش، پخش، فیداین از سیاهی، و اتمام نرم
        /// </summary>
        private IEnumerator PlayCutsceneRoutine()
        {
            isCutsceneRunning = true;
            isSkipping = false;

            // ۱. تنظیم منبع ویدیو
            bool hasValidSource = SetupVideoSource();
            if (!hasValidSource)
            {
                Debug.LogWarning("[VideoCutsceneManager] هیچ منبع ویدیویی معتبری ست نشده است! در حال نمایش بازی...");
                yield return StartCoroutine(RevealGameplayDirectlyRoutine());
                yield break;
            }

            // ۲. ایجاد یا اختصاص RenderTexture با ابعاد دقیق
            SetupRenderTexture();

            // ۳. آغاز یا تکمیل فرآیند آماده‌سازی ویدیو
            if (!videoPlayer.isPrepared)
            {
                videoPlayer.Prepare();
            }

            float prepareTimeout = 5.0f;
            float prepareElapsed = 0f;

            while (!videoPlayer.isPrepared && prepareElapsed < prepareTimeout)
            {
                prepareElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!videoPlayer.isPrepared)
            {
                Debug.LogWarning("[VideoCutsceneManager] آماده‌سازی ویدیو به زمان انقضا رسید. در حال ورود به بازی...");
                yield return StartCoroutine(RevealGameplayDirectlyRoutine());
                yield break;
            }

            // به‌روزرسانی ابعاد و Aspect Ratio دقیق پس از آماده‌سازی ویدیو
            UpdateAspectRatio();

            // ۴. آغاز فوری پخش فیلم
            cutsceneActiveTimer = 0f;
            videoPlayer.Play();

            if (playAudio && audioSource != null)
            {
                audioSource.volume = fadeAudioWithVideo ? 0f : volume;
            }

            onCutsceneStart?.Invoke();

            // ۵. فید سریع و نرم از سیاهی به تصویر ویدیو (Fade In سریع ~0.35s)
            float actualFadeIn = Mathf.Min(fadeInDuration, 0.35f);
            float fadeElapsed = 0f;
            while (fadeElapsed < actualFadeIn)
            {
                if (isSkipping) break;

                fadeElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(fadeElapsed / actualFadeIn);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (blackOverlay != null)
                {
                    blackOverlay.color = new Color(0f, 0f, 0f, 1f - smoothT);
                }

                if (fadeAudioWithVideo && playAudio && audioSource != null)
                {
                    audioSource.volume = Mathf.Lerp(0f, volume, smoothT);
                }

                yield return null;
            }

            if (!isSkipping && blackOverlay != null)
            {
                blackOverlay.color = new Color(0f, 0f, 0f, 0f);
            }

            if (playAudio && audioSource != null)
            {
                audioSource.volume = volume;
            }

            // ۶. محاسبه مدت زمان دقیق فیلم
            double targetVideoDuration = 0;
            if (videoClip != null && videoClip.length > 0)
            {
                targetVideoDuration = videoClip.length;
            }
            else if (videoPlayer.length > 0)
            {
                targetVideoDuration = videoPlayer.length;
            }

            if (targetVideoDuration <= 0)
            {
                targetVideoDuration = 56.768; // طول ویدیو Cutscene(1).mp4
            }

            // ۷. اشتراک در رویدادهای رسیدن به انتها و خطای ویدیو
            bool videoReachedEnd = false;
            VideoPlayer.EventHandler onLoopPoint = (vp) =>
            {
                videoReachedEnd = true;
                Debug.Log("<color=green>[VideoCutsceneManager]</color> رویداد loopPointReached ویدیو با موفقیت دریافت شد.");
            };

            VideoPlayer.ErrorEventHandler onError = (vp, msg) =>
            {
                Debug.LogWarning($"[VideoCutsceneManager] هشدار از VideoPlayer: {msg}");
            };

            videoPlayer.loopPointReached += onLoopPoint;
            videoPlayer.errorReceived += onError;

            // ۸. انتظار کامل و پایدار تا اتمام طبیعی فیلم یا زدن کلید اسکیپ
            float fadeOutLeadTime = Mathf.Max(0.2f, fadeOutDuration + 0.05f);
            float maxSafetyTimeout = (float)targetVideoDuration + 6.0f;
            float elapsedRealtime = 0f;
            float stallDuration = 0f;

            while (!videoReachedEnd && !isSkipping && elapsedRealtime < maxSafetyTimeout)
            {
                elapsedRealtime += Time.unscaledDeltaTime;

                // رسیدن زمان پخش به نزدیکی انتهای ویدیو جهت شروع فید خروج نرم
                if (targetVideoDuration > 5.0 && videoPlayer.time > 1.0 && videoPlayer.time >= targetVideoDuration - fadeOutLeadTime)
                {
                    Debug.Log($"<color=green>[VideoCutsceneManager]</color> پایان زمان پخش ({videoPlayer.time:F2}s / {targetVideoDuration:F2}s) - آغاز محو شدن خروج...");
                    break;
                }

                // توقف طولانی و غیرعادی (بیش از ۵ ثانیه سکون پیوسته بعد از شروع پخش)
                if (!videoPlayer.isPlaying && elapsedRealtime > 5.0f && videoPlayer.time > 1.0f)
                {
                    stallDuration += Time.unscaledDeltaTime;
                    if (stallDuration > 5.0f)
                    {
                        Debug.LogWarning("[VideoCutsceneManager] پخش ویدیو بیش از ۵ ثانیه متوقف ماند. خروج خودکار...");
                        break;
                    }
                }
                else
                {
                    stallDuration = 0f;
                }

                yield return null;
            }

            videoPlayer.loopPointReached -= onLoopPoint;
            videoPlayer.errorReceived -= onError;

            // ۹. خاتمه کات‌سین با فید نرم
            yield return StartCoroutine(FinishCutsceneRoutine());
        }

        private bool SetupVideoSource()
        {
            switch (sourceType)
            {
                case VideoSourceType.VideoClip:
                    if (videoClip == null) return false;
                    videoPlayer.source = VideoSource.VideoClip;
                    videoPlayer.clip = videoClip;
                    return true;

                case VideoSourceType.StreamingAssetsFile:
                    string fullPath = System.IO.Path.Combine(Application.streamingAssetsPath, streamingAssetsFileName);
                    if (!System.IO.File.Exists(fullPath))
                    {
                        Debug.LogWarning($"[VideoCutsceneManager] فایل فیلم در مسیر StreamingAssets پیدا نشد: {fullPath}");
                        return false;
                    }
                    videoPlayer.source = VideoSource.Url;
                    videoPlayer.url = fullPath;
                    return true;

                case VideoSourceType.DirectUrl:
                    if (string.IsNullOrEmpty(directUrl)) return false;
                    videoPlayer.source = VideoSource.Url;
                    videoPlayer.url = directUrl;
                    return true;

                default:
                    return false;
            }
        }

        private void SetupRenderTexture()
        {
            if (customRenderTexture != null)
            {
                videoPlayer.targetTexture = customRenderTexture;
                if (videoDisplay != null) videoDisplay.texture = customRenderTexture;
                return;
            }

            int rtWidth = 1920;
            int rtHeight = 1080;

            if (videoClip != null && videoClip.width > 0 && videoClip.height > 0)
            {
                rtWidth = (int)videoClip.width;
                rtHeight = (int)videoClip.height;
            }
            else if (Screen.width > 0 && Screen.height > 0)
            {
                rtWidth = Screen.width;
                rtHeight = Screen.height;
            }

            if (runtimeRenderTexture == null || runtimeRenderTexture.width != rtWidth || runtimeRenderTexture.height != rtHeight)
            {
                if (runtimeRenderTexture != null)
                {
                    runtimeRenderTexture.Release();
                    Destroy(runtimeRenderTexture);
                }

                runtimeRenderTexture = new RenderTexture(rtWidth, rtHeight, 0, RenderTextureFormat.ARGB32);
                runtimeRenderTexture.name = "Cutscene_RenderTexture";
                runtimeRenderTexture.Create();
            }

            videoPlayer.targetTexture = runtimeRenderTexture;
            if (videoDisplay != null)
            {
                videoDisplay.texture = runtimeRenderTexture;
            }
        }

        private void UpdateAspectRatio()
        {
            if (videoDisplay == null) return;

            var fitter = videoDisplay.GetComponent<AspectRatioFitter>();
            if (fitter == null)
            {
                fitter = videoDisplay.gameObject.AddComponent<AspectRatioFitter>();
            }

            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

            float w = (videoPlayer.texture != null) ? videoPlayer.texture.width : 16f;
            float h = (videoPlayer.texture != null) ? videoPlayer.texture.height : 9f;

            if (h > 0)
            {
                fitter.aspectRatio = w / h;
            }
        }

        /// <summary>
        /// اسکیپ کردن کات‌سین توسط کاربر
        /// </summary>
        public void SkipCutscene()
        {
            if (!allowSkip) return;
            if (!isCutsceneRunning || isSkipping) return;
            isSkipping = true;
            Debug.Log("<color=yellow>[VideoCutsceneManager]</color> کات‌سین توسط بازیکن اسکیپ شد.");
        }

        /// <summary>
        /// روال پایان کات‌سین و اجرای عملیات بعدی
        /// </summary>
        private IEnumerator FinishCutsceneRoutine()
        {
            // محو شدن به رنگ مشکی (Fade out to black)
            float fadeElapsed = 0f;
            float initialAlpha = (blackOverlay != null) ? blackOverlay.color.a : 0f;
            float startAudioVol = (audioSource != null) ? audioSource.volume : volume;

            while (fadeElapsed < fadeOutDuration)
            {
                fadeElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(fadeElapsed / fadeOutDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (blackOverlay != null)
                {
                    blackOverlay.color = new Color(0f, 0f, 0f, Mathf.Lerp(initialAlpha, 1f, smoothT));
                }

                if (fadeAudioWithVideo && audioSource != null)
                {
                    audioSource.volume = Mathf.Lerp(startAudioVol, 0f, smoothT);
                }

                yield return null;
            }

            if (blackOverlay != null)
            {
                blackOverlay.color = Color.black;
            }

            // متوقف کردن ویدیو و قطع بافت
            if (videoPlayer != null)
            {
                videoPlayer.Stop();
                videoPlayer.targetTexture = null;
            }

            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
            }

            // خاموش کردن کامل نمایشگر ویدیو، بافت فریم آخر، و پس‌زمینه سیاه قبل از شروع فید به بازی
            // این کار تضمین می‌کند در حین محو شدن پرده سیاه، به هیچ وجه آخرین فریم ویدیو دیده نشود
            if (videoDisplay != null)
            {
                videoDisplay.texture = null;
                videoDisplay.gameObject.SetActive(false);
            }

            if (cutsceneCanvas != null)
            {
                Transform bg = cutsceneCanvas.transform.Find("BlackBackdrop");
                if (bg != null) bg.gameObject.SetActive(false);

                Transform prompt = cutsceneCanvas.transform.Find("SkipPrompt");
                if (prompt != null) prompt.gameObject.SetActive(false);
            }

            if (runtimeRenderTexture != null && runtimeRenderTexture.IsCreated())
            {
                RenderTexture currentActive = RenderTexture.active;
                RenderTexture.active = runtimeRenderTexture;
                GL.Clear(true, true, Color.black);
                RenderTexture.active = currentActive;
            }

            // فعال‌سازی المان‌های بازی
            EnableGameplayObjects();

            // بازگرداندن صداهای محیط و پخش موزیک گیم‌پلی
            UnmuteOtherAudioSources();
            if (pauseSceneMusicDuringCutscene && MusicManager.Instance != null)
            {
                MusicManager.Instance.CheckAndPlaySceneMusic();
            }

            // اجرای عملیات نهایی بر اساس تنظیمات اینسپکتور
            switch (postCutsceneAction)
            {
                case PostCutsceneAction.RevealGameplayInCurrentScene:
                    // محو شدن نرم پرده سیاه و نمایان شدن مستقیم دنیای بازی
                    float revealElapsed = 0f;
                    while (revealElapsed < gameRevealFadeDuration)
                    {
                        revealElapsed += Time.unscaledDeltaTime;
                        float t = Mathf.Clamp01(revealElapsed / gameRevealFadeDuration);
                        float smoothT = Mathf.SmoothStep(0f, 1f, t);

                        if (blackOverlay != null)
                        {
                            blackOverlay.color = new Color(0f, 0f, 0f, 1f - smoothT);
                        }

                        yield return null;
                    }

                    if (blackOverlay != null)
                    {
                        blackOverlay.color = new Color(0f, 0f, 0f, 0f);
                        blackOverlay.raycastTarget = false;
                    }

                    if (cutsceneCanvas != null)
                    {
                        cutsceneCanvas.gameObject.SetActive(false);
                    }
                    break;

                case PostCutsceneAction.LoadNextScene:
                    if (!string.IsNullOrEmpty(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
                    {
                        SceneTransitionBridge.ShowPersistentBlackCurtain();
                        SceneManager.LoadScene(nextSceneName);
                    }
                    else
                    {
                        Debug.LogWarning($"[VideoCutsceneManager] صحنه بعدی '{nextSceneName}' یافت نشد یا در Build Settings نیست.");
                        yield return StartCoroutine(RevealGameplayDirectlyRoutine());
                    }
                    break;

                case PostCutsceneAction.DisableOnly:
                    if (cutsceneCanvas != null)
                    {
                        cutsceneCanvas.gameObject.SetActive(false);
                    }
                    break;
            }

            IsCutsceneActive = false;
            MarkIntroCutsceneSeen();
            isCutsceneRunning = false;

            // بازنشانی کامل تایمر روح جهت شروع بدون تاخیر یا خطر مرگ پس از اتمام کات‌سین
            if (HollowHost.Soul.PossessionManager.Instance != null)
            {
                HollowHost.Soul.PossessionManager.Instance.ResetSoulTimer();
            }

            onCutsceneFinished?.Invoke();
            Debug.Log("<color=green>[VideoCutsceneManager]</color> کات‌سین با موفقیت به پایان رسید و بازی آغاز شد.");
        }

        private IEnumerator RevealGameplayDirectlyRoutine()
        {
            EnableGameplayObjects();
            UnmuteOtherAudioSources();
            if (pauseSceneMusicDuringCutscene && MusicManager.Instance != null)
            {
                MusicManager.Instance.CheckAndPlaySceneMusic();
            }

            if (videoDisplay != null)
            {
                videoDisplay.texture = null;
                videoDisplay.gameObject.SetActive(false);
            }

            if (cutsceneCanvas != null)
            {
                Transform bg = cutsceneCanvas.transform.Find("BlackBackdrop");
                if (bg != null) bg.gameObject.SetActive(false);

                Transform prompt = cutsceneCanvas.transform.Find("SkipPrompt");
                if (prompt != null) prompt.gameObject.SetActive(false);
            }

            if (runtimeRenderTexture != null && runtimeRenderTexture.IsCreated())
            {
                RenderTexture currentActive = RenderTexture.active;
                RenderTexture.active = runtimeRenderTexture;
                GL.Clear(true, true, Color.black);
                RenderTexture.active = currentActive;
            }

            float elapsed = 0f;
            while (elapsed < gameRevealFadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / gameRevealFadeDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (blackOverlay != null)
                {
                    blackOverlay.color = new Color(0f, 0f, 0f, 1f - smoothT);
                }

                yield return null;
            }

            if (blackOverlay != null)
            {
                blackOverlay.color = new Color(0f, 0f, 0f, 0f);
                blackOverlay.raycastTarget = false;
            }

            if (cutsceneCanvas != null)
            {
                cutsceneCanvas.gameObject.SetActive(false);
            }

            isCutsceneRunning = false;
            onCutsceneFinished?.Invoke();
        }
    }
}

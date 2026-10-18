using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using HollowHost.AI;

namespace HollowHost.UI
{
    /// <summary>
    /// مدیریت و اجرای کات‌سین پایان نبرد پس از مرگ یا شکست باس (Boss Defeated Outro Cutscene).
    /// به محض مرگ باس (یا در فاز KnockDown):
    /// ۱. مکث کوتاه جهت مشاهده انیمیشن سقوط یا پیروزی
    /// ۲. محو شدن نرم صفحه به رنگ مشکی (Fade to Black)
    /// ۳. پخش ویدیوی کات‌سین پیروزی با کیفیت بالا و صدای هماهنگ
    /// ۴. بازگشت نرم و پیوسته به منوی اصلی (سین M) یا هر سین دلخواه دیگر بدون حتی یک فریم لرزش یا هازارد
    /// </summary>
    public class BossOutroCutsceneManager : MonoBehaviour
    {
        public enum VideoSourceType
        {
            [Tooltip("فایل کلیپ مستقیم در پروژه (توصیه‌شده - کافیست فیلم را در فیلد Video Clip درگ کنید)")]
            VideoClip,

            [Tooltip("فایل در پوشه StreamingAssets بدون نیاز به فشرده‌سازی")]
            StreamingAssetsFile,

            [Tooltip("آدرس مستقیم فایل یا لینک اینترنتی")]
            DirectUrl
        }

        [Header("تنظیمات باس و تشخیص مرگ (Boss Detection)")]
        [Tooltip("کامپوننت BossAI باس مورد نظر (در صورت خالی بودن خودکار در صحنه پیدا می‌شود)")]
        [SerializeField] private BossAI targetBoss;

        [Tooltip("مدت زمان مکث بعد از شکست باس قبل از شروع فید سیاه (جهت مشاهده انیمیشن افتادن باس به زمین)")]
        [Range(0f, 6f)]
        [SerializeField] private float delayAfterBossDefeated = 2.0f;

        [Tooltip("آیا پلیر در لحظه شکست باس ضدضربه و موقتاً کنترل متوقف شود تا صدمه نخورد؟")]
        [SerializeField] private bool freezeGameplayOnDefeat = true;

        [Header("تنظیمات صحنه‌ها (Scene Routing)")]
        [Tooltip("نام صحنه‌ای که پس از پایان کات‌سین باید لود شود (پیش‌فرض: M)")]
        [SerializeField] private string nextSceneName = "M";

        [Tooltip("نام صحنه‌ای که این کات‌سین برای آن در نظر گرفته شده (مثلاً Amir یا Erfan)")]
        [SerializeField] private string targetSceneName = "Amir";

        [Tooltip("اگر تیک بخورد، فقط در صورتی که نام صحنه با targetSceneName یکی باشد اجرا می‌شود")]
        [SerializeField] private bool matchSceneNameOnly = false;

        [Header("منبع ویدیوی کات‌سین (Video Source)")]
        [SerializeField] private VideoSourceType sourceType = VideoSourceType.VideoClip;

        [Tooltip("فایل فیلم پیروزی/پایان نبرد باس (مثلاً در Assets/Videos/)")]
        [SerializeField] private VideoClip videoClip;

        [Tooltip("نام فایل در پوشه StreamingAssets در صورت انتخاب StreamingAssetsFile")]
        [SerializeField] private string streamingAssetsFileName = "boss_outro.mp4";

        [Tooltip("آدرس مستقیم ویدیو")]
        [SerializeField] private string directUrl = "";

        [Header("زمان‌بندی و فیدها (Fade & Timing)")]
        [Tooltip("مدت زمان محو شدن گیم‌پلی بازی به رنگ مشکی (ثانیه)")]
        [Range(0.2f, 4f)]
        [SerializeField] private float gameplayFadeOutDuration = 1.2f;

        [Tooltip("مدت زمان ماندن در سیاهی مطلق قبل از آغاز ویدیو")]
        [Range(0f, 3f)]
        [SerializeField] private float blackHoldBeforeVideo = 0.5f;

        [Tooltip("مدت زمان آشکار شدن ویدیو از سیاهی (Fade In)")]
        [Range(0.2f, 4f)]
        [SerializeField] private float videoFadeInDuration = 1.0f;

        [Tooltip("مدت زمان محو شدن ویدیو به رنگ سیاه در انتها (Fade Out)")]
        [Range(0.2f, 4f)]
        [SerializeField] private float videoFadeOutDuration = 1.2f;

        [Header("تنظیمات صدا (Audio)")]
        [SerializeField] private bool playAudio = true;
        [Range(0f, 1f)] [SerializeField] private float volume = 1f;
        [SerializeField] private bool fadeAudioWithVideo = true;

        [Tooltip("آیا موزیک زمینه بازی (موزیک باس فایت یا محیط) موقع شروع کات‌سین به نرمی محو شود؟")]
        [SerializeField] private bool fadeOutGameMusic = true;

        [Tooltip("مدت زمان محو شدن نرم موسیقی بازی (ثانیه)")]
        [Range(0.5f, 6f)]
        [SerializeField] private float musicFadeOutDuration = 2.0f;

        [Header("امکان رد کردن ویدیو (Skip)")]
        [SerializeField] private bool allowSkip = true;
        [SerializeField] private KeyCode[] skipKeys = new KeyCode[] { KeyCode.Space, KeyCode.Escape, KeyCode.Return };
        [SerializeField] private bool showSkipPrompt = true;
        [SerializeField] private string skipPromptMessage = "Press [Space] to Skip";

        [Header("کنترل المان‌های بازی")]
        [Tooltip("آبجکت‌هایی که با شکست باس خاموش می‌شوند (مثل HUD خط جان یا موانع محیطی)")]
        [SerializeField] private GameObject[] objectsToHideOnDefeat;

        [Header("رویدادها (Events)")]
        [SerializeField] private UnityEvent onCutsceneStarted;
        [SerializeField] private UnityEvent onCutsceneFinished;

        [Header("المان‌های رابط کاربری (در صورت خالی بودن خودکار ساخته می‌شوند)")]
        [SerializeField] private Canvas cutsceneCanvas;
        [SerializeField] private RawImage videoDisplay;
        [SerializeField] private Image blackOverlay;
        [SerializeField] private VideoPlayer videoPlayer;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private Text skipPromptText;
        [SerializeField] private RenderTexture customRenderTexture;

        private RenderTexture runtimeRenderTexture;
        private bool hasTriggered = false;
        private bool isCutscenePlaying = false;
        private bool isSkipping = false;

        private void Awake()
        {
            if (matchSceneNameOnly && !string.IsNullOrEmpty(targetSceneName))
            {
                if (SceneManager.GetActiveScene().name != targetSceneName)
                {
                    return;
                }
            }

            EnsureUIHierarchy();

            // در شروع بازی، کل Canvas کات‌سین باید کاملاً غیرفعال باشد تا هیچ مانعی برای گیم‌پلی ایجاد نکند
            if (cutsceneCanvas != null)
            {
                cutsceneCanvas.gameObject.SetActive(false);
            }

            if (videoDisplay != null)
            {
                videoDisplay.color = Color.clear;
            }

            if (blackOverlay != null)
            {
                blackOverlay.color = new Color(0f, 0f, 0f, 0f);
                blackOverlay.raycastTarget = false;
            }
        }

        private void OnEnable()
        {
            HookBossEvents();
        }

        private void OnDisable()
        {
            UnhookBossEvents();
        }

        private void Start()
        {
            if (targetBoss == null)
            {
                targetBoss = FindAnyObjectByType<BossAI>();
                HookBossEvents();
            }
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
            // در صورتی که باس در طول بازی دیرتر اسپاون شد، به صورت خودکار شناسایی شود
            if (targetBoss == null && !hasTriggered)
            {
                targetBoss = FindAnyObjectByType<BossAI>();
                if (targetBoss != null)
                {
                    HookBossEvents();
                }
            }

            // چک کردن اسکیپ در حین پخش ویدیو
            if (isCutscenePlaying && allowSkip && !isSkipping)
            {
                if (IsSkipKeyPressed())
                {
                    SkipCutscene();
                }
            }
        }

        private void OnDestroy()
        {
            UnhookBossEvents();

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

        private void HookBossEvents()
        {
            if (targetBoss != null)
            {
                targetBoss.OnBossDefeated -= HandleBossDefeated;
                targetBoss.OnBossDefeated += HandleBossDefeated;
            }
        }

        private void UnhookBossEvents()
        {
            if (targetBoss != null)
            {
                targetBoss.OnBossDefeated -= HandleBossDefeated;
            }
        }

        private void HandleBossDefeated()
        {
            TriggerOutroCutscene();
        }

        /// <summary>
        /// آغاز فرآیند کات‌سین شکست باس (هم به صورت رویداد خودکار و هم قابل فراخوانی دستی از کد یا دکمه اینسپکتور)
        /// </summary>
        public void TriggerOutroCutscene()
        {
            if (hasTriggered) return;
            hasTriggered = true;

            if (matchSceneNameOnly && !string.IsNullOrEmpty(targetSceneName))
            {
                if (SceneManager.GetActiveScene().name != targetSceneName)
                {
                    return;
                }
            }

            Debug.Log("<color=gold>[BossOutroCutscene]</color> رویداد شکست باس دریافت شد! آماده‌سازی برای پخش کات‌سین و بازگشت به سین " + nextSceneName);
            StartCoroutine(BossOutroSequenceRoutine());
        }

        /// <summary>
        /// متوقف کردن سریع ویدیو و رد کردن توسط بازیکن
        /// </summary>
        public void SkipCutscene()
        {
            if (!isCutscenePlaying || isSkipping) return;
            isSkipping = true;
            Debug.Log("<color=yellow>[BossOutroCutscene]</color> بازیکن کات‌سین را رد کرد.");
        }

        private IEnumerator BossOutroSequenceRoutine()
        {
            // ۰. محو شدن آرام و تدریجی موسیقی بازی (موزیک باس فایت یا مرحله)
            if (fadeOutGameMusic && HollowHost.Audio.MusicManager.Instance != null)
            {
                HollowHost.Audio.MusicManager.Instance.FadeOutMusic(musicFadeOutDuration);
            }

            // ۱. مخفی‌سازی آبجکت‌های مزاحم مثل HUD خط سلامت باس
            if (objectsToHideOnDefeat != null)
            {
                for (int i = 0; i < objectsToHideOnDefeat.Length; i++)
                {
                    if (objectsToHideOnDefeat[i] != null)
                    {
                        objectsToHideOnDefeat[i].SetActive(false);
                    }
                }
            }

            // ۲. مکث کوتاه برای اینکه بازیکن صحنه زمین افتادن باس را ببیند
            if (delayAfterBossDefeated > 0f)
            {
                yield return new WaitForSeconds(delayAfterBossDefeated);
            }

            // ۳. فعال‌سازی Canvas و فید آرام صفحه بازی به رنگ مشکی (Fade Gameplay to Black)
            EnsureUIHierarchy();

            if (cutsceneCanvas != null)
            {
                cutsceneCanvas.gameObject.SetActive(true);
            }

            if (videoDisplay != null)
            {
                videoDisplay.color = Color.clear; // پنهان ماندن صفحه نمایش تا زمان آماده شدن کامل ویدیو
            }

            if (blackOverlay != null)
            {
                blackOverlay.gameObject.SetActive(true);
                blackOverlay.raycastTarget = true;
                blackOverlay.color = new Color(0f, 0f, 0f, 0f);

                float fadeElapsed = 0f;
                while (fadeElapsed < gameplayFadeOutDuration)
                {
                    fadeElapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(fadeElapsed / gameplayFadeOutDuration);
                    float smoothT = Mathf.SmoothStep(0f, 1f, t);
                    blackOverlay.color = new Color(0f, 0f, 0f, smoothT);
                    yield return null;
                }

                blackOverlay.color = Color.black;
            }

            // ۴. آماده‌سازی منبع ویدیو
            bool hasValidSource = SetupVideoSource();
            if (!hasValidSource)
            {
                Debug.LogWarning("[BossOutroCutscene] ویدیویی برای پخش یافت نشد! در حال انتقال مستقیم به سین مقصد: " + nextSceneName);
                yield return StartCoroutine(TransitionToNextSceneRoutine());
                yield break;
            }

            SetupRenderTexture();

            // ۵. آماده‌سازی و دی‌کد فریم اول ویدیو در تاریکی مطلق
            videoPlayer.Prepare();
            float prepareTimeout = 6.0f;
            float elapsedPrepare = 0f;

            while (!videoPlayer.isPrepared && elapsedPrepare < prepareTimeout)
            {
                elapsedPrepare += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!videoPlayer.isPrepared)
            {
                Debug.LogWarning("[BossOutroCutscene] آماده‌سازی ویدیو به زمان انقضا رسید. انتقال به سین: " + nextSceneName);
                yield return StartCoroutine(TransitionToNextSceneRoutine());
                yield break;
            }

            UpdateAspectRatio();

            // اکنون که ویدیو آماده پخش شده و زیر پرده سیاه قرار دارد، تصویر را روشن می‌کنیم
            if (videoDisplay != null)
            {
                videoDisplay.color = Color.white;
            }

            // مکث کوتاه در تاریکی
            if (blackHoldBeforeVideo > 0f)
            {
                yield return new WaitForSecondsRealtime(blackHoldBeforeVideo);
            }

            // اطمینان از قطع کامل موزیک بازی قبل از آغاز پخش صدای ویدیو
            if (fadeOutGameMusic && HollowHost.Audio.MusicManager.Instance != null)
            {
                HollowHost.Audio.MusicManager.Instance.StopMusic(0f);
            }

            // ۶. پخش فیلم و صدای مربوطه
            videoPlayer.Play();
            if (playAudio && audioSource != null)
            {
                audioSource.volume = fadeAudioWithVideo ? 0f : volume;
            }

            isCutscenePlaying = true;
            onCutsceneStarted?.Invoke();

            // ۷. فید از سیاهی به ویدیو (Fade In to Video)
            float videoFadeInElapsed = 0f;
            while (videoFadeInElapsed < videoFadeInDuration)
            {
                if (isSkipping) break;

                videoFadeInElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(videoFadeInElapsed / videoFadeInDuration);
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

            // ۸. انتظار کامل برای پایان واقعی ویدیو یا اسکیپ
            double targetVideoDuration = 0;
            if (videoClip != null && videoClip.length > 0)
            {
                targetVideoDuration = videoClip.length;
            }
            else if (videoPlayer.length > 0)
            {
                targetVideoDuration = videoPlayer.length;
            }

            bool videoReachedEnd = false;
            VideoPlayer.EventHandler onLoopPoint = (vp) =>
            {
                videoReachedEnd = true;
            };

            VideoPlayer.ErrorEventHandler onError = (vp, msg) =>
            {
                Debug.LogWarning($"[BossOutroCutscene] هشدار از VideoPlayer: {msg}");
            };

            videoPlayer.loopPointReached += onLoopPoint;
            videoPlayer.errorReceived += onError;

            float fadeOutLeadTime = Mathf.Max(0.2f, videoFadeOutDuration + 0.05f);
            float maxSafetyTimeout = (float)targetVideoDuration > 0 ? (float)targetVideoDuration + 6.0f : 120.0f;
            float elapsedRealtime = 0f;
            float stallDuration = 0f;

            while (!videoReachedEnd && !isSkipping && elapsedRealtime < maxSafetyTimeout)
            {
                elapsedRealtime += Time.unscaledDeltaTime;

                if (targetVideoDuration > 5.0 && videoPlayer.time > 1.0 && videoPlayer.time >= targetVideoDuration - fadeOutLeadTime)
                {
                    break;
                }

                if (!videoPlayer.isPlaying && elapsedRealtime > 5.0f && videoPlayer.time > 1.0f)
                {
                    stallDuration += Time.unscaledDeltaTime;
                    if (stallDuration > 5.0f)
                    {
                        Debug.LogWarning("[BossOutroCutscene] پخش ویدیو بیش از ۵ ثانیه متوقف ماند. خروج خودکار...");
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

            // ۹. محو شدن ویدیو به رنگ مشکی (Fade Out to Black)
            float videoFadeOutElapsed = 0f;
            float currentAlpha = (blackOverlay != null) ? blackOverlay.color.a : 0f;
            float currentAudioVol = (audioSource != null) ? audioSource.volume : volume;

            while (videoFadeOutElapsed < videoFadeOutDuration)
            {
                videoFadeOutElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(videoFadeOutElapsed / videoFadeOutDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (blackOverlay != null)
                {
                    blackOverlay.color = new Color(0f, 0f, 0f, Mathf.Lerp(currentAlpha, 1f, smoothT));
                }

                if (fadeAudioWithVideo && audioSource != null)
                {
                    audioSource.volume = Mathf.Lerp(currentAudioVol, 0f, smoothT);
                }

                yield return null;
            }

            if (blackOverlay != null)
            {
                blackOverlay.color = Color.black;
            }

            if (videoPlayer != null)
            {
                videoPlayer.Stop();
                videoPlayer.targetTexture = null;
            }

            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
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

            isCutscenePlaying = false;
            onCutsceneFinished?.Invoke();

            // پاک‌سازی کامل تمام اطلاعات سیو بازی و پیشرفت مرحله طبق درخواست کاربر
            ClearAllGameSaveData();

            // ۱۰. انتقال کاملاً پیوسته به سین منو (سین M)
            yield return StartCoroutine(TransitionToNextSceneRoutine());
        }

        /// <summary>
        /// پاک‌سازی کلیه فایل‌های ذخیره، پیشرفت‌ها و رکوردها پس از اتمام بازی
        /// </summary>
        private void ClearAllGameSaveData()
        {
            Debug.Log("<color=yellow>[BossOutroCutscene] بازی به پایان رسید! در حال پاک‌سازی کامل کلیه سیوها و بازنشانی بازی...</color>");

            try
            {
                if (HollowHost.Save.SaveManager.Instance != null)
                {
                    HollowHost.Save.SaveManager.Instance.DeleteSaveData();
                }
                else if (System.IO.File.Exists(HollowHost.Save.SaveManager.SaveFilePath))
                {
                    System.IO.File.Delete(HollowHost.Save.SaveManager.SaveFilePath);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[BossOutroCutscene] خطا در پاک کردن فایل سیو: " + ex.Message);
            }

            // پاک کردن کلید کات‌سین شروع بازی تا در شروع دور جدید کات‌سین اول دوباره پخش شود
            VideoCutsceneManager.ClearIntroCutsceneSave();

            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
        }

        private IEnumerator TransitionToNextSceneRoutine()
        {
            string targetMenu = string.IsNullOrEmpty(nextSceneName) ? "M" : nextSceneName;
            Debug.Log("<color=green>[BossOutroCutscene]</color> کات‌سین پایان یافت. در حال انتقال پایدار به منوی اصلی: " + targetMenu);

            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            // پاک‌سازی کنواس‌های مزاحم بازی
            string[] blockers = new string[] { "[SceneTransition_BlackCurtain]", "DeathFadeCanvas", "[LevelTransition_Canvas]", "ScreenPromptCanvas" };
            foreach (var b in blockers)
            {
                GameObject obj = GameObject.Find(b);
                if (obj != null) Destroy(obj);
            }

            // ایجاد پرده سیاه سراسری تا هنگام لود سین M هیچ فریم خالی یا تصویری از گیم‌پلی دیده نشود
            SceneTransitionBridge.ShowPersistentBlackCurtain();

            yield return null;

            if (Application.CanStreamedLevelBeLoaded(targetMenu))
            {
                SceneManager.LoadScene(targetMenu);
            }
            else
            {
                Debug.LogWarning($"[BossOutroCutscene] صحنه مقصد '{targetMenu}' در Build Settings ثبت نشده است!");
                SceneTransitionBridge.DismissPersistentBlackCurtain();
                if (blackOverlay != null)
                {
                    blackOverlay.color = new Color(0f, 0f, 0f, 0f);
                    blackOverlay.raycastTarget = false;
                }
            }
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
                        Debug.LogWarning($"[BossOutroCutscene] فیلم در پوشه StreamingAssets پیدا نشد: {fullPath}");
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
                runtimeRenderTexture.name = "BossOutro_RenderTexture";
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
        /// ساخت یا همگام‌سازی خودکار کلیه المان‌های UI برای کات‌سین
        /// </summary>
        public void EnsureUIHierarchy()
        {
            if (cutsceneCanvas == null)
            {
                cutsceneCanvas = GetComponentInChildren<Canvas>(true);
            }

            if (cutsceneCanvas == null)
            {
                GameObject canvasObj = new GameObject("BossOutroCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasObj.transform.SetParent(transform, false);

                cutsceneCanvas = canvasObj.GetComponent<Canvas>();
                cutsceneCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                cutsceneCanvas.sortingOrder = 9999;

                var scaler = canvasObj.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                canvasObj.SetActive(false); // در زمان بازی کاملاً غیرفعال است
            }
            else
            {
                cutsceneCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                cutsceneCanvas.sortingOrder = 9999;
            }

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

            if (videoDisplay == null)
            {
                videoDisplay = cutsceneCanvas.GetComponentInChildren<RawImage>(true);
            }

            if (videoDisplay == null)
            {
                GameObject displayObj = new GameObject("VideoDisplay", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                displayObj.transform.SetParent(cutsceneCanvas.transform, false);

                videoDisplay = displayObj.GetComponent<RawImage>();
                videoDisplay.color = Color.clear;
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
            else
            {
                videoDisplay.color = Color.clear;
            }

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
                blackOverlay.color = new Color(0f, 0f, 0f, 0f);
                blackOverlay.raycastTarget = false;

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
    }
}

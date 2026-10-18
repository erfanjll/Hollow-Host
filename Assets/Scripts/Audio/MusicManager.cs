using System.Collections;
using UnityEngine;

namespace HollowHost.Audio
{
    public enum MusicLoopMode
    {
        CrossfadeIntoSelf, // فید تدریجی انتهای موزیک به ابتدای همان موزیک با سورس دوم (بسیار نرم و بدون برش)
        VolumeDip,         // محو شدن در انتها و اوج گرفتن ملایم در ابتدای لوپ
        Standard           // لوپ ساده یونیتی بدون فید
    }

    /// <summary>
    /// سیستم جامع مدیریت و پخش موسیقی متن (BGM) بازی با پشتیبانی از:
    /// ۱. فید تدریجی و بدون وقفه هنگام تعویض قطعات (Crossfade).
    /// ۲. فید نرم در ابتدا و انتهای لوپ شدن موزیک (Smooth Looping Fade).
    /// ۳. ماندگاری در تمام صحنه‌ها و مرگ‌ها (DontDestroyOnLoad).
    /// ۴. سوییچ هوشمند بر اساس تریگر بایوم‌ها و هماهنگی با تنظیمات اینسپکتور.
    /// </summary>
    public class MusicManager : MonoBehaviour
    {
        private static MusicManager instance;
        public static MusicManager Instance
        {
            get
            {
                if (instance == null)
                {
#if UNITY_2023_1_OR_NEWER
                    instance = FindAnyObjectByType<MusicManager>();
#else
                    instance = FindObjectOfType<MusicManager>();
#endif
                    if (instance == null)
                    {
                        GameObject go = new GameObject("[MusicManager]");
                        instance = go.AddComponent<MusicManager>();
                        DontDestroyOnLoad(go);
                    }
                }
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitializeMusicManager()
        {
            var mgr = Instance;
            if (mgr != null)
            {
                mgr.CheckAndPlaySceneMusic();
            }
        }

        [Header("تنظیمات کلی ولوم موسیقی (Master Music Volume)")]
        [Range(0f, 1f)]
        [SerializeField] private float masterVolume = 0.60f; // کاهش ۲۰ درصدی صدای موزیک متن نسبت به قبل (۰.۶۰ به جای ۰.۸۰)

        [Header("تنظیمات فید هنگام لوپ شدن (Looping Fade Settings)")]
        [Tooltip("حالت فید شدن در زمان لوپ: CrossfadeIntoSelf انتها را با ابتدای موزیک فید می‌کند")]
        [SerializeField] private MusicLoopMode loopMode = MusicLoopMode.CrossfadeIntoSelf;

        [Tooltip("مدت زمان فید انتها و ابتدای قطعه هنگام رسیدن به پایان برای لوپ (به ثانیه)")]
        [Range(0.5f, 5f)]
        [SerializeField] private float loopFadeDuration = 2.0f;

        [Header("ترک‌های رسمی بازی (Official Game Soundtrack)")]
        [Tooltip("موزیک بایوم ۱ و ۲ (از ابتدای بازی تا انتهای بایوم ۲)")]
        [SerializeField] private AudioClip biome1And2Clip;

        [Tooltip("موزیک بایوم ۳ (مبارزه با باس)")]
        [SerializeField] private AudioClip bossFightClip;

        [Tooltip("موزیک منوی اصلی بازی")]
        [SerializeField] private AudioClip menuMusicClip;

        [Header("موزیک پیش‌فرض شروع بازی (Default Background Music)")]
        [SerializeField] private AudioClip defaultMusicClip;
        [SerializeField] private bool playDefaultOnStart = true;
        [SerializeField] private float defaultMusicFadeDuration = 2.0f;

        [Header("حالت موسیقی روح (Soul Astral Music FX)")]
        [Tooltip("سرعت و پیچ پخش موزیک در حالت روح (کمی اسلو و شناور: مثلاً 0.91 یعنی ۹ درصد آرام‌تر)")]
        [Range(0.80f, 1.0f)]
        [SerializeField] private float soulMusicPitch = 0.91f;

        [Tooltip("فرکانس فیلتر زیر آب (فرکانس‌های بالای این مقدار فیلتر می‌شوند؛ ۲۸۰۰ تا ۳۲۰۰ حس زیر آب ملایم و دلنشین ایجاد می‌کند)")]
        [Range(1500f, 6000f)]
        [SerializeField] private float soulLowPassCutoff = 2900f;

        [Tooltip("میزان رزونانس فیلتر زیر آب")]
        [Range(1.0f, 3.0f)]
        [SerializeField] private float soulLowPassResonanceQ = 1.25f;

        [Tooltip("میزان ریورب در حالت روح (بر حسب mB، مثلاً -1600 ریورب بسیار لطیف و پس‌زمینه است)")]
        [Range(-4000f, -500f)]
        [SerializeField] private float soulReverbRoomLevel = -1600f;

        [Tooltip("مدت زمان ترنزیشن نرم ورود و خروج به حالت صوتی روح (ثانیه)")]
        [Range(0.2f, 2.0f)]
        [SerializeField] private float soulFilterTransitionDuration = 0.65f;

        private AudioLowPassFilter lowPassFilter;
        private AudioReverbFilter reverbFilter;
        private Coroutine soulFilterCoroutine;
        private bool isSoulFilterActive = false;
        private float currentSoulPitch = 1.0f;
        private float currentCutoff = 22000f;

        public bool IsSoulFilterActive => isSoulFilterActive;

        // دو AudioSource مجزا برای امکان کراس‌فید یکپارچه A و B
        private AudioSource sourceA;
        private AudioSource sourceB;
        private bool isSourceAActive = true;

        private Coroutine crossfadeCoroutine;
        private Coroutine loopMonitorCoroutine;
        private Coroutine stopMusicCoroutine;
        private AudioClip currentClip;
        private float currentTrackTargetVolume = 0.8f;
        private bool isLoopTransitioning = false;

        public float MasterVolume
        {
            get => masterVolume;
            set
            {
                masterVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat("HH_MusicVol", masterVolume);
                UpdateActiveSourcesVolume();
            }
        }

        public AudioClip Biome1And2Clip => biome1And2Clip;
        public AudioClip BossFightClip => bossFightClip;
        public AudioClip MenuMusicClip => menuMusicClip;
        public AudioClip CurrentClip => currentClip;
        public bool IsPlaying => (sourceA != null && sourceA.isPlaying) || (sourceB != null && sourceB.isPlaying);

        public void PlayBiomeMusic(float fade = 2.0f) => PlayMusic(biome1And2Clip, loop: true, fadeDuration: fade, volume: masterVolume);
        public void PlayBossMusic(float fade = 2.0f) => PlayMusic(bossFightClip, loop: true, fadeDuration: fade, volume: masterVolume);
        public void PlayMenuMusic(float fade = 1.5f) => PlayMusic(menuMusicClip, loop: true, fadeDuration: fade, volume: masterVolume);
        public void FadeOutMusic(float duration = 1.5f) => StopMusic(duration);

        /// <summary>
        /// پخش یا تغییر نرم قطعه موسیقی با نام فایل یا نام کلیپ ذخیره‌شده
        /// </summary>
        public void PlayMusicByName(string clipName, float fade = 1.5f)
        {
            if (string.IsNullOrEmpty(clipName)) return;

            if (currentClip != null && currentClip.name == clipName && IsPlaying)
            {
                return;
            }

            AutoLoadSoundtrackIfEmpty();

            if (biome1And2Clip != null && biome1And2Clip.name == clipName)
            {
                PlayMusic(biome1And2Clip, loop: true, fadeDuration: fade, volume: masterVolume);
                return;
            }
            if (bossFightClip != null && bossFightClip.name == clipName)
            {
                PlayMusic(bossFightClip, loop: true, fadeDuration: fade, volume: masterVolume);
                return;
            }
            if (menuMusicClip != null && menuMusicClip.name == clipName)
            {
                PlayMusic(menuMusicClip, loop: true, fadeDuration: fade, volume: masterVolume);
                return;
            }

            AudioClip clip = Resources.Load<AudioClip>("Music/" + clipName);
            if (clip != null)
            {
                PlayMusic(clip, loop: true, fadeDuration: fade, volume: masterVolume);
                return;
            }

#if UNITY_EDITOR
            clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/" + clipName + ".mp3");
            if (clip != null)
            {
                PlayMusic(clip, loop: true, fadeDuration: fade, volume: masterVolume);
                return;
            }
#endif
        }

        public void CopyClipsIfMissing(MusicManager other)
        {
            if (other == null) return;
            if (biome1And2Clip == null && other.biome1And2Clip != null) biome1And2Clip = other.biome1And2Clip;
            if (bossFightClip == null && other.bossFightClip != null) bossFightClip = other.bossFightClip;
            if (menuMusicClip == null && other.menuMusicClip != null) menuMusicClip = other.menuMusicClip;
            if (defaultMusicClip == null && other.defaultMusicClip != null) defaultMusicClip = other.defaultMusicClip;
            playDefaultOnStart = other.playDefaultOnStart || playDefaultOnStart;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                instance.CopyClipsIfMissing(this);
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);

            if (PlayerPrefs.HasKey("HH_MasterVol"))
            {
                AudioListener.volume = PlayerPrefs.GetFloat("HH_MasterVol", 1f);
            }

            if (PlayerPrefs.HasKey("HH_MusicVol"))
            {
                float saved = PlayerPrefs.GetFloat("HH_MusicVol", 0.60f);
                masterVolume = (saved >= 0.75f) ? 0.60f : saved;
            }
            else
            {
                masterVolume = 0.60f;
            }

            SetupAudioSources();
            AutoLoadSoundtrackIfEmpty();
        }

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            CheckAndPlaySceneMusic();
        }

        private void Start()
        {
            CheckAndPlaySceneMusic();
        }

        public void CheckAndPlaySceneMusic()
        {
            SetupAudioSources();
            AutoLoadSoundtrackIfEmpty();
            string sName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.ToLower();

            if (sName == "m" || sName.Contains("menu"))
            {
                SetSoulMusicFilter(false, 0f);
                if (menuMusicClip != null && (currentClip != menuMusicClip || !IsPlaying))
                {
                    PlayMusic(menuMusicClip, loop: true, fadeDuration: 1.2f, volume: masterVolume);
                }
            }
            else
            {
                // در صحنه گیم‌پلی (مانند Erfan یا هر صحنه بازی)
                // اگر هنوز موزیک منو روی سیستم مانده یا هیچ ترکی در حال پخش نیست
                bool isMenuMusicActive = (currentClip == menuMusicClip) || (currentClip != null && currentClip.name.ToLower().Contains("menu"));
                if (isMenuMusicActive || (playDefaultOnStart && (currentClip == null || !IsPlaying)))
                {
                    AudioClip targetStart = biome1And2Clip != null ? biome1And2Clip : defaultMusicClip;
                    if (targetStart != null)
                    {
                        PlayMusic(targetStart, loop: true, fadeDuration: defaultMusicFadeDuration, volume: masterVolume);
                        Debug.Log($"<color=green>[MusicManager] Switched from menu to gameplay soundtrack '{targetStart.name}' for scene '{sName}'.</color>");
                    }
                }
            }
        }

        private void AutoLoadSoundtrackIfEmpty()
        {
            if (biome1And2Clip == null)
            {
                biome1And2Clip = Resources.Load<AudioClip>("Music/Biome-1,2");
            }
            if (bossFightClip == null)
            {
                bossFightClip = Resources.Load<AudioClip>("Music/Boss-Fight");
            }
            if (menuMusicClip == null)
            {
                menuMusicClip = Resources.Load<AudioClip>("Music/MenuMusic");
            }
#if UNITY_EDITOR
            if (biome1And2Clip == null)
            {
                biome1And2Clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/Biome-1,2.mp3");
            }
            if (bossFightClip == null)
            {
                bossFightClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/Boss-Fight.mp3");
            }
            if (menuMusicClip == null)
            {
                menuMusicClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/MenuMusic.mp3");
            }
#endif
            if (defaultMusicClip == null)
            {
                defaultMusicClip = biome1And2Clip;
            }
        }

        private void SetupAudioSources()
        {
            if (sourceA == null)
            {
                sourceA = gameObject.AddComponent<AudioSource>();
                sourceA.playOnAwake = false;
                sourceA.spatialBlend = 0f; // 2D Stereo
                sourceA.loop = true;
                sourceA.pitch = currentSoulPitch;
                sourceA.ignoreListenerPause = true;
            }

            if (sourceB == null)
            {
                sourceB = gameObject.AddComponent<AudioSource>();
                sourceB.playOnAwake = false;
                sourceB.spatialBlend = 0f; // 2D Stereo
                sourceB.loop = true;
                sourceB.pitch = currentSoulPitch;
                sourceB.ignoreListenerPause = true;
            }

            SetupFilters();
        }

        private AudioSource ActiveSource => isSourceAActive ? sourceA : sourceB;
        private AudioSource InactiveSource => isSourceAActive ? sourceB : sourceA;

        /// <summary>
        /// پخش موسیقی با فید نرم و امکان تنظیم لوپ و ولوم
        /// </summary>
        public void PlayMusic(AudioClip newClip, bool loop = true, float fadeDuration = 2.0f, float volume = 0.8f)
        {
            if (newClip == null) return;
            SetupAudioSources();

            // اگر همین ترک در حال حاضر در حال پخش است، آن را قطع یا ریست نکن
            if (currentClip == newClip && IsPlaying)
            {
                currentTrackTargetVolume = volume;
                return;
            }

            currentClip = newClip;
            currentTrackTargetVolume = volume;

            if (crossfadeCoroutine != null)
            {
                StopCoroutine(crossfadeCoroutine);
            }
            if (loopMonitorCoroutine != null)
            {
                StopCoroutine(loopMonitorCoroutine);
            }
            if (stopMusicCoroutine != null)
            {
                StopCoroutine(stopMusicCoroutine);
                stopMusicCoroutine = null;
            }

            crossfadeCoroutine = StartCoroutine(CrossfadeRoutine(newClip, loop, fadeDuration, volume));
        }

        private IEnumerator CrossfadeRoutine(AudioClip newClip, bool loop, float fadeDuration, float targetVol)
        {
            AudioSource outgoingSource = ActiveSource;
            isSourceAActive = !isSourceAActive;
            AudioSource incomingSource = ActiveSource;

            incomingSource.clip = newClip;
            incomingSource.time = 0f;
            incomingSource.volume = 0f;
            incomingSource.loop = (loopMode == MusicLoopMode.Standard && loop);
            incomingSource.pitch = currentSoulPitch;
            incomingSource.Play();

            float startOutVol = outgoingSource.isPlaying ? outgoingSource.volume : 0f;
            float finalTargetVol = targetVol * masterVolume;

            float elapsed = 0f;
            fadeDuration = Mathf.Max(0.1f, fadeDuration);

            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeDuration);

                // فید نرم هندسی (Cosine / SmoothStep)
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                incomingSource.volume = Mathf.Lerp(0f, finalTargetVol, smoothT);
                if (outgoingSource.isPlaying)
                {
                    outgoingSource.volume = Mathf.Lerp(startOutVol, 0f, smoothT);
                }

                yield return null;
            }

            incomingSource.volume = finalTargetVol;
            if (outgoingSource.isPlaying)
            {
                outgoingSource.Stop();
                outgoingSource.volume = 0f;
            }

            isLoopTransitioning = false;

            if (loop && loopMode != MusicLoopMode.Standard)
            {
                loopMonitorCoroutine = StartCoroutine(LoopMonitorRoutine());
            }
        }

        /// <summary>
        /// پایش زنده موقعیت زمانی آهنگ برای اعمال فید نرم در انتهای قطعه قبل از رسیدن به نقطه لوپ
        /// </summary>
        private IEnumerator LoopMonitorRoutine()
        {
            while (true)
            {
                AudioSource active = ActiveSource;
                if (active != null && active.isPlaying && active.clip != null && !isLoopTransitioning)
                {
                    float clipLen = active.clip.length;
                    float safeFadeDur = Mathf.Min(loopFadeDuration, clipLen * 0.45f);
                    float triggerTime = clipLen - safeFadeDur;

                    if (active.time >= triggerTime)
                    {
                        isLoopTransitioning = true;
                        if (loopMode == MusicLoopMode.CrossfadeIntoSelf)
                        {
                            yield return StartCoroutine(SelfLoopCrossfadeRoutine(active.clip, safeFadeDur));
                        }
                        else if (loopMode == MusicLoopMode.VolumeDip)
                        {
                            yield return StartCoroutine(SelfLoopVolumeDipRoutine(active, safeFadeDur));
                        }
                    }
                }
                yield return new WaitForSecondsRealtime(0.1f);
            }
        }

        /// <summary>
        /// فید ضربدری خود قطعه به ابتدای همان قطعه روی سورس دیگر (بدون هیچ برش یا پرش ناگهانی)
        /// </summary>
        private IEnumerator SelfLoopCrossfadeRoutine(AudioClip clip, float fadeDur)
        {
            AudioSource outgoing = ActiveSource;
            isSourceAActive = !isSourceAActive;
            AudioSource incoming = ActiveSource;

            incoming.clip = clip;
            incoming.time = 0f;
            incoming.volume = 0f;
            incoming.loop = false;
            incoming.pitch = currentSoulPitch;
            incoming.Play();

            float startOutVol = outgoing.volume;
            float finalTargetVol = currentTrackTargetVolume * masterVolume;

            float elapsed = 0f;
            while (elapsed < fadeDur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeDur);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                incoming.volume = Mathf.Lerp(0f, finalTargetVol, smoothT);
                if (outgoing.isPlaying)
                {
                    outgoing.volume = Mathf.Lerp(startOutVol, 0f, smoothT);
                }
                yield return null;
            }

            incoming.volume = finalTargetVol;
            if (outgoing.isPlaying)
            {
                outgoing.Stop();
                outgoing.volume = 0f;
            }

            isLoopTransitioning = false;
        }

        /// <summary>
        /// فید نرم ولوم به صفر در انتها و اوج‌گیری ملایم از صفر در ابتدا
        /// </summary>
        private IEnumerator SelfLoopVolumeDipRoutine(AudioSource source, float fadeDur)
        {
            float halfFade = fadeDur * 0.5f;
            float targetVol = currentTrackTargetVolume * masterVolume;

            // ۱. فید دان به صفر
            float elapsed = 0f;
            while (elapsed < halfFade)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / halfFade);
                source.volume = Mathf.Lerp(targetVol, 0f, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }

            source.time = 0f;
            if (!source.isPlaying) source.Play();

            // ۲. فید آپ از صفر
            elapsed = 0f;
            while (elapsed < halfFade)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / halfFade);
                source.volume = Mathf.Lerp(0f, targetVol, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }

            source.volume = targetVol;
            isLoopTransitioning = false;
        }

        /// <summary>
        /// متوقف کردن تدریجی موسیقی
        /// </summary>
        public void StopMusic(float fadeOutDuration = 1.5f)
        {
            if (crossfadeCoroutine != null) StopCoroutine(crossfadeCoroutine);
            if (loopMonitorCoroutine != null) StopCoroutine(loopMonitorCoroutine);
            if (stopMusicCoroutine != null) StopCoroutine(stopMusicCoroutine);
            stopMusicCoroutine = StartCoroutine(StopMusicRoutine(fadeOutDuration));
        }

        private IEnumerator StopMusicRoutine(float fadeOutDuration)
        {
            AudioSource srcA = sourceA;
            AudioSource srcB = sourceB;
            float volA = srcA != null ? srcA.volume : 0f;
            float volB = srcB != null ? srcB.volume : 0f;

            float elapsed = 0f;
            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeOutDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (srcA != null && srcA.isPlaying) srcA.volume = Mathf.Lerp(volA, 0f, smoothT);
                if (srcB != null && srcB.isPlaying) srcB.volume = Mathf.Lerp(volB, 0f, smoothT);
                yield return null;
            }

            if (srcA != null) { srcA.Stop(); srcA.volume = 0f; }
            if (srcB != null) { srcB.Stop(); srcB.volume = 0f; }
            currentClip = null;
            stopMusicCoroutine = null;
        }

        private void UpdateActiveSourcesVolume()
        {
            float target = currentTrackTargetVolume * masterVolume;
            if (sourceA != null && sourceA.isPlaying && !isLoopTransitioning) sourceA.volume = target;
            if (sourceB != null && sourceB.isPlaying && !isLoopTransitioning) sourceB.volume = target;
        }

        #region Soul Astral Underwater & Slowdown FX
        private void SetupFilters()
        {
            if (lowPassFilter == null)
            {
                lowPassFilter = GetComponent<AudioLowPassFilter>();
                if (lowPassFilter == null)
                {
                    lowPassFilter = gameObject.AddComponent<AudioLowPassFilter>();
                }
                lowPassFilter.cutoffFrequency = currentCutoff;
                lowPassFilter.lowpassResonanceQ = soulLowPassResonanceQ;
                lowPassFilter.enabled = isSoulFilterActive;
            }

            if (reverbFilter == null)
            {
                reverbFilter = GetComponent<AudioReverbFilter>();
                if (reverbFilter == null)
                {
                    reverbFilter = gameObject.AddComponent<AudioReverbFilter>();
                }
                ConfigureSoulReverbParameters(reverbFilter);
                reverbFilter.enabled = isSoulFilterActive;
            }
        }

        private void ConfigureSoulReverbParameters(AudioReverbFilter rf)
        {
            if (rf == null) return;
            rf.reverbPreset = AudioReverbPreset.User;
            rf.dryLevel = 0f; // صدای اصلی موزیک ۱۰۰٪ شفاف باقی می‌ماند
            rf.room = soulReverbRoomLevel;
            rf.roomHF = soulReverbRoomLevel - 200f;
            rf.decayTime = 1.6f;
            rf.decayHFRatio = 0.6f;
            rf.reflectionsLevel = -1800f;
            rf.reverbLevel = -1500f;
        }

        /// <summary>
        /// فعال یا غیرفعال‌سازی افکت رویایی/زیر آب و اسلو شدن بسیار ملایم موزیک متن در حالت روح
        /// </summary>
        public void SetSoulMusicFilter(bool enable, float transitionDuration = -1f)
        {
            if (transitionDuration < 0f) transitionDuration = soulFilterTransitionDuration;
            isSoulFilterActive = enable;

            SetupFilters();

            if (soulFilterCoroutine != null)
            {
                StopCoroutine(soulFilterCoroutine);
            }
            soulFilterCoroutine = StartCoroutine(SoulFilterTransitionRoutine(enable, transitionDuration));
        }

        private IEnumerator SoulFilterTransitionRoutine(bool targetSoulState, float duration)
        {
            SetupFilters();

            if (targetSoulState)
            {
                ConfigureSoulReverbParameters(reverbFilter);
                if (lowPassFilter != null)
                {
                    lowPassFilter.lowpassResonanceQ = soulLowPassResonanceQ;
                    lowPassFilter.enabled = true;
                }
                if (reverbFilter != null)
                {
                    reverbFilter.enabled = true;
                }
            }

            float startPitch = sourceA != null ? sourceA.pitch : currentSoulPitch;
            float targetPitch = targetSoulState ? soulMusicPitch : 1.0f;

            float startCutoff = (lowPassFilter != null && lowPassFilter.enabled) ? lowPassFilter.cutoffFrequency : (targetSoulState ? 22000f : soulLowPassCutoff);
            float targetCutoff = targetSoulState ? soulLowPassCutoff : 22000f;

            float elapsed = 0f;
            duration = Mathf.Max(0.05f, duration);

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                currentSoulPitch = Mathf.Lerp(startPitch, targetPitch, smoothT);
                currentCutoff = Mathf.Lerp(startCutoff, targetCutoff, smoothT);

                if (sourceA != null) sourceA.pitch = currentSoulPitch;
                if (sourceB != null) sourceB.pitch = currentSoulPitch;
                if (lowPassFilter != null) lowPassFilter.cutoffFrequency = currentCutoff;

                yield return null;
            }

            currentSoulPitch = targetPitch;
            currentCutoff = targetCutoff;

            if (sourceA != null) sourceA.pitch = targetPitch;
            if (sourceB != null) sourceB.pitch = targetPitch;
            if (lowPassFilter != null) lowPassFilter.cutoffFrequency = targetCutoff;

            if (!targetSoulState)
            {
                if (lowPassFilter != null) lowPassFilter.enabled = false;
                if (reverbFilter != null) reverbFilter.enabled = false;
            }

            soulFilterCoroutine = null;
        }
        #endregion
    }
}

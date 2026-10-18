using UnityEngine;

namespace HollowHost.UI
{
    /// <summary>
    /// مدیریت مرکزی صداهای رابط کاربری منو و تفکیک حرفه‌ای افکت‌های صوتی (SFX) و موزیک (Music)
    /// </summary>
    public class MenuAudioManager : MonoBehaviour
    {
        private static MenuAudioManager _instance;
        public static MenuAudioManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<MenuAudioManager>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("MenuAudioManager");
                        _instance = go.AddComponent<MenuAudioManager>();
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        [Header("فایل‌های صوتی منو")]
        [Tooltip("صدای حرکت موس روی دکمه‌ها (Hover.wav)")]
        [SerializeField] private AudioClip hoverSound;

        [Tooltip("صدای کلیک روی دکمه‌های معمولی مثل Setting, Credits, Exit (Click.mp3)")]
        [SerializeField] private AudioClip clickSound;

        [Tooltip("صدای ورود به بازی با فشردن Play (Enter-Play.wav)")]
        [SerializeField] private AudioClip enterPlaySound;

        [Header("تنظیمات ولوم افکت‌های صوتی (SFX Volume)")]
        [Range(0f, 1f)]
        [SerializeField] private float sfxVolume = 1f;

        [Header("تنظیمات ولوم موزیک متن (Music Volume)")]
        [Range(0f, 1f)]
        [SerializeField] private float musicVolume = 0.60f;

        [Header("پخش موزیک پس‌زمینه (اختیاری)")]
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioClip backgroundMusic;

        private AudioSource sfxAudioSource;

        /// <summary>
        /// پراپرتی تغییر ولوم افکت‌های صوتی (SFX) به صورت زنده و ذخیره در تنظیمات
        /// </summary>
        public float SFXVolume
        {
            get => sfxVolume;
            set
            {
                sfxVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat("HH_SFXVol", sfxVolume);
            }
        }

        /// <summary>
        /// پراپرتی تغییر ولوم موزیک متن (Music) به صورت زنده و ذخیره در تنظیمات
        /// </summary>
        public float MusicVolume
        {
            get => musicVolume;
            set
            {
                musicVolume = Mathf.Clamp01(value);
                if (musicSource != null)
                {
                    musicSource.volume = musicVolume;
                }
                if (Audio.MusicManager.Instance != null)
                {
                    Audio.MusicManager.Instance.MasterVolume = musicVolume;
                }
                PlayerPrefs.SetFloat("HH_MusicVol", musicVolume);
            }
        }

        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
            }
            else if (_instance != this)
            {
                // اگر نمونه قدیمی از صحنه‌های قبل مانده باشد، شیء قدیمی را حذف کرده و این نمونه صحنه را فعال می‌کنیم
                if (_instance.gameObject != this.gameObject)
                {
                    Destroy(_instance.gameObject);
                }
                _instance = this;
            }

            // لود مقادیر ذخیره شده ولوم از قبل
            sfxVolume = PlayerPrefs.GetFloat("HH_SFXVol", 1f);
            float savedMusic = PlayerPrefs.GetFloat("HH_MusicVol", 0.60f);
            musicVolume = (savedMusic >= 0.75f) ? 0.60f : savedMusic;

            // ساخت یا دریافت AudioSource افکت‌های صوتی (SFX)
            sfxAudioSource = GetComponent<AudioSource>();
            if (sfxAudioSource == null)
            {
                sfxAudioSource = gameObject.AddComponent<AudioSource>();
            }

            sfxAudioSource.playOnAwake = false;
            sfxAudioSource.spatialBlend = 0f; // صدای کاملاً دوبعدی (2D UI)
            sfxAudioSource.ignoreListenerPause = true;

            // راه‌اندازی سورس موزیک در صورت وجود
            SetupMusicSource();

            AutoLoadAudioClipsIfEmpty();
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
            string sName = scene.name.ToLower();
            if (sName != "m" && !sName.Contains("menu"))
            {
                StopMenuMusic();
            }
        }

        /// <summary>
        /// قطع قطعی موزیک منو در صورت فعال بودن
        /// </summary>
        public void StopMenuMusic()
        {
            if (musicSource != null && musicSource.isPlaying)
            {
                musicSource.Stop();
            }
        }

        private void SetupMusicSource()
        {
            string sName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.ToLower();
            if (sName != "m" && !sName.Contains("menu"))
            {
                StopMenuMusic();
                return;
            }

            if (Audio.MusicManager.Instance != null)
            {
                Audio.MusicManager.Instance.PlayMenuMusic(1.5f);
                return;
            }

            if (musicSource == null)
            {
                // ساخت یک AudioSource مجزا مخصوص موزیک تا با افکت‌های صوتی تداخل نکند
                GameObject musicObj = new GameObject("MusicSource");
                musicObj.transform.SetParent(transform);
                musicSource = musicObj.AddComponent<AudioSource>();
                musicSource.loop = true;
                musicSource.spatialBlend = 0f;
                musicSource.volume = musicVolume;
            }

            if (backgroundMusic != null && !musicSource.isPlaying)
            {
                musicSource.clip = backgroundMusic;
                musicSource.Play();
            }
        }

        private void AutoLoadAudioClipsIfEmpty()
        {
            if (hoverSound == null)
            {
                hoverSound = Resources.Load<AudioClip>("Sound/SFX/Hover") ?? Resources.Load<AudioClip>("Audio/Hover");
            }
            if (clickSound == null)
            {
                clickSound = Resources.Load<AudioClip>("Sound/SFX/Click") ?? Resources.Load<AudioClip>("Audio/Click");
            }
            if (enterPlaySound == null)
            {
                enterPlaySound = Resources.Load<AudioClip>("Sound/SFX/Enter-Play") ?? Resources.Load<AudioClip>("Audio/Enter-Play");
            }

            #if UNITY_EDITOR
            if (hoverSound == null)
            {
                hoverSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/Hover.wav");
            }
            if (clickSound == null)
            {
                clickSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/Click.mp3");
            }
            if (enterPlaySound == null)
            {
                enterPlaySound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/Enter-Play.wav");
            }
            #endif
        }

        private float lastClickTime = -1f;
        private float lastHoverTime = -1f;

        /// <summary>
        /// پخش صدای هاور دکمه‌ها با احتساب ولوم SFX و جلوگیری از پخش چندباره
        /// </summary>
        public void PlayHover()
        {
            if (Time.unscaledTime - lastHoverTime < 0.04f) return;
            lastHoverTime = Time.unscaledTime;
            PlayClip(hoverSound);
        }

        /// <summary>
        /// پخش صدای کلیک دکمه‌ها با دیبانسر ضد تکرار (جلوگیری قطعی از پخش ۲ بار صدای کلیک)
        /// </summary>
        public void PlayClick()
        {
            if (Time.unscaledTime - lastClickTime < 0.08f) return;
            lastClickTime = Time.unscaledTime;
            PlayClip(clickSound);
        }

        /// <summary>
        /// پخش صدای دراماتیک ورود به بازی (Play) با آبجکت موقت جهت ادامه پخش در حین تغییر صحنه
        /// </summary>
        public void PlayEnterGame()
        {
            if (enterPlaySound != null)
            {
                try
                {
                    GameObject tempAudio = new GameObject("[TempEnterPlayAudio]");
                    AudioSource src = tempAudio.AddComponent<AudioSource>();
                    src.clip = enterPlaySound;
                    src.volume = sfxVolume;
                    src.spatialBlend = 0f;
                    src.ignoreListenerPause = true;
                    src.Play();
                    DontDestroyOnLoad(tempAudio);
                    Destroy(tempAudio, enterPlaySound.length + 0.5f);
                }
                catch
                {
                    PlayClip(enterPlaySound);
                }
            }
            else
            {
                PlayClip(enterPlaySound);
            }
        }

        /// <summary>
        /// دریافت طول مدت زمان صدای Enter Play برای ایجاد ترنزیشن تمیز
        /// </summary>
        public float GetEnterPlayDuration()
        {
            return enterPlaySound != null ? enterPlaySound.length : 6.75f;
        }

        private void PlayClip(AudioClip clip)
        {
            if (clip != null && sfxAudioSource != null)
            {
                sfxAudioSource.PlayOneShot(clip, sfxVolume);
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }
    }
}

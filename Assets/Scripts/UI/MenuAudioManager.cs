using UnityEngine;

namespace HollowHost.UI
{
    /// <summary>
    /// مدیریت مرکزی صداهای رابط کاربری منو (هاور، کلیک و شروع بازی)
    /// </summary>
    public class MenuAudioManager : MonoBehaviour
    {
        public static MenuAudioManager Instance { get; private set; }

        [Header("فایل‌های صوتی منو")]
        [Tooltip("صدای حرکت موس روی دکمه‌ها (Hover.wav)")]
        [SerializeField] private AudioClip hoverSound;

        [Tooltip("صدای کلیک روی دکمه‌های معمولی مثل Setting, Credits, Exit (Click.mp3)")]
        [SerializeField] private AudioClip clickSound;

        [Tooltip("صدای ورود به بازی با فشردن Play (Enter-Play.wav)")]
        [SerializeField] private AudioClip enterPlaySound;

        [Header("تنظیمات ولوم")]
        [Range(0f, 1f)]
        [SerializeField] private float sfxVolume = 1f;

        private AudioSource audioSource;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject); // تضمین عدم قطع شدن صدا در حین لود شدن صحنه‌ها
            }
            else
            {
                Destroy(gameObject);
                return;
            }

            // ساخت یا دریافت AudioSource دوبعدی برای تضمین کیفیت صدا بدون تداخل موقعیت مکانی
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }

            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f; // صدای کاملاً دوبعدی (2D UI)

            AutoLoadAudioClipsIfEmpty();
        }

        private void AutoLoadAudioClipsIfEmpty()
        {
            if (hoverSound == null)
            {
                hoverSound = Resources.Load<AudioClip>("Audio/Hover");
            }
            if (clickSound == null)
            {
                clickSound = Resources.Load<AudioClip>("Audio/Click");
            }
            if (enterPlaySound == null)
            {
                enterPlaySound = Resources.Load<AudioClip>("Audio/Enter-Play");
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

        /// <summary>
        /// پخش صدای هاور دکمه‌ها
        /// </summary>
        public void PlayHover()
        {
            PlayClip(hoverSound);
        }

        /// <summary>
        /// پخش صدای کلیک دکمه‌های ۳ گانه (Setting, Credits, Exit)
        /// </summary>
        public void PlayClick()
        {
            PlayClip(clickSound);
        }

        /// <summary>
        /// پخش صدای دراماتیک ورود به بازی (Play)
        /// </summary>
        public void PlayEnterGame()
        {
            PlayClip(enterPlaySound);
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
            if (clip != null && audioSource != null)
            {
                audioSource.PlayOneShot(clip, sfxVolume);
            }
        }
    }
}

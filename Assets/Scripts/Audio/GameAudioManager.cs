using System.Collections.Generic;
using UnityEngine;

namespace HollowHost.Audio
{
    public enum HostCharacterType
    {
        Ran,
        Javelin,
        Giant
    }

    /// <summary>
    /// سیستم جامع و مرکزی پخش صداهای گیم‌پلی (SFX) شامل اتک‌های کاتانا، پتک غول، پرتاب تیغه ژاولین، پرش، فرود و دش.
    /// این منیجر صداها را با حجم کنترل‌شده، نرم و دلنشین پخش می‌کند و از پولینگ AudioSource برای جلوگیری از لگ استفاده می‌نماید.
    /// </summary>
    public class GameAudioManager : MonoBehaviour
    {
        private static GameAudioManager instance;
        public static GameAudioManager Instance
        {
            get
            {
                if (instance == null)
                {
#if UNITY_2023_1_OR_NEWER
                    instance = FindAnyObjectByType<GameAudioManager>();
#else
                    instance = FindObjectOfType<GameAudioManager>();
#endif
                    if (instance == null)
                    {
                        GameObject go = new GameObject("[GameAudioManager]");
                        instance = go.AddComponent<GameAudioManager>();
                        DontDestroyOnLoad(go);
                    }
                }
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoInitializeGameAudioManager()
        {
            var mgr = Instance;
            if (mgr != null)
            {
                mgr.LoadDefaultClips();
            }
        }

        [Header("--- Katana SFX (شمشیر کاتانای ران و نیدل) ---")]
        [Tooltip("صدای اتک سبک کاتانا (ضربات کمبو)")]
        [SerializeField] private AudioClip katanaLightClip;
        [Range(0f, 1f)] [SerializeField] private float katanaLightVolume = 0.65f;

        [Tooltip("صدای اتک سنگین کاتانا")]
        [SerializeField] private AudioClip katanaHeavyClip;
        [Range(0f, 1f)] [SerializeField] private float katanaHeavyVolume = 0.75f;

        [Header("--- Hammer SFX (پتک سنگین غول) ---")]
        [Tooltip("صدای اتک نزدیک‌برد و چرخش افقی پتک غول (Light Melee)")]
        [SerializeField] private AudioClip hammerLightClip;
        [Range(0f, 1f)] [SerializeField] private float hammerLightVolume = 0.70f;

        [Tooltip("صدای کوبش سنگین پتک غول بر زمین (Heavy Slam)")]
        [SerializeField] private AudioClip hammerHeavyClip;
        [Range(0f, 1f)] [SerializeField] private float hammerHeavyVolume = 0.85f;

        [Header("--- Javelin SFX (پرتاب تیغه ژاولین) ---")]
        [Tooltip("صدای پرتاب تیغه سبک/عادی")]
        [SerializeField] private AudioClip spearThrowLightClip;
        [Range(0f, 1f)] [SerializeField] private float spearThrowLightVolume = 0.55f;

        [Tooltip("صدای پرتاب تیغه بمبی سنگین")]
        [SerializeField] private AudioClip spearThrowHeavyClip;
        [Range(0f, 1f)] [SerializeField] private float spearThrowHeavyVolume = 0.65f;

        [Tooltip("صدای انفجار تیغه بمبی ژاولین")]
        [SerializeField] private AudioClip bombSpearExplosionClip;
        [Range(0f, 1f)] [SerializeField] private float bombSpearVolume = 0.70f;

        [Tooltip("صدای اصابت تیغه به هدف یا دیوار")]
        [SerializeField] private AudioClip spearHitClip;
        [Range(0f, 1f)] [SerializeField] private float spearHitVolume = 0.55f;

        [Header("--- Movement SFX (حرکت، پرش و دش) ---")]
        [Tooltip("صدای اوج‌گیری و پرش به بالا (Jump)")]
        [SerializeField] private AudioClip jumpClip;
        [Range(0f, 1f)] [SerializeField] private float jumpVolume = 0.55f;

        [Tooltip("صدای فرود روی زمین (Land)")]
        [SerializeField] private AudioClip landClip;
        [Range(0f, 1f)] [SerializeField] private float landVolume = 0.50f;

        [Tooltip("صدای مانور دش و فرار فانتوم (Dash با افکت Woosh)")]
        [SerializeField] private AudioClip dashClip;
        [Range(0f, 1f)] [SerializeField] private float dashVolume = 0.65f;

        [Header("--- Footstep SFX (صدای گام‌ها و راه رفتن) ---")]
        [Tooltip("فعال یا غیرفعال بودن صدای راه رفتن")]
        [SerializeField] private bool enableFootsteps = true;

        [Header("Ran Footsteps")]
        [Tooltip("صدای راه رفتن ران")]
        [SerializeField] private AudioClip walkRanClip;
        [Range(0f, 1f)] [SerializeField] private float ranFootstepVolume = 0.08f;
        [Tooltip("سرعت/فرکانس پخش گام‌های ران برای هماهنگی دقیق با ۲ قدم در انیمیشن راه رفتن ران (۱.۳۷ ثانیه)")]
        [Range(0.5f, 2f)] [SerializeField] private float ranFootstepPitch = 0.88f;

        [Header("Javelin Footsteps")]
        [Tooltip("صدای راه رفتن ژاولین")]
        [SerializeField] private AudioClip walkJavelinClip;
        [Range(0f, 1f)] [SerializeField] private float javelinFootstepVolume = 0.07f;
        [Tooltip("سرعت/فرکانس پخش گام‌های ژاولین برای هماهنگی با گام‌های تند و پرسرعت انیمیشن (۲ قدم در ۰.۷۳ ثانیه)")]
        [Range(0.5f, 2.5f)] [SerializeField] private float javelinFootstepPitch = 1.62f;

        [Header("Giant Footsteps")]
        [Tooltip("صدای گام‌های سنگین غول")]
        [SerializeField] private AudioClip giantFootstepClip;
        [Range(0f, 1f)] [SerializeField] private float giantFootstepVolume = 0.12f;
        [Tooltip("سرعت/فرکانس پخش گام‌های غول برای هماهنگی با انیمیشن (۲ قدم در ۱.۰۶ ثانیه)")]
        [Range(0.5f, 2f)] [SerializeField] private float giantFootstepPitch = 1.01f;

        [SerializeField] private AudioClip walkRanJavelinClip; // سازگاری با متغیر قبلی

        [Header("--- Master SFX Settings ---")]
        [Tooltip("ضریب کلی بلندی تمام افکت‌های صوتی گیم‌پلی")]
        [Range(0f, 1f)] [SerializeField] private float masterVolumeMultiplier = 1.0f;
        [Tooltip("تنوع رندوم فرکانس برای جلوگیری از رباتیک شدن صداها")]
        [SerializeField] private bool usePitchVariation = true;
        [SerializeField] private Vector2 pitchRange = new Vector2(0.96f, 1.04f);

        // کانال‌های صوتی درون پول (AudioSource Pool)
        private const int POOL_SIZE = 12;
        private List<AudioSource> audioSourcePool = new List<AudioSource>();
        private int currentSourceIndex = 0;

        [Header("--- Boss SFX ---")]
        [Tooltip("صدای مهیب برخورد صاعقه آسمانی باس")]
        [SerializeField] private AudioClip bossLightningClip;
        [Range(0f, 1f)] [SerializeField] private float bossLightningVolume = 0.85f;

        private void Awake()
        {
            if (instance == null)
            {
                instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (instance != this)
            {
                Destroy(gameObject);
                return;
            }

            InitializeAudioSourcePool();
            LoadCustomVolumes();
            LoadDefaultClips();
        }

        private void InitializeAudioSourcePool()
        {
            if (audioSourcePool.Count >= POOL_SIZE) return;

            for (int i = 0; i < POOL_SIZE; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f; // صدای شفاف ۲بعدی بدون افت فاصله در محیط
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 10f;
                src.maxDistance = 100f;
                audioSourcePool.Add(src);
            }
        }

#if UNITY_EDITOR
        private void Reset()
        {
            LoadDefaultClips();
        }

        private void OnValidate()
        {
            if (katanaLightClip == null || hammerLightClip == null || jumpClip == null)
            {
                LoadDefaultClips();
            }
        }
#endif

        public void LoadDefaultClips()
        {
            if (katanaLightClip == null) katanaLightClip = Resources.Load<AudioClip>("Sound/SFX/Katana-Atack1");
            if (katanaHeavyClip == null) katanaHeavyClip = Resources.Load<AudioClip>("Sound/SFX/Katana-Atack2");
            if (hammerLightClip == null) hammerLightClip = Resources.Load<AudioClip>("Sound/SFX/Hammer-Attack1");
            if (hammerHeavyClip == null) hammerHeavyClip = Resources.Load<AudioClip>("Sound/SFX/Hammer-Attack2");
            if (spearThrowLightClip == null) spearThrowLightClip = Resources.Load<AudioClip>("Sound/SFX/Spear-Throw1");
            if (spearThrowHeavyClip == null) spearThrowHeavyClip = Resources.Load<AudioClip>("Sound/SFX/Spear-Throw2");
            if (bombSpearExplosionClip == null) bombSpearExplosionClip = Resources.Load<AudioClip>("Sound/SFX/Bomb-Spear");
            if (spearHitClip == null) spearHitClip = Resources.Load<AudioClip>("Sound/SFX/Hit-Spear1");
            if (jumpClip == null) jumpClip = Resources.Load<AudioClip>("Sound/SFX/Jump");
            if (landClip == null) landClip = Resources.Load<AudioClip>("Sound/SFX/Land");
            if (dashClip == null) dashClip = Resources.Load<AudioClip>("Sound/SFX/Woosh");
            if (walkRanClip == null) walkRanClip = Resources.Load<AudioClip>("Sound/SFX/Walk-Ran-Javelin");
            if (walkJavelinClip == null) walkJavelinClip = Resources.Load<AudioClip>("Sound/SFX/Walk-Ran-Javelin");
            if (walkRanJavelinClip == null) walkRanJavelinClip = Resources.Load<AudioClip>("Sound/SFX/Walk-Ran-Javelin");
            if (giantFootstepClip == null) giantFootstepClip = Resources.Load<AudioClip>("Sound/SFX/Giant-FootStep");
            if (bossLightningClip == null) bossLightningClip = Resources.Load<AudioClip>("Sound/SFX/Explosive-Lightning");

#if UNITY_EDITOR
            if (katanaLightClip == null)
                katanaLightClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Katana-Atack1.mp3");
            if (katanaHeavyClip == null)
                katanaHeavyClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Katana-Atack2.mp3");
            if (hammerLightClip == null)
                hammerLightClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Hammer-Attack1.mp3");
            if (hammerHeavyClip == null)
                hammerHeavyClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Hammer-Attack2.mp3");
            if (spearThrowLightClip == null)
                spearThrowLightClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Spear-Throw1.mp3");
            if (spearThrowHeavyClip == null)
                spearThrowHeavyClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Spear-Throw2.mp3");
            if (bombSpearExplosionClip == null)
                bombSpearExplosionClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Bomb-Spear.mp3");
            if (spearHitClip == null)
                spearHitClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Hit-Spear1.mp3");
            if (jumpClip == null)
                jumpClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Jump.mp3");
            if (landClip == null)
                landClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Land.mp3");
            if (dashClip == null)
                dashClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Woosh.mp3");
            if (walkRanClip == null)
                walkRanClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Walk-Ran-Javelin.mp3");
            if (walkJavelinClip == null)
                walkJavelinClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Walk-Ran-Javelin.mp3");
            if (walkRanJavelinClip == null)
                walkRanJavelinClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Walk-Ran-Javelin.mp3");
            if (giantFootstepClip == null)
                giantFootstepClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Giant-FootStep.mp3");
            if (bossLightningClip == null)
                bossLightningClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Explosive-Lightning.mp3");
#endif
        }

        private float GetEffectiveVolume(float baseVolume)
        {
            float sfxPref = PlayerPrefs.GetFloat("HH_SFXVol", 1.0f);
            float masterPref = PlayerPrefs.GetFloat("HH_MasterVol", 1.0f);
            return baseVolume * masterVolumeMultiplier * sfxPref * masterPref;
        }

        private void PlayClipInternal(AudioClip clip, float baseVolume, Vector3 position, float customPitch = 1.0f)
        {
            if (clip == null) return;

            if (audioSourcePool.Count == 0)
            {
                InitializeAudioSourcePool();
            }

            AudioSource src = audioSourcePool[currentSourceIndex];
            currentSourceIndex = (currentSourceIndex + 1) % audioSourcePool.Count;

            src.transform.position = position;
            src.clip = clip;
            src.volume = Mathf.Clamp01(GetEffectiveVolume(baseVolume));

            if (usePitchVariation && Mathf.Approximately(customPitch, 1.0f))
            {
                src.pitch = Random.Range(pitchRange.x, pitchRange.y);
            }
            else
            {
                src.pitch = customPitch;
            }

            src.Play();
        }

        #region Public Static API
        public static void PlayKatanaLight(Vector3 pos = default)
        {
            if (Instance == null) return;
            Instance.PlayClipInternal(Instance.katanaLightClip, Instance.katanaLightVolume, pos);
        }

        public static void PlayKatanaHeavy(Vector3 pos = default)
        {
            if (Instance == null) return;
            Instance.PlayClipInternal(Instance.katanaHeavyClip, Instance.katanaHeavyVolume, pos);
        }

        public static void PlayHammerLight(Vector3 pos = default)
        {
            if (Instance == null) return;
            Instance.PlayClipInternal(Instance.hammerLightClip, Instance.hammerLightVolume, pos);
        }

        public static void PlayHammerHeavy(Vector3 pos = default)
        {
            if (Instance == null) return;
            Instance.PlayClipInternal(Instance.hammerHeavyClip, Instance.hammerHeavyVolume, pos);
        }

        public static void PlaySpearThrowLight(Vector3 pos = default)
        {
            if (Instance == null) return;
            Instance.PlayClipInternal(Instance.spearThrowLightClip, Instance.spearThrowLightVolume, pos);
        }

        public static void PlaySpearThrowHeavy(Vector3 pos = default)
        {
            if (Instance == null) return;
            Instance.PlayClipInternal(Instance.spearThrowHeavyClip, Instance.spearThrowHeavyVolume, pos);
        }

        public static void PlaySpearHit(Vector3 pos = default)
        {
            if (Instance == null) return;
            Instance.PlayClipInternal(Instance.spearHitClip, Instance.spearHitVolume, pos);
        }

        public static void PlayBombSpearExplosion(Vector3 pos = default)
        {
            if (Instance == null) return;
            Instance.PlayClipInternal(Instance.bombSpearExplosionClip, Instance.bombSpearVolume, pos);
        }

        public static void PlayBossLightningStrike(Vector3 pos = default)
        {
            if (Instance == null) return;
            if (Instance.bossLightningClip == null)
            {
                Instance.bossLightningClip = Resources.Load<AudioClip>("Sound/SFX/Explosive-Lightning");
            }
            Instance.PlayClipInternal(Instance.bossLightningClip, Instance.bossLightningVolume, pos);
        }

        public static void PlayJump(Vector3 pos = default)
        {
            if (Instance == null) return;
            Instance.PlayClipInternal(Instance.jumpClip, Instance.jumpVolume, pos);
        }

        public static void PlayLand(Vector3 pos = default)
        {
            if (Instance == null) return;
            Instance.PlayClipInternal(Instance.landClip, Instance.landVolume, pos);
        }

        public static void PlayDash(Vector3 pos = default)
        {
            if (Instance == null) return;
            Instance.PlayClipInternal(Instance.dashClip, Instance.dashVolume, pos);
        }

        /// <summary>
        /// مدیریت پخش پیوسته و بسیار آرام صدای گام‌ها با تنظیم دقیق فرکانس و سرعت برای هماهنگی با انیمیشن ران، ژاولین و غول
        /// </summary>
        public static void UpdateFootstepLoop(AudioSource source, bool isWalkingOnGround, HostCharacterType characterType)
        {
            if (Instance == null || source == null) return;

            if (!Instance.enableFootsteps || !isWalkingOnGround)
            {
                if (source.isPlaying)
                {
                    source.Stop();
                }
                return;
            }

            AudioClip clip = null;
            float vol = 0.028f;
            float targetPitch = 1.0f;

            switch (characterType)
            {
                case HostCharacterType.Javelin:
                    clip = Instance.walkJavelinClip != null ? Instance.walkJavelinClip : Instance.walkRanJavelinClip;
                    vol = Instance.javelinFootstepVolume;
                    targetPitch = Instance.javelinFootstepPitch;
                    break;

                case HostCharacterType.Giant:
                    clip = Instance.giantFootstepClip;
                    vol = Instance.giantFootstepVolume;
                    targetPitch = Instance.giantFootstepPitch;
                    break;

                case HostCharacterType.Ran:
                default:
                    clip = Instance.walkRanClip != null ? Instance.walkRanClip : Instance.walkRanJavelinClip;
                    vol = Instance.ranFootstepVolume;
                    targetPitch = Instance.ranFootstepPitch;
                    break;
            }

            if (clip == null) return;

            if (source.clip != clip)
            {
                source.clip = clip;
                source.loop = true;
            }

            source.pitch = targetPitch;
            source.volume = Mathf.Clamp01(Instance.GetEffectiveVolume(vol));

            if (!source.isPlaying)
            {
                source.Play();
            }
        }

        /// <summary>
        /// متد سازگاری قدیمی برای کال‌های بر پایه isGiant
        /// </summary>
        public static void UpdateFootstepLoop(AudioSource source, bool isWalkingOnGround, bool isGiant)
        {
            UpdateFootstepLoop(source, isWalkingOnGround, isGiant ? HostCharacterType.Giant : HostCharacterType.Ran);
        }
        #endregion

        #region Volume Control & Persistence API
        public float SpearThrowLightVolume { get => spearThrowLightVolume; set => spearThrowLightVolume = Mathf.Clamp01(value); }
        public float SpearThrowHeavyVolume { get => spearThrowHeavyVolume; set => spearThrowHeavyVolume = Mathf.Clamp01(value); }
        public float BombSpearVolume { get => bombSpearVolume; set => bombSpearVolume = Mathf.Clamp01(value); }
        public float SpearHitVolume { get => spearHitVolume; set => spearHitVolume = Mathf.Clamp01(value); }
        public float KatanaLightVolume { get => katanaLightVolume; set => katanaLightVolume = Mathf.Clamp01(value); }
        public float KatanaHeavyVolume { get => katanaHeavyVolume; set => katanaHeavyVolume = Mathf.Clamp01(value); }
        public float HammerLightVolume { get => hammerLightVolume; set => hammerLightVolume = Mathf.Clamp01(value); }
        public float HammerHeavyVolume { get => hammerHeavyVolume; set => hammerHeavyVolume = Mathf.Clamp01(value); }
        public float DashVolume { get => dashVolume; set => dashVolume = Mathf.Clamp01(value); }
        public float JumpVolume { get => jumpVolume; set => jumpVolume = Mathf.Clamp01(value); }
        public float LandVolume { get => landVolume; set => landVolume = Mathf.Clamp01(value); }
        public bool EnableFootsteps { get => enableFootsteps; set => enableFootsteps = value; }
        public float RanFootstepVolume { get => ranFootstepVolume; set => ranFootstepVolume = Mathf.Clamp01(value); }
        public float RanFootstepPitch { get => ranFootstepPitch; set => ranFootstepPitch = Mathf.Clamp(value, 0.5f, 2f); }
        public float JavelinFootstepVolume { get => javelinFootstepVolume; set => javelinFootstepVolume = Mathf.Clamp01(value); }
        public float JavelinFootstepPitch { get => javelinFootstepPitch; set => javelinFootstepPitch = Mathf.Clamp(value, 0.5f, 2.5f); }
        public float GiantFootstepVolume { get => giantFootstepVolume; set => giantFootstepVolume = Mathf.Clamp01(value); }
        public float GiantFootstepPitch { get => giantFootstepPitch; set => giantFootstepPitch = Mathf.Clamp(value, 0.5f, 2f); }
        public float MasterVolumeMultiplier { get => masterVolumeMultiplier; set => masterVolumeMultiplier = Mathf.Clamp01(value); }

        public void LoadCustomVolumes()
        {
            if (PlayerPrefs.HasKey("HH_Vol_SpearLight")) spearThrowLightVolume = Mathf.Max(0.55f, PlayerPrefs.GetFloat("HH_Vol_SpearLight"));
            if (PlayerPrefs.HasKey("HH_Vol_SpearHeavy")) spearThrowHeavyVolume = Mathf.Max(0.65f, PlayerPrefs.GetFloat("HH_Vol_SpearHeavy"));
            if (PlayerPrefs.HasKey("HH_Vol_BombSpear")) bombSpearVolume = Mathf.Max(0.70f, PlayerPrefs.GetFloat("HH_Vol_BombSpear"));
            if (PlayerPrefs.HasKey("HH_Vol_SpearHit")) spearHitVolume = Mathf.Max(0.55f, PlayerPrefs.GetFloat("HH_Vol_SpearHit"));
            if (PlayerPrefs.HasKey("HH_Vol_KatanaLight")) katanaLightVolume = Mathf.Max(0.65f, PlayerPrefs.GetFloat("HH_Vol_KatanaLight"));
            if (PlayerPrefs.HasKey("HH_Vol_KatanaHeavy")) katanaHeavyVolume = Mathf.Max(0.75f, PlayerPrefs.GetFloat("HH_Vol_KatanaHeavy"));
            if (PlayerPrefs.HasKey("HH_Vol_HammerLight")) hammerLightVolume = Mathf.Max(0.70f, PlayerPrefs.GetFloat("HH_Vol_HammerLight"));
            if (PlayerPrefs.HasKey("HH_Vol_HammerHeavy")) hammerHeavyVolume = Mathf.Max(0.85f, PlayerPrefs.GetFloat("HH_Vol_HammerHeavy"));
            if (PlayerPrefs.HasKey("HH_Vol_Dash")) dashVolume = Mathf.Max(0.65f, PlayerPrefs.GetFloat("HH_Vol_Dash"));
            if (PlayerPrefs.HasKey("HH_Vol_Jump")) jumpVolume = Mathf.Max(0.55f, PlayerPrefs.GetFloat("HH_Vol_Jump"));
            if (PlayerPrefs.HasKey("HH_Vol_Land")) landVolume = Mathf.Max(0.50f, PlayerPrefs.GetFloat("HH_Vol_Land"));
            if (PlayerPrefs.HasKey("HH_Vol_RanWalk")) ranFootstepVolume = PlayerPrefs.GetFloat("HH_Vol_RanWalk");
            if (PlayerPrefs.HasKey("HH_Vol_RanPitch")) ranFootstepPitch = PlayerPrefs.GetFloat("HH_Vol_RanPitch");
            if (PlayerPrefs.HasKey("HH_Vol_JavWalk")) javelinFootstepVolume = PlayerPrefs.GetFloat("HH_Vol_JavWalk");
            if (PlayerPrefs.HasKey("HH_Vol_JavPitch")) javelinFootstepPitch = PlayerPrefs.GetFloat("HH_Vol_JavPitch");
            if (PlayerPrefs.HasKey("HH_Vol_GiantWalk")) giantFootstepVolume = PlayerPrefs.GetFloat("HH_Vol_GiantWalk");
            if (PlayerPrefs.HasKey("HH_Vol_GiantPitch")) giantFootstepPitch = PlayerPrefs.GetFloat("HH_Vol_GiantPitch");
            if (PlayerPrefs.HasKey("HH_EnableFootsteps")) enableFootsteps = PlayerPrefs.GetInt("HH_EnableFootsteps", 1) == 1;
            if (PlayerPrefs.HasKey("HH_MasterVolMultiplier")) masterVolumeMultiplier = Mathf.Max(0.85f, PlayerPrefs.GetFloat("HH_MasterVolMultiplier"));
        }

        public void SaveCustomVolumes()
        {
            PlayerPrefs.SetFloat("HH_Vol_SpearLight", spearThrowLightVolume);
            PlayerPrefs.SetFloat("HH_Vol_SpearHeavy", spearThrowHeavyVolume);
            PlayerPrefs.SetFloat("HH_Vol_BombSpear", bombSpearVolume);
            PlayerPrefs.SetFloat("HH_Vol_SpearHit", spearHitVolume);
            PlayerPrefs.SetFloat("HH_Vol_KatanaLight", katanaLightVolume);
            PlayerPrefs.SetFloat("HH_Vol_KatanaHeavy", katanaHeavyVolume);
            PlayerPrefs.SetFloat("HH_Vol_HammerLight", hammerLightVolume);
            PlayerPrefs.SetFloat("HH_Vol_HammerHeavy", hammerHeavyVolume);
            PlayerPrefs.SetFloat("HH_Vol_Dash", dashVolume);
            PlayerPrefs.SetFloat("HH_Vol_Jump", jumpVolume);
            PlayerPrefs.SetFloat("HH_Vol_Land", landVolume);
            PlayerPrefs.SetFloat("HH_Vol_RanWalk", ranFootstepVolume);
            PlayerPrefs.SetFloat("HH_Vol_RanPitch", ranFootstepPitch);
            PlayerPrefs.SetFloat("HH_Vol_JavWalk", javelinFootstepVolume);
            PlayerPrefs.SetFloat("HH_Vol_JavPitch", javelinFootstepPitch);
            PlayerPrefs.SetFloat("HH_Vol_GiantWalk", giantFootstepVolume);
            PlayerPrefs.SetFloat("HH_Vol_GiantPitch", giantFootstepPitch);
            PlayerPrefs.SetInt("HH_EnableFootsteps", enableFootsteps ? 1 : 0);
            PlayerPrefs.SetFloat("HH_MasterVolMultiplier", masterVolumeMultiplier);
            PlayerPrefs.Save();
        }

        public void ResetVolumesToDefaults()
        {
            PlayerPrefs.DeleteKey("HH_Vol_SpearLight");
            PlayerPrefs.DeleteKey("HH_Vol_SpearHeavy");
            PlayerPrefs.DeleteKey("HH_Vol_BombSpear");
            PlayerPrefs.DeleteKey("HH_Vol_SpearHit");
            PlayerPrefs.DeleteKey("HH_Vol_KatanaLight");
            PlayerPrefs.DeleteKey("HH_Vol_KatanaHeavy");
            PlayerPrefs.DeleteKey("HH_Vol_HammerLight");
            PlayerPrefs.DeleteKey("HH_Vol_HammerHeavy");
            PlayerPrefs.DeleteKey("HH_Vol_Dash");
            PlayerPrefs.DeleteKey("HH_Vol_Jump");
            PlayerPrefs.DeleteKey("HH_Vol_Land");
            PlayerPrefs.DeleteKey("HH_Vol_RanWalk");
            PlayerPrefs.DeleteKey("HH_Vol_RanPitch");
            PlayerPrefs.DeleteKey("HH_Vol_JavWalk");
            PlayerPrefs.DeleteKey("HH_Vol_JavPitch");
            PlayerPrefs.DeleteKey("HH_Vol_GiantWalk");
            PlayerPrefs.DeleteKey("HH_Vol_GiantPitch");
            PlayerPrefs.DeleteKey("HH_EnableFootsteps");
            PlayerPrefs.DeleteKey("HH_MasterVolMultiplier");
            PlayerPrefs.Save();

            spearThrowLightVolume = 0.55f;
            spearThrowHeavyVolume = 0.65f;
            bombSpearVolume = 0.70f;
            spearHitVolume = 0.55f;
            katanaLightVolume = 0.65f;
            katanaHeavyVolume = 0.75f;
            hammerLightVolume = 0.70f;
            hammerHeavyVolume = 0.85f;
            dashVolume = 0.65f;
            jumpVolume = 0.55f;
            landVolume = 0.50f;
            enableFootsteps = true;
            ranFootstepVolume = 0.08f;
            ranFootstepPitch = 0.88f;
            javelinFootstepVolume = 0.07f;
            javelinFootstepPitch = 1.62f;
            giantFootstepVolume = 0.12f;
            giantFootstepPitch = 1.01f;
            masterVolumeMultiplier = 1.0f;
        }
        #endregion
    }
}

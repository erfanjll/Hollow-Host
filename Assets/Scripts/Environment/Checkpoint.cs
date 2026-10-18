using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.Combat;
using HollowHost.Save;
using HollowHost.Soul;
using HollowHost.Host;
using HollowHost.AI;
using HollowHost.Audio;
using HollowHost.UI;

namespace HollowHost.Environment
{
    /// <summary>
    /// کنترلر سنگ جادویی چک‌پوینت (Checkpoint Stone):
    /// - استون شیت دارای ۴۹ فریم است (از فریم ۰ تا ۴۸)
    /// - حالت غیرفعال: فریم ۰ ثابت قرمز (بدون انیمیشن تکرارشونده)
    /// - با ورود هاست پلیر: انیمیشن فعال‌سازی از فریم ۰ تا ۴۸ یک‌بار پخش می‌شود
    /// - پایان انیمیشن: به صورت دائمی روی فریم ۴۸ (آبی) می‌ماند
    /// - ذخیره دائمی: در صورت لود مجدد بازی، روی فریم ۴۸ (آبی) باقی می‌ماند
    /// - عدم ذخیره مجدد: هر چک‌پوینت فعال شده دیگر تکرار سیو ندارد
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Checkpoint : MonoBehaviour
    {
        [Header("Checkpoint Identification")]
        [SerializeField] private string checkpointId = "Checkpoint_Main";
        [SerializeField] private bool isActivated = false;

        [Header("Animation Settings")]
        [SerializeField] private float animationFps = 24f;
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Header("Stone Sheet Frames (49 Frames: 0=Red, 48=Blue)")]
        [SerializeField] private Sprite[] stoneFrames;

        [Header("Audio Settings (Spatial 3D Checkpoint SFX)")]
        [Tooltip("فایل صوتی اختصاصی چک‌پوینت (Ch.mp3)")]
        [SerializeField] private AudioClip checkpointClip;
        [Tooltip("بلندی پایه صدا")]
        [Range(0f, 1f)] [SerializeField] private float baseVolume = 0.32f;
        [Tooltip("حداقل فاصله برای بلندی ۱۰۰٪ صدا (متر)")]
        [SerializeField] private float minDistance = 2.5f;
        [Tooltip("حداکثر فاصله‌ای که صدا شنیده می‌شود (متر)")]
        [SerializeField] private float maxDistance = 16.0f;
        [Tooltip("پخش پیوسته صدای اتمسفریک در مجاورت چک‌پوینت")]
        [SerializeField] private bool loopProximitySound = false;
        [Tooltip("فقط وقتی فعال شد صدا بدهد یا برای تمام چک‌پوینت‌ها")]
        [SerializeField] private bool playOnlyWhenActivated = true;

        private AudioSource audioSource;
        private Transform cachedPlayerTransform;
        private bool isTransitioning = false;
        private static readonly List<Checkpoint> s_ActiveCheckpoints = new List<Checkpoint>();

        public static bool IsPositionInCheckpointSafeZone(Vector3 position, float safeRadius = 7.0f)
        {
            for (int i = s_ActiveCheckpoints.Count - 1; i >= 0; i--)
            {
                var cp = s_ActiveCheckpoints[i];
                if (cp == null)
                {
                    s_ActiveCheckpoints.RemoveAt(i);
                    continue;
                }
                if (cp.isActivated)
                {
                    if (Mathf.Abs(cp.transform.position.x - position.x) <= safeRadius &&
                        Mathf.Abs(cp.transform.position.y - position.y) <= 4.0f)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void RegisterActiveCheckpoint()
        {
            if (isActivated && !s_ActiveCheckpoints.Contains(this))
            {
                s_ActiveCheckpoints.Add(this);
            }
        }

        private void UnregisterActiveCheckpoint()
        {
            s_ActiveCheckpoints.Remove(this);
        }


        public float BaseVolume { get => baseVolume; set => baseVolume = Mathf.Clamp01(value); }
        public AudioClip CheckpointClip { get => checkpointClip; set => checkpointClip = value; }

        public string CheckpointId
        {
            get
            {
                if (!string.IsNullOrEmpty(checkpointId) &&
                    checkpointId != "Checkpoint_Main" &&
                    checkpointId != "Checkpoint_Ground_1")
                {
                    return checkpointId;
                }
                return $"{gameObject.name}_{Mathf.RoundToInt(transform.position.x)}";
            }
        }
        public bool IsActivated => isActivated;

        
        private void OnEnable()
        {
            if (isActivated)
            {
                RegisterActiveCheckpoint();
            }
        }
        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
                if (spriteRenderer == null)
                {
                    spriteRenderer = GetComponentInChildren<SpriteRenderer>();
                }
            }

            ResolveSprites();
            SetupAudio();
        }

        private void OnValidate()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
                if (spriteRenderer == null)
                {
                    spriteRenderer = GetComponentInChildren<SpriteRenderer>();
                }
            }

            ResolveSprites();
            SetupAudio();

            if (spriteRenderer != null && (spriteRenderer.sprite == null || !isActivated))
            {
                SetFrame(0);
            }
        }

        private void Reset()
        {
            OnValidate();
        }

        private void Start()
        {
            // اگر قبلاً در این چک‌پوینت بازی ذخیره شده بود، از ابتدا به صورت فعال و روشن (فریم ۴۸ آبی) نمایش داده شود
            if (SaveManager.Instance != null && SaveManager.Instance.IsCheckpointSavedAsActive(CheckpointId))
            {
                isActivated = true;
            }

            if (isActivated)
            {
                SetFrame(GetLastFrameIndex());
            }
            else
            {
                SetFrame(0);
            }

            SetupAudio();
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
            }
        }

        private void Update()
        {
            UpdateAudioProximity();
        }

        private void OnDisable()
        {
            UnregisterActiveCheckpoint();
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
            }
        }

        private void OnTriggerEnter2D(Collider2D collision)
        {
            TryActivateCheckpoint(collision);
        }

        private void OnTriggerStay2D(Collider2D collision)
        {
            TryActivateCheckpoint(collision);
        }

        private void TryActivateCheckpoint(Collider2D collision)
        {
            // ۱. اگر قبلاً فعال شده، در حال ترنزیشن است، یا در سیستم ذخیره ثبت شده:
            if (isActivated || isTransitioning)
            {
                HostController ph = collision.GetComponentInParent<HostController>();
                if (ph != null && ph.IsPossessed && !ph.IsKnockedDown)
                {
                    RegisterActiveCheckpoint();

                    if (SaveManager.Instance != null)
                    {
                        if (SaveManager.CurrentActiveCheckpointPosition != GetGroundPosition() || SaveManager.Instance.IsCurrentSaveInSoulForm())
                        {
                            SaveManager.Instance.UpdateSavedPossessedHost(ph, GetGroundPosition());
                            SaveManager.Instance.Save(CheckpointId, GetGroundPosition());
                            Debug.Log($"<color=cyan>[Checkpoint] Updated active checkpoint with possessed host '{ph.HostName}' (Preserved HP: {ph.CurrentHealth}/{ph.MaxHealth})!</color>");
                        }
                    }
                }
                return;
            }

            if (SaveManager.Instance != null && SaveManager.Instance.IsCheckpointSavedAsActive(CheckpointId))
            {
                isActivated = true;
                SetFrame(GetLastFrameIndex());
                if (SaveManager.Instance.IsCurrentSaveInSoulForm())
                {
                    HostController ph = collision.GetComponentInParent<HostController>();
                    if (ph != null && ph.IsPossessed && !ph.IsKnockedDown)
                    {
                        SaveManager.Instance.UpdateSavedPossessedHost(ph, GetGroundPosition());
                        Debug.Log($"<color=cyan>[Checkpoint] Updated active checkpoint with possessed host '{ph.HostName}'!</color>");
                    }
                }
                return;
            }

            // ۲. بررسی نفوذ هاست تسخیر شده توسط پلیر
            HostController host = collision.GetComponentInParent<HostController>();
            if (host != null && host.IsPossessed && !host.IsKnockedDown)
            {
                StartCoroutine(ActivationSequenceRoutine(host));
                return;
            }

            // ۳. بررسی نفوذ پلیر در فرم روح (Soul)
            SoulController soul = collision.GetComponentInParent<SoulController>() ?? collision.GetComponent<SoulController>();
            if (soul != null)
            {
                StartCoroutine(ActivationSequenceRoutine(null));
                return;
            }

            // ۴. بررسی تگ Player
            if (collision.CompareTag("Player") || (collision.attachedRigidbody != null && collision.attachedRigidbody.CompareTag("Player")))
            {
                var curHost = PossessionManager.Instance != null ? PossessionManager.Instance.CurrentHost : null;
                StartCoroutine(ActivationSequenceRoutine(curHost));
                return;
            }
        }

        private IEnumerator ActivationSequenceRoutine(HostController host)
        {
            isTransitioning = true;
            isActivated = true;
            RegisterActiveCheckpoint();

            // توجه: سلامتی پلیر تغییر نمی‌کند و همان مقدار واقعی که دارد در فایل سیو ذخیره می‌شود (بدون پر شدن خودکار)

            // افکت‌های فعال‌سازی (جرقه‌های آسمانی، دود و شیک ملایم)
            if (CombatEffects.Instance != null)
            {
                CombatEffects.Instance.SpawnImpactSparks(transform.position + Vector3.up * 1.5f, 16);
                CombatEffects.Instance.SpawnDustPuff(transform.position, 1.8f);
            }
            Debug.Log($"<color=cyan>[Checkpoint] Checkpoint '{CheckpointId}' activating transition to blue...</color>");

            // پخش صدای ۳بعدی فعال‌سازی چک‌پوینت
            PlayActivationSound();

            // ذخیره وضعیت در فایل JSON با موقعیت تراز شده روی سطح زمین
            if (SaveManager.Instance != null)
            {
                if (host != null && host.IsPossessed)
                {
                    SaveManager.Instance.UpdateSavedPossessedHost(host, GetGroundPosition());
                }
                SaveManager.Instance.Save(CheckpointId, GetGroundPosition());
            }

            // پخش انیمیشن ترنزیشن از فریم ۰ تا فریم ۴۸
            int lastIndex = GetLastFrameIndex();
            float frameInterval = 1f / Mathf.Max(1f, animationFps);
            for (int i = 0; i <= lastIndex; i++)
            {
                SetFrame(i);
                yield return new WaitForSeconds(frameInterval);
            }

            // پس از پایان انیمیشن، به صورت ثابت روی فریم ۴۸ (آبی) می‌ماند
            SetFrame(lastIndex);
            isTransitioning = false;
        }

        /// <summary>
        /// محاسبه موقعیت دقیق سطح زمین زیر سنگ چک‌پوینت برای جلوگیری از اسپاون شدن در هوا
        /// </summary>
        public Vector3 GetGroundPosition()
        {
            Vector2 rayOrigin = new Vector2(transform.position.x, transform.position.y + 0.5f);
            RaycastHit2D[] hits = Physics2D.RaycastAll(rayOrigin, Vector2.down, 20f);
            float bestGroundY = float.MinValue;
            bool groundFound = false;

            foreach (var hit in hits)
            {
                if (hit.collider == null || hit.collider.isTrigger) continue;
                if (hit.collider.gameObject == gameObject || hit.collider.transform.IsChildOf(transform)) continue;

                // صرف‌نظر قطعی از پلیر، انمی‌ها و هاست‌ها
                if (hit.collider.CompareTag("Player") || hit.collider.CompareTag("Enemy")) continue;
                if (hit.collider.GetComponentInParent<HostController>() != null ||
                    hit.collider.GetComponentInParent<NeedleAI>() != null ||
                    hit.collider.GetComponentInParent<GiantAI>() != null ||
                    hit.collider.GetComponentInParent<ChimeAI>() != null ||
                    hit.collider.GetComponentInParent<SoulController>() != null)
                {
                    continue;
                }

                if (hit.point.y > transform.position.y + 0.1f) continue;

                if (hit.point.y > bestGroundY)
                {
                    bestGroundY = hit.point.y;
                    groundFound = true;
                }
            }

            if (groundFound)
            {
                // تراز دقیق و تثبیت کامل روی زمین با نشست کامل پای هاست استاندارد (-0.065f)
                return new Vector3(transform.position.x, bestGroundY - 0.065f, transform.position.z);
            }

            if (transform.position.x < 155f)
            {
                return new Vector3(transform.position.x, -3.0225f, transform.position.z);
            }

            return transform.position;
        }

        public void SetState(bool active)
        {
            if (active)
            {
                isActivated = true;
                RegisterActiveCheckpoint();
                SetFrame(GetLastFrameIndex());
            }
            else
            {
                // چک‌پوینتی که یک‌بار در این نشست یا فایل ذخیره فعال شده، هرگز نباید غیرفعال یا ریست شود
                if (isActivated || (SaveManager.Instance != null && SaveManager.Instance.IsCheckpointSavedAsActive(CheckpointId)))
                {
                    isActivated = true;
                    SetFrame(GetLastFrameIndex());
                    return;
                }

                isActivated = false;
                SetFrame(0);
            }
        }

        /// <summary>
        /// ریست اجباری وضعیت چک‌پوینت به حالت غیرفعال قرمز (هنگام حذف کامل سیو با کلید J)
        /// </summary>
        public void ForceResetState()
        {
            isActivated = false;
            UnregisterActiveCheckpoint();
            isTransitioning = false;
            SetFrame(0);
        }

        private void SetFrame(int index)
        {
            if (stoneFrames != null && stoneFrames.Length > 0 && spriteRenderer != null)
            {
                int clamped = Mathf.Clamp(index, 0, stoneFrames.Length - 1);
                spriteRenderer.sprite = stoneFrames[clamped];
            }
        }

        private int GetLastFrameIndex()
        {
            return stoneFrames != null && stoneFrames.Length > 0 ? stoneFrames.Length - 1 : 48;
        }

        private void ResolveSprites()
        {
#if UNITY_EDITOR
            if (stoneFrames == null || stoneFrames.Length < 49)
            {
                var objs = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/CheckPoint/checkpoint_stone_transparent.png");
                var list = new List<Sprite>();
                foreach (var obj in objs)
                {
                    if (obj is Sprite s) list.Add(s);
                }
                list.Sort((a, b) => ExtractFrameIndex(a.name).CompareTo(ExtractFrameIndex(b.name)));
                if (list.Count > 0)
                {
                    stoneFrames = list.ToArray();
                }
            }
#endif
        }

        private static int ExtractFrameIndex(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            int lastUnderscore = name.LastIndexOf('_');
            if (lastUnderscore >= 0 && int.TryParse(name.Substring(lastUnderscore + 1), out int idx))
            {
                return idx;
            }
            return 0;
        }

        #region Spatial 3D Audio System
        private void SetupAudio()
        {
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                }
            }

#if UNITY_EDITOR
            if (checkpointClip == null)
            {
                checkpointClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sound/SFX/Ch.mp3");
            }
#endif

            if (PlayerPrefs.HasKey("HH_Vol_Checkpoint"))
            {
                baseVolume = PlayerPrefs.GetFloat("HH_Vol_Checkpoint", baseVolume);
            }

            if (audioSource != null)
            {
                audioSource.clip = checkpointClip;
                audioSource.playOnAwake = false;
                audioSource.loop = false;
                audioSource.spatialBlend = 1.0f; // صدای کاملاً ۳بعدی با تضعیف فاصله‌ای
                audioSource.rolloffMode = AudioRolloffMode.Linear;
                audioSource.minDistance = minDistance;
                audioSource.maxDistance = maxDistance;
                audioSource.dopplerLevel = 0f;
            }
        }

        public void PlayActivationSound()
        {
            if (audioSource == null) SetupAudio();
            if (audioSource != null && checkpointClip != null)
            {
                audioSource.clip = checkpointClip;
                audioSource.loop = false;
                audioSource.volume = Mathf.Clamp01(GetProximityVolume());
                audioSource.Play();
            }
        }

        private float GetProximityVolume()
        {
            float effectiveVol = baseVolume;
            if (GameAudioManager.Instance != null)
            {
                float masterPref = PlayerPrefs.GetFloat("HH_MasterVol", 1.0f);
                float sfxPref = PlayerPrefs.GetFloat("HH_SFXVol", 1.0f);
                effectiveVol *= masterPref * sfxPref * GameAudioManager.Instance.MasterVolumeMultiplier;
            }
            return effectiveVol;
        }

        private void UpdateAudioProximity()
        {
            if (audioSource == null || !audioSource.isPlaying) return;
            if (checkpointClip == null) return;

            if (cachedPlayerTransform == null || !cachedPlayerTransform.gameObject.activeInHierarchy)
            {
                cachedPlayerTransform = ResolvePlayerTransform();
            }

            if (cachedPlayerTransform == null) return;

            // محاسبه فاصله دوبعدی دقیق بین پلیر و چک‌پوینت
            float dist2D = Vector2.Distance(cachedPlayerTransform.position, transform.position);

            if (dist2D > maxDistance)
            {
                audioSource.volume = 0f;
                return;
            }

            // محاسبه تضعیف صدا با فاصله (نزدیک‌تر = بلندتر، دورتر = آرام‌تر)
            float t = Mathf.InverseLerp(maxDistance, minDistance, dist2D);
            float effectiveVol = t * baseVolume;

            if (GameAudioManager.Instance != null)
            {
                float masterPref = PlayerPrefs.GetFloat("HH_MasterVol", 1.0f);
                float sfxPref = PlayerPrefs.GetFloat("HH_SFXVol", 1.0f);
                effectiveVol *= masterPref * sfxPref * GameAudioManager.Instance.MasterVolumeMultiplier;
            }

            audioSource.volume = Mathf.Clamp01(effectiveVol);

            // موقعیت‌یابی استریو (سمت چپ یا راست بودن سنگ نسبت به پلیر)
            float dx = transform.position.x - cachedPlayerTransform.position.x;
            audioSource.panStereo = Mathf.Clamp(dx / (maxDistance * 0.5f), -0.75f, 0.75f);
        }

        private Transform ResolvePlayerTransform()
        {
            if (PossessionManager.Instance != null)
            {
                if (!PossessionManager.Instance.IsSoulForm && PossessionManager.Instance.CurrentHost != null)
                {
                    return PossessionManager.Instance.CurrentHost.transform;
                }
                if (PossessionManager.Instance.Soul != null)
                {
                    return PossessionManager.Instance.Soul.transform;
                }
            }

            var playerGo = GameObject.FindWithTag("Player");
            if (playerGo != null) return playerGo.transform;

            if (Camera.main != null) return Camera.main.transform;

            return null;
        }
        #endregion
    }
}

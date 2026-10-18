using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.Host;
using HollowHost.Soul;
using HollowHost.UI;
using HollowHost.Environment;
using HollowHost.AI;
using HollowHost.CameraSystem;
using UnityEngine.UI;

namespace HollowHost.Save
{
    /// <summary>
    /// مدیر جامع ذخیره و بازیابی بازی به فرمت JSON (Game Save & Checkpoint System):
    /// - ذخیره‌سازی جامع موقعیت چک‌پوینت، هاست فعلی، هلث پلیر و هاست‌های قبلی
    /// - پوشه Enemy در هایررکی: پشتیبانی و ذخیره کامل تمام انمی‌ها و هاست‌ها (مکان، اچ‌پی، وضعیت ناک‌داون و AI)
    /// - رفع فریز شدن کاراکتر در هنگام لود با لود با تاخیر یک فریم و فراخوانی PossessHostInstant
    /// - ذخیره شارژ ابیلیتی‌ها (مربع‌های UI)
    /// - حذف فایل‌های ذخیره به هنگام فشردن کلید J
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        private const string SaveFileName = "hollow_host_save.json";

        public static string SaveFilePath => Path.Combine(Application.persistentDataPath, SaveFileName);

        [Header("Auto Load Settings")]
        [SerializeField] private bool autoLoadOnStart = true;

        [Header("Intro & Start Fade Settings")]
        [Tooltip("آیا در بدو ورود به بازی صفحه با تاریکی کامل شروع شده و سپس نرم روشن شود؟")]
        [SerializeField] private bool enableStartFadeIn = true;
        [Tooltip("مدت زمان محو شدن تدریجی صفحه سیاه در ابتدای شروع بازی (ثانیه)")]
        [SerializeField] private float gameStartFadeInDuration = 1.2f;

        public static Vector3 CurrentActiveCheckpointPosition { get; private set; }
        private static HashSet<string> sessionActivatedCheckpoints = new HashSet<string>();

        private HashSet<string> sessionPassedPillars = new HashSet<string>();
        private HashSet<string> sessionDestroyedEntities = new HashSet<string>();
        private HashSet<string> sessionUsedTowerHearts = new HashSet<string>();
        private string sessionActiveLevelTransitionId = "";
        private HashSet<string> sessionTriggeredTransitions = new HashSet<string>();
        private HashSet<string> sessionDisabledBackgrounds = new HashSet<string>();

        public void RegisterDisabledBackground(string bgName)
        {
            if (!string.IsNullOrEmpty(bgName))
            {
                sessionDisabledBackgrounds.Add(bgName);
            }
        }

        public void RegisterTriggeredTransition(string transitionId)
        {
            if (!string.IsNullOrEmpty(transitionId))
            {
                sessionActiveLevelTransitionId = transitionId;
                sessionTriggeredTransitions.Add(transitionId);
            }
        }

        public void SaveWithBiome(string checkpointId, Vector3 checkpointPosition, string transitionId, Vector2 minBounds, Vector2 maxBounds)
        {
            if (!string.IsNullOrEmpty(transitionId))
            {
                sessionActiveLevelTransitionId = transitionId;
                sessionTriggeredTransitions.Add(transitionId);
            }
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.SetBounds(minBounds, maxBounds, true);
            }
            Save(checkpointId, checkpointPosition);
        }

        public bool IsTransitionSavedAsActive(string transitionId)
        {
            if (string.IsNullOrEmpty(transitionId)) return false;
            if (sessionActiveLevelTransitionId == transitionId) return true;
            if (sessionTriggeredTransitions.Contains(transitionId)) return true;

            if (File.Exists(SaveFilePath))
            {
                try
                {
                    string json = File.ReadAllText(SaveFilePath);
                    SaveData data = JsonUtility.FromJson<SaveData>(json);
                    if (data != null)
                    {
                        if (data.activeLevelTransitionId == transitionId) return true;
                        if (data.triggeredTransitionIds != null && data.triggeredTransitionIds.Contains(transitionId)) return true;
                        if (!string.IsNullOrEmpty(data.activeCheckpointId) && data.activeCheckpointId.Contains(transitionId)) return true;
                    }
                }
                catch { }
            }
            return false;
        }

        public void RegisterPassedPillar(string pillarId)
        {
            if (!string.IsNullOrEmpty(pillarId))
            {
                sessionPassedPillars.Add(pillarId);
            }
        }

        public void RegisterDestroyedEntity(string entityName)
        {
            if (!string.IsNullOrEmpty(entityName))
            {
                sessionDestroyedEntities.Add(entityName);
            }
        }

        public bool HasPassedPillar(string pillarId)
        {
            if (string.IsNullOrEmpty(pillarId)) return false;
            if (sessionPassedPillars.Contains(pillarId)) return true;

            if (File.Exists(SaveFilePath))
            {
                try
                {
                    string json = File.ReadAllText(SaveFilePath);
                    SaveData data = JsonUtility.FromJson<SaveData>(json);
                    if (data != null && data.passedPillarIds != null && data.passedPillarIds.Contains(pillarId))
                    {
                        sessionPassedPillars.Add(pillarId);
                        return true;
                    }
                }
                catch { }
            }

            return false;
        }

        public void RegisterUsedTowerHeart(string towerId)
        {
            if (!string.IsNullOrEmpty(towerId))
            {
                sessionUsedTowerHearts.Add(towerId);
            }
        }

        public bool IsTowerHeartSavedAsUsed(string towerId)
        {
            if (string.IsNullOrEmpty(towerId)) return false;
            return sessionUsedTowerHearts.Contains(towerId);
        }

        public string CurrentPossessedHostName
        {
            get
            {
                EnsureSaveCacheLoaded();
                return s_CachedSaveData != null ? s_CachedSaveData.currentPossessedHostName : string.Empty;
            }
        }

        public float CurrentSavedHealth
        {
            get
            {
                EnsureSaveCacheLoaded();
                return s_CachedSaveData != null ? s_CachedSaveData.playerHealth : -1f;
            }
        }

        public bool HasActiveCheckpoint()
        {
            if (!File.Exists(SaveFilePath)) return false;
            EnsureSaveCacheLoaded();
            if (s_CachedSaveData == null) return false;
            return s_CachedSaveData.hasActiveCheckpoint && !string.IsNullOrEmpty(s_CachedSaveData.activeCheckpointId);
        }

        public bool IsCurrentSaveInSoulForm()
        {
            EnsureSaveCacheLoaded();
            return s_CachedSaveData != null ? s_CachedSaveData.isSoulForm : false;
        }

        /// <summary>
        /// هنگام تسخیر هاست در طول بازی، وضعیت چک‌پوینت روی دیسک نباید بازنویسی شود تا در صورت ریست، بازیکن با هاست چک‌پوینت بازگردد.
        /// ذخیره‌سازی روی دیسک فقط و فقط زمانی انجام می‌شود که بازیکن واقعاً به یک چک‌پوینت جدید برسد.
        /// </summary>
        public void EnsureSavedHostUpdated(HostController host)
        {
            // ذخیره روی دیسک در اینجا انجام نمی‌شود؛ فقط هنگام رسیدن به Checkpoint ذخیره انجام می‌گیرد.
        }

        public void UpdateSavedPossessedHost(HostController host, Vector3? checkpointPos = null)
        {
            if (host == null) return;
            try
            {
                SaveData data = null;
                if (File.Exists(SaveFilePath))
                {
                    string json = File.ReadAllText(SaveFilePath);
                    data = JsonUtility.FromJson<SaveData>(json);
                }

                if (data == null || !data.hasActiveCheckpoint)
                {
                    // اگر هنوز فایل سیوی وجود ندارد یا به هیچ چک‌پوینتی نرسیده‌ایم، سیو جعلی ایجاد نکن
                    return;
                }

                data.isSoulForm = false;
                data.currentPossessedHostName = host.gameObject.name;
                Vector3 groundPos = GetGroundedPositionFor(host.transform.position, host.GetComponent<Collider2D>());
                data.playerPosition = groundPos;
                data.playerHealth = host.MaxHealth; // همیشه با سلامتی کامل مطابق اینسپکتور هاست
                data.playerMaxHealth = host.MaxHealth;

                if (data.destroyedEntityNames != null)
                {
                    data.destroyedEntityNames.Remove(host.gameObject.name);
                }
                sessionDestroyedEntities.Remove(host.gameObject.name);

                if (checkpointPos.HasValue && checkpointPos.Value != Vector3.zero)
                {
                    data.checkpointPosition = checkpointPos.Value;
                    CurrentActiveCheckpointPosition = checkpointPos.Value;
                }

                // به‌روزرسانی لیست هاست‌ها
                if (data.hosts == null) data.hosts = new List<HostSaveRecord>();
                bool hostRecordFound = false;
                for (int i = 0; i < data.hosts.Count; i++)
                {
                    var hr = data.hosts[i];
                    if (hr != null && (hr.hostGameObjectName == host.gameObject.name || hr.hostName == host.HostName))
                    {
                        hr.isPossessed = true;
                        hr.isKnockedDown = false;
                        hr.hasEverBeenPossessed = true;
                        hr.currentHealth = data.playerHealth;
                        hr.maxHealth = data.playerMaxHealth;
                        hr.position = groundPos;
                        hostRecordFound = true;
                    }
                    else if (hr != null)
                    {
                        hr.isPossessed = false;
                    }
                }

                if (!hostRecordFound)
                {
                    data.hosts.Add(new HostSaveRecord
                    {
                        hostGameObjectName = host.gameObject.name,
                        hostName = host.HostName,
                        position = groundPos,
                        currentHealth = data.playerHealth,
                        maxHealth = data.playerMaxHealth,
                        isKnockedDown = false,
                        isPossessed = true,
                        hasEverBeenPossessed = true
                    });
                }

                // به‌روزرسانی لیست انمی‌ها
                if (data.enemies != null)
                {
                    foreach (var er in data.enemies)
                    {
                        if (er != null && er.enemyGameObjectName == host.gameObject.name)
                        {
                            er.isPossessed = true;
                            er.isKnockedDown = false;
                            er.hasEverBeenPossessed = true;
                            er.currentHealth = data.playerHealth;
                            er.maxHealth = data.playerMaxHealth;
                            er.isAIActive = false;
                        }
                    }
                }

                data.timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                string updatedJson = JsonUtility.ToJson(data, true);
                File.WriteAllText(SaveFilePath, updatedJson);
                Debug.Log($"<color=green>[SaveManager] ✓ Updated save file: Possessed Host '{host.HostName}' ({host.gameObject.name}), isSoulForm=false</color>");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to update saved possessed host: {ex.Message}");
            }
        }


        private static HashSet<string> s_SavedKnockedDownEntities = new HashSet<string>();
        private static SaveData s_CachedSaveData = null;
        private static bool s_SaveCacheLoaded = false;

        public static void InvalidateSaveCache()
        {
            s_SaveCacheLoaded = false;
            s_CachedSaveData = null;
            s_SavedKnockedDownEntities.Clear();
        }

        public static void EnsureSaveCacheLoaded()
        {
            if (s_SaveCacheLoaded) return;
            s_SavedKnockedDownEntities.Clear();
            s_CachedSaveData = null;
            if (File.Exists(SaveFilePath))
            {
                try
                {
                    string json = File.ReadAllText(SaveFilePath);
                    SaveData data = JsonUtility.FromJson<SaveData>(json);
                    if (data != null)
                    {
                        s_CachedSaveData = data;
                        if (data.hosts != null)
                        {
                            foreach (var h in data.hosts)
                            {
                                if (h != null && h.isKnockedDown && !h.isPossessed)
                                {
                                    s_SavedKnockedDownEntities.Add(h.hostGameObjectName);
                                }
                            }
                        }
                        if (data.enemies != null)
                        {
                            foreach (var e in data.enemies)
                            {
                                if (e != null && e.isKnockedDown && !e.isPossessed)
                                {
                                    s_SavedKnockedDownEntities.Add(e.enemyGameObjectName);
                                }
                            }
                        }
                    }
                }
                catch { }
            }
            s_SaveCacheLoaded = true;
        }

        public static bool IsEntitySavedAsKnockedDown(string entityName)
        {
            if (string.IsNullOrEmpty(entityName)) return false;
            EnsureSaveCacheLoaded();
            return s_SavedKnockedDownEntities.Contains(entityName);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            EnsureSaveCacheLoaded();

            if (enableStartFadeIn)
            {
                EnsureDeathFadeOverlayExists(startBlack: true);
            }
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
            if (sName == "m" || sName.Contains("menu"))
            {
                // در صورتی که وارد منوی اصلی شده‌ایم، پرده مرگ و کنواس ترنزیشن را کاملاً حذف کن تا مانع کلیک نشود
                if (deathFadeOverlay != null)
                {
                    Destroy(deathFadeOverlay.gameObject);
                    deathFadeOverlay = null;
                }
                GameObject dc = GameObject.Find("DeathFadeCanvas");
                if (dc != null) Destroy(dc);
                return;
            }

            if (isRespawning)
            {
                // پروسه مرگ و ریسپاون ترپ توسط کوروتین PlayerDeathAndRespawnRoutine مدیریت می‌شود
                return;
            }

            StartCoroutine(OnManualSceneLoadedRoutine());
        }

        private IEnumerator OnManualSceneLoadedRoutine()
        {
            EnsureDeathFadeOverlayExists(startBlack: true);
            CleanupDuplicateObjects();
            InvalidateSaveCache();
            EnsureSaveCacheLoaded();
            EnsureEnemyFolderExists();
            if (HollowHost.Audio.MusicManager.Instance != null) HollowHost.Audio.MusicManager.Instance.CheckAndPlaySceneMusic();
            yield return null;
            if (autoLoadOnStart && File.Exists(SaveFilePath))
            {
                Load();
            }
            CleanupDuplicateObjects();
            if (PossessionManager.Instance != null && !PossessionManager.Instance.IsSoulForm && PossessionManager.Instance.CurrentHost != null)
            {
                SnapCurrentPlayerToGround();
            }
            yield return new WaitForSecondsRealtime(0.16f);
            if (PossessionManager.Instance != null && !PossessionManager.Instance.IsSoulForm && PossessionManager.Instance.CurrentHost != null)
            {
                SnapCurrentPlayerToGround();
            }
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.SnapToTarget();
            }
            Physics2D.SyncTransforms();
            if (enableStartFadeIn)
            {
                yield return StartCoroutine(FadeFromBlackRoutine(gameStartFadeInDuration));
            }
        }

        private IEnumerator Start()
        {
            if (gameStartFadeInDuration < 1.4f)
            {
                gameStartFadeInDuration = 1.4f;
            }

            CleanupDuplicateObjects();
            EnsureEnemyFolderExists();
            if (HollowHost.Audio.MusicManager.Instance != null) HollowHost.Audio.MusicManager.Instance.CheckAndPlaySceneMusic();

            if (autoLoadOnStart && HasActiveCheckpoint())
            {
                // یک فریم صبر می‌کنیم تا متدهای Awake و Start همه اشیاء صحنه به طور کامل اجرا شوند
                yield return null;
                Load();
                CleanupDuplicateObjects();
            }

            // فیکس دقیق موقعیت پلیر روی زمین قبل از باز شدن تصویر (فقط در صورتی که هاست تسخیر شده باشد و نه در حالت روح)
            if (PossessionManager.Instance != null && !PossessionManager.Instance.IsSoulForm && PossessionManager.Instance.CurrentHost != null)
            {
                SnapCurrentPlayerToGround();
            }

            // صبر کوتاه (حدود ۰.۱۶ ثانیه) برای تثبیت کامل فیزیک، دوربین و کادربندی در تاریکی مطلق
            yield return new WaitForSecondsRealtime(0.16f);

            if (PossessionManager.Instance != null && !PossessionManager.Instance.IsSoulForm && PossessionManager.Instance.CurrentHost != null)
            {
                SnapCurrentPlayerToGround();
            }
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.SnapToTarget();
            }
            Physics2D.SyncTransforms();

            if (enableStartFadeIn)
            {
                yield return StartCoroutine(FadeFromBlackRoutine(gameStartFadeInDuration));
            }
        }

        private void Update()
        {
            // فشردن کلید J برای پاک‌سازی تمام سیوها
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.jKey.wasPressedThisFrame)
            {
                DeleteSaveData();
            }
#else
            if (Input.GetKeyDown(KeyCode.J))
            {
                DeleteSaveData();
            }
#endif
        }

        /// <summary>
        /// تضمین وجود آبجکت والد Enemy در هایررکی
        /// </summary>
        public static GameObject EnsureEnemyFolderExists()
        {
            GameObject enemyFolder = GameObject.Find("Enemy");
            if (enemyFolder == null) enemyFolder = GameObject.Find("Enemies");

            if (enemyFolder == null)
            {
                enemyFolder = new GameObject("Enemy");
                enemyFolder.transform.position = Vector3.zero;
                Debug.Log("[SaveManager] Created hierarchy folder 'Enemy' for enemy placement.");
            }
            return enemyFolder;
        }

        /// <summary>
        /// جمع‌آوری تمام انمی‌های موجود در پوشه Enemy و سراسر صحنه
        /// </summary>
        private List<GameObject> GetAllEnemyGameObjects()
        {
            HashSet<GameObject> enemies = new HashSet<GameObject>();

            // ۱. بررسی پوشه والد Enemy یا Enemies
            GameObject enemyFolder = GameObject.Find("Enemy");
            if (enemyFolder == null) enemyFolder = GameObject.Find("Enemies");

            if (enemyFolder != null)
            {
                foreach (Transform child in enemyFolder.transform)
                {
                    if (child != null && child.gameObject != null)
                    {
                        enemies.Add(child.gameObject);
                    }
                }
            }

            // ۲. بررسی تمام اسکریپت‌های AI در صحنه
            var needles = FindObjectsByType<NeedleAI>(FindObjectsInactive.Include);
            foreach (var n in needles) if (n != null) enemies.Add(n.gameObject);

            var giants = FindObjectsByType<GiantAI>(FindObjectsInactive.Include);
            foreach (var g in giants) if (g != null) enemies.Add(g.gameObject);

            var chimes = FindObjectsByType<ChimeAI>(FindObjectsInactive.Include);
            foreach (var c in chimes) if (c != null) enemies.Add(c.gameObject);

            var bosses = FindObjectsByType<BossAI>(FindObjectsInactive.Include);
            foreach (var b in bosses) if (b != null) enemies.Add(b.gameObject);

            var hosts = FindObjectsByType<HostController>(FindObjectsInactive.Include);
            foreach (var h in hosts) if (h != null) enemies.Add(h.gameObject);

            // ۳. بررسی اشیائی با تگ Enemy
            var tagged = GameObject.FindGameObjectsWithTag("Enemy");
            foreach (var t in tagged) if (t != null) enemies.Add(t);

            return new List<GameObject>(enemies);
        }

        /// <summary>
        /// ذخیره‌سازی جامع داده‌های بازی در چک‌پوینت به صورت JSON
        /// </summary>
        public void Save(string checkpointId, Vector3 checkpointPosition)
        {
            try
            {
                CurrentActiveCheckpointPosition = checkpointPosition;
                if (!string.IsNullOrEmpty(checkpointId))
                {
                    sessionActivatedCheckpoints.Add(checkpointId);
                }

                SaveData data = new SaveData();

                // اگر فایل سیو قبلی وجود دارد، لیست چک‌پوینت‌های قبلاً فعال‌شده را حفظ کن
                if (File.Exists(SaveFilePath))
                {
                    try
                    {
                        string existingJson = File.ReadAllText(SaveFilePath);
                        SaveData oldData = JsonUtility.FromJson<SaveData>(existingJson);
                        if (oldData != null)
                        {
                            if (oldData.activatedCheckpointIds != null)
                            {
                                data.activatedCheckpointIds = new List<string>(oldData.activatedCheckpointIds);
                                foreach (var aid in oldData.activatedCheckpointIds)
                                {
                                    if (!string.IsNullOrEmpty(aid)) sessionActivatedCheckpoints.Add(aid);
                                }
                            }
                            if (oldData.passedPillarIds != null)
                            {
                                foreach (var pid in oldData.passedPillarIds) sessionPassedPillars.Add(pid);
                            }
                            if (oldData.usedTowerHeartIds != null)
                            {
                                foreach (var tid in oldData.usedTowerHeartIds) sessionUsedTowerHearts.Add(tid);
                            }
                            if (oldData.destroyedEntityNames != null)
                            {
                                foreach (var name in oldData.destroyedEntityNames) sessionDestroyedEntities.Add(name);
                            }
                            if (oldData.triggeredTransitionIds != null)
                            {
                                foreach (var tid in oldData.triggeredTransitionIds) sessionTriggeredTransitions.Add(tid);
                            }
                            if (oldData.disabledBackgroundNames != null)
                            {
                                foreach (var db in oldData.disabledBackgroundNames) sessionDisabledBackgrounds.Add(db);
                            }
                            if (string.IsNullOrEmpty(sessionActiveLevelTransitionId) && !string.IsNullOrEmpty(oldData.activeLevelTransitionId))
                            {
                                sessionActiveLevelTransitionId = oldData.activeLevelTransitionId;
                            }
                        }
                    }
                    catch { }
                }

                if (data.activatedCheckpointIds == null)
                {
                    data.activatedCheckpointIds = new List<string>();
                }
                foreach (var id in sessionActivatedCheckpoints)
                {
                    if (!string.IsNullOrEmpty(id) && !data.activatedCheckpointIds.Contains(id))
                    {
                        data.activatedCheckpointIds.Add(id);
                    }
                }
                if (!string.IsNullOrEmpty(checkpointId) && !data.activatedCheckpointIds.Contains(checkpointId))
                {
                    data.activatedCheckpointIds.Add(checkpointId);
                }

                data.timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                data.hasActiveCheckpoint = true;
                data.activeCheckpointId = checkpointId;
                data.checkpointPosition = checkpointPosition;

                // ۱. وضعیت تسخیر و پلیر
                if (PossessionManager.Instance != null)
                {
                    data.isSoulForm = PossessionManager.Instance.IsSoulForm;
                    if (!PossessionManager.Instance.IsSoulForm && PossessionManager.Instance.CurrentHost != null)
                    {
                        var curHost = PossessionManager.Instance.CurrentHost;
                        data.currentPossessedHostName = curHost.gameObject.name;
                        Vector3 hostGroundPos = GetGroundedPositionFor(checkpointPosition, curHost.GetComponent<Collider2D>());
                        hostGroundPos.x = checkpointPosition.x;
                        data.playerPosition = hostGroundPos;
                        data.playerHealth = curHost.CurrentHealth;
                        data.playerMaxHealth = curHost.MaxHealth;
                    }
                    else if (PossessionManager.Instance.Soul != null)
                    {
                        data.currentPossessedHostName = "";
                        data.playerPosition = new Vector3(checkpointPosition.x, checkpointPosition.y + 1.2f, PossessionManager.Instance.Soul.transform.position.z);
                        data.playerHealth = PlayerHUD.Instance != null ? PlayerHUD.Instance.CurrentHealth : 300f;
                        data.playerMaxHealth = PlayerHUD.Instance != null ? PlayerHUD.Instance.MaxHealth : 300f;
                    }
                }

                // ۲. شارژ ابیلیتی‌ها
                if (PlayerHUD.Instance != null)
                {
                    data.weaponAbilityCharge = PlayerHUD.Instance.GetWeaponCharge();
                    data.dashAbilityCharge = PlayerHUD.Instance.GetDashCharge();
                }

                // ۳. وضعیت تمام هاست‌های موجود در صحنه
                HostController[] allHosts = FindObjectsByType<HostController>();
                foreach (var host in allHosts)
                {
                    if (host == null) continue;

                    Vector3 hostPos = host.transform.position;
                    if (host.IsPossessed || host.gameObject.name == data.currentPossessedHostName)
                    {
                        hostPos = GetGroundedPositionFor(checkpointPosition, host.GetComponent<Collider2D>());
                        hostPos.x = checkpointPosition.x;
                    }

                    float hostHp = host.CurrentHealth;
                    float hostMaxHp = host.MaxHealth;

                    HostSaveRecord record = new HostSaveRecord
                    {
                        hostGameObjectName = host.gameObject.name,
                        hostName = host.HostName,
                        position = hostPos,
                        currentHealth = hostHp,
                        maxHealth = hostMaxHp,
                        isKnockedDown = host.IsKnockedDown,
                        isPossessed = host.IsPossessed,
                        hasEverBeenPossessed = host.HasEverBeenPossessed
                    };

                    var sr = host.GetComponentInChildren<SpriteRenderer>();
                    if (sr != null)
                    {
                        record.sortingOrder = sr.sortingOrder;
                    }

                    data.hosts.Add(record);
                }

                // ۴. وضعیت تمام انمی‌ها و هاست‌های پوشه Enemy و سراسر صحنه
                List<GameObject> allEnemyObjects = GetAllEnemyGameObjects();
                foreach (var enemyObj in allEnemyObjects)
                {
                    if (enemyObj == null) continue;

                    EnemySaveRecord rec = new EnemySaveRecord
                    {
                        enemyGameObjectName = enemyObj.name,
                        position = enemyObj.transform.position,
                        tag = enemyObj.tag
                    };

                    var needle = enemyObj.GetComponent<NeedleAI>();
                    var giant = enemyObj.GetComponent<GiantAI>();
                    var chime = enemyObj.GetComponent<ChimeAI>();
                    var boss = enemyObj.GetComponent<BossAI>();
                    var host = enemyObj.GetComponent<HostController>();

                    if (host != null && host.IsPossessed)
                    {
                        rec.characterType = host.HostName;
                        rec.isPossessed = true;
                        rec.isKnockedDown = false;
                        rec.currentHealth = host.CurrentHealth;
                        rec.maxHealth = host.MaxHealth;
                        rec.hasEverBeenPossessed = true;
                        rec.isAIActive = false;
                    }
                    else if (needle != null)
                    {
                        rec.characterType = host != null ? host.HostName : "Needle";
                        rec.currentHealth = (host != null && (host.HasEverBeenPossessed || host.StartKnockedDown)) ? host.CurrentHealth : needle.CurrentHealth;
                        rec.maxHealth = (host != null) ? host.MaxHealth : needle.MaxHealth;
                        rec.isKnockedDown = needle.IsKnockedDown || (host != null && host.IsKnockedDown);
                        rec.isAIActive = needle.enabled && !rec.isKnockedDown;
                        rec.isPossessed = false;
                        rec.hasEverBeenPossessed = host != null && host.HasEverBeenPossessed;
                    }
                    else if (giant != null)
                    {
                        rec.characterType = host != null ? host.HostName : "Giant";
                        rec.enemyLevel = (int)giant.Level;
                        rec.currentHealth = (host != null && (host.HasEverBeenPossessed || host.StartKnockedDown)) ? host.CurrentHealth : giant.CurrentHealth;
                        rec.maxHealth = (host != null) ? host.MaxHealth : giant.MaxHealth;
                        rec.isKnockedDown = giant.IsKnockedDown || (host != null && host.IsKnockedDown);
                        rec.isAIActive = giant.enabled && !rec.isKnockedDown;
                        rec.isPossessed = false;
                        rec.hasEverBeenPossessed = host != null && host.HasEverBeenPossessed;
                    }
                    else if (chime != null)
                    {
                        rec.characterType = host != null ? host.HostName : "Chime";
                        rec.currentHealth = (host != null && (host.HasEverBeenPossessed || host.StartKnockedDown)) ? host.CurrentHealth : chime.CurrentHealth;
                        rec.maxHealth = (host != null) ? host.MaxHealth : chime.MaxHealth;
                        rec.isKnockedDown = chime.IsKnockedDown || (host != null && host.IsKnockedDown);
                        rec.isAIActive = chime.enabled && !rec.isKnockedDown;
                        rec.isPossessed = false;
                        rec.hasEverBeenPossessed = host != null && host.HasEverBeenPossessed;
                    }
                    else if (boss != null)
                    {
                        rec.characterType = "Boss";
                        rec.currentHealth = boss.CurrentHealth;
                        rec.maxHealth = boss.MaxHealth;
                        rec.isKnockedDown = boss.IsKnockedDown;
                        rec.isAIActive = boss.enabled;
                        rec.isPossessed = false;
                        rec.hasEverBeenPossessed = false;
                    }
                    else if (host != null)
                    {
                        rec.characterType = host.HostName;
                        rec.isPossessed = host.IsPossessed;
                        rec.isKnockedDown = host.IsKnockedDown;
                        rec.currentHealth = host.CurrentHealth;
                        rec.maxHealth = host.MaxHealth;
                        rec.hasEverBeenPossessed = host.HasEverBeenPossessed;
                        rec.isAIActive = false;
                    }

                    data.enemies.Add(rec);
                }

                // ۵. وضعیت موانع ستونی و پاک‌سازی انمی‌های قبل از ستون
                var pillars = FindObjectsByType<HollowHost.Environment.RuinedPillarBarrier>(FindObjectsInactive.Include);
                foreach (var p in pillars)
                {
                    if (p.IsLockedDown)
                    {
                        sessionPassedPillars.Add(p.PillarId);
                    }
                }
                data.passedPillarIds = new List<string>(sessionPassedPillars);
                data.destroyedEntityNames = new List<string>(sessionDestroyedEntities);

                // تاور هارت‌های مصرف شده (Tower Hearts used)
                var towers = FindObjectsByType<HollowHost.Environment.TowerHeart>(FindObjectsInactive.Include);
                foreach (var t in towers)
                {
                    if (t.IsUsed)
                    {
                        sessionUsedTowerHearts.Add(t.TowerId);
                    }
                }
                data.usedTowerHeartIds = new List<string>(sessionUsedTowerHearts);

                // ۶. وضعیت دوربین، باندها، بایوم و ترنزیشن مرحله
                if (CameraFollow.Instance != null)
                {
                    data.hasCustomCameraBounds = true;
                    data.cameraUseBounds = CameraFollow.Instance.UseBounds;
                    data.cameraMinBounds = CameraFollow.Instance.MinBounds;
                    data.cameraMaxBounds = CameraFollow.Instance.MaxBounds;
                }

                if (!string.IsNullOrEmpty(checkpointId) && checkpointId.StartsWith("BiomeTransition_"))
                {
                    string tid = checkpointId.Substring("BiomeTransition_".Length);
                    int lastUnder = tid.LastIndexOf('_');
                    if (lastUnder > 0) tid = tid.Substring(0, lastUnder);
                    sessionActiveLevelTransitionId = tid;
                    sessionTriggeredTransitions.Add(tid);
                }

                data.activeLevelTransitionId = sessionActiveLevelTransitionId;
                data.triggeredTransitionIds = new List<string>(sessionTriggeredTransitions);
                data.disabledBackgroundNames = new List<string>(sessionDisabledBackgrounds);
                if (ParallaxBackground.Instance != null && ParallaxBackground.Instance.gameObject.activeInHierarchy)
                {
                    data.activeBackgroundName = ParallaxBackground.Instance.gameObject.name;
                }

                if (HollowHost.Audio.MusicManager.Instance != null && HollowHost.Audio.MusicManager.Instance.CurrentClip != null)
                {
                    data.activeMusicClipName = HollowHost.Audio.MusicManager.Instance.CurrentClip.name;
                }

                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(SaveFilePath, json);
                InvalidateSaveCache();
                EnsureSaveCacheLoaded();

                Debug.Log($"<color=green>[SaveManager] ✓ Game successfully saved to JSON at Checkpoint '{checkpointId}'!</color>\nFile: {SaveFilePath}\nSaved {data.hosts.Count} hosts and {data.enemies.Count} enemies.");

                // نمایش بنر اعلان ذخیره بازی در بالای صفحه با انیمیشن فید ۱.۵ ثانیه‌ای
                GameSavedUI.ShowSavedNotification();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to save game: {ex.Message}");
            }
        }

        /// <summary>
        /// بارگذاری اطلاعات ذخیره شده از چک‌پوینت
        /// </summary>
        public bool Load()
        {
            if (!File.Exists(SaveFilePath))
            {
                Debug.Log("[SaveManager] No save file found.");
                return false;
            }

            try
            {
                string json = File.ReadAllText(SaveFilePath);
                SaveData data = JsonUtility.FromJson<SaveData>(json);
                if (data == null) return false;

                CurrentActiveCheckpointPosition = data.checkpointPosition;
                if (!string.IsNullOrEmpty(data.activeCheckpointId))
                {
                    sessionActivatedCheckpoints.Add(data.activeCheckpointId);
                }
                if (data.activatedCheckpointIds != null)
                {
                    foreach (var id in data.activatedCheckpointIds)
                    {
                        if (!string.IsNullOrEmpty(id)) sessionActivatedCheckpoints.Add(id);
                    }
                }

                // ۰. پاک‌سازی قطعی موجودات نابود شده قبل از هرگونه ساخت یا مقداردهی مجدد
                if (data.destroyedEntityNames != null)
                {
                    foreach (var name in data.destroyedEntityNames)
                    {
                        if (string.IsNullOrEmpty(name)) continue;
                        // هرگز هاست تسخیر شده ثبت‌شده در سیو را دیستروی نکن
                        if (!string.IsNullOrEmpty(data.currentPossessedHostName) && name == data.currentPossessedHostName) continue;
                        sessionDestroyedEntities.Add(name);
                        GameObject obj = FindGameObjectByNameAnywhere(name);
                        if (obj != null) Destroy(obj);
                    }
                }

                // ۱. تعیین قطعی هاست هدف تسخیر شده (targetPossessedHost) پیش از دستکاری هاست‌ها
                HostController[] allHosts = FindObjectsByType<HostController>(FindObjectsInactive.Include);
                Dictionary<string, HostController> hostDict = new Dictionary<string, HostController>();
                foreach (var h in allHosts)
                {
                    if (h != null && !hostDict.ContainsKey(h.gameObject.name))
                    {
                        hostDict.Add(h.gameObject.name, h);
                    }
                }

                HostController targetPossessedHost = null;

                if (!data.isSoulForm && !string.IsNullOrEmpty(data.currentPossessedHostName))
                {
                    // الف: جستجو بر اساس نام دقیق
                    if (hostDict.TryGetValue(data.currentPossessedHostName, out HostController exactHost))
                    {
                        targetPossessedHost = exactHost;
                    }

                    // ب: جستجو بر اساس نام تمیز (بدون کلون و پیشوند)
                    if (targetPossessedHost == null)
                    {
                        string cleanSavedName = data.currentPossessedHostName.Replace("(Clone)", "").Trim();
                        foreach (var h in allHosts)
                        {
                            if (h != null && h.gameObject.name.Replace("(Clone)", "").Trim().Equals(cleanSavedName, StringComparison.OrdinalIgnoreCase))
                            {
                                targetPossessedHost = h;
                                break;
                            }
                        }
                    }

                    // ج: جستجو بر اساس نوع هاست (HostName)
                    if (targetPossessedHost == null)
                    {
                        foreach (var h in allHosts)
                        {
                            if (h != null && !string.IsNullOrEmpty(h.HostName) &&
                                (data.currentPossessedHostName.IndexOf(h.HostName, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 h.HostName.IndexOf(data.currentPossessedHostName, StringComparison.OrdinalIgnoreCase) >= 0))
                            {
                                targetPossessedHost = h;
                                break;
                            }
                        }
                    }

                    // د: جستجو بر اساس فلگ isPossessed در لیست هاست‌های سیو
                    if (targetPossessedHost == null && data.hosts != null)
                    {
                        foreach (var rec in data.hosts)
                        {
                            if (rec != null && rec.isPossessed && hostDict.TryGetValue(rec.hostGameObjectName, out HostController ph))
                            {
                                targetPossessedHost = ph;
                                break;
                            }
                        }
                    }

                    // ه: در صورتی که نام تمیز یا تطابق مستقیم یافت نشد، فقط بر اساس آرکیتایپ ذخیره‌شده (Ran, Giant, Javelin) جستجو کن و هرگز نوع کاراکتر نامربوط را تسخیر نکن
                    if (targetPossessedHost == null && allHosts.Length > 0 && !string.IsNullOrEmpty(data.currentPossessedHostName))
                    {
                        string targetArchetype = "";
                        string savedNameLower = data.currentPossessedHostName.ToLower();
                        if (savedNameLower.Contains("ran") || savedNameLower.Contains("needle")) targetArchetype = "Ran";
                        else if (savedNameLower.Contains("giant") || savedNameLower.Contains("colossus")) targetArchetype = "Giant";
                        else if (savedNameLower.Contains("javelin") || savedNameLower.Contains("pierce")) targetArchetype = "Javelin";

                        if (!string.IsNullOrEmpty(targetArchetype))
                        {
                            float minDst = float.MaxValue;
                            Vector3 refPos = data.checkpointPosition != Vector3.zero ? data.checkpointPosition : data.playerPosition;
                            foreach (var h in allHosts)
                            {
                                if (h == null) continue;
                                if (!string.IsNullOrEmpty(h.HostName) && h.HostName.IndexOf(targetArchetype, StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    float d = Vector2.Distance(h.transform.position, refPos);
                                    if (d < minDst)
                                    {
                                        minDst = d;
                                        targetPossessedHost = h;
                                    }
                                }
                            }
                        }
                    }
                }

                // ۲. بازگردانی هاست تسخیر شده یا روح بازیکن در محل چک‌پوینت با همان سلامتی دقیق
                HashSet<string> handledObjects = new HashSet<string>();

                if (targetPossessedHost != null)
                {
                    handledObjects.Add(targetPossessedHost.gameObject.name);

                    Vector3 targetPos = data.checkpointPosition != Vector3.zero
                        ? GetGroundedPositionFor(data.checkpointPosition, targetPossessedHost.GetComponent<Collider2D>())
                        : GetGroundedPositionFor(data.playerPosition, targetPossessedHost.GetComponent<Collider2D>());
                    if (data.checkpointPosition != Vector3.zero)
                    {
                        targetPos.x = data.checkpointPosition.x;
                    }

                    targetPossessedHost.transform.position = targetPos;

                    float maxHpToRestore = (targetPossessedHost.MaxHealth > 0f) ? targetPossessedHost.MaxHealth : ((data.playerMaxHealth > 0f) ? data.playerMaxHealth : 300f);
                    float hpToRestore = (data.playerHealth > 0f) ? Mathf.Min(data.playerHealth, maxHpToRestore) : maxHpToRestore;

                    targetPossessedHost.gameObject.tag = "Player";
                    targetPossessedHost.HasEverBeenPossessed = true;
                    targetPossessedHost.SetHealthDirect(hpToRestore, maxHpToRestore);

                    if (PossessionManager.Instance != null)
                    {
                        PossessionManager.Instance.PossessHostInstant(targetPossessedHost, hpToRestore, maxHpToRestore);
                        PossessionManager.Instance.ClearAllHostHighlights();
                    }

                    targetPossessedHost.ForceGroundedState();
                    UI.EnemyHealthBar.DestroyOrHideBarFor(targetPossessedHost.transform);
                    Time.timeScale = 1.0f;
                }
                else if (PossessionManager.Instance != null)
                {
                    PossessionManager.Instance.EnterSoulAstralMode();
                    if (PossessionManager.Instance.Soul != null)
                    {
                        Vector3 soulPos = data.checkpointPosition != Vector3.zero
                            ? new Vector3(data.checkpointPosition.x, data.checkpointPosition.y + 1.2f, PossessionManager.Instance.Soul.transform.position.z)
                            : data.playerPosition;
                        PossessionManager.Instance.Soul.transform.position = soulPos;
                    }
                }

                // ۳. بازگردانی وضعیت انمی‌ها و هاست‌های دیگر در یک پاس یکتا بدون تداخل
                if (data.enemies != null)
                {
                    foreach (var record in data.enemies)
                    {
                        if (record == null || string.IsNullOrEmpty(record.enemyGameObjectName)) continue;
                        if (handledObjects.Contains(record.enemyGameObjectName)) continue;

                        GameObject obj = FindGameObjectByNameAnywhere(record.enemyGameObjectName);
                        if (obj == null) continue;
                        handledObjects.Add(record.enemyGameObjectName);

                        if (targetPossessedHost != null && obj == targetPossessedHost.gameObject) continue;

                        obj.transform.position = record.position;
                        if (targetPossessedHost != null && Vector2.Distance(obj.transform.position, targetPossessedHost.transform.position) < 1.8f)
                        {
                            obj.transform.position = new Vector3(targetPossessedHost.transform.position.x - 2.5f, obj.transform.position.y, obj.transform.position.z);
                        }

                        var needle = obj.GetComponent<NeedleAI>();
                        var giant = obj.GetComponent<GiantAI>();
                        var chime = obj.GetComponent<ChimeAI>();
                        var boss = obj.GetComponent<BossAI>();
                        var host = obj.GetComponent<HostController>();

                        bool isVessel = record.hasEverBeenPossessed || record.isKnockedDown || (host != null && host.HasEverBeenPossessed);

                        if (isVessel)
                        {
                            // کالبد رها شده / ناک‌داون شده با همان اچ‌پی و وضعیت
                            obj.tag = "Untagged";
                            float vesselMaxHp = (host != null && host.MaxHealth > 0f) ? host.MaxHealth : (record.maxHealth > 0f ? record.maxHealth : 300f);
                            float vesselHp = (record.currentHealth > 0f) ? Mathf.Min(record.currentHealth, vesselMaxHp) : vesselMaxHp;

                            if (host != null)
                            {
                                host.HasEverBeenPossessed = true;
                                host.SetHealthDirect(vesselHp, vesselMaxHp);
                                host.ForceKnockDownRestDirect();
                            }
                            if (needle != null) { needle.enabled = false; needle.KnockDownDirectRest(); }
                            if (giant != null) { giant.enabled = false; giant.KnockDownDirectRest(); }
                            if (chime != null) { chime.enabled = false; chime.KnockDownDirectRest(); }
                            if (boss != null) { boss.enabled = false; boss.KnockDownDirectRest(); }
                            UI.EnemyHealthBar.DestroyOrHideBarFor(obj.transform);
                        }
                        else
                        {
                            // انمی فعال زنده
                            obj.tag = "Enemy";
                            float enemyMaxHp = record.maxHealth;
                            if (needle != null && (enemyMaxHp == 300f || enemyMaxHp <= 0f)) enemyMaxHp = needle.MaxHealth;
                            else if (giant != null && (enemyMaxHp == 300f || enemyMaxHp <= 0f)) enemyMaxHp = giant.MaxHealth;
                            else if (chime != null && (enemyMaxHp == 300f || enemyMaxHp <= 0f)) enemyMaxHp = chime.MaxHealth;
                            else if (boss != null && (enemyMaxHp <= 0f)) enemyMaxHp = boss.MaxHealth;

                            float enemyHp = Mathf.Clamp(record.currentHealth, 1f, enemyMaxHp);

                            if (giant != null && record.enemyLevel > 0)
                            {
                                giant.SetLevel((GiantLevel)record.enemyLevel, forceApply: true);
                            }

                            if (needle != null) needle.ResetToAliveState(enemyHp, enemyMaxHp);
                            else if (giant != null) giant.ResetToAliveState(enemyHp, enemyMaxHp);
                            else if (chime != null) chime.ResetToAliveState(enemyHp, enemyMaxHp);
                            else if (boss != null) boss.ResetToAliveState(enemyHp, enemyMaxHp);
                            else if (host != null) host.ResetToAliveState(enemyHp, enemyMaxHp);
                        }
                    }
                }

                if (data.hosts != null)
                {
                    foreach (var record in data.hosts)
                    {
                        if (record == null || string.IsNullOrEmpty(record.hostGameObjectName)) continue;
                        if (handledObjects.Contains(record.hostGameObjectName)) continue;

                        GameObject obj = FindGameObjectByNameAnywhere(record.hostGameObjectName);
                        if (obj == null) continue;
                        handledObjects.Add(record.hostGameObjectName);

                        if (targetPossessedHost != null && obj == targetPossessedHost.gameObject) continue;

                        obj.transform.position = record.position;

                        var host = obj.GetComponent<HostController>();
                        var needle = obj.GetComponent<NeedleAI>();
                        var giant = obj.GetComponent<GiantAI>();
                        var chime = obj.GetComponent<ChimeAI>();

                        bool isVessel = record.hasEverBeenPossessed || record.isKnockedDown || (host != null && host.HasEverBeenPossessed);

                        if (isVessel)
                        {
                            obj.tag = "Untagged";
                            float vesselMaxHp = record.maxHealth > 0f ? record.maxHealth : (host != null ? host.MaxHealth : 300f);
                            float vesselHp = Mathf.Clamp(record.currentHealth, 0f, vesselMaxHp);

                            if (host != null)
                            {
                                host.HasEverBeenPossessed = true;
                                host.SetHealthDirect(vesselHp, vesselMaxHp);
                                host.ForceKnockDownRestDirect();
                            }
                            if (needle != null) { needle.enabled = false; needle.KnockDownDirectRest(); }
                            if (giant != null) { giant.enabled = false; giant.KnockDownDirectRest(); }
                            if (chime != null) { chime.enabled = false; chime.KnockDownDirectRest(); }
                            UI.EnemyHealthBar.DestroyOrHideBarFor(obj.transform);
                        }
                        else
                        {
                            obj.tag = "Enemy";
                            float enemyMaxHp = record.maxHealth > 0f ? record.maxHealth : (host != null ? host.MaxHealth : 100f);
                            float enemyHp = Mathf.Clamp(record.currentHealth, 1f, enemyMaxHp);
                            if (host != null) host.ResetToAliveState(enemyHp, enemyMaxHp);
                            else if (needle != null) needle.ResetToAliveState(enemyHp, enemyMaxHp);
                        }
                    }
                }

                // ۴. بازگردانی نوار سلامت و شارژ ابیلیتی‌ها در HUD
                if (PlayerHUD.Instance != null)
                {
                    float healthToRestore = (data.playerHealth > 0f) ? data.playerHealth : 300f;
                    float maxHealthToRestore = (data.playerMaxHealth > 0f) ? data.playerMaxHealth : 300f;
                    if (targetPossessedHost != null)
                    {
                        healthToRestore = targetPossessedHost.CurrentHealth;
                        maxHealthToRestore = targetPossessedHost.MaxHealth;
                        PlayerHUD.Instance.SetHost(targetPossessedHost.HostName, healthToRestore, maxHealthToRestore, isFirstPossession: false);
                    }
                    else
                    {
                        PlayerHUD.Instance.UpdateHealth(healthToRestore, maxHealthToRestore, animate: false);
                    }
                    PlayerHUD.Instance.SetAbilityCharges(data.weaponAbilityCharge, data.dashAbilityCharge);
                }

                // ۵. به‌روزرسانی دروازه‌ها و سنگ‌های چک‌پوینت در صحنه
                Checkpoint[] checkpoints = FindObjectsByType<Checkpoint>();
                foreach (var cp in checkpoints)
                {
                    bool shouldBeActive = sessionActivatedCheckpoints.Contains(cp.CheckpointId) ||
                                         cp.CheckpointId == data.activeCheckpointId ||
                                         (data.activatedCheckpointIds != null && data.activatedCheckpointIds.Contains(cp.CheckpointId));
                    if (shouldBeActive)
                    {
                        sessionActivatedCheckpoints.Add(cp.CheckpointId);
                    }
                    cp.SetState(shouldBeActive);
                }

                // ۷. مقداردهی ستون‌های قفل‌شده
                if (data.passedPillarIds != null)
                {
                    foreach (var pid in data.passedPillarIds)
                    {
                        sessionPassedPillars.Add(pid);
                    }
                    var allPillars = FindObjectsByType<HollowHost.Environment.RuinedPillarBarrier>(FindObjectsInactive.Include);
                    foreach (var p in allPillars)
                    {
                        if (data.passedPillarIds.Contains(p.PillarId))
                        {
                            p.InitializeFromSave();
                        }
                    }
                }

                // مقداردهی تاور هارت‌ها بر اساس آخرین چک‌پوینت ذخیره‌شده
                sessionUsedTowerHearts.Clear();
                if (data.usedTowerHeartIds != null)
                {
                    foreach (var tid in data.usedTowerHeartIds)
                    {
                        if (!string.IsNullOrEmpty(tid))
                        {
                            sessionUsedTowerHearts.Add(tid);
                        }
                    }
                }

                var allTowers = FindObjectsByType<HollowHost.Environment.TowerHeart>(FindObjectsInactive.Include);
                foreach (var t in allTowers)
                {
                    if (t != null)
                    {
                        if (sessionUsedTowerHearts.Contains(t.TowerId))
                        {
                            t.SetUsedDirect();
                        }
                        else
                        {
                            t.ResetToActive();
                        }
                    }
                }

                // ۸. بازیابی وضعیت بایوم، ترنزیشن لول جدید و غیرفعال‌سازی بک‌گراند قبلی
                LevelTransitionTrigger[] transitions = FindObjectsByType<LevelTransitionTrigger>(FindObjectsInactive.Include);
                LevelTransitionTrigger activeTriggerToApply = null;

                foreach (var tr in transitions)
                {
                    if (tr == null) continue;

                    // تریگرهایی که جلوتر از چک‌پوینت قرار دارند (مانند تریگر ورود به باس وقتی در چک‌پوینت قبل از باس اسپاون شده‌ایم)،
                    // هرگز نباید در حالت Triggered یا Active قرار گیرند؛ بازیکن باید بتواند همواره مجدداً از آن‌ها عبور کند!
                    bool isAheadOfCheckpoint = data.checkpointPosition != Vector3.zero && tr.transform.position.x > data.checkpointPosition.x + 0.5f;

                    if (isAheadOfCheckpoint)
                    {
                        tr.ResetTriggerState();
                        continue;
                    }

                    bool isMatch = false;
                    if (!string.IsNullOrEmpty(data.activeLevelTransitionId) && tr.TriggerId == data.activeLevelTransitionId)
                    {
                        isMatch = true;
                    }
                    else if (data.triggeredTransitionIds != null && data.triggeredTransitionIds.Contains(tr.TriggerId))
                    {
                        isMatch = true;
                    }
                    else if (!string.IsNullOrEmpty(data.activeCheckpointId) && data.activeCheckpointId.Contains(tr.gameObject.name))
                    {
                        isMatch = true;
                    }
                    else if (data.checkpointPosition.x > tr.transform.position.x)
                    {
                        isMatch = true;
                    }

                    if (isMatch)
                    {
                        tr.MarkAsTriggered();
                        activeTriggerToApply = tr;
                        sessionTriggeredTransitions.Add(tr.TriggerId);
                        sessionActiveLevelTransitionId = tr.TriggerId;
                    }
                }

                if (activeTriggerToApply != null)
                {
                    activeTriggerToApply.ApplyTransitionInstant();
                }

                // بازگردانی دقیق موسیقی قطعه/بایوم ذخیره‌شده در چک‌پوینت
                if (!string.IsNullOrEmpty(data.activeMusicClipName) && HollowHost.Audio.MusicManager.Instance != null)
                {
                    HollowHost.Audio.MusicManager.Instance.PlayMusicByName(data.activeMusicClipName);
                }

                // غیرفعال‌سازی بک‌گراندهای ثبت‌شده در سیو
                if (data.disabledBackgroundNames != null)
                {
                    foreach (var dbName in data.disabledBackgroundNames)
                    {
                        sessionDisabledBackgrounds.Add(dbName);
                        GameObject dbObj = GameObject.Find(dbName);
                        if (dbObj != null) dbObj.SetActive(false);
                    }
                }

                // اعمال دقیق باند دوربین از فایل ذخیره
                if (data.hasCustomCameraBounds && CameraFollow.Instance != null)
                {
                    CameraFollow.Instance.SetBounds(data.cameraMinBounds, data.cameraMaxBounds, data.cameraUseBounds);
                }

                // ۹. اسنپ آنی دوربین روی پلیر لودشده بدون معلق ماندن
                if (CameraFollow.Instance != null)
                {
                    Transform camTarget = targetPossessedHost != null ? targetPossessedHost.transform : (PossessionManager.Instance != null && PossessionManager.Instance.Soul != null ? PossessionManager.Instance.Soul.transform : null);
                    if (camTarget != null)
                    {
                        CameraFollow.Instance.SetTarget(camTarget, true);
                        CameraFollow.Instance.SnapToTarget();
                    }
                }

                SnapCurrentPlayerToGround();
                if (CameraFollow.Instance != null)
                {
                    CameraFollow.Instance.SnapToTarget();
                }
                Physics2D.SyncTransforms();

                Debug.Log($"<color=cyan>[SaveManager] ✓ Loaded game state from JSON! Active Checkpoint: '{data.activeCheckpointId}'</color>");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to load save data: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// بررسی اینکه آیا چک‌پوینت مشخصی قبلاً در سیو فعال بوده است یا خیر
        /// </summary>
        public bool IsCheckpointSavedAsActive(string checkpointId)
        {
            if (string.IsNullOrEmpty(checkpointId)) return false;
            if (sessionActivatedCheckpoints.Contains(checkpointId)) return true;
            if (checkpointId.EndsWith("_1") && sessionActivatedCheckpoints.Contains("Checkpoint_Ground_1")) return true;
            if (checkpointId == "Checkpoint_Ground_1" && sessionActivatedCheckpoints.Contains("Checkpoint_1")) return true;

            if (!File.Exists(SaveFilePath)) return false;

            try
            {
                string json = File.ReadAllText(SaveFilePath);
                SaveData data = JsonUtility.FromJson<SaveData>(json);
                if (data == null) return false;

                if (data.activeCheckpointId == checkpointId) return true;
                if (data.activatedCheckpointIds != null && data.activatedCheckpointIds.Contains(checkpointId)) return true;

                // پشتیبانی از فایل سیو قدیمی Checkpoint_Ground_1 فقط برای چک‌پوینت اول (X < 10)
                if (checkpointId.EndsWith("_1") &&
                    (data.activeCheckpointId == "Checkpoint_Ground_1" ||
                     (data.activatedCheckpointIds != null && data.activatedCheckpointIds.Contains("Checkpoint_Ground_1"))))
                {
                    return true;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        private GameObject FindGameObjectByNameAnywhere(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var active = GameObject.Find(name);
            if (active != null) return active;

            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            foreach (var root in roots)
            {
                var transforms = root.GetComponentsInChildren<Transform>(true);
                foreach (var t in transforms)
                {
                    if (t.gameObject.name == name) return t.gameObject;
                }
            }
            return null;
        }

        /// <summary>
        /// حذف فایل ذخیره با کلید J
        /// </summary>
        public void DeleteSaveData()
        {
            if (File.Exists(SaveFilePath))
            {
                File.Delete(SaveFilePath);
                InvalidateSaveCache();
                Debug.Log("<color=yellow>[SaveManager] ✓ Save data JSON deleted by pressing 'J' key!</color>");
            }
            else
            {
                InvalidateSaveCache();
                Debug.Log("[SaveManager] No save data found to delete.");
            }

            sessionActivatedCheckpoints.Clear();
            CurrentActiveCheckpointPosition = Vector3.zero;

            // ریست کردن تمام چک‌پوینت‌های صحنه به حالت خاموش
            Checkpoint[] checkpoints = FindObjectsByType<Checkpoint>();
            foreach (var cp in checkpoints)
            {
                cp.ForceResetState();
            }

            sessionPassedPillars.Clear();
            sessionDestroyedEntities.Clear();
            sessionUsedTowerHearts.Clear();
            sessionTriggeredTransitions.Clear();
            sessionDisabledBackgrounds.Clear();
            sessionActiveLevelTransitionId = "";

            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.ResetToInitialBounds();
            }

            LevelTransitionTrigger[] allTriggers = FindObjectsByType<LevelTransitionTrigger>(FindObjectsInactive.Include);
            foreach (var tr in allTriggers)
            {
                if (tr != null) tr.ResetTransition();
            }
        }

        #region Death & Respawn from Checkpoint (Fade To Black 1s & Respawn)
        [Header("Death & Respawn Settings")]
        [Tooltip("مدت زمان تاریکی کامل صفحه هنگام مرگ (ثانیه)")]
        [SerializeField] private float blackScreenHoldDuration = 1.0f;
        [Tooltip("سرعت سیاه شدن صفحه")]
        [SerializeField] private float fadeToBlackDuration = 0.25f;
        [Tooltip("سرعت روشن شدن صفحه پس از بارگذاری چک‌پوینت")]
        [SerializeField] private float fadeFromBlackDuration = 0.35f;

        private Image deathFadeOverlay;
        private bool isRespawning = false;
        public bool IsRespawning => isRespawning;

        private void EnsureDeathFadeOverlayExists(bool startBlack = false)
        {
            if (deathFadeOverlay == null)
            {
                GameObject existing = GameObject.Find("DeathFadeOverlay");
                if (existing != null)
                {
                    deathFadeOverlay = existing.GetComponent<Image>();
                }
            }

            if (deathFadeOverlay == null)
            {
                GameObject canvasObj = new GameObject("DeathFadeCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
                Canvas canvas = canvasObj.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 9999;
                DontDestroyOnLoad(canvasObj);

                UnityEngine.UI.CanvasScaler scaler = canvasObj.GetComponent<UnityEngine.UI.CanvasScaler>();
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);

                GameObject fadeObj = new GameObject("DeathFadeOverlay", typeof(RectTransform), typeof(Image));
                fadeObj.transform.SetParent(canvas.transform, false);

                deathFadeOverlay = fadeObj.GetComponent<Image>();
                deathFadeOverlay.color = startBlack ? Color.black : new Color(0f, 0f, 0f, 0f);
                deathFadeOverlay.raycastTarget = startBlack;

                RectTransform rt = deathFadeOverlay.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.sizeDelta = Vector2.zero;
                rt.anchoredPosition = Vector2.zero;
            }
            else if (startBlack)
            {
                deathFadeOverlay.color = Color.black;
                deathFadeOverlay.raycastTarget = true;
            }
        }

        private IEnumerator FadeFromBlackRoutine(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                if (deathFadeOverlay != null)
                {
                    deathFadeOverlay.color = new Color(0f, 0f, 0f, 1f - t);
                }
                yield return null;
            }

            if (deathFadeOverlay != null)
            {
                deathFadeOverlay.color = new Color(0f, 0f, 0f, 0f);
                deathFadeOverlay.raycastTarget = false;
            }
        }

        /// <summary>
        /// تراز کردن دقیق موقعیت با سطح زمین زیرین جهت جلوگیری از اسپاون در هوا
        /// </summary>
        public static Vector3 GetGroundedPositionFor(Vector3 rawPosition, Collider2D col = null)
        {
            float localBottom = 0f;
            if (col is CapsuleCollider2D cap)
            {
                localBottom = cap.offset.y - (cap.size.y * 0.5f);
            }
            else if (col is BoxCollider2D box)
            {
                localBottom = box.offset.y - (box.size.y * 0.5f);
            }
            else if (col is CircleCollider2D circle)
            {
                localBottom = circle.offset.y - circle.radius;
            }
            else if (col != null)
            {
                localBottom = col.offset.y - col.bounds.extents.y;
            }

            Vector2 rayOrigin = new Vector2(rawPosition.x, rawPosition.y + 2.5f);
            RaycastHit2D[] hits = Physics2D.RaycastAll(rayOrigin, Vector2.down, 30f);

            Transform excludeRoot = col != null ? col.transform.root : null;
            float bestGroundY = float.MinValue;
            bool groundFound = false;

            foreach (var hit in hits)
            {
                if (hit.collider == null || hit.collider.isTrigger) continue;
                if (excludeRoot != null && hit.collider.transform.root == excludeRoot) continue;

                // صرف‌نظر از تمامی کاراکترها، انمی‌ها و پلیرها
                if (hit.collider.CompareTag("Player") || hit.collider.CompareTag("Enemy")) continue;
                if (hit.collider.GetComponentInParent<HostController>() != null ||
                    hit.collider.GetComponentInParent<NeedleAI>() != null ||
                    hit.collider.GetComponentInParent<GiantAI>() != null ||
                    hit.collider.GetComponentInParent<ChimeAI>() != null ||
                    hit.collider.GetComponentInParent<BossAI>() != null ||
                    hit.collider.GetComponentInParent<SoulController>() != null)
                {
                    continue;
                }

                // نادیده گرفتن سقف‌ها یا کولایدرهایی که در ارتفاع بالاتری از موقعیت هدف هستند
                if (hit.point.y > rawPosition.y + 0.15f) continue;

                if (hit.point.y > bestGroundY)
                {
                    bestGroundY = hit.point.y;
                    groundFound = true;
                }
            }

            if (groundFound)
            {
                // تراز دقیق و تثبیت کامل روی زمین با نفوذ جزئی ۰.۰۴ واحدی برای تضمین صفر شدن سقوط
                return new Vector3(rawPosition.x, bestGroundY - localBottom - 0.04f, rawPosition.z);
            }

            // مقدار پیش‌فرض دقیق سطح بیوم ۱ در صورت عدم اصابت ری‌کست
            if (rawPosition.x < 155f)
            {
                return new Vector3(rawPosition.x, -2.9575f - localBottom - 0.04f, rawPosition.z);
            }

            return rawPosition;
        }

        /// <summary>
        /// چسباندن دقیق پای پلیر به سطح زمین در هنگام لود بازی یا اسپاون مجدد
        /// </summary>
        public static void SnapCurrentPlayerToGround()
        {
            // اکیداً هیچ تغییری در موقعیت فرم روح داده نمی‌شود
            if (PossessionManager.Instance != null && PossessionManager.Instance.IsSoulForm) return;

            Transform playerT = null;
            Rigidbody2D rb = null;
            Collider2D col = null;
            HostController host = null;

            if (PossessionManager.Instance != null && PossessionManager.Instance.CurrentHost != null)
            {
                host = PossessionManager.Instance.CurrentHost;
                playerT = host.transform;
                rb = host.GetComponent<Rigidbody2D>();
                col = host.GetComponent<Collider2D>();
            }
            else
            {
                GameObject pObj = GameObject.FindGameObjectWithTag("Player");
                if (pObj != null)
                {
                    // اگر آبجکت روح است به هیچ عنوان دست نزن
                    if (pObj.GetComponent<SoulController>() != null || pObj.GetComponentInParent<SoulController>() != null)
                    {
                        return;
                    }
                    playerT = pObj.transform;
                    rb = pObj.GetComponent<Rigidbody2D>();
                    col = pObj.GetComponent<Collider2D>();
                    host = pObj.GetComponent<HostController>();
                }
            }

            // فقط برای هاست‌های معتبر اعمال می‌شود
            if (host == null || playerT == null) return;

            Vector3 spawnTarget = CurrentActiveCheckpointPosition != Vector3.zero ? CurrentActiveCheckpointPosition : playerT.position;
            Vector3 groundedPos = GetGroundedPositionFor(spawnTarget, col);
            groundedPos.x = spawnTarget.x;
            playerT.position = groundedPos;

            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }

            if (host != null)
            {
                host.ForceGroundedState();
            }

            Physics2D.SyncTransforms();
        }

        /// <summary>
        /// بررسی و حذف خودکار تمام اشیاء، کنواس‌ها و نوار سلامت‌های تکراری یا یتیم (Comprehensive Duplicate Cleanup)
        /// </summary>
        public static void CleanupDuplicateObjects()
        {
            try
            {
                // ۱. پاک‌سازی کنواس‌های تاریکی و پرامپت تکراری
                var canvases = GameObject.FindObjectsByType<Canvas>(FindObjectsInactive.Include);
                int deathCanvasCount = 0;
                int promptCanvasCount = 0;
                foreach (var c in canvases)
                {
                    if (c == null) continue;
                    if (c.gameObject.name == "DeathFadeCanvas")
                    {
                        deathCanvasCount++;
                        if (deathCanvasCount > 1)
                        {
                            Destroy(c.gameObject);
                        }
                    }
                    else if (c.gameObject.name == "ScreenPromptCanvas")
                    {
                        promptCanvasCount++;
                        if (promptCanvasCount > 1)
                        {
                            Destroy(c.gameObject);
                        }
                    }
                }

                // ۲. پاک‌سازی AudioListenerهای تکراری (حفظ لیسنر روی دوربین اصلی)
                var listeners = GameObject.FindObjectsByType<AudioListener>(FindObjectsInactive.Include);
                if (listeners != null && listeners.Length > 1)
                {
                    bool keptOne = false;
                    foreach (var l in listeners)
                    {
                        if (l == null) continue;
                        if (!keptOne && l.gameObject.CompareTag("MainCamera"))
                        {
                            keptOne = true;
                            l.enabled = true;
                        }
                        else if (!keptOne)
                        {
                            keptOne = true;
                            l.enabled = true;
                        }
                        else
                        {
                            Destroy(l);
                        }
                    }
                }

                // ۳. پاک‌سازی نوارهای سلامت تکراری، معلق یا بدون هدف بالای سر انمی‌ها (EnemyHealthBar)
                var healthBars = GameObject.FindObjectsByType<UI.EnemyHealthBar>(FindObjectsInactive.Include);
                HashSet<Transform> trackedTargets = new HashSet<Transform>();
                foreach (var bar in healthBars)
                {
                    if (bar == null) continue;
                    if (bar.TargetTransform == null || trackedTargets.Contains(bar.TargetTransform))
                    {
                        bar.SetVisible(false);
                        Destroy(bar.gameObject);
                    }
                    else
                    {
                        trackedTargets.Add(bar.TargetTransform);
                    }
                }

                // ۴. پاک‌سازی اینستنس‌های تکراری GameSavedUI
                var savedUIs = GameObject.FindObjectsByType<UI.GameSavedUI>(FindObjectsInactive.Include);
                if (savedUIs != null && savedUIs.Length > 1)
                {
                    for (int i = 1; i < savedUIs.Length; i++)
                    {
                        if (savedUIs[i] != null) Destroy(savedUIs[i].gameObject);
                    }
                }

                // ۵. پاک‌سازی اینستنس‌های تکراری CombatEffects
                var combatMgrs = GameObject.FindObjectsByType<Combat.CombatEffects>(FindObjectsInactive.Include);
                if (combatMgrs != null && combatMgrs.Length > 1)
                {
                    for (int i = 1; i < combatMgrs.Length; i++)
                    {
                        if (combatMgrs[i] != null) Destroy(combatMgrs[i].gameObject);
                    }
                }

                // ۶. پاک‌سازی انمی‌های تکراری با نام یکسان درون پوشه Enemy
                GameObject enemyFolder = GameObject.Find("Enemy") ?? GameObject.Find("Enemies");
                if (enemyFolder != null)
                {
                    HashSet<string> seenNames = new HashSet<string>();
                    List<GameObject> duplicatesToDestroy = new List<GameObject>();
                    foreach (Transform child in enemyFolder.transform)
                    {
                        if (child == null) continue;
                        if (seenNames.Contains(child.gameObject.name))
                        {
                            duplicatesToDestroy.Add(child.gameObject);
                        }
                        else
                        {
                            seenNames.Add(child.gameObject.name);
                        }
                    }
                    foreach (var dup in duplicatesToDestroy)
                    {
                        Destroy(dup);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Duplicate cleanup notice: {ex.Message}");
            }
        }

        /// <summary>
        /// فراخوانی مرگ بازیکن: صفحه کاملاً سیاه شده، صحنه از نو لود می‌شود (دقیقاً مانند خروج از بازی و ورود مجدد)،
        /// موارد تکراری پاک‌سازی شده و بازی بدون باگ از آخرین چک‌پوینت لود می‌گردد.
        /// </summary>
        public void TriggerPlayerDeathAndRespawn(HostController hostOverride = null)
        {
            if (isRespawning) return;
            Time.timeScale = 1.0f;
            StartCoroutine(PlayerDeathAndRespawnRoutine(hostOverride));
        }

        private IEnumerator PlayerDeathAndRespawnRoutine(HostController hostOverride = null)
        {
            Time.timeScale = 1.0f;
            isRespawning = true;
            EnsureDeathFadeOverlayExists();

            HostController fightingHost = hostOverride;
            if (fightingHost == null && Soul.PossessionManager.Instance != null)
            {
                fightingHost = Soul.PossessionManager.Instance.CurrentHost;
                if (fightingHost == null)
                {
                    fightingHost = Soul.PossessionManager.Instance.LastPossessedHost;
                }
            }

            if (fightingHost != null)
            {
                // ذخیره هاستی که با آن فایت داده‌ایم با سلامت کامل برای بازگشت به چک‌پوینت با همان کالبد
                UpdateSavedPossessedHost(fightingHost);
            }

            if (deathFadeOverlay != null)
            {
                deathFadeOverlay.transform.SetAsLastSibling();
                deathFadeOverlay.raycastTarget = true;
            }

            // فاز ۱: تیره شدن نرم صفحه (Fade to Black)
            float elapsed = 0f;
            while (elapsed < fadeToBlackDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeToBlackDuration);
                if (deathFadeOverlay != null)
                {
                    deathFadeOverlay.color = new Color(0f, 0f, 0f, t);
                }
                yield return null;
            }

            if (deathFadeOverlay != null)
            {
                deathFadeOverlay.color = Color.black;
                deathFadeOverlay.raycastTarget = true;
            }

            // فاز ۲: مکث صفحه سیاه
            yield return new WaitForSecondsRealtime(blackScreenHoldDuration);

            // فاز ۳: بارگذاری مجدد کامل صحنه (دقیقاً همان لودی که موقع خروج و ورود مجدد به بازی انجام می‌شود)
            string currentSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            var asyncLoad = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(currentSceneName);
            while (!asyncLoad.isDone)
            {
                if (deathFadeOverlay != null)
                {
                    deathFadeOverlay.color = Color.black;
                    deathFadeOverlay.raycastTarget = true;
                }
                yield return null;
            }

            // اطمینان از ماندن در تاریکی مطلق بعد از لود صحنه
            if (deathFadeOverlay != null)
            {
                deathFadeOverlay.color = Color.black;
                deathFadeOverlay.raycastTarget = true;
            }

            // فاز ۴: بررسی و پاک‌سازی هرگونه اشیاء، کنواس‌ها و نوار سلامت‌های تکراری
            CleanupDuplicateObjects();

            // فاز ۵: به‌روزرسانی کش سیو و صبر یک فریم برای تکمیل اجرای Awake و Start تمام آبجکت‌های تازه صحنه
            InvalidateSaveCache();
            EnsureSaveCacheLoaded();
            EnsureEnemyFolderExists();
            if (HollowHost.Audio.MusicManager.Instance != null) HollowHost.Audio.MusicManager.Instance.CheckAndPlaySceneMusic();
            yield return null;

            // فاز ۶: بازگردانی جامع وضعیت آخرین چک‌پوینت (هاست، انمی‌ها، اچ‌پی، ابیلیتی‌ها، بایوم و دوربین)
            if (HasActiveCheckpoint())
            {
                // پاک‌سازی سشن‌های رانی که به مرگ ختم شده تا تمام انمی‌ها و موانع بعد از چک‌پوینت ریست شوند
                sessionDestroyedEntities.Clear();
                sessionPassedPillars.Clear();
                sessionUsedTowerHearts.Clear();
                sessionTriggeredTransitions.Clear();
                sessionDisabledBackgrounds.Clear();

                Load();
            }
            else
            {
                // اگر هنوز به هیچ چک‌پوینتی نرسیده بودیم، صحنه از اول اول شروع می‌شود بدون هیچ سیوی
                sessionActivatedCheckpoints.Clear();
                sessionDestroyedEntities.Clear();
                sessionPassedPillars.Clear();
                sessionUsedTowerHearts.Clear();
                sessionTriggeredTransitions.Clear();
                sessionDisabledBackgrounds.Clear();
                sessionActiveLevelTransitionId = "";
                CurrentActiveCheckpointPosition = Vector3.zero;
                Debug.Log("<color=yellow>[SaveManager] Fresh start from beginning of game (no active checkpoint reached yet).</color>");
            }

            // پاک‌سازی مجدد بعد از لود برای اطمینان از عدم وجود هلث‌بار تکراری روی هاست تسخیر شده
            CleanupDuplicateObjects();

            // فاز ۷: تثبیت کامل موقعیت پلیر و دوربین روی زمین در تاریکی
            if (PossessionManager.Instance != null && !PossessionManager.Instance.IsSoulForm && PossessionManager.Instance.CurrentHost != null)
            {
                SnapCurrentPlayerToGround();
            }

            yield return new WaitForSecondsRealtime(0.16f);

            if (PossessionManager.Instance != null && !PossessionManager.Instance.IsSoulForm && PossessionManager.Instance.CurrentHost != null)
            {
                SnapCurrentPlayerToGround();
            }
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.SnapToTarget();
            }
            Physics2D.SyncTransforms();

            // فاز ۸: روشن شدن نرم و تدریجی صفحه (Fade In)
            float fadeDur = Mathf.Max(1.2f, fadeFromBlackDuration);
            yield return StartCoroutine(FadeFromBlackRoutine(fadeDur));

            isRespawning = false;
            Debug.Log("<color=green>[SaveManager] ✓ Player respawned cleanly from last checkpoint with full fresh scene reload!</color>");
        }
        #endregion
    }
}

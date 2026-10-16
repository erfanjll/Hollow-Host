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

        private HashSet<string> sessionPassedPillars = new HashSet<string>();
        private HashSet<string> sessionDestroyedEntities = new HashSet<string>();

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

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private IEnumerator Start()
        {
            EnsureEnemyFolderExists();

            if (autoLoadOnStart && File.Exists(SaveFilePath))
            {
                // یک فریم صبر می‌کنیم تا متدهای Awake و Start همه اشیاء صحنه به طور کامل اجرا شوند
                yield return null;
                Load();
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
            var needles = FindObjectsByType<NeedleAI>();
            foreach (var n in needles) if (n != null) enemies.Add(n.gameObject);

            var giants = FindObjectsByType<GiantAI>();
            foreach (var g in giants) if (g != null) enemies.Add(g.gameObject);

            var chimes = FindObjectsByType<ChimeAI>();
            foreach (var c in chimes) if (c != null) enemies.Add(c.gameObject);

            var bosses = FindObjectsByType<BossAI>();
            foreach (var b in bosses) if (b != null) enemies.Add(b.gameObject);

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
                            }
                            if (oldData.passedPillarIds != null)
                            {
                                foreach (var pid in oldData.passedPillarIds) sessionPassedPillars.Add(pid);
                            }
                            if (oldData.destroyedEntityNames != null)
                            {
                                foreach (var name in oldData.destroyedEntityNames) sessionDestroyedEntities.Add(name);
                            }
                        }
                    }
                    catch { }
                }

                if (data.activatedCheckpointIds == null)
                {
                    data.activatedCheckpointIds = new List<string>();
                }
                if (!string.IsNullOrEmpty(checkpointId) && !data.activatedCheckpointIds.Contains(checkpointId))
                {
                    data.activatedCheckpointIds.Add(checkpointId);
                }

                data.timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                data.activeCheckpointId = checkpointId;
                data.checkpointPosition = checkpointPosition;

                // ۱. وضعیت تسخیر و پلیر
                if (PossessionManager.Instance != null)
                {
                    data.isSoulForm = PossessionManager.Instance.IsSoulForm;
                    if (PossessionManager.Instance.CurrentHost != null)
                    {
                        data.currentPossessedHostName = PossessionManager.Instance.CurrentHost.gameObject.name;
                        data.playerPosition = PossessionManager.Instance.CurrentHost.transform.position;
                        data.playerHealth = PossessionManager.Instance.CurrentHost.CurrentHealth;
                        data.playerMaxHealth = PossessionManager.Instance.CurrentHost.MaxHealth;
                    }
                    else if (PossessionManager.Instance.Soul != null)
                    {
                        data.playerPosition = PossessionManager.Instance.Soul.transform.position;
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

                    HostSaveRecord record = new HostSaveRecord
                    {
                        hostGameObjectName = host.gameObject.name,
                        hostName = host.HostName,
                        position = host.transform.position,
                        currentHealth = host.CurrentHealth,
                        maxHealth = host.MaxHealth,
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

                    if (host != null)
                    {
                        rec.characterType = host.HostName;
                        rec.isPossessed = host.IsPossessed;
                        rec.isKnockedDown = host.IsKnockedDown;
                        rec.currentHealth = host.CurrentHealth;
                        rec.maxHealth = host.MaxHealth;
                        rec.hasEverBeenPossessed = host.HasEverBeenPossessed;
                        rec.isAIActive = (needle != null && needle.enabled) ||
                                         (giant != null && giant.enabled) ||
                                         (chime != null && chime.enabled);
                    }
                    else if (needle != null)
                    {
                        rec.characterType = "Needle";
                        rec.currentHealth = needle.CurrentHealth;
                        rec.maxHealth = needle.MaxHealth;
                        rec.isKnockedDown = needle.IsKnockedDown;
                        rec.isAIActive = needle.enabled;
                        rec.isPossessed = false;
                    }
                    else if (giant != null)
                    {
                        rec.characterType = "Giant";
                        rec.currentHealth = giant.CurrentHealth;
                        rec.maxHealth = giant.MaxHealth;
                        rec.isKnockedDown = giant.IsKnockedDown;
                        rec.isAIActive = giant.enabled;
                        rec.isPossessed = false;
                    }
                    else if (chime != null)
                    {
                        rec.characterType = "Chime";
                        rec.currentHealth = chime.CurrentHealth;
                        rec.maxHealth = chime.MaxHealth;
                        rec.isKnockedDown = chime.IsKnockedDown;
                        rec.isAIActive = chime.enabled;
                        rec.isPossessed = false;
                    }
                    else if (boss != null)
                    {
                        rec.characterType = "Boss";
                        rec.currentHealth = boss.CurrentHealth;
                        rec.maxHealth = boss.MaxHealth;
                        rec.isKnockedDown = boss.IsKnockedDown;
                        rec.isAIActive = boss.enabled;
                        rec.isPossessed = false;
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

                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(SaveFilePath, json);

                Debug.Log($"<color=green>[SaveManager] ✓ Game successfully saved to JSON at Checkpoint '{checkpointId}'!</color>\nFile: {SaveFilePath}\nSaved {data.hosts.Count} hosts and {data.enemies.Count} enemies.");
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

                // ۱. بازگردانی وضعیت هاست‌ها
                HostController[] allHosts = FindObjectsByType<HostController>();
                Dictionary<string, HostController> hostDict = new Dictionary<string, HostController>();
                foreach (var h in allHosts)
                {
                    if (h != null && !hostDict.ContainsKey(h.gameObject.name))
                    {
                        hostDict.Add(h.gameObject.name, h);
                    }
                }

                HostController targetPossessedHost = null;

                foreach (var record in data.hosts)
                {
                    if (hostDict.TryGetValue(record.hostGameObjectName, out HostController host))
                    {
                        host.transform.position = record.position;
                        host.SetHealthDirect(record.currentHealth, record.maxHealth);
                        host.HasEverBeenPossessed = record.hasEverBeenPossessed || (record.currentHealth < record.maxHealth) || record.isPossessed;

                        var sr = host.GetComponentInChildren<SpriteRenderer>();
                        if (sr != null && record.sortingOrder > 0)
                        {
                            sr.sortingOrder = record.sortingOrder;
                        }

                        if (record.isKnockedDown && !record.isPossessed)
                        {
                            host.ForceKnockDownInstant();
                        }

                        if (record.isPossessed || host.gameObject.name == data.currentPossessedHostName)
                        {
                            targetPossessedHost = host;
                        }
                    }
                }

                // ۲. بازگردانی وضعیت دقیق انمی‌ها
                Dictionary<string, GameObject> sceneEnemyMap = new Dictionary<string, GameObject>();
                foreach (var enemyObj in GetAllEnemyGameObjects())
                {
                    if (enemyObj != null && !sceneEnemyMap.ContainsKey(enemyObj.name))
                    {
                        sceneEnemyMap.Add(enemyObj.name, enemyObj);
                    }
                }

                foreach (var record in data.enemies)
                {
                    if (sceneEnemyMap.TryGetValue(record.enemyGameObjectName, out GameObject enemyObj))
                    {
                        enemyObj.transform.position = record.position;

                        var needle = enemyObj.GetComponent<NeedleAI>();
                        var giant = enemyObj.GetComponent<GiantAI>();
                        var chime = enemyObj.GetComponent<ChimeAI>();
                        var boss = enemyObj.GetComponent<BossAI>();
                        var host = enemyObj.GetComponent<HostController>();

                        if (host != null)
                        {
                            host.SetHealthDirect(record.currentHealth, record.maxHealth);
                            host.HasEverBeenPossessed = record.hasEverBeenPossessed || (record.currentHealth < record.maxHealth) || record.isPossessed;
                            if (record.isKnockedDown && !record.isPossessed)
                            {
                                host.ForceKnockDownInstant();
                            }
                            if (record.isPossessed || enemyObj.name == data.currentPossessedHostName)
                            {
                                targetPossessedHost = host;
                            }
                            if (needle != null) needle.enabled = record.isAIActive && !record.isPossessed && !record.isKnockedDown;
                            if (giant != null) giant.enabled = record.isAIActive && !record.isPossessed && !record.isKnockedDown;
                            if (chime != null) chime.enabled = record.isAIActive && !record.isPossessed && !record.isKnockedDown;
                        }
                        else if (needle != null)
                        {
                            needle.RestoreHealth(record.currentHealth, record.maxHealth);
                            if (record.isKnockedDown) needle.KnockDown();
                            needle.enabled = record.isAIActive && !record.isKnockedDown;
                        }
                        else if (giant != null)
                        {
                            giant.RestoreHealth(record.currentHealth, record.maxHealth);
                            if (record.isKnockedDown) giant.KnockDown();
                            giant.enabled = record.isAIActive && !record.isKnockedDown;
                        }
                        else if (chime != null)
                        {
                            chime.RestoreHealth(record.currentHealth, record.maxHealth);
                            if (record.isKnockedDown) chime.KnockDown();
                            chime.enabled = record.isAIActive && !record.isKnockedDown;
                        }
                        else if (boss != null)
                        {
                            boss.RestoreHealth(record.currentHealth, record.maxHealth);
                            if (record.isKnockedDown) boss.KnockDown();
                            boss.enabled = record.isAIActive && !record.isKnockedDown;
                        }
                    }
                }

                // ۳. بازگردانی هاست فعال یا روح (بدون قفل حرکت و با باز بودن کامل کنترل‌ها)
                if (PossessionManager.Instance != null)
                {
                    if (data.isSoulForm || targetPossessedHost == null)
                    {
                        PossessionManager.Instance.EnterSoulAstralMode();
                        if (PossessionManager.Instance.Soul != null)
                        {
                            PossessionManager.Instance.Soul.transform.position = data.playerPosition;
                        }
                    }
                    else
                    {
                        float hpToRestore = data.playerHealth > 0f ? data.playerHealth : targetPossessedHost.CurrentHealth;
                        float maxHpToRestore = data.playerMaxHealth > 0f ? data.playerMaxHealth : targetPossessedHost.MaxHealth;
                        if (isRespawning)
                        {
                            hpToRestore = maxHpToRestore;
                        }
                        targetPossessedHost.HasEverBeenPossessed = true;
                        targetPossessedHost.SetHealthDirect(hpToRestore, maxHpToRestore);
                        PossessionManager.Instance.PossessHostInstant(targetPossessedHost, hpToRestore, maxHpToRestore);
                        PossessionManager.Instance.ClearAllHostHighlights();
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
                    bool shouldBeActive = cp.CheckpointId == data.activeCheckpointId ||
                                         (data.activatedCheckpointIds != null && data.activatedCheckpointIds.Contains(cp.CheckpointId));
                    if (!shouldBeActive && cp.CheckpointId.EndsWith("_1") &&
                        (data.activeCheckpointId == "Checkpoint_Ground_1" || (data.activatedCheckpointIds != null && data.activatedCheckpointIds.Contains("Checkpoint_Ground_1"))))
                    {
                        shouldBeActive = true;
                    }
                    cp.SetState(shouldBeActive);
                }

                // ۶. پاک‌سازی موجودات دیستروی‌شده از قبل
                if (data.destroyedEntityNames != null)
                {
                    foreach (var name in data.destroyedEntityNames)
                    {
                        sessionDestroyedEntities.Add(name);
                        GameObject obj = FindGameObjectByNameAnywhere(name);
                        if (obj != null) Destroy(obj);
                    }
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

                // ۸. اسنپ آنی دوربین روی پلیر لودشده بدون معلق ماندن
                if (CameraFollow.Instance != null)
                {
                    Transform camTarget = targetPossessedHost != null ? targetPossessedHost.transform : (PossessionManager.Instance != null && PossessionManager.Instance.Soul != null ? PossessionManager.Instance.Soul.transform : null);
                    if (camTarget != null)
                    {
                        CameraFollow.Instance.SetTarget(camTarget, true);
                    }
                }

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
                Debug.Log("<color=yellow>[SaveManager] ✓ Save data JSON deleted by pressing 'J' key!</color>");
            }
            else
            {
                Debug.Log("[SaveManager] No save data found to delete.");
            }

            // ریست کردن تمام چک‌پوینت‌های صحنه به حالت خاموش
            Checkpoint[] checkpoints = FindObjectsByType<Checkpoint>();
            foreach (var cp in checkpoints)
            {
                cp.SetState(false);
            }

            sessionPassedPillars.Clear();
            sessionDestroyedEntities.Clear();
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

        private void EnsureDeathFadeOverlayExists()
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
                Canvas canvas = FindAnyObjectByType<Canvas>();
                if (canvas == null)
                {
                    GameObject canvasObj = new GameObject("DeathFadeCanvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
                    canvas = canvasObj.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 9999;
                    DontDestroyOnLoad(canvasObj);
                }

                GameObject fadeObj = new GameObject("DeathFadeOverlay", typeof(RectTransform), typeof(Image));
                fadeObj.transform.SetParent(canvas.transform, false);
                fadeObj.transform.SetAsLastSibling();

                deathFadeOverlay = fadeObj.GetComponent<Image>();
                deathFadeOverlay.color = new Color(0f, 0f, 0f, 0f);
                deathFadeOverlay.raycastTarget = false;

                RectTransform rt = deathFadeOverlay.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.sizeDelta = Vector2.zero;
                rt.anchoredPosition = Vector2.zero;
            }
        }

        /// <summary>
        /// فراخوانی مرگ بازیکن: صفحه برای ۱ ثانیه کاملاً سیاه شده و بازی از آخرین چک‌پوینت لود می‌شود
        /// </summary>
        public void TriggerPlayerDeathAndRespawn()
        {
            if (isRespawning) return;
            StartCoroutine(PlayerDeathAndRespawnRoutine());
        }

        private IEnumerator PlayerDeathAndRespawnRoutine()
        {
            isRespawning = true;
            EnsureDeathFadeOverlayExists();

            if (deathFadeOverlay != null)
            {
                deathFadeOverlay.transform.SetAsLastSibling();
                deathFadeOverlay.raycastTarget = true;
            }

            // فاز ۱: تیره شدن صفحه (Fade to Black)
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
            }

            // فاز ۲: مکث صفحه سیاه به مدت دقیق ۱ ثانیه
            yield return new WaitForSecondsRealtime(blackScreenHoldDuration);

            // فاز ۳: بازیابی کامل آخرین چک‌پوینت
            if (!File.Exists(SaveFilePath))
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            }
            else
            {
                Load();
            }

            // فاز ۴: روشن شدن مجدد صفحه (Fade In)
            elapsed = 0f;
            while (elapsed < fadeFromBlackDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeFromBlackDuration);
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

            isRespawning = false;
            Debug.Log("<color=green>[SaveManager] ✓ Player respawned from last checkpoint successfully!</color>");
        }
        #endregion
    }
}

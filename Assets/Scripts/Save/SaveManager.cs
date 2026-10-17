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
                        if (oldData != null && oldData.activatedCheckpointIds != null)
                        {
                            data.activatedCheckpointIds = new List<string>(oldData.activatedCheckpointIds);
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
                    cp.SetState(shouldBeActive);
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

                return false;
            }
            catch
            {
                return false;
            }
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
        }
    }
}

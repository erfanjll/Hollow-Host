using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using HollowHost.Host;
using HollowHost.Soul;
using HollowHost.UI;
using HollowHost.Environment;

namespace HollowHost.Save
{
    /// <summary>
    /// مدیر جامع ذخیره و بازیابی بازی به فرمت JSON (Game Save & Checkpoint System):
    /// - ذخیره‌سازی جامع موقعیت چک‌پوینت، هاست فعلی، هلث پلیر و هاست‌های قبلی
    /// - ذخیره شارژ ابیلیتی‌ها (مربع‌های UI)
    /// - حذف فایل‌های ذخیره به هنگام فشردن کلید J:
    ///   "کلید j رو وقتی بزنم سیو هام پاک بشن"
    /// - بازیابی هوشمند در شروع بازی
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

        private void Start()
        {
            if (autoLoadOnStart && File.Exists(SaveFilePath))
            {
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
        /// ذخیره‌سازی داده‌های بازی در چک‌پوینت به صورت JSON
        /// </summary>
        /// <summary>
        /// ذخیره‌سازی داده‌های بازی در چک‌پوینت به صورت JSON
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

                // ۳. وضعیت تمام هاست‌های موجود در صحنه (تسخیر شده، قبلاً تسخیر شده یا ناک شده)
                HostController[] allHosts = FindObjectsByType<HostController>();
                foreach (var host in allHosts)
                {
                    HostSaveRecord record = new HostSaveRecord
                    {
                        hostGameObjectName = host.gameObject.name,
                        hostName = host.HostName,
                        position = host.transform.position,
                        currentHealth = host.CurrentHealth,
                        maxHealth = host.MaxHealth,
                        isKnockedDown = host.IsKnockedDown,
                        isPossessed = host.IsPossessed
                    };

                    var sr = host.GetComponentInChildren<SpriteRenderer>();
                    if (sr != null)
                    {
                        record.sortingOrder = sr.sortingOrder;
                    }

                    data.hosts.Add(record);
                }

                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(SaveFilePath, json);

                Debug.Log($"<color=green>[SaveManager] ✓ Game successfully saved to JSON at Checkpoint '{checkpointId}'!</color>\nFile: {SaveFilePath}");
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
                    if (!hostDict.ContainsKey(h.gameObject.name))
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
                        host.RestoreHealth(record.currentHealth);

                        var sr = host.GetComponentInChildren<SpriteRenderer>();
                        if (sr != null && record.sortingOrder > 0)
                        {
                            sr.sortingOrder = record.sortingOrder;
                        }

                        if (record.isKnockedDown && !record.isPossessed)
                        {
                            host.ForceKnockDownState();
                        }

                        if (record.isPossessed || host.gameObject.name == data.currentPossessedHostName)
                        {
                            targetPossessedHost = host;
                        }
                    }
                }

                // ۲. بازگردانی هاست فعال یا روح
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
                        PossessionManager.Instance.PossessHostInstant(targetPossessedHost);
                    }
                }

                // ۳. بازگردانی نوار سلامت و شارژ ابیلیتی‌ها در HUD
                if (PlayerHUD.Instance != null)
                {
                    float healthToRestore = (data.playerHealth > 0f) ? data.playerHealth : 300f;
                    float maxHealthToRestore = (data.playerMaxHealth > 0f) ? data.playerMaxHealth : 300f;
                    PlayerHUD.Instance.UpdateHealth(healthToRestore, maxHealthToRestore);
                    PlayerHUD.Instance.SetAbilityCharges(data.weaponAbilityCharge, data.dashAbilityCharge);
                }

                // ۴. به‌روزرسانی دروازه‌های چک‌پوینت در صحنه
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

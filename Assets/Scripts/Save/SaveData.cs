using System;
using System.Collections.Generic;
using UnityEngine;

namespace HollowHost.Save
{
    [Serializable]
    public class SaveData
    {
        public string saveVersion = "1.0";
        public string timestamp;
        public string activeCheckpointId;
        public List<string> activatedCheckpointIds = new List<string>();
        public Vector3 checkpointPosition;

        // Player & Host State
        public bool isSoulForm;
        public string currentPossessedHostName;
        public Vector3 playerPosition;
        public float playerHealth = 300f;
        public float playerMaxHealth = 300f;

        // Ability States
        public float weaponAbilityCharge = 3f;
        public float dashAbilityCharge = 2f;

        // All Hosts in scene (previous hosts, health, position, knockdown)
        public List<HostSaveRecord> hosts = new List<HostSaveRecord>();
    }

    [Serializable]
    public class HostSaveRecord
    {
        public string hostGameObjectName;
        public string hostName;
        public Vector3 position;
        public float currentHealth;
        public float maxHealth;
        public bool isKnockedDown;
        public bool isPossessed;
        public int sortingOrder;
    }
}

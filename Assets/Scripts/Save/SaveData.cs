using System;
using System.Collections.Generic;
using UnityEngine;

namespace HollowHost.Save
{
    [Serializable]
    public class SaveData
    {
        public string saveVersion = "2.0";
        public string timestamp;
        public bool hasActiveCheckpoint = false;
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

        // All Enemies in scene (enemies under Enemy folder or standalone in scene)
        public List<EnemySaveRecord> enemies = new List<EnemySaveRecord>();

        // Pillars & Gate Progressions
        public List<string> passedPillarIds = new List<string>();
        public List<string> destroyedEntityNames = new List<string>();
        public List<string> usedTowerHeartIds = new List<string>();

        // Camera Bounds & Biome State
        public bool hasCustomCameraBounds;
        public bool cameraUseBounds = true;
        public Vector2 cameraMinBounds = new Vector2(-100f, -100f);
        public Vector2 cameraMaxBounds = new Vector2(100f, 100f);
        public string activeLevelTransitionId;
        public List<string> triggeredTransitionIds = new List<string>();
        public string activeBackgroundName;
        public List<string> disabledBackgroundNames = new List<string>();
        public string activeMusicClipName;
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
        public bool hasEverBeenPossessed;
    }

    [Serializable]
    public class EnemySaveRecord
    {
        public string enemyGameObjectName;
        public string characterType;
        public Vector3 position;
        public float currentHealth;
        public float maxHealth;
        public bool isKnockedDown;
        public bool isAIActive;
        public bool isPossessed;
        public string tag;
        public bool hasEverBeenPossessed;
        public int enemyLevel = 1;
    }
}

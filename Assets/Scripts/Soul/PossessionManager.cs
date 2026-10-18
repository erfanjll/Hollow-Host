using System.Collections.Generic;
using UnityEngine;
using HollowHost.CameraSystem;
using HollowHost.Host;
using HollowHost.AI;
using HollowHost.Environment;

namespace HollowHost.Soul
{
    public class PossessionManager : MonoBehaviour
    {
        public static PossessionManager Instance { get; private set; }

        [Header("Astral & Time Freeze Mode (حالت دکتر استرنجی زمان روح)")]
        [SerializeField] private bool startInAstralSoulMode = true;
        [SerializeField] private float astralTimeScale = 0f;
        [SerializeField] private float normalTimeScale = 1f;

        [Header("Camera Zoom Settings")]
        [SerializeField] private float soulAstralZoom = 3.5f;
        [SerializeField] private float hostNormalZoom = 5.0f;
        [SerializeField] private float zoomSpeed = 3.0f;

        [Header("Possession Range & Feedback")]
        [SerializeField] private float possessionRange = 2.4f;

        [Header("State")]
        [SerializeField] private bool isSoulForm = true;
        [SerializeField] private SoulController soulController;
        [SerializeField] private HostController currentHost;
        [SerializeField] private HostController candidateHost;
        [SerializeField] private HostController lastPossessedHost;

        private readonly List<HostController> registeredHosts = new List<HostController>();
        private float soulBaselineFloatingY = 0.03f;

        [Header("Soul Lifetime in Free/Astral Form (محدودیت زمان روح بدون کالبد)")]
        [Tooltip("حداکثر مدت زمان مجاز برای ماندن در حالت روح بدون هاست (پیش‌فرض ۷ ثانیه)")]
        [SerializeField] private float maxSoulDuration = 7f;
        private float soulFormTimer = 0f;
        private bool isSoulDying = false;

        public bool IsSoulForm => isSoulForm;
        public HostController CurrentHost => currentHost;
        public HostController CandidateHost => candidateHost;
        public HostController LastPossessedHost => lastPossessedHost != null ? lastPossessedHost : currentHost;
        public SoulController Soul => soulController;
        public float SoulFormTimer => soulFormTimer;
        public float MaxSoulDuration => maxSoulDuration;
        public float HostNormalZoom => CameraFollow.Instance != null ? CameraFollow.Instance.HostCameraSize : hostNormalZoom;
        public float SoulAstralZoom => CameraFollow.Instance != null ? CameraFollow.Instance.SoulCameraSize : soulAstralZoom;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (soulController == null)
            {
                soulController = FindAnyObjectByType<SoulController>();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                if (Audio.MusicManager.Instance != null)
                {
                    Audio.MusicManager.Instance.SetSoulMusicFilter(false, 0f);
                }
            }
        }

        private void Start()
        {
            if (soulController != null)
            {
                soulBaselineFloatingY = soulController.transform.position.y;
            }

            if (startInAstralSoulMode)
            {
                EnterSoulAstralMode();
            }

            // اطمینان از آماده‌باش سدهای دروازه‌های گوتیک ورودی مراحل
            GothicGateSoulBarrier.EnsureSceneBarriers();
        }

        private float soulInteractBufferTimer = 0f;

        private void Update()
        {
            if (UI.PauseMenuController.IsPaused || UI.VideoCutsceneManager.IsCutsceneActive)
            {
                soulFormTimer = 0f;
                return;
            }

            if (isSoulForm)
            {
                // بررسی مدت زمان ماندن در حالت روح (حداکثر ۷ ثانیه بدون هاست)
                if (!isSoulDying && (Save.SaveManager.Instance == null || !Save.SaveManager.Instance.IsRespawning))
                {
                    bool isTransitioningIntoHost = soulController != null && (soulController.IsPossessing || soulController.IsTransitioning);
                    if (!isTransitioningIntoHost)
                    {
                        soulFormTimer += Time.unscaledDeltaTime;
                        if (soulFormTimer >= maxSoulDuration)
                        {
                            TriggerSoulDeathByTimeout();
                        }
                    }
                }

                if (soulController != null && soulController.WasInteractPressed())
                {
                    soulInteractBufferTimer = 0.40f;
                }
                else if (soulInteractBufferTimer > 0f)
                {
                    soulInteractBufferTimer -= Time.unscaledDeltaTime;
                }

                UpdateCandidateHostDetection();
                HandleSoulPossessionInput();
            }
            else if (candidateHost != null)
            {
                candidateHost.SetHighlight(false);
                candidateHost = null;
            }
        }

        public void ResetSoulTimer()
        {
            soulFormTimer = 0f;
            isSoulDying = false;
        }

        private void TriggerSoulDeathByTimeout()
        {
            if (UI.VideoCutsceneManager.IsCutsceneActive) return;
            if (isSoulDying) return;
            if (Save.SaveManager.Instance != null && Save.SaveManager.Instance.IsRespawning) return;

            isSoulDying = true;
            Debug.Log($"<color=red>[PossessionManager] زمان مجاز روح بدون کالبد ({maxSoulDuration}s) سپری شد! مرگ روح و ریسپاون از آخرین چک‌پوینت...</color>");

            if (soulController != null)
            {
                soulController.SetInputEnabled(false);
                if (soulController.DieState != null && soulController.StateMachine != null)
                {
                    soulController.StateMachine.ChangeState(soulController.DieState);
                }
            }

            if (Audio.MusicManager.Instance != null)
            {
                Audio.MusicManager.Instance.SetSoulMusicFilter(false);
            }

            if (Save.SaveManager.Instance != null)
            {
                Save.SaveManager.Instance.TriggerPlayerDeathAndRespawn();
            }
        }

        #region Astral Soul Mode (دکتر استرنج: زمان دنیا صفر، زوم دوربین روی روح و افکت اضطراب)
        public void EnterSoulAstralMode()
        {
            isSoulForm = true;
            if (currentHost != null) lastPossessedHost = currentHost;
            currentHost = null;
            soulFormTimer = 0f;
            isSoulDying = false;

            // 1. Freeze World Time
            Time.timeScale = astralTimeScale;

            // 2. Enable Soul
            if (soulController != null)
            {
                soulController.gameObject.SetActive(true);
                soulController.SetVisible(true);
                soulController.SetInputEnabled(true);
            }

            // 3. Camera smoothly zooms in closer to Soul
            if (CameraFollow.Instance != null && soulController != null)
            {
                CameraFollow.Instance.SetTarget(soulController.transform);
                float targetZoom = CameraFollow.Instance.SoulCameraSize;
                CameraFollow.Instance.SetZoom(targetZoom, zoomSpeed);
            }

            // 4. Activate subtle anxiety atmosphere & peripheral vignette
            if (CameraSystem.AstralAtmosphere.Instance != null)
            {
                CameraSystem.AstralAtmosphere.Instance.SetAstralActive(true);
            }

            // 4.5. Activate subtle underwater & slow ethereal music FX
            if (Audio.MusicManager.Instance != null)
            {
                Audio.MusicManager.Instance.SetSoulMusicFilter(true);
            }

            // 5. Update HUD visibility for Soul Mode
            if (UI.PlayerHUD.Instance != null && (UI.PlayerHUD.Instance.HideInSoulModeAlways || !UI.PlayerHUD.Instance.HasFirstHostBeenPossessed))
            {
                UI.PlayerHUD.Instance.SetHUDVisible(false);
            }

            Debug.Log("[PossessionManager] Soul Mode Activated: Closer Camera Zoom and Ethereal Atmosphere active.");
        }
        #endregion

        #region Host Detection & Highlight
        public void RegisterHost(HostController host)
        {
            if (!registeredHosts.Contains(host))
            {
                registeredHosts.Add(host);
            }
        }

        public void UnregisterHost(HostController host)
        {
            registeredHosts.Remove(host);
            if (candidateHost == host)
            {
                candidateHost = null;
            }
        }

        public static bool IsHostAvailableForPossession(HostController host)
        {
            if (host == null || host.IsPossessed || !host.IsKnockedDown) return false;

            // Protection: Active fighting enemy AI can NEVER be possessed, only defeated/knocked-down ones
            var needle = host.GetComponent<NeedleAI>();
            if (needle != null && needle.enabled && !needle.IsKnockedDown) return false;

            var giant = host.GetComponent<GiantAI>();
            if (giant != null && giant.enabled && giant.CurrentState != GiantState.KnockedDown) return false;

            var chime = host.GetComponent<ChimeAI>();
            if (chime != null && chime.enabled && chime.CurrentState != ChimeState.KnockedDown) return false;

            return true;
        }

        private void UpdateCandidateHostDetection()
        {
            if (soulController == null) return;

            Vector2 soulPos = soulController.transform.position;
            HostController closest = null;
            float closestDist = possessionRange;

            for (int i = 0; i < registeredHosts.Count; i++)
            {
                HostController host = registeredHosts[i];
                if (!IsHostAvailableForPossession(host)) continue;

                float d = Vector2.Distance(soulPos, host.transform.position);
                if (d <= closestDist)
                {
                    closestDist = d;
                    closest = host;
                }
            }

            // Manage Highlight
            if (closest != candidateHost)
            {
                if (candidateHost != null)
                {
                    candidateHost.SetHighlight(false);
                }

                candidateHost = closest;

                if (candidateHost != null)
                {
                    candidateHost.SetHighlight(true);
                    Debug.Log($"[PossessionManager] Candidate host nearby: {candidateHost.HostName}. Press [E] to Possess!");
                }
            }
        }

        private void HandleSoulPossessionInput()
        {
            if (candidateHost == null || soulController == null) return;

            // Check if candidate is still valid and player pressed E near candidate host
            if (!IsHostAvailableForPossession(candidateHost))
            {
                candidateHost.SetHighlight(false);
                candidateHost = null;
                return;
            }

            if (soulInteractBufferTimer > 0f || soulController.WasInteractPressed())
            {
                soulInteractBufferTimer = 0f;
                StartPossessionSequence(candidateHost);
            }
        }
        #endregion

        #region Possession & Ejection Sequences
        private float GetHostCenterX(HostController host)
        {
            if (host == null) return 0f;
            var sr = host.GetComponentInChildren<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                return sr.bounds.center.x;
            }
            var col = host.GetComponent<Collider2D>();
            if (col != null)
            {
                return col.bounds.center.x;
            }
            return host.transform.position.x;
        }

        private float GetHostCenterY(HostController host)
        {
            if (host == null) return -1.9f;

            bool isUpperLevel = false;
            var hostCol = host.GetComponent<Collider2D>();
            if (hostCol != null && hostCol.bounds.min.y > -1.8f)
            {
                isUpperLevel = true;
            }
            else if (host is GiantHostController)
            {
                isUpperLevel = host.transform.position.y > -0.2f;
            }
            else
            {
                isUpperLevel = host.transform.position.y > -1.8f;
            }

            return isUpperLevel ? -0.09f : -1.9f;
        }

        private void StartPossessionSequence(HostController targetHost)
        {
            Debug.Log($"[PossessionManager] Starting possession into {targetHost.HostName}...");

            // Hide candidate highlight immediately upon pressing E
            targetHost.SetHighlight(false);

            // ورود دقیقاً به مرکز کالبد (ارتفاع مرکز به جای کف پا)
            float hostCenterX = GetHostCenterX(targetHost);
            float hostCenterY = GetHostCenterY(targetHost);
            Vector3 targetPos = new Vector3(hostCenterX, hostCenterY, soulController != null ? soulController.transform.position.z : 0f);
            soulBaselineFloatingY = hostCenterY;

            // Trigger Soul EnterHost state with smooth convergence target (no instant teleportation!)
            if (soulController != null)
            {
                soulController.PossessTarget(targetPos);
            }
        }

        /// <summary>
        /// Called when the EnterHost animation completes.
        /// </summary>
        public void OnEnterHostAnimationFinished()
        {
            if (candidateHost == null) return;

            HostController hostToPossess = candidateHost;
            candidateHost = null;

            isSoulForm = false;
            currentHost = hostToPossess;
            lastPossessedHost = hostToPossess;
            soulFormTimer = 0f;
            isSoulDying = false;
            ClearAllHostHighlights();

            // 1. Hide Soul
            if (soulController != null)
            {
                soulController.SetVisible(false);
                soulController.SetInputEnabled(false);
            }

            // 2. Unfreeze World Time back to Normal
            Time.timeScale = normalTimeScale;

            // 3. Track Host cleanly
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.SetTarget(hostToPossess.transform);
                float targetZoom = CameraFollow.Instance.HostCameraSize;
                CameraFollow.Instance.SetZoom(targetZoom, zoomSpeed);
            }

            // 4. Fade out subtle anxiety atmosphere
            if (CameraSystem.AstralAtmosphere.Instance != null)
            {
                CameraSystem.AstralAtmosphere.Instance.SetAstralActive(false);
            }

            // 4.5. Restore normal music pitch & clear underwater FX
            if (Audio.MusicManager.Instance != null)
            {
                Audio.MusicManager.Instance.SetSoulMusicFilter(false);
            }

            // 5. Awaken Host and trigger reverse knockdown standup routine
            UI.EnemyHealthBar.DestroyOrHideBarFor(hostToPossess.transform);
            hostToPossess.OnPossessedByPlayer();

            // 6. همگام‌سازی کالبد تسخیر شده با سیستم چک‌پوینت و سیو بازی
            if (Save.SaveManager.Instance != null)
            {
                Save.SaveManager.Instance.EnsureSavedHostUpdated(hostToPossess);
            }

            Debug.Log($"[PossessionManager] Possession Complete! Time Scale restored. Controlling {hostToPossess.HostName}.");
        }

        /// <summary>
        /// ورود و تسخیر مستقیم هاست بدون فاز ترنزیشن پرواز روح (برای لود بازی از چک‌پوینت)
        /// </summary>
        public void PossessHostInstant(HostController host, float savedHp = -1f, float savedMaxHp = -1f)
        {
            if (host == null) return;
            candidateHost = null;
            isSoulForm = false;
            currentHost = host;
            lastPossessedHost = host;
            soulFormTimer = 0f;
            isSoulDying = false;
            ClearAllHostHighlights();

            // 1. Hide Soul completely
            if (soulController != null)
            {
                soulController.SetVisible(false);
                soulController.SetInputEnabled(false);
                soulController.gameObject.SetActive(false);
            }

            // 2. Unfreeze World Time back to Normal
            Time.timeScale = normalTimeScale;

            // 3. Track Host cleanly
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.SetTarget(host.transform);
                float targetZoom = CameraFollow.Instance.HostCameraSize;
                CameraFollow.Instance.SetZoom(targetZoom, 0f);
            }

            // 4. Fade out subtle anxiety atmosphere
            if (CameraSystem.AstralAtmosphere.Instance != null)
            {
                CameraSystem.AstralAtmosphere.Instance.SetAstralActive(false);
            }

            // 4.5. Restore normal music pitch & clear underwater FX
            if (Audio.MusicManager.Instance != null)
            {
                Audio.MusicManager.Instance.SetSoulMusicFilter(false, 0.2f);
            }

            // 5. Initialize Host Instant (no stand-up lock, free movement)
            UI.EnemyHealthBar.DestroyOrHideBarFor(host.transform);
            host.InitializePossessedInstant(savedHp, savedMaxHp);

            Debug.Log($"[PossessionManager] Instant possession into {host.HostName} completed successfully.");
        }

        public void ClearAllHostHighlights()
        {
            if (candidateHost != null)
            {
                candidateHost.SetHighlight(false);
                candidateHost = null;
            }
            for (int i = 0; i < registeredHosts.Count; i++)
            {
                if (registeredHosts[i] != null)
                {
                    registeredHosts[i].SetHighlight(false);
                }
            }
        }

        /// <summary>
        /// Called when the player presses E while controlling a host.
        /// </summary>
        public void EjectSoulFromHost()
        {
            if (currentHost == null || soulController == null) return;

            lastPossessedHost = currentHost;
            Debug.Log($"[PossessionManager] Ejecting Soul from {currentHost.HostName}...");

            // خروج در مرکز بصری کالبد (ارتفاع سطح پایین -1.9f یا سطح بالا -0.09f)
            float hostCenterX = GetHostCenterX(currentHost);
            float targetSoulY = GetHostCenterY(currentHost);
            Vector3 emergePos = new Vector3(hostCenterX, targetSoulY, soulController.transform.position.z);
            soulBaselineFloatingY = targetSoulY;

            currentHost.OnEjectedByPlayer();

            // 1. Position and trigger Soul ExitHost
            soulFormTimer = 0f;
            isSoulDying = false;
            soulController.EjectFromHost(emergePos);

            // 2. Re-enter Astral Time Freeze Mode
            EnterSoulAstralMode();
        }
        #endregion
    }
}

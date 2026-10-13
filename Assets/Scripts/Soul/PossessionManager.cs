using System.Collections.Generic;
using UnityEngine;
using HollowHost.CameraSystem;
using HollowHost.Host;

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

        private readonly List<HostController> registeredHosts = new List<HostController>();
        private float soulBaselineFloatingY = 0.03f;

        public bool IsSoulForm => isSoulForm;
        public HostController CurrentHost => currentHost;
        public HostController CandidateHost => candidateHost;
        public SoulController Soul => soulController;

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
        }

        private void Update()
        {
            if (isSoulForm)
            {
                UpdateCandidateHostDetection();
                HandleSoulPossessionInput();
            }
        }

        #region Astral Soul Mode (دکتر استرنج: زمان دنیا صفر، زوم دوربین روی روح)
        public void EnterSoulAstralMode()
        {
            isSoulForm = true;
            currentHost = null;

            // 1. Freeze World Time
            Time.timeScale = astralTimeScale;

            // 2. Enable Soul
            if (soulController != null)
            {
                soulController.gameObject.SetActive(true);
                soulController.SetVisible(true);
                soulController.SetInputEnabled(true);
            }

            // 3. Zoom Camera in on Soul
            if (CameraFollow.Instance != null && soulController != null)
            {
                CameraFollow.Instance.SetTarget(soulController.transform);
                CameraFollow.Instance.SetZoom(soulAstralZoom, zoomSpeed);
            }

            Debug.Log("[PossessionManager] Doctor Strange Astral Mode Activated: World Time = 0, Camera Zoomed on Soul.");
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

        private void UpdateCandidateHostDetection()
        {
            if (soulController == null) return;

            Vector2 soulPos = soulController.transform.position;
            HostController closest = null;
            float closestDist = possessionRange;

            for (int i = 0; i < registeredHosts.Count; i++)
            {
                HostController host = registeredHosts[i];
                if (host == null || !host.IsKnockedDown || host.IsPossessed) continue;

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

            // Check if player pressed E near candidate host
            if (soulController.WasInteractPressed())
            {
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

        private void StartPossessionSequence(HostController targetHost)
        {
            Debug.Log($"[PossessionManager] Starting possession into {targetHost.HostName}...");

            // Align soul horizontally to exact visual center of target host, while strictly maintaining soul's floating height Y!
            float hostCenterX = GetHostCenterX(targetHost);
            Vector3 targetPos = new Vector3(hostCenterX, soulBaselineFloatingY, soulController.transform.position.z);
            soulController.transform.position = targetPos;

            // Trigger Soul EnterHost state
            soulController.PossessTarget(targetHost.transform);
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

            // 1. Hide Soul
            if (soulController != null)
            {
                soulController.SetVisible(false);
                soulController.SetInputEnabled(false);
            }

            // 2. Unfreeze World Time back to Normal
            Time.timeScale = normalTimeScale;

            // 3. Reset Camera Zoom & Track Host
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.SetTarget(hostToPossess.transform);
                CameraFollow.Instance.SetZoom(hostNormalZoom, zoomSpeed);
            }

            // 4. Awaken Host and hand over Player Controls
            hostToPossess.OnPossessedByPlayer();

            Debug.Log($"[PossessionManager] Possession Complete! Time Scale restored to 1.0. Controlling {hostToPossess.HostName}.");
        }

        /// <summary>
        /// Called when the player presses E while controlling a host.
        /// </summary>
        public void EjectSoulFromHost()
        {
            if (currentHost == null || soulController == null) return;

            Debug.Log($"[PossessionManager] Ejecting Soul from {currentHost.HostName}...");

            // Emerge at the exact center X of host, while strictly maintaining soul's floating height Y!
            float hostCenterX = GetHostCenterX(currentHost);
            Vector3 emergePos = new Vector3(hostCenterX, soulBaselineFloatingY, soulController.transform.position.z);
            currentHost.OnEjectedByPlayer();

            // 1. Position and trigger Soul ExitHost
            soulController.EjectFromHost(emergePos);

            // 2. Re-enter Astral Time Freeze Mode
            EnterSoulAstralMode();
        }
        #endregion
    }
}

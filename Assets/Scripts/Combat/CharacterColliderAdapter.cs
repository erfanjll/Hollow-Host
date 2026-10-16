using UnityEngine;

namespace HollowHost.Combat
{
    public enum CharacterColliderType
    {
        AutoDetect,
        Ran,
        Giant,
        Javelin,
        Boss
    }

    public enum ColliderPosture
    {
        Normal,
        Dash,
        Jump,
        KnockedDown
    }

    [System.Serializable]
    public struct ColliderPreset
    {
        public CapsuleDirection2D direction;
        public Vector2 size;
        public Vector2 offset;

        public ColliderPreset(CapsuleDirection2D dir, Vector2 sz, Vector2 off)
        {
            direction = dir;
            size = sz;
            offset = off;
        }
    }

    /// <summary>
    /// Dynamically adjusts the character's CapsuleCollider2D to precisely match current animation poses
    /// (Upright standing/running, low-profile dashing, tucked jumping, flat knocked-down corpses)
    /// in BOTH Host mode (Player control) and Enemy mode (AI control).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CapsuleCollider2D))]
    public class CharacterColliderAdapter : MonoBehaviour
    {
        [Header("Character Identification")]
        [SerializeField] private CharacterColliderType characterType = CharacterColliderType.AutoDetect;

        [Header("Live Posture State")]
        [SerializeField] private ColliderPosture currentPosture = ColliderPosture.Normal;

        [Header("Dynamic Synchronization")]
        [Tooltip("If true, monitors Animator states in LateUpdate to guarantee exact animation sync every frame.")]
        [SerializeField] private bool autoSyncWithAnimator = true;

        [Header("Collider Presets")]
        [SerializeField] private ColliderPreset normalPreset;
        [SerializeField] private ColliderPreset dashPreset;
        [SerializeField] private ColliderPreset jumpPreset;
        [SerializeField] private ColliderPreset knockedDownPreset;

        private CapsuleCollider2D col;
        private Animator anim;
        private Host.HostController hostCtrl;
        private bool isInitialized = false;

        public ColliderPosture CurrentPosture => currentPosture;
        public CharacterColliderType CharacterType => characterType;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Start()
        {
            // Initial sync on spawn/start (e.g., if placed in scene knocked down from the start)
            SyncWithCurrentState(true);
        }

        public void EnsureInitialized()
        {
            if (isInitialized) return;

            col = GetComponent<CapsuleCollider2D>();
            anim = GetComponent<Animator>();
            if (anim == null)
            {
                anim = GetComponentInChildren<Animator>();
            }
            hostCtrl = GetComponent<Host.HostController>();

            if (characterType == CharacterColliderType.AutoDetect)
            {
                DetectCharacterType();
            }

            SetupPresetsForType(characterType);
            isInitialized = true;
        }

        private void DetectCharacterType()
        {
            if (GetComponent<AI.GiantAI>() != null || GetComponent<Host.GiantHostController>() != null || gameObject.name.Contains("Giant"))
            {
                characterType = CharacterColliderType.Giant;
            }
            else if (GetComponent<AI.BossAI>() != null || gameObject.name.Contains("Boss"))
            {
                characterType = CharacterColliderType.Boss;
            }
            else if (GetComponent<AI.ChimeAI>() != null || GetComponent<Host.JavelinHostController>() != null || gameObject.name.Contains("Javelin"))
            {
                characterType = CharacterColliderType.Javelin;
            }
            else
            {
                characterType = CharacterColliderType.Ran;
            }
        }

        public void SetupPresetsForType(CharacterColliderType type)
        {
            switch (type)
            {
                case CharacterColliderType.Ran:
                    // Upright ninja (1.85m height, 0.70m width)
                    normalPreset = new ColliderPreset(CapsuleDirection2D.Vertical, new Vector2(0.70f, 1.85f), new Vector2(0f, 0.95f));
                    // Horizontal streamlined phantom rush (aligned with ground plane)
                    dashPreset = new ColliderPreset(CapsuleDirection2D.Horizontal, new Vector2(1.45f, 0.75f), new Vector2(0f, 0.40f));
                    // Keep jump preset identical to normal upright to preserve ground contact physics and eliminate landing glitch
                    jumpPreset = normalPreset;
                    // Flat body lying on ground (0.42m height, 1.85m length)
                    knockedDownPreset = new ColliderPreset(CapsuleDirection2D.Horizontal, new Vector2(1.85f, 0.42f), new Vector2(0f, 0.23f));
                    break;

                case CharacterColliderType.Giant:
                    // Colossus (3.2m height, 1.4m width)
                    normalPreset = new ColliderPreset(CapsuleDirection2D.Vertical, new Vector2(1.40f, 3.20f), new Vector2(0f, 1.60f));
                    dashPreset = normalPreset;
                    jumpPreset = normalPreset;
                    // Massive colossus body resting flat on ground
                    knockedDownPreset = new ColliderPreset(CapsuleDirection2D.Horizontal, new Vector2(3.20f, 0.85f), new Vector2(0f, 0.45f));
                    break;

                case CharacterColliderType.Javelin:
                    // Upright nimble thrower
                    normalPreset = new ColliderPreset(CapsuleDirection2D.Vertical, new Vector2(0.70f, 1.85f), new Vector2(0f, 0.95f));
                    // Low phantom dash aligned with ground
                    dashPreset = new ColliderPreset(CapsuleDirection2D.Horizontal, new Vector2(1.45f, 0.75f), new Vector2(0f, 0.40f));
                    // Jump remains upright to preserve ground landing
                    jumpPreset = normalPreset;
                    // Flat body on ground
                    knockedDownPreset = new ColliderPreset(CapsuleDirection2D.Horizontal, new Vector2(1.85f, 0.42f), new Vector2(0f, 0.23f));
                    break;

                case CharacterColliderType.Boss:
                    // Massive boss (4.4m height, 1.8m width)
                    normalPreset = new ColliderPreset(CapsuleDirection2D.Vertical, new Vector2(1.80f, 4.40f), new Vector2(0f, 2.20f));
                    dashPreset = normalPreset;
                    jumpPreset = normalPreset;
                    // Kneeling defeated boss
                    knockedDownPreset = new ColliderPreset(CapsuleDirection2D.Vertical, new Vector2(2.40f, 2.20f), new Vector2(0f, 1.10f));
                    break;
            }
        }

        public void SetNormal(bool force = false) => SetPosture(ColliderPosture.Normal, force);
        public void SetDash(bool force = false) => SetPosture(ColliderPosture.Dash, force);
        public void SetJump(bool force = false) => SetPosture(ColliderPosture.Jump, force);
        public void SetKnockedDown(bool force = false) => SetPosture(ColliderPosture.KnockedDown, force);

        public void SetPosture(ColliderPosture posture, bool force = false)
        {
            EnsureInitialized();
            if (!force && currentPosture == posture) return;

            currentPosture = posture;
            ColliderPreset p = GetPreset(posture);

            if (col != null)
            {
                col.direction = p.direction;
                col.size = p.size;
                col.offset = p.offset;
                CharacterCollisionManager.RefreshIgnoreFor(col);
            }
        }

        private ColliderPreset GetPreset(ColliderPosture posture)
        {
            switch (posture)
            {
                case ColliderPosture.Dash: return dashPreset;
                case ColliderPosture.Jump: return jumpPreset;
                case ColliderPosture.KnockedDown: return knockedDownPreset;
                default: return normalPreset;
            }
        }

        private void LateUpdate()
        {
            if (!autoSyncWithAnimator) return;
            SyncWithCurrentState(false);
        }

        public void SyncWithCurrentState(bool force)
        {
            // 1. Primary check: Is character knocked down / defeated / resting on ground?
            if (CharacterCollisionManager.IsKnockedDown(gameObject))
            {
                SetPosture(ColliderPosture.KnockedDown, force);
                return;
            }

            // If animator is available, check active clip/state
            if (anim != null)
            {
                AnimatorStateInfo state = anim.GetCurrentAnimatorStateInfo(0);

                // Knocked Down / Defeated / Rest states
                if (state.IsName("KnockedDown") || state.IsName("KnockedDown_Rest") ||
                    state.IsName("Ran_KnockedDown") || state.IsName("Ran_KnockedDown_Rest") ||
                    state.IsName("Giant_KnockedDown") || state.IsName("Giant_KnockedDown_Rest") ||
                    state.IsName("Javelin_KnockedDown") || state.IsName("Javelin_KnockedDown_Rest") ||
                    state.IsName("Nock"))
                {
                    SetPosture(ColliderPosture.KnockedDown, force);
                    return;
                }

                // StandUp sequence: transitioning from ground back to upright
                if (state.IsName("StandUp") || state.IsName("Ran_StandUp") ||
                    state.IsName("Giant_StandUp") || state.IsName("Javelin_StandUp"))
                {
                    if (state.normalizedTime < 0.55f)
                    {
                        SetPosture(ColliderPosture.KnockedDown, force);
                        return;
                    }
                    else
                    {
                        SetPosture(ColliderPosture.Normal, force);
                        return;
                    }
                }

                // Dash states
                if (state.IsName("Dash") || state.IsName("Ran_Dash") || state.IsName("Javelin_Dash") ||
                    (hostCtrl != null && hostCtrl.IsDashing))
                {
                    SetPosture(ColliderPosture.Dash, force);
                    return;
                }

                // Jump states (airborne) - maintain normal upright baseline
                if (state.IsName("Jump") || state.IsName("Ran_Jump") ||
                    (hostCtrl != null && hostCtrl.IsJumping))
                {
                    SetPosture(ColliderPosture.Normal, force);
                    return;
                }
            }

            // Fallback to HostController state flags if animator is transitioning
            if (hostCtrl != null)
            {
                if (hostCtrl.IsKnockedDown)
                {
                    SetPosture(ColliderPosture.KnockedDown, force);
                    return;
                }
                if (hostCtrl.IsDashing)
                {
                    SetPosture(ColliderPosture.Dash, force);
                    return;
                }
                if (hostCtrl.IsJumping)
                {
                    SetPosture(ColliderPosture.Normal, force);
                    return;
                }
            }

            // Default posture: Normal upright
            SetPosture(ColliderPosture.Normal, force);
        }

        private void OnDrawGizmosSelected()
        {
            if (col == null) col = GetComponent<CapsuleCollider2D>();
            if (col == null) return;

            Gizmos.color = currentPosture switch
            {
                ColliderPosture.KnockedDown => new Color(1f, 0.3f, 0.2f, 0.9f),
                ColliderPosture.Dash => new Color(0.2f, 0.7f, 1f, 0.9f),
                ColliderPosture.Jump => new Color(1f, 0.9f, 0.2f, 0.9f),
                _ => new Color(0.2f, 1f, 0.4f, 0.85f)
            };

            Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
        }
    }
}

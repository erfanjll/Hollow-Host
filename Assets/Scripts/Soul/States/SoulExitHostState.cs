using UnityEngine;

namespace HollowHost.Soul.States
{
    /// <summary>
    /// State when the Soul is ejected / exits from a depleted host.
    /// (Skeleton implementation for future host ejection integration)
    /// </summary>
    public class SoulExitHostState : SoulBaseState
    {
        private float timer = 0f;
        private bool isCompleted = false;

        public SoulExitHostState(SoulController soul) : base(soul) { }

        public override void Enter()
        {
            Debug.Log("[SoulState] Ejecting / Exiting Host Body - Starting ExitHost animation...");
            Soul.SetTransitioning(true);
            Soul.ResetVelocity();
            Soul.SetInputEnabled(false);
            Soul.SetVisible(true);
            Soul.PlayAnimation(SoulController.AnimExitHost, force: true);
            timer = 0f;
            isCompleted = false;
        }

        public override void Update()
        {
            if (isCompleted) return;

            timer += Time.unscaledDeltaTime;
            float duration = Soul.ExitHostDuration / Mathf.Max(0.1f, Soul.AnimationSpeed);

            if (timer >= duration)
            {
                isCompleted = true;
                Soul.OnExitHostComplete();
            }
        }

        public override void FixedUpdate()
        {
            Soul.ResetVelocity();
        }

        public override void Exit()
        {
            Debug.Log("[SoulState] Exited ExitHostState.");
        }
    }
}

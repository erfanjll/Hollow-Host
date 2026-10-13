using UnityEngine;

namespace HollowHost.Soul.States
{
    /// <summary>
    /// State when the Soul possesses / enters an enemy host body.
    /// (Skeleton implementation for future host possession integration)
    /// </summary>
    public class SoulEnterHostState : SoulBaseState
    {
        private float timer = 0f;
        private bool isCompleted = false;

        public SoulEnterHostState(SoulController soul) : base(soul) { }

        public override void Enter()
        {
            Debug.Log("[SoulState] Entering Host Body - Starting EnterHost animation...");
            Soul.SetTransitioning(true);
            Soul.ResetVelocity();
            Soul.SetInputEnabled(false);
            Soul.SetVisible(true);
            Soul.PlayAnimation(SoulController.AnimEnterHost, force: true);
            timer = 0f;
            isCompleted = false;
        }

        public override void Update()
        {
            if (isCompleted) return;

            timer += Time.unscaledDeltaTime;
            float duration = Soul.EnterHostDuration / Mathf.Max(0.1f, Soul.AnimationSpeed);

            if (timer >= duration)
            {
                isCompleted = true;
                Soul.OnEnterHostComplete();
            }
        }

        public override void FixedUpdate()
        {
            Soul.ResetVelocity();
        }

        public override void Exit()
        {
            Debug.Log("[SoulState] Exited EnterHostState.");
        }
    }
}

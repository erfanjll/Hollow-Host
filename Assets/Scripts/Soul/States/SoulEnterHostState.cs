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
        private Vector3 startPos;
        private Vector3 targetPos;

        public SoulEnterHostState(SoulController soul) : base(soul) { }

        public void SetTargetPosition(Vector3 target)
        {
            targetPos = target;
        }

        public override void Enter()
        {
            Debug.Log("[SoulState] Entering Host Body - Starting EnterHost animation and smooth convergence...");
            Soul.SetTransitioning(true);
            Soul.ResetVelocity();
            Soul.SetInputEnabled(false);
            Soul.SetVisible(true);
            Soul.PlayAnimation(SoulController.AnimEnterHost, force: true);
            timer = 0f;
            isCompleted = false;

            startPos = Soul.transform.position;
            if (targetPos == Vector3.zero)
            {
                targetPos = startPos;
            }
            targetPos.z = startPos.z;
        }

        public override void Update()
        {
            if (isCompleted) return;

            timer += Time.unscaledDeltaTime;
            float duration = Soul.EnterHostDuration / Mathf.Max(0.1f, Soul.AnimationSpeed);
            float t = Mathf.Clamp01(timer / duration);

            // Smooth convergence: glide smoothly from initial position to target host position
            Soul.transform.position = Vector3.Lerp(startPos, targetPos, Mathf.SmoothStep(0f, 1f, t));

            if (timer >= duration)
            {
                Soul.transform.position = targetPos;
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

using UnityEngine;

namespace HollowHost.Soul.States
{
    public class SoulIdleState : SoulBaseState
    {
        public bool SkipStopTransition { get; set; } = true; // Default to true on initial game start
        private float stopWalkTimer = 0f;
        private const float StopWalkDuration = 0.20f;
        private bool isIdleLoop = false;

        public SoulIdleState(SoulController soul) : base(soul) { }

        public override void Enter()
        {
            if (SkipStopTransition)
            {
                SkipStopTransition = false;
                isIdleLoop = true;
                Soul.PlayAnimation(SoulController.AnimIdle, force: true);
                return;
            }

            stopWalkTimer = 0f;
            isIdleLoop = false;
            Soul.PlayAnimation(SoulController.AnimStopWalk, force: true);
        }

        public override void Update()
        {
            Vector2 input = Soul.GetMovementInput();

            // Zero input lag: transition immediately if player taps movement
            if (input.sqrMagnitude > 0.01f)
            {
                Soul.StateMachine.ChangeState(Soul.MoveState);
                return;
            }

            if (!isIdleLoop)
            {
                stopWalkTimer += Time.unscaledDeltaTime;
                if (stopWalkTimer >= StopWalkDuration / Mathf.Max(0.1f, Soul.AnimationSpeed))
                {
                    isIdleLoop = true;
                    Soul.PlayAnimation(SoulController.AnimIdle, force: true);
                }
            }
        }

        public override void FixedUpdate()
        {
            // Smoothly damp any residual drift to a complete stop
            Soul.ApplyDeceleration();
        }
    }
}

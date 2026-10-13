using UnityEngine;

namespace HollowHost.Soul.States
{
    public class SoulMoveState : SoulBaseState
    {
        private float startWalkTimer = 0f;
        private const float StartWalkDuration = 0.20f;
        private bool isWalkingLoop = false;

        public SoulMoveState(SoulController soul) : base(soul) { }

        public override void Enter()
        {
            startWalkTimer = 0f;
            isWalkingLoop = false;
            Soul.PlayAnimation(SoulController.AnimStartWalk, force: true);
        }

        public override void Update()
        {
            Vector2 input = Soul.GetMovementInput();

            // Face movement direction
            if (Mathf.Abs(input.x) > 0.05f)
            {
                Soul.SetFacingDirection(input.x > 0);
            }

            if (!isWalkingLoop)
            {
                startWalkTimer += Time.unscaledDeltaTime;
                if (startWalkTimer >= StartWalkDuration / Mathf.Max(0.1f, Soul.AnimationSpeed))
                {
                    isWalkingLoop = true;
                    Soul.PlayAnimation(SoulController.AnimWalk, force: true);
                }
            }

            // In Time.timeScale == 0 mode, FixedUpdate doesn't run, handle transition here:
            if (Time.timeScale == 0f)
            {
                if (input.sqrMagnitude < 0.01f && Soul.CurrentSpeedX < 0.05f)
                {
                    Soul.ResetVelocity();
                    Soul.StateMachine.ChangeState(Soul.IdleState);
                }
            }
        }

        public override void FixedUpdate()
        {
            Vector2 input = Soul.GetMovementInput();

            if (input.sqrMagnitude > 0.01f)
            {
                // Accelerate towards target velocity
                Soul.ApplyAcceleration(input);
            }
            else
            {
                // Decelerate with momentum (heavy inertia)
                Soul.ApplyDeceleration();

                // If practically stopped and no input, transition to Idle
                if (Soul.CurrentVelocity.sqrMagnitude < 0.02f)
                {
                    Soul.ResetVelocity();
                    Soul.StateMachine.ChangeState(Soul.IdleState);
                }
            }
        }
    }
}

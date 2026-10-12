using UnityEngine;

namespace HollowHost.Soul.States
{
    public class SoulMoveState : SoulBaseState
    {
        private static readonly int WalkAnimHash = Animator.StringToHash("Soul_Walk");

        public SoulMoveState(SoulController soul) : base(soul) { }

        public override void Enter()
        {
            Soul.PlayAnimation(WalkAnimHash);
        }

        public override void Update()
        {
            Vector2 input = Soul.GetMovementInput();

            // Face movement direction
            if (Mathf.Abs(input.x) > 0.05f)
            {
                Soul.SetFacingDirection(input.x > 0);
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

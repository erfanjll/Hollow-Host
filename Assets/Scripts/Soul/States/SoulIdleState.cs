using UnityEngine;

namespace HollowHost.Soul.States
{
    public class SoulIdleState : SoulBaseState
    {
        public SoulIdleState(SoulController soul) : base(soul) { }

        public override void Enter()
        {
            Soul.PlayAnimation(SoulController.AnimIdle);
        }

        public override void Update()
        {
            Vector2 input = Soul.GetMovementInput();

            // Transition to move if player gives movement input
            if (input.sqrMagnitude > 0.01f)
            {
                Soul.StateMachine.ChangeState(Soul.MoveState);
            }
        }

        public override void FixedUpdate()
        {
            // Smoothly damp any residual drift to a complete stop
            Soul.ApplyDeceleration();
        }
    }
}

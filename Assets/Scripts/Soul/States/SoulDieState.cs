using UnityEngine;

namespace HollowHost.Soul.States
{
    public class SoulDieState : SoulBaseState
    {
        private static readonly int DieAnimHash = Animator.StringToHash("Soul_Die");

        public SoulDieState(SoulController soul) : base(soul) { }

        public override void Enter()
        {
            Debug.Log("[SoulState] Soul Dissolving / Dying...");
            Soul.ResetVelocity();
            Soul.PlayAnimation(DieAnimHash);
            Soul.SetInputEnabled(false);
        }

        public override void Update()
        {
            // Remains in death state until respawn / game over triggers
        }
    }
}

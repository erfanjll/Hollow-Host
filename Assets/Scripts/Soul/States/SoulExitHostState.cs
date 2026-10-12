using UnityEngine;

namespace HollowHost.Soul.States
{
    /// <summary>
    /// State when the Soul is ejected / exits from a depleted host.
    /// (Skeleton implementation for future host ejection integration)
    /// </summary>
    public class SoulExitHostState : SoulBaseState
    {
        public SoulExitHostState(SoulController soul) : base(soul) { }

        public override void Enter()
        {
            Debug.Log("[SoulState] Ejecting from Host Body...");
            // TODO: In subsequent steps, trigger world freeze, camera zoom, spawn soul at host pos.
        }

        public override void Update()
        {
            // Transition immediately to Idle once spawned in world
            Soul.StateMachine.ChangeState(Soul.IdleState);
        }

        public override void Exit()
        {
            Debug.Log("[SoulState] Soul fully materialized in world.");
        }
    }
}

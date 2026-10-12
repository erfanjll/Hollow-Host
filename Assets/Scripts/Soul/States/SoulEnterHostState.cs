using UnityEngine;

namespace HollowHost.Soul.States
{
    /// <summary>
    /// State when the Soul possesses / enters an enemy host body.
    /// (Skeleton implementation for future host possession integration)
    /// </summary>
    public class SoulEnterHostState : SoulBaseState
    {
        public SoulEnterHostState(SoulController soul) : base(soul) { }

        public override void Enter()
        {
            Debug.Log("[SoulState] Entering Host Body...");
            // TODO: In subsequent steps, trigger possession VFX, time unfreeze, and transfer control to host.
            Soul.ResetVelocity();
        }

        public override void Update()
        {
        }

        public override void Exit()
        {
            Debug.Log("[SoulState] Completed Host Possession.");
        }
    }
}

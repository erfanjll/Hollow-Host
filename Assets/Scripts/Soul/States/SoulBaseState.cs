using HollowHost.Core.StateMachine;

namespace HollowHost.Soul.States
{
    public abstract class SoulBaseState : IState
    {
        protected readonly SoulController Soul;

        protected SoulBaseState(SoulController soul)
        {
            Soul = soul;
        }

        public virtual void Enter() { }
        public virtual void Update() { }
        public virtual void FixedUpdate() { }
        public virtual void Exit() { }
    }
}

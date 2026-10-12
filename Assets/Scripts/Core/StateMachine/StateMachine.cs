using System;
using UnityEngine;

namespace HollowHost.Core.StateMachine
{
    public class StateMachine
    {
        public IState CurrentState { get; private set; }
        public event Action<IState> OnStateChanged;

        public void Initialize(IState startingState)
        {
            if (startingState == null) return;
            CurrentState = startingState;
            CurrentState.Enter();
            OnStateChanged?.Invoke(CurrentState);
        }

        public void ChangeState(IState newState)
        {
            if (newState == null || newState == CurrentState) return;

            CurrentState?.Exit();
            CurrentState = newState;
            CurrentState.Enter();
            OnStateChanged?.Invoke(CurrentState);
        }

        public void Update()
        {
            CurrentState?.Update();
        }

        public void FixedUpdate()
        {
            CurrentState?.FixedUpdate();
        }
    }
}

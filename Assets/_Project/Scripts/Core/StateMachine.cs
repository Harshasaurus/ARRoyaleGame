using System;
using System.Collections.Generic;

namespace Lanefront.Core
{
    /// <summary>Generic enum-keyed state machine supporting enter, exit, and tick callbacks.</summary>
    public sealed class StateMachine<TState> where TState : struct, Enum
    {
        struct StateHooks
        {
            public Action OnEnter;
            public Action OnExit;
            public Action<float> OnTick;
        }

        readonly Dictionary<TState, StateHooks> _hooks = new Dictionary<TState, StateHooks>(8);
        bool _hasState;

        /// <summary>Current active state.</summary>
        public TState CurrentState { get; private set; }

        /// <summary>Configures lifecycle callbacks for one state.</summary>
        public void Configure(TState state, Action onEnter = null, Action onExit = null, Action<float> onTick = null)
        {
            _hooks[state] = new StateHooks
            {
                OnEnter = onEnter,
                OnExit = onExit,
                OnTick = onTick
            };
        }

        /// <summary>Transitions cleanly to nextState, invoking exit then enter callbacks.</summary>
        public void TransitionTo(TState nextState)
        {
            if (_hasState && EqualityComparer<TState>.Default.Equals(CurrentState, nextState))
            {
                return;
            }

            if (_hasState && _hooks.TryGetValue(CurrentState, out StateHooks prevHooks))
            {
                prevHooks.OnExit?.Invoke();
            }

            CurrentState = nextState;
            _hasState = true;

            if (_hooks.TryGetValue(nextState, out StateHooks nextHooks))
            {
                nextHooks.OnEnter?.Invoke();
            }
        }

        /// <summary>Ticks the current state's update callback if configured.</summary>
        public void Tick(float deltaTime)
        {
            if (_hasState && _hooks.TryGetValue(CurrentState, out StateHooks hooks))
            {
                hooks.OnTick?.Invoke(deltaTime);
            }
        }
    }
}

using FastApi_NetCore.Core.Interfaces.Results;
using FastApi_NetCore.Core.Interfaces.State;
using FastApi_NetCore.Core.Contracts.Results;

namespace FastApi_NetCore.Core.Contracts.State
{
    public class StateMachine<TState> : IStateMachine<TState> where TState : notnull
    {
        private readonly object _lock = new();
        private readonly Dictionary<TState, HashSet<TState>> _validTransitions = new();
        private readonly List<IStateValidator<TState>> _validators = new();
        private readonly List<IStateTransition<TState>> _transitionHistory = new();

        public TState CurrentState { get; private set; }
        public DateTime CreatedAt { get; }

        public StateMachine(TState initialState)
        {
            CurrentState = initialState;
            CreatedAt = DateTime.UtcNow;
        }

        public bool CanTransitionTo(TState targetState)
        {
            if (CurrentState != null && EqualityComparer<TState>.Default.Equals(CurrentState, targetState))
                return true;

            lock (_lock)
            {
                if (_validTransitions.TryGetValue(CurrentState, out var validTargets))
                    return validTargets.Contains(targetState);

                return false;
            }
        }

        public IStateTransitionResult<TState> TryTransition(TState targetState, string? reason = null)
            => TryTransition(targetState, reason, context: null);

        public IStateTransitionResult<TState> TryTransition(TState targetState, string? reason, object? context)
        {
            var fromState = CurrentState;

            lock (_lock)
            {
                if (!CanTransitionTo(targetState))
                {
                    var invalidReason = $"Cannot transition from {fromState} to {targetState}";
                    return new StateTransitionResult<TState>
                    {
                        CanTransition = false,
                        FromState = fromState,
                        ToState = targetState,
                        Reason = invalidReason,
                        TransitionResult = OperationResult.Failure(invalidReason)
                    };
                }

                foreach (var validator in _validators)
                {
                    if (!validator.CanTransition(fromState, targetState))
                    {
                        var invalidReason = validator.GetInvalidReason(fromState, targetState) ?? "Transition validation failed";
                        return new StateTransitionResult<TState>
                        {
                            CanTransition = false,
                            FromState = fromState,
                            ToState = targetState,
                            Reason = invalidReason,
                            TransitionResult = OperationResult.Failure(invalidReason)
                        };
                    }
                }

                var transition = new StateTransition<TState>
                {
                    FromState = fromState,
                    ToState = targetState,
                    Timestamp = DateTime.UtcNow,
                    Reason = reason,
                    Context = context,
                    IsValid = true
                };

                _transitionHistory.Add(transition);
                CurrentState = targetState;

                return new StateTransitionResult<TState>
                {
                    CanTransition = true,
                    FromState = fromState,
                    ToState = targetState,
                    Reason = reason,
                    TransitionResult = OperationResult.Success()
                };
            }
        }

        public IReadOnlySet<TState> GetValidTransitions()
        {
            lock (_lock)
            {
                if (_validTransitions.TryGetValue(CurrentState, out var validTargets))
                    return validTargets.ToHashSet();
                return new HashSet<TState>();
            }
        }

        public void RegisterTransitionValidator(IStateValidator<TState> validator)
        {
            lock (_lock)
            {
                _validators.Add(validator);
            }
        }

        public void DefineTransitions(TState fromState, params TState[] toStates)
        {
            lock (_lock)
            {
                if (!_validTransitions.ContainsKey(fromState))
                    _validTransitions[fromState] = new HashSet<TState>();
                foreach (var toState in toStates)
                    _validTransitions[fromState].Add(toState);
            }
        }

        public IStateSnapshot<TState> CreateSnapshot()
            => new StateMachineSnapshot<TState>(CurrentState, DateTime.UtcNow, _transitionHistory.ToList());
    }

    public readonly struct StateTransition<TState> : IStateTransition<TState> where TState : notnull
    {
        public TState FromState { get; init; }
        public TState ToState { get; init; }
        public DateTime Timestamp { get; init; }
        public string? Reason { get; init; }
        public object? Context { get; init; }
        public bool IsValid { get; init; }
    }

    public readonly struct StateTransitionResult<TState> : IStateTransitionResult<TState> where TState : notnull
    {
        public bool CanTransition { get; init; }
        public TState FromState { get; init; }
        public TState ToState { get; init; }
        public string? Reason { get; init; }
        public IOperationResult TransitionResult { get; init; }
    }

    public class StateMachineSnapshot<TState> : IStateSnapshot<TState> where TState : notnull
    {
        public TState State { get; }
        public DateTime CapturedAt { get; }
        public IReadOnlyList<IStateTransition<TState>> TransitionHistory { get; }

        public StateMachineSnapshot(TState state, DateTime capturedAt, List<IStateTransition<TState>> history)
        {
            State = state;
            CapturedAt = capturedAt;
            TransitionHistory = history;
        }
    }
}

using FastApi_NetCore.Core.Interfaces.Results;

namespace FastApi_NetCore.Core.Interfaces.State
{
    public interface IStateMachine<TState> where TState : notnull
    {
        TState CurrentState { get; }
        bool CanTransitionTo(TState targetState);
        IStateTransitionResult<TState> TryTransition(TState targetState, string? reason = null);
        IStateTransitionResult<TState> TryTransition(TState targetState, string? reason, object? context);
        IReadOnlySet<TState> GetValidTransitions();
        void RegisterTransitionValidator(IStateValidator<TState> validator);
    }

    public interface IStateTransition<TState> where TState : notnull
    {
        TState FromState { get; }
        TState ToState { get; }
        DateTime Timestamp { get; }
        string? Reason { get; }
        object? Context { get; }
        bool IsValid { get; }
    }

    public interface IStateValidator<TState> where TState : notnull
    {
        bool CanTransition(TState from, TState to);
        string? GetInvalidReason(TState from, TState to);
    }

    public interface IStateSnapshot<TState> where TState : notnull
    {
        TState State { get; }
        DateTime CapturedAt { get; }
        IReadOnlyList<IStateTransition<TState>> TransitionHistory { get; }
    }
}

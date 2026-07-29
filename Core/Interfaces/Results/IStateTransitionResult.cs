namespace FastApi_NetCore.Core.Interfaces.Results
{
    public interface IStateTransitionResult<TState>
    {
        bool CanTransition { get; }
        TState FromState { get; }
        TState ToState { get; }
        string? Reason { get; }
        IOperationResult TransitionResult { get; }
    }
}

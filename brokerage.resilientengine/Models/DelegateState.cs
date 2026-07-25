namespace brokerage.resilientengine.Models;

public enum DelegateState
{
    Pending,
    Running,
    Completed,
    Compensating,
    Failed
}
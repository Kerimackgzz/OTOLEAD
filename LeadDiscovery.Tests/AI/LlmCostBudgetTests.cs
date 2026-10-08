using LeadDiscovery.Application.Abstractions.AI;
using LeadDiscovery.Infrastructure.AI;

namespace LeadDiscovery.Tests.AI;

public sealed class LlmCostBudgetTests
{
    [Fact]
    public void IsThreadSafe()
    {
        var budget = new LlmCostBudget(1000m);

        Parallel.For(0, 1000, _ => budget.Record(0.5m));

        Assert.Equal(500m, budget.SpentUsd);
    }

    [Fact]
    public void IgnoresNonPositiveCosts()
    {
        var budget = new LlmCostBudget(1m);

        budget.Record(0m);
        budget.Record(-5m);

        Assert.Equal(0m, budget.SpentUsd);
    }

    [Fact]
    public void ThrowsTypedBudgetExceededOnceSpentReachesTheLimit()
    {
        var budget = new LlmCostBudget(1m);
        budget.EnsureAvailable();
        budget.Record(1m);

        var exception = Assert.Throws<LlmProviderException>(budget.EnsureAvailable);

        Assert.Equal(LlmFailureKind.BudgetExceeded, exception.Kind);
        Assert.False(exception.IsRetryable);
    }

    [Fact]
    public void RejectsNegativeLimit()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LlmCostBudget(-0.01m));
    }
}

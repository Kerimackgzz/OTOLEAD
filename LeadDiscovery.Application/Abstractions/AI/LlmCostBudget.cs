namespace LeadDiscovery.Application.Abstractions.AI;

/// <summary>
/// Bir araştırma işi veya kampanya için paylaşılan, iş parçacığı güvenli USD maliyet sınırı. Sınıra ulaşıldıktan
/// sonraki çağrılar <see cref="LlmFailureKind.BudgetExceeded"/> ile sağlayıcıya gitmeden reddedilir. Maliyet çağrı
/// tamamlandıktan sonra yazıldığı için eşzamanlı çağrılar sınırı en fazla uçuştaki çağrı sayısı kadar aşabilir.
/// </summary>
public sealed class LlmCostBudget
{
    private readonly Lock _gate = new();
    private decimal _spentUsd;

    public LlmCostBudget(decimal maxUsd)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxUsd);
        MaxUsd = maxUsd;
    }

    public decimal MaxUsd { get; }

    public decimal SpentUsd
    {
        get
        {
            lock (_gate)
                return _spentUsd;
        }
    }

    /// <exception cref="LlmProviderException"><see cref="LlmFailureKind.BudgetExceeded"/></exception>
    public void EnsureAvailable()
    {
        lock (_gate)
        {
            if (_spentUsd >= MaxUsd)
                throw new LlmProviderException(LlmFailureKind.BudgetExceeded);
        }
    }

    public void Record(decimal costUsd)
    {
        if (costUsd <= 0)
            return;

        lock (_gate)
            _spentUsd += costUsd;
    }
}

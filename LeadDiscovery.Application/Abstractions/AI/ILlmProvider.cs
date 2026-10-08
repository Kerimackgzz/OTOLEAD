namespace LeadDiscovery.Application.Abstractions.AI;

/// <summary>
/// Değiştirilebilir LLM sağlayıcı sözleşmesi. Hiçbir çağıran belirli bir modele/SDK'ya özgü özelliğe bağımlı
/// olmamalıdır; yapılandırılmış çıktı <see cref="LlmRequest.JsonSchema"/> ile istenir.
/// </summary>
public interface ILlmProvider
{
    string ProviderName { get; }

    /// <summary>Gerçek API çağrısı yapmayan (örnek çıktı üreten) sağlayıcılar true döndürür.</summary>
    bool IsMock { get; }

    /// <exception cref="LlmProviderException">Sağlayıcı/ağ/kota/bütçe hataları (bkz. <see cref="LlmFailureKind"/>).</exception>
    /// <exception cref="OperationCanceledException">Çağıran iptal etti.</exception>
    Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default);
}

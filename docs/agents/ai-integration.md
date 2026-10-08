# Agent Report

- Agent: Agent 4 — AI & Integration
- Tarih: 2026-10-08
- Issue: [#6 AI-01 — LLM arayüzü, mock provider ve hata modeli](https://github.com/Kerimackgzz/OTOLEAD/issues/6)
- Branch / PR: `feat/ai-provider-foundation` / bu PR (AI-01). AI-02 (`feat/ai-icp-schema`) ve AI-03 (`feat/ai-mock-source`) AI-01 üzerine yığılmış ayrı PR'lar olarak gelecektir; **henüz repoda değildir**.
- Son okunan main commit: `6a31a89` (#23). `docs/api-contracts/v1.md` `main`'de ([#27](https://github.com/Kerimackgzz/OTOLEAD/pull/27)) ve okundu.

## Tamamlanan işler

| Görev | Durum | Not |
|---|---|---|
| AI-01 LLM arayüzü, mock provider, hata modeli | Bu PR'da | Sağlayıcıdan bağımsız `ILlmProvider`; deterministik `MockLlmProvider`; `ResilientLlmProvider` (timeout/retry/iptal/bütçe); `StructuredLlmClient` (JSON + şema doğrulama + sınırlı onarım); tipli hata modeli |
| AI-02 ICP prompt/şema/validator + analiz çıktı sözleşmesi | **Repoda yok** | Repo dışı yerel taslak var; API v1 kararına göre yeniden düzenlenip ayrı PR'da gelecek |
| AI-03 `ICandidateSource` + `MockCandidateSource` | **Repoda yok** | Repo dışı yerel taslak var; ayrı PR'da gelecek |
| INTEG-01 Backend–AI entegrasyonu | **Başlamadı (bloklu)** | `v1.md` `main`'de, ancak ilgili Backend servisleri (BACK-02/BACK-03: ICP/ResearchJob/Lead servisleri, Application sözleşmeleri) `main`'de yok |

Repo dışındaki eski yerel çalışmadan yalnızca kaynak/test/fixture dosyaları ve yalnızca AI-01 kapsamındakiler taşındı; `bin/` ve `obj/` taşınmadı. Taşınan kod Issue #3'teki Agent 1 nihai kararına (hata modeli, provenance, güvenli hata ayrıntısı) göre yeniden yazıldı; birebir kopya değildir.

## Değişen dosyalar

```text
LeadDiscovery.Infrastructure/
  LeadDiscovery.Infrastructure.csproj      (ORTAK DOSYA — yalnızca JsonSchema.Net 9.4.0 + EmbeddedResource deseni eklendi)
  AI/AiProvenance.cs, ILlmProvider.cs, LlmRequest.cs, LlmResponse.cs
  AI/LlmFailureKind.cs, LlmProviderException.cs, LlmInvalidResponseException.cs
  AI/LlmCostBudget.cs, LlmResilienceOptions.cs, ResilientLlmProvider.cs, StructuredLlmClient.cs
  AI/Mock/MockLlmProvider.cs
  AI/Prompts/PromptTemplate.cs
  AI/Validation/JsonSchemaValidator.cs, SchemaViolation.cs
LeadDiscovery.Tests/AI/
  TestSupport.cs, AiProvenanceTests.cs, LlmFailureModelTests.cs, MockLlmProviderTests.cs,
  ResilientLlmProviderTests.cs, LlmCostBudgetTests.cs, StructuredLlmClientTests.cs,
  JsonSchemaValidatorTests.cs, PromptTemplateTests.cs
docs/agents/ai-integration.md
```

`.sln`, `Program.cs`, DI kaydı, `Directory.Build.props` ve `Application/`/`Domain/` klasörlerine dokunulmadı.

## Teknik kararlar

1. **İzlenebilirlik zorunludur.** Her `LlmResponse`, `AiProvenance` taşır: `provider`, `model`, `promptVersion` (tam kimlik, ör. `icp.generate@1.0.0`), `isMock`, `analysedAt` (UTC). Yapıcı boş alanı ve UTC olmayan zaman damgasını reddeder. `ResilientLlmProvider`, sağlayıcının `IsMock` değeriyle çelişen veya istenen prompt sürümünü taşımayan yanıtı `InvalidResponse` olarak reddeder: gerçek yanıt mock, mock yanıt gerçek gibi sunulamaz.
2. **Tipli hata modeli.** `LlmFailureKind` (Timeout, RateLimited, Transient, InvalidRequest, Authentication, BudgetExceeded, InvalidResponse, ProviderError) → sabit `Code` (`llm_timeout` …), `IsRetryable`, `RetryAfter?`. `Message` her zaman tür başına sabittir; ham sağlayıcı metni yalnızca `InnerException`'dadır. Dekoratörden yalnızca `LlmProviderException` veya çağıranın iptali (`OperationCanceledException`) çıkar; bilinmeyen adaptör istisnası `ProviderError`/`Transient`/`Timeout` olarak sarılır.
3. **Geçersiz çıktı tipli ve sızdırmaz.** `LlmInvalidResponseException` ham içeriği taşımaz; `ValidationErrors` yalnızca `"/konum: kural"` biçimindedir (değer yok). Onarım isteği (modele giden) ihlal ayrıntısını içerir, istisna içermez. Onarım sayısı `0..3` ile sınırlıdır; aşırı büyük yanıt (>200 000 karakter) ayrıştırılmadan reddedilir. Şemanın ifade edemediği kurallar için isteğe bağlı `semanticValidator` bağlanabilir (AI-02 kullanacak).
4. **Loglama.** Yalnızca prompt kimliği/sürümü, sağlayıcı adı, hata kodu ve deneme sayısı loglanır. İstek/yanıt metni, değişkenler, anahtar ve istisna iletisi loglanmaz; `LlmRequest`/`LlmResponse` `ToString()` çıktısı prompt ve ham içeriği gizler. Testle doğrulanır.
5. **Dayanıklılık.** Deneme başına zaman aşımı (30 sn), en fazla 3 deneme, üstel geri çekilme (0,5→8 sn; `Retry-After` öncelikli); yalnızca Timeout/RateLimited/Transient yeniden denenir. `LlmCostBudget` iş bazında paylaşılır; sınır aşıldıktan sonraki çağrılar sağlayıcıya gitmeden reddedilir (maliyet çağrı sonunda yazıldığı için eşzamanlı çağrılar sınırı uçuştaki çağrı sayısı kadar aşabilir).
6. **Mock deterministiktir.** Aynı istek aynı içeriği üretir; zaman damgası `TimeProvider`'dan gelir. Kayıtlı işleyici yoksa ve senaryo kuyruğu boşsa sessizce örnek veri üretmez, `InvalidRequest` verir.
7. **Arayüzün yeri (açık koordinasyon noktası).** `docs/architecture/overview.md` sağlayıcı arayüzlerinin Application katmanında olacağını söyler; Application Agent 2'nindir ve şu an yalnızca `IUnitOfWork` içerir. `ILlmProvider` bu PR'da kendi klasörümde (`Infrastructure/AI`) durur ve SDK/EF'e bağlı değildir; INTEG-01'de Agent 2'nin Application sözleşmesiyle birleştirilecektir (ad alanı taşıma + adaptör). Bunun için başka ajanın dosyasına dokunulmadı.
8. **Adlandırma.** Arayüz adı mimari belgeyle uyumlu `ILlmProvider` yapıldı (eski yerel taslakta `ILLMProvider`).

## Paylaşılan API/DTO değişiklikleri

Yok. Bu PR hiçbir DTO, endpoint veya veritabanı şeması eklemez; `docs/api-contracts/v1.md` (main, #27) ile çelişen bir şey eklemez. Backend'in `ResearchJobError` (v1 §7.2) eşlemesi için iç hata türü sabit `Code`, `IsRetryable` ve `RetryAfter` (süre; v1'de `retryAfter` zaman damgasıdır, Backend saatle çevirir) taşır. Eşleme **önerisi** (karar ve kod INTEG-01'de Agent 2/1'indir):

| `LlmFailureKind` (`Code`) | v1 `ResearchJobError.code` | ResearchJob durumu | `retryable` |
|---|---|---|---|
| `Timeout` (`llm_timeout`) | `Timeout` | `Failed` | evet |
| `RateLimited` (`llm_rate_limited`) | `RateLimited` (+`retryAfter`) | `Failed` | evet |
| `Transient` (`llm_transient`) | `TransientProviderFailure` | `Failed` | evet |
| `InvalidResponse` (`llm_invalid_response`) | `InvalidProviderResponse` | `Failed` | hayır |
| `Authentication` (`llm_authentication`) | `PermissionDenied` | `Blocked` | hayır |
| `InvalidRequest`, `BudgetExceeded`, `ProviderError` | **v1'de karşılığı yok** | — | hayır |

Son satır açık bir sözleşme sorusudur: bu üç tür için ya v1'e ek kod(lar) önerilmeli (v1 §15: enum değeri eklemek gözden geçirilmiş sözleşme değişikliğidir) ya da Backend bilinçli bir geçici eşleme seçmelidir. Ben bir değer uydurmadım.

## Mock / gerçek kaynak durumu

| Bileşen | Durum |
|---|---|
| LLM | **Yalnızca mock** (`MockLlmProvider`, `isMock=true`). Gerçek sağlayıcı adaptörü yok: sağlayıcı kararı ve API anahtarı yok. |
| Aday kaynağı | Bu PR'da yok (AI-03). |
| Veri | Kişisel veri, gerçek müşteri verisi veya API anahtarı kullanılmadı. Test dizgeleri kurgusaldır. |

Gerçek LLM ile hiçbir deneme yapılmadı; gerçek gecikme, maliyet ve başarı oranı **ölçülmedi**. Birim fiyat/model varsayımı yapılmadı.

## Çalıştırılan testler ve sonuçları

Yerelde (Windows, .NET SDK 10.0.301):

- `dotnet restore LeadDiscovery.sln` — başarılı.
- `dotnet format LeadDiscovery.sln --verify-no-changes --no-restore` — başarılı.
- `dotnet build LeadDiscovery.sln -c Release --no-restore` — 0 uyarı / 0 hata.
- `dotnet test LeadDiscovery.sln -c Release --no-build` — **106/106 başarılı** (main tabanı 14 + AI-01 için 92 yeni test).
- `dotnet list LeadDiscovery.sln package --vulnerable --include-transitive` — bilinen güvenlik açığı bulunan paket yok.

GitHub Actions `Validate` (restore, format, build, test) PR #28'in ilk commitinde **başarılı** ([run 37738368963](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37738368963)); bu rapor güncellemesinin commitinde yeniden çalışır.

Yeni testlerin kapsamı: provenance zorunluluğu ve UTC, hata kodu/yeniden denenebilirlik tablosu, sabit ve sızdırmaz iletiler, mock determinizmi ve iptal, retry/backoff/`Retry-After`/zaman aşımı/iptal/bütçe, adaptör istisnasının sarılması, mock/gerçek işaret çelişkisinin reddi, log içeriği (prompt/değişken/anahtar yok), yapılandırılmış istemcinin çit ayıklaması, onarım ve onarım sınırı, anlamsal doğrulayıcı, aşırı büyük/obje olmayan yanıt, şema doğrulayıcının eşzamanlılığı ve aynı `$id` çakışmaması.

## Blokajlar ve sorumlu ajan

| blocked task | beklenen çıktı | sorumlu | en küçük geçici çözüm | bu sırada |
|---|---|---|---|---|
| INTEG-01 (#13) | BACK-02/BACK-03 servisleri ve Application sözleşmeleri `main`'de (v1.md hazır) | Agent 2 / Agent 1 | Başlanmadı; mock yalnızca Infrastructure içinde | AI-02, AI-03 |
| `ResearchJobError` eşlemesi | `InvalidRequest`/`BudgetExceeded`/`ProviderError` için v1 kodu veya geçici eşleme kararı | Agent 1 / Agent 2 | Eşleme önerisi bu raporda | — |
| Gerçek LLM adaptörü | Sağlayıcı kararı + API anahtarı (repoya yazılmadan) | Proje sahibi | `MockLlmProvider` | — |
| `ILlmProvider`'ın Application'a taşınması | Agent 2'nin Application sözleşme yapısı | Agent 2 / Agent 1 | Arayüz `Infrastructure/AI`'da | INTEG-01 |
| Gerçek kaynak adaptörleri | Resmî API erişimi + hukuki (UK GDPR/kaynak koşulları) onayı | Proje sahibi / Agent 1 | Yalnızca `mock` | — |

## Sıradaki bağımsız görev

1. AI-02 (`feat/ai-icp-schema`): ICP promptu + 11 diziyi içeren JSON şeması + doğrulayıcı + analiz çıktı sözleşmesi (9 kriter, `null` = kanıt yok, kanıt referans bütünlüğü).
2. AI-03 (`feat/ai-mock-source`): `ICandidateSource`, açıkça DEMO `MockCandidateSource`, tipli `SourceUnavailable`.
3. INTEG-01 yalnızca API v1 ve Backend servisleri `main`'e girdikten sonra.

## Diğer ajanlara bildirimler

- **Agent 2:** (a) `LeadDiscovery.Infrastructure.csproj`'a yalnızca `JsonSchema.Net 9.4.0` paketi ve `<EmbeddedResource Include="AI\Schemas\*.json;AI\Fixtures\*.json;Integrations\Fixtures\*.json" />` eklendi (AI-02/03 için de yetecek şekilde); çakışırsa iki satırı koruyun. (b) DI kaydı ve Application arayüzü INTEG-01'de sizinle birleştirilecek; bu PR DI'a dokunmaz. (c) Yukarıdaki hata kodu → ResearchJob eşlemesi bir öneridir.
- **Agent 1:** Bu PR Issue #6'nın kabul kriterlerini karşılar (SDK'dan bağımsız, `isMock` + model + prompt sürümü, tipli timeout/iptal/geçersiz çıktı, anahtar/prompt loglanmıyor, deterministik testler, rapor güncel). `Validate` yeşil olmadan birleştirilmemelidir. AI-02 ve AI-03 bu branch üzerine yığılacağı için AI-01 birleştikten sonra rebase edilecektir.
- **Agent 3:** Etkisi yok.

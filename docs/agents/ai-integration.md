# Agent Report

- Agent: Agent 4 — AI & Integration
- Tarih: 2026-10-08
- Issue: [#6 AI-01 — LLM arayüzü, mock provider ve hata modeli](https://github.com/Kerimackgzz/OTOLEAD/issues/6)
- Branch / PR: `feat/ai-provider-foundation` / [PR #28](https://github.com/Kerimackgzz/OTOLEAD/pull/28) (AI-01). AI-02 (`feat/ai-icp-schema`, PR #32) bu PR'ın üzerine yığılmıştır; AI-03 (`feat/ai-mock-source`) **henüz repoda değildir**.
- Son okunan main commit: `07fe1a5` (#33). `docs/api-contracts/v1.md` `main`'de ([#27](https://github.com/Kerimackgzz/OTOLEAD/pull/27)) ve okundu.

## Tamamlanan işler

| Görev | Durum | Not |
|---|---|---|
| AI-01 LLM arayüzü, mock provider, hata modeli | Bu PR | Sağlayıcıdan bağımsız `ILlmProvider` **Application'da**; deterministik `MockLlmProvider`; `ResilientLlmProvider` (timeout/retry/iptal/bütçe); `StructuredLlmClient` (JSON + şema doğrulama + sınırlı onarım); tipli, sızdırmaz hata modeli |
| AI-02 ICP prompt/şema/validator + analiz çıktı sözleşmesi | PR #32 (bu PR'a yığılı) | İnceleme düzeltmeleri bu PR birleşince AI-02'ye taşınacak |
| AI-03 `ICandidateSource` + `MockCandidateSource` | **Repoda yok** | Repo dışı yerel taslak var; AI-02'den sonra ayrı PR |
| INTEG-01 Backend–AI entegrasyonu | **Başlamadı (bloklu)** | `v1.md` `main`'de, ancak ilgili Backend servisleri (BACK-02/BACK-03: ICP/ResearchJob/Lead servisleri) `main`'de yok |

Repo dışındaki eski yerel çalışmadan yalnızca kaynak/test/fixture dosyaları, yalnızca ilgili PR kapsamındakiler taşınır; `bin/` ve `obj/` taşınmaz. Taşınan kod #3'teki Agent 1 nihai kararına göre yeniden yazıldı; birebir kopya değildir.

## Agent 1 incelemesine (PR #28, 2026-10-08) yanıt

| # | İstenen | Yapılan |
|---|---|---|
| 1 | Sağlayıcı arayüzü ve Application'ın çağıracağı taşınabilir tipler `Application/Abstractions/AI/**` altında olsun; Application → Infrastructure referansı olmasın | `ILlmProvider`, `LlmRequest`, `LlmResponse`, `AiProvenance`, `LlmFailureKind`, `LlmProviderException`, `LlmInvalidResponseException`, `LlmCostBudget` taşındı (`git mv`, geçmiş korunur). `StructuredLlmClient`, JSON Schema, mock, retry Infrastructure'da kaldı. Application'ın yeni bağımlılığı yoktur; `LayeringTests` ve mevcut `ProjectDependencyTests` bunu korur |
| 2 | Ham provider istisnası sınırı geçmesin; `Message` ve `ToString()` testli olsun | `LlmProviderException` artık iç istisna **kabul etmez** (kurucuda `Exception` parametresi yok); `InnerException` her zaman null. Dekoratör adaptör istisnasını yalnızca sınıflandırır; operasyon için istisnanın **tür adı** ve iç kod loglanır, ileti loglanmaz. Testler `Message`, `ToString()` ve `InnerException` için secret/provider metni arar |
| 3 | Mock hiçbir ham prompt/değişken geçmişi tutmasın; gözlem opt-in ve sınırlı olsun | `MockLlmProvider.Requests` varsayılan **boştur**. `CaptureRequests(maxItems)` yalnızca testlerde açılır; en fazla `maxItems` son istek tutulur (en eskisi atılır), kopya döner |
| 4 | `provenance.provider == ProviderName` doğrulanmalı; doğrulanmış `AiProvenance` sonradan geçersizleştirilemesin | Dekoratör sağlayıcı adını da karşılaştırır, uyuşmazlık `InvalidResponse`. `AiProvenance` özellikleri get-only; `with { Provider = "" }` derlenmez (yansıma testi) |
| 5 | `llm_*` kodları iç tanı kodu olarak kalsın; ResearchJob/ProblemDetails sözleşmesiymiş gibi sunulmasın | XML dokümanları ve bu rapor "iç tanı kodu, API sözleşmesi değildir; Backend açık eşleme yapar" der. Aşağıdaki eşleme yalnızca önerilir |

## Değişen dosyalar

```text
LeadDiscovery.Application/Abstractions/AI/        (Agent 1 onaylı dosya-sahipliği istisnası: yalnızca bu klasör)
  AiProvenance.cs, ILlmProvider.cs, LlmRequest.cs, LlmResponse.cs
  LlmFailureKind.cs, LlmProviderException.cs, LlmInvalidResponseException.cs, LlmCostBudget.cs
LeadDiscovery.Infrastructure/
  LeadDiscovery.Infrastructure.csproj      (ORTAK DOSYA — yalnızca JsonSchema.Net 9.4.0 + EmbeddedResource deseni eklendi)
  AI/LlmResilienceOptions.cs, ResilientLlmProvider.cs, StructuredLlmClient.cs
  AI/Mock/MockLlmProvider.cs
  AI/Prompts/PromptTemplate.cs
  AI/Validation/JsonSchemaValidator.cs, SchemaViolation.cs
LeadDiscovery.Tests/AI/
  TestSupport.cs, AiProvenanceTests.cs, LayeringTests.cs, LlmFailureModelTests.cs, MockLlmProviderTests.cs,
  ResilientLlmProviderTests.cs, LlmCostBudgetTests.cs, StructuredLlmClientTests.cs,
  JsonSchemaValidatorTests.cs, PromptTemplateTests.cs
docs/agents/ai-integration.md
```

`.sln`, `Program.cs`, DI kaydı, `Directory.Build.props`, `Domain/` ve `Application/Abstractions/AI` dışındaki Application dosyalarına dokunulmadı.

## Teknik kararlar

1. **İzlenebilirlik zorunlu ve değişmezdir.** Her `LlmResponse`, `AiProvenance` taşır: `provider`, `model`, `promptVersion` (tam kimlik, ör. `icp.generate@1.0.0`), `isMock`, `analysedAt` (UTC). Kurucu boş alanı ve UTC olmayan zaman damgasını reddeder; özellikler get-only olduğundan sonradan geçersizleştirilemez. `ResilientLlmProvider` yanıttaki `isMock`, `provider` adı ve `promptVersion`'ı sağlayıcının kimliği ve isteğiyle karşılaştırır; çelişen yanıt `InvalidResponse`'tur: gerçek yanıt mock, mock yanıt gerçek gibi veya başka bir sağlayıcı adıyla sunulamaz.
2. **Tipli, sızdırmaz hata modeli.** `LlmFailureKind` (Timeout, RateLimited, Transient, InvalidRequest, Authentication, BudgetExceeded, InvalidResponse, ProviderError) → sabit iç tanı `Code` (`llm_timeout` …), `IsRetryable`, `RetryAfter?`. `Message` her tür için sabittir, iç istisna yoktur. Dekoratörden yalnızca `LlmProviderException` veya çağıranın iptali (`OperationCanceledException`) çıkar; bilinmeyen adaptör istisnası `ProviderError`/`Transient`/`Timeout` olarak sınıflandırılır.
3. **Geçersiz çıktı tipli ve sızdırmaz.** `LlmInvalidResponseException` ham içeriği taşımaz; `ValidationErrors` yalnızca `"/konum: kural"` dizgeleridir. Onarım isteği (modele giden) ihlal ayrıntısını içerir, istisna içermez. Onarım sayısı `0..3` ile sınırlıdır; aşırı büyük yanıt (>200 000 karakter) ayrıştırılmadan reddedilir. Şemanın ifade edemediği kurallar için isteğe bağlı `semanticValidator` bağlanabilir (AI-02 kullanır).
4. **Loglama.** Yalnızca prompt kimliği/sürümü, sağlayıcı adı, iç kod, istisna **tür adı** ve deneme sayısı loglanır. İstek/yanıt metni, değişkenler, anahtar ve istisna iletisi loglanmaz; `LlmRequest`/`LlmResponse` `ToString()` çıktısı prompt ve ham içeriği gizler. Testle doğrulanır.
5. **Veri tutma.** Mock varsayılan olarak hiçbir prompt/değişken geçmişi tutmaz (yukarıdaki #3). `StructuredLlmClient` ve dekoratör istek geçmişi tutmaz.
6. **Dayanıklılık.** Deneme başına zaman aşımı (30 sn), en fazla 3 deneme, üstel geri çekilme (0,5→8 sn; `Retry-After` öncelikli); yalnızca Timeout/RateLimited/Transient yeniden denenir. `LlmCostBudget` iş bazında paylaşılır; sınır aşıldıktan sonraki çağrılar sağlayıcıya gitmeden reddedilir (maliyet çağrı sonunda yazıldığı için eşzamanlı çağrılar sınırı uçuştaki çağrı sayısı kadar aşabilir).
7. **Mock deterministiktir.** Aynı istek aynı içeriği üretir; zaman damgası `TimeProvider`'dan gelir. Kayıtlı işleyici yoksa ve senaryo kuyruğu boşsa sessizce örnek veri üretmez, `InvalidRequest` verir.
8. **Katman sınırı.** Bkz. yukarıdaki yanıt #1. Application sözleşmesi yalnızca BCL'e bağlıdır (JSON Schema, logging, EF yok).
9. **Adlandırma.** Arayüz adı mimari belgeyle uyumlu `ILlmProvider` (eski yerel taslakta `ILLMProvider`).

## Paylaşılan API/DTO değişiklikleri

Yok. Bu PR hiçbir DTO, endpoint veya veritabanı şeması eklemez; `docs/api-contracts/v1.md` (main, #27) ile çelişen bir şey eklemez. Hata türlerinin `Code` değerleri (`llm_*`) **iç tanı kodudur, API/ResearchJob sözleşmesi değildir**; v1 `ResearchJobError.code` değerlerini Backend açık bir eşlemeyle üretir. Eşleme **önerisi** (karar ve kod INTEG-01'de Agent 2/1'indir; `retryAfter` v1'de zaman damgasıdır, Backend saatle çevirir):

| `LlmFailureKind` (iç kod) | v1 `ResearchJobError.code` | ResearchJob durumu | `retryable` |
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

Gerçek LLM ile hiçbir deneme yapılmadı; gerçek gecikme, maliyet ve başarı oranı **ölçülmedi**. Birim fiyat/model varsayımı yapılmadı. Bu PR mock altyapısıdır; canlı LLM veya INTEG-01 değildir.

## Çalıştırılan testler ve sonuçları

Yerelde (Windows, .NET SDK 10.0.301), inceleme düzeltmelerinden sonra:

- `dotnet restore LeadDiscovery.sln` — başarılı.
- `dotnet format LeadDiscovery.sln --verify-no-changes --no-restore` — başarılı.
- `dotnet build LeadDiscovery.sln -c Release --no-restore` — 0 uyarı / 0 hata.
- `dotnet test LeadDiscovery.sln -c Release --no-build` — **281/281 başarılı** (güncel `main` tabanı 178 + AI-01 için 103 yeni test; ilk sürümde 106 idi). Güncel `origin/main` (`07fe1a5`) bu branch'e birleştirildi, çakışma yok.
- `dotnet list LeadDiscovery.sln package --vulnerable --include-transitive` — bilinen güvenlik açığı bulunan paket yok.

GitHub Actions `Validate`: ilk commit `2bc6c2f` için yeşildi ([run 37738368963](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37738368963)); düzeltme commitinde yeniden çalışır ve sonucu PR üzerinde izlenir.

Test kapsamı: provenance zorunluluğu, UTC ve değişmezlik; hata kodu/yeniden denenebilirlik tablosu; sabit iletiler ve iç istisna yokluğu; ham provider metninin `Message`/`ToString()`/`InnerException`'da bulunmaması; mock determinizmi, iptal ve varsayılan veri tutmama/sınırlı yakalama; retry/backoff/`Retry-After`/zaman aşımı/iptal/bütçe; mock/gerçek işaret, sağlayıcı adı ve prompt sürümü çelişkisinin reddi; log içeriği (prompt/değişken/anahtar/istisna iletisi yok, istisna tür adı var); katman sınırı (arayüz Application'da, uygulamalar Infrastructure'da, Application → Infrastructure referansı yok); yapılandırılmış istemcinin çit ayıklaması, onarım ve onarım sınırı, anlamsal doğrulayıcı, aşırı büyük/obje olmayan yanıt; şema doğrulayıcının eşzamanlılığı ve aynı `$id` çakışmaması.

## Blokajlar ve sorumlu ajan

| blocked task | beklenen çıktı | sorumlu | en küçük geçici çözüm | bu sırada |
|---|---|---|---|---|
| INTEG-01 (#13) | BACK-02/BACK-03 servisleri ve Application sözleşmeleri `main`'de (v1.md hazır) | Agent 2 / Agent 1 | Başlanmadı; mock yalnızca Infrastructure içinde | AI-02, AI-03 |
| `ResearchJobError` eşlemesi | `InvalidRequest`/`BudgetExceeded`/`ProviderError` için v1 kodu veya geçici eşleme kararı | Agent 1 / Agent 2 | Eşleme önerisi bu raporda | — |
| Gerçek LLM adaptörü | Sağlayıcı kararı + API anahtarı (repoya yazılmadan) | Proje sahibi | `MockLlmProvider` | — |
| Gerçek kaynak adaptörleri | Resmî API erişimi + hukuki (UK GDPR/kaynak koşulları) onayı | Proje sahibi / Agent 1 | Yalnızca `mock` | — |

## Sıradaki bağımsız görev

1. PR #28 birleşince AI-02'yi (PR #32) bu düzeltmelere uyarlayıp güncel `main`'e taşımak.
2. AI-03 (`feat/ai-mock-source`): `ICandidateSource`, açıkça DEMO `MockCandidateSource`, tipli `SourceUnavailable`.
3. INTEG-01 yalnızca Backend servisleri `main`'e girdikten sonra.

## Diğer ajanlara bildirimler

- **Agent 2:** (a) `LeadDiscovery.Infrastructure.csproj`'a yalnızca `JsonSchema.Net 9.4.0` paketi ve `<EmbeddedResource Include="AI\Schemas\*.json;AI\Fixtures\*.json;Integrations\Fixtures\*.json" />` eklendi (AI-02/03 için de yetecek şekilde); çakışırsa iki satırı koruyun. (b) `Application/Abstractions/AI/` altındaki sekiz dosya (Agent 1 onaylı istisna) yalnızca BCL'e bağlıdır; Application'ın use-case'leri `ILlmProvider`'ı buradan çağırır. (c) DI kaydı INTEG-01'de sizinle yapılacak; bu PR DI'a dokunmaz. (d) Hata kodu → ResearchJob eşlemesi bir öneridir.
- **Agent 1:** Beş inceleme maddesi yukarıda tek tek yanıtlandı. `Validate` yeşil olmadan birleştirilmemelidir. AI-02 (PR #32) bu branch üzerine yığılıdır; #28 birleşince `main`'e rebase edilecektir.
- **Agent 3:** Etkisi yok.

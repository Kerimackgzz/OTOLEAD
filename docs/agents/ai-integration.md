# Agent Report

- Agent: Agent 4 — AI & Integration
- Tarih: 2026-10-08
- Issue: [#11 AI-02 — ICP prompt v1, JSON şeması ve validator](https://github.com/Kerimackgzz/OTOLEAD/issues/11) (+ [#3 COORD-03](https://github.com/Kerimackgzz/OTOLEAD/issues/3) analiz/kanıt sözleşmesi); önceki iş: [#6 AI-01](https://github.com/Kerimackgzz/OTOLEAD/issues/6)
- Branch / PR: `feat/ai-icp-schema` / [PR #32](https://github.com/Kerimackgzz/OTOLEAD/pull/32) (AI-02), AI-01 PR'ı [#28](https://github.com/Kerimackgzz/OTOLEAD/pull/28) üzerine yığılmıştır (base: `feat/ai-provider-foundation`). AI-03 (`feat/ai-mock-source`) bunun üzerine ayrı PR olarak gelecektir; **henüz repoda değildir**.
- Son okunan main commit: `07fe1a5` (#33). `docs/api-contracts/v1.md` `main`'de ([#27](https://github.com/Kerimackgzz/OTOLEAD/pull/27)) ve okundu.

## Tamamlanan işler

| Görev | Durum | Not |
|---|---|---|
| AI-01 LLM arayüzü, mock provider, hata modeli | PR #28 (`Validate` yeşil; Agent 1 incelemesi düzeltildi, yeniden inceleme bekleniyor) | Sağlayıcıdan bağımsız `ILlmProvider` **Application'da**; deterministik `MockLlmProvider`; `ResilientLlmProvider`; `StructuredLlmClient`; tipli, sızdırmaz hata modeli |
| AI-02 ICP prompt v1 + 11 dizili JSON şeması + validator | **Bu PR** | `icp.generate@1.0.0`; v1 tam normalize profil; sunucuya ait alanlar reddedilir; deterministik temizleme + onarım; Application'ın çağıracağı ICP/analiz sözleşme tipleri Application'da |
| Analiz çıktı sözleşmesi (#3 nihai karar) | **Bu PR** | 9 kriter, `0..100\|null`, kanıt referans bütünlüğü, Backend'e ait alanların yokluğu. **Yalnızca sözleşme:** analizi yapan prompt/servis/`ILeadAnalyzer` yok |
| AI-03 `ICandidateSource` + `MockCandidateSource` | **Repoda yok** | Repo dışı yerel taslak var; sonraki PR'da (v1 `SourceType`/`publicSignals` kararlarına göre yeniden yazılacak) |
| Mecra önerisi (`IChannelRecommender`) | **Taşınmadı** | Sprint 1 kapsamında değil ve Issue'su yok; repo dışı taslak olduğu gibi kaldı, tamamlanmış sayılmaz |
| INTEG-01 Backend–AI entegrasyonu | **Başlamadı (bloklu)** | `v1.md` `main`'de, ancak ilgili Backend servisleri (BACK-02/BACK-03: ICP/ResearchJob/Lead servisleri, Application sözleşmeleri) `main`'de yok |

Repo dışındaki eski yerel çalışmadan yalnızca kaynak/test/fixture dosyaları, yalnızca ilgili PR kapsamındakiler taşınır; `bin/` ve `obj/` taşınmaz. Taşınan kod #3'teki Agent 1 nihai kararına ve merge edilmiş `v1.md`'ye göre yeniden yazıldı; birebir kopya değildir (örn. kaynak türleri `linkedin` yerine `LinkedIn`, kanıt kimlikleri tamsayı yerine string, `informationConfidence` ve `fieldRationales` kaldırıldı).

## Agent 1 incelemesine (PR #28, 2026-10-08) yanıt

Beş madde AI-01 branch'inde düzeltildi (`5adb918`, `Validate` yeşil) ve bu branch'e alındı:

| # | İstenen | Yapılan |
|---|---|---|
| 1 | Sağlayıcı arayüzü ve Application'ın çağıracağı tipler `Application/Abstractions/AI/**` altında olsun | `ILlmProvider`, `LlmRequest/Response`, `AiProvenance`, `LlmFailureKind`, `LlmProviderException`, `LlmInvalidResponseException`, `LlmCostBudget` taşındı; uygulamalar Infrastructure'da. Application'ın yeni bağımlılığı yok |
| 2 | Ham provider istisnası sınırı geçmesin | `LlmProviderException` iç istisna kabul etmez; `Message`/`ToString()`/`InnerException` testli; loga yalnızca istisna tür adı + iç kod |
| 3 | Mock ham prompt/değişken geçmişi tutmasın | `Requests` varsayılan boş; `CaptureRequests(maxItems)` opt-in ve sınırlı |
| 4 | `provenance.provider == ProviderName`; `AiProvenance` geçersizleştirilemesin | Dekoratör karşılaştırır (`InvalidResponse`); `AiProvenance` get-only |
| 5 | `llm_*` iç tanı kodu kalsın | XML ve rapor "API sözleşmesi değildir" der; eşleme yalnızca öneridir |

**Aynı ilke AI-02 sözleşmeleri için de uygulandı (onay istenir):** Application'ın çağıracağı ICP/analiz/kaynak-türü tipleri — `IIcpSuggestionService`, `IcpSuggestionRequest`, `IcpSuggestion`, `ProductBrief`, `IcpProposalOutput`, `MissingInput`, `SalesModel`, `IcpAdjustments`, `SourceType`, `AnalysisCriterion`, `AnalysisMetric`, `AnalysisNeedSignal`, `AnalysisEvidence`, `LeadAnalysisOutput`, `LeadAnalysisResult` — yine yalnızca onaylı `Application/Abstractions/AI/**` yolunun alt klasörlerine (`Icp/`, `Analysis/`, `Sources/`) konuldu. Agent 1'in istisnası AI-01 PR'ı için verilmişti; bu genişletmeyi onaylamazsa taşıma yalnızca ad alanı/klasör değişikliğidir.

## Değişen dosyalar

AI-01 (PR #28): `Application/Abstractions/AI/` altında sekiz dosya (yukarıdaki liste); `Infrastructure/AI/`: `LlmResilienceOptions`, `ResilientLlmProvider`, `StructuredLlmClient`, `Mock/MockLlmProvider`, `Prompts/PromptTemplate`, `Validation/JsonSchemaValidator|SchemaViolation`; testleri; `LeadDiscovery.Infrastructure.csproj` (ortak dosya: yalnızca `JsonSchema.Net 9.4.0` + `EmbeddedResource` deseni).

Bu PR (AI-02):

```text
LeadDiscovery.Application/Abstractions/AI/        (onaylı klasörün alt klasörleri, bkz. yukarıdaki not)
  Icp/IcpModels.cs, Icp/IcpSuggestionContracts.cs
  Analysis/AnalysisCriterion.cs, Analysis/LeadAnalysisContract.cs
  Sources/SourceType.cs                           (v1 SourceType enum'u; AI-03'ün temeli)
LeadDiscovery.Infrastructure/
  AI/EmbeddedResources.cs
  AI/StructuredLlmClient.cs                       (değişti: sayısal enum değerleri kabul edilmez)
  AI/Prompts/IcpPromptV1.cs
  AI/Icp/IcpProposalRules.cs, IcpSuggestionService.cs
  AI/Mock/MockIcpResponder.cs, MockLlmProviderExtensions.cs
  AI/Analysis/LeadAnalysisValidator.cs
  AI/Validation/HttpUrlRule.cs
  AI/Schemas/icp-proposal.v1.schema.json, lead-analysis.v1.schema.json
  AI/Fixtures/icp-proposal.{b2c,b2b}.sample.json, lead-analysis.{strong-signal,insufficient-data}.sample.json
LeadDiscovery.Tests/AI/
  TestSupport.cs (genişledi), IcpSchemaTests.cs, IcpPromptTests.cs, IcpSuggestionServiceTests.cs,
  LeadAnalysisContractTests.cs (+ HttpUrlRuleTests), LayeringTests.cs (genişledi)
docs/agents/ai-integration.md
```

Ortak dosyalara (`.sln`, `Program.cs`, DI, `Directory.Build.props`, `Domain/`, test `.csproj`) ve `Application/Abstractions/AI` dışındaki Application dosyalarına dokunulmadı.

## Teknik kararlar

AI-01 kararları (PR #28): zorunlu ve değişmez `AiProvenance` (provider, model, promptVersion `id@sürüm`, isMock, analysedAt UTC); dekoratör `isMock`, sağlayıcı adı ve prompt sürümü çelişkisini reddeder; sabit kodlu (iç tanı kodu, API sözleşmesi değil), sabit iletili, iç istisnasız `LlmFailureKind`/`LlmProviderException`; geçersiz çıktıda ham içerik taşımayan `LlmInvalidResponseException`; prompt/değişken/anahtar/istisna iletisi loglanmaz; mock varsayılan olarak istek geçmişi tutmaz; timeout/retry/iptal/bütçe; deterministik mock; arayüz ve taşınabilir tipler Application'da.

AI-02 kararları:

1. **v1 ile birebir hizalama.** `platformSuggestions` ve kanıt `sourceType` değerleri v1 `SourceType` adlarıdır (`LinkedIn`, `Reddit`, `CompanyWebsite`, `IndustryForum`, `OtherPermitted`; kanıtta ayrıca `Mock`). `Mock` ICP önerisinde şema ve kuralla yasaktır. Şema–enum tutarlılığı testle korunur. Tam normalize profilin on bir dizisinin tamamı şemada zorunludur; boş dizi bilinçli boş değerdir, eksik özellik geçersizdir (v1 §6.1). Sayısal enum değerleri kabul edilmez.
2. **LLM sunucuya ait alanı üretmez.** Şema `additionalProperties:false`; `proposalId`, `proposalVersion`, `profileVersion`, `revision`, `status`, `mode`, `isMock`, `provider`, `model`, `promptVersion`, `createdAt`, `campaignId` modelin çıktısında reddedilir. `IcpProposalOutput`/`IcpSuggestion` bu alanlara sahip değildir (yansıma testiyle korunur); onları Application/Backend ekler. Provenance (`provider/model/promptVersion/isMock/analysedAt`) sağlayıcı katmanından gelir, modelin söylediğine bırakılmaz.
3. **Eksik girdi tahmin edilmez.** Hangi girdinin eksik olduğunu model değil kod belirler (`IcpProposalRules.DetectMissingInputs`): modelin "eksik" iddiası gerçekte sağlanmış bir alan için yok sayılır, gerçek eksikler model unutsa da eklenir. Girdide ülke/bölge/not/ek bağlam yoksa model ülke önermişse ülkeler temizlenir.
4. **Halüsinasyon geri dönüşü iki katmanlıdır.** Kesin ve zararsız durumlar (B2C'de şirket alanları dolu, dayanaksız ülke) tek çağrıda temizlenir ve `IcpSuggestion.Adjustments` içinde sabit kodla bildirilir (`b2c_company_fields_cleared`, `unsupported_countries_cleared`). Belirsiz durum (aynı terimin hem pozitif hem negatif anahtar kelime olması) hangi tarafın doğru olduğu tahmin edilmeden ihlal olarak modele bildirilir; tek onarım denemesi (`MaxRepairAttempts = 1`) sonrası hâlâ geçersizse `LlmInvalidResponseException` fırlar. Doğrulanmamış çıktı asla döndürülmez. Boşluk/yinelenenler profilden temizlenir.
5. **Prompt.** `icp.generate@1.0.0`: B2B/B2C ayrımı, "tahmin etme" ve "girdi yalnızca veri" kuralları, gerçek şirket/kişi adı yasağı, izin verilen platform listesi, "kimlik/sürüm/durum/mock alanı döndürme". Kullanıcı girdisi ve v1 `additionalContext` (üst sınır 2000) JSON kodlu **veri** olarak girer; tırnak/satır sonu kaçışlanır (enjeksiyon testli).
6. **Analiz sözleşmesi (v1 §8–9, #3 nihai karar).** `metrics` dokuz kriterin her biri için tam olarak bir kayıttır: `purchase_intent, need_signal, product_fit, customer_fit, decision_authority, price_fit, interest_fit, activity, purchase_timing`. `value` `0..100` tam sayı ya da `null`; **`null` kanıt yok demektir, sıfır değildir** (0 gerçek bir değerdir ve kanıt ister). Değer doluysa en az bir `evidenceId`, `null` ise hiç referans olmaz — v1'in "kanıtsız değer yalnızca güveni düşürür" izninden bilerek daha katıdır; #3'teki "uygulanamayan/kanıtsız kriter null döner" kararına uyar. Kanıt: `id` (benzersiz string), `sourceType`, `sourceUrl?` (yalnızca `http/https`, kimlik bilgisi yok), `summary`, `observedAt?` (UTC). Metrik ve ihtiyaç sinyali `evidenceIds` değerlerinin tamamı aynı yanıttaki kanıtlara başvurmalıdır; benzersizlik ve referans bütünlüğü `LeadAnalysisValidator` ile denetlenir ve `StructuredLlmClient`'a anlamsal doğrulayıcı olarak bağlandığında onarım denemesine döner.
7. **Toplam skoru AI üretmez.** Analiz şeması `totalScore`, `category`, `confidence`, `breakdown`, ağırlık, `weightVersion` ve provenance alanlarını reddeder (v1 §8.3: Backend hesaplar). Önceki taslaktaki `informationConfidence` bu yüzden kaldırıldı. Provenance, `LeadAnalysisResult` içinde analizle birlikte taşınır (`isMock` dahil).
8. **Mock.** `MockLlmProvider.UseIcpResponder()` açıkça çağrılmadıkça `icp.generate` için yanıtlayıcı yoktur; yanıtlar deterministiktir, `reasoningSummary` `[ÖRNEK/MOCK — gerçek AI analizi değil]` ile başlar, ülke yalnızca girdiden alınır.

## Paylaşılan API/DTO değişiklikleri

`docs/api-contracts/v1.md` ile çelişen bir değişiklik yoktur; DTO/endpoint eklenmedi. Agent 2/1 için açık noktalar (karar onlarındır, ben değer uydurmadım):

1. **`missingInputs[]`**: AI çıktısında vardır ama v1 ICP proposal DTO'sunda karşılığı yok. Ya v1'e eklemeli (geriye uyumlu, §15) ya da Backend yok saymalı — kullanıcı "ürün bilgisi eksik" uyarısını ancak o zaman görebilir.
2. **`adjustments[]`** (`IcpSuggestion`): bilgilendiricidir, API'ye açılması gerekmez; loglanabilir.
3. **Lead listesi alanları** `analysisSummary`, `primarySignal`, `intentLevel` için kaynak v1'de tanımlı değil. Öneri: `analysisSummary` = AI `summary`, `primarySignal` = ilk `needSignals[].summary`, `intentLevel` = Backend'in `purchase_intent` değerinden türetmesi.
4. **Provenance değerleri**: Backend sağlayıcının döndürdüğü `provider/model/promptVersion` değerlerini olduğu gibi saklamalıdır (mock: `mock` / `mock-llm-1` / `icp.generate@1.0.0`). v1'deki `deterministic-mock` / `mock-icp-v1` / `icp-v1` değerleri örnektir.
5. **Eşleme**: `ProductBrief` v1 Product'tan, `IcpProposalOutput` v1 `NormalizedIcpProfile` + `reasoningSummary`'den eşlenir; `description` v1'de zorunludur, AI katmanı savunmacı olarak boş olabilir kabul eder.
6. **`ResearchJobError` eşlemesi:** `LlmFailureKind` iç kodları (`llm_*`) **API sözleşmesi değildir**; v1 kodlarına eşleme Backend'indir. Aşağıdaki tablo yalnızca **öneridir** (`retryAfter` v1'de zaman damgasıdır, Backend saatle çevirir).

| `LlmFailureKind` (iç kod) | v1 `ResearchJobError.code` | ResearchJob durumu | `retryable` |
|---|---|---|---|
| `Timeout` (`llm_timeout`) | `Timeout` | `Failed` | evet |
| `RateLimited` (`llm_rate_limited`) | `RateLimited` (+`retryAfter`) | `Failed` | evet |
| `Transient` (`llm_transient`) | `TransientProviderFailure` | `Failed` | evet |
| `InvalidResponse` (`llm_invalid_response`) | `InvalidProviderResponse` | `Failed` | hayır |
| `Authentication` (`llm_authentication`) | `PermissionDenied` | `Blocked` | hayır |
| `InvalidRequest`, `BudgetExceeded`, `ProviderError` | **v1'de karşılığı yok** | — | hayır |

Son satır açık sözleşme sorusudur (v1 §15: enum değeri eklemek gözden geçirilmiş sözleşme değişikliğidir); değer uydurmadım.

## Mock / gerçek kaynak durumu

| Bileşen | Durum |
|---|---|
| LLM | **Yalnızca mock** (`isMock=true`). Gerçek sağlayıcı adaptörü yok: sağlayıcı kararı ve API anahtarı yok. ICP promptu ve şemalar yalnızca mock ve birim testlerle sınanmıştır; gerçek bir modelin bu şemaya ne kadar uyduğu **ölçülmedi**. |
| ICP önerisi | Mock yanıtlayıcı + fixture (`[ÖRNEK/MOCK]` etiketli). |
| Aday analizi | Yalnızca çıktı sözleşmesi, şema, doğrulayıcı ve fixture. Analizi yapan prompt/servis **yok**. |
| Aday kaynağı | Bu PR'da yok (AI-03). |
| Veri | Kişisel veri, gerçek müşteri verisi veya API anahtarı kullanılmadı. Fixture'lardaki şirket/kişi adları kurgusaldır, bağlantılar `demo.invalid`'dir. |

Maliyet: sağlayıcı seçilmediği için birim fiyat/model varsayımı yapılmadı. Ölçülmemiş kaba büyüklük: ICP çağrısı sistem prompt'u + şema + girdi ≈ 1–1,5 bin girdi ve ≈ 0,7–1 bin çıktı token; onarım denemesi çağrıyı en fazla ikiye katlar. Gerçek sağlayıcı bağlanınca ölçülüp buraya yazılacaktır.

## Çalıştırılan testler ve sonuçları

Yerelde (Windows, .NET SDK 10.0.301), bu branch'te:

- `dotnet restore LeadDiscovery.sln` — başarılı.
- `dotnet format LeadDiscovery.sln --verify-no-changes --no-restore` — başarılı.
- `dotnet build LeadDiscovery.sln -c Release --no-restore` — 0 uyarı / 0 hata.
- `dotnet test LeadDiscovery.sln -c Release --no-build` — **427/427 başarılı**: güncel `main` tabanı 178 + AI-01 103 + AI-02 146 yeni test. Güncel `origin/main` (`07fe1a5`) AI-01 üzerinden bu branch'e alındı.
- `dotnet list LeadDiscovery.sln package --vulnerable --include-transitive` — bilinen güvenlik açığı bulunan paket yok.

GitHub Actions `Validate`: PR #32 `5149bf2` için yeşildi; güncel `main` ile hizalı son commit için PR üzerinde izlenir. PR #28: `5adb918` için yeşil, son commit izleniyor.

AI-02 test kapsamı: ICP şeması (fixture'lar, on üç zorunlu özelliğin her birinin eksikliği, geçersiz değerler, v1 sunucu alanlarının reddi, sınır aşımı, şema–`SourceType` tutarlılığı, enum adlandırması, sayısal enum reddi); prompt (sürüm kimliği, enjeksiyon kaçışı, `additionalContext`, kurallar); servis (B2B/B2C mock, eksik girdi, dil, modelin yanlış "eksik" iddiası, B2C temizliği, dayanaksız ülke, normalizasyon, anahtar kelime çatışması → onarım ve kalıcı hata, geçersiz JSON onarımı, onarım sınırı, sunucu alanı reddi, bütçe, iptal, tipli sağlayıcı hatası); analiz sözleşmesi (iki fixture, v1 kriter kümesi, null≠0, Backend alanlarının reddi, değer aralığı, kanıtsız değer, kanıtlı null, 9 metrik sınırı, bilinmeyen kriter/kaynak türü, `http/https` dışı bağlantı, kanıt kimliği, referans bütünlüğü, yinelenen kimlik/kriter, kimlik bilgili URL, UTC zaman, provenance, istemci + doğrulayıcı onarım döngüsü).

## Blokajlar ve sorumlu ajan

| blocked task | beklenen çıktı | sorumlu | en küçük geçici çözüm | bu sırada |
|---|---|---|---|---|
| INTEG-01 (#13) | BACK-02/BACK-03 servisleri ve Application sözleşmeleri `main`'de (v1.md hazır) | Agent 2 / Agent 1 | Başlanmadı; mock yalnızca Infrastructure içinde | AI-03 |
| `Application/Abstractions/AI/**` alt klasörleri için onay | Agent 1'in AI-01 istisnasının ICP/analiz/kaynak-türü sözleşmelerine (ve AI-03'te `ICandidateSource`'a) genişletilmesi | Agent 1 | Tipler yalnızca onaylı yolun alt klasörlerinde; geri taşıma ad alanı değişikliğidir | AI-03 |
| `ResearchJobError` ve `missingInputs` kararları | Yukarıdaki "açık noktalar" | Agent 1 / Agent 2 | Öneriler bu raporda | — |
| Gerçek LLM adaptörü | Sağlayıcı kararı + API anahtarı (repoya yazılmadan) | Proje sahibi | `MockLlmProvider` | — |
| Gerçek kaynak adaptörleri | Resmî API erişimi + hukuki (UK GDPR/kaynak koşulları) onayı | Proje sahibi / Agent 1 | Yalnızca `mock` | — |

## Sıradaki bağımsız görev

1. AI-03 (`feat/ai-mock-source`): `ICandidateSource`, açıkça DEMO `MockCandidateSource`, tipli `SourceUnavailable`, imleç/iptal testleri; v1 `SourceType` ve `Candidate` alanlarıyla.
2. Analizi yapan `lead.analyze` promptu + servis + mock yanıtlayıcı (bu PR'daki sözleşmeyi kullanır); INTEG-01'den bağımsız ve Issue açılmasını gerektirir.
3. INTEG-01 yalnızca Backend servisleri `main`'e girdikten sonra.

## Diğer ajanlara bildirimler

- **Agent 2:** (a) "Paylaşılan API/DTO" bölümündeki altı açık nokta. (b) `MockLlmProvider.UseIcpResponder()` ve `IcpSuggestionService` INTEG-01'de DI'a kaydedilecek (`ILlmProvider` = `ResilientLlmProvider(MockLlmProvider)`); bu PR DI'a dokunmaz. (c) Test `.csproj`'una dokunulmadı. (d) `Application/Abstractions/AI/{Icp,Analysis,Sources}` içindeki tipler AI portunun DTO'larıdır; kendi use-case DTO'larınızla INTEG-01'de eşlenir (alan adları v1 ile aynı).
- **Agent 1:** Bu PR #11'in kabul kriterlerini karşılar: B2B/B2C ve eksik bilgi davranışı tanımlı; pozitif/negatif kriterler ve platform önerileri şemalı; geçersiz JSON, eksik alan ve halüsinasyon geri dönüşü testli; promptVersion ve mock provenance korunur; DTO değişikliği yapılmadı (açık noktalar yukarıda). #28 incelemesindeki beş madde bu branch'e de alındı; **Application alt klasörleri için onayınız gerekir** (yukarıdaki not). `Validate` yeşil olmadan birleştirilmemelidir; PR #28 birleşmeden bu PR birleştirilmemelidir (yığılı).
- **Agent 3:** `SourceType` değerleri v1 ile aynıdır; mock ICP/analiz çıktıları `[ÖRNEK/MOCK]` etiketlidir ve `isMock=true` taşır. Örnek çıktılar: `Infrastructure/AI/Fixtures/`.

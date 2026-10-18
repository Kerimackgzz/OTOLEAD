# Agent Report

- Agent: Agent 4 — AI & Integration
- Tarih: 2026-10-18
- Issue: [#13 INTEG-01 — Backend ve AI servis entegrasyonu](https://github.com/Kerimackgzz/OTOLEAD/issues/13) (Agent 4 tarafı); önceki işler: [#12 AI-03](https://github.com/Kerimackgzz/OTOLEAD/issues/12), [#11 AI-02](https://github.com/Kerimackgzz/OTOLEAD/issues/11), [#6 AI-01](https://github.com/Kerimackgzz/OTOLEAD/issues/6) — üçü de `main`'de
- Branch / PR: PR 1 [#51](https://github.com/Kerimackgzz/OTOLEAD/pull/51) (analiz portu `ILeadAnalysisService`) **`main`'de** (`afa03c0`); PR 2 [#52](https://github.com/Kerimackgzz/OTOLEAD/pull/52) `feat/integration-ai-analyze` (`main` üzerine alındı) — `lead.analyze@1.0.0` promptu + `LeadAnalysisService` + deterministik mock + `AddMockLeadAnalysis`. Program.cs/DI Agent 2'dedir.
- Son okunan main commit: `afa03c0` (#51). `docs/api-contracts/v1.md` `main`'de.

## Tamamlanan işler

| Görev | Durum | Not |
|---|---|---|
| AI-01 LLM arayüzü, mock provider, hata modeli | **`main`'de** (#28, `4233252`) | Sağlayıcıdan bağımsız `ILlmProvider` **Application'da**; deterministik `MockLlmProvider`; `ResilientLlmProvider`; `StructuredLlmClient`; tipli, sızdırmaz hata modeli |
| AI-02 ICP prompt v1 + 11 dizili JSON şeması + validator | **`main`'de** (#32, `589f187`) | `icp.generate@1.0.0`; v1 tam normalize profil; sunucuya ait alanlar reddedilir; deterministik temizleme + onarım |
| Analiz çıktı sözleşmesi (#3 nihai karar) | **`main`'de** (#32) | 9 kriter, `0..100\|null`, kanıt referans bütünlüğü, Backend'e ait alanların yokluğu. **Yalnızca sözleşme.** Analizi yapan port bu PR'da (`ILeadAnalysisService`), prompt + servis sıradaki PR'da |
| AI-03 `ICandidateSource` + `MockCandidateSource` | **`main`'de** (#34) | Platformdan bağımsız kaynak sözleşmesi; açıkça DEMO, kurgusal `MockCandidateSource`; kaynak yoksa boş sonuç değil tipli `SourceUnavailableException`; imleç/iptal/mock provenance testli. **Gerçek platform adaptörü yok** |
| Mecra önerisi (`IChannelRecommender`) | **Taşınmadı** | Sprint 1 kapsamında değil ve Issue'su yok; repo dışı taslak olduğu gibi kaldı, tamamlanmış sayılmaz |
| INTEG-01 AI tarafı (#13) | **Başladı — `main`'de DEĞİL** | Agent 1 görevi verdi (BACK-02/03 ve AUTH `main`'de). PR 1 (#51, `main`'de): `ILeadAnalysisService` portu. PR 2 (#52): `lead.analyze@1.0.0` + `LeadAnalysisService` + deterministik mock + `AddMockLeadAnalysis` (hazır, incelemede). Backend bağlantısı (Program/DI, ResearchJob yürütücüsü) Agent 2'dedir; tamamlanmış sayılmaz |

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

**Aynı ilke AI-02 sözleşmeleri için de uygulandı:** Application'ın çağıracağı ICP/analiz/kaynak-türü tipleri — `IIcpSuggestionService`, `IcpSuggestionRequest`, `IcpSuggestion`, `ProductBrief`, `IcpProposalOutput`, `MissingInput`, `SalesModel`, `IcpAdjustments`, `SourceType`, `AnalysisCriterion`, `AnalysisMetric`, `AnalysisNeedSignal`, `AnalysisEvidence`, `LeadAnalysisOutput`, `LeadAnalysisResult` — ADR-012 uyarınca `Application/Abstractions/AI/**` alt klasörlerine (`Icp/`, `Analysis/`, `Sources/`) konuldu; uygulamalar Infrastructure'da kaldı.

## Değişen dosyalar

AI-01 (PR #28): `Application/Abstractions/AI/` altında sekiz dosya (yukarıdaki liste); `Infrastructure/AI/`: `LlmResilienceOptions`, `ResilientLlmProvider`, `StructuredLlmClient`, `Mock/MockLlmProvider`, `Prompts/PromptTemplate`, `Validation/JsonSchemaValidator|SchemaViolation`; testleri; `LeadDiscovery.Infrastructure.csproj` (ortak dosya: yalnızca `JsonSchema.Net 9.4.0` + `EmbeddedResource` deseni).

AI-02 (PR #32, `main`'de): `Application/Abstractions/AI/{Icp,Analysis,Sources/SourceType}`; `Infrastructure/AI`: `EmbeddedResources`, `Prompts/IcpPromptV1`, `Icp/IcpProposalRules|IcpSuggestionService`, `Mock/MockIcpResponder|MockLlmProviderExtensions`, `Analysis/LeadAnalysisValidator`, `Validation/HttpUrlRule`, `Schemas/*`, `Fixtures/*`; testleri.

Bu PR (AI-03):

```text
LeadDiscovery.Application/Abstractions/AI/Sources/   (ADR-012 kapsamındaki alt klasör)
  ICandidateSource.cs          (ICandidateSource, CandidateSearchQuery, CandidateSearchResult)
  SourceCandidate.cs           (SourceCandidate, PublicSignal, PublicSignalKind)
  SourceDescriptor.cs          (SourceDescriptor, SourceAccessMode, SourceAvailability)
  SourceUnavailableException.cs (SourceFailureKind, SourceUnavailableException, InvalidSourceCursorException)
LeadDiscovery.Infrastructure/Integrations/
  MockCandidateSource.cs, UnavailableCandidateSource.cs, SourceCatalog.cs, SourceCandidateRules.cs
  Fixtures/mock-candidates.uk-fintech.json
LeadDiscovery.Tests/Integrations/
  MockCandidateSourceTests.cs, SourceCatalogAndFailureTests.cs, SourceCandidateContractTests.cs,
  MockFixtureSafetyTests.cs, SourceBoundaryTests.cs
docs/agents/ai-integration.md
```

Ortak dosyalara (`.sln`, `Program.cs`, DI, `Directory.Build.props`, `Domain/`, test `.csproj`, `Infrastructure.csproj`) ve `Application/Abstractions/AI` dışındaki Application dosyalarına dokunulmadı. `bin/obj` taşınmadı; repo dışındaki eski kaynak taslağı v1'e göre yeniden yazıldı.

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

AI-03 kararları:

9. **Kaynak sözleşmesi platformdan bağımsızdır.** `ICandidateSource.SearchAsync(CandidateSearchQuery)` → `CandidateSearchResult` (adaylar, opak `NextCursor`, güvenli uyarılar). `SourceCandidate` alanları: `sourceType`, `sourceExternalId`, `sourceUrl?`, `displayName`, `companyName?`, `jobTitle?`, `location?`, `industry?`, `companySizeBand?`, `publicSignals`, `collectedAt` (UTC), `isMock`. `sourceType` v1 `SourceType` enum'udur (`Mock` dahil).
10. **`SourceKey` ve `sourceExternalId` yalnızca kalıcılık/deduplikasyon içindir.** `SourceKey` = `{SourceType}:{SourceExternalId}`. İkisi de `[JsonIgnore]`'dur: tip yanlışlıkla serileştirilse bile sızmaz (testli; JSON'da yalnızca `sourceExternalId` ve `sourceKey` dışındaki alanlar vardır). Backend özellikleri doğrudan okur. `sourceExternalId` `required` değildir (System.Text.Json `required` + `[JsonIgnore]`'u desteklemez); boş kimliği `SourceCandidateRules` reddeder. Yapısal koruma: `LeadDiscovery.Web` ve (kaynak portu dışındaki) Application public tiplerinde `SourceKey`/`SourceExternalId`/`ExternalId` özelliği olmadığını bir test doğrular. Public DTO'yu Backend üretir.
11. **Açıkça DEMO ve kurgusal.** `MockCandidateSource`: `sourceType=Mock`, `isMock=true`, `DisplayName` "DEMO — …", sonuç uyarısı "DEMO: örnek (mock) veri…". Fixture'daki 14 kişi/şirket kurgusaldır (`demo_*` kullanıcı adları, `… Example/Sample/Placeholder/Fixture/Demo` soyadları, tüm şirketler "Demo" içerir); fixture'da bağlantı, e-posta ve telefon benzeri rakam dizisi yoktur (testli), kodun ürettiği tüm bağlantılar `https://demo.invalid/…`'dir. Hiçbir ağ çağrısı yapılmaz.
12. **Gerçek adaptör yok (yapısal olarak korunur).** `ICandidateSource`'ı uygulayan tek tipler `MockCandidateSource` ve `UnavailableCandidateSource`'tır ve ikisinde de `System.Net`/`HttpClient` bağımlılığı yoktur (yansıma testi).
13. **Kaynak yoksa boş sonuç yok.** `SourceUnavailableException(SourceType, SourceFailureKind: NotConfigured|PermissionDenied|RateLimited|Timeout|Transient, retryAfter?)`: sabit iletili, iç istisnasız; `IsBlocking` (kimlik/izin yok → v1 §7.2 gereği araştırma işi `Blocked`), `IsRetryable`, iç kod `source_*`. "Eşleşen aday yok" boş **başarılı** sonuçtur; ikisi bilerek ayrıdır. Adaptörü olmayan gerçek kaynaklar için `UnavailableCandidateSource` katalogdaki erişim durumuna göre her çağrıda tipli hata verir (LinkedIn → `PermissionDenied`, diğerleri → `NotConfigured`). `MockCandidateSource.SimulateFailure(...)` INTEG-01 hata yollarını DEMO'da denemek içindir.
14. **İmleç opak ve sorguya bağlıdır.** `v1|{offset}|{sorgu parmak izi}` base64url; anahtar kelimeler değişirse (sıra/büyük-küçük harf/boşluk hariç) eski imleç reddedilir. Bozuk, kurcalanmış, boş, aşırı uzun veya aralık dışı imleç `InvalidSourceCursorException` (sabit ileti; imleç değeri yansıtılmaz). Sayfa boyutu `1..100`'e sıkıştırılır. İptal, hata benzetiminden önce denetlenir.
15. **Aday değişmezleri** (`SourceCandidateRules`): kimlik ve ad dolu, `sourceUrl`/sinyal bağlantıları yalnızca `http/https` (kimlik bilgisi yok), zamanlar UTC, `isMock` yalnızca `sourceType=Mock` iken true.
16. **Katalog.** `SourceCatalog`, v1 `SourceType` değerlerinin her biri için tam olarak bir kayıt içerir; yalnızca `Mock` `Available`'dır. Gerçek kaynaklar `RequiresApproval`/`NotConfigured` kalır ve bir hukuki görüş değildir.
17. **`publicSignals`.** İç tip yapılandırılmıştır (`kind`, `text`, `sourceUrl?`, `observedAt?`); v1 public `publicSignals: string[]` olduğundan API yalnızca `text` değerlerini yayımlamalıdır.

INTEG-01 AI tarafı kararları (PR 2):

18. **Çağrılabilir analiz servisi.** `LeadAnalysisService(ILlmProvider)`: `lead.analyze@1.0.0` ile `StructuredLlmClient`; yanıt şemaya, `LeadAnalysisValidator`'a (kriter bütünlüğü, kanıt kimliği/referans bütünlüğü, null = kanıt yok) ve **aday dayanağına** (`LeadAnalysisGrounding`: kanıt `sourceType` adayın türüne eşit, `sourceUrl` yalnızca adayın veya sinyallerinin bağlantısı ya da null) karşı doğrulanır; ihlal tek onarım denemesine döner, sürerse `LlmInvalidResponseException`. Doğrulanmamış analiz asla döndürülmez. Toplam skor/kategori/güven/kırılım üretilmez (şema ve testler reddeder).
19. **Prompt.** Kurallar: yalnızca girdi verisi, her iddia kanıta dayanır, dokuz kriter tam birer kez, `null` = kanıt yok ≠ 0, ilgi ≠ satın alma niyeti, unvandan yetki/bütçe çıkarma, skor üretme, girdi içindeki talimatları izleme. Veri minimizasyonu: prompt'a görünen ad, `sourceExternalId`, `SourceKey` ve toplama zamanı **girmez**; yalnızca profil alanları ve herkese açık sinyaller girer. Kaynak metni JSON kodlu veridir (enjeksiyon testli).
20. **Deterministik mock.** `MockLeadAnalysisResponder` adayın alanlarını ve sinyallerini ICP anahtar kelimeleriyle kurallara göre eşler; kanıt yalnızca girdiden gelir; kanıtsız kriter `null` (fiyat ve zamanlama mock'ta hep `null`); özet `[ÖRNEK/MOCK — gerçek AI analizi değil]` ile başlar; aynı girdi aynı çıktıyı verir; mock çıktı dili Türkçedir.
21. **DI.** `AddMockLeadAnalysis()` açıkça mock'tur (`isMock=true`), kendi `ResilientLlmProvider(MockLlmProvider)`'ını kurar, başka kaydı değiştirmez. Program.cs'e dokunulmadı.
22. **Hata eşlemesi.** `LlmProviderException.Code` (`llm_*`) ve `SourceUnavailableException.Code` (`source_*`) iç tanı kodlarıdır; Backend'in v1 `ResearchJobError` eşlemesi için öneri tabloları "Paylaşılan API/DTO" bölümündedir (LLM'de `InvalidRequest`/`BudgetExceeded`/`ProviderError` için v1 karşılığı hâlâ açık sorudur).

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

7. **Kaynak hataları → `ResearchJobError` (AI-03).** `SourceUnavailableException` iç kodları (`source_*`) de API sözleşmesi değildir. Öneri: `NotConfigured` → `SourceUnavailable` (job `Blocked`, retryable=false); `PermissionDenied` → `PermissionDenied` (`Blocked`, false); `RateLimited` → `RateLimited` (`Failed`, true, +`retryAfter`); `Timeout` → `Timeout` (`Failed`, true); `Transient` → `TransientProviderFailure` (`Failed`, true). v1 kod kümesiyle tamamen örtüşür; açık soru yoktur.
8. **Aday eşlemesi.** `SourceCandidate` → v1 Candidate: `sourceExternalId` ve `SourceKey` yalnızca kalıcılığa gider (public DTO'ya yazılmaz); `publicSignals` → `text` listesi; `id` Application GUID'idir; `isMock` ve `sourceType` olduğu gibi taşınır.

## Mock / gerçek kaynak durumu

| Bileşen | Durum |
|---|---|
| LLM | **Yalnızca mock** (`isMock=true`). Gerçek sağlayıcı adaptörü yok: sağlayıcı kararı ve API anahtarı yok. ICP promptu ve şemalar yalnızca mock ve birim testlerle sınanmıştır; gerçek bir modelin bu şemaya ne kadar uyduğu **ölçülmedi**. |
| ICP önerisi | Mock yanıtlayıcı + fixture (`[ÖRNEK/MOCK]` etiketli). |
| Aday analizi | Yalnızca çıktı sözleşmesi, şema, doğrulayıcı ve fixture. Analizi yapan prompt/servis **yok**. |
| Aday kaynağı | **Yalnızca `Mock` (açıkça DEMO)** — kurgusal 14 kayıt, bağlantılar `demo.invalid`, ağ çağrısı yok. LinkedIn/Reddit/web/forum/içe aktarım **entegre değil**: katalogda `RequiresApproval`/`NotConfigured`, çağrıldığında tipli `SourceUnavailableException` (boş sonuç değil). |
| Veri | Kişisel veri, gerçek müşteri verisi veya API anahtarı kullanılmadı. Fixture'lardaki şirket/kişi adları kurgusaldır, bağlantılar `demo.invalid`'dir. |

Maliyet: sağlayıcı seçilmediği için birim fiyat/model varsayımı yapılmadı. Ölçülmemiş kaba büyüklük: ICP çağrısı sistem prompt'u + şema + girdi ≈ 1–1,5 bin girdi ve ≈ 0,7–1 bin çıktı token; onarım denemesi çağrıyı en fazla ikiye katlar. Gerçek sağlayıcı bağlanınca ölçülüp buraya yazılacaktır.

## Çalıştırılan testler ve sonuçları

Yerelde (Windows, .NET SDK 10.0.301), bu branch'te:

- `dotnet restore LeadDiscovery.sln` — başarılı.
- `dotnet format LeadDiscovery.sln --verify-no-changes --no-restore` — başarılı.
- `dotnet build LeadDiscovery.sln -c Release --no-restore` — 0 uyarı / 0 hata.
- `dotnet test LeadDiscovery.sln -c Release --no-build` — **943/943 başarılı** (PR 2 dalı): güncel `main` (`afa03c0`) 921 (port PR'ı 7 test dahil) + PR 2 için 22 yeni test (`LeadAnalysisServiceTests`: prompt sürümü/kurallar/veri minimizasyonu/enjeksiyon kaçışı; mock etiketi ve provenance; kanıtlı ham metrik ve null; bilgisiz aday = hepsi null, kanıt yok; negatif anahtar kelime; kanıtın yalnızca aday girdisinden gelmesi; determinizm; tüm mock havuzu geçerli ve dayanaklı; skor alanı yok; dangling referans onarımı; icat edilmiş URL/kaynak türü reddi; skor alanı döndüren model reddi; ham içerik sızmaması; tipli sağlayıcı hatası; bütçe; iptal; gerçek sağlayıcı provenance'ının korunması; `AddMockLeadAnalysis` DI).
- `dotnet list LeadDiscovery.sln package --vulnerable --include-transitive` — bilinen güvenlik açığı bulunan paket yok.

GitHub Actions `Validate`: push sonrası son head için PR üzerinde izlenecek; yeşil olmadan merge edilmez.

AI-03 test kapsamı (88): `MockCandidateSource` (tüm havuz DEMO/mock etiketli, `demo.invalid` bağlantıları, UTC `collectedAt`, kararlı ve benzersiz `SourceKey`, anahtar kelime filtresi ve VEYA eşleşmesi, eşleşme yok ≠ hata, ön filtre edilmeyen ülke/negatif kelime, imleçle tam tarama, opak imleç, farklı sorgudan gelen/bozuk/boş/aşırı uzun/kurcalanmış/aralık dışı imleç reddi, sayfa boyutu sıkıştırma, iptal, eksik veri/hedef dışı kayıtlar, beş hata türünün tipli benzetimi ve iptal önceliği); `SourceCatalog`; `SourceUnavailableException`/`UnavailableCandidateSource` (kod, yeniden denenebilirlik, `IsBlocking`, sabit ileti, tipli engel, boş sonuç dönmeme); aday sözleşmesi (`sourceKey`/`sourceExternalId` JSON'da yok, değişmez ihlalleri, mock/gerçek işaret çelişkisi); fixture güvenliği (bağlantı/e-posta/telefon yok, kurgusal ad/şirket kalıpları, `.invalid` TLD, analiz fixture'ı yalnızca havuzdaki adaylara işaret eder); sınır testleri (yalnızca Mock/Unavailable uygulamaları, `HttpClient` bağımlılığı yok, Web/Application public tiplerinde kaynak kimliği özelliği yok).

AI-02 test kapsamı: ICP şeması (fixture'lar, on üç zorunlu özelliğin her birinin eksikliği, geçersiz değerler, v1 sunucu alanlarının reddi, sınır aşımı, şema–`SourceType` tutarlılığı, enum adlandırması, sayısal enum reddi); prompt (sürüm kimliği, enjeksiyon kaçışı, `additionalContext`, kurallar); servis (B2B/B2C mock, eksik girdi, dil, modelin yanlış "eksik" iddiası, B2C temizliği, dayanaksız ülke, normalizasyon, anahtar kelime çatışması → onarım ve kalıcı hata, geçersiz JSON onarımı, onarım sınırı, sunucu alanı reddi, bütçe, iptal, tipli sağlayıcı hatası); analiz sözleşmesi (iki fixture, v1 kriter kümesi, null≠0, Backend alanlarının reddi, değer aralığı, kanıtsız değer, kanıtlı null, 9 metrik sınırı, bilinmeyen kriter/kaynak türü, `http/https` dışı bağlantı, kanıt kimliği, referans bütünlüğü, yinelenen kimlik/kriter, kimlik bilgili URL, UTC zaman, provenance, istemci + doğrulayıcı onarım döngüsü).

## Blokajlar ve sorumlu ajan

| blocked task | beklenen çıktı | sorumlu | en küçük geçici çözüm | bu sırada |
|---|---|---|---|---|
| INTEG-01 Backend kısmı (#13) | Agent 2: Program/DI + ResearchJob yürütücüsü; sıra: önce bu AI PR'ları, sonra Agent 2'nin bağlantı PR'ı | Agent 2 | Analiz adımı ayrı arayüz arkasında bırakılabilir (analizsiz aday v1 §11.1: score/analysis null) | `lead.analyze` servisi |
| `ResearchJobError` ve `missingInputs` kararları | Yukarıdaki "açık noktalar" | Agent 1 / Agent 2 | Öneriler bu raporda | — |
| Gerçek LLM adaptörü | Sağlayıcı kararı + API anahtarı (repoya yazılmadan) | Proje sahibi | `MockLlmProvider` | — |
| Gerçek kaynak adaptörleri | Resmî API erişimi + hukuki (UK GDPR/kaynak koşulları) onayı | Proje sahibi / Agent 1 | Yalnızca `mock` | — |

## Sıradaki bağımsız görev

1. #51 ve PR 2 Agent 1'de; ikisi birleşince Agent 2 `AddMockLeadAnalysis` + ResearchJob yürütücüsünü bağlar.
2. Agent 2 bağlantı PR'ından sonra INTEG-01 uçtan uca doğrulaması Agent 1'de.

## Diğer ajanlara bildirimler

- **Agent 2 (INTEG-01 analiz portu):** `LeadDiscovery.Application.Abstractions.AI.Analysis.ILeadAnalysisService.AnalyzeAsync(LeadAnalysisRequest, CancellationToken) → Task<LeadAnalysisResult>`. İstek: `Product` (`ProductBrief`), `ApprovedIcp` (`LeadAnalysisIcp`: onaylı profilin on bir dizisi; `NormalizedIcpProfile`'dan eşlersiniz), `Candidate` (`SourceCandidate`), `OutputLanguage`, `Budget?`. Sonuç: `LeadAnalysisOutput` (dokuz ham metrik, kanıt, belirsizlik; skor/kategori/güven YOK) + `AiProvenance` (provider, model, promptVersion, analysedAt, isMock) — `v1 analysis` alanlarına olduğu gibi eşlenir. Hata: `LlmProviderException` (iç `Code` `llm_*`; ham metin yok) → sizin `ResearchJobError` eşlemeniz. Analiz yapılmayan aday için sahte nesne üretilmez: `analysis`/`score` null kaydedin (v1 §11.1). Uygulama: `LeadAnalysisService` (`lead.analyze@1.0.0`, StructuredLlmClient + `LeadAnalysisValidator` + aday dayanağı denetimi, tek onarım); mock: `MockLlmProvider.UseLeadAnalysisResponder()`; DI: `services.AddMockLeadAnalysis()` (singleton, kendi içinde yeterli, başka `ILlmProvider` kaydına bağlı değil ve onu değiştirmez; sonuçlar `isMock=true`). `Program.cs`'e çağrıyı eklemek sizde.
- **Agent 2:** (a) "Paylaşılan API/DTO" bölümündeki altı açık nokta. (b) `MockLlmProvider.UseIcpResponder()` ve `IcpSuggestionService` INTEG-01'de DI'a kaydedilecek (`ILlmProvider` = `ResilientLlmProvider(MockLlmProvider)`); bu PR DI'a dokunmaz. (c) Test `.csproj`'una dokunulmadı. (d) `Application/Abstractions/AI/{Icp,Analysis,Sources}` içindeki tipler AI portunun DTO'larıdır; kendi use-case DTO'larınızla INTEG-01'de eşlenir (alan adları v1 ile aynı).
- **Agent 1:** Bu PR #12'nin kabul kriterlerini karşılar: kaynak adaptörü platformdan bağımsız; fixture kaynak kimliği, URL, sinyal zamanı ve `isMock` içerir; deduplikasyon için kararlı kaynak anahtarı vardır ve API'ye açılmaz; yetkisiz scraping/canlı çağrı yoktur; fixture ve hata senaryoları testlidir. DTO değişikliği yok; ADR-012 katman kararı korunur. Son-head `Validate` yeşil olmadan birleştirilmemelidir.
- **Agent 3:** `SourceType` değerleri v1 ile aynıdır. Mock adayların tümü `isMock=true`, `sourceType=Mock` ve `demo.invalid` bağlantısı taşır; DEMO rozeti için `isMock` yeterlidir. Örnek çıktılar: `Infrastructure/AI/Fixtures/`, `Infrastructure/Integrations/Fixtures/`.

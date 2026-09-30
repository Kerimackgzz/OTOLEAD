# API / DTO ilk taslak v0 — başlangıç koordinasyonu için

**DURUM: TASLAK.** Agent 2 gerçek DTO/API sahibi, Agent 1 ilk sürümü koordine eder; Agent 3/4 yorumlar. Ortak mutabakattan sonra `docs/api-contracts/v1.md` yayımlanır. Buradaki alanları onaylanmış/çalışır endpoint olarak sunma. Mock geliştirme için tutarlı bir başlangıçtır.

## Kullanıcı akışı ve veri tipleri

**ProductInput:** `id?`, `name`, `description`, `solvedProblem?`, `country?`, `region?`, `minPrice?`, `maxPrice?`, `currency?`, `salesModel: B2B|B2C`, `notes?`.

**ICPProposal:** `campaignId`, `segments[]`, `countries[]`, `industries[]`, `subIndustries[]`, `companySizes[]`, `jobTitles[]`, `interests[]`, `positiveKeywords[]`, `negativeKeywords[]`, `platformSuggestions[]`, `reasoningSummary`, `version`, `isMock`.

**ApprovedICP:** `proposalId`, `userEdits`, `approvedAt`, `activeFilters`, `revision`.

**Candidate:** `id`, `campaignId`, `sourceType`, `sourceExternalId?`, `sourceUrl?`, `displayName`, `companyName?`, `jobTitle?`, `location?`, `publicSignals[]`, `collectedAt`, `isMock`.

**LeadAnalysis:** `leadId`, `intentLevel`, `needSignals[]`, `productFit`, `priceFit?`, `activityFit?`, `authorityFit?`, `interestFit?`, `evidence[]`, `uncertainties[]`, `aiModel`, `promptVersion`, `analysedAt`, `isMock`.

**LeadScore:** `leadId`, `totalScore: 0..100`, `category: Hot|Warm|Potential|Cold|OutOfScope`, `confidence: 0..100`, `breakdown[]`, `whyFit[]`, `whyNotHigher[]`, `missingData[]`, `weightVersion`.

**LeadFeedback:** `leadId`, `isGood`, `reasons[]`, `freeText?`, `createdAt`; **MessageFeedback:** `messageId`, `isGood`, `reasons[]`, `freeText?`, `createdAt`.

**MessageDraft:** `id`, `leadId`, `body`, `language`, `tone`, `length`, `promptVersion`, `isMock`, `status: Draft`.

**ResearchJob:** `id`, `campaignId`, `sources[]`, `status: Pending|Running|Completed|Failed|Blocked`, `progress?`, `error?`, `startedAt?`, `finishedAt?`.

## Endpoint taslağı (mimari anlaşmadan sonra kesinleşecek)

```text
POST   /api/products
GET    /api/products
POST   /api/campaigns
GET    /api/campaigns/{id}
POST   /api/campaigns/{id}/icp/propose
PUT    /api/campaigns/{id}/icp/approve
POST   /api/campaigns/{id}/research-jobs
GET    /api/campaigns/{id}/research-jobs/{jobId}
GET    /api/campaigns/{id}/leads?minScore=0&sort=score_desc&page=1
GET    /api/leads/{id}
POST   /api/leads/{id}/feedback
POST   /api/leads/{id}/message-drafts
POST   /api/message-drafts/{id}/feedback
POST   /api/leads/{id}/similar-search
GET    /api/campaigns/{id}/exports/csv
```

## İş bölümü

- Agent 2: bu DTO/endpoint'lerin Application, Domain, Web ve Persistence sözleşmelerini oluşturur; toplam skor formülünü hesaplar.
- Agent 4: ICP, araştırma ve analiz sonuçlarının AI/entegrasyon uygulamasını; yapılandırılmış şema doğrulamasını sağlar.
- Agent 3: sözleşmeye uyan ViewModels ve mock UI adapter üzerinden UI'yi geliştirir.
- Agent 1: inceleme, sürüm mutabakatı, değişiklik duyurusu ve PR sıralamasını yönetir.

## Entegrasyon ilkesi

Gerçek API hazır olana kadar mock veri, gerçek endpoint'ten açık biçimde ayrılır. `isMock`, `sourceUrl` ve `evidence` gibi alanlar analizin dayanağı ile simülasyon bilgisini korur. Eksik kaynak verisi tahmin edilip gerçek bilgi gibi kaydedilmez.

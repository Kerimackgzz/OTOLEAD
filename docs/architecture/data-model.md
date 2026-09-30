# Veri Modeli ve İlişkiler

## Kimlik ve sahiplik

- `ApplicationUser` birden çok `Product`, `Campaign` ve `UserPreference` kaydına sahip olabilir.
- Her sahiplik kontrollü sorgu `UserId` ile sınırlandırılır; istemciden gelen kullanıcı kimliği güven kaynağı değildir.

## Çekirdek ilişkiler

```text
ApplicationUser 1 ── * Product 1 ── * Campaign
Campaign 1 ── * ICPProfile 1 ── * FilterCriterion
Campaign 1 ── * ResearchJob
Campaign * ── * Lead         (CampaignLead üzerinden)
Lead 1 ── * LeadSourceRecord
CampaignLead 1 ── * LeadSignal
CampaignLead 1 ── * LeadAnalysis
CampaignLead 1 ── * LeadScore
CampaignLead 1 ── * LeadFeedback
```

`Lead` kaynaklar arasında yeniden kullanılabilen aday kimliğidir. `CampaignLead`, aynı adayın farklı kampanyalarda farklı analiz, skor ve geri bildirim taşımasını sağlar.

## Temel tablolar

| Kayıt | Kritik alanlar ve kurallar |
|---|---|
| Product | OwnerId, Name, Description, SolvedProblem, ülke/bölge, fiyat aralığı, Currency, SalesModel |
| Campaign | OwnerId, ProductId, Name, Status, CreatedAt; Product sahibinden farklı kullanıcıya bağlanamaz |
| ICPProfile | CampaignId, Revision, Status, normalize kriterler, ProposalVersion, IsMock; kampanya içinde revision benzersiz |
| FilterCriterion | ICPProfileId, Type, Operator, Value, IsNegative, Order |
| DataSource | Type, DisplayName, IsEnabled, IsMock, izin/yapılandırma durumu |
| ResearchJob | CampaignId, Status, Sources, Progress, güvenli ErrorCode, zamanlar |
| Lead | normalize ad/şirket alanları ve oluşturulma zamanı; kampanya skoru taşımaz |
| LeadSourceRecord | LeadId, SourceType, ExternalId, SourceUrl, CollectedAt, IsMock; kaynak kimliği birlikte benzersiz |
| CampaignLead | CampaignId, LeadId, PrefilterStatus; çift birlikte benzersiz |
| LeadSignal | CampaignLeadId, Type, Summary, EvidenceReference, ObservedAt |
| LeadAnalysis | CampaignLeadId, ölçüt sonuçları, belirsizlikler, Provider/Model, PromptVersion, IsMock, AnalysedAt |
| LeadScore | CampaignLeadId, TotalScore, Category, Confidence, WeightVersion, CreatedAt |
| LeadFeedback | CampaignLeadId, UserId, IsGood, Reasons, FreeText, CreatedAt |

`MessageDraft`, `MessageFeedback`, `PromptVersion`, `UserPreference` ve `ExportJob` şemada genişleme noktası olarak belgelenir; Sprint 1 tamamlanmış özelliği sayılmaz.

## Skor kuralları

- `TotalScore` ve `Confidence` tam sayı ve `0..100` aralığındadır.
- Alt kırılım; `criterion`, `rawScore`, `weight`, `weightedScore` alanlarından oluşur.
- Varsayılan B2C eşikleri: `81–100 Hot`, `61–80 Warm`, `41–60 Potential`, `21–40 Cold`, `0–20 OutOfScope`.
- Ağırlık toplamı 100 olmalı; farklı satış modelleri ve sürümler ayrı `WeightVersion` ile izlenmelidir.
- AI ölçüt üretir; nihai toplam ve kategori backend tarafından deterministik hesaplanır.

## Saklama ve silme

- Kaynak referansı ve analiz tarihi tutulur; varsayılan olarak ham sayfa/konuşma kopyası saklanmaz.
- Kullanıcı silme/dışa aktarma kuralları sonraki sprintte ayrı veri yaşam döngüsü kararıyla uygulanır.
- Soft-delete gereksinimi kesinleşmeden entity'lere örtük silme davranışı eklenmez.


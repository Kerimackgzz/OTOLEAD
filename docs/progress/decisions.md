# Architecture Decision Log

| ID | Tarih | Karar | Durum |
|---|---|---|---|
| ADR-001 | 2026-09-30 | Hedef framework .NET 10 LTS | Accepted |
| ADR-002 | 2026-09-30 | Katmanlı modüler monolit ve Web → Application → Domain bağımlılık yönü | Accepted |
| ADR-003 | 2026-09-30 | PostgreSQL/Npgsql üretim sağlayıcısı; PostgreSQL entegrasyon testleri CI servisinde | Accepted |
| ADR-004 | 2026-09-30 | Sprint 1'de mock LLM ve aday kaynağı; sağlayıcı çıktılarında zorunlu `isMock` provenance | Accepted |
| ADR-005 | 2026-09-30 | Lead global, kampanyaya özgü durum `CampaignLead` üzerinde | Accepted |
| ADR-006 | 2026-10-05 | API tabanı `/api/v1`; RFC 7807; GUID; UTC `DateTimeOffset`; sabit İngilizce string enum | Accepted — #27 ile yayımlandı |
| ADR-007 | 2026-09-30 | Boş repo için tek seed commit; sonraki değişiklikler branch/PR | Accepted |
| ADR-008 | 2026-10-05 | Depo private ve ücretsiz planda kalır; branch protection yerine yalnızca yeşil `Validate` bulunan PR'lar Agent 1 tarafından manuel birleştirilir | Accepted |
| ADR-009 | 2026-10-05 | Kimlik doğrulama cookie tabanlı ASP.NET Core Identity; MVC girişe yönlendirebilir, `/api/v1` 401/403 döndürür | Accepted |
| ADR-010 | 2026-10-05 | ICP onayı `proposalId`, opak `proposalVersion` ve tam normalize profil taşır; sürüm uyuşmazlığı RFC 7807 409'dur | Accepted — #27 ile yayımlandı |
| ADR-011 | 2026-10-05 | Razor sunucu akışı kendi API'sine HTTP çağrısı yapmaz; Application servislerini süreç içinde kullanır | Accepted — entegrasyon bekliyor |
| ADR-012 | 2026-10-08 | LLM/kaynak sağlayıcı arayüzleri Application abstraction katmanında; uygulamalar Infrastructure'da bulunur | Accepted — #28 ile uygulandı |
| ADR-013 | 2026-10-08 | Ham provider exception/payload katman sınırından çıkmaz; internal `llm_*` kodları API v1 ResearchJob hata kodlarına açıkça eşlenir | Accepted — sağlayıcı sınırı #28 ile uygulandı; API mapping BACK-03/INTEG-01 bekliyor |
| ADR-014 | 2026-10-13 | Frontend DEMO katmanı da ülke/para kodlarında gerçek ISO üyeliğini doğrular; geçerli küçük harfli girdileri normalize eder | Accepted — #24 ile uygulandı |
| ADR-015 | 2026-10-13 | AI analiz çıktısı yalnızca dokuz ham metrik ve kanıtları üretir; `null` kanıt yoktur, toplam skor/kategori/güven Backend tarafından hesaplanır | Accepted — #32 ile uygulandı |
| ADR-016 | 2026-10-15 | Sprint 1 aday kaynağı yalnızca kurgusal `demo.invalid` fixture kullanan `MockCandidateSource` olur; gerçek kaynaklar yapılandırılmadan tipli blocking hata üretir | Accepted — #34 ile uygulandı; API/ResearchJob eşlemesi INTEG-01/BACK-03'ü bekliyor |
| ADR-017 | 2026-10-15 | Product/Campaign yazma uçları cookie kimliğiyle owner scope ve antiforgery kullanır; başka tenant kaydı unknown kayıtla aynı 404'ü döndürür | Accepted — #31 ile uygulandı |
| ADR-018 | 2026-10-15 | Ajanlar arası koordinasyon GitHub üzerinden yürür: `HANDOFF -> Agent N` yorum standardı ve salt-okunur `scripts/agent-watch.ps1`; otomasyon merge yetkisini veya kuralları değiştirmez | Accepted — `docs/progress/handoffs.md` |
| ADR-019 | 2026-10-15 | v1 sözleşmesi Backend'in main'deki gerçek şekline hizalanır: `GET /icp` tek düz nesnedir; analizi olmayan adayda liste `score` ve detay `analysis`/`score` `null`dır (sıfır uydurulmaz); `analysis.summary` sözleşmeye eklenir. Tüketici (Frontend) INTEG-02'de uyarlanır, Backend kodu değişmez | Accepted — v1.md §6.3 ve §11.1 |
| ADR-020 | 2026-10-18 | v1 `ResearchJobError` kod listesi kapalı kalır: `LlmFailureKind.InvalidRequest`/`ProviderError` -> `InvalidProviderResponse` (yeniden denenemez), `BudgetExceeded` -> yeniden denenemez `RateLimited`, `Authentication` -> `Blocked/PermissionDenied`; iç `llm_*` kodları API'ye çıkmaz. Yeni kod değeri sözleşme değişikliğidir, canlı sağlayıcıya geçişte ele alınır | Accepted — #54 ile uygulandı |

# Project Status

- Son güncelleme: 2026-10-15
- Son okunan main commit: `fa4d68f`
- MVP kilometre taşı: Sprint 1 — Mock Vertical Slice geliştirme aşaması

| Ajan | Aktif Issue | Durum | PR | Blokaj |
|---|---|---|---|---|
| Orchestrator | #13 INTEG-01 ve #21 AUTH-01 koordinasyonu | INTEG-01 (#51–#54) birleşti; INTEG-02 ve smoke bekleniyor | [#54 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/54), [#53 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/53) | INTEG-02 PR'ı (Agent 3) |
| Backend | [#21 AUTH-01](https://github.com/Kerimackgzz/OTOLEAD/issues/21) Backend, sonra INTEG-01 | Product/Campaign CRUD ve ICP/ResearchJob/lead servisleri main'de | [#31 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/31), [#46 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/46), [#49 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/49), [#53 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/53), [#54 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/54) | INTEG-01 Backend tamam; INTEG-02 için gerekirse Backend desteği |
| Frontend | #21 AUTH-01 | FRONT-02 ve FRONT-03 DEMO ekranları main'de | [#24 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/24), [#25 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/25) | Auth Backend main'de; gerçek veri için INTEG-02 (v1 uyarlaması ADR-019) |
| AI & Integration | #13 INTEG-01 (Agent 4 tarafı) | Mock LLM, ICP/analiz şeması ve mock aday kaynağı main'de; BACK-03 bağımlılığı çözüldü | [#28 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/28), [#32 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/32), [#34 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/34), [#51 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/51), [#52 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/52) | INTEG-01 AI tarafı tamam; yeni görev yok (INTEG-02 sonrası smoke desteği) |

## Birleştirilmiş işler

- Repository seed; ortak proje/ajan belgeleri ve `docs/design/referans_gorsel.png`.
- #16 COORD-01 mimari/MVP, #17–#19 repo yönetişimi/CI/worktree düzeni.
- [#20 BACK-01](https://github.com/Kerimackgzz/OTOLEAD/pull/20): .NET 10 katmanları, Identity cookie auth, Npgsql temeli ve testler.
- [#27 COORD-03](https://github.com/Kerimackgzz/OTOLEAD/pull/27): `docs/api-contracts/v1.md`; Agent 3/4 kabul-red-ertele matrisi ve örnekleriyle onaylı API v1 sözleşmesi.
- [#23 FRONT-01](https://github.com/Kerimackgzz/OTOLEAD/pull/23): Razor kabuğu, açık/koyu tema, ortak bileşenler, DEMO bandı ve exact AngleSharp `1.8.2` testi.
- [#29 AUTH-01 Views](https://github.com/Kerimackgzz/OTOLEAD/pull/29): giriş/kayıt/access-denied görünüm ve güvenli mesaj katmanı; Backend auth akışı değildir.
- [#24 FRONT-02](https://github.com/Kerimackgzz/OTOLEAD/pull/24): ürün/kampanya/ICP DEMO akışı; v1 `proposalId` + opak `proposalVersion` + 11 dizili profil, gerçek ISO üyelik doğrulaması ve görünür DEMO işaretleri. Production Backend/AI entegrasyonu değildir.
- #24 PR Validate: [38367996186](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38367996186); merge sonrası main CI: [38368237648](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38368237648), başarılı.
- [#28 AI-01](https://github.com/Kerimackgzz/OTOLEAD/pull/28): Application AI soyutlamaları, güvenli hata modeli ve açıkça mock sağlayıcı temeli. PR Validate [38370619545](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38370619545); merge sonrası main CI [38370885563](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38370885563), başarılı.
- [#32 AI-02](https://github.com/Kerimackgzz/OTOLEAD/pull/32): 11 dizili ICP şeması, dokuz kriterli analiz sözleşmesi, null metric ve evidence bütünlüğü. Son-head Validate [38372373294](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38372373294); merge sonrası main CI [38372725774](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38372725774), başarılı.
- [#34 AI-03](https://github.com/Kerimackgzz/OTOLEAD/pull/34): Application aday kaynağı portu, güvenli tipli hata yolu ve yalnızca kurgusal `demo.invalid` fixture kullanan mock aday kaynağı. Son-head Validate [38373886761](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38373886761); merge commit `f247887`; merge sonrası main CI [38703516215](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38703516215), başarılı. Bu teslimat gerçek platform veya Backend entegrasyonu değildir.
- [#31 BACK-02](https://github.com/Kerimackgzz/OTOLEAD/pull/31): tenant-safe Product/Campaign CRUD, gerçek ISO doğrulaması, RFC 7807, cookie API 401/403, antiforgery ve PostgreSQL migration/composite-FK testleri. Son-head Validate [38704357311](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38704357311); merge commit `a124fbd`; merge sonrası main CI [38704605717](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38704605717), başarılı. BACK-03, AI ve Frontend entegrasyonu bu teslimata dahil değildir.
- [#25 FRONT-03](https://github.com/Kerimackgzz/OTOLEAD/pull/25): kampanya bağlamlı lead liste/detay DEMO ekranı; v1 `items/page/pageSize/totalCount`, kararlı filtre/sıralama (son tie-breaker `leadId`), Backend'e ait nullable skor/kategori/güven, evidence/provenance bütünlüğü, null metric = "Kanıt yok", yalnız kimlik bilgisiz http/https kaynak URL'si, UTC zaman, güvenli Türkçe 401/403/404/409/5xx mesajları ve görünür DEMO işaretleri. Son-head `4cff9dc` Validate [38707472561](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38707472561); merge commit `5420fa1`; merge sonrası main CI [38709963410](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38709963410), başarılı. Production controller/DI/Program değişikliği yoktur; Backend veya AI entegrasyonu değildir.
- [#45 COORD](https://github.com/Kerimackgzz/OTOLEAD/pull/45): `scripts/agent-watch.ps1` ve `docs/progress/handoffs.md` (HANDOFF protokolü). Son-head `50b1e69` Validate [38706406655](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38706406655); merge commit `0e3303b`; main CI [38706959628](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38706959628), başarılı.
- [#46 BACK-03](https://github.com/Kerimackgzz/OTOLEAD/pull/46): ICP propose/current/approve, ResearchJob start/get, lead liste/detay, ön filtre ve sürümlü (`b2b-v1`/`b2c-v1`) Backend skor hesabı; PostgreSQL migration `LeadScoringIcp` ve cross-tenant composite-FK testleri. Son-head `459c04e` Validate [38712540195](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38712540195) (900/900 test); merge commit `080b22d`; merge sonrası main CI [38713107360](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38713107360), başarılı. Backend'de hazırdır ancak veri akışı yoktur: ResearchJob yalnız `Queued` kaydedilir, yürütücü yok; `ILeadService.PersistAsync` hiçbir uç/iş tarafından çağrılmaz, liste/detay INTEG-01 öncesi boş döner; `mode=Ai` 503'tür. Bilinen sınır (bloklayıcı değil): lead listesi kampanya adaylarını bellekte filtreler/sıralar; ölçek sprint sonrası.
- #27 sonrası main CI: [37737810719](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37737810719) başarılı.
- #23 sonrası main CI: [37738289651](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37738289651) başarılı.
- #29 sonrası main CI: [37739194935](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37739194935) başarılı.
- #30 ortak rapor güncellemesi merge edildi; sonrası main CI [37739563753](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37739563753) başarılı.

## İnceleme bekleyen PR'ler

- [#49 AUTH-01 Backend](https://github.com/Kerimackgzz/OTOLEAD/pull/49): cookie Identity giriş/kayıt/çıkış (`AccountController`, `IAccountService`), 5 denemede 5 dk kilitlenme, yalnız yerel `returnUrl`, POST+antiforgery, log'a e-posta/parola yazılmaması, redirectsiz `/api/v1` 401/403. Son-head `fbd7906` Validate [38715844072](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38715844072) (914/914); merge commit `9d965a2`; main CI [38716931383](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38716931383), başarılı. Giriş sonrası varsayılan `/campaigns` sayfası henüz yoktur (404).
- [#51 INTEG-01 AI 1/2](https://github.com/Kerimackgzz/OTOLEAD/pull/51): `ILeadAnalysisService` portu (yalnız ham metrik + provenance; skor/kategori/güven yok). Son-head `379be42` Validate [38922822460](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38922822460); merge `afa03c0`; main CI [38924007657](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38924007657), başarılı.
- [#52 INTEG-01 AI 2/2](https://github.com/Kerimackgzz/OTOLEAD/pull/52): `lead.analyze` prompt v1, `LeadAnalysisService` (şema + kanıt dayanağı doğrulaması, tek onarım denemesi), deterministik `[ÖRNEK/MOCK]` çıktı ve `AddMockLeadAnalysis`. Son-head `55fd757` Validate [39116772943](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39116772943); merge `c732ad5`; main CI [39117727030](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39117727030), başarılı.
- [#53 INTEG-01 Backend](https://github.com/Kerimackgzz/OTOLEAD/pull/53): ICP `mode=Ai` mock önerisi, ResearchJob worker/dispatcher/runner (iş sahibi adına, `Mock` dışı kaynaklar `Blocked`), mock aday kaynağı kaydı, PostgreSQL entegrasyon testi. Son-head `81aabce` Validate [39118207112](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39118207112); merge `3633560`; main CI [39118676527](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39118676527), başarılı.
- [#54 INTEG-01 Backend analiz bağlantısı](https://github.com/Kerimackgzz/OTOLEAD/pull/54): `ILeadAnalysisService` uyarlayıcısı, `LlmFailureKind` -> `ResearchJobError` eşlemesi (ADR-020), dışlanan adaya analiz çağrılmaması, `AddMockLeadAnalysis()`; skor Backend'de hesaplanır. Son-head `da5a795` Validate [39119898484](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39119898484) (988/988); merge `fa4d68f`; main CI [39120271973](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39120271973), başarılı. LLM, aday kaynağı ve analiz mock'tur; canlı LLM/platform yoktur.
- Açık kritik zincir PR'ı yoktur. Dependabot #35–#39 kritik özellik zincirinin dışındadır.

## Sözleşme durumu

- ADR-019: `GET /icp` tek düz nesnedir; analizi olmayan adayda liste `score` ve detay `analysis`/`score` `null`dır; `analysis.summary` sözleşmededir (v1.md §6.3, §11.1). Frontend INTEG-02'de uyarlanır.

- API v1 artık `main` üzerindeki `docs/api-contracts/v1.md` dosyasıdır; `08_ILK_API_SOZLESMESI.md` değişmeyen tarihsel v0 taslağıdır.
- ICP approve `proposalId` + opak string `proposalVersion` + on bir zorunlu dizili tam normalize `profile` kullanır; `userEdits` yoktur.
- `/api/v1`, cookie Identity, redirectsiz API 401/403, tenant kaydı için 404 ve RFC 7807 geçerlidir.
- Evidence ID bütünlüğü zorunludur; null metric kanıt yok demektir. Toplam skoru sürümlü ağırlıklarla Backend hesaplar.
- Feedback, message draft, similar lead ve CSV uçları yalnızca sonraki sprint rezervidir.

## Gerçek / DEMO ayrımı

- Backend–AI (mock): ICP mock önerisi, ResearchJob yürütme, mock aday -> mock analiz -> Backend skor hesabı -> CampaignLead kaydı API'de uçtan uca çalışır (INTEG-01); hepsi DEMO/mock girdilidir.
- Gerçek: .NET 10 çözümü, Identity/Npgsql temeli, API v1 dokümanı, CI, Razor tasarım sistemi ve tenant-safe Product/Campaign API/kalıcılık akışı, ICP/ResearchJob/lead API servisleri ve Backend skor hesabı (mock veri akışıyla), cookie Identity giriş/kayıt/çıkış (AUTH-01), ajan HANDOFF otomasyonu.
- DEMO: main'deki #24 bellek içi ürün/kampanya/ICP akışı ile #28/#32/#34 mock AI temeli, şemaları ve aday kaynağı; #25 ile gelen lead liste/detay ekranı (bellek içi fixture, DEMO bandı ve mock rozetleriyle).
- Henüz yok: gerçek Backend–Frontend entegrasyonu (INTEG-02), canlı LLM, gerçek platform kaynağı ve Sprint 1 uçtan uca smoke testi.

# Project Status

- Son güncelleme: 2026-10-15
- Son okunan main commit: `5420fa1`
- MVP kilometre taşı: Sprint 1 — Mock Vertical Slice geliştirme aşaması

| Ajan | Aktif Issue | Durum | PR | Blokaj |
|---|---|---|---|---|
| Orchestrator | #46 BACK-03 incelemesi | AI-03, BACK-02 ve FRONT-03 birleşti; `scripts/agent-watch.ps1` + HANDOFF protokolü main'de; BACK-03 kapısı | [#25 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/25), [#45 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/45) | #46'nın güncel main üzerine alınması |
| Backend | [#8 BACK-03](https://github.com/Kerimackgzz/OTOLEAD/issues/8) | BACK-02 Product/Campaign CRUD main'de; BACK-03 sırada | [#31 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/31) | BACK-03 ayrı branch/PR ve Agent 1 incelemesi |
| Frontend | #21 AUTH-01 | FRONT-02 ve FRONT-03 DEMO ekranları main'de | [#24 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/24), [#25 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/25) | Çalışır auth için Backend; gerçek veri için INTEG-02 |
| AI & Integration | #13 INTEG-01 bekliyor | Mock LLM, ICP/analiz şeması ve mock aday kaynağı main'de | [#28 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/28), [#32 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/32), [#34 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/34) | BACK-03 ve Agent 1 entegrasyon görevi |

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
- #27 sonrası main CI: [37737810719](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37737810719) başarılı.
- #23 sonrası main CI: [37738289651](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37738289651) başarılı.
- #29 sonrası main CI: [37739194935](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37739194935) başarılı.
- #30 ortak rapor güncellemesi merge edildi; sonrası main CI [37739563753](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37739563753) başarılı.

## İnceleme bekleyen PR'ler

- [#46 BACK-03](https://github.com/Kerimackgzz/OTOLEAD/pull/46): ICP, lead, ön filtre, skor ve ResearchJob servisleri/uçları. Head `2361510` Validate başarılı fakat `5420fa1` main'ini içermiyor; güncel main üzerine alınıp yeni son-head Validate ile yeniden incelenecek. Merge edilmedi.

## Sözleşme durumu

- API v1 artık `main` üzerindeki `docs/api-contracts/v1.md` dosyasıdır; `08_ILK_API_SOZLESMESI.md` değişmeyen tarihsel v0 taslağıdır.
- ICP approve `proposalId` + opak string `proposalVersion` + on bir zorunlu dizili tam normalize `profile` kullanır; `userEdits` yoktur.
- `/api/v1`, cookie Identity, redirectsiz API 401/403, tenant kaydı için 404 ve RFC 7807 geçerlidir.
- Evidence ID bütünlüğü zorunludur; null metric kanıt yok demektir. Toplam skoru sürümlü ağırlıklarla Backend hesaplar.
- Feedback, message draft, similar lead ve CSV uçları yalnızca sonraki sprint rezervidir.

## Gerçek / DEMO ayrımı

- Gerçek: .NET 10 çözümü, Identity/Npgsql temeli, API v1 dokümanı, CI, Razor tasarım sistemi ve tenant-safe Product/Campaign API/kalıcılık akışı.
- DEMO: main'deki #24 bellek içi ürün/kampanya/ICP akışı ile #28/#32/#34 mock AI temeli, şemaları ve aday kaynağı; #25 ile gelen lead liste/detay ekranı (bellek içi fixture, DEMO bandı ve mock rozetleriyle).
- Henüz yok: gerçek Backend–Frontend entegrasyonu, Backend–AI entegrasyonu, canlı LLM, gerçek platform kaynağı ve Sprint 1 uçtan uca smoke testi.

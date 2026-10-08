# Project Status

- Son güncelleme: 2026-10-08
- Son okunan main commit: `33c3f35`
- MVP kilometre taşı: Sprint 1 — Mock Vertical Slice geliştirme aşaması

| Ajan | Aktif Issue | Durum | PR | Blokaj |
|---|---|---|---|---|
| Orchestrator | #7 BACK-02, #9 FRONT-02 ve #6 AI-01 incelemeleri | API v1/FRONT-01/Auth views merge edildi; açık PR kapıları izleniyor | [#30 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/30) | #24, #28 ve #31 içerik düzeltmeleri |
| Backend | [#7 BACK-02](https://github.com/Kerimackgzz/OTOLEAD/issues/7) | Product/Campaign PR'ında değişiklik istendi | [#31 open](https://github.com/Kerimackgzz/OTOLEAD/pull/31) | Sayfalama sözleşmesi, ISO doğrulaması, güncel main ve yeni CI |
| Frontend | #9 FRONT-02, #10 FRONT-03, #21 AUTH-01 | FRONT-01 ve AUTH görünümleri merged; DEMO zinciri sırada | [#24](https://github.com/Kerimackgzz/OTOLEAD/pull/24), [#25](https://github.com/Kerimackgzz/OTOLEAD/pull/25), [#29 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/29) | #24'ün v1 uyarlaması; çalışır auth için Backend controller/servis |
| AI & Integration | #6 AI-01, #11 AI-02 | Mock altyapı PR'ları incelemede; AI-02 yığılı ve merge bloklu | [#28 open](https://github.com/Kerimackgzz/OTOLEAD/pull/28), [#32 open](https://github.com/Kerimackgzz/OTOLEAD/pull/32) | #28 kod düzeltmeleri; ardından #32'nin güncel main'e rebase ve yeni CI'ı |

## Birleştirilmiş işler

- Repository seed; ortak proje/ajan belgeleri ve `docs/design/referans_gorsel.png`.
- #16 COORD-01 mimari/MVP, #17–#19 repo yönetişimi/CI/worktree düzeni.
- [#20 BACK-01](https://github.com/Kerimackgzz/OTOLEAD/pull/20): .NET 10 katmanları, Identity cookie auth, Npgsql temeli ve testler.
- [#27 COORD-03](https://github.com/Kerimackgzz/OTOLEAD/pull/27): `docs/api-contracts/v1.md`; Agent 3/4 kabul-red-ertele matrisi ve örnekleriyle onaylı API v1 sözleşmesi.
- [#23 FRONT-01](https://github.com/Kerimackgzz/OTOLEAD/pull/23): Razor kabuğu, açık/koyu tema, ortak bileşenler, DEMO bandı ve exact AngleSharp `1.8.2` testi.
- [#29 AUTH-01 Views](https://github.com/Kerimackgzz/OTOLEAD/pull/29): giriş/kayıt/access-denied görünüm ve güvenli mesaj katmanı; Backend auth akışı değildir.
- #27 sonrası main CI: [37737810719](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37737810719) başarılı.
- #23 sonrası main CI: [37738289651](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37738289651) başarılı.
- #29 sonrası main CI: [37739194935](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37739194935) başarılı.
- #30 ortak rapor güncellemesi merge edildi; sonrası main CI [37739563753](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37739563753) başarılı.

## İnceleme bekleyen PR'ler

- [#24 FRONT-02](https://github.com/Kerimackgzz/OTOLEAD/pull/24): güncel main üzerine alındı ve CI yeşil; ancak v0 `userEdits`/sayısal version modeli v1'e uyarlanmadığı için merge bloklu.
- [#25 FRONT-03](https://github.com/Kerimackgzz/OTOLEAD/pull/25): #24'ün eski yığılmış devamı; #24 merge edildikten sonra güncel main üzerine alınacak ve yeniden CI çalışacak.
- [#28 AI-01](https://github.com/Kerimackgzz/OTOLEAD/pull/28): ilk CI yeşil, fakat Agent 1 mimari/güvenlik değişiklikleri istedi; yeni commit ve yeni CI bekleniyor.
- [#31 BACK-02](https://github.com/Kerimackgzz/OTOLEAD/pull/31): controller/service katmanı ve tenant izolasyonu olumlu; `totalCount` zarfı, ISO kod doğrulaması, ProblemDetails content-type testleri ve güncel main tabanı isteniyor. Eski yeşil CI merge kapısı değildir.
- [#32 AI-02](https://github.com/Kerimackgzz/OTOLEAD/pull/32): mock prompt/şema PR'ıdır; #28 merge edilene, güncel main'e rebase edilene ve yeni CI alana kadar merge edilmez.

## Sözleşme durumu

- API v1 artık `main` üzerindeki `docs/api-contracts/v1.md` dosyasıdır; `08_ILK_API_SOZLESMESI.md` değişmeyen tarihsel v0 taslağıdır.
- ICP approve `proposalId` + opak string `proposalVersion` + on bir zorunlu dizili tam normalize `profile` kullanır; `userEdits` yoktur.
- `/api/v1`, cookie Identity, redirectsiz API 401/403, tenant kaydı için 404 ve RFC 7807 geçerlidir.
- Evidence ID bütünlüğü zorunludur; null metric kanıt yok demektir. Toplam skoru sürümlü ağırlıklarla Backend hesaplar.
- Feedback, message draft, similar lead ve CSV uçları yalnızca sonraki sprint rezervidir.

## Gerçek / DEMO ayrımı

- Gerçek: .NET 10 çözümü, Identity/Npgsql temeli, API v1 dokümanı, CI ve Razor tasarım sistemi kodu.
- DEMO: #24/#25 içindeki bellek içi Frontend veri kaynağı ve Agent 4'ün mock LLM çalışması.
- Henüz yok: gerçek Backend–Frontend entegrasyonu, Backend–AI entegrasyonu, canlı LLM, gerçek platform kaynağı ve Sprint 1 uçtan uca smoke testi.

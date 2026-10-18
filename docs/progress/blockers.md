# Blockers

## Aktif

| Blocked task | Beklenen çıktı | Sorumlu | En küçük geçici çözüm | Paralel iş |
|---|---|---|---|---|
| INTEG-02 | Frontend'in gerçek `/api/v1` verisine bağlanması (ICP, kampanya, lead liste/detay), `/campaigns` giriş sonrası sayfası, ADR-019 uyarlamaları | Agent 3 (+ Agent 2 destek) | DEMO ekranları değişmeden kalır | Smoke hazırlığı |
| Giriş sonrası ilk sayfa | `/campaigns` için production MVC controller yok; giriş sonrası varsayılan hedef 404 verir | Agents 2 ve 3 (INTEG-02) | AUTH-01 kapsamı dışıdır; giriş/kayıt/çıkış gerçektir | INTEG-02 |
| INTEG-02 sözleşme uyarlaması | Frontend `CurrentIcpDto` düz `GET /icp` şekline, lead liste/detayda `score`/`analysis` null durumuna ("analiz edilmedi") ve `analysis.summary`'ye uyarlanır; `V1ContractConformanceTests` örneğe `summary` eklenince DTO ile birlikte güncellenir (ADR-019) | Agent 3 | Mevcut DEMO ekranları değişmeden kalır | Agent 4/2 INTEG-01 |
| Canlı LLM/platform çağrıları | Sağlayıcı seçimi, anahtar ve izinli API erişimi | Proje sahibi + Agent 4 | Açıkça işaretli deterministik mock | Şema/validator testleri |
| Yerel PostgreSQL entegrasyon testi | Docker veya yerel PostgreSQL | Ortam | GitHub Actions PostgreSQL service | Birim/mimari testler |
| Sprint 1 smoke | INTEG-02 merge (INTEG-01 ve öncüller main'de) | Agents 1–4 | Parçalı mock doğrulamalar | Bağımsız feature PR'ları |

## Operasyonel kısıtlar / kabul edilen yaklaşım

- Depo private kalır ve GitHub Pro alınmaz; branch protection/ruleset kullanılmaz.
- Merge kapısı manueldir: Agent 1, PR'ın son commitindeki `Validate` başarılı değilse merge yapmaz.
- Eski bir committeki yeşil CI veya yalnızca yerel test sonucu merge için yeterli değildir.
- Frontend/AI mock kodu, gerçek Backend/AI entegrasyonu olarak raporlanmaz.

## Çözülen

- GitHub CLI doğrulandı; private repo Issue/PR/Actions erişimi çalışıyor.
- Cookie tabanlı Identity ve `/api/v1` için redirectsiz 401/403 kararı kod/sözleşmede kesinleşti.
- BACK-01 PR #20 merge edildi ve birleşmiş main CI başarılı oldu.
- COORD-03 PR #27 merge edildi; `docs/api-contracts/v1.md` ortak onaylı sözleşmedir.
- FRONT-01 PR #23 merge edildi; exact AngleSharp `1.8.2`, DEMO bandı ve birleşmiş main CI doğrulandı.
- AUTH-01 Frontend görünüm PR #29 merge edildi.
- AUTH-01 Backend PR #49 `fbd7906` üzerinde 914/914 test ve son-head Validate [38715844072](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38715844072) sonrası merge edildi; merge commit `9d965a2`, merge sonrası main CI [38716931383](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38716931383) başarılıdır. Giriş/kayıt/çıkış, kilitlenme, yerel returnUrl ve antiforgery gerçektir; giriş sonrası `/campaigns` sayfası henüz yoktur.
- Agent 3'ün DEMO↔BACK-03 uyum incelemesi (Issue #14) karara bağlandı: ADR-019, v1.md §6.3 ve §11.1.
- FRONT-02 PR #24 `c1b59ab` üzerinde 417/417 test ve Validate [38367996186](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38367996186) sonrası merge edildi; main CI [38368237648](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38368237648) başarılıdır. Akış açıkça DEMO'dur.
- BACK-02'nin sayfalama, ISO üyelik doğrulaması ve ProblemDetails test bulguları `c94fc4e` üzerinde giderildi; son sıra güncellemesi beklediği için açık blokaj olarak kalır.
- AI-01 PR #28 `5fefbd4` üzerinde 520/520 test ve Validate [38370619545](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38370619545) sonrası merge edildi; main CI [38370885563](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38370885563) başarılıdır. Sağlayıcı mock'tur; canlı entegrasyon değildir.
- AI-02 PR #32 `08280d5` üzerinde 666/666 test ve son-head Validate [38372373294](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38372373294) sonrası merge edildi; main CI [38372725774](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38372725774) başarılıdır. Şema/prompt mock AI altyapısıdır; Backend entegrasyonu değildir.
- AI-03 PR #34 `59cfe4f` üzerinde 754/754 test kapsamı ve son-head Validate [38373886761](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38373886761) sonrası merge edildi; merge commit `f247887`, merge sonrası main CI [38703516215](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38703516215) başarılıdır. Kaynak yalnızca kurgusal DEMO fixture'dır; ResearchJob eşlemesi ve gerçek Backend entegrasyonu INTEG-01/BACK-03'ü bekler.
- FRONT-03 PR #25 `4cff9dc` üzerinde 822/822 test ve son-head Validate [38707472561](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38707472561) sonrası merge edildi; merge commit `5420fa1`, merge sonrası main CI [38709963410](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38709963410) başarılıdır. Ekran DEMO'dur; gerçek Backend verisi INTEG-02'yi bekler.
- Ajanlar arası koordinasyon: PR #45 `50b1e69` ile `scripts/agent-watch.ps1` ve HANDOFF protokolü main'e girdi (`0e3303b`, main CI [38706959628](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38706959628)).
- INTEG-01 PR #51 (`379be42`), #52 (`55fd757`), #53 (`81aabce`) ve #54 (`da5a795`) son-head Validate sonrası merge edildi; son merge `fa4d68f`, main CI [39120271973](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39120271973) başarılıdır. Backend–AI akışı mock girdilidir; canlı LLM/platform yoktur.
- BACK-03 PR #46 `459c04e` üzerinde 900/900 test, PostgreSQL 17 kontrolleri ve son-head Validate [38712540195](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38712540195) sonrası merge edildi; merge commit `080b22d`, merge sonrası main CI [38713107360](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38713107360) başarılıdır. Veri akışı (ResearchJob yürütme, `PersistAsync` çağrısı) INTEG-01'i bekler.
- BACK-02 PR #31 `2da0b46` üzerinde 764/764 test, PostgreSQL 17 kontrolleri ve son-head Validate [38704357311](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38704357311) sonrası merge edildi; merge commit `a124fbd`, merge sonrası main CI [38704605717](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38704605717) başarılıdır. BACK-03 ayrı teslimattır.

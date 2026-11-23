# Blockers

## Aktif

| Blocked task | Beklenen çıktı | Sorumlu | En küçük geçici çözüm | Paralel iş |
|---|---|---|---|---|
| Canlı platform çağrıları | Aday kaynakları için izinli API erişimi (LinkedIn/web vb.) | Proje sahibi + Agent 4 | Mock kaynak | Şema/validator testleri |
| OpenAI (GPT) ilk gerçek deneme | Kod hazır (`OpenAiLlmProvider`, [kurulum](openai-setup.md)); `OpenAI:ApiKey` girilince etkin. Gerçek API çağrısı CI'da sınanmaz: ICP önerisi ve analiz çıktısının şemaya uyduğu ilk denemede elle doğrulanacak | Proje sahibi (anahtar) | Anahtar yoksa mock | Yok |
| Yerel PostgreSQL entegrasyon testi | Docker veya yerel PostgreSQL | Ortam | GitHub Actions PostgreSQL service ve smoke workflow'u | Birim/mimari testler |
| Silinmemiş yerel dallar ve stash | `feat/ai-mock-source` (Agent 4), `feat/backend-product-campaign` + `stash@{0}` (Agent 2), `backup/frontend-leads-old` (Agent 3): gerek yoksa silinsin | İlgili ajanlar | Dokunulmaz | Yok |

## Operasyonel kısıtlar / kabul edilen yaklaşım

- Depo private kalır ve GitHub Pro alınmaz; branch protection/ruleset kullanılmaz.
- Merge kapısı manueldir: Agent 1, PR'ın son commitindeki `Validate` başarılı değilse merge yapmaz.
- Eski bir committeki yeşil CI veya yalnızca yerel test sonucu merge için yeterli değildir.
- Frontend/AI mock kodu, gerçek Backend/AI entegrasyonu olarak raporlanmaz.

## Çözülen

- Aralıklı PostgreSQL test yarışı (`42P07`, [koşu 39405835574](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39405835574)) PR #65 `c67904c` ile çözüldü: her PostgreSQL testi kendi tek kullanımlık veritabanında koşar; merge sonrası main CI [39408343189](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39408343189) başarılı.- Sprint 1 smoke (Issue #15) tamamlandı: main `5cac65d` üzerinde 36/36 ([39406824212](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39406824212)); INTEG-02 (#56–#58, #61–#63) ve araştırma başlatma main'e girdi. Ayrıntı: `release-sprint1.md`.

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

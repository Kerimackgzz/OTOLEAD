# Blockers

## Aktif

| Blocked task | Beklenen çıktı | Sorumlu | En küçük geçici çözüm | Paralel iş |
|---|---|---|---|---|
| FRONT-02 merge | #24'te v1 DTO uyumu: opak `proposalVersion`, tam 11 dizili profile, `userEdits` yok | Agent 3 | Mevcut bellek içi ekran DEMO olarak kalır | AUTH-01 görünüm çalışması |
| FRONT-03 merge | #24 merge sonrası #25'in güncel main üzerine alınması ve yeni CI | Agent 3 + Agent 1 | Eski dal yalnızca inceleme referansıdır | Statik kod incelemesi |
| AUTH-01 çalışır akış | #29 görünümleri + Agent 2 Identity controller/service ve üretim DI/route bağlantısı | Agents 2 ve 3 | Görünümler tek başına entegrasyon sayılmaz | UI testleri |
| AI-01 merge | #28'de Application abstraction sınırı, sızdırmaz exception, varsayılan request retention yok ve provider provenance kontrolü | Agent 4 | Mock AI entegre sayılmaz | AI-02/03 tasarımı |
| BACK-02 merge | #31'de v1 `totalCount` zarfı, gerçek ISO kod doğrulaması, ProblemDetails content-type testleri ve güncel main üzerinde yeni CI | Agent 2 | Controller inceliği, tenant sorguları ve PostgreSQL FK testi olumlu | BACK-03 tasarımı |
| AI-02 merge | #28 düzeltilip merge edildikten sonra #32'nin güncel main'e rebase edilmesi ve yeni CI | Agent 4 | Mock şema/validator incelemesi sürebilir | AI-03 mock kaynak tasarımı |
| Canlı LLM/platform çağrıları | Sağlayıcı seçimi, anahtar ve izinli API erişimi | Proje sahibi + Agent 4 | Açıkça işaretli deterministik mock | Şema/validator testleri |
| Yerel PostgreSQL entegrasyon testi | Docker veya yerel PostgreSQL | Ortam | GitHub Actions PostgreSQL service | Birim/mimari testler |
| Sprint 1 smoke | BACK-02/BACK-03, AI-01/02/03 ve gerçek INTEG-01/02 merge | Agents 1–4 | Parçalı mock doğrulamalar | Bağımsız feature PR'ları |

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
- AUTH-01 Frontend görünüm PR #29 merge edildi; çalışır Identity akışı için Backend controller/service bağımlılığı aktif kalır.

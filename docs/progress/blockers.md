# Blockers

## Aktif

| Blocked task | Beklenen çıktı | Sorumlu | En küçük geçici çözüm | Paralel iş |
|---|---|---|---|---|
| COORD-03 gerçek entegrasyonları | Agent 2 `docs/api-contracts/v1.md` PR'ı ve Agent 1 onayı | Agents 1 ve 2 | v0 taslağına uyan DEMO adapter | Mock UI, mock LLM/source ve testler |
| AI-01 PR | Repo dışında hazırlanmış AI/mock dosyalarının Agent 4 worktree'sine taşınıp doğrulanması | Agent 4 | Mevcut dosyaları gerçek entegrasyon sayma | Şema ve sözleşme görüşü |
| Canlı LLM/platform çağrıları | Sağlayıcı seçimi, anahtar ve izinli API erişimi | Proje sahibi + Agent 4 | Açıkça işaretli deterministik mock | Şema, validator ve hata testleri |
| Yerel PostgreSQL entegrasyon testi | Docker veya yerel PostgreSQL | Ortam | GitHub Actions PostgreSQL service | Birim/mimari testler |

## Operasyonel kısıtlar / kabul edilen yaklaşım

- Depo private kalacak ve GitHub Pro alınmayacak. Bu nedenle branch protection/ruleset kullanılmıyor.
- Merge kapısı manueldir: Agent 1 ilgili PR'ın son commitinde `Validate` başarılı değilse birleştirme yapmaz.

## Çözülen

- GitHub CLI 2.102.0 kullanıcı-local kuruldu ve `Kerimackgzz` hesabıyla doğrulandı.
- Boş remote, `main` seed commit `bec8d1d` ile oluşturuldu.
- GitHub Actions `Validate` iş akışı aktiftir.
- Kimlik doğrulama yaklaşımı cookie tabanlı ASP.NET Core Identity olarak kesinleştirildi; `/api/v1` için 401/403 yönlendirmesiz davranış kabul edildi.
- BACK-01 PR #20, başarılı PR CI'ı sonrası birleştirildi; birleşmiş `main` üzerinde restore/format/build/test içeren `Validate` başarılı oldu.
- COORD-03 tüketici ihtiyaçları kabul/red/ertele matrisiyle Issue #3'te uzlaştırıldı; sözleşme belgesinin Agent 2 PR'ı bekleniyor.

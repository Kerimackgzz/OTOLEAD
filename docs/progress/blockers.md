# Blockers

## Aktif

| Blocked task | Beklenen çıktı | Sorumlu | En küçük geçici çözüm | Paralel iş |
|---|---|---|---|---|
| BACK-01 merge | PR #20'ye exact `AngleSharp` 1.8.2 ve son committe yeşil `Validate` | Agent 2 | Mevcut PR merge edilmez | COORD-03, rapor ve bağımsız mock çalışmalar |
| COORD-03 gerçek entegrasyonları | Agent 4 yorumu, Agent 2 `docs/api-contracts/v1.md` PR'ı, Agent 1 onayı | Agents 1, 2 ve 4 | v0 taslağına uyan DEMO adapter | Mock UI, mock LLM/source ve testler |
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

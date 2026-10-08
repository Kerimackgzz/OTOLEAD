# Project Status

- Son güncelleme: 2026-10-05
- Main commit: `72e73ba`
- MVP kilometre taşı: Sprint 1 — Mock Vertical Slice geliştirme aşaması

| Ajan | Aktif Issue | Durum | PR | Blokaj |
|---|---|---|---|---|
| Orchestrator | [#3 COORD-03](https://github.com/Kerimackgzz/OTOLEAD/issues/3) | Needs reconciled; contract PR pending | — | Agent 2 `v1.md` PR'ı |
| Backend | [#7 BACK-02](https://github.com/Kerimackgzz/OTOLEAD/issues/7) | BACK-01 merged; sıradaki iş hazır | [#20 merged](https://github.com/Kerimackgzz/OTOLEAD/pull/20) | Gerçek PostgreSQL migration testi CI'da eklenmeli |
| Frontend | [#5 FRONT-01](https://github.com/Kerimackgzz/OTOLEAD/issues/5) | DEMO PR zinciri incelemede | [#23](https://github.com/Kerimackgzz/OTOLEAD/pull/23), [#24](https://github.com/Kerimackgzz/OTOLEAD/pull/24), [#25](https://github.com/Kerimackgzz/OTOLEAD/pull/25) | Sıralı merge ve gerçek entegrasyon için API v1 |
| AI & Integration | [#6 AI-01](https://github.com/Kerimackgzz/OTOLEAD/issues/6) | Repo dışında yerel mock çalışma; PR açılmadı | — | Kodun ajan worktree'sine taşınması; canlı anahtar yok |

## Birleştirilmiş işler

- Repository seed: README, `.gitignore`, ortak proje/ajan belgeleri ve frontend referans görseli.
- [#16 COORD-01](https://github.com/Kerimackgzz/OTOLEAD/pull/16): mimari, veri modeli, güvenlik ve MVP kararları.
- [#17 COORD-02](https://github.com/Kerimackgzz/OTOLEAD/pull/17): Issue/PR şablonları, CODEOWNERS, Dependabot ve .NET CI.
- [#18 COORD-02](https://github.com/Kerimackgzz/OTOLEAD/pull/18): branch protection plan blokajı ve manuel CI merge kuralı.
- [#19 COORD-02](https://github.com/Kerimackgzz/OTOLEAD/pull/19): paralel worktree atamaları ve durum kaydı.
- [#22 COORD-03](https://github.com/Kerimackgzz/OTOLEAD/pull/22): güncel koordinasyon durumu, auth/API kararları ve blokajlar.
- [#20 BACK-01](https://github.com/Kerimackgzz/OTOLEAD/pull/20): .NET 10 solution, katmanlar, Identity cookie auth, Npgsql temeli ve testler. Birleşmiş `main` Validate başarılıdır.

## İnceleme bekleyen PR'ler

- [#23 FRONT-01](https://github.com/Kerimackgzz/OTOLEAD/pull/23): Razor kabuğu/tasarım sistemi; DEMO, CI ve Agent 1 incelemesi bekleniyor.
- [#24 FRONT-02](https://github.com/Kerimackgzz/OTOLEAD/pull/24): #23 üzerine yığılmış ürün/ICP DEMO akışı; #23 merge sonrasında incelenecek.
- [#25 FRONT-03](https://github.com/Kerimackgzz/OTOLEAD/pull/25): #24 üzerine yığılmış lead DEMO ekranı; #23 ve #24 merge sonrasında incelenecek.
- Agent 2'nin API v1 sözleşme PR'ı henüz açılmadı.

## Kırıcı sözleşme değişiklikleri

- Onay adayı: ICP onayı `proposalId` + opak `proposalVersion` + tam normalize profil gönderir; serbest `userEdits` kullanılmaz. Sürüm çakışması 409 döndürür.
- `/api/v1` altında cookie Identity kullanılır; yetkisiz/yasak API çağrıları yönlendirme yerine 401/403 döndürür.
- Agent 2/3 görüşleri ile Agent 4'ün mevcut şemaları #3'te kabul/red/ertele matrisiyle uzlaştırıldı. Agent 2 ayrı `feat/backend-contract-v1` PR'ında `docs/api-contracts/v1.md` yayımlayacaktır.
- `08_ILK_API_SOZLESMESI.md` hâlâ v0 taslağıdır; `v1.md` main'e birleşmeden gerçek entegrasyon başlamış sayılmaz.

## Sonraki entegrasyon kontrolü

- BACK-01 birleşti. FRONT-01, shared test setup istisnasıyla exact `AngleSharp` 1.8.2 ekleyerek PR açabilir.
- API v1 PR'ı; Agent 3/4 ihtiyaçlarının kabul/red/ertele tablosu, örnek JSON'lar ve başarılı CI olmadan birleştirilmeyecek.
- Frontend DEMO ekranları ve repo dışındaki AI mock kodu gerçek Backend–Frontend veya Backend–AI entegrasyonu değildir.
- Depo private kalır, GitHub Pro alınmaz. Branch protection yoktur; Agent 1 yalnızca başarılı `Validate` bulunan PR'ları manuel birleştirir.

# Project Status

- Son güncelleme: 2026-10-05
- Main commit: `b9d0c89`
- MVP kilometre taşı: Sprint 1 — Mock Vertical Slice geliştirme aşaması

| Ajan | Aktif Issue | Durum | PR | Blokaj |
|---|---|---|---|---|
| Orchestrator | [#3 COORD-03](https://github.com/Kerimackgzz/OTOLEAD/issues/3) | In progress | — | Agent 4 sözleşme yorumu ve Agent 2 `v1.md` PR'ı |
| Backend | [#4 BACK-01](https://github.com/Kerimackgzz/OTOLEAD/issues/4) | Review changes requested | [#20](https://github.com/Kerimackgzz/OTOLEAD/pull/20) | Ortak test projesine exact `AngleSharp` 1.8.2 ve yeniden CI |
| Frontend | [#5 FRONT-01](https://github.com/Kerimackgzz/OTOLEAD/issues/5) | Yerelde DEMO hazır; PR açılmadı | — | BACK-01 merge; gerçek entegrasyon için API v1 |
| AI & Integration | [#6 AI-01](https://github.com/Kerimackgzz/OTOLEAD/issues/6) | Repo dışında yerel mock çalışma; PR açılmadı | — | Kodun ajan worktree'sine taşınması; canlı anahtar yok |

## Birleştirilmiş işler

- Repository seed: README, `.gitignore`, ortak proje/ajan belgeleri ve frontend referans görseli.
- [#16 COORD-01](https://github.com/Kerimackgzz/OTOLEAD/pull/16): mimari, veri modeli, güvenlik ve MVP kararları.
- [#17 COORD-02](https://github.com/Kerimackgzz/OTOLEAD/pull/17): Issue/PR şablonları, CODEOWNERS, Dependabot ve .NET CI.
- [#18 COORD-02](https://github.com/Kerimackgzz/OTOLEAD/pull/18): branch protection plan blokajı ve manuel CI merge kuralı.
- [#19 COORD-02](https://github.com/Kerimackgzz/OTOLEAD/pull/19): paralel worktree atamaları ve durum kaydı.

## İnceleme bekleyen PR'ler

- [#20 BACK-01](https://github.com/Kerimackgzz/OTOLEAD/pull/20): mimari, dosya sahipliği, cookie güvenliği ve 14 test incelendi. İlk CI yeşil; Agent 1 ortak Frontend test bağımlılığı düzeltmesi ve yeni `Validate` istemiştir. Henüz merge edilmedi.

## Kırıcı sözleşme değişiklikleri

- Onay adayı: ICP onayı `proposalId` + opak `proposalVersion` + tam normalize profil gönderir; serbest `userEdits` kullanılmaz. Sürüm çakışması 409 döndürür.
- `/api/v1` altında cookie Identity kullanılır; yetkisiz/yasak API çağrıları yönlendirme yerine 401/403 döndürür.
- Agent 2 ve Agent 3 görüşleri #3'te uzlaştırıldı. Agent 4 girdi verdiğinde Agent 2 ayrı `feat/backend-contract-v1` PR'ında `docs/api-contracts/v1.md` yayımlayacaktır.
- `08_ILK_API_SOZLESMESI.md` hâlâ v0 taslağıdır; `v1.md` main'e birleşmeden gerçek entegrasyon başlamış sayılmaz.

## Sonraki entegrasyon kontrolü

- PR #20 yalnızca talep edilen paket düzeltmesi ve o committe başarılı `Validate` sonrasında manuel birleştirilecek.
- API v1 PR'ı; Agent 3/4 ihtiyaçlarının kabul/red/ertele tablosu, örnek JSON'lar ve başarılı CI olmadan birleştirilmeyecek.
- Frontend DEMO ekranları ve repo dışındaki AI mock kodu gerçek Backend–Frontend veya Backend–AI entegrasyonu değildir.
- Depo private kalır, GitHub Pro alınmaz. Branch protection yoktur; Agent 1 yalnızca başarılı `Validate` bulunan PR'ları manuel birleştirir.

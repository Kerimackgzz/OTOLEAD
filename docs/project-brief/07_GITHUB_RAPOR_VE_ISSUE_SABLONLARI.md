# GitHub Issue / PR / rapor şablonları

Aşağıdaki blokları `.github/ISSUE_TEMPLATE/`, `.github/pull_request_template.md` ve ilgili `docs/agents/` dosyalarına uyarlayarak yerleştir.

## Issue şablonu

```markdown
# [MODÜL] Kısa görev adı
- Sorumlu ajan:
- Öncelik: P0 / P1 / P2
- İlgili sprint:
- Bağımlı Issues:
- Sahip olunan dosyalar:

## Amaç
## Uygulanacak adımlar
## API/DTO etkisi
## Kabul kriterleri
- [ ] Davranış gerçekleşiyor
- [ ] Gerekli testler çalışıyor
- [ ] Rapor güncellendi

## Riskler / blokajlar
```

## PR şablonu

```markdown
# Değişiklik özeti
Closes #ISSUE_NUMARASI

## Kapsam ve değişen dosyalar
## API / DB / prompt sürüm değişiklikleri
## Mock / gerçek entegrasyon durumu
## Testler ve sonuçları
## Güvenlik / veri erişimi etkisi
## Diğer ajanlar için yapılacaklar
## Risk ve geri alma planı
```

## Ajan ilerleme raporu (`docs/agents/{agent}.md`)

```markdown
# Agent Report
- Agent:
- Tarih:
- Issue:
- Branch / PR:
- Son okunan main commit:

## Tamamlanan işler
## Değişen dosyalar
## Teknik kararlar
## Paylaşılan API/DTO değişiklikleri
## Mock / gerçek kaynak durumu
## Çalıştırılan testler ve sonuçları
## Blokajlar ve sorumlu ajan
## Sıradaki bağımsız görev
## Diğer ajanlara bildirimler
```

## Ortak durum (`docs/progress/current-status.md`)

```markdown
# Project Status
- Son güncelleme:
- Main commit:
- MVP kilometre taşı:

| Ajan | Aktif Issue | Durum | PR | Blokaj |
|---|---|---|---|---|
| Orchestrator | | | | |
| Backend | | | | |
| Frontend | | | | |
| AI & Integration | | | | |

## Birleştirilmiş işler
## İnceleme bekleyen PR'ler
## Kırıcı sözleşme değişiklikleri
## Sonraki entegrasyon kontrolü
```

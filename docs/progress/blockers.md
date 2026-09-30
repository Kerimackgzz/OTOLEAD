# Blockers

## Aktif

| Blocked task | Beklenen çıktı | Sorumlu | En küçük geçici çözüm | Paralel iş |
|---|---|---|---|---|
| COORD-02 `main` branch protection | GitHub Pro yükseltmesi veya deponun public yapılması kararı | Proje sahibi | Depo private kalır; Agent 1 yalnızca başarılı `Validate` sonrası merge eder | COORD-03 ve ajan başlangıç işleri |
| COORD-03 gerçek entegrasyonları | Agent 2 DTO teklifi, Agent 3/4 tüketici yorumu, Agent 1 onayı | Agents 1–4 | v0 taslağına uyan mock adapter | İskelet, mock UI, mock LLM/source |
| Canlı LLM/platform çağrıları | Sağlayıcı seçimi, anahtar ve izinli API erişimi | Proje sahibi + Agent 4 | Açıkça işaretli deterministik mock | Şema, validator ve hata testleri |
| Yerel PostgreSQL entegrasyon testi | Docker veya yerel PostgreSQL | Ortam | GitHub Actions PostgreSQL service | Birim/mimari testler |

## Çözülen

- GitHub CLI erişimi: 2.102.0 kullanıcı-local kuruldu ve `Kerimackgzz` hesabıyla doğrulandı.
- Boş remote: `main` seed commit `bec8d1d` ile oluşturuldu.
- GitHub Actions CI: `Validate` kontrolü `main` üzerinde geçti. Branch protection ayrı plan kısıtı nedeniyle aktiftir denemez.


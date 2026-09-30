# İlk sprint — herkes aynı anda başlasın

## Başlangıç hedefi

Mock verilerle uçtan uca çalışan bir ilk dikey kesit: ürün oluşturma → AI veya mock ICP önerisi → kullanıcı onayı → mock aday havuzu → kural filtre → AI alt analiz → backend 0–100 skor → açıklamalı sonuç listesi. Gerçek platform entegrasyonu ayrı yetki/erişim kontrolünden sonra gelecek.

| Issue önerisi | Ajan | Hemen yapılabilir mi? | Çıktı |
|---|---|---|---|
| COORD-01 Mimari kararlar + MVP sınırı | 1 | Evet | `docs/architecture/overview.md` |
| COORD-02 GitHub Issue/PR şablonları, CI | 1 | Evet | `.github/` + build/test workflow |
| COORD-03 DTO/API v1 mutabakatı | 1 + 2 (3/4 yorum) | Kısa erken koordinasyon | `docs/api-contracts/v1.md` |
| BACK-01 Solution/EF temel kurulum | 2 | Evet | `.sln`, Domain/Application/Web/Infrastructure |
| BACK-02 Product/Campaign CRUD | 2 | Evet, şema taslağıyla | Entity, migration, API, test |
| BACK-03 ICP/Lead DTO ve kayıt servisleri | 2 | Taslak sözleşmeyle başlar | Endpoint, test |
| FRONT-01 Razor layout + tasarım sistemi | 3 | Evet | Layout, CSS, navigasyon |
| FRONT-02 Ürün/ICP formu (mock) | 3 | Evet | Form, onay, durum ekranları |
| FRONT-03 Lead listesi (mock) | 3 | Evet | Skor sırası, filtre ve detay |
| AI-01 LLM interface + mock provider | 4 | Evet | Adapter, test |
| AI-02 ICP prompt + JSON schema | 4 | Evet | Prompt v1, validator, test |
| AI-03 MockCandidateSource + source interface | 4 | Evet | Kaynak adaptörü, fixture |
| INTEG-01 Gerçek ICP API bağlantısı | 2+4 | DTO v1 ve backend endpoint gerekir | AI'nin backend'e bağlanması |
| INTEG-02 Frontend gerçek veri bağlantısı | 2+3 | DTO v1 ve backend endpoint gerekir | Mock'tan gerçek API'ye geçiş |
| INTEG-03 Uçtan uca smoke test | 1 koordineli | Birleşmiş v1 dikey kesit gerekir | Test ve rapor |

## Uygulama sırası

**Dalga A — paralel:** COORD-01/02, BACK-01/02, FRONT-01/02/03, AI-01/02/03.

**Erken anlaşma:** COORD-03'ü uzun tasarım toplantısına çevirmeden DTO alanları + API istek/yanıtlarını v1 olarak sabitle.

**Dalga B — bağımlı entegrasyon:** BACK-03, INTEG-01/02 ilgili kısımları hazır oldukça başlar. Entegrasyon dışında kalan test/UX/prompt işleri devam eder.

**Dalga C — birleştirme:** CI → Agent 1 review → çatışmaların çözülmesi → main üzerinde smoke test.

## İlk sprint için kabul kriterleri

- Dört ajan kendi branch ve rapor dosyasıyla çalışıyor.
- Ürün ve kampanya oluşturulabiliyor.
- ICP önerisi (gerçek LLM varsa gerçek; yoksa mock olduğu belirtilen çıktı) kullanıcı tarafından düzenlenip onaylanabiliyor.
- Mock adaylar listelenip ön filtrelenebiliyor.
- Skor backend tarafından 0–100 hesaplanabiliyor ve kategori atanıyor.
- Skor yüksekten düşüğe sıralanıyor, gerekçe ve güven bilgisi gösteriliyor.
- Hangi özelliklerin DEMO, hangilerinin gerçek entegrasyon olduğu görünür.
- Temel testlerin sonuçları kayıtlı, rapor ve Issues güncel.

## Takip eden sprintlere dağıtılacak işler

- Gerçek ve izinli kaynak adaptörü + araştırma işleri.
- AI bağlam/kanıt analizi, maliyet sınırı ve deduplikasyon.
- Lead ve mesaj geri bildirimlerinin kalıcı kaydı, prompt versiyonlama ve tercih hafızası.
- Kişiselleştirilmiş satış mesajı taslağı; insan onaylı kullanım.
- Benzer lead bulma, CSV, CRM ve ek mecralar.

# Güvenlik ve Veri Koruma Kararları

## Yetkilendirme

- Varsayılan politika kimliği doğrulanmış kullanıcı gerektirir; anonim erişime yalnızca giriş/kayıt ve sağlık kontrolü açıktır.
- Product, Campaign, ResearchJob ve CampaignLead sorguları kaynak sahibi kullanıcıyla birlikte filtrelenir.
- Kampanya bağlamı olmayan lead detay uçları kullanılmaz; route ve servis katmanı sahipliği yeniden doğrular.
- Başka kullanıcıya ait kaynağın varlığını açığa çıkarmamak için erişilemeyen kaynaklar `404` olarak döndürülebilir.

## Gizli bilgiler

- LLM/platform anahtarları environment variable, .NET user-secrets veya üretim secret store üzerinden sağlanır.
- Anahtar, token, bağlantı parolası ve kişisel müşteri verisi Git'e, loglara veya ajan raporlarına yazılmaz.
- GitHub Actions sırları yalnızca ihtiyaç duyan job'a aktarılır; fork kaynaklı PR'larda canlı entegrasyon çalıştırılmaz.

## Veri minimizasyonu

- Yalnızca izinli ve iş amacıyla gerekli açık kaynak referansları işlenir.
- Yetkisiz scraping, erişim engeli aşma, kimlik tahmini ve otomatik toplu mesaj gönderme uygulanmaz.
- Kanıt kaydı kaynak türü, URL, kısa özet ve gözlem zamanı ile sınırlıdır; ham konuşma varsayılan değildir.
- `isMock` ve kaynak türü kullanıcı arayüzünde görünür; tahmin edilen bilgi doğrulanmış gerçek gibi saklanmaz.

## Uygulama güvenliği

- MVC form işlemleri antiforgery koruması kullanır; API cookie kimliğinde CSRF stratejisi ayrıca test edilir.
- Girdi doğrulama Application katmanında, çıktı kodlama Razor varsayılanlarıyla yapılır.
- ProblemDetails kullanıcıya iç exception, SQL veya sağlayıcı gizli bilgisini sızdırmaz.
- Bağımlılık güncellemeleri ve güvenlik uyarıları CI/Dependabot üzerinden görünür kılınır.

## İlk tehdit kontrol listesi

- IDOR: kampanya ve lead sahiplik testleri.
- Prompt injection: kaynak metni talimat değil veri olarak sınırlandırılır; sağlayıcı prompt sınırları versiyonlanır.
- Veri sızıntısı: log redaksiyonu ve API response DTO testleri.
- Maliyet/DoS: LLM zaman aşımı, iptal, token/iş limiti ve kullanıcı başına araştırma kotası genişleme noktasıdır.
- SSRF: kaynak URL'leri sunucu tarafından serbestçe fetch edilmez; adaptör allowlist/policy uygular.


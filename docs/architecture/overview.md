# LeadDiscovery Mimari Genel Bakış

## Amaç ve sınır

LeadDiscovery, kullanıcının ürününü tanımlamasından açıklanabilir lead skoruna kadar uzanan akışı yöneten sektör bağımsız bir ASP.NET Core uygulamasıdır. Sprint 1, yalnızca açıkça DEMO olarak işaretlenen mock LLM ve aday kaynaklarıyla çalışan dikey kesiti teslim eder. Canlı platform araştırması, mesaj üretimi, benzer lead ve CSV sonraki sprintlerdedir.

## Çözüm yapısı

```text
LeadDiscovery.sln
├── LeadDiscovery.Domain
├── LeadDiscovery.Application
├── LeadDiscovery.Infrastructure
├── LeadDiscovery.Web
└── LeadDiscovery.Tests
```

- `Domain`: Entity, value object, enum ve saf iş kuralları; başka projeye bağımlı değildir.
- `Application`: Use-case servisleri, DTO'lar, doğrulama ve sağlayıcı sözleşmeleri; yalnızca Domain'e bağımlıdır.
- `Infrastructure`: EF Core/PostgreSQL, Identity, LLM, veri kaynağı ve arka plan işi uygulamaları; Application sözleşmelerini uygular.
- `Web`: MVC/Razor ve `/api/v1` controller'ları; iş mantığı içermez. Infrastructure yalnızca composition root üzerinden bağlanır.
- `Tests`: Birim, mimari, API ve PostgreSQL entegrasyon testleri.

## Ana bileşen sınırları

| Bileşen | Sorumluluk | Sahip |
|---|---|---|
| Product/Campaign | Kullanıcının ürünü ve araştırma hedefi | Agent 2 |
| ICP | Öneri, kullanıcı düzenlemesi, onay ve revizyon | Agent 2 + Agent 4 |
| Candidate source | İzinli kaynak veya açıkça işaretli mock aday üretimi | Agent 4 |
| Prefilter | Ucuz ve deterministik eleme/inceleme kararı | Agent 2 |
| Lead analysis | Bağlamsal değerlendirme, kanıt ve belirsizlik | Agent 4 |
| Scoring | 0–100 toplam, kategori ve ağırlıklı alt skorlar | Agent 2 |
| Razor UI | Ürün/ICP akışı, filtreli liste ve lead detayı | Agent 3 |
| Governance | Mimari, CI, sözleşme koordinasyonu ve PR inceleme | Agent 1 |

## Bağımlılık yönü

```text
Web ───────► Application ───────► Domain
  │                 ▲
  └── composition ──┴── Infrastructure
```

Domain veya Application; EF Core, Npgsql, MVC, belirli LLM SDK'sı ya da platform istemcisi bilmez. Sağlayıcılar `ILlmProvider`, `ICandidateSource`, `IResearchJobRunner` gibi Application arayüzleri üzerinden sisteme girer.

## Sprint 1 veri akışı

1. Yetkili kullanıcı ürün ve kampanya oluşturur.
2. ICP servisi mock LLM'den şemaya uygun öneri alır; yanıt `isMock=true` ve sürüm bilgisiyle saklanır.
3. Kullanıcı öneriyi düzenleyip tam normalize profil olarak onaylar.
4. Araştırma işi mock aday kaynağını çalıştırır; kaynak kimliğiyle lead eşleştirilir.
5. Ön filtre her kampanya lead'i için `Included`, `Excluded` veya `NeedsReview` kararı verir.
6. Analiz servisi kanıt ve belirsizlikleri üretir; skor servisi toplam skoru ve kategoriyi deterministik hesaplar.
7. UI, lead'leri azalan skorda listeler; filtreleri, açıklamayı, güveni ve DEMO rozetini gösterir.

## Çalışma zamanı kararları

- Kimlik doğrulama ASP.NET Core Identity cookie akışıyla başlar.
- Veri sağlayıcısı Npgsql/EF Core'dur; geliştirme veya testte farklı sağlayıcı kullanımı üretim davranışı sayılmaz.
- Araştırma işi Sprint 1'de uygulama içi `BackgroundService` kuyruğuyla yürür. Kalıcı/dağıtık iş gereksinimi ortaya çıkarsa Hangfire ayrı kararla değerlendirilir.
- JSON enum'ları değişmez İngilizce anahtarlar, tarihler UTC ISO 8601, kimlikler GUID olarak taşınır.
- API hataları RFC 7807 `ProblemDetails`; koleksiyonlar standart sayfalama zarfı döndürür.

## Gözlemlenebilirlik

- Her araştırma işinde correlation/job kimliği, durum, başlangıç/bitiş zamanı ve güvenli hata kodu tutulur.
- Loglarda API anahtarı, ham kişisel içerik veya gereksiz kullanıcı girdisi bulunmaz.
- LLM işlemleri sağlayıcı/model, prompt sürümü, süre ve mock/gerçek bilgisiyle izlenir; prompt veya gizli anahtar loglanmaz.


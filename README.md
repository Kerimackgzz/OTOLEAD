# OTOLEAD — LeadDiscovery

AI destekli, sektör bağımsız müşteri keşfi ve uygunluk skorlama platformu.

## Durum

Repository başlangıç aşamasındadır. Sprint 1 hedefi; mock verilerle ürün ve kampanya oluşturma, ICP önerisi/onayı, aday araştırması, ön filtreleme, analiz, backend skoru ve açıklamalı sonuç listesi içeren test edilebilir bir dikey kesittir.

Mock sağlayıcılar ve DEMO verileri gerçek platform veya canlı LLM entegrasyonu olarak sunulmaz.

## Teknoloji ve mimari

- .NET 10 LTS ve ASP.NET Core MVC/Razor
- Katmanlı modüler monolit: Web → Application → Domain
- EF Core ve PostgreSQL
- Değiştirilebilir LLM ve veri kaynağı adaptörleri
- GitHub Issues, ayrı branch/PR ve ajan ilerleme raporlarıyla sözleşme güdümlü paralel geliştirme

Bağlayıcı proje belgeleri [`docs/project-brief`](docs/project-brief/) altında, tasarım referansı [`docs/design/referans_gorsel.png`](docs/design/referans_gorsel.png) konumundadır.

## Güvenlik ve veri kullanımı

Yetkisiz scraping, erişim engeli aşma, gizli anahtarların repoya yazılması ve izinsiz toplu mesaj gönderimi kapsam dışıdır. Canlı entegrasyonlar yalnızca izinli API ve veri kaynaklarıyla eklenir.


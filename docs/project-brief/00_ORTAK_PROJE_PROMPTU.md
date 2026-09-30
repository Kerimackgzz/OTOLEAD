# PROJE PROMPTU: AI Destekli Lead Discovery & Scoring Platform

## 1. Projenin tanımı ve amacı

ASP.NET Core MVC mimarisi kullanarak yapay zekâ destekli, profesyonel bir müşteri bulma ve değerlendirme platformu geliştir.

Platformun temel amacı, kullanıcının sattığı ürün veya hizmeti analiz ederek bu ürün için uygun potansiyel müşterileri tespit etmek, çeşitli veri kaynaklarında araştırma yapmak, adayları değerlendirmek ve satış potansiyellerine göre sıralamaktır.

Sistem yalnızca anahtar kelimelerle çalışan basit bir arama motoru olmamalıdır. Yapay zekâ, adayın ürünle ne kadar ilgili olduğunu, satın alma niyetini ve ihtiyacını bağlamsal olarak değerlendirebilmelidir.

Platformun temel iş akışı:

**Ürün girdisi → ICP oluşturma → Mecra seçimi → AI aday araştırması → Ön filtreleme → AI analizi → Uygunluk skoru → Sonuç listesi → Geri bildirim ve öğrenme → Benzer lead bulma ve dışa aktarma.**

Yazılım herhangi bir sektöre bağlı olmamalıdır. Fintech, e-ticaret, SaaS, teknoloji, lojistik ve diğer sektörlerde kullanılabilecek şekilde geliştirilmelidir.

Örnek senaryolarda İngiltere pazarına yönelik bir fintech ürünü kullanılabilir.

---

## 2. Teknoloji ve yazılım mimarisi

Temel teknolojiler:

- Backend: ASP.NET Core MVC, C#.
- ORM: Entity Framework Core.
- Veritabanı: PostgreSQL.
- Frontend: Razor Views, HTML, CSS ve JavaScript.
- Arayüz: Bootstrap veya ihtiyaç duyulan yerlerde Tailwind CSS.
- AI entegrasyonu: API üzerinden erişilebilen, değiştirilebilir LLM sağlayıcıları.
- Sürüm kontrolü: Git ve GitHub.
- Arka plan işlemleri: ASP.NET Core BackgroundService veya Hangfire.
- API: RESTful endpoint yapısı.

**Mimari yaklaşım**

Katmanlı mimari ve SOLID prensipleri kullanılmalıdır.

Önerilen çözüm yapısı:

```text
LeadDiscovery/
│
├── LeadDiscovery.Web
│   ├── Controllers/
│   ├── Views/
│   ├── ViewModels/
│   └── wwwroot/
│
├── LeadDiscovery.Application
│   ├── Interfaces/
│   ├── Services/
│   ├── DTOs/
│   └── Validators/
│
├── LeadDiscovery.Domain
│   ├── Entities/
│   ├── Enums/
│   └── Rules/
│
├── LeadDiscovery.Infrastructure
│   ├── Persistence/
│   ├── AI/
│   ├── Integrations/
│   └── BackgroundJobs/
│
├── LeadDiscovery.Tests
│
├── docs/
│   ├── architecture/
│   ├── api-contracts/
│   ├── agents/
│   └── progress/
│
└── README.md
```

Controller içerisinde iş mantığı bulunmamalıdır. Controller yalnızca HTTP isteklerini karşılamalı, gerekli servisleri çağırmalı ve sonuçları kullanıcıya sunmalıdır.

AI servisleri, platform entegrasyonları ve skor hesaplama mekanizması birbirinden bağımsız geliştirilmeli, böylece gelecekte herhangi bir bileşen değiştirilebilmelidir.

---

# 3. Uygulamanın 10 temel aşaması

## Aşama 1 — Ürün girdisi ve hedef tanımlama

Kullanıcı uygulamada yeni bir ürün veya kampanya oluşturabilmelidir.

Bu aşamada aşağıdaki bilgiler alınmalıdır:

- Ürün veya hizmet adı.
- Ürün açıklaması.
- Ürünün çözdüğü problem.
- Hedef ülke ve bölge.
- Fiyat aralığı.
- B2B veya B2C satış modeli.
- Varsa hedeflenen sektörler.
- Ek açıklamalar ve kullanıcı tercihleri.

Bütün alanlar zorunlu olmamalıdır. Yapay zekâ, eksik bilgileri belirleyerek kullanıcıya gerekli önerileri sunabilmelidir.

Kullanıcının oluşturduğu ürünler ve kampanyalar veritabanında saklanmalı ve sonradan düzenlenebilmelidir.

## Aşama 2 — AI ile otomatik ICP oluşturma

Kullanıcının ürün bilgilerini analiz ederek Ideal Customer Profile (ICP) oluştur.

Sistem şu özellikleri otomatik önermelidir:

- Hedef sektör ve alt sektör.
- Şirket türü ve büyüklüğü.
- Hedef ülke.
- Karar verici pozisyonlar.
- Potansiyel müşteri özellikleri.
- İlgi alanları.
- Pozitif anahtar kelimeler.
- Negatif anahtar kelimeler.
- Olası ihtiyaç ve satın alma sinyalleri.

B2B ve B2C ürünlerin farklı ICP özelliklerine sahip olduğunu dikkate al.

**Hibrit filtreleme sistemi**

Kullanıcıya iki seçenek sun:

1. AI ile otomatik ICP oluşturma.
2. Filtreleri manuel olarak belirleme.

Bu iki seçenek birlikte kullanılabilmelidir.

AI önerileri kullanıcı tarafından silinebilmeli, düzenlenebilmeli ve yeni kriterlerle genişletilebilmelidir.

AI'nin önerdiği bütün filtreler uygulanmadan önce kullanıcıya gösterilmeli ve onaylanmalıdır.

## Aşama 3 — Mecra seçimi ve aday havuzunun oluşturulması

AI, ürün ve ICP özelliklerini değerlendirerek en uygun müşteri bulma mecralarını önermelidir.

Örnek veri kaynakları:

- LinkedIn.
- Reddit.
- Şirket web siteleri.
- Sektörel forumlar.
- İzin verilen diğer platformlar.

Örneğin bir B2B yazılım için LinkedIn ve şirket web siteleri; bireysel kullanıcılara yönelik bir fintech ürünü için uygun tüketici toplulukları önerilebilir.

**Aday araştırması AI tarafından yapılmalıdır.**

Sistem, kullanıcının onayladığı platformlarda ICP'ye göre uygun profilleri, şirketleri ve ilgili konuşmaları araştırmalıdır.

Bunun için:

- Yapılandırılmış platform araması.
- Anahtar kelime araması.
- Anlamsal arama.
- AI destekli sorgu oluşturma.
- İzin verilen API ve veri kaynakları.

birlikte kullanılabilir.

AI adayları bulmalı, tekrar eden kayıtları tespit etmeli ve her adayın kaynak bilgisini saklamalıdır.

Veri toplama yalnızca ilgili platformların kullanım şartlarının ve geçerli veri koruma kurallarının izin verdiği yöntemlerle gerçekleştirilmelidir. Yetkisiz scraping, erişim engellerini aşma ve izinsiz toplu mesaj gönderme uygulanmamalıdır.

LinkedIn ilk entegrasyonlardan biri olabilir ancak sistemin mimarisi yalnızca LinkedIn'e bağımlı olmamalıdır.

## Aşama 4 — Kural bazlı ön filtreleme

AI analizinden önce düşük maliyetli bir ön filtreleme mekanizması kullanılmalıdır.

Filtreleme kriterleri:

- Lokasyon.
- Sektör.
- Şirket büyüklüğü.
- Pozisyon.
- Anahtar kelimeler.
- Negatif anahtar kelimeler.
- Son aktivite tarihi.
- Temel ICP uygunluğu.

Açıkça hedef dışı olan adaylar elenmelidir.

Ancak eksik veri nedeniyle kesin karar verilemeyen adaylar doğrudan elenmemeli, ayrıca incelenmek üzere işaretlenmelidir.

Ön filtreleme kuralları kullanıcı tarafından düzenlenebilmelidir.

## Aşama 5 — AI analiz katmanı

Ön filtrelemeden geçen adaylar LLM tarafından değerlendirilmelidir.

AI, izin verilen kaynaklardan elde edilen profil ve içerik bilgilerini bağlamsal olarak analiz etmelidir.

Analiz kriterleri:

- Satın alma niyeti.
- İhtiyaç sinyali.
- Ürün ve problem eşleşmesi.
- Şirket veya kişi uyumu.
- B2B adaylarda karar verme yetkisi.
- Fiyat uyumu.
- İlgi alanı.
- Aktivite.
- Satın alma zamanlaması.

Örneğin bir kişinin dijital banka kartları hakkında araştırma yapması, bir fintech ürünü açısından ilgili bir sinyal olabilir.

Ancak AI, yalnızca kişinin bir konu hakkında konuşmasından kesin bir satın alma kararı verdiği sonucunu çıkarmamalıdır.

Her değerlendirme erişilebilir kaynaklara dayandırılmalı, doğrulanamayan bilgiler açıkça belirtilmelidir.

## Aşama 6 — Uygunluk skoru

Her aday için 0–100 arasında bir uygunluk skoru oluşturulmalıdır.

Örnek B2C skor ağırlıkları:

| Kriter | Ağırlık |
|---|---:|
| Satın alma niyeti | %35 |
| Ürün / özellik uyumu | %20 |
| Fiyat uyumu | %20 |
| Aktivite | %15 |
| İlgi alanı uyumu | %10 |

B2B senaryolarda karar verme yetkisi ve şirket uyumu gibi ek kriterler kullanılmalıdır.

Ağırlıklar kullanıcı tarafından düzenlenebilir ve ürün türüne göre değişebilir olmalıdır.

**Skor kategorileri:**

- 81–100: Sıcak Lead.
- 61–80: Ilık Lead.
- 41–60: Potansiyel Lead.
- 21–40: Soğuk Lead.
- 0–20: Hedef Dışı.

Ayrıca skorun yanında bir güven düzeyi bulunmalıdır. Güven düzeyi, kaynakların kalitesini ve analizin ne kadar sağlam veriye dayandığını göstermelidir.

Her aday için AI tarafından şu açıklamalar üretilmelidir:

- Neden bu skoru aldı?
- En güçlü uygunluk sinyali nedir?
- Hangi kriterlerden puan kaybetti?
- Hangi bilgiler eksik?

## Aşama 7 — Sonuç listesi ve aday detayları

Adaylar varsayılan olarak en yüksek uygunluk skorundan en düşük skora doğru sıralanmalıdır.

Ana sonuç ekranı üç bölüme ayrılmalıdır:

**Sol panel: Filtreler**

Skor aralığı, sektör, platform, lokasyon, lead kategorisi ve diğer filtreler burada bulunmalıdır.

**Orta panel: Aday listesi**

Tabloda şu bilgiler yer almalıdır:

- Aday veya şirket adı.
- Kaynak platform.
- Skor.
- Lead kategorisi.
- Ana ihtiyaç sinyali.
- AI analiz özeti.

**Sağ panel: Aday detayları**

Seçilen adayın detaylı analizi, alt skorları, kaynak bilgileri ve AI tarafından oluşturulan açıklamalar sunulmalıdır.

Arayüz kullanıcıyı gereksiz bilgiyle yormamalıdır. Ayrıntılar yalnızca ilgili kayıt seçildiğinde gösterilmelidir.

## Aşama 8 — Geri bildirim ve öğrenme

Kullanıcı her adayı iyi veya kötü olarak değerlendirebilmelidir.

Değerlendirme yapıldığında sistem nedenini de sormalıdır.

Örneğin:

- Gerçekten ilgili.
- Yanlış sektör.
- Yanlış pozisyon.
- Fiyat uyumsuzluğu.
- Satın alma niyeti düşük.
- Çok uygun müşteri.
- Diğer.

Kullanıcı serbest metinle de açıklama girebilmelidir.

Geri bildirimler veritabanında kullanıcı ve kampanya bazında saklanmalıdır.

Sistem bu verilerden yararlanarak:

- Kullanıcı tercih profilini güncellemeli.
- Sonraki ICP önerilerini iyileştirmeli.
- Skor ağırlıklarını optimize etmeli.
- AI değerlendirme promptlarını geliştirmelidir.

Skor ağırlıklarındaki önemli değişiklikler izlenebilir ve geri alınabilir olmalıdır.

İlk sürümde fine-tuning yerine tercih hafızası ve prompt versiyonlama kullanılmalıdır.

## Aşama 9 — AI satış mesajları ve benzer lead bulma

AI, seçilen aday için kişiselleştirilmiş bir satış mesajı taslağı oluşturabilmelidir.

Mesaj adayın ihtiyacına, ürün özelliklerine ve elde bulunan ilgili verilere dayanmalıdır.

Kullanıcı mesajın:

- Tonunu.
- Uzunluğunu.
- Dilini.
- Resmiyet seviyesini.

değiştirebilmelidir.

Mesajlar iyi veya kötü olarak değerlendirilebilmeli ve nedenleri kaydedilmelidir.

Örnek geri bildirimler:

- Fazla satış odaklı.
- Fazla uzun.
- Çok genel.
- Kişiselleştirme zayıf.
- Doğal ve samimi.
- İkna edici.

Bu değerlendirmeler yeni mesajlarda kullanıcının tercih ettiği yazım tarzının uygulanmasını sağlamalıdır.

Ayrıca **Benzer Lead Bul** özelliği bulunmalıdır.

Kullanıcı başarılı bulduğu bir adayı seçtiğinde sistem, bu adayın özelliklerinden hareketle benzer yeni adaylar araştırmalıdır.

Mesajlar varsayılan olarak taslak halinde hazırlanmalı, otomatik olarak gönderilmemelidir.

## Aşama 10 — Dışa aktarma ve entegrasyon

Kullanıcı sonuç listesini CSV formatında indirebilmelidir.

Dışa aktarılan bilgiler:

- Aday bilgisi.
- Kaynak.
- Skor.
- Lead kategorisi.
- AI analiz özeti.
- İhtiyaç sinyalleri.
- Hazırlanan mesaj taslağı.

olmalıdır.

İlerleyen sürümlerde HubSpot, Salesforce ve Pipedrive entegrasyonları eklenebilmelidir.

CRM entegrasyonları için ayrı bir servis katmanı kullanılmalıdır.

---

# 4. Arayüz ve tasarım kuralları

Uygulama profesyonel bir B2B SaaS ürünü gibi tasarlanmalıdır.

**Kesinlikle istemediğim tasarım özellikleri:**

- Yapay zekâ logoları veya robot simgeleri.
- AI tarafından oluşturulmuş izlenimi veren jenerik tasarımlar.
- Gereksiz gradient kullanımı.
- Neon renkler ve abartılı gölgeler.
- Sürekli hareket eden animasyonlar.
- Her ekranı dolduran büyük kartlar.
- Gereksiz dashboard grafikleri.
- İşlevsiz dekoratif butonlar.
- Birbirinin aynısı sayfa şablonları.

**İstediğim tasarım özellikleri:**

- Sade, modern ve profesyonel.
- Açık ve koyu tema desteği.
- Tutarlı tipografi.
- Belirgin görsel hiyerarşi.
- Kolay anlaşılabilir navigasyon.
- İşlevsel tablolar.
- Anlaşılır formlar.
- Düzenlenebilir filtre alanları.
- Responsive tasarım.
- Erişilebilir form ve kontrol bileşenleri.

Görsel dili oluştururken Linear, Stripe Dashboard ve GitHub gibi profesyonel yazılım ürünlerinin sadelik anlayışı referans alınabilir. Bu ürünlerin tasarımları doğrudan kopyalanmamalıdır.

Ekranlar kullanıcının yapmak istediği işe göre tasarlanmalıdır.

Kullanıcı yeni bir kampanya oluşturmak, sonuçları incelemek ve geri bildirim vermek için gereksiz sayfalar arasında dolaşmamalıdır.

# 5. Dört ajanlı, eş zamanlı geliştirme ve GitHub iletişimi

Proje dört ayrı geliştirme oturumunda, dört ayrı Git worktree/çalışma klasöründe, aynı GitHub deposuna bağlı yürütülecektir. Tüm ajanlar en baştan çalışmaya başlayabilir; yalnızca başka bir ajanın tamamlanmış çıktısına kesin olarak bağımlı görevler bekler. Bağımsız görevler ve onaylı sözleşmeler üzerinden mock verilerle geliştirme paralel sürer.

- **Agent 1 — Orchestrator:** Mimari, Issue/PR planlaması, paylaşılan sözleşmelerin koordinasyonu, kod incelemesi, birleştirme ve kalite kontrolü. Büyük özellikleri diğer ajanların yerine uygulamaz.
- **Agent 2 — Backend:** ASP.NET Core MVC, Domain/Application katmanlarının sahibi, PostgreSQL/EF Core, servisler, yetkilendirme, filtreleme, skor formülü, kayıt ve API uçları.
- **Agent 3 — Frontend:** Razor Views, ViewModels, wwwroot, kullanıcı deneyimi, filtrelenebilir lead listesi, görsel skor açıklamaları, formlar ve geri bildirim ekranları.
- **Agent 4 — AI & Integrations:** LLM sağlayıcısı, ICP, mecra önerisi, AI sorguları, aday arama kaynak adaptörleri, AI bağlam analizi, satış mesajları, tercih hafızasını tüketme, benzer lead araştırması ve AI/entegrasyon testleri. AI'ye girdi olacak verilerin kayıt şemaları Agent 2 ile ortak sözleşmeye bağlıdır.

**Başlangıç protokolü:** İlk anda Agent 1 temel mimari kararları ve `docs/api-contracts/` için ilk taslağı yayınlar. Agent 2 iskeleti ve veritabanı temelini kurar; Agent 3 tasarım sistemi ve onaylanacak sözleşmeye uygun mock arayüzü hazırlar; Agent 4 LLM adaptörü ve mock kaynak sağlayıcısını geliştirir. Hiçbir ajan başka bir ajanın bütün işini bitirmesini beklemez. Bir API/DTO alanı kesinleşmediyse bu bağımlı entegrasyonu bekletir, diğer görevine devam eder.

**Sözleşme ilkesi:** API, ortak DTO ve Entity sahipliği Agent 2'dedir; Agent 1 mimari uyum ve değişikliklerin koordinasyonunu sağlar. Agent 3 ve Agent 4 sözleşme değişikliklerini Issue/PR üzerinden önerir; ilgili sözleşmeyi gizlice değiştirmez. Sözleşme değişikliği uygun PR incelemesi olmadan ana dala girmez.

**GitHub iletişim protokolü:** Her görev için Issue, her kod değişikliği için ayrı branch/PR, her ajan için `docs/agents/<ajan>.md` ilerleme raporu kullan. İşe başlarken ve yeni Issue'ya geçerken son `main`, ilgili Issues, PR'ler, `docs/api-contracts/`, `docs/progress/current-status.md` ve `docs/progress/blockers.md` dosyalarını yeniden oku. Paylaşılan değişiklikleri rapora ekle, gerektiğinde diğer ajanı Issue'da etiketle. GitHub değişiklikleri ayrı oturumlara kendiliğinden bildirilmez; ajanların gerçekten yeniden okuması gerekir.

**Çakışmayı önleme:** Ajanlar birbirlerinin sorumluluğundaki dosyalarda onaysız değişiklik yapmaz. Git worktree/ayrı clone önerilir. PR'lerin birleştirilmesi Orchestrator tarafından sırayla ve testler geçtikten sonra gerçekleştirilir. CI ve testler başarısızsa birleştirme yapılmaz. Engellenen bir görevde somut bağımlılık açıklanır; ajan başka bağımsız Issue'ya geçer.

**Güvenlik ve gerçeklik:** Gerçek platform verileri yalnızca izin verilen API ve veri kaynaklarından alınır. Yetkisiz scraping, erişim engeli aşma, kullanıcı kimliğini tahmin etme ve izinsiz toplu mesaj gönderme yapılmaz. Yetki/bağlantı yoksa tamamlanmış gibi raporlanmaz; mock adaptörler kullanılır ve örnek veriler açıkça etiketlenir. GitHub'a şifre, API anahtarı ve kişisel müşteri verisi yazılmaz.

**Ortak rapor dosyaları:** `docs/agents/orchestrator.md`, `backend.md`, `frontend.md`, `ai-integration.md`; `docs/progress/current-status.md`, `blockers.md`, `decisions.md`; `docs/api-contracts/`. Ayrıntılı çalışma kuralları `05_ES_ZAMANLI_CALISMA_PROTOKOLU.md` içindedir.

---


# 6. Veritabanı, güvenlik ve veri yönetimi

Veritabanında en az şu kavramlar bulunmalıdır:

- Users
- Products
- Campaigns
- ICPProfiles
- FilterCriteria
- DataSources
- Leads
- LeadSignals
- LeadScores
- LeadFeedback
- MessageDrafts
- MessageFeedback
- UserPreferences
- PromptVersions
- ResearchJobs
- ExportJobs

Entity ilişkileri geliştirme öncesinde belirlenmelidir.

Aynı adayın farklı kampanyalarda bulunabilmesi, aynı zamanda kampanyaya özel skor ve geri bildirimlerinin saklanabilmesi sağlanmalıdır.

Kullanıcılar yalnızca erişim yetkisine sahip oldukları kampanyaları ve müşteri verilerini görebilmelidir.

API anahtarları güvenli şekilde saklanmalı, loglarda ve raporlarda gösterilmemelidir.

Kişisel verilerin saklanması, silinmesi ve dışa aktarılması için veri yönetimi kuralları uygulanmalıdır. İngiltere'deki kişilere ait veriler işlenirken UK GDPR ve ilgili doğrudan pazarlama kuralları dikkate alınmalıdır.

AI analizinin dayandığı kaynak ve analiz tarihi saklanmalıdır.

# 7. Yapay zekâ entegrasyonunun çalışma prensipleri

AI entegrasyonu gerçek API çağrılarıyla çalışmalıdır.

LLM sağlayıcısı değiştirilebilir olmalıdır. AI işlemleri tek bir modelin veya sağlayıcının özel özelliklerine bağımlı kalmamalıdır.

Farklı görevler için ayrı prompt şablonları oluşturulmalıdır:

- ICP oluşturma.
- Mecra önerme.
- Arama sorgusu oluşturma.
- Aday analizi.
- İhtiyaç sinyali tespiti.
- Uygunluk değerlendirmesi.
- Satış mesajı oluşturma.
- Geri bildirim değerlendirme.
- Benzer lead bulma.

AI çıktıları mümkün olduğunca tanımlanmış JSON şemalarına uygun alınmalı ve kullanılmadan önce doğrulanmalıdır.

Geçersiz yanıtlar, zaman aşımı, API hataları ve maliyet sınırları için hata yönetimi uygulanmalıdır.

Kural bazlı filtreleme ile AI analizinin görevleri birbirinden ayrılmalıdır.

Yeterli veri bulunmadığında AI eksik bilgileri uydurmamalıdır.

# 8. Geliştirme aşamaları ve MVP

Bütün özellikleri aynı anda geliştirmeye çalışma.

Öncelikle çalışan ve test edilebilir bir MVP oluştur.

**Faz 1 — Çekirdek uygulama**

- ASP.NET Core proje yapısı.
- Veritabanı ve kullanıcı yönetimi.
- Ürün ve kampanya oluşturma.
- AI ile ICP oluşturma.
- Manuel ICP düzenleme.
- Aday havuzunu görüntüleme.
- Kural bazlı filtreleme.
- AI analiz ve skor sistemi.
- Açıklamalı sonuç listesi.

İlk testler gerçekçi ama açıkça örnek olarak işaretlenmiş fintech verileriyle yapılabilir. Gerçek veri kaynağı bulunmadığında sistem gerçek aday bulduğunu iddia etmemelidir.

**Faz 2 — Otomasyon ve geri bildirim**

- İzin verilen gerçek platform entegrasyonları.
- AI tarafından aday araştırması.
- Arka plan araştırma görevleri.
- Lead geri bildirimleri.
- Tercih hafızası.
- AI satış mesajları.
- Mesaj geri bildirimleri.

**Faz 3 — Genişletme**

- Benzer lead bulma.
- CSV dışa aktarma.
- CRM entegrasyonları.
- Yeni veri kaynakları.
- Gelişmiş raporlama.
- Performans ve maliyet optimizasyonu.

Her faz sonunda otomatik testler çalıştırılmalı ve GitHub üzerinde tamamlanan işler, eksikler ve sonraki görevler raporlanmalıdır.

---

# 9. Geliştirmeye başlamadan önce yapılacaklar

Doğrudan kod yazmaya başlama.

Önce projeyi analiz ederek aşağıdaki çıktıları hazırla:

1. Gereksinim ve kapsam dokümanı.
2. Genel sistem mimarisi.
3. Veritabanı şeması ve Entity ilişkileri.
4. Sayfa ve kullanıcı akışı.
5. AI servislerinin görevleri ve veri sözleşmeleri.
6. Veri kaynağı entegrasyon planı.
7. GitHub Issue ve branch organizasyonu.
8. Ajanlar arasındaki görev dağılımı.
9. Fazlara ayrılmış geliştirme planı.
10. MVP'nin tamamlanma ve kabul kriterleri.

Her görevi ölçülebilir ve test edilebilir alt parçalara böl.

Teknik olarak belirsiz veya dış servis erişimi gerektiren konuları açıkça belirt.

Mimari plan hazırlandıktan sonra bağımlılık sırasına göre geliştirmeye başla.

**Nihai hedef:** Kullanıcının yalnızca ürününü tanımlayarak doğru hedef kitleyi keşfedebildiği, uygun adayları AI ile araştırabildiği, sonuçları anlayabildiği ve geri bildirimleri sayesinde zamanla kişiselleşen bir müşteri bulma platformu oluşturmak.

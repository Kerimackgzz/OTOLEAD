# Eş zamanlı çalışma protokolü — dört oturum için ortak ve bağlayıcı

## 1. Paralellik modeli

Dört oturum **T0'da eş zamanlı başlar**. Her ajanın ilk sprintte diğerlerinin tamamlanmasını beklemeden yapabileceği görevi vardır. İşler *tam bağımsız* değil, **sözleşme güdümlü paralel** yürütülür.

- Agent 1: mimari + Issue/PR + ilk sözleşme mutabakatı + CI.
- Agent 2: solution/EF Core/ürün-kampanya CRUD + API sözleşmesi sahipliği.
- Agent 3: Razor temel kabuğu/tasarım sistemi + sözleşmeye uygun DEMO veriyle sayfalar.
- Agent 4: LLM provider/ICP promptu + mock candidate source + sözleşme testleri.

**Bekleme kuralı:** Yalnızca gerçek bir bağımlılık varsa bağımlı *alt görev* `blocked` yapılır. Ajan diğer bağımsız Issue'ya geçer. Orchestrator'ın tüm mimari dokümanları bitirmesini beklemek gerekmiyor; paylaşılan ilk API/DTO sürümünün kararlı hâle gelmesi gerçek entegrasyon önkoşuludur.

## 2. İlk mutabakat (erken ve kısa)

Başlangıç `08_ILK_API_SOZLESMESI.md` **taslaktır**, henüz otomatik olarak nihai değildir. İlk birlikte gözden geçirme sırasında Agent 2 DTO alanlarını ve endpoint adlarını teklif eder; Agent 3 ve 4 ihtiyaçlarını Issues'da belirtir; Agent 1 ilk sürümü onaylar. Ardından `docs/api-contracts/v1.md` ana dalda yayımlanır. Frontend ve AI gerçek entegrasyonu bu sözleşmeye göre yapar; daha önce mock çalışmaları başlamış olabilir.

## 3. Dosya sahipliği

| Ajan | Yazabileceği başlıca alanlar |
|---|---|
| 1 | `.github/`, `docs/architecture/`, `docs/progress/`, `README.md`, koordinasyon raporu |
| 2 | `Domain/`, `Application/`, `Infrastructure/Persistence/`, `Web/Controllers/`, `docs/api-contracts/` |
| 3 | `Web/Views/`, `Web/ViewModels/`, `Web/wwwroot/` |
| 4 | `Infrastructure/AI/`, `Infrastructure/Integrations/`, `Infrastructure/BackgroundJobs/` |

`Program.cs`, DI container, `.sln`, ortak proje referansları, `docs/api-contracts/` ve paylaşılan test kurulumları çakışma ihtimali taşıyan alanlardır. Bu dosyalarda görev ve PR sahipliği önceden Issue'da açıkça belirlenir. Agent 2 API/DTO sahipliği taşır; Agent 1 değişikliklerin koordinasyonunu sağlar. Ajanlar kendi test klasörlerini yönetir.

## 4. Git ve GitHub iş akışı

1. Mümkünse **ayrı Git worktree/ayrı clone** kullan. Aynı çalışma dizininde dört ajanın eş zamanlı dosya değiştirmesine izin verme.
2. Her ajan güncel `main` ve `docs/progress/current-status.md` dosyasını okuyarak çalışmaya başlar.
3. Görev, GitHub Issue numarasıyla alınır; `feat/backend-*`, `feat/frontend-*`, `feat/ai-*`, `coord/*` gibi ayrı branch açılır.
4. Her görev küçük, gözden geçirilebilir commit'lere bölünür; PR'de Issue, değişen dosyalar, API etkisi, test ve risk yazılır.
5. Ajan işi bitirince raporunu günceller ve PR açar. GitHub'da yazmak, diğer oturumlara kendiliğinden haber vermek değildir: diğer ajanlar ilgili Issues/PR'leri **yeni göreve başlarken, entegrasyondan önce ve PR'den önce yeniden okur**.
6. Agent 1 testten geçen PR'leri sırayla birleştirir; sözleşme değişikliğini karar kaydında duyurur. CI başarısızsa birleştirme yoktur.
7. PR çatışması varsa sorumlu ajan güncel main üzerine rebase/merge yapar ve testleri tekrarlar.

## 5. Bekleme ve blokaj raporu

Bağımlılık sorunu bildirimi: `blocked task`, `beklenen çıktı`, `sorumlu ajan`, `en küçük geçici çözüm`, `bu sırada yürütülecek başka görev`. Yanıt beklerken ajan mevcut mock/test/dokümantasyon gibi bağımsız işine devam eder. Orchestrator raporda blokajı görünür kılar.

## 6. Görev tamamlanma tanımı (DoD)

- Kabul kriterleri sağlandı.
- `dotnet build` ve ilgili `dotnet test` sonuçları PR'de yer alıyor; başarısızlık varsa açıkça anlatıldı.
- Yeni API veya DB sözleşmesi dokümante edildi.
- Mock sonuçlar gerçek olarak gösterilmedi; platform erişim sınırları kayda geçti.
- Güvenlik/veri gizliliği kontrol edildi.
- Kendi ajan raporu güncellendi; Orchestrator incelemesi tamamlandı.

## 7. Gerçek zamanlı otomasyon varsayma

GitHub raporlarını düzenli okuyabilen bir mekanizma kurulmadıysa ajanlar kendiliğinden sürekli birbirini izlemez. İş akışı insanın ajanlara talimat vermesi veya uygun araç/otomasyonla tekrar çalıştırması üzerine ilerler. GitHub **geliştirme koordinasyonu** içindir, uygulamanın aday arama iş kuyruğu değildir.

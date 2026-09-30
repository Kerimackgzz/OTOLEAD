# LeadDiscovery — 4 Ajan Prompt Paketi

Bu paket, dört ayrı oturumda **aynı anda**, ortak GitHub deposu kullanılarak geliştirilecek ASP.NET Core MVC tabanlı Lead Discovery & Scoring projesi içindir. Sektörden bağımsızdır; fintech örnekleri yalnızca örnektir.

## Hangi oturuma hangi dosyaları vermelisin?

Her oturuma ortak bağlam olarak **`00_ORTAK_PROJE_PROMPTU.md`** ile `05_ES_ZAMANLI_CALISMA_PROTOKOLU.md`, `06_ILK_SPRINT_VE_GOREV_PANOSU.md` ve `08_ILK_API_SOZLESMESI.md` dosyalarını ver. Ardından o oturumun **yalnızca kendisine ait** ajan promptunu ekle:

| Oturum | Ek ajan dosyası | İlk somut çıktı |
|---|---|---|
| 1 | `01_AJAN_ORCHESTRATOR.md` | Başlangıç mimarisi, PR/Issue planı ve ortak sözleşme onayı |
| 2 | `02_AJAN_BACKEND.md` | Solution, EF Core şeması, kullanıcı/ürün/kampanya API'leri |
| 3 | `03_AJAN_FRONTEND.md` | Tasarım sistemi, sayfa iskeleti, mock verili form ve liste |
| 4 | `04_AJAN_AI_ENTEGRASYON.md` | LLM arayüzü, mock sağlayıcı, ICP JSON şeması ve promptu |

**Ek:** `07_GITHUB_RAPOR_VE_ISSUE_SABLONLARI.md` dosyasını bütün oturumlara ya ilet ya da GitHub deposuna koy. `referans_gorsel.png` özellikle Frontend ajanına verilmelidir.

## Dördü birlikte başlayabilir mi?

Evet. Birinin bütün işi bitene kadar diğer üçü durmaz. İlk dakikalarda her ajan kendine özgü, dış bağımlılığı olmayan görevleri yürütür. API/DTO alanları için `08_ILK_API_SOZLESMESI.md` bir başlangıç *önerisidir*; Orchestrator ve Backend kısa bir başlangıç mutabakatıyla sürüm 1'i sabitler. Frontend mock verilerle, AI ajanı mock kaynaklarla bu sırada çalışır. Daha sonra gerçek entegrasyon PR'lerle bağlanır.

Sürekli mesajlaşma veya otomatik GitHub takibi varsayma: Ajanlar GitHub'ı her yeni göreve başlarken, PR açmadan ve entegrasyondan önce **aktif olarak yeniden okumalıdır**. GitHub yetkisi yoksa yerel rapor hazırlanır ve bağlantının eksik olduğu açıkça belirtilir.

## Çalışma klasörü / branch örneği

- `worktree-orchestrator` → `coord/bootstrap`
- `worktree-backend` → `feat/backend-foundation`
- `worktree-frontend` → `feat/frontend-shell`
- `worktree-ai` → `feat/ai-provider-foundation`

Her ajan kendi çalışma klasöründe, kendi branch'inde kod geliştirir. Ortak `main` yalnızca testleri geçen PR'lerle güncellenir. Çalışmaya başlamak için dört ajanın da birbirini beklemesi gerekmiyor.

## Başlangıç mesajı (dört oturum için aynı)

> Ekli `00_ORTAK_PROJE_PROMPTU.md` dosyası projenin ortak gereksinimidir. `05_ES_ZAMANLI_CALISMA_PROTOKOLU.md`, `06_ILK_SPRINT_VE_GOREV_PANOSU.md` ve `08_ILK_API_SOZLESMESI.md` dosyalarındaki ortak kurallara uy. Senin rol ve dosya sahipliğin ayrıca eklenen `0X_AJAN_....md` dosyasında açıklanıyor. Kendi başlangıç görevlerine derhal başla; başka ajanı yalnızca gerçek blokajlarda bekle. Her işte GitHub/rapor durumunu kontrol et. Yapmadığın işi yapılmış gibi bildirme.

## Önemli ayrım

Bu dört ajan **yazılımı geliştiren oturumlardır**. Ürünün çalışma zamanında müşteri araştıran ve analiz eden AI servisleri, Agent 4'ün geliştireceği uygulama modülleridir; GitHub, uygulamanın gerçek zamanlı mesaj kuyruğu değildir.

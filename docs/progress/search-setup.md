# Aday kaynakları: Google araması (Serper)

Araştırma işi, onaylı ICP'den **LLM'siz** arama sorguları üretir ve sonuçları aday olarak içeri alır. Arama anahtarı yoksa bu kaynaklar `Blocked` kalır; yalnızca örnek (mock) kaynak çalışır.

## Nasıl çalışır
- Lisanslı arama API'si **Serper.dev** (Google sonuçları). Sonuç sayfalarına, **LinkedIn dahil, hiçbir istek yapılmaz**: aday bilgisi yalnızca arama sonucunun **başlığı ve özetidir**. Bu yüzden ayrıntı sınırlıdır (ad, unvan, şirket, kısa özet); skorlar ipucu niteliğindedir.
- Kaynak türleri (v1 `SourceType`, ICP sayfasında "Önerilen mecralar"dan seçilir):
  - **LinkedIn:** `site:linkedin.com/in` sonuçları (kişi) ve `/company/` (şirket). İş ilanı, gönderi gibi sayfalar atılır.
  - **Reddit:** yalnızca tartışma başlıkları (`/r/.../comments/...`), "looking for / recommend" kalıplarıyla.
  - **Şirket web siteleri** ve **Sektör forumları:** genel web sonuçları, sosyal ağ siteleri hariç.
- Sorgular ICP'deki unvan, sektör, anahtar kelime ve negatif kelimelerden kurallarla üretilir (0 token). Kullanıcı metni tırnak içinde kullanılır, arama operatörü enjekte edemez.
- Aynı kişi/sayfa birden çok sorguda çıksa da iş başına bir kez saklanır.
- **Instagram desteklenmez** (sözleşmedeki kaynak türlerinde yok; kişisel veri ağırlıklı).

## Anahtarı girmek
Anahtarı repoya yazma. Repo kökünde:

```powershell
dotnet user-secrets set "Serper:ApiKey" "..." --project LeadDiscovery.Web
```

Sunucuda ortam değişkeni: `Serper__ApiKey`. `Testing` ortamında anahtar olsa bile arama kapalıdır (testler ağa çıkmaz).

## Ayarlar (`appsettings.json`)
| Ayar | Varsayılan | Anlamı |
|---|---|---|
| `Serper:MaxQueriesPerJob` | `6` | Bir kaynak için bir işte en çok sorgu (her sorgu ~1 kredi). |
| `Serper:ResultsPerQuery` | `10` | Sorgu başına sonuç; 10'u aşmak 2 kredi tutar. |
| `Serper:DailyQueryLimit` | `100` | Süreç başına günlük sorgu sınırı; aşılınca `source_rate_limited`. Yeniden başlatmada sıfırlanır, asıl güvence Serper kredisidir. |
| `Serper:Language` | `tr` | Sonuç dili. |

Maliyet: bir sorgu bir kredi. Bir işte kaynak başına en çok 6 sorgu. Güncel fiyat ve kredi süresini Serper hesabında kontrol edin.

## Sınırlar ve sorumluluk
- Kişi içeren sonuçlar (LinkedIn profilleri) **kişisel veridir**; KVKK/GDPR sorumluluğu sizdedir. Ham veri kaynak URL'si ve zamanla saklanır, ek veri toplanmaz.
- Arama kotası bitince, anahtar geçersizse veya erişim reddedilirse iş `Blocked` olur ("aday bulunamadı" ile karıştırılmaz).
- Arayüzde DEMO bandı, **hem OpenAI hem Serper anahtarı tanımlıyken** kalkar; biri eksikse kalır.

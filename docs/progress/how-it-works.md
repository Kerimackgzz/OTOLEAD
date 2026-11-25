# Sistem nasıl çalışıyor (ve maliyet nerede ölçülüyor)

Bu belge, bir aramanın baştan sona hangi adımlardan geçtiğini ve her adımda ne kadar para harcandığının nerede
ölçüldüğünü anlatır. Her adımın yanında "bunu nasıl doğrularım" notu vardır.

## 1. Ürünü tanımlama ve ICP
1. Kampanya oluşturulur: ürün/hizmet bilgisi (ad, açıklama, çözdüğü sorun, satış modeli, ülke, fiyat).
2. **ICP önerisi** (isteğe bağlı, yapay zekâ): ürün bilgisi tek bir LLM çağrısıyla "hedef müşteri kriterlerine"
   (anahtar kelimeler, unvanlar, sektörler, ülkeler, dışlananlar) çevrilir. Siz düzenleyip **onaylarsınız**; onaylanmamış
   ICP ile araştırma başlamaz.
   - Maliyet: 1 LLM çağrısı (`icp.generate`), kampanyaya yazılır.

## 2. Araştırma işi (arka planda)
Araştırma başlatılınca bir iş kuyruğa girer, arka plan çalışanı onu alır ve **sizin adınıza** çalıştırır.

1. **Sorgu üretimi (LLM'siz):** onaylı ICP'den Google sorguları kural tabanlı üretilir; kaynağa özgü `site:` kapsamını yalnızca
   sorgu üretici ekler (LinkedIn için `site:linkedin.com/in`, Reddit için `site:reddit.com` vb.). Token harcamaz.
2. **Arama (Serper):** her kaynak (LinkedIn, Reddit, şirket siteleri, forumlar) için en çok `Serper:MaxQueriesPerJob`
   sorgu çalışır. Yalnızca Google sonuç başlığı/bağlantısı/özeti okunur; LinkedIn'e veya sayfalara **hiç istek yapılmaz**.
   - Maliyet: başarılı sorgu başına `Serper:CostPerQueryUsd` (varsayılan 0,001 $).
3. **Tekilleştirme:** aynı kişi/sayfa birden çok sorguda çıkarsa bir iş içinde yalnız bir kez işlenir.
4. **Ön filtre (LLM'siz):** ICP'nin dışladığı aday (dışlanan anahtar kelime geçiyorsa veya sektör, şirket büyüklüğü, unvan ya da
   konum onaylı ICP'ye uymuyorsa) yapay zekâya hiç gönderilmez.
5. **Toplu analiz (LLM):** kalan adaylar 5'erli gruplanır, tek çağrıda analiz edilir (`lead.analyze.batch`). Model her aday için
   kriter bazlı kanıt ve metrik üretir. Yanıt şemaya ve kanıt bütünlüğüne karşı doğrulanır; geçersizse bir onarım denemesi,
   olmazsa o grup tek tek analiz edilir.
6. **Skor (LLM'siz):** toplam skor, kategori ve güven **backend'de** metriklerden hesaplanır; model skor üretmez.
   Kanıtı olmayan metrik "veri yok" sayılır, uydurulmaz.
7. Adaylar veritabanına yazılır ve **Sonuçlar** sayfasında listelenir.

## 3. Gerçek mi örnek mi (DEMO)
- `OpenAI:ApiKey` yoksa yapay zekâ **mock**'tur (sahte, deterministik çıktı); `Serper:ApiKey` yoksa yalnız kurgusal Mock kaynak
  çalışır, gerçek kaynaklar `Blocked` kalır (sessizce boş sonuç dönmez).
- Mock çıktı her yerde `DEMO` rozetiyle işaretlenir ve maliyeti **0** kaydedilir.
- Anahtarlar yalnızca `dotnet user-secrets` veya ortam değişkeninden okunur; depoya, appsettings'e veya loga yazılmaz.

## 4. Maliyet ölçümü
Her ücretli çağrı **tek bir noktadan** ölçülür:

| Çağrı | Nerede ölçülür | Ne kaydedilir |
|---|---|---|
| Her LLM yanıtı | `MeteredLlmProvider` (sağlayıcıyı sarar) | OpenAI'nin döndürdüğü gerçek `prompt_tokens` / `completion_tokens`, fiyatla çarpılmış USD tahmini |
| Her başarılı Serper sorgusu | `SerperClient` | `CostPerQueryUsd` |

- Kayıt **kime/hangi kampanyaya/hangi işe** ait olduğunu `UsageContext` (iş başlarken ayarlanan ortam bağlamı) üzerinden alır.
  İş dışı çağrı (ICP önerisi) kampanyaya yazılır, işe değil.
- Satırlar `UsageEntries` tablosunda tutulur. **Maliyet sayfası** (`/usage`, menüde "Maliyet") bunları toplar:
  genel toplam, bugün (UTC), kampanya başına, iş başına (son 50). Gösterim: token (girdi/çıktı), USD ve TL.
- TL, `Usage:UsdTryRate` ayarıyla (varsayılan 40) çevrilir; canlı kur çekilmez, gerekirse elle güncelleyin.
- Kayıt hatası (veritabanı) araştırmayı asla bozmaz: yutulur ve yalnız istisna türü loglanır.
- Tutarlar **tahmindir**: fiyatlar `OpenAI:InputPricePerMillionUsd` / `OutputPricePerMillionUsd` ve `Serper:CostPerQueryUsd`
  ayarlarından gelir. Kesin tutar için OpenAI ve Serper panelleri esastır.
- Güvenceler: günlük OpenAI bütçesi (`OpenAI:DailyBudgetUsd`, varsayılan 5 $), günlük Serper sorgu sınırı
  (`Serper:DailyQueryLimit`, varsayılan 100), iş başına en çok 100 aday ve kaynak başına 8 sayfa.

## 5. Bilinen sınırlar
- OpenAI yanıtı çıktı sınırında kesilirse (`finish_reason=length`) çağrı hata sayılır ve o denemenin token'ı sayfadaki
  toplama **girmez** (OpenAI faturasında görünür). Normal akışta nadirdir; bu yüzden sayfadaki tutar alt sınırdır.
- Serper'in başarısız (4xx/5xx) sorguları kredi yiyip yemediği pakete göre değişir; yalnız başarılı sorgular sayılır.
- Gerçek OpenAI/Serper davranışı (LinkedIn başlığından ad-unvan-şirket ayrıştırma, model JSON geçerliliği) anahtar girilip
  ilk gerçek denemeyle doğrulanmalıdır; testler sahte HTTP sunucusuyla yapılmıştır.

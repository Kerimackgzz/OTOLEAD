# MVP Kapsamı, Kullanıcı Akışı ve Kabul Kriterleri

## Sprint 1 kapsamı

1. Kullanıcı kayıt/giriş yapar.
2. Ürün ve ona bağlı kampanya oluşturur.
3. Mock LLM üzerinden ICP önerisi alır; önerinin DEMO olduğu görünür.
4. Kriterleri düzenler ve revizyon numarasıyla onaylar.
5. Mock aday kaynağı için araştırma işi başlatır ve durumunu görür.
6. Adaylar kurallarla ön filtrelenir; eksik verili aday `NeedsReview` olabilir.
7. Analiz alt ölçütleri üretilir; backend toplam skor, kategori ve güveni hesaplar.
8. Sonuçlar azalan skorda, filtrelenebilir liste ve seçili lead detayında gösterilir.

## Sayfalar

- Giriş/kayıt.
- Ürün ve kampanya listesi/oluşturma.
- ICP öneri düzenleme ve onay ekranı.
- Araştırma işi durumu.
- Üç panelli lead sonuç ekranı: filtreler, liste, detay.

Tasarım yönü `docs/design/referans_gorsel.png` ile uyumlu fakat birebir kopya değildir. Neon/robot/işlevsiz grafik kullanılmaz; açık/koyu tema, klavye erişimi, okunur tablo ve responsive dar ekran davranışı zorunludur.

## Sprint 1 dışı

- Canlı LinkedIn/Reddit veya başka platform entegrasyonu.
- Otomatik mesaj gönderimi.
- Kalıcı tercih öğrenmesi, satış mesajı, benzer lead, CSV ve CRM.
- Üretim ölçekli dağıtık iş kuyruğu ve ileri raporlama.

## Kabul kriterleri

- Mock akış yeni veritabanında uçtan uca tamamlanır ve DEMO işareti hiçbir adımda kaybolmaz.
- Skor yalnızca backend tarafından hesaplanır, `0..100` sınırındadır ve kategori eşiği testlidir.
- Kullanıcı başka bir kullanıcının ürün, kampanya, iş veya lead detayına erişemez.
- ICP, kaynak kanıtı, model/prompt/weight sürümleri ve analiz zamanı izlenebilir.
- `dotnet build`, tüm testler ve format doğrulaması CI'da geçer.
- Dört ajan raporu, ortak durum, blokaj ve karar kayıtları gerçeği yansıtır.

## Fazlar

- Faz 1: Sprint 1 mock dikey kesit.
- Faz 2: İzinli canlı kaynaklar, kalıcı geri bildirim, tercih hafızası ve insan onaylı mesaj taslakları.
- Faz 3: Benzer lead, CSV, CRM, performans ve maliyet optimizasyonu.


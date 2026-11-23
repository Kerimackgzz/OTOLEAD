# OpenAI (GPT) bağlantısı

LLM sağlayıcısı yapılandırmayla seçilir: **anahtar yoksa mock** (DEMO), **`OpenAI:ApiKey` varsa OpenAI**. ICP önerisi ve lead analizi aynı sağlayıcıyı kullanır. Aday kaynakları hâlâ mock'tur (gerçek platform çağrısı yoktur).

## API anahtarını girmek

Anahtar **hiçbir zaman** repoya, `appsettings*.json` dosyasına veya sohbete yazılmaz.

Yerelde (geliştirme), repo kökünde (`LeadDiscovery.sln` klasörü):

```powershell
dotnet user-secrets set "OpenAI:ApiKey" "sk-..." --project LeadDiscovery.Web
```

User-secrets yalnızca `Development` ortamında okunur (`dotnet run` varsayılan profili). Başka ortamda veya sunucuda ortam değişkeni kullanın:

```powershell
$env:OpenAI__ApiKey = "sk-..."     # çift alt çizgi ":" yerine geçer
```

Kontrol: `dotnet user-secrets list --project LeadDiscovery.Web`. Silmek: `dotnet user-secrets remove "OpenAI:ApiKey" --project LeadDiscovery.Web`.

## Ayarlar (`appsettings.json`, anahtar içermez)

| Ayar | Varsayılan | Anlamı |
|---|---|---|
| `Llm:Provider` | `Auto` | `Auto`: anahtar varsa OpenAI, yoksa mock. `Mock`: anahtar olsa da mock. `OpenAI`: anahtar zorunlu, yoksa uygulama başlamaz. |
| `OpenAI:Model` | `gpt-4o-mini` | Kullanılacak model. Daha güçlüsü için değiştirin. |
| `OpenAI:RequestTimeoutSeconds` | `90` | Tek istek üst süresi. |
| `OpenAI:DailyBudgetUsd` | `5` | Süreç başına günlük (UTC) tahmini harcama sınırı. Aşılınca sağlayıcıya gitmeden `llm_budget_exceeded`. Bellekte tutulur, yeniden başlatmada sıfırlanır; asıl güvence OpenAI hesabındaki limittir. |
| `OpenAI:OmitTemperature` | `false` | `temperature` kabul etmeyen modeller için `true`. |
| `OpenAI:InputPricePerMillionUsd` / `OutputPricePerMillionUsd` | `0.15` / `0.60` | Yalnızca maliyet **tahmini** içindir; model değiştirince güncelleyin. |
| `OpenAI:BaseUrl` | `https://api.openai.com/v1/` | Uyumlu bir geçit/Azure için. |

Ayarları ortam değişkeniyle de verebilirsiniz: `OpenAI__Model`, `OpenAI__DailyBudgetUsd` vb.

## Token tasarrufu: toplu analiz
Bir sayfadaki adaylar **5'erli gruplanıp tek çağrıda** analiz edilir (`lead.analyze.batch`): sistem prompt'u ve şema aday başına tekrar etmez, girdi yaklaşık yarıdan az olur (testle doğrulanır). Her giriş tek adaylık analizle aynı doğrulamalardan geçer (kriter/kanıt bütünlüğü, kanıtın o adaya ait olması). Toplu yanıt geçersiz kalırsa (bir onarım denemesinden sonra) yalnız o grup tek tek analiz edilir; sağlayıcı hataları gizlenmez. Önce ön filtre: ICP'nin dışladığı aday LLM'e hiç gitmez.

## Güvenceler

- `Testing` ortamında (test paketi) anahtar olsa bile **her zaman mock**; testler gerçek API çağırmaz.
- Sağlayıcı hataları tipli `llm_*` hatalarına çevrilir; HTTP gövdesi, anahtar ve prompt içeriği ne iletiye ne loga yazılır.
- Yanıt JSON moduyla istenir, şemaya karşı doğrulanır, geçersizse tek onarım denemesi yapılır; doğrulanmamış çıktı kaydedilmez.
- Kullanılan sağlayıcı ve model her kayıtta provenance olarak tutulur (`provider=openai`, `isMock=false`).

## Bilinen sınırlar

- Gerçek OpenAI çağrısı CI'da test edilmez (anahtar ve maliyet gerektirir); kod HTTP sahte sunucusuyla sınanmıştır. İlk gerçek denemede ICP önerisi ve analiz çıktısının şemaya uyup uymadığını elle doğrulayın.
- Aday metinleri (herkese açık sinyaller) OpenAI'ye gönderilir; kaynak kimlikleri gönderilmez. Gizlilik/KVKK onayı proje sahibine aittir.
- Gerçek platform kaynakları (LinkedIn vb.) bu işin kapsamı dışındadır.

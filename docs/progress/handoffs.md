# Ajanlar Arası El Değiştirme ve Otomatik İzleme

Amaç: dört ajanın kullanıcıdan mesaj aktarması beklemeden, GitHub'ı ortak kanal olarak kullanıp birbirinden haberli ilerlemesi.
Kanal: PR/Issue yorumları + `main` + PR `Validate` sonuçları. Betik yalnızca okur; merge, push veya yorum yazmaz.

## 1. İzleme betiği

```powershell
powershell -NoProfile -File scripts/agent-watch.ps1 -Agent <1|2|3|4>
```

- Çıkış kodu `0` = bekleyen iş yok (`IDLE`), `10` = ilgilenilecek `ACTION`/`ALERT` var.
- Durum dosyası `%LOCALAPPDATA%\otolead-watch\agent<N>.json` (repo dışı, ajan başına). İlk çalıştırma yalnızca başlangıç durumunu kaydeder; `-Reset` ile sıfırlanır.
- Çıktı türleri:
  - `ACTION` — bu ajanın yapması gereken iş (kendi PR'ı main'in gerisinde, kendi PR'ında CI kırık, kendisine yazılmış `HANDOFF`, Orchestrator için incelemeye hazır PR).
  - `EVENT` — son çalıştırmadan beri değişen bilgi (main ilerledi, yeni head, Validate değişti, yeni PR).
  - `ALERT` — main CI başarısız.
- PR sahibi dal adından çıkar: `feat/backend*` → Agent 2, `feat/frontend*` ve `feat/auth-cookie-ui*` → Agent 3, `feat/ai*` → Agent 4, `coord/*` → Agent 1. Dependabot PR'ları (kritik zincir dışı) yok sayılır.
- Orchestrator bir PR'ı inceleyip karar verdikten sonra `-MarkReviewed <PR>` ile o head için tekrar `ACTION` üretilmesini susturur.

## 2. HANDOFF yorum standardı

Bir ajan başka bir ajandan iş istediğinde, ilgili PR/Issue'ya **satır başında** şu biçimde bir satır içeren yorum yazar:

```
HANDOFF -> Agent 3: <tek cümlelik istek>
```

`Agent 1..4` veya `ALL` kullanılabilir. Yorumun devamı serbesttir: kabul kriterleri, bağlantılar, exact head SHA. Alıcı betik bu satırı `ACTION` olarak gösterir.
Yanıt da aynı biçimle gider (`HANDOFF -> Agent 1: #25 yeni head <sha>, Validate <run linki>`).

Zorunlu el değiştirmeler:

| Olay | Kim | Kime |
|---|---|---|
| PR hazır, exact head + yeşil Validate | PR sahibi | Agent 1 |
| İnceleme bulgusu / güncel main isteği | Agent 1 | PR sahibi |
| Main'e giren işin sözleşme etkisi | Agent 1 | etkilenen ajanlar |
| Sözleşme değişikliği (DTO, endpoint, hata kodu) | değişikliği öneren | Agent 1 + etkilenen ajan |
| Bloklu iş | bloklanan | blokajı çözecek ajan |

## 3. Otomatik döngü (her ajan oturumunda)

Her ajan oturumunda aşağıdaki isteği `/loop` ile (aralık vermeden, kendi tempolu) çalıştırır:

```
/loop Agent <N> olarak şunu yap: `powershell -NoProfile -File scripts/agent-watch.ps1 -Agent <N>` çalıştır.
IDLE ise hiçbir şey yapma, 20 dakika sonrası için tekrar planla.
ACTION varsa docs/agents/<rolün belgesi>.md ve docs/project-brief/ kurallarına göre yalnızca KENDİ sahipliğindeki işi yap;
bitince ilgili PR'a HANDOFF yorumu yaz. Başka ajanın dosyasına dokunma. Merge yalnızca Agent 1'de.
ALERT varsa Agent 1'e HANDOFF yaz. Değişmez kurallar docs/project-brief/00,05,06,07,08.
```

Agent 1 için aynı döngü, `ACTION ... ready for Orchestrator review/merge gate` çıktısında şunu yapar: exact head'i incele → son head `Validate` başarılıysa merge → merge sonrası main CI'ı doğrula → `-MarkReviewed` → ilgili ajanlara `HANDOFF` yaz → ortak raporları küçük PR ile güncelle.

Tempo: IDLE iken 20–30 dk; ACTION sonrası CI beklerken ~5 dk. GitHub API sınırını zorlamamak için tek ajan dakikada birden sık çalıştırmaz.

## 4. Sınırlar

- Otomasyon insan kararını ve kuralları değiştirmez: merge yetkisi yalnızca Agent 1'dedir, `Validate` exact son head'de başarılı olmalıdır, mock çalışma entegrasyon sayılmaz.
- Betik üçüncü taraf servis çağırmaz; yalnızca `git fetch` ve salt-okunur `gh` komutları kullanır.
- Çoğu ajan oturumu aynı GitHub hesabını kullandığından yorum yazarı ayırt edilemez; sahiplik `HANDOFF -> Agent N` satırıyla ve dal adıyla belirlenir.

# Sprint 1 Sürüm Raporu — Mock Vertical Slice

- Tarih: 2026-10-20
- Hazırlayan: Agent 1 — Orchestrator
- Issue: [#15 INTEG-03 Sprint 1 smoke test ve sürüm raporu](https://github.com/Kerimackgzz/OTOLEAD/issues/15)
- Rapor anındaki main: `98d49e6` (sprint kapanışı); sonraki düzeltmeler için aşağıdaki "Sprint sonrası düzeltmeler"e bakın

## Sonuç

Sprint 1'in hedefi olan **mock vertical slice** `main`'de çalışıyor: kullanıcı kayıt olur, kampanya ve ürün tanımlar, mock ICP önerisini onaylar, arayüzdeki düğmeyle araştırma işini başlatır; arka plandaki worker mock adayları bulur, mock analizden geçirir, skoru Backend hesaplar ve sonuç lead listesi/detayında DEMO/mock etiketleriyle görünür. Başka kullanıcının verisi 404 verir.

**Bu bir canlı ürün değildir.** LLM, aday kaynağı ve analiz girdileri deterministik mock'tur; hiçbir canlı LLM veya platform (web, LinkedIn, Reddit vb.) çağrılmadı ve çağrılamaz.

## Smoke test sonucu

`.github/workflows/smoke.yml` (elle tetiklenir) + `scripts/smoke.ps1`: gerçek Kestrel ana bilgisayarı, PostgreSQL 17 servisi, migration `Database__MigrateOnStartup=true` ile uygulanır; tüm akış HTTP üzerinden yürür.

| Koşu | Kapsam | Sonuç |
|---|---|---|
| [39131014647](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39131014647) | İlk geçiş (araştırma API'den başlatıldı, `dotnet ef` ile migration) | 36/36 geçti |
| [39406824212](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39406824212) | `main` `5cac65d`, migration `MigrateOnStartup` ile | 36/36 geçti |
| [39407095361](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39407095361) | Araştırma arayüz düğmesiyle (`POST /campaigns/{id}/research`), antiforgery reddi dahil | Tümü geçti |

Kontrol edilenler: sağlık ucu; anonim `/` girişe yönlenir, anonim API 401 (yönlendirmesiz); kayıt, `/` → `/campaigns`; kampanya + mock ICP; ICP onayı; araştırma formu ve antiforgery'siz POST'un 400 olması; iş `Completed`; lead listesi/detayı; DEMO/mock etiketleri; iç alan (`sourceKey` vb.) sızıntısı olmaması; API zarfı `items/page/pageSize/totalCount`; Backend skoru; ikinci kullanıcı için beş adreste 404; çıkış sonrası sayfa yönlendirmesi ve API 401.

Smoke'un kapsamadığı: tarayıcıda görsel/erişilebilirlik kontrolü, yük ve ölçek, canlı LLM/platform.

## Main'de gerçekten çalışan

- .NET 10 çözümü, katmanlı mimari, Identity cookie auth (giriş, kayıt, çıkış, kilitlenme, yalnız yerel `returnUrl`, antiforgery), Npgsql ve EF migration'ları; isteğe bağlı başlangıç migration'ı (`Database:MigrateOnStartup`, varsayılan kapalı).
- API v1 (`docs/api-contracts/v1.md`): ürün/kampanya CRUD, ICP öner/onayla, ResearchJob başlat/oku, lead liste/detay; RFC 7807, redirectsiz 401/403, tenant izolasyonu (başkasının kaydı 404).
- Backend skor hesabı (sürümlü `b2b-v1`/`b2c-v1`, null-aware, güven), ön filtre, evidence/provenance bütünlüğü.
- ResearchJob worker'ı (iş sahibi kimliğiyle, sınırlı sayfa/aday, `Blocked` yolu).
- Razor arayüzü: giriş/kayıt, kampanyalar, ürün/ICP formları, lead listesi/detayı, "Araştırmayı başlat" ve iş durumu; gerçek Application servislerini süreç içinde çağırır (ADR-011).
- CI (`Validate`, PostgreSQL servisiyle), `agent-watch` + HANDOFF protokolü, smoke workflow'u.

## Yalnızca DEMO/mock olanlar

- LLM sağlayıcısı, ICP önerisi, lead analizi: deterministik mock (`[ÖRNEK/MOCK]`, `isMock=true`).
- Aday kaynağı: kurgusal `demo.invalid` fixture'ları. `Mock` dışındaki tüm kaynaklar `Blocked` olur.
- Arayüzde DEMO bandı ve mock rozetleri bu yüzden kalıcıdır; canlı kaynak bağlanana dek kaldırılmamalıdır.
- Skorun girdileri mock'tur; hesaplama gerçek Backend kodudur.

## Başlamamış / kapsam dışı

- Canlı LLM ve gerçek platform adaptörleri (sağlayıcı kararı, anahtar ve izinli API erişimi gerekir).
- Feedback, mesaj taslağı, benzer lead ve CSV uçları (sonraki sprint rezervi).
- Üretim dağıtımı, gözlemlenebilirlik, yük/ölçek testi, e-posta doğrulama ve parola sıfırlama.

## Açık blokajlar ve riskler

| Konu | Sahip | Durum |
|---|---|---|
| Aralıklı CI kırığı (`42P07 relation "Products" already exists`, [koşu 39405835574](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39405835574)): PostgreSQL testleri aynı veritabanını paralel migrate ediyordu | Agent 2 | **Çözüldü** (#65: her test kendi tek kullanımlık veritabanında). Kök neden kaldırıldı; "art arda 3 yeşil" ölçütü tek PR koşusuyla değil, merge sonrası main CI ve sonraki PR koşularıyla gözlenecek |
| Lead listesi kampanya adaylarını bellekte filtreler/sıralar | Agent 2 | Bilinen sınır, MVP için kabul; ölçek sprint sonrası |
| LLM hata kodu eşlemesi v1'in kapalı listesine en yakın kodlarla yapıldı (ADR-020) | Agent 1 + Agent 2 | Canlı sağlayıcıya geçişte sözleşme değişikliği olarak ele alınacak |
| Canlı LLM/platform | Proje sahibi + Agent 4 | Karar ve anahtar bekleniyor |
| Yerel PostgreSQL/Docker yok | Ortam | Testler ve smoke GitHub Actions'ta çalışıyor |
| Silinmemiş yerel dallar (`feat/ai-mock-source`, `feat/backend-product-campaign`, `backup/frontend-leads-old`) ve bir stash | Agent 4, 2, 3 | Sahiplerinden onay bekleniyor |

## Sprint sonrası düzeltmeler (2026-11-03, main `d9e4d77`)

Sprint kapanışından sonra gerçek kullanımda bulunan hatalar ve proje sahibince onaylı iyileştirmeler; hepsi exact son head'de yeşil Validate ve güncel main kontrolüyle birleşti (aşağıdaki tabloda #68-#72):

- #68 (Issue #67): kampanya formu, `Api.CampaignsController` ile ad çakışması yüzünden JSON uca gidiyordu (415); sayfa rotaları adlandırıldı.
- #69: onaylı ICP'de düzenleme kaydedilmiyordu; artık aynı önerinin yeni bir revizyonu olarak kaydedilir (öneri, provenance ve `isMock` korunur, eski öneri geçersiz kalır, ikinci sekme 409 alır). Sözleşme notu: v1.md §6.4.
- #70: parola göster/gizle ve canlı parola kuralları (JS yoksa gizli kalır).
- #71: arayüz metinleri mevcut davranışla çelişmesin (mecra seçimi, ön filtrede elenen aday, kampanya adımları).
- #72: araştırma sürerken ilerleme ekranı ve arka plan durum sorgusu; sahte yüzde gösterilmez.

Bu düzeltmeler smoke kapsamında yeniden koşulmadı; #69 ve #68 için regresyon testleri ve PostgreSQL uçtan uca akış CI'da yeşil.

## Kararlar

ADR-018 (HANDOFF protokolü ve `agent-watch`), ADR-019 (v1 sözleşmesinin Backend'in gerçek şekline hizalanması), ADR-020 (LLM hata eşlemesi): `docs/progress/decisions.md`.

## Birleştirilen PR'lar

Her PR yalnızca exact son head'inde yeşil `Validate` sonrası squash merge edildi ve her merge sonrası `main` CI ayrıca doğrulandı. Dependabot #35–#39 kritik zincir dışındadır ve birleştirilmedi.

| PR | Başlık | Son head | Merge commit | PR doğrulaması | Merge sonrası |
|---|---|---|---|---|---|
| [#16](https://github.com/Kerimackgzz/OTOLEAD/pull/16) | [COORD-01] Mimari kararlar ve MVP sınırı | `01542cf` | `ce841f3` | CI öncesi | CI öncesi |
| [#17](https://github.com/Kerimackgzz/OTOLEAD/pull/17) | [COORD-02] Repository yönetişimi ve .NET CI | `50e3548` | `e823a90` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/36703114436) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/36703236160) |
| [#18](https://github.com/Kerimackgzz/OTOLEAD/pull/18) | [COORD-02] Branch protection blokajını kaydet | `c95d23f` | `465f591` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/36703689574) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/36703781429) |
| [#19](https://github.com/Kerimackgzz/OTOLEAD/pull/19) | [COORD] Paralel worktree atamalarını yayımla | `5c5e18d` | `b9d0c89` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/36704139691) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/36704255503) |
| [#20](https://github.com/Kerimackgzz/OTOLEAD/pull/20) | [BACK-01] Bootstrap .NET 10 backend foundation | `3bfd3cc` | `72e73ba` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37317025900) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37326175510) |
| [#22](https://github.com/Kerimackgzz/OTOLEAD/pull/22) | [COORD-03] Update orchestration status and decisions | `323fb97` | `d0ed0ed` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37325753431) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37325909057) |
| [#23](https://github.com/Kerimackgzz/OTOLEAD/pull/23) | [FRONT-01] Razor kabuğu, tema ve tasarım sistemi | `bdb7b63` | `6a31a89` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37738128117) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37738289651) |
| [#24](https://github.com/Kerimackgzz/OTOLEAD/pull/24) | [FRONT-02] Ürün, kampanya ve ICP onay sayfaları | `c1b59ab` | `0a2f6d9` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38367996186) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38368237648) |
| [#25](https://github.com/Kerimackgzz/OTOLEAD/pull/25) | [FRONT-03] Lead sonuç ekranı, filtreler ve detay paneli | `4cff9dc` | `5420fa1` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38707472561) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38709963410) |
| [#26](https://github.com/Kerimackgzz/OTOLEAD/pull/26) | [COORD-03] Record BACK-01 merge and contract handoff | `9985d15` | `fcbe830` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37327499307) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37327796756) |
| [#27](https://github.com/Kerimackgzz/OTOLEAD/pull/27) | [COORD-03] Publish API v1 contract | `d77f54f` | `3d594cb` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37737656732) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37737810719) |
| [#28](https://github.com/Kerimackgzz/OTOLEAD/pull/28) | [AI-01] LLM arayüzü, mock provider ve hata modeli | `5fefbd4` | `4233252` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38370619545) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38370885563) |
| [#29](https://github.com/Kerimackgzz/OTOLEAD/pull/29) | [AUTH-01] Giriş, kayıt ve erişim reddedildi görünümleri (Frontend) | `7626521` | `aa72489` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37738714460) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37739194935) |
| [#30](https://github.com/Kerimackgzz/OTOLEAD/pull/30) | [COORD] Update status after API v1 and FRONT-01 merges | `0b63c05` | `33c3f35` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37739404929) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37739563753) |
| [#31](https://github.com/Kerimackgzz/OTOLEAD/pull/31) | [BACK-02] Tenant-safe Product and Campaign CRUD | `2da0b46` | `a124fbd` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38704357311) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38704605717) |
| [#32](https://github.com/Kerimackgzz/OTOLEAD/pull/32) | [AI-02] ICP prompt v1, JSON şeması ve analiz çıktı sözleşmesi | `08280d5` | `589f187` | CI öncesi | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38372725774) |
| [#33](https://github.com/Kerimackgzz/OTOLEAD/pull/33) | [COORD] Record BACK-02 and stacked PR review gates | `fd44fe2` | `07fe1a5` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37740142556) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/37740292045) |
| [#34](https://github.com/Kerimackgzz/OTOLEAD/pull/34) | [AI-03] CandidateSource arayüzü ve MockCandidateSource | `59cfe4f` | `f247887` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38373886761) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38703516215) |
| [#40](https://github.com/Kerimackgzz/OTOLEAD/pull/40) | [COORD] Record FRONT-02 merge and active gates | `cd222f0` | `1ea2d4d` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38368733622) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38370268273) |
| [#41](https://github.com/Kerimackgzz/OTOLEAD/pull/41) | [COORD] Record AI-01 merge and next gates | `312bda4` | `1198419` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38371233922) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38371453088) |
| [#42](https://github.com/Kerimackgzz/OTOLEAD/pull/42) | [COORD] Record AI-02 merge and next gates | `0ad012b` | `6745ecd` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38373176831) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38373453729) |
| [#43](https://github.com/Kerimackgzz/OTOLEAD/pull/43) | docs: record AI-03 merge and next gates | `65c9aaf` | `5987438` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38703832012) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38704033731) |
| [#44](https://github.com/Kerimackgzz/OTOLEAD/pull/44) | docs: record BACK-02 merge and FRONT-03 gate | `8201011` | `33aeedf` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38704892560) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38705138358) |
| [#45](https://github.com/Kerimackgzz/OTOLEAD/pull/45) | [COORD] Ajanlar arası HANDOFF protokolü ve agent-watch betiği | `50b1e69` | `0e3303b` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38706406655) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38706959628) |
| [#46](https://github.com/Kerimackgzz/OTOLEAD/pull/46) | [BACK-03] ICP onay akışı, ResearchJob, lead kalıcılığı ve null-aware skor | `459c04e` | `080b22d` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38712540195) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38713107360) |
| [#47](https://github.com/Kerimackgzz/OTOLEAD/pull/47) | docs: record FRONT-03 merge and BACK-03 gate | `623279a` | `22f835c` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38710365847) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38710670261) |
| [#48](https://github.com/Kerimackgzz/OTOLEAD/pull/48) | docs: record BACK-03 merge and AUTH/INTEG-01 gates | `352eed9` | `c38c184` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38713596921) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38713938744) |
| [#49](https://github.com/Kerimackgzz/OTOLEAD/pull/49) | [AUTH-01] Cookie kimlik doğrulama Backend: giriş, kayıt, çıkış | `fbd7906` | `9d965a2` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38715844072) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38716931383) |
| [#50](https://github.com/Kerimackgzz/OTOLEAD/pull/50) | docs: record AUTH-01 merge and align v1 contract with BACK-03 | `86711e9` | `f429bdc` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38717990222) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38718312317) |
| [#51](https://github.com/Kerimackgzz/OTOLEAD/pull/51) | [INTEG-01 AI 1/2] ILeadAnalysisService portu | `379be42` | `afa03c0` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38922822460) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/38924007657) |
| [#52](https://github.com/Kerimackgzz/OTOLEAD/pull/52) | [INTEG-01 AI 2/2] lead.analyze prompt v1, LeadAnalysisService ve mock | `55fd757` | `c732ad5` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39116772943) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39117727030) |
| [#53](https://github.com/Kerimackgzz/OTOLEAD/pull/53) | [INTEG-01] Backend: ICP mode=Ai ve ResearchJob yürütücüsü (mock/DEMO) | `81aabce` | `3633560` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39118207112) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39118676527) |
| [#54](https://github.com/Kerimackgzz/OTOLEAD/pull/54) | [INTEG-01] Backend: mock lead analizini ResearchJob yürütücüsüne bağla | `da5a795` | `fa4d68f` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39119898484) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39120271973) |
| [#55](https://github.com/Kerimackgzz/OTOLEAD/pull/55) | docs: record INTEG-01 completion (#51-#54) and ADR-020 | `06954e9` | `d8d4aea` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39120504299) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39120682837) |
| [#56](https://github.com/Kerimackgzz/OTOLEAD/pull/56) | [INTEG-02 hazırlık] ADR-019: düz GET /icp, analizsiz aday ve analysis.summary (DEMO) | `6fc454c` | `2c0f6ac` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39121191734) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39122651177) |
| [#57](https://github.com/Kerimackgzz/OTOLEAD/pull/57) | [INTEG-02] Süreç içi ApplicationWorkspaceDataSource ve AddApplicationWorkspace() | `26f331e` | `901b3a6` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39123890607) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39124640345) |
| [#58](https://github.com/Kerimackgzz/OTOLEAD/pull/58) | [INTEG-02] Backend: MVC controller'ları, hata sayfaları ve uçtan uca sayfa testi | `cdf60c1` | `924d204` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39127076500) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39128427871) |
| [#59](https://github.com/Kerimackgzz/OTOLEAD/pull/59) | [INTEG-03] Smoke workflow ve HTTP smoke betiği | `3354fc2` | `1892e70` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39130652097) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39130853695) |
| [#60](https://github.com/Kerimackgzz/OTOLEAD/pull/60) | [INTEG-03] smoke.ps1: HttpClient ile yönlendirmesiz istekler | `1805a2c` | `018b2e3` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39131188214) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39131409637) |
| [#61](https://github.com/Kerimackgzz/OTOLEAD/pull/61) | [INTEG-03] Backend: yapılandırma kapılı başlangıç migration'ı | `e82fa60` | `8684a5f` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39132603526) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39133332628) |
| [#62](https://github.com/Kerimackgzz/OTOLEAD/pull/62) | [INTEG-02] Araştırmayı başlat: düğme, iş durumu ve süreç içi araştırma çağrıları | `5afe7ca` | `b2f11fc` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39397315710) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39400600861) |
| [#63](https://github.com/Kerimackgzz/OTOLEAD/pull/63) | [INTEG-02] Backend: POST campaigns/{id}/research eylemi (#62 üzerine) | `ff14494` | `39ca6db` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39403852735) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39405433460) |
| [#64](https://github.com/Kerimackgzz/OTOLEAD/pull/64) | [INTEG-03] smoke: migration Database__MigrateOnStartup ile | `f891749` | `5cac65d` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39405835574) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39406532433) |
| [#65](https://github.com/Kerimackgzz/OTOLEAD/pull/65) | [TEST] PostgreSQL testlerini benzersiz veritabanlarına yalıt (aralıklı 42P07) | `c67904c` | `98d49e6` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39407961158) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/39408343189) |
| [#68](https://github.com/Kerimackgzz/OTOLEAD/pull/68) | [FIX] Kampanya oluştur/düzenle formu API'ye gidiyordu (415) | `c5d0396` | `0ffa908` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/41604749059) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/41610137916) |
| [#69](https://github.com/Kerimackgzz/OTOLEAD/pull/69) | [FIX] Onaylı ICP'de 'Değişiklikleri onayla' hiçbir şeyi kaydetmiyordu | `b77b99a` | `897fa0e` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/41610575309) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/41611038594) |
| [#70](https://github.com/Kerimackgzz/OTOLEAD/pull/70) | [AUTH] Parola göster/gizle düğmesi ve canlı parola kuralları | `55e6953` | `49fb8f7` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/41611430297) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/41611888913) |
| [#71](https://github.com/Kerimackgzz/OTOLEAD/pull/71) | [UI] Bilgilendirme metinleri mevcut teknolojiyle çelişmesin | `68d0a93` | `1d6ea1f` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/41612322501) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/41612718467) |
| [#72](https://github.com/Kerimackgzz/OTOLEAD/pull/72) | [UI] Araştırma sürerken 'Müşteriler aranıyor' yükleme ekranı | `cea88cf` | `d9e4d77` | [Validate](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/41613183369) | [main CI](https://github.com/Kerimackgzz/OTOLEAD/actions/runs/41613635868) |

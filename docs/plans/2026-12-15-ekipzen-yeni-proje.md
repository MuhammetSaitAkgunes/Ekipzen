# Ekipzen (yeni proje) — Yol haritası ve Faz 0–2 uygulama planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ekipzen'i "ay sonu personel kapanışı" ürünü olarak **yeni bir proje** olarak kurmak. Eski Ekipzen (`Ekipzen-arsiv`) yalnız parça alınacak bir kaynaktır. Korunmaz ve yeni projeye bağımlılık taşımaz.

**Architecture:** Yeni .NET 10 çözümü, alışılmış dört katman (Api / Application / Domain / Infrastructure) ve MediatR 12 ile kurulur; böylece hasat edilen kod az değişiklikle derlenir. Kiracı başına veritabanı korunur. **Paylaşılan veritabanı ve uygulamanın veritabanı oluşturma ve silme yeteneği kaldırılır.** Kiracı DB'sini her ortamda dışarıdan biri açar: üretimde panel, testte fikstür, geliştirmede betik. Uygulama yalnız "var olan boş DB'yi doğrula ve kur" işini yapar. Frontend, `Ekipzen UI` prototipidir.

**Tech Stack:** .NET 10 (SDK 10.0.405), ASP.NET Core 10, EF Core 10 + SQL Server (uyumluluk 150 / MSSQL 2019), ASP.NET Identity + JWT, MediatR 12.4.1, FluentValidation, ClosedXML, MailKit, Serilog, Swashbuckle; React 18 + TypeScript + Vite, react-router-dom, vitest.

**Spec:** "Ekipzen ürün tanımı" (Claude Docs, 15.12.2026), "Ekipzen daraltma raporu" (14.12.2026), kullanıcı kararları (15.12.2026, aşağıda).

## Kararlar (15.12.2026)

- Yeni proje; eski kod hasat kaynağı. Yaklaşım: **temiz iskelet + hasat**.
- **Yeni GitHub deposu** `Ekipzen`. Eski depo `Ekipzen-arsiv` adıyla yedek kalır. Depoyu oluşturma ve yeniden adlandırma işini kullanıcı yapar.
- Bordro motoru **alınmaz**. Kontrol modu zamanı gelince arşivden hasat edilir.
- Gerçek müşteri verisi yok. Platform ve kiracı için birer **temiz InitialCreate** migration'ı yazılır.
- Alınmayanlar: işe alım, risk merkezi ve analitik, aksiyon merkezi, İK rehberi (ve 40 komuttaki bağı), bordro ve pusula, ücret paketi sürümleme ve düzeltme akışları, ayrılış finansal hesabı, uyum modülü, abonelik, ekip yöneticisi rolü, eski frontend, `legacy-frontend/`, `raporlar/`, QuestPDF, Mapster.
- Tanıtım sayfası ayrı modelle üretilir: `Ekipzen UI/docs/tanitim-sitesi-prompt.md`.

## Global Constraints

- `net10.0`; `global.json` → `10.0.405`, `rollForward: latestFeature`. `TreatWarningsAsErrors=true`.
- Lisans tavanları: MediatR `[12.4.1,13.0.0)`, FluentAssertions `[7.0.0,8.0.0)`. Yeni üçüncü taraf paket yalnız ücretsiz lisansla ve plana yazılarak eklenir.
- EF Core `UseCompatibilityLevel(150)`. CI SQL imajı `mcr.microsoft.com/mssql/server:2019-latest`.
- Kiracı izolasyonu: kiracı başına DB, her kiracı tablosunda `TenantId` ve global query filter (kiracı bağlamı yoksa 0 satır), dosya alanı `tenant-{id}` öneki aktif kiracıdan. Self-servis kayıt yok; kiracıyı operatör açar.
- Turhost: 10 MSSQL = 1 platform + **en fazla 9 firma**. Veritabanı başına 1000 MB, toplam 5000 MB.
- Sözleşmeler: `/giris`, `/davet?…`, `/app/*`; API `api/` önekli; `POST /api/public/demo-requests` (hafıza #53).
- Hasat kuralı: Alınan her dosya yeni projede **okunarak** yeniden yazılır ya da kopyalanıp temizlenir. Rehber, bordro, işe alım ve ücret paketi referansı kalamaz. Dosya **testiyle birlikte** alınır; testsiz alınan koda en az bir test yazılır.
- Her görevin sonunda: `dotnet build -c Release`, `dotnet test`. Frontend görevlerinde ayrıca `tsc -b`, `oxlint`, `vitest run`, `vite build`.
- Git: küçük commit'ler. Push ve merge AGENTS.md'deki toplu onayla.

## Review Focus

1. **Hasat kalıntısı:** Taşınan kodda `Guidance`, `Payroll`, `Recruitment`, `Candidate`, `Compensation`, `Settlement` adlarının kalması. → Görev 0.3'teki mimari test `HasatKalintisiYok` bu adları tüm yeni derlemelerde arar.
2. **Yarım kalan kurulum:** Migration yarıda kesilirse DB artık boş değildir. Aynı kiracı için devam edebilmeli, başka kiracı o DB'yi alamamalı. → Görev 1.4 `Kurulum_YarimKalan_AyniKiraciIcinDevamEder`.
3. **SQL 2019'da çalışmayan SQL:** Yerel makine SQL 2022. → Uyumluluk 150 ve CI'da 2019 imajı (Görev 0.2).
4. **Kiracı bağlamı olmadan sorgu:** Paylaşılan DB kalkınca kiracısız `AppDbContext` kullanımı sessizce boş liste değil, açık hata vermeli. → Görev 1.3 `KiraciBaglamiYok_AppDbContext_AcikHata`.
5. **Davet ve oturum:** E-postadaki `/davet` bağlantısı ve 401 → refresh → tekrar akışı yeni frontend'de çalışmalı. → Görev 2.2 testleri.

---

## Yol haritası

| Faz | Kapsam | Plan |
|---|---|---|
| **0** | Depolar, .NET 10 iskeleti, CI, mimari testler | bu belge |
| **1** | Platform, kiracı, kimlik ve hazır DB ile kurulum (hasat + yeni) | bu belge |
| **2** | Frontend iskeleti: prototip, yönlendirme, oturum, API istemcisi | bu belge |
| 3 | Personel kartı (Luca zorunlu alanları), Excel ile toplu aktarım, özlük arşivi (8 sabit kategori, zorunlu evrak, geçerlilik hatırlatması, varsayılan 5 yıl saklama, firma bazında değiştirilebilir), erişim kaydı | ayrı plan |
| 4 | İzin (defter hasadı), resmi tatiller, çalışma düzeni, istisnayla puantaj, ödemeler ve kesintiler | ayrı plan |
| 5 | Ay sonu kapanışı: kontrol listesi, firma onayı, kilit, gerekçeli yeniden açma; Luca personel ve puantaj Excel'i (sunucuda) | ayrı plan |
| 6 | Mali müşavir rolü: platform düzeyinde kimlik, firma onaylı erişim ve kaydı, portföy, toplu hatırlatma | ayrı plan |
| 7 | Turhost yayını ve pilot kabulü | ayrı plan |
| sonra | Bordro kontrol modu (arşivden hasat) | — |

---

## Faz 0 — Depolar ve iskelet

### Görev 0.1 — Depo ve klasör düzeni

- [ ] **Kullanıcı:** GitHub'da `Ekipzen` deposunu `Ekipzen-arsiv` olarak yeniden adlandırır, ardından boş bir `Ekipzen` deposu açar.
- [ ] Yerel: `Pixmod Base Folder/Ekipzen` (eski klon) → `Pixmod Base Folder/Ekipzen-arsiv`; uzak depo adresi yeni ada güncellenir. Arşivde commit atılmaz.
- [ ] Yeni yerel depo: `Pixmod Base Folder/Ekipzen`, `git init -b main`, uzak depo adı `ekipzen`.
- [ ] Yerleşim:
  - `backend/`: `Ekipzen.sln`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `src/`, `tests/`
  - `frontend/`: Faz 2
  - `docs/`
  - `.github/workflows/ci.yml`
  - `AGENTS.md`, `CLAUDE.md`, `README.md`
- [ ] `AGENTS.md`: arşivden yalnız Git iş akışı ve Project Memory bölümleri, yeni yollarla. Hasat kuralı eklenir. Project Memory kanonik yolu kullanıcı tarafından yeni klasöre güncellenir; o zamana kadar hafızaya yazılmaz.
- [ ] Bu plan `docs/plans/` altına taşınır. Commit: `chore: yeni Ekipzen deposu`.

### Görev 0.2 — .NET 10 çözüm iskeleti ve CI

**Files:**
- Create: `backend/global.json`, `backend/Directory.Build.props` (`net10.0`, `Nullable`, `ImplicitUsings`, `TreatWarningsAsErrors=true`, `InvariantGlobalization=false`)
- Create: `backend/Directory.Packages.props`. Yalnız şu paketler:
  - EF Core 10.0.x (SqlServer, Design), Identity.EntityFrameworkCore 10.0.x, JwtBearer 10.0.x, HealthChecks.EntityFrameworkCore 10.0.x
  - `System.IdentityModel.Tokens.Jwt` (JwtBearer 10 ile uyumlu 8.x)
  - MediatR `[12.4.1,13.0.0)`, FluentValidation.DependencyInjectionExtensions 11.11.0, ClosedXML 0.104.2, MailKit 4.16.0
  - Serilog.AspNetCore 8.0.3, Serilog.Sinks.Console 6.0.0, Swashbuckle.AspNetCore 7.2.0
  - Test: Microsoft.NET.Test.Sdk, xunit 2.9.2, xunit.runner.visualstudio, coverlet.collector, FluentAssertions `[7.0.0,8.0.0)`, Microsoft.AspNetCore.Mvc.Testing 10.0.x
- Create: `src/Ekipzen.Domain`, `src/Ekipzen.Application`, `src/Ekipzen.Infrastructure`, `src/Ekipzen.Api`, `tests/Ekipzen.Tests.Unit`, `tests/Ekipzen.Tests.Integration`
- Create: `src/Ekipzen.Api/Program.cs` (Serilog, ProblemDetails, `/health`, Swagger yalnız Development)
- Create: `.github/workflows/ci.yml`. Arşivdeki yapı korunur; SQL imajı 2019-latest, `setup-dotnet` `global-json-file`, `-warnaserror`, TRX artefaktı.

- [ ] Test `SaglikUcu_200Doner` (entegrasyon, `WebApplicationFactory`).
- [ ] `dotnet build -c Release`, `dotnet test`. Commit: `chore(backend): .NET 10 iskeleti ve CI`.

### Görev 0.3 — Mimari ve lisans testleri

**Files:** `tests/Ekipzen.Tests.Unit/Mimari/PaketLisansTavaniTests.cs`, `HasatKalintisiYokTests.cs`, `KatmanBagimliligiTests.cs`

- [ ] `PaketLisansTavaniTests`: `Directory.Packages.props` dosyasını XML olarak okur. MediatR aralığının üst sınırı en fazla 13.0.0 (hariç), FluentAssertions için en fazla 8.0.0 (hariç) olmalı. Paket listesinde QuestPDF, Mapster, AutoMapper ve MassTransit bulunmamalı.
- [ ] `HasatKalintisiYokTests`: Yeni derlemelerdeki tüm tip ve namespace adlarında `Guidance`, `Payroll`, `Recruitment`, `Candidate`, `Compensation`, `Settlement`, `Offboarding` geçmez (reflection ile).
- [ ] `KatmanBagimliligiTests`: Domain hiçbir projeye, Application yalnız Domain'e başvurur (derleme referanslarıyla).
- [ ] Kırmızıyı gör (geçici yanlış sürümle), düzelt, commit: `test: mimari ve lisans koruma testleri`.

---

## Faz 1 — Platform, kiracı, kimlik

### Hasat listesi (kaynak: `Ekipzen-arsiv`, `main` @ `f05fcc2`)

| Alınacak | Kaynak | Uyarlama |
|---|---|---|
| Temel tipler | `Domain/Common/*` (BaseEntity, AuditableEntity, IAuditable, ITenantScoped) | olduğu gibi |
| Kiracı | `Domain/Entities/Tenancy/*`, `Infrastructure/Tenancy/*` (Registry, Directory, AccessGuard, SchemaGuard, SchemaInitializer, ScopeFactory, ConnectionResolver) | ConnectionResolver paylaşılan DB dalı olmadan; Namer silinir; Provisioner yeniden yazılır (Görev 1.4) |
| Kiracı komutları | `Application/Features/Tenancy/*` | Provision yeniden yazılır; Freeze/Unfreeze, Migrate, Stuck, SchemaStatus, ResendInvite, RebuildDirectory alınır; Purge uyarlanır |
| Kimlik | `Infrastructure/Identity/*` (IdentityService, JwtTokenService, JwtOptions, ApplicationUser, UserDirectorySource, IdentityProvisioningProcessor), `Domain/Entities/Identity/*` | işe alım ve ayrılış referansları çıkar; roller yeniden adlandırılır |
| Oturum uçları | `Application/Features/Auth/*`, `AuthController`, `MeController` | rehber ve bordro referansları çıkar |
| Platform DB | `PlatformDbContext` (Tenants, Directory, RefreshTokens) | GuidanceContentRevisions ve Subscriptions çıkar |
| Kiracı DB | `AppDbContext` iskeleti, `AuditableEntityInterceptor`, `TenantId` query filter yansıması, `SqlServerDatabaseLock`, `AuditLog` | 70 DbSet yerine yalnız bu fazın tabloları |
| API altyapısı | `Middleware/*` (GlobalExceptionHandler, TenantAccessMiddleware), `Services/CurrentUser`, `CurrentTenant`, `IdentityProvisioningRetryService`, `TenantSchemaCheckService`, `UnverifiedTenantCleanupService`, `Hosting/PilotHosting`, `ProductionConfiguration` | SPA fallback yeni yollara; eski hash yönlendirmesi çıkar |
| E-posta, dosya | `Infrastructure/Email/*`, `Infrastructure/Storage/LocalFileStorage` | olduğu gibi |
| Demo talebi | `Features/DemoRequests`, `PublicController` | olduğu gibi |
| Testler | birim `Tenancy` (5), `Identity`, `Email`, `Storage`, `Persistence`; entegrasyon `Tenancy` (23), `Auth` (3), `Middleware`, `Hosting` (2), `Email`, `DemoRequests`, `EkipzenApiFactory` | DB oluşturan fikstür panel adımını taklit edecek şekilde değişir |

**Roller:** `company-admin` (firma yetkilisi; eski `hr-admin`), `employee`. `advisor` Faz 6'da gelir. Politikalar `CompanyAdminOnly` ve `Authenticated`.

### Görev 1.1 — Temel tipler ve platform veritabanı

- [ ] Domain temel tiplerini, kiracı entity'lerini (`Tenant`, `TenantDirectoryEntry`, `TenantStatus` + yeni `AwaitingDatabaseRemoval`) ve `RefreshToken`'ı al.
- [ ] `PlatformDbContext`. `Tenants.DatabaseName` **zorunlu** ve **benzersiz indeksli**; `Slug` benzersiz.
- [ ] Platform `InitialCreate` migration'ı.
- [ ] Testler: `Platform_DatabaseName_Benzersiz`, `Platform_Slug_Benzersiz`.
- [ ] `dotnet test`, commit.

### Görev 1.2 — Kimlik, oturum ve e-posta

- [ ] Kimlik, JWT, refresh, davet, şifre belirleme, `Auth`/`Me` uçları, e-posta ve demo talebi hasadı. Roller yeni adlarıyla.
- [ ] Hasatla gelen Auth, Email ve DemoRequests testleri yeşil.
- [ ] Commit.

### Görev 1.3 — Kiracı DB'si, izolasyon ve bağlantı

- [ ] `AppDbContext` (bu fazda yalnız Identity tabloları, `AuditLog`, `IdentityProvisioningOperation`), `TenantId` filtresi, interceptor, kiracı `InitialCreate` migration'ı.
- [ ] `TenantConnectionResolver`: Kiracı bağlamı yoksa **istisna fırlatır**; paylaşılan DB yoktur. Bağlantı, `ConnectionStrings:TenantServer` şablonundan katalog adını değiştirerek kurulur. `ConnectionStrings:Tenant_{slug}` tanımlıysa öncelik ondadır; Turhost her DB'ye ayrı kullanıcı verirse kullanılır.
- [ ] Sağlık kontrolü yalnız platform DB'yi yoklar.
- [ ] Testler:
  - `KiraciBaglamiYok_AppDbContext_AcikHata`
  - `KiraciyaOzelBaglantiDizesi_Oncelikli`
  - `IkiKiraci_BirbirininVerisiniGormez` (hasattan)
  - `TenantAccessMiddleware` testleri (hasattan)
- [ ] Commit.

### Görev 1.4 — Hazır veritabanıyla kiracı kurulumu (tek yol)

`POST /api/tenants` (X-Platform-Key) gövdesi: `companyName`, `slug`, `adminName`, `adminEmail`, **`databaseName`**. Sıra:

1. Doğrulama: ad deseni `^[A-Za-z0-9_]{1,128}$`, e-posta başka kiracıda yok, slug ve `databaseName` platformda yok. Aynı kiracının `Provisioning` durumunda yarım kalmış kaydı devam olarak kabul edilir.
2. Platform, tek transaction: kiracı satırı `Provisioning` + e-posta rezervasyonu.
3. `ITenantDatabasePreparer.VerifyAsync(databaseName, tenantId)`. **`master` kataloğuna gitmez.** Sırayla:
   - bağlanılabiliyor
   - DB boş ya da yalnız bu kiracının yarım kurulumu var
   - collation `Turkish_CI_AS`; boşsa `ALTER DATABASE CURRENT COLLATE` denenir
   - recovery `FULL`; değilse `ALTER DATABASE CURRENT SET RECOVERY FULL` denenir, yetki yoksa anlaşılır hata
4. Migration, roller, şifresiz `company-admin` ve davet e-postası.
5. Durum `Active`.

**Purge:** Dosyalar, refresh token'lar, dizin girdileri ve platform satırı silinir. Kiracı DB'sine dokunulmaz; kiracı `AwaitingDatabaseRemoval` durumunda kalır ve `GET /api/tenants/awaiting-removal` ile listelenir. Operatör DB'yi panelden siler, ardından `DELETE /api/tenants/{id}/record` çağrısı kaydı kapatır. **Bir DB asla yeniden kullanılmaz.**

**Kapasite:** `GET /api/tenants/capacity` → `{ used, max }`. `max` değeri `Tenancy:MaxTenantDatabases` ayarından gelir (Turhost için 9).

**Geliştirme:** `scripts/yeni-kiraci-db.ps1 -Name Ekipzen_demo` yerel SQL'de boş DB açar (`sqlcmd`, Turkish_CI_AS, FULL). Test fikstürü aynı adımı kendisi yapar.

**Files:** `Application/Common/Interfaces/ITenantDatabasePreparer.cs`, `Infrastructure/Tenancy/SqlServerTenantDatabasePreparer.cs`, `Application/Features/Tenancy/TenantOnboarding.cs`, `Commands/ProvisionTenantCommand.cs`, `Commands/PurgeTenantCommand.cs`, `Infrastructure/Persistence/TenantPurger.cs`, `Api/Controllers/TenancyController.cs`, `scripts/yeni-kiraci-db.ps1`, `tests/Ekipzen.Tests.Integration/Tenancy/KurulumTests.cs`

- [ ] Testler (önce kırmızı):
  - `Kurulum_BosDb_KiraciAktifOlur`
  - `Kurulum_DbYok_AnlasilirHata`
  - `Kurulum_BaskaKiraciyaBagliDb_Reddedilir`
  - `Kurulum_VeriIcerenDb_Reddedilir`
  - `Kurulum_YarimKalan_AyniKiraciIcinDevamEder`
  - `Kurulum_CollationFarkliBosDb_Duzeltilir`
  - `Kurulum_RecoverySimple_FullYapilir`
  - `Kurulum_DatabaseNameEksik_400`
  - `Kurulum_KapasiteDolu_409`
  - `Purge_DbyeDokunmaz_AwaitingDatabaseRemoval`
  - `SelfServisKayitYok` (hasattan, `POST /api/tenants/signup` → 404)
- [ ] Uygula, `dotnet test`, commit: `feat(tenancy): hazır veritabanıyla kiracı kurulumu`.

---

## Faz 2 — Frontend iskeleti

### Görev 2.1 — Prototipi taşı

- [ ] `Ekipzen UI` → `frontend/`: `src/`, `public/`, `index.html`, `tsconfig.json`, `package.json`, `README.md`, `docs/*.png`, `docs/tanitim-sitesi-prompt.md`. Alınmayacaklar: `dist`, `output`, `.playwright-cli`, `Ekipzen.zip`, `Ekipzen.html`, `node_modules`, `scripts/demo.mjs`.
- [ ] `package.json`. Ekle: `react-router-dom`, `vitest`, `@testing-library/react`, `@testing-library/jest-dom`, `@testing-library/user-event`, `jsdom`, `oxlint`, `openapi-typescript`. Script'ler: `build: tsc -b && vite build`, `test`, `lint`, `gen:api`.
- [ ] Örnek veri ve "Örnek durumlar" menüsü yalnız `VITE_DEMO=1` derlemesinde. Test `DemoKapaliyken_OrnekDurumMenusuYok`.
- [ ] Commit.

### Görev 2.2 — Yönlendirme, oturum, API istemcisi

- [ ] `src/app/router.tsx`. Yollar: `/` (tanıtım sayfası gelene kadar `/giris`'e yönlendirir), `/giris`, `/davet`, `/app/*` (prototip panelleri; oturum ister).
- [ ] Arşivden hasat ve yeni token'larla yeniden stil: `api/client.ts`, `session.ts`, `writeRecovery.ts`, `auth/LoginPage`, `AcceptInvitePage`, `AuthContext`, `guards`, testleriyle birlikte.
- [ ] `vite.config.ts`: `/api` proxy, vitest. `npm run gen:api` → `src/api/schema.d.ts` (yalnız Faz 1 uçları).
- [ ] Testler:
  - `OturumsuzApp_GiriseYonlenir`
  - `DavetBaglantisi_SifreEkraniniAcar`
  - `Yanit401_RefreshSonrasiTekrarDener` (hasattan)
  - `GirisBasarili_RolAnaSayfasinaGider`
- [ ] Backend: `PublishEkipzenFrontend` MSBuild hedefi (arşivden) ve SPA fallback; `dotnet publish -p:BuildFrontendForPublish=true` ile doğrula.
- [ ] CI frontend job'ı: `npm ci`, `npm audit --audit-level=moderate`, `tsc -b`, `oxlint`, `vitest run`, `build`.
- [ ] Commit: `feat(frontend): yeni arayüz, yönlendirme ve oturum`.

---

## Turhost'tan öğrenilecekler

1. ASP.NET Core **10** Hosting Bundle kurulu mu?
2. Panelden DB açarken collation seçilebiliyor mu? Varsayılan ne?
3. Tek SQL kullanıcısı birden fazla DB'ye erişebiliyor mu, yoksa her DB'nin ayrı kullanıcısı mı var?
4. DB kullanıcısı `ALTER DATABASE CURRENT SET RECOVERY` ve `COLLATE` yapabiliyor mu?
5. **Saatlik log yedeği alınabiliyor mu?** Alınamıyorsa FULL recovery log dosyasını DB kotasına (1000 MB) kadar büyütür. O durumda RPO 1 saat hedefi bu pakette tutulamaz; SIMPLE + günlük sağlayıcı yedeği kararı gerekir.

## Taban ölçüm (arşiv, .NET 9 — referans)

Backend birim 101/101, entegrasyon 353/353, derleme 0 uyarı. Eski frontend 640/643 (3 kırık). Hasatla gelen testler yeni projede yeşil koşmalıdır.

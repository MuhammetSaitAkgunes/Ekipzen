# Ekipzen

Personel özlük arşivi: firma personel bilgisini ve evrakını kategorili olarak tutar, mali müşavir
yetkili olduğu firmaları ve eksik belgeleri tek yerden görür.

Amaç, kapsam, güncel durum ve karar günlüğü: [CONTEXT.md](CONTEXT.md).

| Klasör | İçerik |
|---|---|
| `backend/` | .NET 10 API (Api / Application / Domain / Infrastructure) ve testler |
| `frontend/` | React + TypeScript arayüz ve testleri |
| `docs/plans/` | Uygulama planları |

## Geliştirme

```powershell
cd backend
dotnet build
dotnet test
```

API'yi çalıştırmak için anahtarları bir kez üretin; depoya yazılmazlar. `Operator:Key` yalnız firma
kurulumu ve erişim açmak için gerekir:

```powershell
foreach ($ad in "Jwt:Secret", "Operator:Key") {
  $anahtar = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
  dotnet user-secrets set $ad $anahtar --project src/Ekipzen.Api
}
dotnet run --project src/Ekipzen.Api
```

Arayüz ayrı bir pencerede çalışır (Node 22.22 ya da üstü) ve `/api` isteklerini API'ye iletir. Davet
bağlantıları `http://localhost:5173` adresine kurulur:

```powershell
cd frontend
npm ci
npm run dev
```

Denetimler CI'dakiyle aynıdır: `npm run typecheck`, `npm run lint`, `npm test`.

Geliştirmede e-postalar `src/Ekipzen.Api/App_Data/outbox`, Data Protection anahtarları
`src/Ekipzen.Api/App_Data/keys` klasörüne yazılır.

Entegrasyon testleri yerel SQL Server'a bağlanır (`Server=localhost;Trusted_Connection=True`).
Başka bir sunucu için `EKIPZEN_TEST_SQL` ortam değişkenini ayarlayın.

Testler kendi veritabanını açar ve siler.

Yeni migration eklemek için (platform ve firma veritabanlarının geçmişi ayrıdır):

```powershell
dotnet ef migrations add <Ad> --context PlatformDbContext --output-dir Platform/Migrations `
  --project src/Ekipzen.Infrastructure --startup-project src/Ekipzen.Infrastructure
dotnet ef migrations add <Ad> --context TenantDbContext --output-dir Tenancy/Migrations `
  --project src/Ekipzen.Infrastructure --startup-project src/Ekipzen.Infrastructure
```

## Firma kurulumu

1. Panelden boş bir veritabanı açın. Harmanlaması `Turkish_CI_AS` olmalı; boş veritabanında
   `ALTER DATABASE [ad] COLLATE Turkish_CI_AS` ile değiştirilebilir.
2. Platform bağlantısındaki SQL kullanıcısını bu veritabanında `db_owner` yapın. Firma
   veritabanları platformla aynı sunucuda durur ve aynı kullanıcıyla açılır.
3. [operator.http](backend/src/Ekipzen.Api/operator.http) içindeki isteği gönderin.

Uygulama veritabanını doğrular, tabloları kurar, firma yetkilisini davet eder ve firmayı açar. Boş
olmayan, başka firmaya ait ya da açılamayan veritabanı reddedilir. Kurulum yarıda kalırsa aynı istek
yeniden gönderilir, kaldığı yerden sürer.

## Erişim açma ve kapama

İstekler aynı dosyadadır: [operator.http](backend/src/Ekipzen.Api/operator.http).

- **Müşavir:** firmanın yazılı onayını veren kişi ve onay tarihi zorunludur, eksikse erişim açılmaz.
- **Davet yenileme:** aynı istek yeniden gönderilir; ikinci erişim açılmaz.
- **Yanlış açılan erişim:** kapatılır, doğrusu açılır. Açık bir erişimin rolü ya da onayı değiştirilmez.
- **Kapatma:** kişinin sonraki isteği 404 alır. Kayıt silinmez. Müşavirin kapatılan erişimi aynı onayla
  yeniden açılmaz; onay veren kişi ya da tarih yeni olmalı.
- **Rol:** `CompanyAdmin` yalnız firmanın kendi yetkilisi içindir ve onay istemez.

## İki adımlı giriş ve unutulan parola

Firma verisine yalnız iki adımlı girişi kurmuş kişi ulaşır; kurmamış olan 403 ve
`code: two_factor_setup_required` alır. Kişi, telefonundaki herhangi bir doğrulama uygulamasını (TOTP) kullanır.

- **Kurulum:** `POST /api/auth/two-factor/setup` anahtarı verir, `POST /api/auth/two-factor/enable` parola
  ve ilk kodla açar. Kişinin eski oturumları kapanır.
- **Giriş:** kodsuz istek `code: two_factor_required` döner, aynı istek `code` alanıyla yinelenir. Her kod
  bir kez kullanılır. Beş hatalı kod girişi 15 dakika kapatır.
- **Unutulan parola:** `POST /api/auth/forgot-password` 1 saat geçerli bir bağlantı gönderir, yanıt hesap
  olmasa da aynıdır. `POST /api/auth/reset-password` parolayı değiştirir ve bütün oturumları kapatır;
  girişte kod yine gerekir.
- **Kayıp telefon:** operatör sıfırlar, istek [operator.http](backend/src/Ekipzen.Api/operator.http)
  içindedir. Önce kişiyi önceden kayıtlı numarasından arayın. Kişi yeni telefonunu kurana kadar
  hiçbir firmaya ulaşamaz.

## Firma verisi

Firma verisi `/api/firmalar/{firmaId}/...` altındadır. Oturum, iki adımlı giriş ve erişim
her istekte kontrol edilir; açık erişimi olmayan 404, veritabanı o an açılamayan firma 503 döner.

`GET /api/firmalar` kişinin girebildiği firmaları ada göre sıralı verir. O an açılamayan ya da 5 saniyede
yanıt vermeyen firma `available: false` ile listede kalır, nedeni günlüktedir.

## Üretim ayarları

Eksik ya da güvensiz ayarla uygulama açılmaz; hata yalnız ayarın adını söyler. Kurallar
`ProductionConfiguration` içindedir. Sırlar ortam değişkeniyle verilir (`Jwt__Secret` gibi).

| Ayar | Beklenen |
|---|---|
| `Jwt:Secret` | En az 32 karakter, rastgele |
| `AllowedHosts`, `App:BaseUrl` | Açık alan adı ve onun HTTPS adresi (davet bağlantısı bununla kurulur) |
| `ConnectionStrings:PlatformConnection` | Şifreli, sertifikası doğrulanan bağlantı; `sa` olmaz |
| `Email:Mode`, `Smtp:*` | `smtp`; `Host`, `Port`, `User`, `Password`, `From` |
| `DataProtection:KeysPath` | Yayın klasörünün dışında, önceden açılmış kalıcı klasör |
| `DataProtection:CertificatePath`, `CertificatePassword` | Anahtarları şifreleyen RSA sertifikası (PFX) |
| `Operator:Key` | İsteğe bağlı, en az 32 rastgele karakter. Yoksa firma kurulumu ve erişim açma kapalıdır |

Anahtar klasörü ve sertifika yedeklenir, eski anahtar silinmez: kaybolurlarsa gönderilmiş davetler
açılmaz, doğrulama uygulamalarının anahtarı okunamaz (operatörün herkesi sıfırlaması gerekir), ileride şifrelenecek
veri de kaybolur.

## Yayın paketi

```powershell
dotnet publish backend/src/Ekipzen.Api -c Release -r win-x64 --self-contained false `
  -o yayin -p:BuildFrontendForPublish=true
```

Arayüz de derlenir ve `wwwroot` içinde pakete girer; API ile aynı adresten açılır. Sayfa adresleri
(`/giris`, `/app/f/12`) `index.html`'e düşer, `/api` ve `/health` düşmez. Klasör IIS'e olduğu gibi konur.

15 Aralık yol haritası (kapsamı 24 Aralık'ta değişti, teknik ayrıntı için): [docs/plans/2026-12-15-ekipzen-yeni-proje.md](docs/plans/2026-12-15-ekipzen-yeni-proje.md).

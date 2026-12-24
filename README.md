# Ekipzen

Personel özlük arşivi: firma personel bilgisini ve evrakını kategorili olarak tutar, mali müşavir
yetkili olduğu firmaları ve eksik belgeleri tek yerden görür.

Amaç, kapsam, güncel durum ve karar günlüğü: [CONTEXT.md](CONTEXT.md).

| Klasör | İçerik |
|---|---|
| `backend/` | .NET 10 API (Api / Application / Domain / Infrastructure) ve testler |
| `frontend/` | React + TypeScript arayüz (henüz yok) |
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

Firma verisi `/api/firmalar/{firmaId}/...` altındadır. Erişim her istekte kontrol edilir; açık erişimi
olmayan 404, veritabanı o an açılamayan firma 503 döner.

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
açılmaz, ileride şifrelenecek veri de okunamaz.

15 Aralık yol haritası (kapsamı 24 Aralık'ta değişti, teknik ayrıntı için): [docs/plans/2026-12-15-ekipzen-yeni-proje.md](docs/plans/2026-12-15-ekipzen-yeni-proje.md).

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

API'yi çalıştırmak için imza anahtarını bir kez üretin; anahtar depoya yazılmaz:

```powershell
$anahtar = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
dotnet user-secrets set "Jwt:Secret" $anahtar --project src/Ekipzen.Api
dotnet run --project src/Ekipzen.Api
```

Geliştirmede e-postalar `src/Ekipzen.Api/App_Data/outbox`, Data Protection anahtarları
`src/Ekipzen.Api/App_Data/keys` klasörüne yazılır.

Entegrasyon testleri yerel SQL Server'a bağlanır (`Server=localhost;Trusted_Connection=True`).
Başka bir sunucu için `EKIPZEN_TEST_SQL` ortam değişkenini ayarlayın.

Testler kendi veritabanını açar ve siler.

Platform veritabanına yeni migration eklemek için:

```powershell
dotnet ef migrations add <Ad> --context PlatformDbContext --output-dir Platform/Migrations `
  --project src/Ekipzen.Infrastructure --startup-project src/Ekipzen.Infrastructure
```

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

Anahtar klasörü ve sertifika yedeklenir, eski anahtar silinmez: kaybolurlarsa gönderilmiş davetler
açılmaz, ileride şifrelenecek veri de okunamaz.

15 Aralık yol haritası (kapsamı 24 Aralık'ta değişti, teknik ayrıntı için): [docs/plans/2026-12-15-ekipzen-yeni-proje.md](docs/plans/2026-12-15-ekipzen-yeni-proje.md).

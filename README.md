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

Entegrasyon testleri yerel SQL Server'a bağlanır (`Server=localhost;Trusted_Connection=True`).
Başka bir sunucu için `EKIPZEN_TEST_SQL` ortam değişkenini ayarlayın.

Testler kendi veritabanını açar ve siler.

Platform veritabanına yeni migration eklemek için:

```powershell
dotnet ef migrations add <Ad> --context PlatformDbContext --output-dir Platform/Migrations `
  --project src/Ekipzen.Infrastructure --startup-project src/Ekipzen.Infrastructure
```

15 Aralık yol haritası (kapsamı 24 Aralık'ta değişti, teknik ayrıntı için): [docs/plans/2026-12-15-ekipzen-yeni-proje.md](docs/plans/2026-12-15-ekipzen-yeni-proje.md).

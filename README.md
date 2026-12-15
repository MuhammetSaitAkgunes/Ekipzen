# Ekipzen

Ay sonu personel kapanışı: KOBİ izin, puantaj ve özlük evrakını toplar; ay sonunda firma
kapanışı onaylar; mali müşavir Luca'ya aktarılabilir Excel dosyalarını indirir.

| Klasör | İçerik |
|---|---|
| `backend/` | .NET 10 API (Api / Application / Domain / Infrastructure) ve testler |
| `frontend/` | React + TypeScript arayüz (Faz 2) |
| `docs/plans/` | Uygulama planları |

## Geliştirme

```powershell
cd backend
dotnet build
dotnet test
```

Entegrasyon testleri yerel SQL Server'a bağlanır (`Server=localhost;Trusted_Connection=True`).
Başka bir sunucu için `EKIPZEN_TEST_SQL` ortam değişkenini ayarlayın.

Yol haritası ve kararlar: [docs/plans/2026-12-15-ekipzen-yeni-proje.md](docs/plans/2026-12-15-ekipzen-yeni-proje.md).

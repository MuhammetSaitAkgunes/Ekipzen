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

Platform veritabanını (kullanıcı, firma, erişim) bir kez kurun; uygulama bunu kendisi yapmaz. Son
komut, yeni platform migration'ı geldiğinde de çalıştırılır:

```powershell
dotnet tool install --global dotnet-ef --version "10.0.*"
sqlcmd -S localhost -E -Q "CREATE DATABASE EkipzenPlatform COLLATE Turkish_CI_AS"
dotnet ef database update --context PlatformDbContext `
  --connection "Server=localhost;Database=EkipzenPlatform;Trusted_Connection=True;TrustServerCertificate=True" `
  --project src/Ekipzen.Infrastructure --startup-project src/Ekipzen.Infrastructure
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

`dotnet run` geliştirme ayarlarıyla (`launchSettings.json`) `http://localhost:5000` adresinde açılır. Paketten ya da
`--no-launch-profile` ile başlayan uygulama üretim ayarlarını ister.

Arayüz ayrı bir pencerede çalışır (Node 22.22 ya da üstü) ve `/api` isteklerini API'ye iletir. Davet
bağlantıları `http://localhost:5173` adresine kurulur:

```powershell
cd frontend
npm ci
npm run dev
```

Denetimler CI'dakiyle aynıdır: `npm run typecheck`, `npm run lint`, `npm test`.

Geliştirmede e-postalar `src/Ekipzen.Api/App_Data/outbox`, Data Protection anahtarları
`src/Ekipzen.Api/App_Data/keys`, özlük belgeleri `src/Ekipzen.Api/App_Data/belgeler` klasörüne yazılır.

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

Firma migration'ı yayımlanınca kurulu firmalar [tabloları güncellenene kadar](#yeni-sürüm-yayımlama) kapalı kalır.

## Firma kurulumu

1. Panelden boş bir veritabanı açın. Harmanlaması `Turkish_CI_AS` olmalı; boş veritabanında
   `ALTER DATABASE [ad] COLLATE Turkish_CI_AS` ile değiştirilebilir.
2. Platform bağlantısındaki SQL kullanıcısını bu veritabanında `db_owner` yapın. Firma
   veritabanları platformla aynı sunucuda durur ve aynı kullanıcıyla açılır.
3. [operator.http](backend/src/Ekipzen.Api/operator.http) içindeki isteği gönderin.

Uygulama veritabanını doğrular, tabloları kurar, firma yetkilisini davet eder ve firmayı açar. Boş
olmayan, başka firmaya ait ya da açılamayan veritabanı reddedilir. Kurulum yarıda kalırsa aynı istek
yeniden gönderilir, kaldığı yerden sürer.

## Yeni sürüm yayımlama

Sürüm yeni bir firma tablosu ya da sütunu getiriyorsa, kurulu firmaların tabloları operatörün isteğiyle güncellenir.
Bu istek gelene kadar o firmalar 503 döner; eski tablolara yeni kodla yazılmaz.

1. Yeni platform migration'ı varsa önce onu uygulayın ([platform veritabanı](#platform-veritabanı)).
2. Paketi yayımlayın.
3. Firmalar kapalıyken panelden veritabanlarının yedeğini alın. Uygulama yedek almaz.
4. [operator.http](backend/src/Ekipzen.Api/operator.http) içindeki "Tabloları güncelleme" isteğini gönderin.
5. Yanıtta `completed: false` ise güncellenemeyen firmanın satırında nedeni (`reason`) yazar. Sorunu giderip aynı
   isteği yeniden gönderin; yalnız eksik kalanlar uygulanır.

| `outcome` | Anlamı |
|---|---|
| `Upgraded` | Tablolar güncellendi, firma açık. Uygulananlar `appliedMigrations` içinde |
| `AlreadyCurrent` | Yapılacak bir şey yoktu |
| `Skipped` | Firma açık değil, dokunulmadı. Yarım kurulum kendi isteğiyle sürer; bakımdaki firma açılınca istek yinelenir |
| `Failed` | Güncelleme tamamlanmadı, firma kapalı. Hata veren migration geri alınır; ondan önce uygulananlar kalıcıdır ve `appliedMigrations` içindedir. Veri yerinde durur, öteki firmalar etkilenmez |

Yanıt hiç gelmezse (istemcinin süresi dolabilir) aynı isteği yeniden gönderin. Başlanmış firma sunucuda tamamlanır;
hâlâ sürüyorsa yanıt bunu söyler, biraz sonra yineleyin.

Paketin eski sürümüne dönmek tabloları geri almaz ve eski paket, tabloları ilerlemiş firmayı açık sayar. Güncelleme
isteği bir kez bile gönderildiyse eskiye dönerken bütün firma veritabanları da yedekten döner. Hangisinin ilerlediğine
yanıttan karar vermeyin: `appliedMigrations` yalnız o istekte uygulananları gösterir.

## Erişim açma ve kapama

İstekler aynı dosyadadır: [operator.http](backend/src/Ekipzen.Api/operator.http).

- **Müşavir:** firmanın yazılı onayını veren kişi ve onay tarihi zorunludur, eksikse erişim açılmaz.
- **Davet yenileme:** aynı istek yeniden gönderilir; ikinci erişim açılmaz.
- **Ad:** istekteki ad kişinin hesabına yazılır; yanlışsa aynı istek doğru adla yinelenir.
- **Yanlış açılan erişim:** kapatılır, doğrusu açılır. Açık bir erişimin rolü ya da onayı değiştirilmez.
- **Kapatma:** kişinin sonraki isteği 404 alır. Kayıt silinmez. Müşavirin kapatılan erişimi aynı onayla
  yeniden açılmaz; onay veren kişi ya da tarih yeni olmalı.
- **Rol:** `CompanyAdmin` yalnız firmanın kendi yetkilisi içindir ve onay istemez.

### Çalışanın girişi

Bunu operatör değil firmanın yetkilisi açar; müşavir yalnız durumunu görür.

| İstek (`/api/firmalar/{firmaId}/personel/{personelId}` altında) | Yaptığı |
|---|---|
| `GET /giris` | `state`: `None` (kapalı), `Open`, `Ended` (ayrıldığı ya da yeniden işe alındığı için kendiliğinden kapandı) |
| `POST /giris` | `email` adresine e-posta gönderir ve girişi açar. Aynı adresle yinelenince e-posta yeniden gider |
| `POST /giris/kapat` | Kapatır; kişinin sonraki isteği 404 alır |

Son iş gününden sonra giriş kendiliğinden kapanır, yeniden işe alınan yeniden davet edilir. Aynı kişi başka firmada da
çalışan ya da yetkili olabilir. Operatörün kapatması, kişinin o firmadaki çalışan girişini de kapatır.

## İki adımlı giriş ve unutulan parola

Firma verisine yalnız iki adımlı girişi kurmuş kişi ulaşır; kurmamış olan 403 ve
`code: two_factor_setup_required` alır. Yalnız çalışan olan hesap kendi kaydına kodsuz da girer, isterse kurar; aynı hesap
bir firmada yetkili ya da müşavirse kod her yerde istenir. Kişi, telefonundaki herhangi bir doğrulama uygulamasını (TOTP) kullanır.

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
Veritabanı bağlantısı istek sürerken koparsa da yanıt 503'tür; hatalı sorgu ve süre aşımı 500 kalır.

`GET /api/firmalar` kişinin girebildiği firmaları ada göre sıralı verir. O an açılamayan ya da 5 saniyede
yanıt vermeyen firma `available: false` ile listede kalır, nedeni günlüktedir.

### Personel

| İstek (`/api/firmalar/{firmaId}/personel` altında) | Yaptığı |
|---|---|
| `POST /ara` | Sayfalı liste. `search` adın parçaları ya da TC'nin 11 hanesi, `status` `Active` / `Left` |
| `GET /{personelId}` | Kart: `id`, `version`, `employee` ve önceki dönemler: `pastEmployments` |
| `POST /` | Ekler. `requestId` form başına üretilir; yanıt ulaşmazsa aynı numarayla yinelenir, ikinci kart açılmaz |
| `PUT /{personelId}` | Düzeltir. `version` okunan karttakidir; kart arada değiştiyse 409. Biten çalışma dönemini silen ya da ayrılışını 30 günden çok ileri alan düzeltme, `datesWereWrong` doğru değilse 409 |
| `POST /{personelId}/yeniden-ise-al` | Ayrılmış personeli yeniden işe alır: biten dönem saklanır, `employee` yeni dönemi anlatır. `requestId` ve `version` taşır |
| `PUT /{personelId}/onceki-donemler/{donemId}/ayrilis-nedeni` | Biten dönemin yalnız ayrılış nedenini düzeltir. Kartın `version` değerini taşır |

409 yanıtındaki `code`: `national_id_in_use` (bu TC kayıtlı), `already_submitted` (aynı `requestId` başka içerikle),
`record_changed` (kart değişmiş), `erases_finished_employment` (onaysız düzeltme biten dönemi değiştiriyor ya da siliyor). `recordId` ilgili karttır. Silme yoktur; ayrılana `terminationDate` yazılır.

### İzin ve çalışma düzeni

| İstek (`/api/firmalar/{firmaId}` altında) | Yaptığı |
|---|---|
| `GET /calisma-duzeni`, `PUT` ve `DELETE /calisma-duzeni/{tarih}` | Firmanın haftalık düzeni, geçerli olduğu ilk günle. Gün türleri `Work`, `WeeklyRest` (hafta tatili), `Off` (çalışılmayan gün, yıllık izinden sayılır) |
| `.../personel/{personelId}/calisma-duzeni` | Aynı istekler, kişinin kendi düzeni için; boşsa firmanınki geçerlidir |
| `GET /resmi-tatiller?yil=2026`, `GET /izin-turleri` | Takvim ve izin türleri |
| `GET /izinler`, `GET /izin-bakiyeleri` | Bütün personelin izinleri (`status` süzgeci) ve çalışanların bakiyeleri, sayfalı |
| `GET /personel/{personelId}/izinler` | Talepler ve çalışma dönemi başına izin defteri |
| `POST /personel/{personelId}/izinler` | Bekleyen talep açar (`requestId`, `leave`) |
| `POST .../izinler/{izinId}/onay` | Onaylar; bakiye yetmiyorsa `allowOverdraft` doğru değilse 409 |
| `POST .../izinler/{izinId}/ret`, `/iptal` | Reddeder ya da iptal eder; onaylı izinde düşülen gün döner. `reason` firma içinde kalır, `messageToEmployee` çalışanın okuduğudur |
| `POST /personel/{personelId}/izin-hareketleri` | Açılış bakiyesi (`Opening`) ya da düzeltme (`Adjustment`) |

Karar istekleri okunan talebin `version` değerini taşır. Kod `leaves_outside_employment`, personelin tarih
düzeltmesinin girilmiş bir izni çalışma döneminin dışında bırakacağını söyler.

### Puantaj

| İstek (`/api/firmalar/{firmaId}` altında) | Yaptığı |
|---|---|
| `GET /puantaj?year=2026&month=11` | Firmanın ayı: o ay çalışan herkesin günleri, toplamları ve belirsiz kalanları; sayfalı, `onlyUnclear` süzgeciyle |
| `GET /personel/{personelId}/puantaj?year=2026&month=11` | Tek kişinin aynı ayı |
| `POST /personel/{personelId}/puantaj-kayitlari` | İstisna yazar (`requestId`, `entry`): eksik gün (`Absence`), fazla çalışma (`Overtime`), fazla süreli çalışma (`ExtraHours`), hafta tatilinde (`RestDayWork`) ve resmî tatilde (`HolidayWork`) çalışma, yemek günü (`MealDays`). `replaced` doluysa o kaydın yerine geçer |
| `POST .../puantaj-kayitlari/{kayitId}/geri-al` | Yanlış kaydı geri alır; satır silinmez |
| `POST /personel/{personelId}/raporlar` | İstirahat raporunu onaylı izin olarak yazar; geri almak izni iptal etmektir |
| `GET /eksik-gun-nedenleri` | Eksik günde seçilebilen nedenler |

Ay saklanmaz, her okumada hesaplanır. `totals` içinde prim günü (`premiumDays`) ile çalışılan gün (`workedDays`) ayrıdır;
güvenle bulunamayan sayı boş gelir ve nedeni `issues` içindedir. Kod `timesheet_entry_overlaps`, aynı günde bağdaşmayan
başka bir kayıt olduğunu söyler.

### Hesap kuralları, ücret ve ek kazanç

| İstek (`/api/firmalar/{firmaId}` altında) | Yaptığı |
|---|---|
| `GET /hesap-kalemleri` | Firma ve kişi için değiştirilebilen kalemler, kanundaki değerleri ve dayanakları |
| `GET /hesap-kurallari` | Bu ay geçerli değerler, kaynaklarıyla (`Law`, `Company`, `Employee`), ve firmanın kuralları |
| `PUT /hesap-kurallari/{ay}` | O aydan (`2026-11-01`) geçerli kuralı yazar: `version`, `values` (yalnız farklı kalemler). Kanunun altındaki değer 400 döner |
| `POST /hesap-kurallari/{ay}/sil` | Yanlış ayla girilen kuralı siler; `version` okunan kuraldakidir |
| `.../personel/{personelId}/hesap-kurallari` | Aynı istekler, kişinin kendi kuralı için; yazılmayan kalem firmadan, o da yoksa kanundan gelir |
| `GET`, `PUT` ve `POST .../personel/{personelId}/ucretler` | Tarihli aylık ücret (`amount`, `basis`: `Net` ya da `Gross`); adresler kuraldaki gibidir |
| `GET /personel/{personelId}/puantaj/hesap?year=2026&month=11` | Ayın ek kazançları: miktar, uygulanan değer, kaynağı, tutar. Ayda iki çalışma dönemi varsa `periods` içinde ayrı ayrı. Bordro değildir; vergi, prim ve kesinti içermez |

Kişinin ücreti ve kuralı ay başından ya da yeniden işe giriş gününden başlar. Ücret yoksa `amount` ve `total` boş gelir, nedeni `notices` içindedir. Yeni kural ya da zam geçmiş ayları değiştirmez.

### Ay kapanışı

| İstek (`/api/firmalar/{firmaId}` altında) | Yaptığı |
|---|---|
| `GET /ay-kapanislari?year=2026` | Yılın ayları ve durumları |
| `GET /ay-kapanislari/{ay}` | Ayın (`2026-11-01`) kontrol listesi: engeller, uyarılar, özet (`fingerprint`), geçmiş ve sonradan değişenler |
| `POST /ay-kapanislari/{ay}/kapat` | Ayı onaylar ve kilitler (`requestId`, okunan `fingerprint`). Yalnız firma yetkilisi |
| `POST /ay-kapanislari/{ay}/geri-ac` | Kapalı ayı açar (`closingId`, zorunlu `reason`). Firma yetkilisi ya da müşavir; firmanın onayı düşer |
| `GET /personel/{personelId}/disinda-kaldigi-aylar` | Kapandıktan sonra eklendiği için kişinin içinde olmadığı kapalı aylar |

Karara bağlanmamış izin ve hesaplanamayan kişi kapanışı engeller; eksik belge, girilmemiş ücret ve sigorta durumu yalnız uyarır.
Bitmemiş ay kapanmaz. Kapalı ayın puantajı ve ek kazancı donmuş kayıttan okunur. 409 kodları: `month_closed` (değişiklik kapalı
bir aya dokunuyor), `closing_blocked` (engel var), `record_changed` (liste okunduktan sonra değişti), `closed_month_unreadable`
(donmuş kayıt açılamadı; canlı hesaba dönülmez).

`20261228221602_MonthClosings` geri alınırken kapanışlar silinir; ay ortasından başlayan bir ücret varsa geri alma reddedilir.

### Özlük belgeleri

| İstek (`/api/firmalar/{firmaId}` altında) | Yaptığı |
|---|---|
| `GET /belge-turleri` | Kategoriler ve türler: `requirement` (`Optional`, `Always`, `AfterTermination`), `hasExpiry` |
| `GET /personel/{personelId}/belgeler` | Personelin belgeleri; geri çekilenlerde `withdrawal` dolu, şifresi çözülemeyende `unreadable` doğru |
| `POST /personel/{personelId}/belgeler` | Yükler (`multipart/form-data`): `requestId`, `type`, `expiresOn`, `description`, `file` |
| `PUT /personel/{personelId}/belgeler/{belgeId}` | Türü, son tarihi ve açıklamayı düzeltir; `version` okunan belgedekidir |
| `POST /personel/{personelId}/belgeler/{belgeId}/geri-cek` | `reason` ile geri çeker. Belge hiçbir adresten açılamaz, kaydı ve dosyası kalır |
| `GET /personel/{personelId}/belgeler/{belgeId}/dosya` | Dosyayı ek olarak indirir |
| `GET /belge-erisimleri` | Belgeleri kimin ne zaman açtığı, en yenisi önce; sayfalı, `employeeId` süzgeciyle. Yalnız firma yetkilisi okur, müşavir 403 alır |

PDF, JPG, PNG ve Word (`.docx`) alınır, en çok 10 MB. Türler `DocumentCatalog` içindedir; tür eklemek bir satırdır,
migration istemez. Dosyalar `Documents:Path` altında firma numarasıyla ayrılmış klasörlerde, hepsi şifreli durur.
Dosya kayıttan önce yazılır: arada bağlantı koparsa geriye kaydı olmayan şifreli bir dosya kalabilir, belge eksik kalmaz.

Bir belgenin dosyası verilmeden önce `DocumentOpenings` tablosuna kimin aldığı yazılır; yazılamazsa dosya verilmez. Çalışanın
kendi belgesini açması da yazılır. Satır "dosya bu kişiye verildi" demektir: yarıda kalan indirme de bir satırdır. Tablodaki
`UPDATE` ve `DELETE` komutlarını veritabanındaki tetikleyici reddeder; uygulamada bunları gönderen bir kod da yoktur.

TC, IBAN, belgeler ve belge adları şifrelidir ve aşağıdaki Data Protection anahtarlarıyla açılır.
TC özetinin anahtarı `NationalIdKeys` tablosundaki tek satırdır. Silinirse TC'li işler 500 döner ve yenisi
üretilmez; satır yedekten geri konur.

### Belge saklama süresi

Yalnız firma yetkilisi görür ve siler (`/app/f/{firmaId}/saklama-suresi`); müşavir 403 alır. Süresi dolan yalnız listelenir, kendiliğinden hiçbir şey silinmez.

| İstek (`/api/firmalar/{firmaId}` altında) | Yaptığı |
|---|---|
| `GET /saklama-suresi` | Firmanın süresi (seçilmemişse 5 yıl), değişikliklerin geçmişi ve yasal alt sınırlar, kaynaklarıyla |
| `PUT /saklama-suresi` | `years` (1-40) ile süreyi değiştirir; `seenId` ekranda görülen `currentId`dir |
| `GET /saklama-suresi/dolanlar` | Süresi dolan belgeler, kişi kişi, en eskisi önce; sayfalı |
| `POST /personel/{personelId}/saklama-suresi/sil` | Seçilenleri kalıcı siler: `documents` (`id`, `version`), `submissions` (`id`, `state`), `confirmedPermanent: true`. Ya hepsi silinir ya hiçbiri |
| `GET /saklama-suresi/silinenler` | Hangi türden belgenin, kimin onayıyla, ne zaman silindiği; `unfinished=true` dosyası diskten kaldırılamayanları verir |
| `POST /saklama-suresi/tamamla` | Kaldırılamayan dosyaları yeniden dener; kaldırıldıktan sonra klasöre geri gelmiş dosyayı da kaldırır |

Süre son çalışma gününde başlar, dolduğu günün ertesinde belge listeye girer. Çalışanın belgesi listelenmez ve silinemez; yeniden
işe alınanın bütün belgelerinde süre son ayrılıştan sayılır. Firma kısa seçse de SGK ve ücret evrakında en az 10, sağlık dosyasında
en az 15 yıl beklenir. Çıkış evrakı 11 yıl bekler: ayrılışın ertesi yılı yazılmış olabilir, kanun ise belgenin yılından sayar. Liste
geri çekilen belgeleri ve arşive girmemiş gönderileri de içerir. Bordro, kapanan aylar, izin kayıtları ve belge açılış kaydı bu
sürenin dışındadır.

409 kodları: `retention_not_over` (süre dolmamış ya da kişi çalışıyor), `record_changed` (belge listelendikten sonra değişti).
`filesRemaining`, firmanın silinmiş belgelerinden dosyası diskten henüz kaldırılamayanların sayısıdır: disk bağlı değildir ya da
dosyayı o anda başka bir program tutuyordur. Aynı istek ya da `/tamamla` onu da kaldırır. Silinen belge uygulamadan geri
getirilemez; önceden alınmış veritabanı ve klasör yedeklerinde ise yedek atılana kadar durur.

`20261230102501_DocumentRetention` geri alınırken süre seçimleri silinir; belge silinmiş bir firmada geri alma reddedilir.
`20261231071714_EmployeeBankAccounts` geri alınırken banka, şube, hesap numarası ve SGK sicil no silinir.

### Bordro programına giden dosyalar

Müşavir ya da firma yetkilisi indirir (`/app/f/{firmaId}/dosyalar`), çalışan göremez.

| İstek (`/api/firmalar/{firmaId}/dosyalar` altında) | Yaptığı |
|---|---|
| `GET /bicimler` | Dosya biçimleri: programdan bağımsız Genel Excel ve program çevirileri |
| `GET /personel?format=&year=&month=` | O ay çalışanlar; `preselected` o ay işe gireni, `missing` biçimin istediği boş alanları söyler |
| `POST /personel` | Seçilen kişilerin (`people`) dosyasını indirir. Birinin eksiği varsa 409, dosya üretilmez |
| `GET /puantaj?format=&year=&month=` | Kapanmış ayın dönemleri ve kapanışın numarası (`closingId`); ay kapalı değilse ikisi de boş. `addedLater` kapanıştan sonra eklendiği için dosyada olmayanların sayısı |
| `POST /puantaj` | Kapanmış ayın dosyası (`closingId`, `people`). Ay kapalı değilse ya da arada yeniden kapatıldıysa 409 |
| `GET /indirmeler` | Kimin hangi ayın dosyasını ne zaman indirdiği; yalnız firma yetkilisi |

Puantaj dosyası yalnız kapanışta donmuş aydan çıkar; ad ve TC karttan gelir. Ay içinde çıkıp yeniden giren kişi iki satırdır.
Dosya sunucuda saklanmaz. Yeni bir program, `Infrastructure/PayrollFiles` altında kendi klasöründe `IPayrollFileFormat`
uygulayan bir sınıftır; uygulama onu kendisi bulur.

### Çalışanın kendi uçları

Hepsi `/api/firmalar/{firmaId}/ben` altındadır ve yalnız çalışan girişiyle açılır; firma yetkilisi de 404 alır. Kimin kaydı
olduğu erişimden bilinir, adreste personel numarası yoktur.

| İstek | Yaptığı |
|---|---|
| `GET /` | Firma ve kişinin adı, görevi, işe girişi |
| `GET /izin-turleri`, `GET /izinler` | Kalan gün, bekleyen gün ve izinleri |
| `POST /izinler`, `POST /izinler/{izinId}/geri-al` | İzin ister (`requestId`, `leave`); karar verilmemiş kendi talebini geri alır (`version`) |
| `GET /belge-turleri`, `GET /belgeler` | Ona açık türler (`canSend`); gönderdikleri ve dosyasında ona açık olanlar |
| `POST /belgeler`, `POST /belgeler/{gonderiId}/geri-al` | Belge gönderir (yüklemeyle aynı form); beklerken geri alır, dosya silinir |
| `GET /belgeler/{gonderiId}/dosya`, `GET /dosyam/{belgeId}/dosya` | Gönderdiği ya da firmanın eklediği dosyayı indirir |

Firma gönderilenlere şuradan bakar:

| İstek (`/api/firmalar/{firmaId}` altında) | Yaptığı |
|---|---|
| `GET /gelen-belgeler` | Karar bekleyenler |
| `GET /personel/{personelId}/gelen-belgeler/{gonderiId}/dosya` | Dosyayı indirir |
| `POST .../gelen-belgeler/{gonderiId}/kabul` | `document` bilgisiyle özlük arşivine alır; tür ve son tarih düzeltilebilir |
| `POST .../gelen-belgeler/{gonderiId}/ret` | Arşive almaz; `message` zorunludur, çalışan okur |

Kabul edilene kadar belge arşivde, eksik belge ve süre listelerinde yoktur. Bir kişinin en çok 20 belgesi bekleyebilir.

### Süresi dolan belgeler

`GET /api/firmalar/belge-sureleri` kişinin girebildiği bütün firmalarda süresi yaklaşan (son 30 gün) ve geçen belgeleri tek
listede verir. Geri çekilen, yenisi yüklenmiş olan (`DocumentRenewal`) ve ayrılan personele ait belge listeye girmez.

### Kendiliğinden giden hatırlatmalar

`POST /api/operator/hatirlatmalar` ([operator.http](backend/src/Ekipzen.Api/operator.http)) o gün hatırlatılacakları gönderir.
Kimsenin onayı beklenmez. Uygulama kendisi başlatmaz, isteği dışarıdan bir tetikleyici gönderir:

- Her gün bir kez, sabah bir saatte. Gece yarısına kurulmaz: süren istek ertesi güne taşar.
- Yanıt gelmezse ya da `completed` `false` ise birkaç dakika arayla yinelenir, en çok birkaç kez. Yinelenen istek yalnız kalanları
  gönderir; yinelenmezse kalanlar ertesi güne kalır. Sınırsız yinelenmez: kalıcı hata veren tek bir adres `completed` alanını hep
  `false` tutar.

| Tür | Kime | Ne zaman |
|---|---|---|
| Ay kapanışı | Firma yetkilileri | Ay bitince, sonra kapanana kadar haftada bir |
| Belge süresi | Firma yetkilileri | 30 gün kala, 7 gün kala ve son tarih geçince birer kez (`ExpirySchedule`) |
| Eksik belge | Firma yetkilileri | Tamamlanana kadar haftada bir |
| Bordro onayı | Müşavir | Firma ayı kapatınca, sonra onaylanana kadar haftada bir |
| Belge sayıları | Müşavir | Haftalık iletisinde: son iletiden beri yeni bir basamağa gelen belgelerin sayısı |

Yetkiliye firma başına günde en çok bir ileti gider, aynı güne düşenler birleşir. Hafta son gidişten sayılan 7 gündür
(`ReminderSchedule`); istek birkaç gün gönderilmezse birikenler tek iletiye sığar. Müşavirin haftası bütün firmaları için tektir:
bekleyen her şey aynı iletide yazılır, haftayı yalnız yeni kapanan ay beklemez.
Yalnız davetini kabul etmiş kişiye gider. Girişini yapmış müşaviri olmayan firmaya yalnız belge süresi hatırlatılır.

| İstek | Yaptığı |
|---|---|
| `GET /api/hatirlatmalar` | Müşavirin seçimleri ve son 30 günün geçmişi |
| `PUT /api/hatirlatmalar/secim` | Türü müşavirin bütün firmalarında açar ya da kapatır |
| `PUT /api/firmalar/{firmaId}/hatirlatma/secim` | Türü yalnız o firmada açar ya da kapatır |

Firmanın müşavirlerinden birinin kapattığı tür firmaya gitmez; öteki müşavir kimin kapattığını görür.

| Gönderimin yanıtı | Anlamı |
|---|---|
| `completed` | `false` ise okunamayan firma ya da gitmeyen ileti var; istek yinelenince yalnız eksik kalanlar gider |
| `emailsSent`, `emailsFailed` | Bu istekte giden ve gitmediği kesin olan ileti sayısı |
| `emailsUnknown` | Yanıtı alınamayan ya da sonucu kaydedilemeyen iletiler. İki kez gitmesin diye yinelenmez |
| `companies` | Firma başına `outcome`: `Checked`, `Skipped` (kurulumu yarım ya da bakımda), `Failed` (nedeni `reason`) |

Geliştirme ortamında `?gun=2027-01-05` eklenince istek o günmüş gibi işlenir; başka ortamda 400 döner. Denemeyi baştan almak
için yerel platform veritabanında `SentReminders` ve `SentExpiryReminders` tabloları boşaltılır.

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
| `Documents:Path` | Özlük belgelerinin klasörü: yayın klasörünün dışında, önceden açılmış, kalıcı |
| `Operator:Key` | İsteğe bağlı, en az 32 rastgele karakter. Yoksa firma kurulumu ve erişim açma kapalıdır |

Anahtar klasörü ve sertifika yedeklenir, eski anahtar silinmez: kaybolurlarsa gönderilmiş davetler
açılmaz, doğrulama uygulamalarının anahtarı okunamaz (operatörün herkesi sıfırlaması gerekir), kayıtlı TC, IBAN
ve belgeler bir daha açılamaz. Yedekten dönen veritabanı da ancak o günkü anahtarlarla okunur. Belge klasörü firma
veritabanlarıyla birlikte yedeklenir: biri ötekinden eskiyse bazı belgelerin dosyası bulunamaz.

## Platform veritabanı

Panelden açılan boş veritabanına (`Turkish_CI_AS`) tablolar betikle kurulur. Aynı betik sonraki sürümlerde de
çalıştırılır, yalnız eksikleri uygular:

```powershell
cd backend
dotnet restore
dotnet ef migrations script --idempotent --context PlatformDbContext --output platform.sql `
  --project src/Ekipzen.Infrastructure --startup-project src/Ekipzen.Infrastructure
sqlcmd -S <sunucu> -U <kullanıcı> -d <veritabanı> -b -I -i platform.sql
```

`-I` gereklidir: onsuz filtreli indeksler kurulamaz. `-b` ilk hatada durdurur.

## Yayın paketi

```powershell
dotnet publish backend/src/Ekipzen.Api -c Release -r win-x64 --self-contained false `
  -o yayin -p:BuildFrontendForPublish=true
```

Arayüz de derlenir ve `wwwroot` içinde pakete girer; API ile aynı adresten açılır. Sayfa adresleri
(`/giris`, `/app/f/12`) `index.html`'e düşer, `/api` ve `/health` düşmez. Klasör IIS'e olduğu gibi konur.

15 Aralık yol haritası (kapsamı 24 Aralık'ta değişti, teknik ayrıntı için): [docs/plans/2026-12-15-ekipzen-yeni-proje.md](docs/plans/2026-12-15-ekipzen-yeni-proje.md).

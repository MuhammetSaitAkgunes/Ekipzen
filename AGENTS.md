# Ekipzen

Ekipzen, mali müşavirler ile müşteri firmaları arasındaki personel özlük bilgisini ve evrakını
düzenli bir web arşivinde toplar: firma kendi personelini, müşavir yetkili olduğu firmaları tek
yerden görür. Bu depo, ürünün yeni projesidir (Aralık 2026).

Güncel amaç, kapsam ve karar günlüğü `CONTEXT.md` dosyasındadır; her geliştirmede güncellenir.
`docs/plans/2026-12-15-ekipzen-yeni-proje.md` ile çelişirse `CONTEXT.md` geçerlidir.

Eski geniş kapsamlı kod `https://github.com/MuhammetSaitAkgunes/Ekipzen-arsiv.git` deposundadır.
Arşiv **yalnız parça alınacak bir kaynaktır**: korunmaz, bu depoya bağımlılık taşımaz.

## Kapsam kuralları

- Pilotun altı maddesi (firma ve personel kaydı ile Excel'den toplu aktarım, kategorili özlük arşivi,
  eksik belge listesi, yetki, süresi dolan belge bildirimi, icra kaydı) ana daldadır.
- Şimdiki kapsam (28 Aralık 2026), sırasıyla: izin ve istisnayla puantaj; çalışanın kendi girişi; ay sonu
  kapanışı ve müşavirin programına giden dosyalar; kontrol modunda bordro; müşavir paneli; yeni arayüz tasarımı ve son tur.
  Her biri kendi adımında eklenir, sırası gelmeyen modüle hazırlık kodu yazılmaz.
- Bordro ikincil modüldür: Ekipzen hesaplar ve müşavirin programının sonucuyla karşılaştırır, resmî bordro
  o programda kalır.
- Ekipzen hiçbir müşavir programına bağlı değildir (Luca yalnız ilk örnektir): tablo, kod ve ekran kanundaki adları
  kullanır, bir programın kodunu ya da adını taşımaz. Çeviri, dosyayı üreten adımda program başına yazılır.
- Roller: firma yetkilisi, mali müşavir ve çalışan. Çalışan yalnız kendi kaydına, kendisine açılmış uçlardan girer.
- Kapsam dışı (eklenmez): işe alım, risk/analitik, aksiyon merkezi, İK rehberi, ayrılış finansal
  hesabı, uyum modülü, abonelik tahsilatı, ekip yöneticisi rolü, SMS, WhatsApp'tan otomatik gönderim, PDKS. WhatsApp'ın tek
  kullanımı müşavirin firmaya elle hatırlatmasıdır: Ekipzen metni yazılı bağlantıyı açar, Gönder'e müşavir basar (29 Aralık 2026).
  Kendiliğinden giden hatırlatma yalnız e-postadır.
- `HasatKalintisiYokTests` kapsam dışı modül adlarının kodda kalmasını engeller; testi
  gevşetmek yerine kodu düzeltin.

## Hasat kuralı

Arşivden alınan her dosya okunarak yeniden yazılır ya da kopyalanıp temizlenir. Kapsam dışı
modüllere referans kalmaz. Dosya **testiyle birlikte** alınır; testi olmayan koda en az bir test
yazılır. Commit mesajında kaynak belirtilir (`hasat: Ekipzen-arsiv@f05fcc2 <yol>`).

## Teknik sabitler

- .NET 10 (`backend/global.json`), `TreatWarningsAsErrors=true`.
- Lisans tavanı: MediatR 12.x, FluentAssertions 7.x. QuestPDF, Mapster, AutoMapper, MassTransit
  eklenmez (`PaketLisansTavaniTests`). Yeni üçüncü taraf paket yalnız ücretsiz lisansla eklenir.
- SQL Server uyumluluk düzeyi 150 (Turhost MSSQL 2019); CI 2019 imajıyla koşar.
- Kiracı başına veritabanı; paylaşılan veritabanı yoktur. Uygulama veritabanı **oluşturmaz ve
  silmez**: kiracı DB'si dışarıda (panel, test fikstürü, geliştirme betiği) açılır, uygulama
  doğrulayıp kurar. Her kiracı tablosunda `TenantId` ve global query filter zorunludur.
- Kiracıyı operatör açar (`X-Operator-Key`, `api/operator/*`); self-servis kayıt yoktur. Yetkili ve müşavir erişimini de
  o açar ve kapatır. Çalışanın girişini yalnız firmanın yetkilisi açar ve kapatır (`IEmployeeLoginManager`).
- Firma verisine dokunan her uç `[Route(TenantRoute.Prefix + "/...")]` altındadır. Erişim kapısı
  (`TenantAccessGate`) bu öneke bakar ve her istekte erişim kaydını önbelleksiz okur; kişinin oradaki
  rolü `ICurrentAccess` içindedir. Uç yetkiyi kendisi denetlemez, role göre kısıtı kendisi koyar.
- Firma uçları çalışana kapalıdır, yeni yazılan da: kapı o alana yalnız `AccessAreas.Roles` içinde sayılan rolleri alır.
  Çalışanın uçları `TenantRoute.SelfPrefix` (`/ben`) altındadır, listesi testte sabittir (`CalisanaAcikUclar_YalnizBunlardir`).
  Uç personel numarasını istekten almaz, `ICurrentEmployee` verir. Yanıtı `Features/Self` içindeki kendi türüdür; firmanın
  DTO'su çalışana dönmez. Firmanın gerekçesi, notu, dosya adı ve ücret çalışana gitmez; tek istisna, müşavirin onayladığı ayda kişinin kendi bordrosudur
  (`MyPayslipReader`; taslağı hesaplayan koda hiç uğramaz).
- Çalışanın girişi saklanan bir durum değildir: ayrılınca ya da yeniden işe alınınca `Employee.AllowsLogin` onu her istekte kapalı sayar.
- İstek işleyen kod firmayı kendisi seçemez. Kural iki testle korunur: `FirmayiYalnizKapiSecerTests` ve
  `AdresindeFirmaNumarasiOlmayanUclar_YalnizBunlardir`. Listelerini büyütmek bilinçli bir karardır.
- Birden çok firmayı okuyan uç `IAccessibleCompanies` kullanır, kendisi firma dolaşmaz. O yol firmaları açık
  erişim kayıtlarından bulur ve her birine yine kapıdan girer; okunamayan firma ötekileri düşürmez.
- Firma veritabanına yalnız `TenantSelector` ile firma seçilmiş bir kapsamdan ulaşılır; istek dışında
  kapsamı `TenantScopeFactory` açar; o kişinin yetkisine bakmaz. Firma seçilmeden `TenantDbContext`
  hiç oluşmaz. `TenantId`'yi uygulama kodu yazmaz, bağlam damgalar.
- Firma veritabanının sahibi, içindeki damgadır (`Tenant.DatabaseStamp`); veritabanı adına ya da firma
  numarasına güvenilmez.
- Kurulu firmanın tablolarını yalnız operatörün isteği taşır (`ITenantUpgrader`); uygulama açılırken kendisi taşımaz.
  Tabloları geride olan firma kapıda kapalıdır. Firma migration'ı `suppressTransaction` kullanmaz: yarıda kalırsa
  geri alınabilmeli.
- Kapıdan sonra kopan veritabanı bağlantısı 503'e yalnız `TenantAccessMiddleware` içinde çevrilir; uç kendisi yakalamaz.
- Tarayıcının bıraktığı istekte iptal edilen sorgu 499'dur, arıza diye yazılmaz (`SqlErrors.IsCanceledCommand`). Sunucunun
  numaralı hatası istek bırakılmış olsa da 500 kalır.
- Firma tablosunun ayarı `IEntityTypeConfiguration` sınıfıyla, tablonun kendi klasöründe durur; `TenantDbContext`
  onu kendisi bulur. Personele bağlı tablo `EmployeeId` ile `Employees` tablosuna bağlanır.
- TC, IBAN, banka hesap numarası, SGK sicil no (çoğu listede TC'dir) ve sağlık bilgisi veritabanına yalnız `PersonalDataProtector` ile şifreli yazılır. TC'yle arama ve mükerrer
  denetimi `NationalIdHasher` özetiyledir. Açık değer adrese, günlüğe, hata mesajına ve istisnaya yazılmaz; bu yüzden
  arama da gövdeyle (`POST .../ara`) gider ve bu değerleri taşıyan kayıtların `ToString` metni boştur.
- Personel yalnız `EmployeeCard` ve `EmployeeCardValidator` üzerinden yazılır (form da toplu aktarım da). Karta alan
  eklemek: `Employee`, `EmployeeCard`, `EmployeeCardMapper`, uzunluğu `EmployeeConfiguration`, migration, ekran.
- `Employee` satırı süren ya da en son çalışma dönemidir; liste, arama, belge ve icra yalnız ona bakar. Önceki dönemler
  `PastEmployments` tablosundadır, yalnız yeniden işe alırken yazılır; sonra yalnız ayrılış nedeni düzeltilir,
  tarih ve iş bilgisi değişmez. Biten dönemi silen ya da ayrılışını 30 günden çok ileri alan düzeltme onaysız
  kaydedilmez (`ErasesFinishedEmployment`). İş bilgisi olan yeni bir kart alanı `PastEmployment` içine de eklenir.
- Ayrılış nedeni, prim teşvikinin kanun numarası ve engellilik derecesi sağlık bilgisi sayılır: şifreli yazılır, taşıyan
  kayıtların `ToString` metni boştur, çalışanın ucundan dönmez. Resmî kodlar kaynağı ve okunduğu günle tek listededir
  (`TerminationReasons`, `InsuranceIncentives`); arayüz onları sunucudan okur (`/personel/kodlar`), kopyası yazılmaz.
- SGK meslek kodları `Occupations/meslekler.tsv` dosyasındadır, kaynağı ve okunduğu gün başında yazar; yeni liste yalnız o dosyayı
  değiştirir. Arama sunucudadır (`/personel/meslekler`). Kartın kodu listeyle denetlenmez, yalnız biçimi
  denetlenir: listede olmayan kod da kaydedilir. Excel aktarımı ise yalnız listedeki kodu alır (`OccupationReader`), çünkü Excel kodu bozabilir.
- Bordroyu etkileyen ve aydan aya değişebilen bilgi karta değil, tarihli `EmployeePayrollStatuses` kaydına yazılır:
  kartta yapılan değişiklik henüz kapanmamış geçmiş ayı da değiştirirdi. Kayıt ay başından ya da yeniden işe giriş gününden
  başlar. Bir ayda iki çalışma dönemi olabilir; durum dönemle birlikte okunur (`PayTerms.InForce(dönemler, dönem, ay)`).
  Yazan ve silen işlem personel satırını kilitler (`LockEmployeeAsync`). Adları kanundandır, bir programın kodu
  yazılmaz; boş alan "bilinmiyor" demektir, bordro onu varsaymaz.
- TC ya da IBAN şifresiz bir alana yazılamaz: karttaki her açık metin alanı `EmployeeCardValidator` içindeki
  `MisplacedNumberRules` listesindedir.
- Yeni kayıt açan istek, formla birlikte üretilen bir gönderim numarası (`requestId`) taşır; yanıtı ulaşmayan istek
  aynı numarayla yinelenir ve ikinci kayıt açılmaz. Düzelten istek kaydın sürümünü (`version`) taşır.
- Özlük belgesi yalnız `IEmployeeDocumentStore` üzerinden yazılır ve okunur. Belge türü, zorunluluğu ve süresi
  `DocumentCatalog` içindedir; yayımlanan kod değişmez ve silinmez. Dosya `DocumentFiles` ile şifreli yazılır, yolu
  yalnız numaralardan kurulur. Yanlış belge silinmez, geri çekilir; belge sayan ya da süresine bakan sorgu geri çekilenleri dışlar.
- Belgenin dosyası dışarı yalnız `DocumentOpener` ile çıkar; o, içerik dönmeden önce kimin aldığını `DocumentOpenings`
  tablosuna yazar. `DocumentFiles.ReadAsync` başka yerden çağrılmaz (`BelgeYalnizKayitlaAcilirTests`), dosya veren her uç da
  `DosyaVerenHerUc_BirSatirYazar_OtekilerYazmaz` ile denenir. Satır değişmez ve silinmez, veritabanındaki tetikleyici `UPDATE` ve
  `DELETE`i reddeder; satırda belgenin adı durmaz. Kaydı kimin okuduğu `ListDocumentOpeningsQueryHandler` içindedir.
- Belge yalnız saklama süresi dolunca ve yalnız firma yetkilisinin isteğiyle kalıcı silinir (`DocumentEraser`); kendiliğinden
  hiçbir şey silinmez. Süre son çalışma gününden sayılır, çalışanın belgesinde hiç sorulmaz. Firmanın süresi ile türün yasal alt
  sınırından uzun olanı geçerlidir. Alt sınırlar kaynağı ve okunduğu günle `RetentionSchedule.Official.cs` içindedir; değişen kural
  yeni satırdır, eskisi düzeltilmez. Kataloğa eklenen tür ya bir alt sınıra ya da `SaklamaTakvimiTests` içindeki listeye yazılır.
- Silinen belgenin satırı boşaltılmış olarak durur, onu "Erased" süzgeci gizler. Süzgeci yalnız `WithErased` kaldırır, kullananlar
  `SilinenBelgeGorunmezTests` içinde yazılıdır. Belgeye okunan yeni bir alan eklenirse `Erase` onu da boşaltır, tablonun
  `CK_..._Erased` denetimi de genişler. Sıra değişmez: önce veritabanı kesinleşir, sonra dosya kaldırılır, sonra kaldırıldığı yazılır;
  arada kesilen silme aynı istekle tamamlanır. Her silme ve tamamlama, silinmiş belgelerin klasöre geri gelmiş dosyasını da kaldırır. Kaydı (`DocumentErasures`) değişmez, belgenin adını ve içeriğini taşımaz.
- Çalışanın gördüğü ve gönderdiği belge türleri katalogdadır (`ForEmployee`); yeni tür kapalı doğar. Gönderdiği belge
  `DocumentSubmissions` içinde bekler, firma kabul edince arşive geçer; arşivi okuyan sorgu gönderileri bilmez.
- Eksik belge elle kaydedilmez, tablosu da yoktur: `RequiredDocuments.Check` katalog ile arşivdeki belgelerden hesaplar.
  Hangi belgenin ötekinin yenisi sayıldığı kuralı da oradadır.
- Belgenin adı, açıklaması ve geri çekme nedeni de kişisel veri sayılır: veritabanında şifreli durur, günlüğe düşmez.
- Belge süresinin kuralı tek yerdedir: hangi belge ötekinin yenisidir `DocumentRenewal` (eksik belge
  listesi de kullanır), hangi belge sayılır `IExpiringDocuments`, ne zaman haber verilir `ExpirySchedule`.
  Kime haber verildiği platform veritabanındadır (`SentExpiryReminder`), yalnız numara ve tarih taşır.
- Firmaya hatırlatma (`Features/Reminders`) Ekipzen'den ad taşıyarak çıkan tek metindir: kapanmayan ay, çalışanın adı, belgenin adı.
  Metni yalnız `ReminderText` kurar; elle gidenle kendiliğinden giden, e-posta ile WhatsApp aynı metindir, WhatsApp'ınki bağlantının
  adresinde gittiği için kısalır. TC, ücret, izin ve sağlığı anlatan belgenin adı (`DocumentCatalog.RevealsHealth`) yazılmaz; metin
  saklanmaz, günlüğe düşmez. Yalnız girişini yapmış firma yetkilisine gider. Müşavire giden ileti (`AdvisorReminderEmail`) kişi adı,
  belge adı ve tutar taşımaz.
- Ad taşıyan ileti 29 Aralık 2026'dan beri kimsenin onayını beklemeden de gider (önceki kural yalnız müşavirin isteğiyle gitmesiydi):
  firma neyi hazırlayacağını, müşavir her seferinde düğmeye basmadan öğrensin. Karşılığında müşavir her türü bütün firmalarda ya da
  tek firmada kapatabilir (`MutedReminder`); firmanın müşavirlerinden birinin kapattığı gitmez, girişini yapmış müşaviri olmayan
  firmaya yalnız belge süresi gider. WhatsApp kendiliğinden gönderilmez.
- Kendiliğinden giden hatırlatmanın kuralı: hafta `ReminderSchedule`, belge basamağı `ExpirySchedule`, kime ne gideceği
  `ReminderPlanner`. Müşavirin haftası firma başına değil, bütün firmaları için tektir; belge basamağı haftadan kısa olamaz, yoksa
  müşavirin özeti onu atlar. Kişi, firma ve gün başına tek ileti vardır, bunu `SentReminder`ın benzersiz indeksi tutar. Kayıt gönderimden önce
  kesinleşir; yalnız gitmediği kesin olan ileti yeniden denenir. Uygulama içinde zamanlayıcı kurulmaz; gönderimi operatörün isteği
  başlatır, isteğe gün yalnız geliştirme ortamında verilebilir. Hatırlatma taşıyan her e-posta `ReminderMailer`dan geçer.
- Elle hatırlatmada her düğme yalnız kendi kanalını kullanır. İstek ekranda görülenin özetini taşır; metin, alıcı, numara ya da son
  hatırlatma değiştiyse gönderilmez. E-posta ancak sunucu kabul edince "gönderildi", açıkça reddedince ya da ileti sunucuya hiç
  verilemeyince (`EmailNotSentException`) "gönderilemedi" sayılır; ötesi bilinmez. WhatsApp için yalnız "hazırlandı" ya da "açıldı" denir.
- Müşavir paneli (`GET /api/musavir-paneli`) şifreli hiçbir kaydı açmaz ve oradan onay verilmez.
- İcra kaydına (`Garnishments`) yazan her işlem `GarnishmentStore` üzerinden geçer ve önce personelin satırını kilitler;
  sıra ve aynı dosya denetimi buna dayanır. Dosya no, tutar ve alacaklı günlüğe, hata mesajına ve adrese yazılmaz;
  bu sütunlara benzersiz indeks konmaz, SQL Server hata metnine satırdaki değeri yazar.
- İzin, bakiye ve çalışma düzeni `Domain/Leave` içindedir. Bakiye saklanmaz: `LeaveAccount`, yazılı hareketler ile
  hizmet yıllarının kazandırdığı izinden hesaplar. Defter satırı değişmez ve silinmez; onaylanan gün `LeaveRequest.Days`
  içinde kalır, iptalde aynısı döner.
- İzin ve defter satırı bir çalışma dönemine tarihiyle bağlıdır (dönemler kesişmez, ayrı anahtar yoktur). Personelin
  tarihini değiştiren her yol `AnyLeaveOutsideAsync` denetiminden geçer; dönemin dışında kalan defter satırları gün gün
  sıfır olmalıdır.
- İzne yazan her işlem `LeaveStore` üzerinden geçer ve önce personelin satırını kilitler (`LockEmployeeAsync`). İznin
  türü, notu ve gerekçesi sağlık bilgisi sayılır: şifreli yazılır, bunları taşıyan kayıtların `ToString` metni boştur.
- Bir günün çalışma günü, hafta tatili ya da çalışılmayan gün olduğu yalnız `WorkSchedule` ile sorulur; kişinin kendi
  düzeni firmanınkinin yerine geçer. Resmî tatil `HolidayCalendar`, izin türü `LeaveCatalog` içindedir.
- Açık ayın puantajı saklanmaz: `EmployeeMonth`, düzen, resmî tatil, izin ve istisnadan (`TimesheetEntries`) okunurken
  hesaplar. Kapanış, dosya ve bordro toplamı yalnız `ITimesheetReader` üzerinden okur, tabloları kendisi toplamaz.
  Prim günü ile çalışılan gün ayrı alanlardır; güvenle bulunamayan sayı boş döner, tahmin edilmez.
- Puantaja yazan her işlem `TimesheetStore` üzerinden geçer ve önce personelin satırını kilitler. Satır değişmez ve
  silinmez, geri alınır. Rapor ve ücretsiz izin buraya değil izne yazılır. Eksik günün nedeni ve notu şifrelidir,
  bunları taşıyan kayıtların `ToString` metni boştur; neden `MissingReasonCatalog` içindedir.
- Mevzuattan gelen gün ve süre kodun içine gömülmez: kaynağı ve okunduğu günle, geçerlilik tarihli satır olarak durur.
- Bordro hesabı (`Domain/Payroll`) hiçbir oranı ve tutarı kendisi yazmaz; hepsi kaynağı ve geçerli olduğu aylarla
  `StatutoryCalendar` içindedir. Yayımlanmamış tutar tahmin edilmez: kesinleşmemiş ay hesaplanmaz. Tutar değişince eski
  dönem düzeltilmez, yenisi açılır. Desteklenmeyen durum yaklaşık hesaplanmaz, nedeniyle reddedilir.
- Sözleşmeyle değişebilen kalemler (fazla çalışma katsayısı, tatil çalışması, aylık saat, yemek) `PayItemCatalog`
  içindedir; kanundaki değer de yalnız orada durur. Uygulanan değeri ve tutarı `PayRates` bulur: kişi, firma, kanun
  sırasıyla. Puantajın ek kazancı (`ExtraPay`) da bordro da onu kullanır, formül ikinci bir yerde yazılmaz.
- Kapalı ay (`MonthClosings`) değişmez. Denetim tek yerdedir: `TenantDbContext.SaveChangesAsync` değişen satırların hangi günlere
  dokunduğuna `ClosedMonthGuard` ile bakar. Bu yüzden ayı değiştiren tabloya `ExecuteUpdate`, `ExecuteDelete` ya da elle SQL ile
  yazılmaz ve yeni firma tablosu ayı değiştirip değiştirmediğiyle birlikte listeye girer (`KapaliAyaYazilamazTests`).
- Ay kilidi (`MonthLock`) her zaman personelin satırından önce alınır; ters sıra kapanışla karşılıklı kilitlenir. Yazan işlem
  kilidi paylaşır, kapatan ve geri açan tek başına alır.
- Kapalı ay her yerde donmuş kayıttan (`IClosedMonthReader`) okunur; kayıt açılamazsa hata döner, canlı hesaba dönülmez. Donmuş
  biçim (`ClosedMonth`) yalnız alan eklenerek büyür, alan adı değişmez (`DonmusKaydinBicimi_Degismez`). İçinde ücret ve sağlık
  bilgisi vardır: şifreli yazılır, günlüğe düşmez. Kapanış satırı silinmez, geri açılan ay iz olarak kalır.
- Ücret ve hesap kuralı ay başından, kişininki yeniden işe giriş gününden de geçerlidir; yeni değer yeni aydır, eskisi düzeltilmez. Çalışanın hakkını kanunun
  altına düşüren değer kaydedilmez. Ücret şifrelidir, taşıyan kayıtların `ToString` metni boştur; ücreti olmayan ayda
  tutar uydurulmaz, boş döner.
- Bordro yalnız kapalı aydan (`IClosedMonthReader`) hesaplanır; taslağı saklanmaz, `PayrollDrafts` her okumada yeniden hesaplar.
  Müşavirin onayı aynı hesabı ay kilidi altında yineler, ekranda görülenin özetiyle (`Fingerprint`) karşılaştırır ve dondurur
  (`ApprovedPayrolls`, `ApprovedPayslips`; değişmeleri veritabanındaki tetikleyiciyle de kapalıdır). Onaylayan ve geri alan yalnız müşavirdir.
- Onay, geri alınmadıysa ve dayandığı kapanış açılmadıysa geçerlidir. Bu kural yalnız `PayrollQueries.InForce` içindedir; çalışana
  gösteren de, sonraki aya matrah ve icra toplamı devreden de onu kullanır. Eksik ay sıfır sayılmaz, adıyla söylenir (`PayrollHistory`).
- Donmuş bordronun biçimi (`Payslip` ve taşıdıkları) yalnız boş olabilen alan eklenerek büyür (`DonmusBordronunBicimi_Degismez`).
  Bordro, aylık girdiler ve müşavirin programındaki tutarlar şifreli durur, günlüğe ve hata iletisine yazılmaz.
- Müşavirin programındaki tutarlar programın kendi dökümü, genel Excel şablonu ya da elle girişle gelir. Herkesin kullandığı bir sütun
  yazımı `ExternalStatementSheet` listesine eklenir. Bir programın kısaltmaları ve sütunlarının gerçek anlamı ise kendi klasöründe
  `IExternalStatementFormat` uygulayan bir sınıftır ve genel başlıklardan önce denenir: aynı başlık iki programda başka kalem olabilir.
- Dökümde olmayan kalem karşılaştırılmaz ve hesaplanıp dökümde varmış gibi gösterilmez. Önceki ayların matrahını döküm doldurur
  (`StatementTaxBases`), iki matrah birlikte ya da hiç: vergi matrahı dökümdeki iki sütunun farkıdır, istisna matrahını `EarlierTaxBaseReader`
  bulur ve dökümde kesilen vergiyle sınar, tutmazsa kişiye sorulur. Elle yazılana ve onaylı aydan gelene dokunulmaz. Dökümden dolan
  `TaxBasesFromStatement` ile ayrılır; bu işareti istek belirleyemez.
- Bordronun kuralı değişecekse önce resmî örnek testi (`TebligOrnekleriTests`) ya da yeni bir kaynak gösterilir; tek bir
  bordroyu tutturmak için kural bükülmez. Kapsamı ve kaynakları `docs/bordro-hesabi.md` anlatır.
- Excel aktarımı (`Features/Personnel/Import`) kendi kuralını yazmaz: hücreyi karta çevirir, kararı kartın kuralları
  verir. Yeni bir sütun yazımı yalnız `ColumnMatcher` listesine eklenir. Emin olunamayan hücre tahmin edilmez, hata olur;
  ücret, meslek kodu, banka ve sicil numarasındaki sorun ise satırı durdurmaz, o bilgi boş kalır, uyarı olur (`Notices`).
- Aktarım kayıtlı kişinin yalnız boş bilgisini doldurur (`CardCompletion`), dolu alan ve kayıtlı ücret hiç değişmez. Kim olduğu
  ya da hangi çalışma dönemi olduğu kesin değilse kimseye dokunulmaz (`RegisteredEmployees`): TC tutup ad tutmuyorsa ya da iki
  satır aynı karta denk geliyorsa da. Önizleme ile kayıt aynı yoldan
  (`ImportWriter`) geçer. Kapalı ayı değiştirecek bilgi yazılmadan önce elenir; `ClosedMonthGuard` yine de son denetimdir.
- Aktarım bütün personel tablosunu kilitler (`LockAllEmployeesAsync`), iki aktarım aynı anda yürümez; tek kişilik işlemler de
  bekler, bu yüzden kilit kartın kendi satırında, birincil anahtardadır. Önizlemede toplu seçilen alan hiçbir zaman seçili gelmez.
- Bordro programına giden dosya: çekirdek hiçbir programı tanımaz. Bir programın adı, kodları ve sütunları yalnız kendi
  klasöründedir (`Infrastructure/PayrollFiles/<Program>`); `BordroProgramiAdiTests` bütün kaynağı ve ekranı buna göre okur.
  Yeni program `IPayrollFileFormat` uygulayan yeni bir sınıftır, başka hiçbir yere yazılmaz. Biçimin zorunlu tuttuğu alan
  boşsa kişi dosyaya girmez; emin olunamayan değer yazılmaz, `Notes` ile söylenir.
- Puantaj dosyası yalnız `IClosedMonthReader` ile okunur, canlı puantaja ve ücrete bakmaz; ay kapalı değilse dosya yoktur.
  Kapanışta boş kalan sayı dosyada da boştur, nedeni indirmeden önce söylenir.
- Dosyayı üreten her uç indirmeyi önce `IPayrollFileLog` ile yazar, kayıt yazılamazsa dosya verilmez. Dosya saklanmaz,
  günlüğe ve hata yanıtına içeriği düşmez. Kayıt değişmez (tetikleyici) ve yalnız firma yetkilisine açıktır.
- Excel dosyası `Spreadsheets/XlsWriter` ve `XlsxWriter` ile yazılır. İkisinde de formül yazan yol yoktur: "=" ile başlayan
  ad metin kalır. Bu yüzden dosyaya formül eklenmez, sayının kendisi yazılır.
- Dosya alan uç dosyayı diske yazdırmaz (`RequestFormLimits` ile `MemoryBufferThreshold`) ve okunan dosyada boyutu,
  açılmış boyutu ve satır sayısını sınırlar. Dosyadaki formül hesaplanmaz.
- `Platform` bölümü (kullanıcı, firma, erişim, oturum) ayrı bir veritabanıdır ve özlük kodunu
  tanımaz. Firma veritabanında hesap tutulmaz. Aktif firma oturumda değil adrestedir.
- Erişim token'ı yalnız kişinin kimliğini ve oturum numarasını taşır; firma, rol, ad ve e-posta eklenmez. Hesap yalnız
  davetle açılır (`IInvitationService`), kayıt ucu yoktur. Hesabın adını operatörün isteği belirler; firmanın davetindeki ad
  var olan hesabı değiştirmez.
- Firma verisine yalnız iki adımlı girişi açık kişinin açık oturumu ulaşır; kapı ikisine de her istekte
  bakar. Tek istisna `TwoFactorPolicy` içindedir: yalnız çalışan olan hesap kendi kaydına kodsuz girebilir; aynı hesap bir
  firmada yetkili ya da müşavirse kod her yerde şarttır. İki adımlı girişi açan, sıfırlayan ya da parolayı değiştiren her işlem kişinin bütün oturumlarını
  kapatır; kapının denetimi buna dayanır.
- Girişe, oturuma ya da doğrulama anahtarına dokunan her işlem önce kişi satırını kilitler
  (`PlatformDbContext.LockUserAsync` ya da `PasswordVerifier`).
- Yetki belirtmeyen uç oturum ister. Herkese açık uçların listesi testte sabittir
  (`HerkeseAcikUclar_YalnizBunlardir`).
- Arayüzde açık firma yalnız adrestedir (`/app/f/12`); oturuma, depoya ya da genel duruma yazılmaz.
- Oturum sekmeler arasında ortaktır ve IndexedDB'dedir (`frontend/src/api/session.ts`). Yenileme token'ı
  bir kez kullanıldığı için bütün sekmelerde tek yenileme yapılır (`renewSession`); `/auth/refresh`
  başka yerden çağrılmaz. localStorage'a dönülmez, sekmeler orada eski token'ı okuyabiliyor.
- Sayfalar başka adresten dosya, yazı tipi ya da betik yüklemez; güvenlik başlıkları (`WebSecurity`)
  buna izin vermez.
- Ekranlar `frontend/src/ui/` parçalarıyla kurulur: `Hero` ile açılır, ana iş tek düğmedir, durum yalnız renkle söylenmez.
  Yazı ve alan renkleri `styles/tokens.css` içinden gelir; yeni renk çifti `contrast.test.ts` içine eklenir.
- Sır depoya yazılmaz, `appsettings` dosyalarına da. Güvenlik açığı commit'te ya da pull request'te
  anlatılmaz; depo herkese açıktır.
- Müşavir erişimi, firmanın yazılı onayını veren kişi ve onay tarihi olmadan açılmaz. Kural hem
  `TenantAccess` içinde hem veritabanı kısıtındadır.

## Bitti tanımı ve kod standartları

- Bitti: kabul testi CI'da SQL 2019 ile yeşil, derleme uyarısız, karar `CONTEXT.md` içinde.
- Her kabul ölçütüne en az bir test yazılır.
- Metot karmaşıklığı en çok 10'dur; backend'de CA1502, arayüzde oxlint denetler.
- Döngü içinde veritabanı sorgusu yoktur; tek istisna firmalar arası okumadır.
- Yorum yalnız nedeni açıklar; arşivin tarihçe yorumları taşınmaz.

# Repository Workflow

- Keep local work in small, reviewable commits and regularly compare it with the `ekipzen`
  GitHub remote.
- After a development batch is complete and verified, request one explicit approval for the
  reported synchronization batch. That single approval may cover the named feature-branch push,
  merge into the named target branch, and target-branch push.
- Before requesting batch approval, report the exact source/target refs, commits, changed files,
  verification results, and all Git operations that the approval will authorize.
- Do not expand an approved batch to additional commits, branches, tags, or remotes.
- Never force-push or rewrite shared history unless the user explicitly approves that exact
  destructive operation.
- The default branch is `master`. The remote is named `ekipzen` and points to
  `https://github.com/MuhammetSaitAkgunes/Ekipzen.git`.

# Project Memory

- MCP server: `msa_project_memory`, project key `ekipzen` — always pass `project="ekipzen"`.
- **Memory entries written before December 2026 describe the archived codebase.** Treat them as
  history of `Ekipzen-arsiv`, not as current behavior. Verify against this repository's source.
- Registered canonical checkout must be updated by the user to this repository's root
  (`C:\Users\Lenovo\OneDrive\Masaüstü\Projeler\Pixmod Base Folder\Ekipzen`). Until it is, do not
  call `knowledge_write` / `knowledge_update`.
- Use a narrow `knowledge_search` first, `knowledge_get` only for relevant results; never bulk
  read. Write only durable knowledge (architecture invariants, business rules, contracts,
  deployment invariants, verified known issues) with accurate `source_files`.
- Never write memory from a Git worktree; if the MCP rejects a workspace, report it instead of
  bypassing it.

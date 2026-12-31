# CONTEXT.md — Ekipzen

> Bu dosya projenin tek bağlam kaynağıdır. Projeye yeni katılan bir kişi ya da araç (Claude, Dots vb.) önce burayı okur.
> Üst bölüm (1-6) her zaman BUGÜNÜ anlatır ve gerektikçe yeniden yazılır.
> Alt bölüm (7) karar günlüğüdür: sadece eklenir, hiç silinmez.
> Bu, herkese açık depo kopyasıdır; ticari satırlar bilerek çıkarılmıştır.

Son güncelleme: 2026-12-31

---

## 1. Amaç
Mali müşavirler ve müşteri firmaları arasında personel verisinin WhatsApp, e-posta, telefon ve Excel ile dağınık toplanmasını bitirmek. Bugün bu iş bir müşavir ofisinde ayda yaklaşık bir personel-haftası sürüyor. Ekipzen, firmaların personel özlük bilgilerini düzenli, kategorili bir web arşivinde tutmasını ve müşavirin bu veriye tek yerden erişmesini sağlar.

## 2. Kapsam
**Kapsamda:**
- Kategorili, web arşivi tarzında özlük (personel dosyası) takibi
- Firma bazlı kurulum ve müşavire yetki verme
- İzin ve istisnayla puantaj, ay sonu kapanışı ve Luca dosyaları
- Çalışanın kendi girişi: telefondan izin ister, belge yükler
- Bordro hesaplama motoru: ikincil modül, kontrollü geçişle

**Kapsam dışı (bilinçli olarak yapmıyoruz):**
- Büyük İK paketleriyle her alanda rekabet etmek
- Bordroyu ürünün merkezine koymak

**Pilotun altı maddesi (24 Aralık listesi, ana dalda):**
1. Firma ve personel kaydı, müşavirin Excel'inden toplu aktarım
2. Personel başına kategorili özlük arşivi
3. Eksik belge listesi: hangi firmada kimin neyi eksik, tek ekranda
4. Yetki: firma yalnız kendini, müşavir yetkili olduğu firmaları görür
5. Son tarihi olan belgeler için süre dolmadan bildirim
6. İcra kaydı: yazının kendisi + bordronun sonra okuyacağı alanlar (dosya no, tebliğ tarihi, borç tutarı, kesinti türü ve oranı, sıra, durum)

**Bitmiş Ekipzen (28 Aralık, sırasıyla):**
1. İzin (talep, onay, bakiye, resmî tatiller) ve istisnayla puantaj (eksik gün, rapor, mesai)
2. Çalışanın kendi girişi
3. Ay sonu kapanışı: kontrol listesi, firma onayı, ay kilidi, Luca dosyaları
4. Kontrol modunda bordro: Ekipzen hesaplar, Luca'nın sonucuyla karşılaştırır; resmî bordro Luca'da kalır
5. Müşavir paneli: firma başına durum, firmaya hatırlatma
6. Yeni arayüz tasarımı ve son tur (belge erişim kaydı)

## 3. Özellikler
Koddan okundu (24 Aralık), testler çalıştırılmadı. Ayrıntı: https://claude.ai/artifact/ABL2WKxJBqU5vj5L9ptCzo

| Özellik | Yeni depo | Arşiv | Not |
|---|---|---|---|
| 1. Kayıt ve Excel aktarımı | Personel kartı (ekleme, düzeltme, liste, arama, yeniden işe alma, SGK ayrılış nedeni), aylara göre sigorta ve vergi durumu ve Excel aktarımı var | Yarım | Şablon şart değil. Aktarım ücreti de yazar ve kayıtlı kişinin boş bilgilerini tamamlar; müşavirin gerçek dosyasıyla denenmedi |
| 2. Özlük arşivi | Var: kategorili yükleme, son tarih, açma ve indirme, düzeltme, geri çekme | Yarım | Arşivinkinde kategori ve geçerlilik tarihi yok |
| 3. Eksik belge listesi | Var (bütün firmalar tek listede, süresi dolanlar ayrı, süzgeçler) | Yarım, zayıf | Kayıt elle açılıyor, dosyayla bağı yok |
| 4. Yetki | Sunucu tarafı ve ekranları var (giriş, davet, iki adımlı kurulum, Firmalarım); yetkili ve müşavir erişimini operatör, çalışanınkini firma yetkilisi açar | Firma tarafı var, müşavir yok | En büyük iş; bir e-posta tek firmaya bağlı |
| 5. Süre bildirimi | Var: bütün firmalar tek ekranda; son tarih yaklaşınca ve geçince firmaya adıyla, müşavire sayısıyla e-posta | Yarım, zayıf | İsteği her gün gönderecek dış tetikleyici barındırmayla kurulacak |
| 6. İcra kaydı | Var: dosyalar, sıra, durum, bağlı yazı; kesintiyi bordro hesaplar | Yok | Sıfırdan yazıldı |
| TenantId | Var; ilk ürün tablosu personel | Var | Pixmod ortak çekirdeğine taşınacak |
| İzin | Var: çalışma düzeni, resmî tatil, talep, onay, iptal, bakiye defteri | Var | Arşivdeki sabit 24 gün yerine kanundaki süreler |
| Çalışanın girişi | Var: telefondan izin isteme, bakiye, belge gönderme, müşavirin onayladığı ayda kendi bordrosu; firmada gelen belgeler ekranı | Yok | İcra dosyasını ve firmanın iç notlarını görmez |
| Puantaj | Var: istisnayla giriş, firma ve kişi ayı, toplamlar, belirsiz kalanlar, firma ve kişi oranlarıyla ek kazanç; kapalı ay donmuş kayıttan okunur | Giriş-çıkış saatiyle | Yalnız istisna yazılır, ay hesaplanır |
| Ay kapanışı | Var: kontrol listesi, firma onayı, ay kilidi, gerekçeyle geri açma, geçmiş | Yok | Kapalı ayın sayıları donar; müşavir onaylayamaz, geri açabilir |
| Bordro dosyaları | Var: seçilen personelin dosyası ve kapanmış ayın puantajı, programdan bağımsız Excel ya da program şablonu olarak; eksikler indirmeden önce görünür | Yok | Üretilen dosya gerçek programda henüz denenmedi |
| Bordro | Var, kontrol modunda: kapalı aydan hesap, kişi kişi döküm, aylık girdiler, müşavirin programının dökümüyle, Excel şablonuyla ya da elle karşılaştırma, müşavir onayı | Var | İkincil modül. Hesabı bir mali müşavir henüz onaylamadı; 2027 tutarları yayımlanınca eklenir |
| Müşavir paneli ve hatırlatma | Var: bütün firmaların kapanmamış ayı, bordro onayı, eksik ve süresi dolan belgesi tek listede; dört tür hatırlatma e-postayla kendiliğinden gider, hangisinin gideceğini müşavir seçer; elle hatırlatma için ayrı e-posta ve WhatsApp düğmeleri | Yok | WhatsApp'ta Gönder'e müşavir basar; günlük isteği gönderecek dış tetikleyici barındırmayla kurulacak |

## 4. Mimari ve teknoloji
- Dil / framework: .NET 10 (LTS)
- Depolar: `Ekipzen` (yeni; platform veritabanı, kimlik ve oturum, firma veritabanı ve kurulum, erişim kapısı, ilk ekranlar) ve `Ekipzen-arsiv` (.NET 9, parça alınacak kaynak). Teknik yol haritası: yeni depoda `docs/plans/2026-12-15-ekipzen-yeni-proje.md`
- Veritabanı: her müşteri firma için ayrı veritabanı. Panelden elle açılır; uygulama doğrular, kurar, oluşturmaz ve silmez. Her veritabanı sahibinin damgasını taşır, damga tutmazsa firma açılmaz. Kurulum yarıda kalırsa aynı istekle sürer.
- Kurulu firmaların tablolarını yeni sürüme operatörün tek isteği taşır (`operator.http`), uygulama açılırken kendisi taşımaz. Tabloları geride olan firma o ana kadar 503 döner. Firmalar sırayla ve birbirinden bağımsız güncellenir, istek tekrarlanabilir. Yedek panelden, taşımadan önce alınır
- Kimlik ve yetki (plan: https://claude.ai/artifact/5eQztYfwz3SoJKSDKHkWr5): kullanıcı, firma ve erişim kaydı platform veritabanında; firma veritabanında hesap yok; aktif firma oturumda değil adreste (`/api/firmalar/12/...`); erişim her istekte önbelleksiz kontrol edilir. Açık erişim yoksa 404, firmanın veritabanı açılamıyorsa ya da bağlantı istek sürerken koparsa 503
- Firmalar arası okuma tek yoldan geçer (`IAccessibleCompanies`): firmalar açık erişim kayıtlarından bulunur, her birine sırayla kapıdan girilir, sonuç bellekte birleşir. Açılamayan ya da 5 saniyede yanıt vermeyen firma "okunamadı" diye görünür. İlk kullanan `GET /api/firmalar`, ikincisi eksik belge listesi
- Eksik belge listesi (`GET /api/eksik-belgeler`, tek firma için `/api/firmalar/{no}/eksik-belgeler`) her okumada zorunlu türlerden ve arşivdeki belgelerden hesaplanır, tablosu yoktur. Süresi dolmuş zorunlu belge ayrı görünür; daha ileri tarihli ya da sonradan yüklenmiş tarihsiz belge onun yenisi sayılır. İşten ayrılanın eksiği aranır, süresi dolanı aranmaz
- Erişimi operatör açar ve kapatır (`operator.http`, ekranı yok). Müşavirde onay veren kişi ve tarih zorunlu. Aynı istek tekrarlanınca davet yenilenir; kapatılan müşavir erişimi aynı onayla yeniden açılmaz
- Oturum: 15 dakikalık erişim token'ı ve her kullanımda değişen 7 günlük yenileme token'ı; oturum en çok 30 gün sürer (`Jwt:MaxSessionDays`). Kullanılmış yenileme token'ı yeniden gelirse o oturum kapanır; arayüz oturumu IndexedDB'de tutar ve bütün sekmelerde tek yenileme yapar
- İki adımlı giriş: doğrulama uygulaması kodu (TOTP, ASP.NET Core Identity). Kurmamış hesap ve kapanmış oturum firma verisine ulaşamaz, kapı her istekte bakar. Her kod bir kez geçer; beş hatalı kod girişi 15 dakika kapatır. Anahtar veritabanında Data Protection ile şifreli durur
- Unutulan parola: e-postayla 1 saatlik tek kullanımlık bağlantı. Bütün oturumlar kapanır, girişte kod yine istenir. Kayıp telefonu operatör sıfırlar (`operator.http`)
- Hassas veri: TC, IBAN, hesap numarası, SGK sicil no ve özlük belgeleri uygulamada şifrelenir (Data Protection, firmaya bağlı); sağlık notu eklenince o da. TC araması ve mükerrer denetimi anahtarlı özetle, yalnız tam 11 hane; özetin anahtarı firmaya özeldir ve kendi veritabanında şifreli durur
- Özlük belgeleri: türler, zorunlulukları ve süreleri kodda tek listede (`DocumentCatalog`); eksik belge listesi ve süre bildirimi oradan sorar. Dosyaların hepsi web klasörünün dışında, firmaya göre ayrılmış klasörde şifreli durur (`Documents:Path`); belge adı ve açıklaması da şifreli. PDF, JPG, PNG, Word; en çok 10 MB. Yanlış belge silinmez, nedeniyle geri çekilir
- Belge saklama süresi: işten ayrılınca başlar, seçilmemişse 5 yıldır, firma yetkilisi değiştirir ve geçmişi kalır. Bazı türlerde yasal alt sınır daha uzundur (SGK ve ücret evrakı 10, çıkış evrakı 11, sağlık dosyası 15 yıl), kaynağıyla kodda durur (`RetentionSchedule`). Süresi dolan yalnız listelenir; yetkili seçip ikinci kez onaylayınca dosyası ve okunan her şeyi kalıcı silinir, geriye türü, kimin belgesi olduğu, kimin ne zaman onayladığı kalır (`DocumentErasures`). Çalışanın belgesi hiçbir yoldan silinemez. Bordro, kapanan ay, izin ve açılış kaydı kapsam dışıdır
- Personel: ayrılan silinmez, son çalışma günü yazılır. Zorunlu olan ad, soyad ve işe giriş tarihi; TC girilirse doğru ve firmada tek olmalı. Yanıtı ulaşmayan kayıt aynı gönderim numarasıyla yinelenir, ikinci kart açılmaz. İki kişinin düzeltmesi birbirini ezmez
- Çalışma dönemleri: kart süren ya da en son dönemi anlatır. Ayrılan kişi kartından yeniden işe alınır; biten dönem tarihleri ve iş bilgileriyle `PastEmployments` tablosunda saklanır, kartta okunur. Dönemler kesişemez. Biten dönemi silen ya da ayrılışını 30 günden çok ileri alan düzeltme ancak kişi "tarih yanlış yazılmıştı" derse kaydedilir; onay yalnız sorulan tarihler için geçerlidir. Excel aktarımı dönem açmaz, geri dönmüş görünen kişiyi atlayıp karta yönlendirir
- Sigorta ve vergi durumu: sigortalılık, prim teşvikinin kanun numarası, engellilik derecesi ve asgari ücret istisnası ay başından, aynı ay çıkıp yeniden girende giriş gününden geçerli yazılır, hepsi isteğe bağlı. Ayrılış nedeni karttadır, biten dönemle saklanır ve orada sonradan düzeltilebilir. Teşvik, derece ve neden sağlık bilgisi gibi şifreli durur. Kod listeleri SGK'dan, kaynağıyla kodda
- Belge süreleri: son tarihine 30 gün kalan ve geçen belgeler kişinin bütün firmaları için tek ekranda (`/app/belge-sureleri`). 30 gün kala, 7 gün kala ve son tarih geçince birer kez hatırlatılır. Kime haber verildiği platform veritabanında durur
- İcra: personelin birden çok dosyası olur, sıra bütün olarak tek istekle verilir. Oran yazıdan gelir ve kesir olarak durur (1/3 yuvarlanmaz); kodda mevzuat oranı yoktur. Kapanan dosya silinmez, sıradan çıkar. Yazının dosyası özlük arşivindedir, icra kaydı yalnız belge numarasını tutar
- İzin: talep ile karar ayrı adımdır, onayla gün bakiyeden düşer, iptalle aynen döner. Bakiye saklanmaz, defterdeki satırlar ile hizmet yıllarının kazandırdığı izinden (İş Kanunu md. 53) okunurken hesaplanır; Ekipzen'den öncesi açılış bakiyesiyle girilir. Yıllık izinde hafta tatili ve resmî tatil sayılmaz, yarım gün tatil yarım gün sayılır; çalışılmayan ama hafta tatili olmayan cumartesi sayılır. İznin türü ve notu şifreli durur
- Puantaj: herkes çalışma düzenindeki kadar çalışmış sayılır; yalnız eksik gün, düzen dışı çalışma ve yemek günü yazılır. Onaylı izin ve resmî tatil kendiliğinden gelir, rapor izin olarak yazılır. Ay saklanmaz, okunurken hesaplanır. Prim günü ile çalışılan gün ayrıdır: ay tamsa prim günü 30, eksik varsa ayın kendi gününden düşülür. Aynı güne izin ve kayıt düşerse izin sayılır, kişi uyarılır
- Hesap kuralı ve ücret: fazla çalışma, tatil çalışması, aylık saat ve yemek değerleri firma ya da kişi için ay başından geçerli yazılır; yazılmayan kalem bir üstten gelir (kişi, firma, kanun). Kanunun altındaki değer reddedilir. Puantaj uygulanan değeri kaynağıyla gösterir, ücret girilmişse tutarı hesaplar; bordro değildir. Bordro çekirdeği aynı değerleri okur. Ücret şifreli durur
- Ay kapanışı: firma yetkilisi gördüğü sayıları onaylar, ay kilitlenir ve herkesin sayıları şifreli donar (`ClosedEmployees`). Ayı değiştiren her yazma kapalı aya dokunuyorsa reddedilir; denetim kaydetmenin içindedir, tek tek ekranlarda değil. Karara bağlanmamış izin ve hesaplanamayan kişi engeller, eksik belge ve girilmemiş ücret uyarır. Yetkili ya da müşavir gerekçeyle geri açar, onay düşer, eski kayıt iz olarak kalır. Kapandıktan sonra eklenen personel o aya girmez, ekranda söylenir. İcra dondurulmaz
- Bordro: yalnız kapalı aydan, her okumada yeniden hesaplanır; saklanan bir taslak yoktur. Müşavir gördüğü bordroyu onaylar, sunucu aynı hesabı ay kilidi altında yineleyip özetleri karşılaştırır ve şifreli dondurur (`ApprovedPayslips`). Ay geri açılınca ya da müşavir onayını geri alınca onay düşer, çalışan bordrosunu göremez. Yıl içi matrah ve icra toplamı önceki onaylı bordrolardan devreder; eksik ay adıyla söylenir, sıfır sayılmaz. Önceki bir ay sonradan değişirse onu izleyen bütün aylar uyarır, onayları düşmez. Müşavirin programındaki tutarlar programın kendi dökümüyle, genel Excel şablonuyla ya da elle girer, kalem başına 5 kuruşu aşan fark gösterilir. Döküm önceki ayların matrahını da doldurur; istisna matrahı dökümde olmadığı için hesaplanır ve kesilen vergiyle sınanır, tutmazsa kişiye sorulur
- Müşavir paneli (`GET /api/musavir-paneli`) firmalar arası okumanın üçüncü kullanıcısıdır, tablosu yoktur, her okumada hesaplanır ve yalnız kişinin müşavir olduğu firmaları gösterir. Biten son ay her zaman beklenir; daha eskiler ancak firmanın kapattığı ilk aydan sonra
- Kendiliğinden hatırlatma: günlük işi operatörün isteği başlatır (`operator.http`), içeride zamanlayıcı yok. Ay kapanışı ve eksik belge firmaya haftada bir, belge süresi basamaklarında; bordro onayı müşavire firma ayı kapatınca ve sonra haftada bir. Müşavirin haftası bütün firmaları için tektir, süresi yaklaşan ve geçen belgelerin sayısı da o iletidedir. Kişiye bir firma için günde en çok bir ileti gider, bunu veritabanı tutar. Girişini yapmış yetkilisi olmayan firmaya ileti gitmez, ekran bunu yazar. Hafta, son gidişten 7 gündür. Müşavir türü bütün firmalarında ya da tek firmada kapatır (`/app/hatirlatmalar`), geçmişi aynı ekranda görür; müşavirlerden birinin kapattığı firmaya gitmez. Yerelde istek başka bir günmüş gibi gönderilebilir
- Elle hatırlatma: iki ayrı düğme, her biri yalnız kendi kanalı. İletiyi sunucu kurar, müşavir göndermeden önce aynen görür. E-posta davetini kabul etmiş firma yetkililerine gider; WhatsApp bağlantısı firmanın tek numarasına aynı içerikle açılır, çok uzunsa sonunda kaç kaydın kaldığını söyler. Kayıt (`CompanyReminders`) e-postadan önce yazılır, aynı ileti iki kez gitmez. Sağlıkla ilgili belgenin adı iletide geçmez. İletinin metni saklanmaz ve günlüğe yazılmaz
- Çalışma düzeni firmanındır ve geçerlilik tarihlidir; farklı çalışan kişinin kendi düzeni olur. Resmî tatiller 2025-2031 için kodda, tarihli listede (Diyanet)
- Bordro programına giden dosyalar: çekirdek hiçbir programı tanımaz, her program kendi klasöründe tek bir çeviricidir (`Infrastructure/PayrollFiles`), program kullanmayan için Genel Excel. Biçimin istediği alanı boş olan kişi dosyaya girmez. Puantaj dosyası yalnız kapanışta donmuş aydan çıkar. Dosya saklanmaz; her indirme değişmeyen bir kayda yazılır, kaydı yalnız firma yetkilisi görür
- Excel aktarımı: `.xlsx` ve `.xls`, en çok 5 MB ve 2000 kişi. Başlıklar bilinen adlara göre eşlenir, kalanını kişi seçer; kaydetmeden önce satır satır önizleme. Dosya sunucuda saklanmaz. Kayıtlı kişinin yalnız boş bilgileri dolar, dolu alan ve kayıtlı ücret değişmez; TC yoksa aynı ad ve işe giriş tarihi aynı kişi sayılır; birden çok kişi uyuyorsa, TC tutup ad tutmuyorsa ya da iki satır aynı karta denk geliyorsa kimseye dokunulmaz. Okunamayan banka ya da sicil hücresi kişiyi durdurmaz, o bilgi boş kalır. Ücret, kişinin seçtiği aydan yazılır; günlük ve saatlik ücret yazılmaz. Meslek kodu adıyla ya da adsız okunur ve resmî listeyle karşılaştırılır. Dosyada yazmayan çalışma şekli, sigorta ve vergi durumu önizlemede herkes için birden seçilebilir
- Çalışanın girişi: bir firmadaki bir personel kaydına bağlıdır ve yalnız `/ben` altındaki uçları açar; yeni firma ucu ona kapalı doğar, liste testle sabittir. Firma yetkilisi açar ve kapatır. Hesap açılan her adres yalnız ASCII karakter taşır (Türkçe harf olmaz). Son iş gününden sonra kendiliğinden kapanır, yeniden işe alınan yeniden davet edilir. İki adımlı giriş ona isteğe bağlıdır; aynı hesap bir firmada yetkili ya da müşavirse şarttır
- Çalışanın gönderdiği belge firma kabul edene kadar arşivde sayılmaz (`DocumentSubmissions`). Hangi türleri gönderdiği ve gördüğü `DocumentCatalog` içindedir. İzin kararında firmanın gerekçesi ile çalışana yazılan açıklama ayrı alanlardır. Firma bekleyen işi ekranda sayısıyla görür, e-posta gitmez
- Belge açılış kaydı (`DocumentOpenings`): özlük belgesinin dosyası verilmeden önce kimin, hangi rolle, hangi belgeyi aldığı yazılır; yazılamazsa dosya verilmez. Çalışanın kendi belgesini açması da yazılır. Kaydı yalnız firma yetkilisi görür. Açanın o andaki adı ve adresi satırda durur, belgenin adı durmaz. Satır veritabanında da değiştirilemez ve silinemez, belgenin kendisi süresi dolup silinse de durur
- Barındırma: Turhost Windows hosting ile başlanır (10 veritabanı sınırı; biri platforma gider, en fazla 9 firma). Zorunluluk değil; öneri: 8. veritabanında VPS'e geçiş değerlendirilir.
- Turhost'un cevabı (24 Aralık): .NET 11'e kadar destek; yetki verilen tek SQL kullanıcısı 10 veritabanının hepsine erişir; klasör açılır, yazma izni destekten istenebilir; uygulama en geç 60 dakika boşta kalınca durur.
- Bordro hesabı (`Domain/Payroll`, ayrıntı `docs/bordro-hesabi.md`): yalnız yurt içi özel sektörde standart 4/a çalışanı. Oranlar ve tutarlar kaynağıyla birlikte, geçerli olduğu aylara bağlı veri olarak durur; kesinleşmemiş ay ve desteklenmeyen durum hesaplanmaz, nedeni söylenir. Her kalem ayrı döner
- Mevzuat akışı (öneri): resmî kaynak takibi, değişiklik taslağı, bizim onayımız, Luca sonuçlarıyla karşılaştırma testi, yayın.
- Kütüphaneler: MediatR, QuestPDF vb. mevcut ücretsiz sürümlerde kalacak, gerçekten gerekmedikçe ücretli sürüme geçilmeyecek
- Arayüz: React 19 + TypeScript (`frontend/`), API ile aynı adresten sunulur. Açık firma yalnız adreste (`/app/f/12`). Sayfa dışarıdan dosya yüklemez. Renkler ve ölçüler `styles/tokens.css`, ortak parçalar `ui/` içinde; açık ve koyu tema cihazın ayarını izler

## 5. Prensipler ve kalite standartları
- "Bitti" tanımı: kabul testi SQL 2019'da yeşil, derleme uyarısız, karar bu dosyada
- Kod standartları: her kabul ölçütüne en az bir test, metot karmaşıklığı en çok 10, döngü içinde sorgu yok (tek istisna firmalar arası okuma)
- Yapmayacaklarımız: kapsamı büyütmek için pilotu geciktirmek

## 6. Şu anki durum
- **Konum:** şimdilik Pixmod'un bir modülü olarak sunulur. Firmaları biz kurarız. Müşavir erişimini biz açarız; firmanın onayı zorunludur, onay veren kişi ve tarih kayda geçer.
- **Pilot:** bir mali müşavir ofisinde ve birkaç firmayla açılacak.
- **Ana dalda:** pilotun altı maddesi, çalışma dönemleri, izin, istisnayla puantaj, bordro hesabının çekirdeği, firma ve kişi oranlarıyla puantaj hesabı, çalışanın kendi girişi, kartın bordro alanları, belge açılış kaydı, ay kapanışı ve ay kilidi, bordro programına giden dosyalar, bordro ekranı ve müşavir onayı, SGK meslek kodunu arayarak seçme, müşavir paneli ve firmaya hatırlatma, kendiliğinden giden hatırlatmalar (1–25, 27 ve 28. adımlar), yeni arayüz tasarımı (26. adım), belge saklama süresi (26c), Excel aktarımının ücreti ve kayıtlı kişiyi de alması (29. adım).
- **Şu an üzerinde çalışılan:** programın bordro dökümünün düzenlenmeden okunması ve önceki matrahın ondan dolması (30. adım, `faz4/dokum-okuma`).
- **Denenmeyi bekleyen:** hatırlatmanın gerçek e-posta sunucusundan gitmesi (yerelde klasöre yazılır, sunucu kurulurken denenecek); üretilen dosyaların gerçek bordro programına yüklenmesi. Cinsiyet ve ayrılış nedeninin yazımı tahmindir, program kabul etmezse yalnız çevirici düzeltilir.
- **Sıradaki adım:** son tur. Ürün, altı paket bitince müşavire gösterilecek. Turhost'ta deneme kurulumu sona bırakıldı.
- **Gerçek veriden önce şart (öneri):** firma silme, yedekten dönüş denemesi.
- **Açık sorular:**
  - TenantId (kod incelemesinin cevabı): girişi doğru veritabanına ve klasöre yönlendirir, yanlış bağlantıda ikinci savunma katmanıdır, ileride birkaç firmayı tek veritabanında tutma yolunu açık bırakır. Müşavir yetkisini tek başına çözmez.
  - Yeni depo herkese açık ve MIT lisanslı; iş kodu girmeden gizli yapılması önerildi
  - Turhost: panel veritabanını `Turkish_CI_AS` ile açabiliyor mu, kullanıcıya `db_owner` verilebiliyor mu?

---

## 7. Karar günlüğü
> Kural: kayıt başına en fazla 3-4 satır. En yeni kayıt en üste.

### 2026-12-31 — Programın bordro dökümü düzenlenmeden okunur (30. adım)
- **Ne yapıldı:** kısa başlıklı döküm olduğu gibi yüklenir, dosyada olan kalemler karşılaştırılır, önceki ayların iki matrahı ondan dolar. Başka ayın dosyası reddedilir. Tablo değişmedi.
- **Neden:** Ekipzen'deki ilk ayda herkesin matrahı elle yazılacaktı; tutarları elle yapıştırmak da karşılaştırmanın kendisini hataya açıyordu.
- **Alternatif / ödün:** istisna matrahı dökümde yok, hesaplanır; dökümdeki vergiyle tutmazsa yazılmaz, kişiye sorulur. Birleşik işveren payı bölünmedi, toplamıyla karşılaştırılır. Dolan matrah önce değil sonra gösterilir: hiçbir yazılının yerine geçmez, onaya kadar düzeltilir.

### 2026-12-31 — Excel aktarımı ücreti ve kayıtlı kişiyi de alır (29. adım)
- **Ne yapıldı:** personel listesinin ücret, banka, hesap, sicil ve meslek sütunları da alınır; ikinci aktarım kayıtlı kişinin yalnız boş alanlarını doldurur. Kartta dört yeni alan var, firma tabloları güncellenmeli.
- **Neden:** ilk gerçek denemede yalnız ad ve işe giriş geldi; kalanını elle yazmak aktarımın amacını bozuyordu.
- **Alternatif / ödün:** emin olunamayan ücret ve kod boş kalır, nedeni söylenir. Aynı adla aynı gün girenler TC yazılmadan, adı karttakinden farklı olan da kartı düzeltilmeden tamamlanmaz. Ücret yalnız hiç ücreti olmayana yazılır, zam aktarılmaz.

### 2026-12-30 — Saklama süresinin ekranı (26c)
- **Ne yapıldı:** yetkilinin menüsünde "Saklama süresi": süre, süresi dolanlar kişi kişi, silinenler ve kaynağıyla yasal süreler. Silme penceresi, geri gelmeyeceği ayrıca işaretlenmeden düğmesini açmaz; sonucu da pencere söyler.
- **Neden:** silme kişi kişi onaylanır; toplu tek düğme, bakılmadan silmeye yol açardı.

### 2026-12-30 — Belge saklama süresi, sunucu tarafı (26c)
- **Ne yapıldı:** ayrılanın belgeleri firmanın seçtiği süre (varsayılan 5 yıl) dolunca listelenir; yetkili onaylarsa kalıcı silinir, kaydı kalır.
- **Neden:** gereğinden uzun saklanan kişisel veri yüktür, erken silinen evrak ise denetimde eksiktir. Bu yüzden karar kişinindir ve SGK, ücret, sağlık evrakında yasal alt sınır firmanın süresinin önüne geçer.
- **Alternatif / ödün:** satırı bütünüyle silmek yerine boşaltmak seçildi: açılış kaydı ve silmenin kanıtı satıra bağlı. Alt sınırlar ürün kuralıdır, müşavir sınayacak. Müşavir listeyi görmez.

### 2026-12-30 — Yeni tasarım bütün ekranlarda (26. adım)
- **Ne yapıldı:** her ekran koyu bir açılış alanıyla başlar ve durumu orada gösterir; altındaki listeler durumu ikon, renk ve kısa yazıyla birlikte söyler. Müşavir panelinin sayıları listeyi süzer, kartta eksik zorunlu belge yükle düğmeli boş çerçevedir, kartın öteki bölümleri kendi adresinde (`?bolum=`) açılır.
- **Neden:** ekranlar düz ve yazı ağırlıklıydı, durum okunmadan anlaşılmıyordu. Haklar, veri ve sonucu olan adımlardan önceki uyarılar aynı kaldı; yeni paket yok.
- **Alternatif / ödün:** tema seçme düğmesi yok, cihazın ayarı izlenir. İlk izin tarihi telefonda "en geç" diye yazar, çünkü önceki çalışma dönemi o ekranın verisinde yok. Kanuni tutarı kayıtlı olmayan eski aylar artık bordro onayı beklemez.

### 2026-12-29 — Hatırlatmalar kendiliğinden gider (28. adım)
- **Ne yapıldı:** ay kapanışı, belge süresi, eksik belge ve bordro onayı günü gelince onay beklemeden e-postayla hatırlatılır. Müşavir türü bütün firmalarında ya da tek firmada kapatır, giden her şeyi aynı ekranda görür. "Hatırlat" düğmesi WhatsApp ve e-posta diye ikiye ayrıldı.
- **Neden:** onay beklemek istenen kendi kendine işleyişe tersti. Ad taşıyan ileti bu yüzden kendiliğinden de gidiyor; yalnız sayı yazan eski süre iletisi firmaya neyi yenileyeceğini söylemiyordu, müşavire giden iletide sayı kaldı. Müşavirin iletisi haftada bire toplandı: firmalar ayrı günlerde kapandığı için ayrı sayılsaydı neredeyse her gün giderdi.
- **Alternatif / ödün:** kayıt gönderimden önce yazılır: kimse iki kez almaz, ama sonucu bilinmeyen ileti yinelenmez. Müşavirlerden birinin kapattığı tür ötekinin firması için de kapanır. WhatsApp kendiliğinden gitmez.

### 2026-12-29 — Müşavir paneli ve firmaya hatırlatma (25. adım)
- **Ne yapıldı:** müşavir bütün firmalarının ne beklediğini tek listede görür; tek düğme firmaya e-posta yollar ve aynı metinle WhatsApp'ı açar. Onay panelden verilmez, hatırlatma kendiliğinden gitmez.
- **Neden:** firma neyi hazırlayacağını iletiden tam bilsin. Bu yüzden iki kural yalnız bu ileti için değişti: WhatsApp kapsama girdi, e-postada çalışan ve belge adı geçebilir. TC, ücret, dosya ve sağlıkla ilgili belgenin adı yine geçmez; süre bildirimi eskisi gibi yalnız sayı taşır.
- **Alternatif / ödün:** iletiyi WhatsApp'a kendiliğinden göndermek işletme hesabı ister, ertelendi. Ekipzen WhatsApp'ın yalnız açıldığını bilir, gönderildiğini bilemez ve öyle yazar.

### 2026-12-29 — SGK meslek kodu arayarak seçilir
- **Ne yapıldı:** alana basınca açılan pencerede meslek adıyla ya da kodla aranır; kartta kodun yanında ad da okunur.
- **Neden:** formu dolduran kişi kodu ezbere bilemez.
- **Alternatif / ödün:** liste İŞKUR'un sayfasından (7766 meslek, 29.12.2026), tek dosyada; arama sunucuda; listede olmayan kod uyarıyla yine seçilebilir, çünkü resmî listeye kod eklenir.

### 2026-12-29 — Bordro ekranı birleşti (24. adım)
- **Ne yapıldı:** kullanıcı denemesinden geçti ve ana dala girdi. Denemede çıkan iki anlatım eksiği düzeltildi: asgari ücret istisnası uygulanmayan bordro bunu söylüyor, form hangisinin seçileceğini yazıyor.
- **Neden:** sıfır satır gizlenince doğru hesap hata gibi görünüyordu.
- **Alternatif / ödün:** gerçek bir bordro dökümü okutulmadı, hesabı bir mali müşavir henüz onaylamadı; ikisi de ürün bitince müşavirle denenecek.

### 2026-12-29 — Bordro dosyaları gerçek programda denenmeden birleşti (23. adım)
- **Ne yapıldı:** önceki "denenmeden birleştirilmez" kararı değişti; deneme ürün sahibinin isteğiyle ertelendi, dosyalar ana dala girdi.
- **Neden:** sonraki işler bu dalın üstüne kuruluyor; yanlış çıkabilecek yer yalnız çeviricideki iki sütunun yazımı.
- **Alternatif / ödün:** deneme yapılana kadar dosyanın gerçek programa yüklendiği varsayılmaz.

### 2026-12-29 — Bordro ekranı ve müşavir onayı (24. adım)
- **Ne yapıldı:** kapalı aydan kişi kişi bordro, aylık girdiler (ikramiye, yol, avans, önceki matrah), müşavirin programıyla kalem kalem karşılaştırma ve müşavir onayı. Onaydan sonra çalışan kendi bordrosunu görür.
- **Neden:** resmî bordro müşavirin programında kalır; Ekipzen onu denetler. Onay görülen sayıların özetine bağlıdır, arada değişen bordro habersiz onaylanamaz.
- **Alternatif / ödün:** hesaplanamayan kişi ve ay nedeniyle listelenir, tahmin edilmez. Müşavir farkı gördüğünü işaretleyerek yine de onaylayabilir. Ayda iki dönemi olan, 05510 dışında teşviği olan ve prim tavanını aşan kişi kapsam dışı.

### 2026-12-29 — Bordro programına giden dosyalar (23. adım)
- **Ne yapıldı:** karta cinsiyet eklendi, öğrenimde yüksekokul ile üniversite ayrıldı; personel dosyası ve kapanmış ayın puantajı Genel Excel ve ilk program çevirisiyle iner. Eskiden birleşik yazılmış öğrenim tahmin edilmez, "hangisi belirtilmemiş" diye kalır ve dosyada eksik sayılır.
- **Neden:** eksik alan programa sessizce boş gitmesin; ikinci bir program tek sınıfla eklensin. Programın adının başka yerde geçmediğini test denetler.
- **Alternatif / ödün:** Excel dosyasını yazan paket eklenmedi, iki küçük yazıcı yazıldı: `.xls` yazan güncel ve ücretsiz lisanslı paket bulunamadı. Dosya gerçek programda denenmeden birleştirilmez.

### 2026-12-28 — Ay kapanışı ve ay kilidi (22. adım)
- **Ne yapıldı:** kontrol listesi, firma yetkilisinin onayı, kilit, donmuş ay ve gerekçeli geri açma. Ay içinde çıkıp yeniden giren kişinin ücreti ve kuralı artık dönem dönem yazılır.
- **Neden:** müşavire giden sayı sonradan sessizce değişmemeli. Kilit kaydetmenin içinde durduğu için yeni yazılan bir ekran onu atlayamaz; testler bunu tutar.
- **Alternatif / ödün:** kapalı ve açık aya yayılan izni düzeltmek için ay geri açılır. Girilmemiş ücret ve kısmi sürelinin boş prim günü yalnız uyarır; engelleseydi o firmalar hiç kapatamazdı. Aylar sırayla kapanmak zorunda değil.

### 2026-12-28 — Belge açılış kaydı (21b)
- **Ne yapıldı:** özlük belgesinin açıldığı dört yolun hepsi kaydediliyor; firma yetkilisi kimin neyi ne zaman açtığını menüden ve personelin sayfasından görüyor.
- **Neden:** özlük dosyası kişisel veridir, firma onu kimin gördüğünü bilmeli. Dosya tek yerden verildiği için yeni bir yol kaydı atlayamaz; testler bunu tutar.
- **Alternatif / ödün:** kayıt yazılamazsa belge açılmaz; izsiz açılıştansa kısa bir kesinti seçildi. Art arda açılışlar birleştirilmez, tablo büyür. Müşavir kaydı görmez.

### 2026-12-28 — Kartın bordro ve bildirim alanları (21. adım)
- **Ne yapıldı:** SGK ayrılış nedeni karta ve biten döneme, sigortalılık, teşvik, engellilik derecesi ve asgari ücret istisnası aylara göre ayrı kayda eklendi; Excel'den de gelir. Yalnız oranı ya da yalnız borcu yazılan nafaka artık kaydedilmez, bırakılan istek arıza sayılmaz.
- **Neden:** ay sonu dosyaları ve bordro bunları ister. Ocakta değişen teşvik, henüz kapanmamış aralığı değiştirmesin diye durum tarihlidir.
- **Alternatif / ödün:** bordroyu etkilemeyen bildirim alanları (cinsiyet, doğum yeri, medeni hal) alınmadı; dosyanın zorunlu sütunları belli olunca eklenecek. Biten dönemin yalnız ayrılış nedeni sonradan düzeltilir. Ücret aynı ayın iki dönemi için ayrı yazılamaz; ayın kapanışıyla (22. adım) ele alınacak.

### 2026-12-28 — Çalışanın kendi girişi (20. adım)
- **Ne yapıldı:** firma yetkilisi personelini davet eder; çalışan telefondan izin ister, kalan iznini görür, belge gönderir. Firma ikisini de kendi ekranında görüp karar verir.
- **Neden:** çalışanın kapısı ayrı olduğu için unutulan bir uç ona açılmaz. Belge kabulle arşive girer; yanlış ya da okunmayan fotoğraf eksik listesini kapatmasın.
- **Alternatif / ödün:** iki adımlı giriş çalışana isteğe bağlı (yetkili ve müşavire zorunlu). Ücret yazan belgeler, icra ve tutanaklar çalışana kapalı. Firma her belgeye bir kez bakmak zorunda.

### 2026-12-28 — Firma ve kişi oranlarıyla puantaj hesabı (19. adım)
- **Ne yapıldı:** altı hesap kalemi firma ve kişi için tarihli yazılır, tarihli ücret eklendi, puantaj ek kazancı oranı ve kaynağıyla gösterir. Oranlar bordro çekirdeğinden bu tek listeye taşındı.
- **Neden:** firmalar aynı işe farklı oran ödüyor; bordro da puantaj da aynı kuralı okumazsa iki farklı sonuç çıkardı.
- **Alternatif / ödün:** değer ancak ay başından değişir, ay ortası zam yazılamaz. Kanunun altındaki oran, müşavir istese de girilemez.

### 2026-12-28 — Ekipzen tek bir müşavir programına bağlı değil
- **Karar:** tablolar, kod ve ekranlar kanundaki adları kullanır; Luca yalnız ilk örnektir. Çeviri, dosyayı üreten adımda program başına yazılır.
- **Neden:** başka program ya da yöntem kullanan müşavir de Ekipzen'i kullanabilmeli.

### 2026-12-28 — İstisnayla puantaj (17. adım)
- **Ne yapıldı:** firma ve kişi ayı; eksik gün nedeniyle, düzen dışı çalışma ve yemek günü yazılır, gerisi düzen, tatil ve izinden hesaplanır.
- **Neden:** küçük firma her gün yoklama girmez. Ay saklanmadığı için iptal edilen izin ya da düzelen işe giriş tarihi ayı kendiliğinden düzeltir.
- **Alternatif / ödün:** kapanan ayın sayıları ancak kapanış adımında dondurulacak. Saatlik eksik çalışma yazılmaz, kısmi süreli çalışanın prim günü hesaplanmaz.

### 2026-12-28 — İzin hesabı (16. adım)
- **Ne yapıldı:** çalışma düzeni, resmî tatil, izin talebi, karar ve bakiye. Kazanılan izin yazılmaz, okunurken hesaplanır; yalnız açılış, düzeltme, kullanım ve iade yazılır.
- **Neden:** işe giriş ya da doğum tarihi düzeltilince bakiye kendiliğinden düzelir, her yıl dönümünde çalışacak zamanlayıcı gerekmez (barındırma boşta uygulamayı durduruyor).
- **Alternatif / ödün:** kanun süreleri engellemez, uyarır. Bakiye yetmezse onay ancak "avans izin" diye ayrıca kabul edilince geçer. Yılı kaydıran ücretsiz izin hesaba katılmaz, elle düzeltilir.

### 2026-12-28 — Bordro hesabının çekirdeği (18. adım)
- **Ne yapıldı:** arşivdeki hesap yeniden yazıldı; netten brüte hesap ve icra kesintisi eklendi. 319 sayılı tebliğin ay ay tabloları ve başka bir programda (Luca) hazırlanmış bir bordro kalem kalem tutuyor. Arşivin dört yanlışı düzeldi: istisna matrahının başlangıcı, damganın yuvarlanması, yemekte damga, yemeğin değişen prim sınırı.
- **Neden:** kapanan puantaj gelince tablo ve ekran bunun üstüne kurulacak; hesap önce tek başına sınanabilsin diye veritabanı ve uç yok.
- **Alternatif / ödün:** emekli, teşvikli gibi durumlar ve tavanı aşan ikramiye reddedilir; bağımsız incelemeden sonra oranı ya da borcu eksik nafaka, brüt ücrette sınırı aşan yemek kartı ve yılbaşında sıfırlanmamış matrah da. 2027, vergi tarifesi yayımlanana kadar kapalı. Hesabı bir mali müşavir henüz onaylamadı.

### 2026-12-28 — "Bitmiş Ekipzen" altı paket, bordro da içinde
- **Karar:** pilotun altı maddesinin üstüne izin ve puantaj, çalışan girişi, ay sonu kapanışı, kontrol modunda bordro, müşavir paneli ve yeni tasarım gelir. Ürün müşavire bunlar bitince gösterilir.
- **Neden:** müşavirin programına elle girişi bitiren kısım bunlardır; tamamı kullanılırsa düzeltme listesi gerçek kullanımdan çıkar.
- **Alternatif / ödün:** erken gösterim alınmadı, geri bildirim daha geç gelecek. Bordro kontrol modunda kalır, resmî hesap müşavirin programındadır.

### 2026-12-25 — Çalışma dönemleri (15. adım)
- **Ne yapıldı:** ayrılan personel kartından yeniden işe alınır, biten dönem tarihleri ve iş bilgileriyle kartta kalır. Düzeltme formu biten dönemi sormadan silemez.
- **Neden:** yeniden işe giren kişinin eski dönemi üstüne yazılıp kayboluyordu. Yalnız bitenler ayrı tabloda: var olan kartlar taşınmadı, liste, belge ve icra kodu değişmedi.
- **Alternatif / ödün:** saklanan dönem düzeltilemez, yanlışlıkla yapılan yeniden işe alma geri alınamaz. İletişim bilgisi, TC ve IBAN kişiye aittir, dönemle birlikte saklanmaz.

### 2026-12-25 — Süresi dolan belge bildirimi (14. adım)
- **Ne yapıldı:** süresi yaklaşan ve geçen belgeler bütün firmalar için tek ekranda. Operatörün tek isteği, firmaya açık erişimi olan herkese tek ileti gönderir; istek yinelenince yalnız eksik kalanlar gider.
- **Neden:** uygulama boşta kalınca durduğu için içerideki zamanlayıcıya güvenilmez. Kayıt platformda, çünkü bir ileti birden çok firmayı toplar.
- **Alternatif / ödün:** e-posta şifresiz olduğu için firma, personel ve belge adı taşımaz. Uygulama tam gönderirken kapanırsa o ileti bir kez daha gidebilir.

### 2026-12-25 — Eksik belge listesi (13. adım)
- **Ne yapıldı:** girilebilen bütün firmaların eksik ve süresi dolmuş zorunlu belgeleri tek listede; firma, durum, belge ve çalışan/ayrılan süzgeçleri var. Satırdan personelin dosyasına gidilir. Firma yetkilisi aynı listeyi yalnız kendi firması için görür.
- **Neden:** eksik elle kaydedilmez, zorunlu türlerle arşivin farkından çıkar; belge yüklenince ya da geri çekilince liste kendiliğinden doğru kalır.
- **Alternatif / ödün:** kişiye göre "bu belge aranmasın" denemez. Liste bütünüyle okunur, süzme ve sayfalama ekrandadır.

### 2026-12-25 — İcra kaydı (12. adım)
- **Ne yapıldı:** personel sayfasına icra dosyaları eklendi: daire, dosya no, tebliğ tarihi, tür, borç, oran ya da aylık tutar, sıra, durum ve arşivdeki yazı. Bordro ileride bu alanları okuyacak.
- **Neden:** oran ve sıra kuralı alacağın türüne göre değişiyor; belirleyici olan gelen yazı olduğu için sistem oran önermez ve denetlemez.
- **Alternatif / ödün:** yanlış yazılan oranı sistem yakalamaz. Kalan borç tutulmaz, kesinti hesabıyla birlikte gelecek.

### 2026-12-25 — Özlük arşivi (11. adım)
- **Ne yapıldı:** personele kategorili belge yükleme, son tarih, açma, indirme, düzeltme ve geri çekme. 40 tür 8 kategoride; hangisinin zorunlu ve süreli olduğu tek listede.
- **Neden:** müşavirin listesi gösterimden sonra gelecek, bu yüzden tür eklemek bir satır. Yalnız sağlık dosyaları değil hepsi şifreli: tek yol hem daha basit hem yanlış türle yüklenen raporu da korur.
- **Alternatif / ödün:** dosya adıyla arama yok. Türler firmaya göre değişmez. Belge klasörü, anahtarlar ve veritabanı birlikte yedeklenmeli.

### 2026-12-25 — Excel aktarımı (10. adım)
- **Ne yapıldı:** müşavirin kendi dosyası yüklenir, sütunlar eşlenir, sağlam satırlar tek seferde kaydedilir. Kurallar kartın kuralları. Excel'in bozduğu IBAN ve belirsiz tarih tahmin edilmez, hata olur.
- **Neden:** her ofisin dosyası farklı, sabit şablon istemek işi müşavire geri verirdi. Arşivdeki okuyucu yerine formül hesaplamayan ve `.xls` de okuyan ExcelDataReader (MIT) alındı.
- **Alternatif / ödün:** kayıtlı kişi dosyadan güncellenmez, kartından düzeltilir. Dosya her adımda yeniden gönderilir.

### 2026-12-25 — Personel kartı (9. adım)
- **Ne yapıldı:** ilk firma tablosu: personel ekleme, düzeltme, sayfalı liste, ad ve TC ile arama. Alanlar işe giriş bildirgesi ve özlük dosyasının temel bilgileri; bordro ve sağlık alanı yok. TC ve IBAN şifreli.
- **Neden:** müşavirin istekleri gösterimden sonra gelecek, bu yüzden genel yapı; zorunlu alan azaltıldı ki eksik bilgili personel de kaydedilsin.
- **Alternatif / ödün:** TC'nin parçasıyla arama yok. Aynı TC firmada tek kart; yeniden işe giren kişinin eski dönemi ayrı tutulmaz.

### 2026-12-24 — Kurulu firmaların tablolarını taşıma (8. adım)
- **Ne yapıldı:** operatörün tek isteği bütün kurulu firmaları yeni tablo sürümüne taşır ve her firmanın sonucunu döner. Birinin hatası ötekileri durdurmaz, istek yinelenince kalan sürer. Süzgeç testi artık modeldeki her tabloya bakar.
- **Neden:** taşıma açılışta kendiliğinden yapılsaydı yedek almaya fırsat kalmaz, hata da yalnız günlükte görünürdü.
- **Alternatif / ödün:** yayımdan isteğe kadar firmalar kapalı kalır. Yedeği uygulama değil operatör panelden alır.

### 2026-12-24 — İlk ekranlar (7. adım)
- **Ne yapıldı:** giriş, davet, parola yenileme, iki adımlı kurulum, Firmalarım ve firma çerçevesi yazıldı. Ekranlar API ile aynı adresten açılır, yayın paketi tek komutla çıkar.
- **Neden:** firma yalnız adreste durduğu için iki sekmede iki firma karışmaz. Oturum IndexedDB'de, çünkü localStorage'da sekmeler birbirinin yenilediği oturumu geç görüyordu (ölçüldü).
- **Alternatif / ödün:** arşivin renkleri ve parçaları kullanıldı, yeni tasarım pilottan sonra. Parola değiştirme ekranı yok.

### 2026-12-24 — Firmalar arası okuma (6. adım)
- **Ne yapıldı:** kişinin girebildiği firmaları dolaşan tek okuma yolu ve onu kullanan firma listesi yazıldı. Her firmaya sırayla ve yine kapıdan girilir; kapalı firma listeyi düşürmez, "okunamadı" görünür.
- **Neden:** firma ayrı veritabanında durduğu için tek sorgu yetmez. Kapı yeniden kullanıldığı için yetki kuralı ikinci kez yazılmadı.
- **Alternatif / ödün:** firma başına birkaç küçük sorgu ve en çok 5 saniye bekleme. Özet tablo ve paralel okuma yok, pilottaki firma sayısında gerekmiyor.

### 2026-12-24 — İki adımlı giriş ve unutulan parola (5. adım)
- **Ne yapıldı:** girişte paroladan sonra doğrulama uygulamasının kodu istenir. Parola e-postayla sıfırlanır, kayıp telefonu operatör sıfırlar. Erişim token'ına oturum numarası eklendi; kapanan oturum firma verisine hemen kapanır.
- **Neden:** KVKK, sağlık verisine uzaktan erişimde iki kademeli doğrulama istiyor. Şart girişte değil kapıda arandığı için yeni yazılan bir uç onu unutamaz.
- **Alternatif / ödün:** yedek kod yok, telefonunu kaybeden operatöre başvurur. İstek başına bir iki küçük sorgu daha var. SMS kodu alınmadı: ayrı sağlayıcı ister.

### 2026-12-24 — Erişim kapısı (4. adım)
- **Ne yapıldı:** adresteki firmaya giriş tek kapıdan geçer; kapı her istekte açık erişim kaydı arar ve rolü yükler. Erişim açma, kapama ve davet yenileme operatör isteğiyle yapılır.
- **Neden:** kontrol uçlara dağılsaydı yeni yazılan birinde unutulabilirdi. Firma numarası taşımayan her uç ve kapı dışında firma seçen her kod testte görünür.
- **Alternatif / ödün:** önbellek yok, istek başına birkaç küçük sorgu; karşılığında kapatılan erişim hemen geçersiz. Ürün tablosu gelmediği için veri ayrımı testte eklenen bir uçla deneniyor.

### 2026-12-24 — Firma veritabanı ve kurulum (3. adım)
- **Ne yapıldı:** firma, panelden açılmış boş veritabanına tek istekle kurulur; dolu, olmayan ya da başka firmanın veritabanı reddedilir. Veritabanına sahibinin damgası yazılır, firma her açılışta damgayla doğrulanır.
- **Neden:** firma numarası yetmez, platform veritabanı yeniden kurulursa numaralar tekrarlar. Damga tablolardan önce yazıldığı için yarım kurulumun kime ait olduğu bellidir.
- **Alternatif / ödün:** firma veritabanında henüz ürün tablosu yok, ilki personelle gelir. Kurulum ayrı operatör anahtarıyla ve hazır istek dosyasıyla yapılır, ekranı yok.

### 2026-12-24 — Kimlik ve oturum (2. adım)
- **Ne yapıldı:** davet, parola, giriş, yenileme, çıkış ve kilitlenme yazıldı. Davet bağlantısı 7 gün geçerli; parola en az 12 karakter, büyük ve küçük harf, rakam. Beş hatalı deneme hesabı 5 dakika kilitler.
- **Neden:** hesap yalnız davetle açılır; anahtarlar kalıcı klasörde durduğu için uygulama yeniden başlayınca gönderilmiş davetler çalışır.
- **Alternatif / ödün:** yenileme kayıtlarına oturum numarası eklendi, böylece çalınan token bütün cihazları değil yalnız o oturumu kapatır. Unutulan parolayı sıfırlama ekranı yok, sonraya kaldı.

### 2026-12-24 — Platform veritabanının biçimi (1. adım)
- **Ne yapıldı:** kullanıcı, firma, erişim ve oturum tabloları yazıldı. Onaysız müşavir erişimini hem kod hem veritabanı reddeder; kapatılan erişim silinmez.
- **Neden:** kural kodda unutulsa bile veritabanında kalır; erişim geçmişi ve onay kanıt olur.
- **Alternatif / ödün:** arşivdeki firma kısa adı (slug) alınmadı, çünkü adreste firma numarası var. Silme durumları firma silmeyle gelir.

### 2026-12-24 — Teknik plan onaylandı, 1. adım başladı
- **Ne yapıldı:** herkesin tek hesabı ve firma başına erişim kaydı olan yedi adımlı plan kabul edildi; kod standartları da planla birlikte geçerli.
- **Neden:** müşavir tek girişle yalnız yetkili olduğu firmalara ulaşır; yetki sona kalsa öteki ekranlar yeniden yazılırdı.
- **Alternatif / ödün:** arşivin giriş kodu olduğu gibi alınamaz, uyarlanır.

### 2026-12-24 — Müşavir erişiminde firma onayı zorunlu
- **Ne yapıldı:** erişimi biz açarız, ama firmanın yazılı onayı, onay veren kişi ve tarih olmadan açılmaz.
- **Neden:** firma sonradan itiraz ederse elde kayıt olur.
- **Alternatif / ödün:** firma başına bir form.

### 2026-12-24 — Pilotta 24 Aralık listesi geçerli
- **Ne yapıldı:** 15 Aralık planı ("ay sonu kapanışı") yerine 24 Aralık'ın altı maddesi pilotun tanımı oldu. İzin, puantaj ve Luca dosyası pilottan sonraya kaldı.
- **Neden:** liste daha küçük.
- **Alternatif / ödün:** müşavirin Luca'ya elle giriş süresi pilotta kısalmaz.

### 2026-12-24 — Pilot listesi kilitlendi
- **Ne yapıldı:** pilot altı maddeyle sabitlendi: kayıt ve toplu aktarım, özlük arşivi, eksik belge listesi, yetki, süre bildirimi, icra kaydı.
- **Neden:** küçük ilk adım; müşavirin bu haliyle kullanacağı öngörülüyor.
- **Alternatif / ödün:** icranın bordroya otomatik akması bordro modülüne kaldı; alanlar şimdiden ayrı tutuluyor.

### 2026-12-24 — Küçük başlangıç, 10 veritabanı sınırı yeterli
- **Ne yapıldı:** başlangıçta 10 veritabanı sınırını aşmaya çalışmıyoruz; VPS'e hemen geçme önerisi bırakıldı.
- **Neden:** ilk adımları küçük tutmak daha tutarlı ve verimli.

### 2026-12-24 — Mevzuat takibi bizim sorumluluğumuz
- **Ne yapıldı:** mevzuat değişikliklerini müşteriye ya da müşavire bırakmadan Ekipzen'in çözmesine karar verildi. Yöntem henüz öneri (bölüm 4).
- **Neden:** değişiklik bordro hesabını doğrudan etkiliyor.

### 2026-12-24 — Barındırma serbest, pilotun ilk dört maddesi uygun
- **Ne yapıldı:** Turhost zorunluluk olmaktan çıktı. Pilotun ilk dört maddesi kabul edildi; süre bildirimi ve icra kaydı istendi.
- **Neden:** Turhost yalnız geçmiş deneyim nedeniyle seçilmişti; müşavirin bu haliyle kullanacağı öngörülüyor.

### 2026-12-24 — Pixmod'un ilk modülü
- **Ne yapıldı:** Ekipzen "ana ürün" değil, Pixmod'un ilk modülü ve giriş kapısı olarak konumlandı. TenantId Pixmod ortak çekirdeğine taşınacak.
- **Neden:** diğer modüllerle aynı çekirdeği paylaşarak birlikte çalışabilmesi.

### 2026-12 — Kapsam daraltma
- **Ne yapıldı:** Ekipzen, büyük rakiplerle yarışan geniş bir üründen, doğrudan bir sorunu çözen küçük bir ürüne daraltıldı.
- **Neden:** geniş kapsam geliştirme maliyetini ve süresini kaldırılamayacak kadar artırıyordu.
- **Asıl hedef:** hızlı ticarileşme, önce mentor müşavirin ofisinde pilot.

### 2026-12 — Bordro ikincil modül
- **Ne yapıldı:** bordro motoru merkezden çıkarılıp ikincil modül yapıldı.
- **Neden:** özlük arşivi asıl acıyı çözüyor; bordro müşavirde zaten Luca ile yapılıyor.
- **Alternatif / ödün:** müşavirin önerisiyle tamamen atılmadı, kontrollü geçişle eklenecek.

### 2026-12 — Teknoloji ve barındırma
- **Ne yapıldı:** .NET 10, Turhost Windows hosting, firma başına ayrı veritabanı seçildi.
- **Neden:** mevcut bilgi birikimi, düşük başlangıç maliyeti, veri ayrımı.
- **Alternatif / ödün:** 10 veritabanı sınırı; ileride VPS'e geçiş.

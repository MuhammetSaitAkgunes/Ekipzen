# Bordro hesabı: kapsamı, kuralları ve kaynakları

**Durum (28 Aralık 2026):** resmî örneklerle ve başka bir programda (Luca) hazırlanmış bir bordroyla sınandı, ancak **bir mali müşavir henüz onaylamadı**.
Arşivdeki uzman kabul formu da (`docs/bordro-mevzuat-dogrulama-talebi.md`, 7 Eylül 2026) imzalanmamıştı. Sonuç yalnız
karşılaştırma içindir; resmî bordro mali müşavirin programındadır. Hesap yalnız mevzuata dayanır, hiçbir bordro programına bağlı değildir.

Kod: `backend/src/Ekipzen.Domain/Payroll`; ayın bordrosu `Payslips` klasöründedir. Testler: `backend/tests/Ekipzen.Tests.Unit/Bordro`.

## Neyi hesaplar

Yurt içinde, özel sektörde, 5510 sayılı Kanunun 4/a bendine tabi, teşviksiz çalışan. Ücret brüt ya da net kararlaştırılmış
olabilir. Kalemler: ücret, fazla çalışma, fazla süreli çalışma, hafta tatili ve resmî tatil çalışması, ikramiye, nakit yol, yemek, bütünüyle vergi ve prime tabi öteki ödeme.

Şunları **hesaplamaz, nedenini söyleyerek reddeder:**

- emekli, çırak ve stajyer, kamu, ev hizmeti, gemi adamı, yurt dışı ve dar mükellef, Ar-Ge ve benzeri teşvikli çalışan
- sendika aidatı ya da şahıs sigortası gibi matrah indirimi olan çalışan
- prim tavanını aşan ek ödeme (aşan kısım sonraki iki ayın primine eklenir) ve bu devri taşıyan sonraki aylar
- prim günü olmayan ayda ödeme, asgari ücretin altındaki ücret
- brüt ücretle birlikte istisna sınırını aşan yemek kartı (aşan kısım net ödenmiş ücrettir), ödenme biçimi seçilmemiş yemek yardımı
- oran ile borçtan yalnız biri yazılmış nafaka: oranın ya da borcun süren mi birikmiş mi nafakaya ait olduğu anlaşılmaz
- önceki aylardan gelen asgari ücret matrahı, yılın önceki aylarının toplamını aşan bordro (yılbaşında sıfırlanmamış değer)
- kanuni tutarları kesinleşmemiş ay; nisan 2026'da yemek yardımı olan bordro (primden istisna tutar 17 Nisan'da değişti)

Yemek günü çalışılan günden çoksa ya da çalışılan gün verilmemişse bordro hesaplanır, ama uyarı taşır: istisna yalnız
çalışılan güne tanınır. Müşavirin programındaki bordroyla karşılaştırmada kalem başına 5 kuruşa kadar fark görülmez
(`ExternalStatementTolerance`); bu pay Ekipzen'in kendi hesabına ve resmî örneklere uygulanmaz.

## Firma ve kişiye göre değişen oranlar

Altı kalem firma ya da kişi için değiştirilebilir (`WorkPay/PayItemCatalog`). Değer yazılmamışsa kanundaki geçerlidir.
Bordro ile puantajdaki "Ek kazançlar" bölümü aynı değeri ve aynı formülü (`PayRates.AmountOf`) kullanır.

| Kalem | Yasal değer | Sınır | Dayanak (okundu: 28 Aralık 2026) |
|---|---|---|---|
| Fazla çalışma, saat ücretinin katı | 1,5 | en az | 4857 md. 41; Fazla Çalışma Yönetmeliği md. 4 |
| Fazla süreli çalışma, saat ücretinin katı | 1,25 | en az | 4857 md. 41; Fazla Çalışma Yönetmeliği md. 4 |
| Hafta tatilinde çalışma, aylık ücrete eklenen günlük ücret | 1,5 | en az | 4857 md. 46; Yargıtay 9. HD, E. 2016/7708 K. 2019/18054 |
| Resmî tatilde çalışma, aylık ücrete eklenen günlük ücret | 1 | en az | 4857 md. 47 |
| Aylık çalışma saati (saat ücretinin böleni) | 225 | en çok | 4857 md. 63; Yargıtay 9. HD, E. 2025/7762 K. 2025/9251 |
| Günlük yemek tutarı, KDV hariç | yok | yok | Sözleşme |

- Saat ücreti aylık ücretin aylık saate, günlük ücret aylık ücretin 30'a bölünmesiyle bulunur.
- Tatilde çalışılan gün, süresi kısa da olsa tam gün sayılır; arifede yarım gün sayılır.
- Hafta tatilindeki 1,5 ile 225 saati kanun maddesi değil Yargıtay kararları söyler; ekran ve ret iletisi ikisini de yazar.
- Kısmi süreli çalışanın saat ücreti, düzenine uyan bir aylık saat yazılmadan hesaplanmaz.
- Aylık saat düzenin karşılığından büyükse ya da beşte dördünden azsa hesaplanır, uyarı çıkar. 30'dan küçük saat yazılamaz.
- **Müşavire sorulacak:** hafta tatilindeki 1,5'in uygulaması, 45 saatten kısa haftada 225, arifenin yarım günü, fazla
  çalışmanın ücrete dahil olduğu sözleşmeler. O sözleşmelerde oran düşürülmez, ücrete dahil saat puantaja yazılmaz.
- Yer altı işlerinde kanundaki sınırlar daha yüksektir; Ekipzen bunu bilmez, firma kendi değerini yazar.

## Kişinin sigorta ve vergi durumu

Sigorta durumu, teşvikin kanun numarası, engellilik derecesi ve asgari ücret istisnasının bu işyerinde uygulanıp
uygulanmadığı personelin sayfasında ay başından geçerli yazılır (`WorkPay/EmployeePayrollStatus`). Ay içinde çıkıp
yeniden giren kişinin yeni dönemi giriş gününden başlar; o ayın iki dönemi ayrı ayrı okunur. Hepsi isteğe bağlıdır;
yazılmamış alan varsayılmaz: biri eksikse bordro hesaplanmaz, hangisi olduğu söylenir.

| Liste | Kaynak (okundu: 28 Aralık 2026) |
|---|---|
| Teşvik kanun numaraları | SGK, Sigorta Primi Teşvikleri 2026. `00000` listede yoktur, Ekipzen'in "teşvik yok" işaretidir |
| Ayrılış nedenleri | SGK Sigortalı Tescil, işten ayrılış nedenleri listesi; 29, 35, 36 ve 41 artık listede yok, eski ayrılışlar için duruyor |

- Kişinin yıl içinde başka yerde birikmiş vergi matrahı burada değildir; ayın bordro girdisidir.
- 5510 indiriminin oranı kişiye değil işyerinin iş koluna bağlıdır; iki ve beş puanda numara aynıdır (SGK Genelgesi 2026/1). Bu yüzden oran firmanın bordro ayarıdır, kişide yalnız numara durur. Başka bir teşvik numarası hesaplanmaz.
- **Müşavire sorulacak:** SGK belge türünün bu dört durumdan ayrı yazılmasını gerektiren çalışan var mı?

## Ayın bordrosu nereden okur

| Bilgi | Kaynağı | Yoksa |
|---|---|---|
| Ücret, prim günü, çalışılan gün, ek kazançlar, oranlar, sigorta durumu, teşvik, engellilik, istisna | Kapanışta donan kayıt | Kişi nedeniyle hesaplanmaz |
| İcra dosyaları | Bugünkü kayıt; kullanılan hali bordroyla donar | Kesinti yok |
| Yemek yardımının ödenme biçimi, işveren indirimi | Firmanın aya göre geçerli bordro ayarı | Gerektiren kişi hesaplanmaz |
| İkramiye, yol, öteki ödeme, avans ve öteki kesintiler | Kişinin o aya yazılan girdisi | Sıfır |
| Yıl içinde birikmiş iki matrah | Çalışılan önceki ayın onaylı bordrosu; o yoksa elle yazılan ya da müşavirin dökümünden dolan | Ocakta ve o ay işe girende sıfırdan başlar, ötekinde hangi ayın eksik olduğu söylenir |
| İcra borcuna önce sayılan kesinti | En son yazılan toplam ve ondan sonraki onaylı bordrolar | Hangi ayın eksik olduğu söylenir |

- Bir ayda iki çalışma dönemi olan kişi hesaplanmaz: iki dönemin vergisi ve istisnası birlikte bulunur.
- Tavanı aşan ek ödemesi olan ayla birlikte sonraki iki ay da hesaplanmaz. Önceki iki aydan birine ek ödeme yazılmış ama o
  ayın onaylı bir hesabı yoksa devir bilinemez, uyarı çıkar. Ödeme Ekipzen'e hiç yazılmamışsa uyarı da çıkmaz; müşavirin
  programıyla karşılaştırmada fark olarak görünür.
- Bordronun vergi matrahı önceki ayların bugünkü haline uymuyorsa kişisiyle uyarı çıkar, onaylı ayda da taslakta da: matrahın
  alındığı bordro düşmüş, elle yazılan matrahın ayı başka bir toplamla onaylanmış ya da önceki ayın kendi matrahı eskimiş
  olabilir. Onaylı ayda icraya önce kesilen toplam da böyle denetlenir. Onay kendiliğinden düşmez; taslak ancak görüldüğü
  işaretlenerek onaylanır.
- Bugün kapalı bir icra dosyası o ay açık olsa da hesaba girmez, uyarı çıkar: dosyanın durumu aya göre tutulmaz.

## Önceki matrahın dökümden dolması

Müşavirin programının dökümünde yıl içi vergi matrahı ile bu ayınki yazıyorsa farkı, önceki ayların vergi matrahıdır. İstisnanın
matrahı dökümde yoktur. Ekipzen onu, kişinin yıl içinde burada çalıştığı her ay için o ayın asgari ücret matrahını toplayarak bulur;
ay ortasında girenin ilk ayı da bütün sayılır (GVGT 319, m. 6/2, Örnek 7 ve 9). İki matrah ancak birlikte yazılır.

Bulunan tutar dökümle sınanır: iki matrahtan çıkan vergi, dökümde kesilen gelir vergisini 5 kuruş içinde vermelidir. Vermiyorsa ya da
aşağıdakilerden biri varsa hiçbiri yazılmaz, nedeni söylenir ve kişi yazar:

- istisna bu ay ya da yılın önceki bir ayında bu işyerinde uygulanmıyor ya da seçilmemiş
- kişi yıl içinde ayrılıp yeniden girmiş
- burada önceki ayı olmayanın dökümünde önceki aylardan matrah var (başka işyeri ya da yılbaşında sıfırlanmamış toplam)
- matrah, çalışılan aylardan biri bütünüyle ücretsiz geçmiş kadar düşük
- kişinin dökümde birden çok satırı var, biri okunamamış olsa da: yıl içi toplam hepsini sayıyor olabilir

Sınama her yanlışı yakalayamaz: ay sayısı bir eksik ya da fazla olsa da istisna aynı vergi dilimine düşüyorsa o ayın vergisi değişmez.
Fark, dilimin değiştiği ayda karşılaştırmada görünür; ekran bu yüzden sayılan ayları yazar ve denetlenmesini
ister. Engellilik indirimi olan asgari ücretlinin matrahı düşük olduğu için kişiye sorulur.

Başka ayın dökümü matrahı sessizce yanlış doldurur, çünkü ücreti değişmeyen kişide bütün kalemler yine tutar. Bu yüzden dosyada yazan ay
ekrandakiyle aynı olmalıdır; Ekipzen'in şablonu ayını sayfa adında taşır. Ayı okunamayan dosya yazılır, ama ekran uyarır.

Bazı programlar işverenin sigorta ve işsizlik payını tek sütunda verir; o tutar Ekipzen'in iki payının toplamıyla karşılaştırılır.

## Kurallar ve dayanağı

| Kural | Dayanak |
|---|---|
| Asgari ücretin vergisi, asgari ücretin kendi yıl içi matrahından bulunur ve hesaplanan vergiyi aşamaz | Gelir Vergisi Genel Tebliği (GVGT) 319, m. 4 ve 5 |
| O matrah, istisnanın bu işverende uygulandığı ilk aydan birikir, ocaktan değil | GVGT 319, Örnek 7 ve 15 |
| Eksik günde istisna oranlanmaz | GVGT 319, m. 6/2 |
| Birden çok işverende istisnayı yalnız en yüksek ücreti ödeyen uygular | GVGT 319, m. 7 |
| Damga vergisi, asgari ücreti aşan tutarın oranla çarpımıdır; tek seferde yuvarlanır | GVGT 319, örnek tablolar |
| Gelir vergisinden istisna yemek, damga vergisinden de istisnadır | 488 sayılı Kanun (2) sayılı tablo IV/34; GVGT 319, Örnek 6; İstanbul Defterdarlığı özelgesi 12.8.2024, 1082044 |
| İstisnanın günlük sınırı nakitte de kartta da aynıdır; kartta sınıra KDV dahil değildir, tutar KDV hariç yazılır | GVGT 322; GVGT 186, bölüm 3. SGK'nın kartta KDV'ye bakışı için kaynak bulunamadı |
| Sınırı aşan yemek nakitte brüt ücrete eklenir, kartta net ödenmiş ücrettir ve brütü bulunur | GVGT 322, Örnek 2; GVGT 186, bölüm 3 |
| Asgari ücretin vergisi o ayınkini aşamaz; bu yüzden önceki aylardan gelen matrah da denetlenir | GVGT 319, m. 4/3 |
| İşveren payı ile Hazine'nin karşıladığı indirim ayrı ayrı yuvarlanır | Uygulamadaki bordro; ÇSGB maliyet tablolarıyla da uyumlu |
| Süren nafaka önce ve bütün; kalan nette icralar sırayla, öndeki bitmeden sonrakine geçilmez | İcra ve İflas Kanunu m. 83; Yargıtay 12. HD (ikincil kaynaktan okundu) |
| Birikmiş nafaka, süren nafakadan kalan netin payından ve sırası gelince kesilir; borç ve oran birlikte yazılır | Yargıtay 12. HD 2010/20139 E., 2011/681 K. (ikincil kaynaktan okundu) |
| İcranın oranı ve tutarı yazıdan gelir; kod oran önermez, sınırlamaz | Ekipzen kararı |
| Yarım kuruş yukarı yuvarlanır | GVGT 319, örnek tablolar |

## Yeni tutar eklemek

1. Resmî metni okuyun. Basındaki beklenti yazılmaz.
2. `StatutoryCalendar.Official.cs` içinde değiştiği aydan başlayan yeni bir dönem açın; eski dönemin yalnız `LastMonth` alanı kısalır.
3. Kaynağı ekleyin, `Awaiting` listesinden gelen metni çıkarın. Liste boşalınca karşılaştırdığınız günü `VerifiedOn` alanına yazın.
4. `KanuniTutarTests` içine o yılın resmî net asgari ücretini ve işveren maliyetini ekleyin.

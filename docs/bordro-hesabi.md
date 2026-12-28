# Bordro hesabı: kapsamı, kuralları ve kaynakları

**Durum (28 Aralık 2026):** resmî örneklerle ve başka bir programda (Luca) hazırlanmış bir bordroyla sınandı, ancak **bir mali müşavir henüz onaylamadı**.
Arşivdeki uzman kabul formu da (`docs/bordro-mevzuat-dogrulama-talebi.md`, 7 Eylül 2026) imzalanmamıştı. Sonuç yalnız
karşılaştırma içindir; resmî bordro mali müşavirin programındadır. Hesap yalnız mevzuata dayanır, hiçbir bordro programına bağlı değildir.

Kod: `backend/src/Ekipzen.Domain/Payroll`. Testler: `backend/tests/Ekipzen.Tests.Unit/Bordro`.

## Neyi hesaplar

Yurt içinde, özel sektörde, 5510 sayılı Kanunun 4/a bendine tabi, teşviksiz çalışan. Ücret brüt ya da net kararlaştırılmış
olabilir. Kalemler: ücret, yüzde elli zamlı fazla çalışma, ikramiye, nakit yol, yemek, bütünüyle vergi ve prime tabi öteki ödeme.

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

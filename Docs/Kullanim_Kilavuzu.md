# Nezihotel TGA Raporlayici - Kullanim Kilavuzu

Bu kilavuz, Akcam Asistan Onburo 2020 Excel ciktinizi TGA Turizm Merkezi Veri
Tabani portaline girilecek aylik veriye donusturmek icin hazirlanmistir.

## 1. Akcam'dan Excel Disa Aktarma

1. Akcam Asistan Onburo 2020 uygulamasini acin.
2. Raporlamak istediginiz ay icin konaklama/misafir listesini olusturun.
3. Listeyi Excel olarak disa aktarin.
4. Dosyayi `.xlsx` olarak kaydedin. Akcam yalnizca eski `.xls` veriyorsa,
   dosyayi Excel veya LibreOffice ile acip `Farkli Kaydet > .xlsx` secerek
   yeni surume cevirin. Uygulama `.xls` dosyalarini dogrudan okuyamaz.
5. Excel'de su sutunlarin bulundugundan emin olun: uyruk/ulke, giris tarihi,
   cikis tarihi, oda no ve (varsa) kisi sayisi ile rezervasyon durumu.

## 2. Uygulamayi Calistirma

1. `Nezihotel.TgaReporter.exe` dosyasini cift tiklayin. Kurulum gerekmez;
   .NET veya Microsoft Office yuklu olmasi gerekmez.
2. Ilk acilista Windows SmartScreen "Windows bilgisayarinizi korudu" uyarisi
   gosterebilir. `Daha fazla bilgi > Yine de calistir` secerek devam edin.
3. Uygulama acildiginda soldaki adim listesini sirasiyla takip edin.

## 3. Adim Adim Rapor Hazirlama

1. **Donem (Yil/Ay):** Raporlayacaginiz yil ve ayi secin.
2. **Excel:** `Dosya Sec` ile Akcam `.xlsx` dosyasini secin, sonra `Ice Aktar`
   tiklayin. Okunan/kabul edilen/atlanan satir ozeti ve uyarilar gosterilir.
3. **Gelir ve Acik Gun:**
   - `Toplam Net Oda Geliri (TRY)`: ilgili ayin oda gelirini girin.
     **Net tutar** olmalidir: KDV, vergiler, kahvalti ve oda disi gelirler
     (yiyecek-icecek, ekstra hizmetler) **haric**.
   - `Acik Gun Sayisi`: tesisin o ay fiilen kac gun acik oldugu (orn. 30, 31).
4. **Kur (TCMB EUR/TRY):** `TCMB Kuru Al` tiklayin. Uygulama ayin son is
   gunune ait EUR Doviz Satis kurunu ceker. Internet yoksa veya kur
   bulunamazsa kuru elle girip `Elle Kur Uygula` tiklayabilirsiniz.
5. **Raporu Hazirla:** Tum bilgiler girildikten sonra `Raporu Hazirla`
   tiklayin. Milliyet bazli onizleme tablosu ve ozet olusur.
6. **Excel Ciktisi:** `Excel Ciktisi` tiklayip kaydetme konumunu secin.
   TGA'ya uygun calisma kitabi olusturulur.

## 4. Olusan Excel Dosyasini TGA Portalinda Kullanma

Olusan dosyada uc sayfa bulunur:

- **Ozet:** Yil, ay, acik gun sayisi, TCMB kuru ve tarihi, toplam net oda
  geliri, toplam oda-gece ve aylik ortalama oda fiyati (EUR).
- **TGA Matrisi:** Her milliyet icin bir satir; her satirda Hafta Ici / Hafta
  Sonu kirilimiyla Giris, Geceleme ve Oda-Gece degerleri ile ortalama oda
  fiyati. En altta `TOPLAM` satiri vardir.
- **Uyarilar:** Yalnizca dogrulama uyarisi/hatasi varsa olusur.

Portal girisi:

1. `https://tesis-kunye.tga.gov.tr/` adresine girin.
2. `Konaklama > Tesis Genel Bilgileri` altinda tesisi secip `Detayli Bilgi`,
   ardindan `Tesis Istatistik Bilgileri` bolumunu acin.
3. Yili secin ve ust kisimdaki `Tesisin Aylik Acik Oldugu Gun Sayisi` alanina
   Ozet sayfasindaki acik gun degerini girin.
4. `Konuk Ulkesi` listesinden bir ulke secin ve TGA Matrisi sayfasindaki o
   milliyete ait satir degerlerini ilgili kutucuklara girin.
5. Her ulke icin matristeki ilgili satiri kullanarak ayni islemi tekrarlayin.

## 5. Onemli Kurallar

- Yalnizca **fiilen gerceklesen** (check-in yapilmis) konaklamalar girilir.
  Ileriye donuk ve iptal edilen rezervasyonlar ile no-show'lar kapsam disidir.
- Oda fiyati her zaman **net** (KDV/vergi/kahvalti haric) girilir.
- Hicbir deger tesis kapasitesini (oda/yatak sayisi) asmamalidir.
- Tamamen kapali aylar icin veri girmenize gerek yoktur.

## 6. Sorun Giderme

- **"Dosya baska programda acik" hatasi:** Excel dosyasini kapatip tekrar
  deneyin.
- **TCMB kuru alinamadi:** Internet baglantinizi kontrol edin veya kuru elle
  girin (girilen kur raporda "Manual" olarak isaretlenir).
- **Tani/destek:** `Tanilamayi Kaydet` ile ozet ve islem kaydini bir metin
  dosyasina aktarabilirsiniz. Ayrintili kayitlar ayrica
  `%LOCALAPPDATA%\Nezihotel\logs` klasorunde gunluk log dosyasinda tutulur.
  Bu kayitlarda misafir adi/uyruk gibi kisisel veriler yer almaz.

# 🏨 TGA Raporlayıcı — Konaklama Tesisleri Aylık Veri Hazırlama Aracı

> **Türkiye Turizm Tanıtım ve Geliştirme Ajansı (TGA) zorunlu veri bildirimi için**
> Akcam Asistan tabanlı tesislere özel, kurulum gerektirmeyen masaüstü uygulama.

---

## 📋 Neden Bu Uygulama Yapıldı?

### Yasal Zorunluluk: Konaklama Tesisleri Merkezi Veri Tabanı

Türkiye Turizm Tanıtım ve Geliştirme Ajansı (TGA) koordinasyonunda hayata geçirilen
**Konaklama Tesisleri Merkezi Veri Tabanı** uygulaması kapsamında; Türkiye genelindeki
tüm konaklama tesislerinin aylık operasyonel verilerini standart formatta ve düzenli olarak
sisteme aktarması **yasal zorunluluk** haline gelmiştir.

Bu zorunluluk çerçevesinde her tesisin, bir önceki aya ait aşağıdaki verileri
**takip eden ayın ilk 10 günü içinde** https://tesis-kunye.tga.gov.tr
adresindeki TGA sistemine girmesi gerekmektedir:

| Veri Alanı | Açıklama |
|---|---|
| **Giriş Yapan Misafir Sayısı** | Hafta içi / hafta sonu ayrımıyla, uyruk bazında check-in sayısı |
| **Toplam Geceleme (Kişi-Gece)** | O ay konaklayan kişilerin ürettiği toplam kişi-geceleme |
| **Satılan Oda-Gece** | Fiilen kullanılan oda-gece sayısı |
| **Aylık Ortalama Oda Fiyatı (EUR)** | Net oda fiyatı (KDV ve kahvaltı hariç), TCMB kuru ile hesaplanmış |
| **Tesisin Açık Olduğu Gün Sayısı** | İlgili ay içinde tesisin hizmet verdiği gün sayısı |

> **Önemli:** Tüm veriler yalnızca fiilen gerçekleşen konaklamaları kapsar.
> İleriye dönük rezervasyonlar veya iptal edilen kayıtlar **kesinlikle girilmez.**

---

### Sorun: Manuel Giriş Çok Zaman Alıyor

Otel Yönetim Sistemi (PMS/CMS) üzerinden otomatik API entegrasyonu yapamayan tesisler,
bu verileri her ay manuel olarak hesaplamak ve sisteme girmek zorundadır.

Özellikle **Akcam Asistan Önbüro** yazılımı kullanan tesislerde bu süreç şöyle işliyordu:

1. Akcam'dan aylık misafir listesi Excel olarak dışa aktarılır
2. Uyruklar elle sınıflandırılır
3. Hafta içi / hafta sonu ayrımı manuel hesaplanır
4. TCMB kuru internetten bulunur, EUR çevirimi elle yapılır
5. Tüm bu veriler TGA sistemine tek tek girilir

Bu süreç **saatler** alabilmekte, insan hatasına açık olmakta ve her ay tekrarlanmaktadır.

---

## Çözüm: TGA Raporlayıcı

**TGA Raporlayıcı**, Akcam Asistan'dan alınan Excel dışa aktarım dosyasını okuyarak
yukarıdaki tüm hesaplamaları **otomatik olarak** yapar ve sonuçları TGA sistemine
yapıştırmaya hazır, biçimlendirilmiş bir Excel raporu olarak sunar.

### Uygulamanın Yaptıkları

- **Akcam Excel dosyasını okur** — `.xlsx`, `.xls`, `.xlsm` ve `.xlsb` formatları desteklenir
- **Uyrukları otomatik tanır ve gruplar** — Akcam'ın kısa kodlarını (ROU, SCG, DZA...) standart ülke adlarına çevirir
- **Hafta içi / hafta sonu ayrımını hesaplar** — Her check-in ve geceleme için otomatik sınıflandırma
- **Satılan oda-gecelerini dedüplike eder** — Aynı oda için birden fazla misafir satırı olsa bile oda-gece bir kez sayılır
- **TCMB EUR/TRY kurunu otomatik çeker** — Seçilen aya ait son iş günü kurunu Merkez Bankası'ndan alır
- **Ortalama oda fiyatını EUR cinsinden hesaplar** — Girilen net TRY geliri TCMB kuruyla EUR'ya çevrilir
- **TGA formatında Excel raporu üretir** — Milliyet satırları, toplamlar ve uyarılar ayrı sayfalarda
- **İptal, no-show ve gelmemiş rezervasyonları otomatik atlar** — Sadece fiili konaklamalar raporlanır

---

### Kullanım Adımları

```
1. Akcam'dan ilgili aya ait "Gelen Misafirler" listesini Excel olarak dışa aktarın
2. Uygulamayı açın, rapor dönemini (yıl/ay) seçin
3. Excel dosyasını yükleyin
4. Toplam net oda gelirinizi (TRY) ve tesisin o ay açık olduğu gün sayısını girin
5. TCMB kurunu otomatik çekin (veya elle girin)
6. "Raporu Hazırla" butonuna tıklayın
7. Oluşan Excel raporunu kaydedin
8. TGA sistemine (tesis-kunye.tga.gov.tr) giriş yapıp verileri ilgili alanlara aktarın
```

---

## Kurulum Gereksinimleri

**Hiçbir şey gerekmez.** Uygulama tek bir `.exe` dosyasından ibarettir.

| Gereksinim | Durum |
|---|---|
| .NET yüklemesi | Gerekmez (içinde gömülü) |
| Microsoft Office / Excel | Gerekmez |
| İnternet bağlantısı | Sadece TCMB kur sorgusunda (opsiyonel, elle de girilebilir) |
| İşletim Sistemi | Windows 10 / 11 (64-bit) |

`Nezihotel.TgaReporter.exe` dosyasına çift tıklamanız yeterlidir.

---

## Yasal Süre ve Geçmiş Veriler

TGA kılavuzuna göre:

- **Aylık bildirim:** Her ayın verisi, takip eden ayın **ilk 10 günü** içinde girilmelidir
  *(Örn: Mayıs 2026 verileri → en geç 10 Haziran 2026)*
- **Geçmiş veriler:** Ocak 2025 – Nisan 2026 arasındaki tüm ayların verileri
  **tek seferlik toplu gönderim** ile sisteme eklenmelidir

Bu uygulama geçmiş aylara ait Akcam Excel dosyalarını da işleyebilir;
aylık raporları teker teker hazırlayarak toplu gönderimi kolaylaştırır.

---

## Veri Gizliliği

Uygulama **hiçbir misafir verisini dışarıya göndermez.** Tüm işlemler
tamamen yerel olarak bilgisayarınızda gerçekleşir. İnternet bağlantısı
yalnızca TCMB'nin kamuya açık kur XML servisini sorgulamak için kullanılır.

---

## Kimler İçin Tasarlandı?

Bu uygulama; Akcam Asistan Önbüro yazılımını kullanan ve TGA'nın yeni
zorunlu raporlama sistemine veri girmesi gereken **tüm konaklama tesisleri**
için geliştirilmiştir:

- Butik oteller
- Apart oteller
- Pansiyonlar ve küçük konaklama işletmeleri
- Basit Konaklama Belgeli tesisler
- Turizm İşletmesi Belgeli tesisler

---

## Destek

Teknik sorularınız için TGA'nın destek kanallarına başvurabilirsiniz:

- **E-posta:** info@tga.gov.tr
- **Çağrı Merkezi:** +90 212 970 98 42
- **Sistem adresi:** https://tesis-kunye.tga.gov.tr

---

*Bu uygulama, TGA'nın Konaklama Tesisleri Merkezi Veri Tabanı Veri Aktarımı ve Entegrasyon Kılavuzu (17.05.2026) esas alınarak geliştirilmiştir.*

# 🎓 Staj Evrak Doğrulama ve Yönetim Sistemi

![.NET 10.0](https://img.shields.io/badge/.NET-10.0-purple.svg)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-MVC-blue.svg)
![Entity Framework Core](https://img.shields.io/badge/EF%20Core-SQLite-green.svg)
![Google Cloud Vision](https://img.shields.io/badge/OCR-Google%20Cloud%20Vision-orange.svg)
![License](https://img.shields.io/badge/License-MIT-yellow.svg)

Kocaeli Üniversitesi Yazılım Mühendisliği Bölümü **Programlama Laboratuvarı III** dersi kapsamında geliştirilmiş; öğrencilerin staj başvuru evraklarını (**EK-16**) dijital ortamda yüklemesini, biçimsel ve mantıksal kurallara göre otomatik denetlenmesini, **Google Cloud Vision OCR** ve piksel tabanlı **imza/kaşe görüntü analizi** ile incelenmesini, onaylanan başvuruların **Google Form**'a otomatik aktarılmasını ve resmî **EK-17 Excel** listelerinin üretilmesini sağlayan web tabanlı bir otomasyon sistemidir.

---

## 🚀 Temel Özellikler

### 👨‍🎓 Öğrenci Paneli (`ROLE_STUDENT`)
- **Güvenli Kayıt ve Profil Yönetimi:** BCrypt şifre hashleme, 5 hatalı girişte 15 dakika hesap kilidi ve profil bilgilerini güncelleme.
- **EK-16 Evrak Yükleme ve Doğrulama:** `.pdf`, `.png`, `.jpg`, `.jpeg`, `.doc`, `.docx` formatlarında (bayt imzası / magic bytes ve 5 MB boyut kontrolüyle) evrak yükleme.
- **Zorunlu Biçimsel & Mantıksal Kurallar:**
  - T.C. Kimlik (11 hane, `0` ile başlayamaz) ve Yabancı Kimlik (`99` ile başlamalı) denetimi.
  - Zorunlu E-posta, Doğum Tarihi, Bölüm ve otomatik `+90 5xx xxx xx xx` Telefon formatı.
  - Sıra ve eksiksizlik kontrollü İkametgâh Adresi (`Mahalle → Cadde/Sokak → Bina No → Daire No → İlçe/İl`).
  - Staj başlangıcına en az **30 gün** kala teslim kontrolü ve önerilen tarih bildirimi.
  - Öğretim yılı ardışıklık ve staj tarihleri uyum kontrolü (`2026-2027` vb.).
  - Mühendis sayısı kuralı (en az 1; 5'ten az ise mezuniyet bölümü zorunlu).
- **Otomatik İş Günü Hesabı:** Seçilen haftalık staj günlerinden sabit ulusal bayramlar ile 2024–2027 dini bayram ve arife günlerinin otomatik düşülmesi (`ResmiTatilServisi`).
- **20 Alanlık EK-16 Çapraz Doğrulama Raporu:** Öğrenci kimlik/iletişim (8 alan), staj/kurum (8 alan) ve imza/kaşe onay durumlarının (4 alan) kaydırılabilir tabloda canlı takibi ve statü gösterimi (`Yuklendi`, `Inceleniyor`, `Hatali_Eksik`, `Onaylandi`, `Tamamlandi`). `Tamamlandi` statüsündeki başvurular öğrenci tarafından değiştirilemez.

### 👨‍💼 Yönetici Paneli (`ROLE_ADMIN`)
- **Gelişmiş Arama ve Filtreleme:** Başvuruları statüye göre filtreleme; öğrenci adı, öğrenci numarası ve dosya adına göre Türkçe duyarsız arama.
- **Google Cloud Vision OCR ve Konum Bazlı Kutu Kontrolü:**
  - PNG, JPEG ve çok sayfalı PDF belgelerinde (el yazısı dâhil) metin ve kelime koordinat okuma (`GoogleOcrServisi`).
  - Öğrenci yükleme ve OCR deneme ekranlarında isteğe bağlı **el yazısı okuma ipucu**. Vision ipucunu reddederse otomatik algılama ile yeniden denenir.
  - Etiketlerin sağındaki kutu değerlerini koordinat üzerinden okuma (`OcrSatirKontrolu` — `Vertices` ve `NormalizedVertices` desteği) ve telefon/adres/yıl/firma adı normalizasyonu (`OcrMetinEsleme`).
  - Canlı görsel/PDF test etmek için `/Ocr/Deneme` ekranı.
- **İmza ve Kaşe Görüntü Analizi (`Ek16OnayGoruntuKontrolu`):** `Docnet.Core` (PDFium) ve `SkiaSharp` ile EK-16 üzerindeki 4 onay bölgesini piksel yoğunluğu açısından inceleyerek yöneticiye ön değerlendirme sunar. İşveren imzası ve kaşesi mevcut, öğrenci ve danışman imza alanları boş doğrulanmadan başvuru onaylanamaz.
- **Otomatik Google Form Gönderimi (`GoogleFormServisi`):** `Onaylandi → Tamamlandi` geçişinde Google Form HTML'indeki `FB_PUBLIC_LOAD_DATA_` verisinden `entry.<id>` alanları otomatik ayrıştırılır ve `/formResponse` uç noktasına gönderilerek onay doğrulanır.
- **Resmî EK-17 Excel Üretimi (`ClosedXML`):** Tamamlanan başvurular öğretim yılı ve yarıyıla göre gruplanır; `Templates/Ek17.xlsx` şablonu üzerinden her sayfada 17 kayıt olacak şekilde `.xlsx` olarak indirilir.
- **CSV Öğrenci Veri Seti İçe Aktarma:** 12 sütunlu (ve 7 sütunlu geriye uyumlu) CSV dosyalarını tırnak içi virgülleri koruyan ayrıştırıcı (`CsvSatirBol`) ile içe aktarma, mükerrer kayıt engelleme ve eklenen/atlanan özet raporu.
- **Güvenli Belge Erişimi ve 403 Yetkilendirme:** Yüklenen evraklar `wwwroot` dışında (`App_Data/Uploads`) tutulur ve yalnızca yetkili rollerce `BelgelerController` üzerinden açılır; yetkisiz erişimlerde HTTP `403` (`/Account/AccessDenied`) döner.

---

## 🏛️ Nesne Yönelimli Programlama (NYP) Mimarisi

- **Kapsülleme (Encapsulation):** `User.cs` içinde `PasswordHash` ve `FailedLoginAttempts` alanları `private set` ile korunur; yalnızca `SifreyiHashle()`, `GirisLoglama()` ve `GirisSayisiSifirlama()` metotlarıyla güncellenir.
- **Soyutlama (Abstraction):** `User` ve `KuralKontrolcu` sınıfları `abstract` tanımlanmış, tüm kurallar için `KontrolEt(object veri, out string hataMesaji)` sözleşmesi belirlenmiştir.
- **Kalıtım (Inheritance):** `Admin : User` ve `Ogrenci : User` kalıtımıyla ortak kullanıcı özellikleri ve güvenlik metotları devralınır; tüm doğrulayıcı sınıflar `KuralKontrolcu` sınıfından türer.
- **Çok Biçimlilik (Polymorphism):** `TCKimlikKontrolcu`, `TelefonKontrolcu`, `AdresKontrolcu`, `OgretimYiliKontrolcu`, `StajTarihKontrolcu` ve `MuhendisBilgiKontrolcu` sınıfları `KontrolEt()` metodunu `override` ederek kendi kurallarını işletir.

---

## 🛠️ Kullanılan Teknolojiler ve Paketler

| Paket / Teknoloji | Sürüm | Kullanım Amacı |
| --- | --- | --- |
| ASP.NET Core MVC | .NET 10.0 | Web uygulaması, Cookie kimlik doğrulama ve rol yetkilendirme |
| Entity Framework Core (SQLite) | 10.0.14 | Veritabanı yönetimi, Code-First migration ve otomatik şema kurulumu |
| BCrypt.Net-Next | 4.2.0 | Şifre hashleme ve doğrulama |
| Google.Cloud.Vision.V1 | 3.8.0 | Görsel ve PDF OCR / el yazısı tanıma ve kelime koordinatları |
| Docnet.Core | 2.6.0 | PDF sayfalarının bitmap olarak işlenmesi (PDFium) |
| SkiaSharp | 3.119.0 | EK-16 imza ve kaşe bölgelerinde piksel yoğunluğu analizi |
| ClosedXML | 0.105.1 | Resmî `Templates/Ek17.xlsx` şablonundan Excel üretimi |

---

## 📁 Proje Yapısı

```text
├── Controllers/
│   ├── AccountController.cs      # Giriş, kayıt, çıkış, 5 hatalı giriş kilidi, 403
│   ├── AdminController.cs        # Başvuru yönetimi, rapor, CSV aktarım, EK-17 Excel
│   ├── BelgelerController.cs     # App_Data/Uploads yetkili dosya servisi
│   ├── HomeController.cs         # Ana sayfa ve hata yönetimi
│   ├── OcrController.cs          # Canlı PDF / görsel OCR deneme ekranı
│   └── StudentController.cs      # Öğrenci paneli, EK-16 yükleme ve çapraz doğrulama
├── Data/                         # AppDbContext ve DbSeeder
├── Migrations/                   # EF Core SQLite migration dosyaları
├── Models/
│   ├── Entities/                 # User, Admin, Ogrenci, StajBasvuru, Kurallar
│   └── ViewModels/               # Form ve ekran modelleri
├── Services/
│   ├── BelgeDeposu.cs            # Güvenli dosya yolu yönetimi
│   ├── GoogleFormServisi.cs      # Google Form ayrıştırma ve otomatik gönderim
│   ├── Ocr/                      # GoogleOcrServisi, OcrSatirKontrolu, OcrMetinEsleme, Ek16OnayGoruntuKontrolu
│   └── Validation/               # KuralKontrolcu, 6 doğrulayıcı sınıf ve ResmiTatilServisi
├── Templates/Ek17.xlsx           # Resmî EK-17 Excel şablonu
└── Views/                        # Razor görünümleri (Account, Admin, Ocr, Student, Shared)
```

---

## ⚙️ Kurulum ve Çalıştırma

### Gereksinimler
- [.NET 10.0 SDK](https://dotnet.microsoft.com/)
- Visual Studio 2022+ veya VS Code
- Google Cloud Vision OCR için Service Account JSON anahtar dosyası

### Adımlar
1. Repoyu klonlayın:
   ```bash
   git clone https://github.com/ilkebingol43/proglama_lab3__Proje.git
   cd proglama_lab3__Proje
   ```
2. Bağımlılıkları yükleyin:
   ```bash
   dotnet restore
   ```
3. **Google Cloud Vision API Anahtarını Tanımlayın (OCR için):**
   Service Account JSON dosyanızı proje klasörü dışındaki güvenli bir dizine koyun (ör. `C:\guvenli-klasor\google-credentials.json`) ve kalıcı kullanıcı ortam değişkenini ekleyin:
   ```powershell
   [Environment]::SetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS", "C:\guvenli-klasor\google-credentials.json", "User")
   ```
   *(Ortam değişkenini ekledikten sonra Visual Studio / terminali kapatıp yeniden açın. JSON dosyasını kesinlikle GitHub reposuna yüklemeyin.)*
4. Projeyi çalıştırın *(ilk açılışta SQLite veritabanı tabloları `Database.Migrate()` ile otomatik oluşturulur)*:
   ```bash
   dotnet run
   ```
5. Tarayıcınızda açın: `http://localhost:5227`

### El yazısı okumasını deneme

Yönetici olarak `/Ocr/Deneme` sayfasında aynı PDF, JPEG veya PNG dosyasını önce otomatik algılama ile, ardından **El yazısı okuma ipucunu kullan** seçeneğiyle okuyup sonuçları karşılaştırın. Öğrenci yükleme ekranında da aynı seçenek bulunur. Varsayılan otomatik algılamadır.

Vision kullanıldığında seçenek, Cloud Vision’a `mul-Latn-t-i0-handwrit` ipucunu iletir. Bu ipucu Latin alfabesi için Google’ın örneğinde yer alır. Google çoğu durumda otomatik algılamayı önerir. İpucu reddedilirse istek ipucusuz tekrarlanır ve ek API kullanımı oluşabilir. Document AI kullanıldığında seçenek `tr` dil ipucunu iletir. Türkçe el yazısındaki doğruluk belgeye göre değişir. [Google el yazısı kılavuzu](https://cloud.google.com/vision/docs/handwriting) · [İpucu örneği](https://cloud.google.com/vision/docs/samples/vision-handwritten-ocr-beta)

Vision, düşük güvenli sonuçlarda veya el yazısı seçeneği açıkken görüntüyü büyütüp yerel parlaklık ve keskinlik düzeltmesiyle yeniden okuyabilir. Tek sayfalı PDF’lerde de görüntü üzerinden ikinci okuma denenir. İkinci sonuç yeterli metin kapsamı ve daha yüksek güven sağlarsa kullanılır. Ek Vision çağrıları ücret doğurabilir.

### İsteğe bağlı Google Document AI

Belge odaklı OCR için Google Cloud’da Document AI API’yi etkinleştirin ve `us` veya `eu` konumunda bir **Enterprise Document OCR** işlemcisi oluşturun. Projenin faturalandırması ve hesabın `documentai.processors.processOnline` izni bulunmalıdır. İşlemciyi yapılandırınca uygulama önce Document AI kullanır. Hata durumunda Vision’a döner. Her iki hizmet de belgeyi Google Cloud’a gönderir ve ücretlendirme uygulanabilir.

Mevcut `GOOGLE_APPLICATION_CREDENTIALS` ayarıyla birlikte işlemci adını uygulamanın ortamına tanımlayın. Aşağıdaki değerleri kendi işlemcinizle değiştirin.

```powershell
$env:DocumentAI__ProcessorName = "projects/proje-kimligi/locations/eu/processors/islemci-kimligi"
dotnet run
```

`/Ocr/Deneme` kullanılan hizmeti gösterir. İşlemci adı tanımlıysa aynı dosyayı yalnızca Vision ile de karşılaştırabilirsiniz. [Document AI kurulum kılavuzu](https://cloud.google.com/document-ai/docs/setup)

Çevrimdışı OCR kontrollerini çalıştırmak için `dotnet run --project Tests/OcrKontrol/OcrKontrol.csproj` komutunu kullanın.

### 🔑 Varsayılan Yönetici (Admin) Girişi
- **Kullanıcı Adı:** `admin`
- **Şifre:** `Admin123!`

---

## 👥 Geliştiriciler
- **Mahsum Kaçmaz** (`240229077`)
- **İlke Bingöl** (`240229039`)
- **Osmancan Uslu** (`240229060`)

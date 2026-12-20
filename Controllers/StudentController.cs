using System;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Lab3_proje.Data;
using Lab3_proje.Models.Entities;
using Lab3_proje.Models.ViewModels;
using Microsoft.EntityFrameworkCore;
using Lab3_proje.Services.Validation;
using Lab3_proje.Services;
using Lab3_proje.Services.Ocr;

namespace Lab3_proje.Controllers
{
    // Sadece öğrenci rolü olanlar girebilir
    [Authorize(Roles = "ROLE_STUDENT")]
    public class StudentController : Controller
    {
        private readonly AppDbContext _context;
        private readonly GoogleOcrServisi _ocrServisi;
        private readonly ILogger<StudentController> _logger;

        public StudentController(
            AppDbContext context,
            GoogleOcrServisi ocrServisi,
            ILogger<StudentController> logger)
        {
            _context = context;
            _ocrServisi = ocrServisi;
            _logger = logger;
        }



        //ogrenci ana sayfası
        public async Task<IActionResult> Index()
        {
            int ogrenciId = GetCurrentUserId();

            var ogrenci = await _context.Ogrenciler
                .FirstOrDefaultAsync(o => o.Id == ogrenciId);

            var sonBasvuru = await _context.StajBasvurulari
                .Where(b => b.OgrenciId == ogrenciId)
                .OrderByDescending(b => b.YuklemeTarihi)
                .FirstOrDefaultAsync();

            ViewBag.Ogrenci = ogrenci;
            return View(sonBasvuru);
        }

        // Öğrencinin kendi profil bilgilerini (Ad Soyad, Öğrenci No, Bölüm, E-posta) güncellemesini sağlar
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BilgileriGuncelle(string name, string ogrenciNo, string? okuduguBolum, string email)
        {
            int ogrenciId = GetCurrentUserId();
            var ogrenci = await _context.Ogrenciler.FirstOrDefaultAsync(o => o.Id == ogrenciId);

            if (ogrenci == null)
            {
                TempData["Hata"] = "Öğrenci kaydı bulunamadı.";
                return RedirectToAction("Index");
            }

            string yeniAd = (name ?? string.Empty).Trim();
            string yeniOgrNo = (ogrenciNo ?? string.Empty).Trim();
            string yeniBolum = (okuduguBolum ?? string.Empty).Trim();
            string yeniEmail = (email ?? string.Empty).Trim();

            var kurallar = new Kurallar();
            var tempOgrenci = new Ogrenci { Name = yeniAd, Email = yeniEmail };

            if (!kurallar.IsimKontrol(tempOgrenci))
            {
                TempData["Hata"] = "Ad Soyad sadece harflerden oluşmalı ve 2-50 karakter arasında olmalıdır.";
                return RedirectToAction("Index");
            }

            if (string.IsNullOrWhiteSpace(yeniOgrNo) || !yeniOgrNo.All(char.IsDigit))
            {
                TempData["Hata"] = "Öğrenci numarası sadece rakamlardan oluşmalıdır.";
                return RedirectToAction("Index");
            }

            if (!kurallar.EpostaKontrol(tempOgrenci))
            {
                TempData["Hata"] = "Lütfen geçerli bir e-posta adresi giriniz.";
                return RedirectToAction("Index");
            }

            string normOgrNo = yeniOgrNo.ToLower();
            string normEmail = yeniEmail.ToLower();

            if (await _context.Ogrenciler.AnyAsync(o => o.Id != ogrenciId && (o.UserName.ToLower() == normOgrNo || o.OgrenciNo.ToLower() == normOgrNo)))
            {
                TempData["Hata"] = $"'{yeniOgrNo}' öğrenci numarası başka bir öğrenci tarafından kullanılıyor.";
                return RedirectToAction("Index");
            }

            if (await _context.Ogrenciler.AnyAsync(o => o.Id != ogrenciId && o.Email.ToLower() == normEmail))
            {
                TempData["Hata"] = "Bu e-posta adresi başka bir öğrenci tarafından kullanılıyor.";
                return RedirectToAction("Index");
            }

            ogrenci.BoslukTemizle(yeniAd);
            ogrenci.UserName = yeniOgrNo;
            ogrenci.OgrenciNo = yeniOgrNo;
            ogrenci.OkuduguBolum = yeniBolum;
            ogrenci.Email = yeniEmail;

            await _context.SaveChangesAsync();

            TempData["Mesaj"] = "Öğrenci bilgileriniz başarıyla güncellendi.";
            return RedirectToAction("Index");
        }



        // Evrak yükleme ekranını açar (Giriş yapan öğrencinin kayıtlı bilgilerini ön doldurur)
        [HttpGet]
        public async Task<IActionResult> EvrakYukle()
        {
            int ogrenciId = GetCurrentUserId();

            var sonBasvuru = await _context.StajBasvurulari
                .Where(b => b.OgrenciId == ogrenciId)
                .OrderByDescending(b => b.YuklemeTarihi)
                .FirstOrDefaultAsync();

            if (sonBasvuru != null && sonBasvuru.Statu.Equals("tamamlandi", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Hata"] = "Staj başvurunuz 'Tamamlandı' statüsünde olduğu için evrak üzerinde değişiklik yapamazsınız.";
                return RedirectToAction("Index");
            }

            var ogrenci = await _context.Ogrenciler.FirstOrDefaultAsync(o => o.Id == ogrenciId);
            var model = new EvrakYukleViewModel();

            if (ogrenci != null)
            {
                model.OgrenciAdiSoyadi = ogrenci.Name;
                model.TcKimlikNo = ogrenci.TCKimlik;
                model.OgrenciNo = !string.IsNullOrWhiteSpace(ogrenci.OgrenciNo) ? ogrenci.OgrenciNo : ogrenci.UserName;
                model.Uyruk = string.IsNullOrWhiteSpace(ogrenci.Uyruk) ? "T.C." : ogrenci.Uyruk;
                model.DogumTarihi = ogrenci.DogumTarihi > DateTime.MinValue ? ogrenci.DogumTarihi : null;
                model.Bolum = ogrenci.OkuduguBolum;
                model.Eposta = ogrenci.Email;
                model.TelefonNo = ogrenci.TelefonNumarası;
                model.IkametgahAdresi = ogrenci.IkametgahAdresi;
                model.OncekiStajGunSayisi = ogrenci.OncekiStajGünSayisi;
                if (!string.IsNullOrWhiteSpace(ogrenci.SaglikYardimStatüsü))
                {
                    model.SaglikYardimStatusu = ogrenci.SaglikYardimStatüsü;
                }
            }

            return View(model);
        }

        // Evrak yükleme formunu kaydeder
        [HttpPost]
        public async Task<IActionResult> EvrakYukle(EvrakYukleViewModel model)
        {
            int ogrenciId = GetCurrentUserId();

            var sonBasvuru = await _context.StajBasvurulari
                .Where(b => b.OgrenciId == ogrenciId)
                .OrderByDescending(b => b.YuklemeTarihi)
                .FirstOrDefaultAsync();

            if (sonBasvuru != null && sonBasvuru.Statu.Equals("tamamlandi", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Hata"] = "Staj başvurunuz 'Tamamlandı' statüsünde olduğu için evrak üzerinde değişiklik yapamazsınız.";
                return RedirectToAction("Index");
            }

            if (string.IsNullOrWhiteSpace(model.TelefonNo))
            {
                ModelState.AddModelError(nameof(model.TelefonNo),
                    "Telefon numarası zorunludur.");
            }
            else if (TelefonKontrolcu.TryNormalize(model.TelefonNo, out var telefon))
            {
                model.TelefonNo = telefon;
                KuralKontrolcu telefonKontrolcu = new TelefonKontrolcu();
                if (!telefonKontrolcu.KontrolEt(model.TelefonNo, out string hataTelefon))
                {
                    ModelState.AddModelError(nameof(model.TelefonNo), hataTelefon);
                }
            }
            else
            {
                ModelState.AddModelError(nameof(model.TelefonNo),
                    "Geçerli bir cep telefonu giriniz. Örn: 555 123 45 67.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (!GoogleFormServisi.UrlGecerliMi(model.GoogleFormUrl))
            {
                ModelState.AddModelError(
                    nameof(model.GoogleFormUrl),
                    "Geçerli bir Google Form yanıt bağlantısı giriniz.");
                return View(model);
            }

            if (model.BelgeDosyasi == null || model.BelgeDosyasi.Length == 0)
            {
                ModelState.AddModelError("", "Lütfen bir dosya seçin.");
                return View(model);
            }

            // Dosya uzantı kontrolü
            var izinliUzantilar = new[] { ".doc", ".docx", ".pdf", ".jpeg", ".jpg", ".png" };
            var uzanti = Path.GetExtension(model.BelgeDosyasi.FileName).ToLowerInvariant();

            if (!izinliUzantilar.Contains(uzanti))
            {

                ModelState.AddModelError("", "Sadece Word, PDF, JPEG ve PNG dosyaları yükleyebilirsiniz.");
                // Google Form URL geçerlilik kontrolü 
                return View(model);


            }

            // Bitiş tarihi kontrolü
            if (model.StajBitisTarihi < model.StajBaslangicTarihi)
            {
                ModelState.AddModelError("", "Staj bitiş tarihi başlangıç tarihinden önce olamaz.");
                return View(model);
            }

            // En az bir gün seçilmiş mi kontrolü
            if (model.SecilenGunler == null || model.SecilenGunler.Count == 0)
            {
                ModelState.AddModelError("", "Lütfen staj yapılacak en az bir gün seçiniz.");
                return View(model);
            }

            // T.C. Kimlik / Yabancı Kimlik No kuralı kontrolü (PDF 6.2)
            KuralKontrolcu kimlikKontrolcu = new TCKimlikKontrolcu();
            if (!kimlikKontrolcu.KontrolEt($"{model.TcKimlikNo}|{model.Uyruk}", out string hataTc))
            {
                ModelState.AddModelError(nameof(model.TcKimlikNo), hataTc);
                return View(model);
            }

            // 30 gün kuralı kontrolü
            KuralKontrolcu tarihKontrolcu = new StajTarihKontrolcu();
            if (!tarihKontrolcu.KontrolEt(model.StajBaslangicTarihi, out string hataTarih))
            {
                ModelState.AddModelError("", hataTarih);
                return View(model);
            }

            // Öğretim yılı formatı ve staj tarihleri uyum kontrolü (PDF 6.3)
            KuralKontrolcu ogretimYiliKontrolcu = new OgretimYiliKontrolcu();
            if (!ogretimYiliKontrolcu.KontrolEt((model.OgretimYili, model.StajBaslangicTarihi, model.StajBitisTarihi), out string hataYil))
            {
                ModelState.AddModelError(nameof(model.OgretimYili), hataYil);
                return View(model);
            }

            // Mühendis Sayısı Kuralı Kontrolü
            KuralKontrolcu muhendisKontrolcu = new MuhendisBilgiKontrolcu();
            if (!muhendisKontrolcu.KontrolEt((model.MuhendisSayisi, model.MuhendisMezuniyetBolumu), out string hataMuhendis))
            {
                ModelState.AddModelError("", hataMuhendis);
                return View(model);
            }

            // İkametgâh adresinin biçimini ve sırasını kontrol et.
            KuralKontrolcu adresKontrolcu = new AdresKontrolcu();
            if (!adresKontrolcu.KontrolEt(model.IkametgahAdresi, out string hataAdres))
            {
                ModelState.AddModelError(nameof(model.IkametgahAdresi), hataAdres);
                return View(model);
            }

            // Seçilen günlere göre resmi tatiller hariç staj iş günü sayısını hesaplama
            int hesaplananGun = 0;
            int dusulenTatilSayisi = 0;
            var kultur = new System.Globalization.CultureInfo("tr-TR");

            for (var tarih = model.StajBaslangicTarihi.Date; tarih <= model.StajBitisTarihi.Date; tarih = tarih.AddDays(1))
            {
                string gunAdi = tarih.ToString("dddd", kultur);
                if (model.SecilenGunler.Any(g => string.Equals(g, gunAdi, StringComparison.OrdinalIgnoreCase)))
                {
                    if (ResmiTatilServisi.TatilMi(tarih, out _))
                    {
                        dusulenTatilSayisi++;
                    }
                    else
                    {
                        hesaplananGun++;
                    }
                }
            }

            // Belgeden metin tarama (DOCX ve PDF sıkıştırma çözme desteği)
            string tarananMetin = string.Empty;
            string? ocrKonumJson = null;
            string? ocrDurumu = null;
            string? ocrHataMesaji = null;
            DateTime? ocrIslemTarihi = null;

            bool gorselMi = uzanti == ".jpg" ||
                            uzanti == ".jpeg" ||
                            uzanti == ".png";
            bool pdfMi = uzanti == ".pdf";
            bool ocrDestekliMi = gorselMi || pdfMi;

            if (ocrDestekliMi)
            {
                if (model.BelgeDosyasi.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError(
                        "",
                        "OCR için görsel veya PDF en fazla 5 MB olmalıdır.");

                    return View(model);
                }

                using var bellek = new MemoryStream();
                await model.BelgeDosyasi.CopyToAsync(
                    bellek,
                    HttpContext.RequestAborted);

                var icerik = bellek.ToArray();

                bool jpegMi = icerik.Length >= 3 &&
                              icerik[0] == 0xFF &&
                              icerik[1] == 0xD8 &&
                              icerik[2] == 0xFF;

                byte[] pngImzasi =
                {
        0x89, 0x50, 0x4E, 0x47,
        0x0D, 0x0A, 0x1A, 0x0A
    };

                bool pngMi = icerik.AsSpan().StartsWith(pngImzasi);
                bool pdfImzasiVar = icerik.AsSpan().StartsWith("%PDF-"u8);

                bool formatUyumlu =
                    (uzanti == ".png" && pngMi) ||
                    ((uzanti == ".jpg" || uzanti == ".jpeg") && jpegMi) ||
                    (pdfMi && pdfImzasiVar);

                if (!formatUyumlu)
                {
                    ModelState.AddModelError(
                        "",
                        "Dosya içeriği seçilen uzantıyla uyuşmuyor.");

                    return View(model);
                }

                using var zamanAsimi =
                    CancellationTokenSource.CreateLinkedTokenSource(
                        HttpContext.RequestAborted);

                zamanAsimi.CancelAfter(TimeSpan.FromMinutes(3));
                try
                {
                    var ocrSonucu = pdfMi
                        ? await _ocrServisi.PdfMetniVeKonumuOkuAsync(
                            icerik, zamanAsimi.Token)
                        : await _ocrServisi.MetniVeKonumuOkuAsync(
                            icerik, zamanAsimi.Token);

                    tarananMetin = ocrSonucu.Metin;
                    ocrKonumJson = ocrSonucu.KonumJson;

                    ocrDurumu = string.IsNullOrWhiteSpace(tarananMetin)
                        ? "MetinBulunamadi"
                        : "Basarili";
                }
                catch (Exception) when (
                    HttpContext.RequestAborted.IsCancellationRequested)
                {
                    // Tarayıcı isteği kesildiyse kayıt işlemine devam etme.
                    throw;
                }
                catch (Exception ex)
                {
                    ocrDurumu = "Basarisiz";
                    ocrHataMesaji = zamanAsimi.IsCancellationRequested
                        ? "OCR işlemi süre sınırını aştı."
                        : "Belge okunamadı. OCR bağlantısı kontrol edilmelidir.";

                    _logger.LogError(
                        ex,
                        "Öğrenci başvurusunda OCR işlemi başarısız oldu.");

                    if (pdfMi)
                    {
                        using var pdfStream = new MemoryStream(icerik);
                        tarananMetin = PdfMetinCikar(pdfStream);
                    }
                }
                finally
                {
                    ocrIslemTarihi = DateTime.Now;
                }
            }
            else if (uzanti == ".docx")
            {
                try
                {
                    using (var archive = new System.IO.Compression.ZipArchive(model.BelgeDosyasi.OpenReadStream()))
                    {
                        var entry = archive.GetEntry("word/document.xml");
                        if (entry != null)
                        {
                            using (var reader = new StreamReader(entry.Open()))
                            {
                                string xmlIcerik = await reader.ReadToEndAsync();
                                tarananMetin = System.Text.RegularExpressions.Regex.Replace(xmlIcerik, "<.*?>", " ");
                            }
                        }
                    }
                }
                catch { }
            }
            else if (uzanti == ".doc")
            {
                try
                {
                    using (var docStream = model.BelgeDosyasi.OpenReadStream())
                    {
                        tarananMetin = DocMetinCikar(docStream);
                    }
                }
                catch { }
            }

            // Belgedeki ve formdaki bilgilerin giriş yapan öğrencinin veritabanındaki kayıtlı bilgileriyle karşılaştırılması (PDF 4.3)
            var ogrenci = await _context.Ogrenciler
                .FirstOrDefaultAsync(o => o.Id == ogrenciId);

            var uyusmazliklar = new List<string>();
            var elleKontrolEdilecekler = new List<string>();

            if (ogrenci != null)
            {
                string dbAdSoyad = ogrenci.Name ?? string.Empty;
                string dbOgrenciNo = !string.IsNullOrWhiteSpace(ogrenci.OgrenciNo)
                    ? ogrenci.OgrenciNo
                    : (ogrenci.UserName ?? string.Empty);
                string dbTcKimlik = ogrenci.TCKimlik ?? string.Empty;
                string dbEmail = ogrenci.Email ?? string.Empty;

                // Form bilgilerini giriş yapan öğrenciyle karşılaştır.
                if (!string.IsNullOrWhiteSpace(dbAdSoyad) &&
                    !string.IsNullOrWhiteSpace(model.OgrenciAdiSoyadi))
                {
                    if (MetinNormallestir(model.OgrenciAdiSoyadi) !=
                        MetinNormallestir(dbAdSoyad))
                    {
                        uyusmazliklar.Add(
                            "Öğrenci adı formda giriş yapan öğrenciyle uyuşmuyor");
                    }
                }

                if (!string.IsNullOrWhiteSpace(dbOgrenciNo) && !string.IsNullOrWhiteSpace(model.OgrenciNo))
                {
                    if (MetinNormallestir(model.OgrenciNo) != MetinNormallestir(dbOgrenciNo))
                    {
                        uyusmazliklar.Add("Öğrenci numarası formda giriş yapan öğrenciyle uyuşmuyor");
                    }
                }

                if (!string.IsNullOrWhiteSpace(dbTcKimlik) && dbTcKimlik.Length == 11 && !string.IsNullOrWhiteSpace(model.TcKimlikNo))
                {
                    if (model.TcKimlikNo.Trim() != dbTcKimlik.Trim())
                    {
                        uyusmazliklar.Add("T.C. Kimlik No formda giriş yapan öğrenciyle uyuşmuyor");
                    }
                }

                if (!string.IsNullOrWhiteSpace(dbEmail) && !string.IsNullOrWhiteSpace(model.Eposta))
                {
                    if (!string.Equals(model.Eposta.Trim(), dbEmail.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        uyusmazliklar.Add("E-posta adresi formda giriş yapan öğrenciyle uyuşmuyor");
                    }
                }

                // Veritabanında yalnızca boş olan profil alanlarını tamamla (kayıtlı kimlik bilgileri ezilmez)
                if (string.IsNullOrWhiteSpace(ogrenci.TCKimlik) && !string.IsNullOrWhiteSpace(model.TcKimlikNo)) ogrenci.TCKimlik = model.TcKimlikNo.Trim();
                if (string.IsNullOrWhiteSpace(ogrenci.OgrenciNo) && !string.IsNullOrWhiteSpace(model.OgrenciNo)) ogrenci.OgrenciNo = model.OgrenciNo.Trim();
                if (string.IsNullOrWhiteSpace(ogrenci.TelefonNumarası) && !string.IsNullOrWhiteSpace(model.TelefonNo)) ogrenci.TelefonNumarası = model.TelefonNo.Trim();
                else if (TelefonKontrolcu.TryNormalize(ogrenci.TelefonNumarası, out var kayitliTelefon))
                    ogrenci.TelefonNumarası = kayitliTelefon;
                ogrenci.IkametgahAdresi = model.IkametgahAdresi.Trim();
                if (string.IsNullOrWhiteSpace(ogrenci.Uyruk) && !string.IsNullOrWhiteSpace(model.Uyruk)) ogrenci.Uyruk = model.Uyruk.Trim();
                if (string.IsNullOrWhiteSpace(ogrenci.OkuduguBolum) && !string.IsNullOrWhiteSpace(model.Bolum)) ogrenci.OkuduguBolum = model.Bolum.Trim();
                if (ogrenci.DogumTarihi == DateTime.MinValue && model.DogumTarihi.HasValue && model.DogumTarihi.Value > DateTime.MinValue) ogrenci.DogumTarihi = model.DogumTarihi.Value;
                if (ogrenci.OncekiStajGünSayisi == 0 && model.OncekiStajGunSayisi > 0) ogrenci.OncekiStajGünSayisi = model.OncekiStajGunSayisi;

                if (!string.IsNullOrWhiteSpace(tarananMetin))
                {
                    string normBelge = MetinNormallestir(tarananMetin);

                // --- B) YÜKLENEN EK-16 BELGESİ vs. VERİTABANI (Giriş Yapan Öğrenci) KARŞILAŞTIRMASI ---
                // 1. İsim Kontrolü (Giriş yapan öğrencinin DB'deki Ad Soyad bilgisi belgede tam olarak aranır)
                bool isimVar = false;
                if (!string.IsNullOrWhiteSpace(dbAdSoyad))
                {
                    string normIsim = MetinNormallestir(dbAdSoyad);
                    if (normBelge.Contains(normIsim))
                    {
                        isimVar = true;
                    }
                    else
                    {
                        var parcalar = dbAdSoyad.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                        if (parcalar.Length > 0 && parcalar.All(p => normBelge.Contains(MetinNormallestir(p))))
                        {
                            isimVar = true;
                        }
                    }
                }

                if (!isimVar)
                {
                    elleKontrolEdilecekler.Add("Öğrenci adı OCR metninde bulunamadı; belge üzerinde kontrol edilmeli");
                }

                // 2. Öğrenci Numarası Kontrolü (Giriş yapan öğrencinin DB'deki numarası belgede aranır)
                bool noVar = false;
                if (!string.IsNullOrWhiteSpace(dbOgrenciNo))
                {
                    string normNo = MetinNormallestir(dbOgrenciNo);
                    if (normBelge.Contains(normNo) || tarananMetin.Contains(dbOgrenciNo.Trim()))
                    {
                        noVar = true;
                    }
                }

                if (!noVar)
                {
                    elleKontrolEdilecekler.Add(
    "Öğrenci numarası OCR metninde bulunamadı; belge üzerinde kontrol edilmeli");
                }

                // 3. T.C. Kimlik No Kontrolü (DB'de veya formda 11 haneli TC varsa belgede aranır)
                string kontrolEdilecekTc = !string.IsNullOrWhiteSpace(dbTcKimlik) && dbTcKimlik.Length == 11
                    ? dbTcKimlik.Trim()
                    : (model.TcKimlikNo?.Trim() ?? string.Empty);

                if (kontrolEdilecekTc.Length == 11)
                {
                    bool tcVar = normBelge.Contains(kontrolEdilecekTc) || tarananMetin.Contains(kontrolEdilecekTc);
                    if (!tcVar)
                    {
                        elleKontrolEdilecekler.Add(
    "T.C. kimlik numarası OCR metninde bulunamadı; belge üzerinde kontrol edilmeli");
                    }
                }

                // Tarihleri ve staj gününü EK-16 üzerindeki ilgili kutudan kontrol et.
                // OCR kutuyu okuyamazsa sonucu eşleşmiş sayma; yöneticiye bırak.
                var baslangicKutusu =
                    OcrSatirKontrolu.EtiketinSagindakiMetin(
                        ocrKonumJson,
                        "Staj", "Başlama", "Tarihi");

                var bitisKutusu =
                    OcrSatirKontrolu.EtiketinSagindakiMetin(
                        ocrKonumJson,
                        "Staj", "Bitiş", "Tarihi");

                var gunSayisiKutusu =
                    OcrSatirKontrolu.EtiketinSagindakiMetin(
                        ocrKonumJson,
                        true,
                        "STAJ", "GÜN", "SAYISI");

                bool KutudakiTarihEslesiyor(
                    OcrSatirKontrolu.Sonuc kutu,
                    DateTime beklenenTarih)
                {
                    if (!kutu.EtiketBulundu ||
                        string.IsNullOrWhiteSpace(kutu.OkunanMetin))
                    {
                        return false;
                    }

                    // Örnek: "30 / 1 / 2027" -> "30/1/2027"
                    string okunan = System.Text.RegularExpressions.Regex.Replace(
                        kutu.OkunanMetin.Trim(),
                        @"\s*[/.\-]\s*",
                        "/");

                    string[] bicimler =
                    {
        "d/M/yyyy",
        "dd/MM/yyyy"
    };

                    return DateTime.TryParseExact(
                        okunan,
                        bicimler,
                        System.Globalization.CultureInfo.GetCultureInfo("tr-TR"),
                        System.Globalization.DateTimeStyles.None,
                        out var belgedeOkunanTarih)
                        && belgedeOkunanTarih.Date == beklenenTarih.Date;
                }

                if (!KutudakiTarihEslesiyor(
                        baslangicKutusu,
                        model.StajBaslangicTarihi))
                {
                    elleKontrolEdilecekler.Add(
                        "Staj başlangıç tarihi belgedeki kutuyla doğrulanamadı; " +
                        "yönetici belgeyi kontrol etmeli");
                }

                if (!KutudakiTarihEslesiyor(
                        bitisKutusu,
                        model.StajBitisTarihi))
                {
                    elleKontrolEdilecekler.Add(
                        "Staj bitiş tarihi belgedeki kutuyla doğrulanamadı; " +
                        "yönetici belgeyi kontrol etmeli");
                }

                string okunanGunMetni =
                    gunSayisiKutusu.OkunanMetin.Trim();

                bool gunSayisiEslesiyor =
                    gunSayisiKutusu.EtiketBulundu &&
                    int.TryParse(okunanGunMetni, out int belgedeOkunanGun) &&
                    belgedeOkunanGun == hesaplananGun;

                if (!gunSayisiEslesiyor)
                {
                    elleKontrolEdilecekler.Add(
                        $"Belgedeki staj gün sayısı hesaplanan {hesaplananGun} günle " +
                        "doğrulanamadı; yönetici belgeyi kontrol etmeli");
                }

                // 5. Kurum / Firma Adı Kontrolü (Çapraz Doğrulama)
                if (!string.IsNullOrWhiteSpace(model.KurumAdi))
                {
                    string normKurum = MetinNormallestir(model.KurumAdi);
                    bool kurumVar = normBelge.Contains(normKurum) || tarananMetin.Contains(model.KurumAdi.Trim());

                    if (!kurumVar)
                    {
                        // Kelime bazlı kontrol (örn: ASELSAN A.Ş. yazıldığında ASELSAN kelimesini belgede bulabilmesi için)
                        var kurumKelimeleri = model.KurumAdi.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                        if (kurumKelimeleri.Any(k => k.Length >= 3 && normBelge.Contains(MetinNormallestir(k))))
                        {
                            kurumVar = true;
                        }
                    }

                    if (!kurumVar)
                    {
                        elleKontrolEdilecekler.Add(
     "Kurum / firma adı OCR metninde bulunamadı; belge üzerinde kontrol edilmeli");
                    }
                }
                }
            }

            // Teslime Hazır Olup Olmadığına Karar Verme ve Statü Belirleme
            string belirlenenStatu;
            string raporMesaji;

            if (ogrenci == null)
            {
                return Unauthorized();
            }

            ogrenci.SaglikYardimStatüsü = model.SaglikYardimStatusu.Trim();

            if (uyusmazliklar.Count > 0)
            {
                belirlenenStatu = "Hatali_Eksik";
                raporMesaji =
                    "Form ile kayıtlı öğrenci bilgileri arasında uyuşmazlıklar: " +
                    string.Join("; ", uyusmazliklar) + ".";
            }
            else if (ocrDestekliMi && ocrDurumu == "Basarisiz")
            {
                belirlenenStatu = "Inceleniyor";
                raporMesaji =
                    "OCR teknik bir hata nedeniyle tamamlanamadı. " +
                    "Başvuru yönetici tarafından incelenmelidir.";
            }
            else if (string.IsNullOrWhiteSpace(tarananMetin))
            {
                belirlenenStatu = "Inceleniyor";
                raporMesaji =
                    "Belgeden metin çıkarılamadı. " +
                    "Belgenin okunabilirliği yönetici tarafından incelenmelidir.";
            }
            else
            {
                belirlenenStatu = "Inceleniyor";

                raporMesaji = elleKontrolEdilecekler.Count > 0
                    ? "OCR ön kontrolünde elle incelenecek alanlar: " +
                      string.Join("; ", elleKontrolEdilecekler) + "."
                    : "OCR ön kontrolünde aranan değerler metinde görüldü. " +
                      "Alanların doğru kutuda bulunması ve belge onayları " +
                      "yönetici tarafından incelenmelidir.";
            }

            // Belgeler statik dosya klasorunun disinda tutulur.
            var yuklemeKlasoru = Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "Uploads");
            if (!Directory.Exists(yuklemeKlasoru))
            {
                Directory.CreateDirectory(yuklemeKlasoru);
            }

            var dosyaAdi = Guid.NewGuid().ToString() + "_" + Path.GetFileName(model.BelgeDosyasi.FileName);
            var tamYol = Path.Combine(yuklemeKlasoru, dosyaAdi);

            using (var stream = new FileStream(tamYol, FileMode.Create))
            {
                await model.BelgeDosyasi.CopyToAsync(stream);
            }

            // Başvuruyu veritabanına kaydetme
            var basvuru = new StajBasvuru
            {
                OgrenciId = ogrenciId,
                DosyaAdi = model.BelgeDosyasi.FileName,
                DosyaYolu = "/uploads/" + dosyaAdi,
                DosyaUzantisi = uzanti,
                YuklemeTarihi = DateTime.Now,
                Statu = belirlenenStatu,
                StajBaslangicTarihi = model.StajBaslangicTarihi,
                StajBitisTarihi = model.StajBitisTarihi,
                SecilenHaftalikGunler = string.Join(",", model.SecilenGunler),
                HesaplanmısStajGunSayısı = hesaplananGun,
                raporMesajı = raporMesaji,
                KurumAdi = model.KurumAdi.Trim(),
                KurumAdresi = model.KurumAdresi.Trim(),
                YurtdisiStajMi = model.YurtdisiStajMi,
                DevamEtmedigiGunSayisi = 0,
                OgretimYili = model.OgretimYili.Trim(),
                Yariyil = model.Yariyil.Trim(),
                MuhendisSayisi = model.MuhendisSayisi,
                MuhendisMezuniyetBolumu = model.MuhendisMezuniyetBolumu?.Trim(),
                GoogleFormUrl = string.IsNullOrWhiteSpace(model.GoogleFormUrl)? null: model.GoogleFormUrl.Trim(),
                OcrMetni = ocrDestekliMi ? tarananMetin : null,
                OcrSonucJson = ocrDestekliMi ? ocrKonumJson : null,
                OcrDurumu = ocrDurumu,
                OcrHataMesaji = ocrHataMesaji,
                OcrIslemTarihi = ocrIslemTarihi
            };

            _context.StajBasvurulari.Add(basvuru);
            await _context.SaveChangesAsync();

            string tatilBilgisi = dusulenTatilSayisi > 0 ? $" ({dusulenTatilSayisi} gün resmi tatil hesaptan düşüldü)" : "";

            if (belirlenenStatu == "Hatali_Eksik")
            {
                TempData["Hata"] = $"Belge yüklendi ancak teslime hazır değil! {string.Join(", ", uyusmazliklar)}.";
            }
            else
            {
                TempData["Mesaj"] =
                    $"Belgeniz kaydedildi ve incelemeye alındı. " +
                    $"Hesaplanan staj süresi: {hesaplananGun} iş günü{tatilBilgisi}.";
            }

            return RedirectToAction("Index");
        }

        // Giriş yapan öğrencinin id bilgisini alır
        private int GetCurrentUserId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier);
            return claim != null ? int.Parse(claim.Value) : 0;
        }

        // PDF içindeki sıkıştırılmış akışları ve CMap font tablolarını çözen metot
        private static string PdfMetinCikar(Stream stream)
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                byte[] bytes = ms.ToArray();
                string ascii = System.Text.Encoding.ASCII.GetString(bytes);

                var cmap = new Dictionary<string, char>(StringComparer.OrdinalIgnoreCase);
                var decompressedStreams = new List<string>();

                int pos = 0;
                while (pos < bytes.Length)
                {
                    int streamIndex = ascii.IndexOf("stream", pos, StringComparison.Ordinal);
                    if (streamIndex == -1) break;

                    int dataStart = streamIndex + 6;
                    while (dataStart < bytes.Length && (bytes[dataStart] == 13 || bytes[dataStart] == 10))
                        dataStart++;

                    int endStreamIndex = ascii.IndexOf("endstream", dataStart, StringComparison.Ordinal);
                    if (endStreamIndex == -1) break;

                    int length = endStreamIndex - dataStart;
                    while (length > 0 && (bytes[dataStart + length - 1] == 13 || bytes[dataStart + length - 1] == 10))
                        length--;

                    if (length > 0)
                    {
                        try
                        {
                            int offset = (length > 2 && bytes[dataStart] == 0x78) ? 2 : 0;
                            int count = length - offset;
                            if (count > 4 && offset == 2) count -= 4;

                            using var streamMs = new MemoryStream(bytes, dataStart + offset, count);
                            using var deflate = new System.IO.Compression.DeflateStream(streamMs, System.IO.Compression.CompressionMode.Decompress);
                            using var reader = new StreamReader(deflate, System.Text.Encoding.UTF8);
                            string decompressed = reader.ReadToEnd();
                            decompressedStreams.Add(decompressed);

                            // CMap (ToUnicode) font eşleşmelerini tespit etme
                            if (decompressed.Contains("beginbfrange"))
                            {
                                var rangeMatches = System.Text.RegularExpressions.Regex.Matches(decompressed, @"<([0-9A-Fa-f]{4})>\s+<([0-9A-Fa-f]{4})>\s+\[([^\]]+)\]");
                                foreach (System.Text.RegularExpressions.Match rm in rangeMatches)
                                {
                                    int startCode = Convert.ToInt32(rm.Groups[1].Value, 16);
                                    var targets = System.Text.RegularExpressions.Regex.Matches(rm.Groups[3].Value, @"<([0-9A-Fa-f]{4})>");
                                    for (int k = 0; k < targets.Count; k++)
                                    {
                                        string src = (startCode + k).ToString("X4");
                                        char destChar = (char)Convert.ToInt32(targets[k].Groups[1].Value, 16);
                                        cmap[src] = destChar;
                                    }
                                }
                            }
                        }
                        catch { }
                    }

                    pos = endStreamIndex + 9;
                }

                // Tüm streamlerdeki hem parantezli hem CMap glif kodlu metinleri çıkarma
                foreach (var streamText in decompressedStreams)
                {
                    // Düz metinler: (Metin)
                    var parenMatches = System.Text.RegularExpressions.Regex.Matches(streamText, @"\(([^)]*)\)");
                    foreach (System.Text.RegularExpressions.Match m in parenMatches)
                    {
                        sb.Append(m.Groups[1].Value);
                    }

                    // Font glif kodlu metinler: <000C000D...>
                    var hexMatches = System.Text.RegularExpressions.Regex.Matches(streamText, @"<([0-9A-Fa-f]{4,})>");
                    foreach (System.Text.RegularExpressions.Match hm in hexMatches)
                    {
                        string hex = hm.Groups[1].Value;
                        if (hex.Length % 4 == 0)
                        {
                            for (int c = 0; c < hex.Length; c += 4)
                            {
                                string token = hex.Substring(c, 4);
                                if (cmap.TryGetValue(token, out char ch))
                                {
                                    sb.Append(ch);
                                }
                            }
                        }
                    }
                    sb.Append(' ');
                }
            }
            catch { }
            return sb.ToString();
        }

        // Word 97-2003 (.doc) ikili dosya ve alternatif formatlardan metin çıkarma
        private static string DocMetinCikar(Stream stream)
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                byte[] bytes = ms.ToArray();

                if (bytes.Length == 0) return string.Empty;

                // 1. Dosya aslında ZIP tabanlı DOCX ise (PK\x03\x04 ile başlar)
                if (bytes.Length > 4 && bytes[0] == 0x50 && bytes[1] == 0x4B && bytes[2] == 0x03 && bytes[3] == 0x04)
                {
                    ms.Position = 0;
                    using var archive = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Read);
                    var entry = archive.GetEntry("word/document.xml");
                    if (entry != null)
                    {
                        using var reader = new StreamReader(entry.Open());
                        string xml = reader.ReadToEnd();
                        return System.Text.RegularExpressions.Regex.Replace(xml, "<.*?>", " ");
                    }
                }

                // 2. Word 97-2003 OLE2 (.doc) dosyalarındaki UTF-16LE metin blokları
                string unicodeMetin = System.Text.Encoding.Unicode.GetString(bytes);
                var unicodeKelimeler = System.Text.RegularExpressions.Regex.Matches(unicodeMetin, @"[\p{L}\p{N}\.\:\/\-]{2,}");
                foreach (System.Text.RegularExpressions.Match m in unicodeKelimeler)
                {
                    sb.Append(m.Value).Append(' ');
                }

                // 3. Tek baytlık ANSI (Windows-1254 / Latin-1) ve UTF-8 metin blokları
                string latinMetin = System.Text.Encoding.Latin1.GetString(bytes);
                var latinKelimeler = System.Text.RegularExpressions.Regex.Matches(latinMetin, @"[\p{L}\p{N}\.\:\/\-]{3,}");
                foreach (System.Text.RegularExpressions.Match m in latinKelimeler)
                {
                    sb.Append(m.Value).Append(' ');
                }

                string utf8Metin = System.Text.Encoding.UTF8.GetString(bytes);
                var utf8Kelimeler = System.Text.RegularExpressions.Regex.Matches(utf8Metin, @"[\p{L}\p{N}\.\:\/\-]{3,}");
                foreach (System.Text.RegularExpressions.Match m in utf8Kelimeler)
                {
                    sb.Append(m.Value).Append(' ');
                }
            }
            catch { }
            return sb.ToString();
        }

        // Türkçe karakter ve büyük/küçük harf duyarsız normalizasyon
        private static string MetinNormallestir(string? metin)
        {
            if (string.IsNullOrWhiteSpace(metin)) return string.Empty;
            return metin
                .Replace("İ", "i")
                .Replace("I", "i")
                .Replace("ı", "i")
                .ToLowerInvariant()
                .Replace('ç', 'c')
                .Replace('ğ', 'g')
                .Replace('ö', 'o')
                .Replace('ş', 's')
                .Replace('ü', 'u')
                .Replace(" ", "")
                .Replace("-", "")
                .Replace(".", "");
        }
    }
}

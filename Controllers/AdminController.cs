using Lab3_proje.Data;
using Lab3_proje.Models.Entities;
using Lab3_proje.Models.ViewModels;
using Lab3_proje.Services;
using Lab3_proje.Services.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Lab3_proje.Controllers
{
    // Sadece admin rolü olanlar girebilir
    [Authorize(Roles = "ROLE_ADMIN")]
    public class AdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly GoogleFormServisi _googleFormServisi;

        // constructor metot
        public AdminController(AppDbContext context,GoogleFormServisi googleFormServisi)
        {
            _context = context;
            _googleFormServisi = googleFormServisi;
        }

        // Tüm staj başvurularını listeler ve gelişmiş filtreler uygular (PDF 4.2 & Final)
        public async Task<IActionResult> Index(
            string? arama,
            string? statuFiltre,
            string? bolumFiltre,
            string? dosyaTuru,
            string? googleFormFiltre,
            DateTime? baslangicTarihi,
            DateTime? bitisTarihi)
        {
            var tumBasvurular = await _context.StajBasvurulari
                .Include(b => b.Ogrenci)
                .OrderByDescending(b => b.YuklemeTarihi)
                .ToListAsync();

            // Özet istatistikler ve bölüm filtresi seçenekleri
            ViewBag.ToplamSayi = tumBasvurular.Count;
            ViewBag.OnaylananSayi = tumBasvurular.Count(b => b.Statu == "Onaylandi");
            ViewBag.TamamlananSayi = tumBasvurular.Count(b => b.Statu == "Tamamlandi");
            ViewBag.HataliSayi = tumBasvurular.Count(b => b.Statu == "Hatali_Eksik");
            ViewBag.GoogleFormGonderilenSayi = tumBasvurular.Count(b => b.GoogleFormGonderildiMi);
            ViewBag.Bolumler = tumBasvurular
                .Select(b => b.Ogrenci?.OkuduguBolum?.Trim())
                .Where(b => !string.IsNullOrWhiteSpace(b))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(b => b)
                .ToList();

            IEnumerable<StajBasvuru> filtrelenmis = tumBasvurular;

            // Statü filtresi
            if (!string.IsNullOrWhiteSpace(statuFiltre))
            {
                filtrelenmis = filtrelenmis.Where(b => b.Statu == statuFiltre);
            }

            // Bölüm filtresi
            if (!string.IsNullOrWhiteSpace(bolumFiltre))
            {
                filtrelenmis = filtrelenmis.Where(b =>
                    string.Equals(b.Ogrenci?.OkuduguBolum?.Trim(), bolumFiltre.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            // Dosya uzantısı filtresi (.pdf, .docx, .doc, .jpg, .png)
            if (!string.IsNullOrWhiteSpace(dosyaTuru))
            {
                string tur = dosyaTuru.Trim().ToLowerInvariant();
                if (tur == "gorsel")
                {
                    filtrelenmis = filtrelenmis.Where(b =>
                        b.DosyaUzantisi == ".jpg" || b.DosyaUzantisi == ".jpeg" || b.DosyaUzantisi == ".png");
                }
                else if (tur == "word")
                {
                    filtrelenmis = filtrelenmis.Where(b =>
                        b.DosyaUzantisi == ".doc" || b.DosyaUzantisi == ".docx");
                }
                else
                {
                    filtrelenmis = filtrelenmis.Where(b =>
                        string.Equals(b.DosyaUzantisi, tur, StringComparison.OrdinalIgnoreCase));
                }
            }

            // Google Form gönderim durumu filtresi
            if (!string.IsNullOrWhiteSpace(googleFormFiltre))
            {
                if (googleFormFiltre == "gonderildi")
                    filtrelenmis = filtrelenmis.Where(b => b.GoogleFormGonderildiMi);
                else if (googleFormFiltre == "bekliyor")
                    filtrelenmis = filtrelenmis.Where(b => !b.GoogleFormGonderildiMi && !string.IsNullOrWhiteSpace(b.GoogleFormUrl));
                else if (googleFormFiltre == "yok")
                    filtrelenmis = filtrelenmis.Where(b => string.IsNullOrWhiteSpace(b.GoogleFormUrl));
            }

            // Yükleme tarihi aralığı filtresi
            if (baslangicTarihi.HasValue)
            {
                filtrelenmis = filtrelenmis.Where(b => b.YuklemeTarihi.Date >= baslangicTarihi.Value.Date);
            }
            if (bitisTarihi.HasValue)
            {
                filtrelenmis = filtrelenmis.Where(b => b.YuklemeTarihi.Date <= bitisTarihi.Value.Date);
            }

            // İsim, öğrenci no, kurum adı ve dosya adında Türkçe büyük/küçük harf duyarsız arama
            if (!string.IsNullOrWhiteSpace(arama))
            {
                var arananMetin = arama.Trim();
                var turkceKarsilastirma =
                    System.Globalization.CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

                filtrelenmis = filtrelenmis.Where(b =>
                    turkceKarsilastirma.IndexOf(b.Ogrenci?.Name ?? string.Empty, arananMetin, System.Globalization.CompareOptions.IgnoreCase) >= 0 ||
                    turkceKarsilastirma.IndexOf(b.Ogrenci?.OgrenciNo ?? string.Empty, arananMetin, System.Globalization.CompareOptions.IgnoreCase) >= 0 ||
                    turkceKarsilastirma.IndexOf(b.Ogrenci?.UserName ?? string.Empty, arananMetin, System.Globalization.CompareOptions.IgnoreCase) >= 0 ||
                    turkceKarsilastirma.IndexOf(b.KurumAdi ?? string.Empty, arananMetin, System.Globalization.CompareOptions.IgnoreCase) >= 0 ||
                    turkceKarsilastirma.IndexOf(b.DosyaAdi ?? string.Empty, arananMetin, System.Globalization.CompareOptions.IgnoreCase) >= 0
                );
            }

            return View(filtrelenmis.ToList());
        }

        // Tamamlanan ve onaylanan belgeleri ayrı sayfada listeler
        public async Task<IActionResult> Tamamlananlar()
        {
            var liste = await _context.StajBasvurulari
                .Include(b => b.Ogrenci)
                .Where(b => b.Statu == "Tamamlandi")
                .OrderByDescending(b => b.YuklemeTarihi)
                .ToListAsync();

            return View(liste);
        }

        [HttpGet]
        public async Task<IActionResult> BasvuruRaporu(int id)
        {
            var basvuru = await _context.StajBasvurulari
                .Include(b => b.Ogrenci)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (basvuru == null)
            {
                return NotFound();
            }

            return View(basvuru);
        }

        // Tek bir tamamlanmış başvuru için resmî MF-OGR-EK-17 önizleme / yazdırma sayfası
        [HttpGet]
        public async Task<IActionResult> Ek17(int id)
        {
            var basvuru = await _context.StajBasvurulari
                .Include(b => b.Ogrenci)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (basvuru == null)
            {
                return NotFound();
            }

            if (basvuru.Statu != "Tamamlandi")
            {
                TempData["Hata"] = "Ek-17 belgesi yalnızca 'Tamamlandı' statüsündeki başvurular için oluşturulabilir.";
                return RedirectToAction(nameof(Tamamlananlar));
            }

            var belgeModeli = Ek17Servisi.BelgeModeliOlustur(new[] { basvuru }, User.Identity?.Name, id);
            return View(belgeModeli);
        }

        // Tüm tamamlanmış başvuruları tek bir resmî MF-OGR-EK-17 listesinde toplu oluşturur
        [HttpGet]
        public async Task<IActionResult> Ek17Toplu()
        {
            var tamamlananlar = await _context.StajBasvurulari
                .Include(b => b.Ogrenci)
                .Where(b => b.Statu == "Tamamlandi")
                .OrderBy(b => b.Ogrenci!.Name)
                .ToListAsync();

            if (!tamamlananlar.Any())
            {
                TempData["Hata"] = "Toplu Ek-17 oluşturmak için en az bir 'Tamamlandı' başvuru olmalıdır.";
                return RedirectToAction(nameof(Tamamlananlar));
            }

            var belgeModeli = Ek17Servisi.BelgeModeliOlustur(tamamlananlar, User.Identity?.Name, null);
            return View("Ek17", belgeModeli);
        }

        // Resmî MF-OGR-EK-17 dosyasını Excel'de açılabilir CSV olarak indirir (tekil veya toplu)
        [HttpGet]
        public async Task<IActionResult> Ek17CsvIndir(int? id)
        {
            List<StajBasvuru> liste;
            string dosyaAdi;

            if (id.HasValue)
            {
                var basvuru = await _context.StajBasvurulari
                    .Include(b => b.Ogrenci)
                    .FirstOrDefaultAsync(b => b.Id == id.Value && b.Statu == "Tamamlandi");

                if (basvuru == null)
                {
                    TempData["Hata"] = "Tamamlanmış başvuru bulunamadı.";
                    return RedirectToAction(nameof(Tamamlananlar));
                }

                liste = new List<StajBasvuru> { basvuru };
                string ogrNo = !string.IsNullOrWhiteSpace(basvuru.Ogrenci?.OgrenciNo) ? basvuru.Ogrenci.OgrenciNo : basvuru.Id.ToString();
                dosyaAdi = $"MF-OGR-EK-17_{ogrNo}.csv";
            }
            else
            {
                liste = await _context.StajBasvurulari
                    .Include(b => b.Ogrenci)
                    .Where(b => b.Statu == "Tamamlandi")
                    .OrderBy(b => b.Ogrenci!.Name)
                    .ToListAsync();

                if (!liste.Any())
                {
                    TempData["Hata"] = "İndirilecek tamamlanmış başvuru bulunmuyor.";
                    return RedirectToAction(nameof(Tamamlananlar));
                }

                dosyaAdi = $"MF-OGR-EK-17_Toplu_{DateTime.Today:yyyyMMdd}.csv";
            }

            var model = Ek17Servisi.BelgeModeliOlustur(liste, User.Identity?.Name, id);
            var bytes = Ek17Servisi.CsvUret(model);
            return File(bytes, "text/csv; charset=utf-8", dosyaAdi);
        }

        // Başvuru raporu ekranından Google Form gönderimini manuel / tekrar tetikler
        [HttpPost]
        public async Task<IActionResult> GoogleFormTekrarGonder(int id)
        {
            var basvuru = await _context.StajBasvurulari
                .Include(b => b.Ogrenci)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (basvuru == null)
            {
                return NotFound();
            }

            if (string.IsNullOrWhiteSpace(basvuru.GoogleFormUrl))
            {
                TempData["Hata"] = "Bu başvuruda kayıtlı bir Google Form URL'si bulunmuyor.";
                return RedirectToAction(nameof(BasvuruRaporu), new { id });
            }

            var sonuc = await _googleFormServisi.FormaGonderAsync(basvuru);
            basvuru.GoogleFormGonderildiMi = sonuc.Basarili;
            basvuru.GoogleFormGonderimTarihi = sonuc.Basarili ? DateTime.Now : null;
            basvuru.GoogleFormHataMesaji = sonuc.Basarili ? null : sonuc.Mesaj;
            await _context.SaveChangesAsync();

            if (sonuc.Basarili)
                TempData["Basari"] = sonuc.Mesaj;
            else
                TempData["Hata"] = sonuc.Mesaj;

            return RedirectToAction(nameof(BasvuruRaporu), new { id });
        }


        // Test veri seti yükleme ekranını açar
        [HttpGet]
        public IActionResult VeriSetiYukle()
        {
            return View(new VeriSetiYukleViewModel());
        }

        // CSV formatındaki öğrenci listesini okur ve veritabanına ekler
        // CSV formatındaki 12 sütunlu öğrenci listesini okur ve veritabanına ekler
        [HttpPost]
        public async Task<IActionResult> VeriSetiYukle(VeriSetiYukleViewModel model)
        {
            if (!ModelState.IsValid || model.VeriDosyasi == null)
            {
                ModelState.AddModelError("", "Lütfen bir CSV dosyası seçin.");
                return View(model);
            }

            try
            {
                using (var reader = new StreamReader(model.VeriDosyasi.OpenReadStream()))
                {
                    // Başlık satırını atla
                    var baslik = await reader.ReadLineAsync();

                    while (!reader.EndOfStream)
                    {
                        var satir = await reader.ReadLineAsync();
                        if (string.IsNullOrWhiteSpace(satir)) continue;

                        // Hem virgül hem noktalı virgül desteği
                        var sutunlar = satir.Split(';');
                        if (sutunlar.Length < 7)
                        {
                            sutunlar = satir.Split(',');
                        }

                        // 12 Sütunlu Tam Şartname Formatı
                        if (sutunlar.Length >= 12)
                        {
                            var adSoyad = sutunlar[0].Trim();
                            var tc = sutunlar[1].Trim();
                            var uyruk = sutunlar[2].Trim();
                            var ogrNo = sutunlar[3].Trim();
                            DateTime.TryParse(sutunlar[4].Trim(), out var dogumTarihi);
                            var adres = sutunlar[5].Trim();
                            var bolum = sutunlar[6].Trim();
                            var teslimYili = sutunlar[7].Trim();
                            int.TryParse(sutunlar[8].Trim(), out var oncekiStajGunu);
                            var email = sutunlar[9].Trim();
                            var tel = sutunlar[10].Trim();
                            var saglik = sutunlar[11].Trim();

                            // TC Kimlik ve Yabancı Uyruk Kontrolü
                            KuralKontrolcu kimlikKontrolcu = new TCKimlikKontrolcu();
                            if (!kimlikKontrolcu.KontrolEt($"{tc}|{uyruk}", out _))
                            {
                                continue;
                            }

                            // Aynı e-posta veya öğrenci no yoksa ekle (büyük/küçük harf duyarsız)
                            string normEmail12 = email.ToLower();
                            string normOgrNo12 = ogrNo.ToLower();
                            if (!_context.Ogrenciler.Any(u => u.Email.ToLower() == normEmail12 || u.UserName.ToLower() == normOgrNo12))
                            {
                                var yeniOgrenci = new Ogrenci
                                {
                                    Name = adSoyad,
                                    UserName = ogrNo,
                                    Email = email,
                                    Role = "ROLE_STUDENT",
                                    TCKimlik = tc,
                                    Uyruk = uyruk,
                                    OgrenciNo = ogrNo,
                                    DogumTarihi = dogumTarihi,
                                    IkametgahAdresi = adres,
                                    OkuduguBolum = bolum,
                                    BelgeTeslimYili = string.IsNullOrWhiteSpace(teslimYili) ? "2025-2026" : teslimYili,
                                    OncekiStajGünSayisi = oncekiStajGunu,
                                    TelefonNumarası = tel,
                                    SaglikYardimStatüsü = saglik
                                };
                                yeniOgrenci.SifreyiHashle("Ogrenci123!");

                                _context.Ogrenciler.Add(yeniOgrenci);
                            }
                        }
                        // 7 Sütunlu Basit Format (Geriye Dönük Uyumluluk)
                        else if (sutunlar.Length >= 7)
                        {
                            var adSoyad = sutunlar[0].Trim();
                            var tc = sutunlar[1].Trim();
                            var uyruk = sutunlar[2].Trim();
                            var ogrNo = sutunlar[3].Trim();
                            var bolum = sutunlar[4].Trim();
                            var tel = sutunlar[5].Trim();
                            var email = sutunlar[6].Trim();

                            string normEmail7 = email.ToLower();
                            string normOgrNo7 = ogrNo.ToLower();
                            if (!_context.Ogrenciler.Any(u => u.Email.ToLower() == normEmail7 || u.UserName.ToLower() == normOgrNo7))
                            {
                                var yeniOgrenci = new Ogrenci
                                {
                                    Name = adSoyad,
                                    UserName = ogrNo,
                                    Email = email,
                                    Role = "ROLE_STUDENT",
                                    TCKimlik = tc,
                                    Uyruk = uyruk,
                                    OgrenciNo = ogrNo,
                                    OkuduguBolum = bolum,
                                    TelefonNumarası = tel
                                };
                                yeniOgrenci.SifreyiHashle("Ogrenci123!");

                                _context.Ogrenciler.Add(yeniOgrenci);
                            }
                        }
                    }
                    await _context.SaveChangesAsync();
                }

                TempData["Basari"] = "Öğrenci veri seti başarıyla içe aktarıldı.";
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Dosya okunurken bir hata oluştu: " + ex.Message);
                return View(model);
            }
        }
        // Admin in başvuru durumunu değiştirmesini sağlar
        [HttpPost]
        public async Task<IActionResult> StatuGuncelle(int id, string yeniStatu)
        {
            var basvuru = await _context.StajBasvurulari
                .Include(b => b.Ogrenci)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (basvuru == null)
            {
                TempData["Hata"] = "Başvuru bulunamadı.";
                return RedirectToAction("Index");
            }

            basvuru.Statu = yeniStatu;

            // Belge "Tamamlandi" statüsüne geçtiğinde Google Form'a otomatik kaydet (PDF 4.6)
            if (yeniStatu == "Tamamlandi" && !basvuru.GoogleFormGonderildiMi && !string.IsNullOrWhiteSpace(basvuru.GoogleFormUrl))
            {
                var sonuc = await _googleFormServisi.FormaGonderAsync(basvuru);
                basvuru.GoogleFormGonderildiMi = sonuc.Basarili;
                basvuru.GoogleFormGonderimTarihi = sonuc.Basarili ? DateTime.Now : null;
                basvuru.GoogleFormHataMesaji = sonuc.Basarili ? null : sonuc.Mesaj;

                if (sonuc.Basarili)
                {
                    TempData["Basari"] = $"Başvuru 'Tamamlandı' yapıldı ve bilgiler Google Form'a otomatik gönderildi!";
                }
                else
                {
                    TempData["Hata"] = $"Başvuru 'Tamamlandı' yapıldı ancak Google Form gönderilemedi: {sonuc.Mesaj}";
                }
            }
            else
            {
                TempData["Basari"] = $"Başvuru durumu '{yeniStatu}' olarak güncellendi.";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction("Index");
        }

        // Admin in bir başvuruyu ve sunucudaki dosyasını silmesini sağlar
        [HttpPost]
        public async Task<IActionResult> BasvuruSil(int id)
        {
            var basvuru = await _context.StajBasvurulari.FindAsync(id);
            if (basvuru == null)
            {
                TempData["Hata"] = "Silinecek başvuru bulunamadı.";
                return RedirectToAction("Index");
            }

            // Sunucudaki fiziksel dosyayı sil
            if (!string.IsNullOrEmpty(basvuru.DosyaYolu))
            {
                var fizikselYol = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", basvuru.DosyaYolu.TrimStart('/'));
                if (System.IO.File.Exists(fizikselYol))
                {
                    System.IO.File.Delete(fizikselYol);
                }
            }

            _context.StajBasvurulari.Remove(basvuru);
            await _context.SaveChangesAsync();

            TempData["Basari"] = "Staj başvurusu ve dosyası başarıyla silindi.";
            return RedirectToAction("Index");
        }
    }
}


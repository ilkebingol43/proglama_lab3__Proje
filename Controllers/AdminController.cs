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

        // Tüm staj başvurularını listeler ve filtreler
        public async Task<IActionResult> Index(string? arama, string? statuFiltre)
        {
            var sorgu = _context.StajBasvurulari
                .Include(b => b.Ogrenci)
                .AsQueryable();

            // Durum filtresini veritabanında uygula.
            if (!string.IsNullOrWhiteSpace(statuFiltre))
            {
                sorgu = sorgu.Where(b => b.Statu == statuFiltre);
            }

            var basvurular = await sorgu
                .OrderByDescending(b => b.YuklemeTarihi)
                .ToListAsync();

            // İsim ve dosya adında Türkçe büyük/küçük harf duyarsız arama.
            if (!string.IsNullOrWhiteSpace(arama))
            {
                var arananMetin = arama.Trim();

                var turkceKarsilastirma =
                    System.Globalization.CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

                basvurular = basvurular
                    .Where(b =>
                        turkceKarsilastirma.IndexOf(
                            b.Ogrenci?.Name ?? string.Empty,
                            arananMetin,
                            System.Globalization.CompareOptions.IgnoreCase
                        ) >= 0
                        ||
                        turkceKarsilastirma.IndexOf(
                            b.DosyaAdi ?? string.Empty,
                            arananMetin,
                            System.Globalization.CompareOptions.IgnoreCase
                        ) >= 0
                    )
                    .ToList();
            }

            return View(basvurular);
        }

        // Tamamlanan ve onaylanan belgeleri ayrı sayfada listeler
        public async Task<IActionResult> Tamamlananlar()
        {
            var liste = await _context.StajBasvurulari
                .Include(b => b.Ogrenci)
                .Where(b => b.Statu == "Tamamlandi")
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
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OnayIncelemesiKaydet(
    int id,
    bool? isverenImzasi,
    bool? isyeriKasesi,
    bool? ogrenciImzasi,
    bool? danismanImzasi)
        {
            var basvuru = await _context.StajBasvurulari
                .FirstOrDefaultAsync(b => b.Id == id);

            if (basvuru == null)
            {
                return NotFound();
            }

            basvuru.IsverenImzasiVarMi = isverenImzasi;
            basvuru.IsyeriKasesiVarMi = isyeriKasesi;
            basvuru.OgrenciImzasiVarMi = ogrenciImzasi;
            basvuru.DanismanImzasiVarMi = danismanImzasi;
            basvuru.OnayIncelemeTarihi = DateTime.Now;

            await _context.SaveChangesAsync();

            TempData["Basari"] = "İmza ve kaşe incelemesi kaydedildi.";

            return RedirectToAction(nameof(BasvuruRaporu), new { id });
        }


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
                TempData["Hata"] =
                    "Belge yalnızca tamamlanan başvurular için oluşturulabilir.";

                return RedirectToAction(nameof(Tamamlananlar));
            }

            return View(basvuru);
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


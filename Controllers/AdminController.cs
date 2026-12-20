using Lab3_proje.Data;
using Lab3_proje.Models.Entities;
using Lab3_proje.Models.ViewModels;
using Lab3_proje.Services;
using Lab3_proje.Services.Validation;
using Lab3_proje.Services.Ocr;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;

namespace Lab3_proje.Controllers
{
    // Sadece admin rolü olanlar girebilir
    [Authorize(Roles = "ROLE_ADMIN")]
    public class AdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly GoogleFormServisi _googleFormServisi;
        private readonly IWebHostEnvironment _ortam;

        // constructor metot
        public AdminController(AppDbContext context, GoogleFormServisi googleFormServisi,
            IWebHostEnvironment ortam)
        {
            _context = context;
            _googleFormServisi = googleFormServisi;
            _ortam = ortam;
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
                            b.Ogrenci?.OgrenciNo ?? string.Empty,
                            arananMetin,
                            System.Globalization.CompareOptions.IgnoreCase
                        ) >= 0
                        ||
                        turkceKarsilastirma.IndexOf(
                            b.Ogrenci?.UserName ?? string.Empty,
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

            var dosyaYolu = BelgeDeposu.KayitliDosyaYolu(
                _ortam.ContentRootPath, basvuru.DosyaYolu);
            if (dosyaYolu == null)
            {
                ViewBag.OnayAnalizMesaji = "Belge dosyası depoda bulunamadı. Belgeyi yeniden yükleyin.";
            }
            else if (string.IsNullOrWhiteSpace(basvuru.OcrSonucJson))
            {
                ViewBag.OnayAnalizMesaji = "Bu başvuruda OCR konum bilgisi bulunmuyor.";
            }
            else
            {
                var dosyaBilgisi = new FileInfo(dosyaYolu);
                if (dosyaBilgisi.Length <= 5 * 1024 * 1024)
                {
                    var icerik = await System.IO.File.ReadAllBytesAsync(dosyaYolu);
                    ViewBag.OnayOnerisi = Ek16OnayGoruntuKontrolu.Incele(
                        icerik, basvuru.DosyaUzantisi, basvuru.OcrSonucJson);
                    if (ViewBag.OnayOnerisi == null)
                        ViewBag.OnayAnalizMesaji = "Görüntü veya Ek-16 yerleşimi doğrulanamadı. Alanları elle inceleyin.";
                }
                else ViewBag.OnayAnalizMesaji = "Dosya görüntü analizi boyut sınırını aşıyor.";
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
        public IActionResult Ek17()
        {
            return RedirectToAction(nameof(Tamamlananlar));
        }

        [HttpGet]
        public async Task<IActionResult> Ek17Excel(
    string ogretimYili,
    string yariyil,
    int sayfa = 1)
        {
            if (sayfa < 1 ||
                string.IsNullOrWhiteSpace(ogretimYili) ||
                string.IsNullOrWhiteSpace(yariyil))
            {
                return BadRequest();
            }

            const int satirSayisi = 17;

            var basvurular = await _context.StajBasvurulari
                .Include(b => b.Ogrenci)
                .Where(b =>
                    b.Statu == "Tamamlandi" &&
                    b.OgretimYili == ogretimYili &&
                    b.Yariyil == yariyil)
                .OrderBy(b => b.Ogrenci != null
                    ? b.Ogrenci.Name
                    : "")
                .ThenBy(b => b.Id)
                .Skip((sayfa - 1) * satirSayisi)
                .Take(satirSayisi)
                .ToListAsync();

            if (basvurular.Count == 0)
            {
                TempData["Hata"] = "EK-17 için tamamlanan başvuru bulunamadı.";
                return RedirectToAction(nameof(Tamamlananlar));
            }

            var eksikKayitlar = basvurular
    .Where(b =>
        !int.TryParse(b.Ogrenci?.SaglikYardimStatüsü, out int saglikNo) ||
        saglikNo < 1 || saglikNo > 6 ||
        !b.YurtdisiStajMi.HasValue ||
        string.IsNullOrWhiteSpace(b.KurumAdi) ||
        string.IsNullOrWhiteSpace(b.KurumAdresi))
    .Select(b => b.Id)
    .ToList();

            if (eksikKayitlar.Count > 0)
            {
                TempData["Hata"] =
                    "EK-17 bilgileri eksik başvuru numaraları: " +
                    string.Join(", ", eksikKayitlar) +
                    ". Önce 'EK-17 bilgileri' ekranından tamamlayın.";

                return RedirectToAction(nameof(Tamamlananlar));
            }

            var sablonYolu = Path.Combine(
                Directory.GetCurrentDirectory(),
                "Templates",
                "Ek17.xlsx");

            if (!System.IO.File.Exists(sablonYolu))
            {
                TempData["Hata"] = "EK-17 Excel şablonu Templates/Ek17.xlsx konumunda bulunamadı.";
                return RedirectToAction(nameof(Tamamlananlar));
            }

            using var kitap = new XLWorkbook(sablonYolu);
            var sayfa1 = kitap.Worksheet("Ek17 Formu");

            var bolum = basvurular[0].Ogrenci?.OkuduguBolum;
            sayfa1.Cell("B2").Value =
                $"KOCAELİ ÜNİVERSİTESİ {bolum ?? "........"} BÖLÜMÜ";

            sayfa1.Cell("B3").Value =
                $"{ogretimYili} {yariyil} EĞİTİM ÖĞRETİM DÖNEMİ STAJ BAŞVURU LİSTESİ";

            for (int i = 0; i < basvurular.Count; i++)
            {
                var basvuru = basvurular[i];
                var ogrenci = basvuru.Ogrenci;
                int satir = 6 + i;

                var adSoyad = (ogrenci?.Name ?? "").Trim();
                int sonBosluk = adSoyad.LastIndexOf(' ');
                string ad = sonBosluk >= 0
                    ? adSoyad[..sonBosluk]
                    : adSoyad;
                string soyad = sonBosluk >= 0
                    ? adSoyad[(sonBosluk + 1)..]
                    : "";

                sayfa1.Cell(satir, 2).Value =
                    (sayfa - 1) * satirSayisi + i + 1;
                sayfa1.Cell(satir, 3).Value = ad;
                sayfa1.Cell(satir, 4).Value = soyad;

                var tcVeUyruk = ogrenci?.TCKimlik ?? "";
                if (ogrenci?.Uyruk != null &&
                    ogrenci.Uyruk != "TC" &&
                    ogrenci.Uyruk != "T.C.")
                {
                    tcVeUyruk += " / " + ogrenci.Uyruk;
                }

                sayfa1.Cell(satir, 5).Value = tcVeUyruk;

                if (ogrenci != null &&
                    ogrenci.DogumTarihi != DateTime.MinValue)
                {
                    sayfa1.Cell(satir, 6).Value =
                        ogrenci.DogumTarihi;
                    sayfa1.Cell(satir, 6).Style.NumberFormat.Format =
                        "dd.MM.yyyy";
                }

                if (int.TryParse(
                        ogrenci?.SaglikYardimStatüsü,
                        out int saglikNo) &&
                    saglikNo >= 1 &&
                    saglikNo <= 6)
                {
                    sayfa1.Cell(satir, 7).Value = saglikNo;
                    sayfa1.Cell(satir, 7).Style.NumberFormat.Format = "0";
                }

                sayfa1.Cell(satir, 8).Value =
                    basvuru.StajBaslangicTarihi;
                sayfa1.Cell(satir, 9).Value =
                    basvuru.StajBitisTarihi;
                sayfa1.Cell(satir, 8).Style.NumberFormat.Format =
                    "dd.MM.yyyy";
                sayfa1.Cell(satir, 9).Style.NumberFormat.Format =
                    "dd.MM.yyyy";
                sayfa1.Column(8).Width = 16; // Başlangıç tarihi
                sayfa1.Column(9).Width = 16; // Bitiş tarihi

                sayfa1.Cell(satir, 10).Value =
                    basvuru.HesaplanmısStajGunSayısı;

                sayfa1.Cell(satir, 11).Value =
                    basvuru.DevamEtmedigiGunSayisi ?? 0;

                if (basvuru.YurtdisiStajMi.HasValue)
                {
                    sayfa1.Cell(satir, 12).Value =
                        basvuru.YurtdisiStajMi.Value ? "E" : "H";
                }

                sayfa1.Cell(satir, 13).Value =
                    string.IsNullOrWhiteSpace(basvuru.KurumAdresi)
                        ? basvuru.KurumAdi
                        : basvuru.KurumAdi + Environment.NewLine +
                          basvuru.KurumAdresi;
                sayfa1.Cell(satir, 13).Style.Alignment.WrapText = true;
            }

            using var cikti = new MemoryStream();
            kitap.SaveAs(cikti);

            return File(
                cikti.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "Ek17.xlsx");
        }

        [HttpGet]
        public async Task<IActionResult> Ek17Bilgileri(int id)
        {
            var basvuru = await _context.StajBasvurulari
                .Include(b => b.Ogrenci)
                .FirstOrDefaultAsync(b => b.Id == id && b.Statu == "Tamamlandi");

            return basvuru == null ? NotFound() : View(basvuru);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ek17BilgileriKaydet(
            int id,
            int? saglikNo,
            int? devamEtmedigiGunSayisi,
            bool? yurtdisiStajMi,
            string? kurumAdi,
            string? kurumAdresi)
        {
            var basvuru = await _context.StajBasvurulari
                .Include(b => b.Ogrenci)
                .FirstOrDefaultAsync(b => b.Id == id && b.Statu == "Tamamlandi");

            if (basvuru == null || basvuru.Ogrenci == null)
                return NotFound();

            var hatalar = new List<string>();

            if (!saglikNo.HasValue || saglikNo.Value < 1 || saglikNo.Value > 6)
                hatalar.Add("Sağlık statüsünü EK-16'ya göre 1–6 arasından seçin");

            if (!devamEtmedigiGunSayisi.HasValue ||
                devamEtmedigiGunSayisi.Value < 0 ||
                devamEtmedigiGunSayisi.Value > basvuru.HesaplanmısStajGunSayısı)
                hatalar.Add("Devam edilmeyen gün sayısını kontrol edin");

            if (!yurtdisiStajMi.HasValue)
                hatalar.Add("Yurtdışı stajı seçimini yapın");

            if (string.IsNullOrWhiteSpace(kurumAdi) ||
                string.IsNullOrWhiteSpace(kurumAdresi))
                hatalar.Add("İşletme adını ve adresini doldurun");

            if (hatalar.Count > 0)
            {
                TempData["Hata"] = string.Join("; ", hatalar) + ".";
                return RedirectToAction(nameof(Ek17Bilgileri), new { id });
            }

            basvuru.Ogrenci.SaglikYardimStatüsü = saglikNo!.Value.ToString();
            basvuru.DevamEtmedigiGunSayisi = devamEtmedigiGunSayisi;
            basvuru.YurtdisiStajMi = yurtdisiStajMi;
            basvuru.KurumAdi = kurumAdi!.Trim();
            basvuru.KurumAdresi = kurumAdresi!.Trim();

            await _context.SaveChangesAsync();

            TempData["Basari"] = "EK-17 bilgileri kaydedildi.";
            return RedirectToAction(nameof(Ek17Bilgileri), new { id });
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
                int eklenenSayisi = 0;
                int mevcutAtlananSayisi = 0;
                int gecersizAtlananSayisi = 0;
                var eklenenEmailler = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var eklenenOgrNolar = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                using (var reader = new StreamReader(model.VeriDosyasi.OpenReadStream()))
                {
                    // Başlık satırını atla
                    await reader.ReadLineAsync();

                    string? satir;
                    while ((satir = await reader.ReadLineAsync()) != null)
                    {
                        if (string.IsNullOrWhiteSpace(satir)) continue;

                        // Tırnak içi virgülleri koruyarak noktalı virgül veya virgülle ayır
                        var sutunlar = CsvSatirBol(satir, ';');
                        if (sutunlar.Length < 7)
                        {
                            sutunlar = CsvSatirBol(satir, ',');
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
                            var tel = TelefonKontrolcu.TryNormalize(sutunlar[10].Trim(), out var normTel12)
                                ? normTel12
                                : sutunlar[10].Trim();
                            var saglik = sutunlar[11].Trim();

                            // TC Kimlik ve Yabancı Uyruk Kontrolü
                            KuralKontrolcu kimlikKontrolcu = new TCKimlikKontrolcu();
                            if (!kimlikKontrolcu.KontrolEt($"{tc}|{uyruk}", out _))
                            {
                                gecersizAtlananSayisi++;
                                continue;
                            }

                            // Aynı e-posta veya öğrenci no yoksa ekle (büyük/küçük harf duyarsız)
                            string normEmail12 = email.ToLower();
                            string normOgrNo12 = ogrNo.ToLower();
                            if (!eklenenEmailler.Contains(normEmail12) &&
                                !eklenenOgrNolar.Contains(normOgrNo12) &&
                                !_context.Ogrenciler.Any(u => u.Email.ToLower() == normEmail12 || u.UserName.ToLower() == normOgrNo12))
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
                                eklenenEmailler.Add(normEmail12);
                                eklenenOgrNolar.Add(normOgrNo12);
                                eklenenSayisi++;
                            }
                            else
                            {
                                mevcutAtlananSayisi++;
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
                            var tel = TelefonKontrolcu.TryNormalize(sutunlar[5].Trim(), out var normTel7)
                                ? normTel7
                                : sutunlar[5].Trim();
                            var email = sutunlar[6].Trim();

                            KuralKontrolcu kimlikKontrolcu = new TCKimlikKontrolcu();
                            if (!kimlikKontrolcu.KontrolEt($"{tc}|{uyruk}", out _))
                            {
                                gecersizAtlananSayisi++;
                                continue;
                            }

                            string normEmail7 = email.ToLower();
                            string normOgrNo7 = ogrNo.ToLower();
                            if (!eklenenEmailler.Contains(normEmail7) &&
                                !eklenenOgrNolar.Contains(normOgrNo7) &&
                                !_context.Ogrenciler.Any(u => u.Email.ToLower() == normEmail7 || u.UserName.ToLower() == normOgrNo7))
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
                                eklenenEmailler.Add(normEmail7);
                                eklenenOgrNolar.Add(normOgrNo7);
                                eklenenSayisi++;
                            }
                            else
                            {
                                mevcutAtlananSayisi++;
                            }
                        }
                        else
                        {
                            gecersizAtlananSayisi++;
                        }
                    }
                    await _context.SaveChangesAsync();
                }

                if (eklenenSayisi > 0)
                {
                    TempData["Basari"] = $"Veri seti aktarıldı: {eklenenSayisi} yeni öğrenci eklendi" +
                        (mevcutAtlananSayisi > 0 ? $", {mevcutAtlananSayisi} kayıt zaten mevcut olduğu için atlandı" : "") +
                        (gecersizAtlananSayisi > 0 ? $", {gecersizAtlananSayisi} geçersiz satır atlandı" : "") + ".";
                }
                else
                {
                    TempData["Hata"] = $"Yeni öğrenci eklenmedi ({mevcutAtlananSayisi} zaten kayıtlı, {gecersizAtlananSayisi} geçersiz satır). CSV formatını kontrol edin.";
                }

                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Dosya okunurken bir hata oluştu: " + ex.Message);
                return View(model);
            }
        }

        // Tırnak ("...") içindeki ayırıcıları bölmeden CSV satırını sütunlara ayırır
        private static string[] CsvSatirBol(string satir, char ayirici)
        {
            var sonuc = new List<string>();
            var hucre = new System.Text.StringBuilder();
            bool tirnakIcinde = false;

            for (int i = 0; i < satir.Length; i++)
            {
                char c = satir[i];
                if (c == '"')
                {
                    if (tirnakIcinde && i + 1 < satir.Length && satir[i + 1] == '"')
                    {
                        hucre.Append('"');
                        i++;
                    }
                    else
                    {
                        tirnakIcinde = !tirnakIcinde;
                    }
                }
                else if (c == ayirici && !tirnakIcinde)
                {
                    sonuc.Add(hucre.ToString());
                    hucre.Clear();
                }
                else
                {
                    hucre.Append(c);
                }
            }

            sonuc.Add(hucre.ToString());
            return sonuc.ToArray();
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

            if (yeniStatu == "Onaylandi" || yeniStatu == "Tamamlandi")
            {
                var incelemeSorunlari = new List<string>();

                if (basvuru.IsverenImzasiVarMi != true)
                {
                    incelemeSorunlari.Add(
                        "işveren veya yetkili imzası belgede bulunmalı");
                }

                if (basvuru.IsyeriKasesiVarMi != true)
                {
                    incelemeSorunlari.Add(
                        "iş yeri kaşesi belgede bulunmalı");
                }

                if (basvuru.OgrenciImzasiVarMi != false)
                {
                    incelemeSorunlari.Add(
                        "öğrenci onay ve imza alanı boş olmalı");
                }

                if (basvuru.DanismanImzasiVarMi != false)
                {
                    incelemeSorunlari.Add(
                        "staj danışmanı onay ve imza alanı boş olmalı");
                }

                if (incelemeSorunlari.Count > 0)
                {
                    TempData["Hata"] =
                        "Başvuru onaylanamadı. EK-16 incelemesinde şu koşullar " +
                        "doğrulanmalı: " +
                        string.Join("; ", incelemeSorunlari) + ".";

                    return RedirectToAction(nameof(Index));
                }
            }

            // Belge "Tamamlandi" statüsüne geçtiğinde Google Form'a otomatik kaydet (PDF 4.6)
            if (yeniStatu == "Tamamlandi")
            {
                if (basvuru.Statu != "Onaylandi")
                {
                    TempData["Hata"] =
                        "Başvuru önce Onaylandı durumuna geçirilmelidir.";
                    return RedirectToAction(nameof(Index));
                }

                if (string.IsNullOrWhiteSpace(basvuru.GoogleFormUrl))
                {
                    TempData["Hata"] =
                        "Google Form bağlantısı olmadığı için başvuru tamamlanamadı.";
                    return RedirectToAction(nameof(Index));
                }

                if (!basvuru.GoogleFormGonderildiMi)
                {
                    var sonuc = await _googleFormServisi.FormaGonderAsync(basvuru);

                    if (!sonuc.Basarili)
                    {
                        basvuru.GoogleFormHataMesaji = sonuc.Mesaj;
                        await _context.SaveChangesAsync();

                        TempData["Hata"] =
                            "Başvuru Onaylandı durumunda kaldı. " + sonuc.Mesaj;
                        return RedirectToAction(nameof(Index));
                    }

                    basvuru.GoogleFormGonderildiMi = true;
                    basvuru.GoogleFormGonderimTarihi = DateTime.Now;
                    basvuru.GoogleFormHataMesaji = null;
                }
            }

            basvuru.Statu = yeniStatu;
            await _context.SaveChangesAsync();

            TempData["Basari"] =
                yeniStatu == "Tamamlandi"
                    ? "Google Form onayı alındı; başvuru Tamamlandı."
                    : $"Başvuru durumu '{yeniStatu}' olarak güncellendi.";

            return RedirectToAction(nameof(Index));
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

            // Yeni ve eski basvurular icin dosyanin gercek konumunu bul.
            var fizikselYol = BelgeDeposu.KayitliDosyaYolu(
                Directory.GetCurrentDirectory(), basvuru.DosyaYolu);
            if (fizikselYol != null)
            {
                System.IO.File.Delete(fizikselYol);
            }

            _context.StajBasvurulari.Remove(basvuru);
            await _context.SaveChangesAsync();

            TempData["Basari"] = "Staj başvurusu ve dosyası başarıyla silindi.";
            return RedirectToAction("Index");
        }
    }
}


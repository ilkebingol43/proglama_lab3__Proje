using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Lab3_proje.Models.Entities;

namespace Lab3_proje.Services
{
    public class Ek17SatirModeli
    {
        public int SiraNo { get; set; }
        public string Adi { get; set; } = string.Empty;
        public string Soyadi { get; set; } = string.Empty;
        public string TcNoVeUyruk { get; set; } = string.Empty;
        public string DogumTarihi { get; set; } = string.Empty;
        public string SaglikYardimStatusu { get; set; } = string.Empty;
        public string StajBaslangicTarihi { get; set; } = string.Empty;
        public string StajBitisTarihi { get; set; } = string.Empty;
        public int StajGunSayisi { get; set; }
        public string DevamEtmedigiGunler { get; set; } = string.Empty;
        public string YurtdisiStajiMi { get; set; } = "H";
        public string IsletmeAdiAdresi { get; set; } = string.Empty;
    }

    public class Ek17BelgeModeli
    {
        public int? TekilBasvuruId { get; set; }
        public string BolumAdi { get; set; } = "YAZILIM";
        public string EgitimOgretimDonemi { get; set; } = "2025-2026";
        public string DuzenleyenAdSoyad { get; set; } = string.Empty;
        public DateTime DuzenlemeTarihi { get; set; } = DateTime.Today;
        public List<Ek17SatirModeli> Satirlar { get; set; } = new();
    }

    // Resmî Kocaeli Üniversitesi MF-OGR-EK-17 (Staj Başvuru Listesi) üretim servisi
    public static class Ek17Servisi
    {
        private static readonly string[] TumGunler =
        {
            "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi", "Pazar"
        };

        public static Ek17BelgeModeli BelgeModeliOlustur(
            IEnumerable<StajBasvuru> basvurular,
            string? duzenleyenAdSoyad,
            int? tekilBasvuruId = null)
        {
            var liste = basvurular.ToList();
            var ilkBasvuru = liste.FirstOrDefault();

            string bolumHam = ilkBasvuru?.Ogrenci?.OkuduguBolum ?? "YAZILIM MÜHENDİSLİĞİ";
            string bolumKisa = BolumBasligiTemizle(bolumHam);
            string donem = !string.IsNullOrWhiteSpace(ilkBasvuru?.OgretimYili)
                ? $"{ilkBasvuru.OgretimYili} {ilkBasvuru.Yariyil}".Trim()
                : $"{DateTime.Today.Year}-{DateTime.Today.Year + 1}";

            var model = new Ek17BelgeModeli
            {
                TekilBasvuruId = tekilBasvuruId,
                BolumAdi = bolumKisa,
                EgitimOgretimDonemi = donem,
                DuzenleyenAdSoyad = duzenleyenAdSoyad ?? string.Empty,
                DuzenlemeTarihi = DateTime.Today
            };

            int sira = 1;
            foreach (var b in liste)
            {
                var ogr = b.Ogrenci;
                var (adi, soyadi) = AdSoyadAyir(ogr?.Name);

                string tc = ogr?.TCKimlik?.Trim() ?? string.Empty;
                string uyruk = ogr?.Uyruk?.Trim() ?? string.Empty;
                string tcVeUyruk = tc;
                if (tc.StartsWith("99") || (!string.IsNullOrWhiteSpace(uyruk) && !uyruk.Equals("TC", StringComparison.OrdinalIgnoreCase) && !uyruk.Equals("T.C.", StringComparison.OrdinalIgnoreCase)))
                {
                    tcVeUyruk = string.IsNullOrWhiteSpace(uyruk) ? tc : $"{tc} ({uyruk})";
                }

                model.Satirlar.Add(new Ek17SatirModeli
                {
                    SiraNo = sira++,
                    Adi = adi,
                    Soyadi = soyadi,
                    TcNoVeUyruk = string.IsNullOrWhiteSpace(tcVeUyruk) ? "-" : tcVeUyruk,
                    DogumTarihi = ogr != null && ogr.DogumTarihi > DateTime.MinValue ? ogr.DogumTarihi.ToString("dd.MM.yyyy") : "-",
                    SaglikYardimStatusu = string.IsNullOrWhiteSpace(ogr?.SaglikYardimStatüsü) ? "-" : ogr.SaglikYardimStatüsü,
                    StajBaslangicTarihi = b.StajBaslangicTarihi > DateTime.MinValue ? b.StajBaslangicTarihi.ToString("dd.MM.yyyy") : "-",
                    StajBitisTarihi = b.StajBitisTarihi > DateTime.MinValue ? b.StajBitisTarihi.ToString("dd.MM.yyyy") : "-",
                    StajGunSayisi = b.HesaplanmısStajGunSayısı,
                    DevamEtmedigiGunler = DevamEtmedigiGunleriHesapla(b.SecilenHaftalikGunler),
                    YurtdisiStajiMi = "H",
                    IsletmeAdiAdresi = string.IsNullOrWhiteSpace(b.KurumAdi) ? "-" : b.KurumAdi
                });
            }

            return model;
        }

        // Excel'de Türkçe karakterlerle doğrudan açılabilen UTF-8 BOM'lu resmî MF-OGR-EK-17 CSV üretir
        public static byte[] CsvUret(Ek17BelgeModeli model)
        {
            var sb = new StringBuilder();
            const string sep = ";"; // Türkiye bölgesel ayarlarında Excel sütun ayırıcısı

            sb.AppendLine(string.Join(sep, Enumerable.Repeat("", 13)));
            sb.AppendLine($"{sep}{CsvKacis($"KOCAELİ ÜNİVERSİTESİ {model.BolumAdi} MÜHENDİSLİĞİ BÖLÜMÜ")}{sep}{sep}{sep}{sep}{sep}{sep}{sep}{sep}{sep}{sep}{sep}MF-OGR-EK-17");
            sb.AppendLine($"{sep}{CsvKacis($"{model.EgitimOgretimDonemi} EĞİTİM ÖĞRETİM DÖNEMİ STAJ BAŞVURU LİSTESİ")}{sep}{sep}{sep}{sep}{sep}{sep}{sep}{sep}{sep}{sep}{sep}");
            sb.AppendLine($"{sep}Öğrenci Bilgileri{sep}{sep}{sep}{sep}{sep}{sep}Staj Bilgileri{sep}{sep}{sep}{sep}{sep}İşletme Bilgileri");
            sb.AppendLine(string.Join(sep, new[]
            {
                "",
                "Sıra No",
                "Adı",
                "Soyadı",
                "\"* T.C. No / Uyruğu\"",
                "Doğum Tarihi",
                "**Sağlık Yardım Statüsü",
                "Staj Başlangıç Tarihi",
                "Staj Bitiş Tarihi",
                "Staj Yaptığı Gün Sayısı",
                "Devam Etmediği Günler",
                "***Yurtdışı Stajı mı? (E/H)",
                "İşletme Adı-Adresi"
            }));

            int toplamSatir = Math.Max(17, model.Satirlar.Count);
            for (int i = 0; i < toplamSatir; i++)
            {
                if (i < model.Satirlar.Count)
                {
                    var s = model.Satirlar[i];
                    sb.AppendLine(string.Join(sep, new[]
                    {
                        "",
                        s.SiraNo.ToString(),
                        CsvKacis(s.Adi),
                        CsvKacis(s.Soyadi),
                        CsvKacis(s.TcNoVeUyruk),
                        CsvKacis(s.DogumTarihi),
                        CsvKacis(s.SaglikYardimStatusu),
                        CsvKacis(s.StajBaslangicTarihi),
                        CsvKacis(s.StajBitisTarihi),
                        s.StajGunSayisi.ToString(),
                        CsvKacis(s.DevamEtmedigiGunler),
                        CsvKacis(s.YurtdisiStajiMi),
                        CsvKacis(s.IsletmeAdiAdresi)
                    }));
                }
                else
                {
                    sb.AppendLine($"{sep}{i + 1}{string.Concat(Enumerable.Repeat(sep, 11))}");
                }
            }

            sb.AppendLine($"{sep}{CsvKacis("* 99 ile başlayan T.C. Numaraları Yabancı Uyruk olup, uyruk bilgisinin yazılması gerekmektedir.")}{string.Concat(Enumerable.Repeat(sep, 11))}");
            sb.AppendLine($"{sep}{CsvKacis("** Ek-16 formunda öğrencinin işaretlediği rakam yazılacaktır. (25 Yaşından Gün Almış Erkek Öğrenciler 6 nolu Sağlık Statüsünü İşaretler)")}{string.Concat(Enumerable.Repeat(sep, 11))}");
            sb.AppendLine($"{sep}***{sep}{CsvKacis("E İse Öğrenci Kendi İmkanlarıyla SGK Yaptırır")}{string.Concat(Enumerable.Repeat(sep, 10))}");
            sb.AppendLine(string.Join(sep, Enumerable.Repeat("", 13)));
            sb.AppendLine($"{sep}{sep}{CsvKacis($"Tarih : {model.DuzenlemeTarihi:dd.MM.yyyy}")}{string.Concat(Enumerable.Repeat(sep, 10))}");
            sb.AppendLine($"{sep}{sep}Düzenleyenin{string.Concat(Enumerable.Repeat(sep, 10))}");
            sb.AppendLine($"{sep}{sep}{CsvKacis($"Adı-Soyadı: {model.DuzenleyenAdSoyad}")}{string.Concat(Enumerable.Repeat(sep, 10))}");
            sb.AppendLine($"{sep}{sep}Telefon :{string.Concat(Enumerable.Repeat(sep, 10))}");
            sb.AppendLine($"{sep}{sep}İmza:{string.Concat(Enumerable.Repeat(sep, 10))}");

            var bom = new byte[] { 0xEF, 0xBB, 0xBF };
            var icerik = Encoding.UTF8.GetBytes(sb.ToString());
            return bom.Concat(icerik).ToArray();
        }

        public static (string Adi, string Soyadi) AdSoyadAyir(string? tamAd)
        {
            if (string.IsNullOrWhiteSpace(tamAd))
                return ("-", "-");

            var parcalar = tamAd.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parcalar.Length == 1)
                return (parcalar[0], "-");

            string soyadi = parcalar[^1];
            string adi = string.Join(" ", parcalar.Take(parcalar.Length - 1));
            return (adi, soyadi);
        }

        public static string DevamEtmedigiGunleriHesapla(string? secilenHaftalikGunler)
        {
            if (string.IsNullOrWhiteSpace(secilenHaftalikGunler))
                return "Cumartesi, Pazar";

            var secilenler = secilenHaftalikGunler
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(g => g.Trim())
                .ToList();

            var devamEdilmeyen = TumGunler
                .Where(g => !secilenler.Any(s => string.Equals(s, g, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            return devamEdilmeyen.Count == 0 ? "Yok" : string.Join(", ", devamEdilmeyen);
        }

        private static string BolumBasligiTemizle(string bolum)
        {
            if (string.IsNullOrWhiteSpace(bolum))
                return "YAZILIM";

            var temiz = bolum.Trim()
                .Replace("Mühendisliği Bölümü", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Mühendisliği", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Bölümü", "", StringComparison.OrdinalIgnoreCase)
                .Trim();

            return string.IsNullOrWhiteSpace(temiz)
                ? "YAZILIM"
                : temiz.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
        }

        private static string CsvKacis(string? deger)
        {
            if (string.IsNullOrEmpty(deger))
                return string.Empty;

            if (deger.Contains(';') || deger.Contains('"') || deger.Contains('\n') || deger.Contains('\r'))
            {
                return $"\"{deger.Replace("\"", "\"\"")}\"";
            }

            return deger;
        }
    }
}

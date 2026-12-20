using System.Text.RegularExpressions;
using Lab3_proje.Services.Validation;

namespace Lab3_proje.Services.Ocr;

public static class OcrMetinEsleme
{
    private const string TarihDeseni = @"(?<!\d)\d{1,2}[ \t]*[./-][ \t]*\d{1,2}[ \t]*[./-][ \t]*\d{4}(?!\d)";

    public static string TarihiAyikla(string? metin)
    {
        var adaylar = Regex.Matches(metin ?? "", TarihDeseni)
            .Cast<Match>().Select(m => Regex.Replace(m.Value, @"\s+", ""))
            .Distinct().ToArray();
        return adaylar.Length == 1 ? adaylar[0] : "";
    }

    public static string AdSoyadAyikla(string? metin)
    {
        var temiz = Regex.Replace(metin ?? "", TarihDeseni, " ");
        temiz = Regex.Replace(temiz, @"(?<!\d)\d{11}(?!\d)", " ");
        return Regex.Replace(temiz, @"\s+", " ").Trim();
    }

    public static string NumaraAyikla(string? metin, int uzunluk)
    {
        if (uzunluk < 6 || uzunluk > 20)
            return "";
        var adaylar = Regex.Matches(metin ?? "", @"(?<!\d)\d{" + uzunluk + @"}(?!\d)")
            .Cast<Match>().Select(m => m.Value).Distinct().ToArray();
        return adaylar.Length == 1 ? adaylar[0] : "";
    }

    public static string OgretimYiliAyikla(string? metin)
    {
        var adaylar = Regex.Matches(metin ?? "", @"(?<!\d)\d{4}[ \t]*[-/–—.][ \t]*\d{4}(?!\d)")
            .Cast<Match>().Select(m => Regex.Replace(m.Value, @"\s+", ""))
            .Distinct().ToArray();
        return adaylar.Length == 1 ? adaylar[0] : "";
    }

    public static bool TarihMetindeVarMi(string? metin, string? beklenen)
    {
        if (!DateTime.TryParseExact(beklenen, "dd.MM.yyyy",
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var hedef))
            return false;

        foreach (Match tarih in Regex.Matches(metin ?? "", TarihDeseni))
        {
            var parcalar = Regex.Split(Regex.Replace(tarih.Value, @"\s+", ""), @"[./-]");
            if (parcalar.Length == 3 &&
                int.TryParse(parcalar[0], out var gun) &&
                int.TryParse(parcalar[1], out var ay) &&
                int.TryParse(parcalar[2], out var yil) &&
                gun == hedef.Day && ay == hedef.Month && yil == hedef.Year)
                return true;
        }
        return false;
    }

    public static bool EpostaMetindeVarMi(string? metin, string? beklenen)
    {
        var eposta = (beklenen ?? "").Trim();
        if (eposta.Length == 0 || !eposta.Contains('@'))
            return false;

        // OCR, @ ve noktanın çevresine boşluk veya satır sonu ekleyebilir.
        var desen = string.Join(@"[ \t]*", eposta.Select(c => Regex.Escape(c.ToString())));
        return Regex.IsMatch(metin ?? "", @"(?<![\w.+-])" + desen + @"(?![\w-]|\.[\w])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    public static string EpostaBenzerAday(string? metin, string? beklenen)
    {
        var hedef = (beklenen ?? "").Trim().ToLowerInvariant();
        if (hedef.Length == 0 || EpostaMetindeVarMi(metin, beklenen)) return "";
        const string desen = @"[\w.+%-]+(?:[ \t]+[\w.+%-]+){0,2}[ \t]*@[ \t]*[\w.-]+";
        foreach (Match m in Regex.Matches(metin ?? "", desen))
        {
            var aday = Regex.Replace(m.Value, @"\s+", "").TrimEnd('.').ToLowerInvariant();
            if (aday.Length == hedef.Length && aday.Where((c, i) => c != hedef[i]).Count() == 1)
                return aday;
        }
        return "";
    }

    public static bool TelefonMetindeVarMi(string? metin, string? beklenen)
    {
        if (!TelefonKontrolcu.TryNormalize(beklenen, out var telefon))
            return false;

        // Vision, numarayı hücrede birden çok satıra bölebilir.
        const string desen = @"(?<![\d+])(?:(?:\+?90|0090|0)[\s().-]*)?5(?:[\s().-]*\d){9}(?!\d)";
        foreach (Match eslesme in Regex.Matches(metin ?? "", desen))
        {
            if (TelefonKontrolcu.TryNormalize(eslesme.Value, out var okunan) &&
                okunan == telefon)
                return true;
        }
        return false;
    }

    public static bool OgretimYiliMetindeVarMi(string? metin, string? beklenen)
    {
        const string desen = @"(?<!\d)(\d{4})[ \t]*[-/–—.][ \t]*(\d{4})(?!\d)";
        var hedef = Regex.Match(beklenen ?? "", desen);
        if (!hedef.Success || hedef.Value.Length != (beklenen ?? "").Trim().Length)
            return false;

        return Regex.Matches(metin ?? "", desen).Cast<Match>().Any(m =>
            m.Groups[1].Value == hedef.Groups[1].Value &&
            m.Groups[2].Value == hedef.Groups[2].Value);
    }

    public static bool AdresMetindeVarMi(string? metin, string? beklenen)
    {
        static string Hazirla(string? deger)
        {
            var sade = (deger ?? "").Replace('İ', 'i').Replace('I', 'i')
                .Replace('ı', 'i').ToLowerInvariant().Replace('ç', 'c')
                .Replace('ğ', 'g').Replace('ö', 'o').Replace('ş', 's').Replace('ü', 'u');
            var kelimeler = Regex.Matches(sade, @"[\p{L}]+|\d+").Cast<Match>()
                .Select(m => m.Value switch
                {
                    "mah" or "mahalle" or "mahallesi" => "mahallesi",
                    "cad" or "cadde" or "caddesi" => "caddesi",
                    "sok" or "sk" or "sokak" or "sokagi" => "sokak",
                    "blv" or "bulvar" or "bulvari" => "bulvar",
                    "no" or "numara" or "numarasi" => "",
                    _ => m.Value
                }).Where(kelime => kelime.Length > 0);
            return string.Join(" ", kelimeler);
        }

        var hedef = Hazirla(beklenen);
        if (hedef.Length == 0)
            return false;
        var aranan = hedef.Split(' ');
        var okunan = Hazirla(metin).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // OCR, sokak numarasını mahalle adından önce verebilir.
        // Bina ve daire numaralarının ilgili başlıkla eşleşmesi korunur.
        for (int bas = 0; bas + aranan.Length <= okunan.Length; bas++)
        {
            for (int uzunluk = aranan.Length; uzunluk <= aranan.Length + 3 &&
                 bas + uzunluk <= okunan.Length; uzunluk++)
            {
                var pencere = okunan.Skip(bas).Take(uzunluk).ToArray();
                bool numaralarDogru = Enumerable.Range(0, aranan.Length - 1)
                    .Where(i => aranan[i] is "bina" or "daire" or "blok" &&
                                aranan[i + 1].All(char.IsDigit))
                    .All(i => Enumerable.Range(0, pencere.Length - 1)
                        .Any(j => pencere[j] == aranan[i] && pencere[j + 1] == aranan[i + 1]));
                if (!numaralarDogru) continue;
                var kalan = pencere.ToList();
                foreach (var kelime in aranan) kalan.Remove(kelime);
                if (kalan.Count == uzunluk - aranan.Length &&
                    kalan.All(k => !k.All(char.IsDigit))) return true;
            }
        }
        // Sıralı eşleşmede de bina ve daire sayılarını atlamaya izin verme.
        for (int bas = 0; bas < okunan.Length; bas++)
        {
            if (okunan[bas] != aranan[0]) continue;
            int j = 1, atlanan = 0;
            for (int i = bas + 1; i < okunan.Length && j < aranan.Length; i++)
            {
                if (okunan[i] == aranan[j]) j++;
                else if (okunan[i].All(char.IsDigit) || ++atlanan > 3) break;
            }
            if (j == aranan.Length) return true;
        }
        return aranan.Length == 1 && okunan.Contains(hedef);
    }
}

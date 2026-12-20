using System.Text.RegularExpressions;
using Lab3_proje.Services.Validation;

namespace Lab3_proje.Services.Ocr;

public static class OcrMetinEsleme
{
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
                    _ => m.Value
                });
            return string.Join(" ", kelimeler);
        }

        var hedef = Hazirla(beklenen);
        return hedef.Length > 0 &&
            (" " + Hazirla(metin) + " ").Contains(" " + hedef + " ", StringComparison.Ordinal);
    }
}

namespace Lab3_proje.Services;

public static class BelgeDeposu
{
    public static string YeniDosyaYolu(string icerikKoku, string dosyaAdi)
    {
        return Path.Combine(icerikKoku, "App_Data", "Uploads", dosyaAdi);
    }

    public static string? KayitliDosyaYolu(string icerikKoku, string? dosyaYolu)
    {
        const string eskiOnEk = "/uploads/";
        if (string.IsNullOrWhiteSpace(dosyaYolu) ||
            !dosyaYolu.StartsWith(eskiOnEk, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var dosyaAdi = dosyaYolu[eskiOnEk.Length..];
        if (string.IsNullOrWhiteSpace(dosyaAdi) ||
            dosyaAdi is "." or ".." ||
            dosyaAdi.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
        {
            return null;
        }

        var yeniYol = YeniDosyaYolu(icerikKoku, dosyaAdi);
        if (File.Exists(yeniYol))
        {
            return yeniYol;
        }

        var eskiYol = Path.Combine(icerikKoku, "wwwroot", "uploads", dosyaAdi);
        return File.Exists(eskiYol) ? eskiYol : null;
    }
}

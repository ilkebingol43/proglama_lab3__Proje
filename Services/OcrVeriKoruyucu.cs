using Lab3_proje.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Lab3_proje.Services;

public sealed class OcrVeriKoruyucu
{
    internal const string OnEk = "ocr:v1:";
    private readonly IDataProtector _koruyucu;

    public OcrVeriKoruyucu(IDataProtectionProvider provider)
    {
        _koruyucu = provider.CreateProtector("Staj.OcrVerileri.v1");
    }

    public string Koru(string deger) => OnEk + _koruyucu.Protect(deger);

    public string Coz(string deger) => deger.StartsWith(OnEk, StringComparison.Ordinal)
        ? _koruyucu.Unprotect(deger[OnEk.Length..])
        : deger;
}

public static class OcrKayitlariniKoru
{
    public static void Donustur(AppDbContext context, OcrVeriKoruyucu koruyucu)
    {
        context.Database.OpenConnection();
        try
        {
            using var transaction = context.Database.BeginTransaction();
            var baglanti = context.Database.GetDbConnection();
            var kayitlar = new List<(int Id, string? Metin, string? Json)>();
            using (var komut = baglanti.CreateCommand())
            {
                komut.Transaction = transaction.GetDbTransaction();
                komut.CommandText = "SELECT Id, OcrMetni, OcrSonucJson FROM StajBasvurulari";
                using var okuyucu = komut.ExecuteReader();
                while (okuyucu.Read())
                {
                    string? metin = okuyucu.IsDBNull(1) ? null : okuyucu.GetString(1);
                    string? json = okuyucu.IsDBNull(2) ? null : okuyucu.GetString(2);
                    bool eskiMetin = metin != null && !metin.StartsWith(OcrVeriKoruyucu.OnEk, StringComparison.Ordinal);
                    bool eskiJson = json != null && !json.StartsWith(OcrVeriKoruyucu.OnEk, StringComparison.Ordinal);
                    if (eskiMetin || eskiJson)
                        kayitlar.Add((okuyucu.GetInt32(0), metin, json));
                }
            }

            foreach (var kayit in kayitlar)
            {
                string? Koru(string? deger) => deger == null || deger.StartsWith(OcrVeriKoruyucu.OnEk, StringComparison.Ordinal)
                    ? deger : koruyucu.Koru(deger);
                using var komut = baglanti.CreateCommand();
                komut.Transaction = transaction.GetDbTransaction();
                komut.CommandText = "UPDATE StajBasvurulari SET OcrMetni = $metin, OcrSonucJson = $json WHERE Id = $id";
                foreach (var (ad, deger) in new (string, object)[] {
                    ("$metin", (object?)Koru(kayit.Metin) ?? DBNull.Value),
                    ("$json", (object?)Koru(kayit.Json) ?? DBNull.Value), ("$id", kayit.Id) })
                {
                    var parametre = komut.CreateParameter();
                    parametre.ParameterName = ad;
                    parametre.Value = deger;
                    komut.Parameters.Add(parametre);
                }
                komut.ExecuteNonQuery();
            }
            transaction.Commit();
        }
        finally
        {
            context.Database.CloseConnection();
        }
    }
}

using System.Text.RegularExpressions;

namespace Lab3_proje.Services.Validation
{
    public class TelefonKontrolcu : KuralKontrolcu
    {
        public static bool TryNormalize(string? deger, out string telefon)
        {
            telefon = string.Empty;
            if (string.IsNullOrWhiteSpace(deger) ||
                !Regex.IsMatch(deger.Trim(), @"^\+?[0-9\s()\-]+$"))
                return false;

            string rakamlar = Regex.Replace(deger, @"\D", "");
            if (rakamlar.Length == 14 && rakamlar.StartsWith("0090"))
                rakamlar = rakamlar[4..];
            else if (rakamlar.Length == 12 && rakamlar.StartsWith("90"))
                rakamlar = rakamlar[2..];
            else if (rakamlar.Length == 11 && rakamlar.StartsWith("0"))
                rakamlar = rakamlar[1..];

            if (rakamlar.Length != 10 || rakamlar[0] != '5')
                return false;

            telefon = $"+90 {rakamlar[..3]} {rakamlar[3..6]} {rakamlar[6..8]} {rakamlar[8..]}";
            return true;
        }

        public static string GovdeyiGoster(string? deger) =>
            TryNormalize(deger, out var telefon)
                ? Regex.Replace(telefon[3..], @"\s", "")
                : deger ?? string.Empty;

        public TelefonKontrolcu()
        {
            KuralAdi = "Telefon numarası format kontorlü";
        }

        public override bool KontrolEt(object veri, out string hataMesaji)
        {
            hataMesaji = string.Empty;
            string telefon = veri?.ToString()?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(telefon))
            {
                hataMesaji = "telefon numarası bos bırakıkalmaz";
                return false;
            }

            string pattern = @"^\+90\s\d{3}\s\d{3}\s\d{2}\s\d{2}$";

            if(!Regex.IsMatch(telefon, pattern))
            {
                hataMesaji = "telefon formatı geçersiz";
                return false;
            }

            return true;
        }

    }
}

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Lab3_proje.Services.Validation
{
    public class AdresKontrolcu : KuralKontrolcu
    {
        private const string OrnekFormat = "Örn: Serdar Mah., Arızlı Cad., Bina No: 7, Daire No: 4, İzmit/Kocaeli";

        public AdresKontrolcu()
        {
            KuralAdi = "İkametgâh Adresi Format Kontrolü";
        }

        // PDF Bölüm 6.1: Mahalle, Cadde/Sokak, Bina No, Daire No, İlçe/İl sırasıyla ve tam olmalıdır
        public override bool KontrolEt(object veri, out string hataMesaji)
        {
            hataMesaji = string.Empty;
            string adres = veri?.ToString()?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(adres))
            {
                hataMesaji = $"İkametgâh adresi boş bırakılamaz. ({OrnekFormat})";
                return false;
            }

            // Türkçe büyük/küçük harf duyarsız regex eşleştirmeleri
            var mahMatch = Regex.Match(adres, @"\b(mahallesi|mahalle|mah\.?)\b", RegexOptions.IgnoreCase);
            var cadSokMatch = Regex.Match(adres, @"\b(caddesi|cadde|cad\.?|sokağı|sokagi|sokak|sok\.?|sk\.?|bulvarı|bulvari|bulvar|blv\.?)\b", RegexOptions.IgnoreCase);
            var binaNoMatch = Regex.Match(adres, @"\b(bina\s*no|dış\s*kapı|dis\s*kapi|(?<!daire\s+)no)\s*[:.]?\s*\d+[a-zA-Z]?\b", RegexOptions.IgnoreCase);
            var daireNoMatch = Regex.Match(adres, @"\b(daire\s*no|daire|d\s*[:.]|iç\s*kapı|ic\s*kapi)\s*[:.]?\s*\d+\b", RegexOptions.IgnoreCase);
            var ilceIlMatch = Regex.Match(adres, @"\b[\p{L}]{2,}\s*/\s*[\p{L}]{2,}\b", RegexOptions.IgnoreCase);

            var eksikler = new List<string>();
            if (!mahMatch.Success) eksikler.Add("Mahalle");
            if (!cadSokMatch.Success) eksikler.Add("Cadde/Sokak");
            if (!binaNoMatch.Success) eksikler.Add("Bina No");
            if (!daireNoMatch.Success) eksikler.Add("Daire No");
            if (!ilceIlMatch.Success) eksikler.Add("İlçe/İl");

            if (eksikler.Count > 0)
            {
                hataMesaji = $"İkametgâh adresinde eksik alan(lar) var: {string.Join(", ", eksikler)}. " +
                             $"Adres 'Mahalle, Cadde/Sokak, Bina No, Daire No, İlçe/İl' sırasıyla ve tam olmalıdır. ({OrnekFormat})";
                return false;
            }

            // Sıra kontrolü: Mahalle < Cadde/Sokak < Bina No < Daire No < İlçe/İl
            if (!(mahMatch.Index < cadSokMatch.Index &&
                  cadSokMatch.Index < binaNoMatch.Index &&
                  binaNoMatch.Index < daireNoMatch.Index &&
                  daireNoMatch.Index < ilceIlMatch.Index))
            {
                hataMesaji = $"İkametgâh adresi sırası hatalı! " +
                             $"Sıra mutlaka 'Mahalle, Cadde/Sokak, Bina No, Daire No, İlçe/İl' şeklinde olmalıdır. ({OrnekFormat})";
                return false;
            }

            return true;
        }
    }
}

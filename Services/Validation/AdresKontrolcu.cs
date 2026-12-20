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

            // Türkçe harfleri eşleştirmeden önce tek biçime getir.
            // Böylece sunucunun kültür ayarı sonucu değiştirmez.
            string kontrolAdresi = adres.Replace('İ', 'i').Replace('I', 'i')
                .Replace('ı', 'i').ToLowerInvariant()
                .Replace('ç', 'c').Replace('ğ', 'g').Replace('ö', 'o')
                .Replace('ş', 's').Replace('ü', 'u');
            var mahMatch = Regex.Match(kontrolAdresi, @"\b(mahallesi|mahalle|mah)\b");
            var cadSokMatch = Regex.Match(kontrolAdresi, @"\b(caddesi|cadde|cad|sokagi|sokak|sok|sk|bulvari|bulvar|blv)\b");
            var binaNoMatch = Regex.Match(kontrolAdresi, @"\b(bina\s*no|dis\s*kapi(?:\s*no)?|(?<!daire\s+)no)\s*[:.]?\s*\d+[a-z]?\b");
            var daireNoMatch = Regex.Match(kontrolAdresi, @"\b(daire\s*no|daire|d\s*[:.]|ic\s*kapi(?:\s*no)?)\s*[:.]?\s*\d+\b");
            var ilceIlMatch = Regex.Match(kontrolAdresi, @"\b[\p{L}]{2,}\s*/\s*[\p{L}]{2,}\b");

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

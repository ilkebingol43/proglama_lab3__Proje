using System;
using System.Text.RegularExpressions;

namespace Lab3_proje.Services.Validation
{
    public class OgretimYiliKontrolcu : KuralKontrolcu
    {
        public OgretimYiliKontrolcu()
        {
            KuralAdi = "Öğretim Yılı Formatı Kontrolü";
        }

        public override bool KontrolEt(object veri, out string hataMesaji)
        {
            hataMesaji = string.Empty;

            string? ogretimYili;
            DateTime? stajBaslangic = null;
            DateTime? stajBitis = null;

            if (veri is string yilMetni)
            {
                ogretimYili = yilMetni;
            }
            else if (veri is ValueTuple<string, DateTime, DateTime> bilgiler)
            {
                ogretimYili = bilgiler.Item1;
                stajBaslangic = bilgiler.Item2;
                stajBitis = bilgiler.Item3;
            }
            else
            {
                hataMesaji = "Öğretim yılı boş bırakılamaz.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(ogretimYili))
            {
                hataMesaji = "Öğretim yılı boş bırakılamaz.";
                return false;
            }

            var eslesme = Regex.Match(ogretimYili.Trim(), @"^(\d{4})-(\d{4})$");
            if (!eslesme.Success)
            {
                hataMesaji = "Öğretim yılı '2025-2026' şeklinde ardışık iki yıldan oluşmalıdır.";
                return false;
            }

            int baslangicYili = int.Parse(eslesme.Groups[1].Value);
            int bitisYili = int.Parse(eslesme.Groups[2].Value);

            if (bitisYili != baslangicYili + 1)
            {
                hataMesaji = $"Öğretim yılı ardışık yıllardan oluşmalıdır (Örnek: {baslangicYili}-{baslangicYili + 1}).";
                return false;
            }

            if (stajBaslangic.HasValue && stajBitis.HasValue)
            {
                bool baslangicUyumlu = stajBaslangic.Value.Year >= baslangicYili && stajBaslangic.Value.Year <= bitisYili;
                bool bitisUyumlu = stajBitis.Value.Year >= baslangicYili && stajBitis.Value.Year <= bitisYili;

                if (!baslangicUyumlu || !bitisUyumlu)
                {
                    hataMesaji = $"Staj tarihleri ({stajBaslangic.Value:dd.MM.yyyy} - {stajBitis.Value:dd.MM.yyyy}) " +
                                 $"seçilen öğretim yılı ({baslangicYili}-{bitisYili}) ile uyumlu olmalıdır.";
                    return false;
                }
            }

            return true;
        }
    }
}
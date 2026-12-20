using Google.Cloud.Vision.V1;
using Google.Protobuf;

namespace Lab3_proje.Services.Ocr
{
    public static class OcrSatirKontrolu
    {
        public record Sonuc(bool EtiketBulundu, string OkunanMetin);

        private record Kelime(
            string Metin,
            int Sayfa,
            int Sol,
            int Ust,
            int Sag,
            int Alt)
        {
            public int OrtaY => (Ust + Alt) / 2;
            public int Yukseklik => Alt - Ust;
        }

        public static Sonuc EtiketinSagindakiMetin(
    string? ocrSonucJson,
    params string[] etiketKelimeleri)
        {
            return EtiketinSagindakiMetin(
                ocrSonucJson,
                false,
                etiketKelimeleri);
        }
        public static Sonuc EtiketinSagindakiMetin(
            string? ocrSonucJson,
            bool sonEslesmeyiSec,
            params string[] etiketKelimeleri)
        {
            return EtiketinSagindakiMetin(
                ocrSonucJson,
                sonEslesmeyiSec,
                0,
                100,
                etiketKelimeleri);
        }

        public static Sonuc EtiketinSagindakiMetin(
            string? ocrSonucJson,
            bool sonEslesmeyiSec,
            int baslangicYuzdesi,
            int bitisYuzdesi,
            params string[] etiketKelimeleri)
        {
            if (string.IsNullOrWhiteSpace(ocrSonucJson) ||
                etiketKelimeleri.Length == 0)
            {
                return new Sonuc(false, "");
            }

            TextAnnotation belge;

            try
            {
                belge = JsonParser.Default
                    .Parse<TextAnnotation>(ocrSonucJson);
            }
            catch
            {
                return new Sonuc(false, "");
            }

            var kelimeler = new List<Kelime>();

            for (int sayfa = 0; sayfa < belge.Pages.Count; sayfa++)
            {
                foreach (var blok in belge.Pages[sayfa].Blocks)
                    foreach (var paragraf in blok.Paragraphs)
                        foreach (var kelime in paragraf.Words)
                        {
                            var kutu = kelime.BoundingBox;
                            if (kutu == null)
                                continue;

                            var metin = string.Concat(
                                kelime.Symbols.Select(s => s.Text));

                            if (string.IsNullOrWhiteSpace(metin))
                                continue;

                            // PDF yanitlari normalizedVertices kullanabilir. Sayfa
                            // boyutlarini da ayni olcege getirerek konumlari koru.
                            int genislik = belge.Pages[sayfa].Width;
                            int yukseklik = belge.Pages[sayfa].Height;
                            int sol, ust, sag, alt;
                            if (kutu.Vertices.Count >= 4)
                            {
                                sol = kutu.Vertices.Min(n => n.X);
                                ust = kutu.Vertices.Min(n => n.Y);
                                sag = kutu.Vertices.Max(n => n.X);
                                alt = kutu.Vertices.Max(n => n.Y);
                            }
                            else if (kutu.NormalizedVertices.Count >= 4 && genislik > 0 && yukseklik > 0)
                            {
                                sol = (int)Math.Round(kutu.NormalizedVertices.Min(n => n.X) * genislik);
                                ust = (int)Math.Round(kutu.NormalizedVertices.Min(n => n.Y) * yukseklik);
                                sag = (int)Math.Round(kutu.NormalizedVertices.Max(n => n.X) * genislik);
                                alt = (int)Math.Round(kutu.NormalizedVertices.Max(n => n.Y) * yukseklik);
                            }
                            else
                            {
                                continue;
                            }

                            kelimeler.Add(new Kelime(
                                metin,
                                sayfa,
                                sol, ust, sag, alt));
                        }
            }

            string arananEtiket = Anahtar(
                string.Concat(etiketKelimeleri));

            IEnumerable<Kelime> adaylar = sonEslesmeyiSec
                ? kelimeler
                .OrderByDescending(k => k.Sayfa)
                .ThenByDescending(k => k.Ust)
                :kelimeler;

            foreach (var ilk in adaylar)
            {
                int sayfaYuksekligi = belge.Pages[ilk.Sayfa].Height;

                if (sayfaYuksekligi <= 0 ||
                    (long)ilk.OrtaY * 100 <
                        (long)sayfaYuksekligi * baslangicYuzdesi ||
                    (long)ilk.OrtaY * 100 >
                        (long)sayfaYuksekligi * bitisYuzdesi)
                {
                    continue;
                }
                var bulunanlar = new List<Kelime>();
                string birlesen = "";

                var ayniSatir = kelimeler
                    .Where(k =>
                        k.Sayfa == ilk.Sayfa &&
                        k.Sol >= ilk.Sol &&
                        Math.Abs(k.OrtaY - ilk.OrtaY) <=
                            Math.Max(3, ilk.Yukseklik * 3 / 4))
                    .OrderBy(k => k.Sol);

                foreach (var parca in ayniSatir)
                {
                    string parcaMetni = Anahtar(parca.Metin);

                    if (parcaMetni.Length == 0)
                        continue;

                    string yeniMetin = birlesen + parcaMetni;

                    if (!arananEtiket.StartsWith(
                        yeniMetin,
                        StringComparison.Ordinal))
                    {
                        continue;
                    }

                    bulunanlar.Add(parca);
                    birlesen = yeniMetin;

                    if (birlesen == arananEtiket)
                        break;
                }

                if (birlesen != arananEtiket)
                    continue;

                int etiketSag = bulunanlar.Max(k => k.Sag);
                int sayfaGenisligi = belge.Pages[ilk.Sayfa].Width;

                // Örnek EK-16'nın sol değer sütunu yaklaşık burada biter.
                int sagSinir = etiketSag < sayfaGenisligi / 2
                    ? sayfaGenisligi * 47 / 100
                    : sayfaGenisligi;

                int satirOrtaY = (int)bulunanlar
                    .Average(k => k.OrtaY);

                int tolerans = Math.Max(
                    12,
                    bulunanlar.Max(k => k.Yukseklik));
                // EK-16'da işletme adı hücre içinde ikinci satıra taşabilir.
                // Yalnızca firma için kullanılan ADI aramasında yakın satırı da al.
                bool firmaAdiSatiri = arananEtiket == "ADI" &&
                    baslangicYuzdesi == 45 && bitisYuzdesi == 65;
                if (firmaAdiSatiri)
                {
                    tolerans = Math.Max(tolerans, sayfaYuksekligi * 15 / 1000);
                }

                var sagdakiKelimeler = kelimeler
                    .Where(k =>
                        k.Sayfa == ilk.Sayfa &&
                        k.Sol > etiketSag + 4 &&
                        k.Sol < sagSinir &&
                        Math.Abs(k.OrtaY - satirOrtaY) <= tolerans)
                    .OrderBy(k => !firmaAdiSatiri ? 0 :
                        k.OrtaY < satirOrtaY - tolerans / 2 ? 0 :
                        k.OrtaY > satirOrtaY + tolerans / 2 ? 2 : 1)
                    .ThenBy(k => k.Sol)
                    .Select(k => k.Metin);

                string okunan = string.Join(" ", sagdakiKelimeler);
                if (arananEtiket is "STAJBASLAMATARIHI" or "STAJBASLANGICTARIHI" or "STAJBITISTARIHI" or "DOGUMTARIHI")
                {
                    var tarih = System.Text.RegularExpressions.Regex.Match(
                        okunan, @"\b\d{1,2}[./-]\d{1,2}[./-]\d{4}\b");
                    okunan = tarih.Success ? tarih.Value : string.Empty;
                }
                else if (arananEtiket is "STAJGUNSAYISI" or "MUHENDISSAYISI")
                {
                    var sayi = System.Text.RegularExpressions.Regex.Match(okunan, @"^\s*\d+\b");
                    okunan = sayi.Success ? sayi.Value.Trim() : string.Empty;
                }

                return new Sonuc(true, okunan);
            }

            return new Sonuc(false, "");
        }

        private static string Anahtar(string metin)
        {
            string harfler = metin
                .Replace('ı', 'i')
                .ToUpperInvariant()
                .Replace('İ', 'I')
                .Replace('Ş', 'S')
                .Replace('Ğ', 'G')
                .Replace('Ü', 'U')
                .Replace('Ö', 'O')
                .Replace('Ç', 'C');

            return new string(
                harfler.Where(char.IsLetterOrDigit).ToArray());
        }
    }
}

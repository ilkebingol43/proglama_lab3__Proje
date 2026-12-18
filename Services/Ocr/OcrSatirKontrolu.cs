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
                            if (kelime.BoundingBox?.Vertices.Count < 4)
                                continue;

                            var metin = string.Concat(
                                kelime.Symbols.Select(s => s.Text));

                            if (string.IsNullOrWhiteSpace(metin))
                                continue;

                            var noktalar = kelime.BoundingBox.Vertices;

                            kelimeler.Add(new Kelime(
                                metin,
                                sayfa,
                                noktalar.Min(n => n.X),
                                noktalar.Min(n => n.Y),
                                noktalar.Max(n => n.X),
                                noktalar.Max(n => n.Y)));
                        }
            }

            var ilkEtiket = etiketKelimeleri[0];

            foreach (var ilk in kelimeler.Where(k =>
                EsitMi(k.Metin, ilkEtiket)))
            {
                var bulunanlar = new List<Kelime> { ilk };
                var son = ilk;
                bool tamEtiket = true;

                foreach (var aranan in etiketKelimeleri.Skip(1))
                {
                    var sonraki = kelimeler
                        .Where(k =>
                            k.Sayfa == ilk.Sayfa &&
                            EsitMi(k.Metin, aranan) &&
                            k.Sol > son.Sol &&
                            Math.Abs(k.OrtaY - ilk.OrtaY) <=
                                Math.Max(12, ilk.Yukseklik))
                        .OrderBy(k => k.Sol)
                        .FirstOrDefault();

                    if (sonraki == null)
                    {
                        tamEtiket = false;
                        break;
                    }

                    bulunanlar.Add(sonraki);
                    son = sonraki;
                }

                if (!tamEtiket)
                    continue;

                int etiketSag = bulunanlar.Max(k => k.Sag);
                int satirOrtaY = bulunanlar
                    .Select(k => k.OrtaY)
                    .Average() is var ortalama
                        ? (int)ortalama
                        : ilk.OrtaY;

                int tolerans = Math.Max(
                    12,
                    bulunanlar.Max(k => k.Yukseklik));

                var sagdakiKelimeler = kelimeler
                    .Where(k =>
                        k.Sayfa == ilk.Sayfa &&
                        k.Sol > etiketSag + 4 &&
                        Math.Abs(k.OrtaY - satirOrtaY) <= tolerans)
                    .OrderBy(k => k.Sol)
                    .Select(k => k.Metin);

                return new Sonuc(
                    true,
                    string.Join(" ", sagdakiKelimeler));
            }

            return new Sonuc(false, "");
        }

        private static bool EsitMi(string birinci, string ikinci)
        {
            static string Hazirla(string metin)
            {
                return metin.Trim(' ', ':', '.', '-', '/', '*')
                    .ToUpperInvariant()
                    .Replace('İ', 'I')
                    .Replace('Ş', 'S')
                    .Replace('Ğ', 'G')
                    .Replace('Ü', 'U')
                    .Replace('Ö', 'O')
                    .Replace('Ç', 'C');
            }

            return Hazirla(birinci) == Hazirla(ikinci);
        }
    }
}
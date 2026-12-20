using Docnet.Core;
using Docnet.Core.Models;
using Docnet.Core.Converters;
using Google.Cloud.Vision.V1;
using Google.Protobuf;
using SkiaSharp;

namespace Lab3_proje.Services.Ocr;

public record Ek16OnayOnerisi(bool? Isveren, bool? Kase, bool? Ogrenci, bool? Danisman);

public static class Ek16OnayGoruntuKontrolu
{
    // Ek-16'nin tek sayfalık, dikey şablonundaki basılı başlıklarla yerleşimi doğrula.
    private static bool YerlesimUygun(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return false;
        var belge = JsonParser.Default.Parse<TextAnnotation>(json);
        if (belge.Pages.Count == 0) return false;
        var sayfa = belge.Pages[0];
        bool Baslik(string aranan, double sol, double sag, double ust, double alt)
        {
            foreach (var kelime in sayfa.Blocks.SelectMany(b => b.Paragraphs).SelectMany(p => p.Words))
            {
                var metin = string.Concat(kelime.Symbols.Select(s => s.Text)).ToUpperInvariant()
                    .Replace('İ', 'I').Replace('ı', 'I').Replace('Ş', 'S').Replace('Ç', 'C')
                    .Replace('Ğ', 'G').Replace('Ü', 'U').Replace('Ö', 'O');
                if (metin != aranan || kelime.BoundingBox == null) continue;
                var kutu = kelime.BoundingBox;
                double x, y;
                if (kutu.NormalizedVertices.Count >= 4)
                {
                    x = kutu.NormalizedVertices.Average(v => (double)v.X);
                    y = kutu.NormalizedVertices.Average(v => (double)v.Y);
                }
                else if (kutu.Vertices.Count >= 4 && sayfa.Width > 0 && sayfa.Height > 0)
                {
                    x = kutu.Vertices.Average(v => (double)v.X) / sayfa.Width;
                    y = kutu.Vertices.Average(v => (double)v.Y) / sayfa.Height;
                }
                else continue;
                if (x >= sol && x <= sag && y >= ust && y <= alt) return true;
            }
            return false;
        }
        return Baslik("ISVEREN", .25, .65, .63, .69) &&
               Baslik("OGRENCININ", .15, .48, .73, .79) &&
               Baslik("DANISMANI", .58, .90, .73, .79) &&
               Baslik("IMZA", .52, .56, .69, .73) &&
               Baslik("KASE", .56, .61, .69, .73) &&
               Baslik("IMZA", .28, .34, .80, .85) &&
               Baslik("IMZA", .68, .75, .80, .85);
    }

    public static Ek16OnayOnerisi? Incele(byte[] dosya, string? uzanti, string? ocrJson)
    {
        try
        {
            if (!YerlesimUygun(ocrJson)) return null;
            if (uzanti?.ToLowerInvariant() == ".pdf")
            {
                using var belge = DocLib.Instance.GetDocReader(dosya, new PageDimensions(1400, 2000));
                if (belge.GetPageCount() < 1) return null;
                using var sayfa = belge.GetPageReader(0);
                var veri = sayfa.GetImage(RenderFlags.RenderAnnotations);
                int en = sayfa.GetPageWidth(), boy = sayfa.GetPageHeight();
                using var bitmap = new SKBitmap(new SKImageInfo(en, boy, SKColorType.Bgra8888, SKAlphaType.Premul));
                if (veri.Length != en * boy * 4) return null;
                System.Runtime.InteropServices.Marshal.Copy(veri, 0, bitmap.GetPixels(), veri.Length);
                return BolgeleriIncele(bitmap);
            }
            using var resim = SKBitmap.Decode(dosya);
            return resim == null ? null : BolgeleriIncele(resim);
        }
        catch (Exception)
        {
            // Çözülemeyen dosya veya desteklenmeyen yerleşim elle incelenir.
            return null;
        }
    }

    private static Ek16OnayOnerisi? BolgeleriIncele(SKBitmap resim)
    {
        double oran = (double)resim.Width / resim.Height;
        if (oran < .66 || oran > .75 || resim.Width < 600) return null;

        bool? Iz(double sol, double ust, double sag, double alt, bool kase = false)
        {
            int x1 = (int)(sol * resim.Width), x2 = (int)(sag * resim.Width);
            int y1 = (int)(ust * resim.Height), y2 = (int)(alt * resim.Height);
            int iz = 0, toplam = 0;
            for (int y = y1; y < y2; y++)
            for (int x = x1; x < x2; x++)
            {
                var p = resim.GetPixel(x, y);
                // PDFium sayfa arka planını saydam döndürebilir.
                int r = (p.Red * p.Alpha + 255 * (255 - p.Alpha)) / 255;
                int g = (p.Green * p.Alpha + 255 * (255 - p.Alpha)) / 255;
                int b = (p.Blue * p.Alpha + 255 * (255 - p.Alpha)) / 255;
                int koyuluk = (299 * r + 587 * g + 114 * b) / 1000;
                bool renkli = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) > 35;
                if (kase ? (renkli && Math.Min(r, Math.Min(g, b)) < 210) || koyuluk < 110 : koyuluk < 145) iz++;
                toplam++;
            }
            if (toplam == 0) return null;
            double pay = (double)iz / toplam;
            if (pay < .0005) return false;
            if (pay > (kase ? .0015 : .006) && pay < .35) return true;
            return null;
        }

        static bool? Birlestir(params bool?[] sonuclar) =>
            sonuclar.Contains(true) ? true : sonuclar.All(s => s == false) ? false : null;

        // Basılı etiket ve çizgileri dışarıda bırakan bölgeler.
        return new Ek16OnayOnerisi(
            Iz(.60, .697, .70, .734),
            Iz(.73, .697, .90, .734, true),
            Birlestir(Iz(.34, .822, .49, .835), Iz(.19, .822, .28, .835)),
            Birlestir(Iz(.74, .822, .90, .835), Iz(.61, .782, .73, .805),
                Iz(.58, .822, .68, .835)));
    }
}

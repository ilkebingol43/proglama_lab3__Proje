using System.Runtime.InteropServices;
using SkiaSharp;

namespace Lab3_proje.Services.Ocr;

public static class OcrGoruntuIyilestirme
{
    // Boyut oranını korur. Böylece OCR koordinatları belgedeki kutularla uyumlu kalır.
    public static byte[]? Hazirla(byte[] veri, CancellationToken iptal = default)
    {
        using var akis = new SKMemoryStream(veri);
        using var codec = SKCodec.Create(akis);
        if (codec == null || codec.EncodedOrigin != SKEncodedOrigin.TopLeft) return null;
        int en = codec.Info.Width, boy = codec.Info.Height;
        if (en <= 0 || boy <= 0 || (long)en * boy > 20_000_000) return null;
        double olcek = Math.Min(2, Math.Min(Math.Max(1, 2400.0 / en),
            Math.Min(4096.0 / Math.Max(en, boy), Math.Sqrt(12_000_000.0 / ((long)en * boy)))));
        int yeniEn = Math.Max(1, (int)Math.Round(en * olcek));
        int yeniBoy = Math.Max(1, (int)Math.Round(boy * olcek));
        using var kaynak = SKBitmap.Decode(codec);
        if (kaynak == null) return null;
        using var bitmap = new SKBitmap(new SKImageInfo(yeniEn, yeniBoy,
            SKColorType.Rgba8888, SKAlphaType.Opaque));
        using (var canvas = new SKCanvas(bitmap))
        using (var resim = SKImage.FromBitmap(kaynak))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawImage(resim, new SKRect(0, 0, yeniEn, yeniBoy),
                new SKSamplingOptions(SKFilterMode.Linear));
        }

        int satir = bitmap.RowBytes;
        var pikseller = new byte[satir * yeniBoy];
        Marshal.Copy(bitmap.GetPixels(), pikseller, 0, pikseller.Length);
        var gri = new byte[yeniEn * yeniBoy];
        for (int y = 0; y < yeniBoy; y++)
        {
            if ((y & 127) == 0) iptal.ThrowIfCancellationRequested();
            for (int x = 0; x < yeniEn; x++)
            {
                int i = y * satir + x * 4;
                gri[y * yeniEn + x] = (byte)((299 * pikseller[i] +
                    587 * pikseller[i + 1] + 114 * pikseller[i + 2]) / 1000);
            }
        }

        // Yerel kâğıt parlaklığını kestirerek gölge ve ışık farklarını azalt.
        int sutun = Math.Min(24, yeniEn), satirSayisi = Math.Min(32, yeniBoy);
        var zemin = new double[sutun * satirSayisi];
        for (int gy = 0; gy < satirSayisi; gy++)
        for (int gx = 0; gx < sutun; gx++)
        {
            var histogram = new int[256];
            int adet = 0;
            int x0 = gx * yeniEn / sutun, x1 = (gx + 1) * yeniEn / sutun;
            int y0 = gy * yeniBoy / satirSayisi, y1 = (gy + 1) * yeniBoy / satirSayisi;
            for (int y = y0; y < y1; y += 3)
            for (int x = x0; x < x1; x += 3)
            {
                histogram[gri[y * yeniEn + x]]++;
                adet++;
            }
            int toplam = 0, seviye = 0;
            while (seviye < 255 && toplam < adet * .85)
                toplam += histogram[seviye++];
            zemin[gy * sutun + gx] = Math.Max(110, seviye);
        }

        var duzeltilmis = new byte[gri.Length];
        for (int y = 0; y < yeniBoy; y++)
        {
            if ((y & 127) == 0) iptal.ThrowIfCancellationRequested();
            double fy = Math.Clamp((y + .5) * satirSayisi / yeniBoy - .5, 0, satirSayisi - 1);
            int ya = (int)fy, yb = Math.Min(ya + 1, satirSayisi - 1);
            for (int x = 0; x < yeniEn; x++)
            {
                double fx = Math.Clamp((x + .5) * sutun / yeniEn - .5, 0, sutun - 1);
                int xa = (int)fx, xb = Math.Min(xa + 1, sutun - 1);
                double a = zemin[ya * sutun + xa] * (1 - fx + xa) + zemin[ya * sutun + xb] * (fx - xa);
                double b = zemin[yb * sutun + xa] * (1 - fx + xa) + zemin[yb * sutun + xb] * (fx - xa);
                double arka = a * (1 - fy + ya) + b * (fy - ya);
                double ton = gri[y * yeniEn + x] * 245 / arka;
                duzeltilmis[y * yeniEn + x] = (byte)Math.Clamp((ton - 128) * 1.10 + 128, 0, 255);
            }
        }

        for (int y = 0; y < yeniBoy; y++)
        for (int x = 0; x < yeniEn; x++)
        {
            if (x == 0 && (y & 127) == 0) iptal.ThrowIfCancellationRequested();
            int k = y * yeniEn + x, p = y * satir + x * 4;
            int ton = duzeltilmis[k];
            if (x > 0 && x < yeniEn - 1 && y > 0 && y < yeniBoy - 1)
            {
                int komsu = (duzeltilmis[k - 1] + duzeltilmis[k + 1] +
                    duzeltilmis[k - yeniEn] + duzeltilmis[k + yeniEn]) / 4;
                ton = Math.Clamp(ton + (ton - komsu) / 2, 0, 255);
            }
            pikseller[p] = pikseller[p + 1] = pikseller[p + 2] = (byte)ton;
            pikseller[p + 3] = 255;
        }
        Marshal.Copy(pikseller, 0, bitmap.GetPixels(), pikseller.Length);
        using var cikti = SKImage.FromBitmap(bitmap);
        using var png = cikti.Encode(SKEncodedImageFormat.Png, 100);
        return png?.ToArray();
    }
}

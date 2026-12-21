using System.Text.Json;
using Google.Protobuf;
using Lab3_proje.Services.Ocr;
using SkiaSharp;

static void Dogrula(bool kosul, string mesaj)
{
    if (!kosul) throw new Exception(mesaj);
}

// Document AI koordinatları ve Türkçe karakterler mevcut alan denetimine aktarılmalı.
using var json = JsonDocument.Parse("""
{
  "text": "ADI SOYADI Çağrı",
  "pages": [{
    "dimension": {"width": 1000, "height": 1400},
    "tokens": [
      {"layout":{"textAnchor":{"textSegments":[{"endIndex":"3"}]},"confidence":0.98,"boundingPoly":{"normalizedVertices":[{"x":0.12,"y":0.31},{"x":0.17,"y":0.31},{"x":0.17,"y":0.33},{"x":0.12,"y":0.33}]}}},
      {"layout":{"textAnchor":{"textSegments":[{"startIndex":"4","endIndex":"10"}]},"confidence":0.98,"boundingPoly":{"normalizedVertices":[{"x":0.18,"y":0.31},{"x":0.26,"y":0.31},{"x":0.26,"y":0.33},{"x":0.18,"y":0.33}]}}},
      {"layout":{"textAnchor":{"textSegments":[{"startIndex":"11","endIndex":"16"}]},"confidence":0.92,"boundingPoly":{"normalizedVertices":[{"x":0.34,"y":0.31},{"x":0.44,"y":0.31},{"x":0.44,"y":0.33},{"x":0.34,"y":0.33}]}}}
    ]
  }]
}
""");
var belge = DocumentAiOcrServisi.Donustur(json.RootElement);
Dogrula(belge?.Text == "ADI SOYADI Çağrı", "Metin dönüşümü");
var alan = OcrSatirKontrolu.EtiketinSagindakiMetin(JsonFormatter.Default.Format(belge!), "ADI", "SOYADI");
Dogrula(alan.EtiketBulundu && alan.OkunanMetin == "Çağrı", "Alan koordinatları");
using var eksik = JsonDocument.Parse("{\"text\":\"abc\",\"pages\":[{}]}");
Dogrula(DocumentAiOcrServisi.Donustur(eksik.RootElement) == null, "Eksik yanıt reddi");

// Görüntü iyileştirme oranı korumalı ve iptal isteğine uymalı.
using var bitmap = new SKBitmap(new SKImageInfo(400, 600));
using (var canvas = new SKCanvas(bitmap))
{
    canvas.Clear(SKColors.White);
    using var kalem = new SKPaint { Color = SKColors.Black };
    canvas.DrawRect(80, 120, 150, 12, kalem);
}
using var goruntu = SKImage.FromBitmap(bitmap);
using var png = goruntu.Encode(SKEncodedImageFormat.Png, 100);
var iyilesmis = OcrGoruntuIyilestirme.Hazirla(png.ToArray());
Dogrula(iyilesmis != null, "Görüntü üretimi");
using var sonuc = SKBitmap.Decode(iyilesmis!);
Dogrula(sonuc.Width * 600 == sonuc.Height * 400, "Boyut oranı");
using var iptal = new CancellationTokenSource();
iptal.Cancel();
try
{
    OcrGoruntuIyilestirme.Hazirla(png.ToArray(), iptal.Token);
    throw new Exception("İptal uygulanmadı");
}
catch (OperationCanceledException) { }

// İsteğe bağlı yerel dosyalar üzerinde ağ bağlantısı olmadan kontrol yap.
foreach (string yol in args)
{
    byte[] veri = File.ReadAllBytes(yol);
    if (Path.GetExtension(yol).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
    {
        var metot = typeof(GoogleOcrServisi).GetMethod("TekSayfaPdfGoruntusu",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        var raster = (byte[]?)metot!.Invoke(null, new object[] { veri });
        Dogrula(raster != null, "Tek sayfalı PDF görüntüsü üretilemedi.");
        veri = raster!;
    }
    Dogrula(OcrGoruntuIyilestirme.Hazirla(veri) is { Length: > 0 },
        "Yerel belge görüntüsü iyileştirilemedi.");
    Console.WriteLine("Yerel belge görüntüsü kontrol edildi.");
}
Console.WriteLine("OCR kontrolleri başarılı.");

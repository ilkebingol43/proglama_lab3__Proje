using Google.Cloud.Vision.V1;
using Google.Api.Gax.Grpc.Rest;
using Google.Protobuf;
using SkiaSharp;

namespace Lab3_proje.Services.Ocr
{
    public class GoogleOcrServisi
    {
        // Mevcut OCR deneme sayfası bu metodu kullanmaya devam eder.
        public async Task<string> MetniOkuAsync(
            byte[] dosyaIcerigi,
            CancellationToken cancellationToken = default)
        {
            var sonuc = await MetniVeKonumuOkuAsync(
                dosyaIcerigi,
                cancellationToken);

            return sonuc.Metin;
        }

        // Başvuruda metinle birlikte kelimelerin sayfadaki konumunu da saklarız.
        public async Task<(string Metin, string? KonumJson)>
            MetniVeKonumuOkuAsync(
                byte[] dosyaIcerigi,
                CancellationToken cancellationToken = default)
        {
            var istemci = await new ImageAnnotatorClientBuilder
            {
                GrpcAdapter = RestGrpcAdapter.Default
            }.BuildAsync(cancellationToken);

            async Task<TextAnnotation?> Oku(byte[] goruntu)
            {
                var istek = new AnnotateImageRequest
                {
                    Image = Google.Cloud.Vision.V1.Image.FromBytes(goruntu),
                    Features =
                    {
                        new Feature { Type = Feature.Types.Type.DocumentTextDetection }
                    }
                };
                var yanit = await istemci.AnnotateAsync(istek, cancellationToken);
                if (yanit.Error != null && yanit.Error.Code != 0)
                {
                    throw new InvalidOperationException("Google OCR işlemi başarısız oldu.");
                }
                return yanit.FullTextAnnotation;
            }

            var belge = await Oku(dosyaIcerigi);
            if (GuvenOrtalamasi(belge) < 0.80 &&
                !cancellationToken.IsCancellationRequested)
            {
                try
                {
                    var iyilestirilmis = KontrastiIyilestir(dosyaIcerigi);
                    if (iyilestirilmis != null)
                    {
                        var ikinci = await Oku(iyilestirilmis);
                        if (GuvenOrtalamasi(ikinci) > GuvenOrtalamasi(belge))
                            belge = ikinci;
                    }
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    // İkinci okuma başarısızsa ilk okuma sonucunu koru.
                }
            }

            if (belge == null)
            {
                return (string.Empty, null);
            }

            var konumJson = JsonFormatter.Default.Format(belge);

            return (belge.Text ?? string.Empty, konumJson);
        }

        private static double GuvenOrtalamasi(TextAnnotation? belge)
        {
            if (belge == null) return 0;
            var guvenler = belge.Pages.SelectMany(p => p.Blocks)
                .SelectMany(b => b.Paragraphs)
                .SelectMany(p => p.Words)
                .Where(w => w.Confidence > 0)
                .Select(w => (double)w.Confidence)
                .ToArray();
            return guvenler.Length == 0 ? 0 : guvenler.Average();
        }

        private static byte[]? KontrastiIyilestir(byte[] veri)
        {
            using var codec = SKCodec.Create(new SKMemoryStream(veri));
            if (codec == null || codec.EncodedOrigin != SKEncodedOrigin.TopLeft ||
                (long)codec.Info.Width * codec.Info.Height > 20_000_000)
                return null;

            using var resim = SKBitmap.Decode(codec);
            if (resim == null) return null;
            for (int y = 0; y < resim.Height; y++)
            for (int x = 0; x < resim.Width; x++)
            {
                var p = resim.GetPixel(x, y);
                int gri = (299 * p.Red + 587 * p.Green + 114 * p.Blue) / 1000;
                byte ton = (byte)Math.Clamp((gri - 128) * 1.18 + 128, 0, 255);
                resim.SetPixel(x, y, new SKColor(ton, ton, ton));
            }
            using var goruntu = SKImage.FromBitmap(resim);
            using var kodlu = goruntu.Encode(SKEncodedImageFormat.Png, 100);
            return kodlu?.ToArray();
        }

        public async Task<(string Metin, string? KonumJson)>
            PdfMetniVeKonumuOkuAsync(
                byte[] dosyaIcerigi,
                CancellationToken cancellationToken = default)
        {
            var istemci = await new ImageAnnotatorClientBuilder
            {
                GrpcAdapter = RestGrpcAdapter.Default
            }.BuildAsync(cancellationToken);

            var girdi = new InputConfig
            {
                MimeType = "application/pdf",
                Content = ByteString.CopyFrom(dosyaIcerigi)
            };

            var birlesikBelge = new TextAnnotation();
            var metin = new System.Text.StringBuilder();
            var ilkSayfa = 1;
            int toplamSayfa = 0;

            do
            {
                var istek = new AnnotateFileRequest
                {
                    InputConfig = girdi,
                    Features =
                    {
                        new Feature { Type = Feature.Types.Type.DocumentTextDetection }
                    }
                };

                // Bos Pages ilk bes sayfayi okur. Sonrakiler beserli gruplardir.
                if (ilkSayfa > 1)
                {
                    istek.Pages.Add(Enumerable.Range(
                        ilkSayfa,
                        Math.Min(5, toplamSayfa - ilkSayfa + 1)));
                }

                var yanit = await istemci.BatchAnnotateFilesAsync(
                    new[] { istek }, cancellationToken);

                var dosyaYaniti = yanit.Responses.FirstOrDefault();
                if (dosyaYaniti == null ||
                    (dosyaYaniti.Error != null && dosyaYaniti.Error.Code != 0))
                {
                    throw new InvalidOperationException(
                        "Google PDF OCR işlemi başarısız oldu.");
                }

                toplamSayfa = dosyaYaniti.TotalPages;
                foreach (var sayfaYaniti in dosyaYaniti.Responses)
                {
                    if (sayfaYaniti.Error != null && sayfaYaniti.Error.Code != 0)
                    {
                        throw new InvalidOperationException(
                            "Google PDF OCR sayfa işlemi başarısız oldu.");
                    }

                    var belge = sayfaYaniti.FullTextAnnotation;
                    if (belge == null)
                    {
                        continue;
                    }

                    birlesikBelge.Pages.Add(belge.Pages);
                    if (!string.IsNullOrWhiteSpace(belge.Text))
                    {
                        metin.AppendLine(belge.Text);
                    }
                }

                ilkSayfa += 5;
            }
            while (ilkSayfa <= toplamSayfa);

            if (birlesikBelge.Pages.Count == 0)
            {
                return (string.Empty, null);
            }

            birlesikBelge.Text = metin.ToString();
            return (birlesikBelge.Text, JsonFormatter.Default.Format(birlesikBelge));
        }
    }
}

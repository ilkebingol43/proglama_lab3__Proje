using Google.Cloud.Vision.V1;
using Google.Api.Gax.Grpc.Rest;
using Google.Protobuf;
using Docnet.Core;
using Docnet.Core.Models;
using Docnet.Core.Converters;
using Grpc.Core;
using SkiaSharp;

namespace Lab3_proje.Services.Ocr
{
    public class GoogleOcrServisi
    {
        private readonly DocumentAiOcrServisi _documentAi;
        public bool DocumentAiHazir => _documentAi.Hazir;
        public string SonOkumaYontemi { get; private set; } = "Google Vision";

        public GoogleOcrServisi(DocumentAiOcrServisi documentAi) => _documentAi = documentAi;

        // Mevcut OCR deneme sayfası bu metodu kullanmaya devam eder.
        public async Task<string> MetniOkuAsync(
            byte[] dosyaIcerigi,
            CancellationToken cancellationToken = default,
            bool elYazisiModu = false,
            bool sadeceVision = false)
        {
            var sonuc = await MetniVeKonumuOkuAsync(
                dosyaIcerigi,
                cancellationToken, elYazisiModu, sadeceVision);

            return sonuc.Metin;
        }

        // Başvuruda metinle birlikte kelimelerin sayfadaki konumunu da saklarız.
        public async Task<(string Metin, string? KonumJson)>
            MetniVeKonumuOkuAsync(
                byte[] dosyaIcerigi,
                CancellationToken cancellationToken = default,
                bool elYazisiModu = false,
                bool sadeceVision = false)
        {
            SonOkumaYontemi = "Google Vision";
            if (!sadeceVision && _documentAi.Hazir)
            {
                string mime = dosyaIcerigi.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47 })
                    ? "image/png" : "image/jpeg";
                var sonuc = await _documentAi.OkuAsync(dosyaIcerigi, mime, elYazisiModu, cancellationToken);
                if (sonuc != null)
                {
                    SonOkumaYontemi = "Google Document AI";
                    return (sonuc.Text, JsonFormatter.Default.Format(sonuc));
                }
            }

            return await VisionGoruntuOkuAsync(dosyaIcerigi, cancellationToken, elYazisiModu);
        }

        private async Task<(string Metin, string? KonumJson)> VisionGoruntuOkuAsync(
            byte[] dosyaIcerigi, CancellationToken cancellationToken, bool elYazisiModu,
            bool iyilestirmeDenensin = true)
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
                var yanit = await ElYazisiIpucuylaDeneAsync(
                    elYazisiModu,
                    baglam =>
                    {
                        istek.ImageContext = baglam;
                        return istemci.AnnotateAsync(istek, cancellationToken);
                    },
                    sonuc => sonuc.Error?.Code == (int)StatusCode.InvalidArgument,
                    cancellationToken);
                if (yanit.Error != null && yanit.Error.Code != 0)
                {
                    throw new InvalidOperationException("Google OCR işlemi başarısız oldu.");
                }
                return yanit.FullTextAnnotation;
            }

            var belge = await Oku(dosyaIcerigi);
            if (iyilestirmeDenensin && (elYazisiModu || GuvenOrtalamasi(belge) < 0.90) &&
                !cancellationToken.IsCancellationRequested)
            {
                try
                {
                    var iyilestirilmis = OcrGoruntuIyilestirme.Hazirla(dosyaIcerigi, cancellationToken);
                    if (iyilestirilmis != null)
                    {
                        var ikinci = await Oku(iyilestirilmis);
                        if (AdayDahaIyiMi(belge, ikinci))
                        {
                            belge = ikinci;
                            SonOkumaYontemi = "Google Vision (görüntü iyileştirme)";
                        }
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

        private static async Task<T> ElYazisiIpucuylaDeneAsync<T>(
            bool elYazisiModu,
            Func<ImageContext?, Task<T>> oku,
            Func<T, bool> gecersizIstek,
            CancellationToken cancellationToken)
        {
            if (!elYazisiModu)
                return await oku(null);

            // Vision'ın Latin alfabesi için belgelediği el yazısı ipucu.
            var baglam = new ImageContext();
            baglam.LanguageHints.Add("mul-Latn-t-i0-handwrit");
            try
            {
                var sonuc = await oku(baglam);
                if (!gecersizIstek(sonuc))
                    return sonuc;
            }
            catch (RpcException ex) when (
                ex.StatusCode == StatusCode.InvalidArgument &&
                !cancellationToken.IsCancellationRequested)
            {
                // İpucu kabul edilmezse otomatik dil algılamasını dene.
            }

            cancellationToken.ThrowIfCancellationRequested();
            return await oku(null);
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

        private static bool AdayDahaIyiMi(TextAnnotation? ilk, TextAnnotation? aday)
        {
            static int Uzunluk(TextAnnotation? belge) =>
                belge?.Text?.Count(c => !char.IsWhiteSpace(c)) ?? 0;
            int ilkUzunluk = Uzunluk(ilk), adayUzunluk = Uzunluk(aday);
            if (adayUzunluk == 0) return false;
            if (ilkUzunluk == 0) return GuvenOrtalamasi(aday) >= .65;
            if (adayUzunluk < ilkUzunluk * .90 || adayUzunluk > ilkUzunluk * 1.30) return false;
            return GuvenOrtalamasi(aday) >= GuvenOrtalamasi(ilk) + .03;
        }

        public async Task<(string Metin, string? KonumJson)>
            PdfMetniVeKonumuOkuAsync(
                byte[] dosyaIcerigi,
                CancellationToken cancellationToken = default,
                bool elYazisiModu = false,
                bool sadeceVision = false)
        {
            SonOkumaYontemi = "Google Vision";
            if (!sadeceVision && _documentAi.Hazir)
            {
                var sonuc = await _documentAi.OkuAsync(dosyaIcerigi, "application/pdf",
                    elYazisiModu, cancellationToken);
                if (sonuc != null)
                {
                    SonOkumaYontemi = "Google Document AI";
                    return (sonuc.Text, JsonFormatter.Default.Format(sonuc));
                }
            }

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

                var yanit = await ElYazisiIpucuylaDeneAsync(
                    elYazisiModu,
                    baglam =>
                    {
                        istek.ImageContext = baglam;
                        return istemci.BatchAnnotateFilesAsync(
                            new[] { istek }, cancellationToken);
                    },
                    sonuc => sonuc.Responses.FirstOrDefault()?.Error?.Code ==
                        (int)StatusCode.InvalidArgument,
                    cancellationToken);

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
            if (toplamSayfa == 1 && birlesikBelge.Pages.Count == 1 &&
                (elYazisiModu || GuvenOrtalamasi(birlesikBelge) < .90))
            {
                try
                {
                    var raster = TekSayfaPdfGoruntusu(dosyaIcerigi);
                    var iyilestirilmis = raster == null ? null :
                        OcrGoruntuIyilestirme.Hazirla(raster, cancellationToken);
                    if (iyilestirilmis != null)
                    {
                        var ikinci = await VisionGoruntuOkuAsync(iyilestirilmis, cancellationToken,
                            elYazisiModu, false);
                        if (ikinci.KonumJson != null)
                        {
                            var aday = JsonParser.Default.Parse<TextAnnotation>(ikinci.KonumJson);
                            var ilkOcrSayfasi = birlesikBelge.Pages[0];
                            var adaySayfa = aday.Pages.FirstOrDefault();
                            bool oranUyumlu = adaySayfa != null && ilkOcrSayfasi.Width > 0 &&
                                ilkOcrSayfasi.Height > 0 && adaySayfa.Width > 0 && adaySayfa.Height > 0 &&
                                Math.Abs((double)ilkOcrSayfasi.Width / ilkOcrSayfasi.Height -
                                    (double)adaySayfa.Width / adaySayfa.Height) < .025;
                            if (oranUyumlu && AdayDahaIyiMi(birlesikBelge, aday))
                            {
                                SonOkumaYontemi = "Google Vision (iyileştirilmiş PDF görüntüsü)";
                                return (aday.Text, ikinci.KonumJson);
                            }
                        }
                    }
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    // PDF görüntüsü okunamazsa ilk Vision sonucu korunur.
                }
            }
            return (birlesikBelge.Text, JsonFormatter.Default.Format(birlesikBelge));
        }

        private static byte[]? TekSayfaPdfGoruntusu(byte[] dosya)
        {
            using var belge = DocLib.Instance.GetDocReader(dosya, new PageDimensions(2200, 3100));
            if (belge.GetPageCount() != 1) return null;
            using var sayfa = belge.GetPageReader(0);
            int en = sayfa.GetPageWidth(), boy = sayfa.GetPageHeight();
            if (en <= 0 || boy <= 0 || (long)en * boy > 8_000_000) return null;
            var veri = sayfa.GetImage(RenderFlags.RenderAnnotations);
            if (veri.Length != (long)en * boy * 4) return null;
            using var bitmap = new SKBitmap(new SKImageInfo(en, boy, SKColorType.Bgra8888, SKAlphaType.Premul));
            System.Runtime.InteropServices.Marshal.Copy(veri, 0, bitmap.GetPixels(), veri.Length);
            using var resim = SKImage.FromBitmap(bitmap);
            using var png = resim.Encode(SKEncodedImageFormat.Png, 100);
            return png?.ToArray();
        }
    }
}
